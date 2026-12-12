"""Export the configured project database, attachments, and a tested macOS bundle.

Uses MySQL's CLI without exposing the source password in command arguments.
Only the newly created prj36_restore_check_* database is modified for verification.
"""
from __future__ import annotations

import hashlib
import difflib
import json
import os
from pathlib import Path
import re
import secrets
import shutil
import subprocess
from datetime import datetime, timedelta, timezone
import uuid
import zipfile

ROOT = Path(__file__).resolve().parents[1]
WEB = ROOT / "InternshipManagement.Web"
TEMPLATES = ROOT / "database/macos"


def save_json(path: Path, value: object) -> None:
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def identifier(value: str) -> str:
    return "`" + value.replace("`", "``") + "`"


def main() -> None:
    connection = os.environ.get("ConnectionStrings__DefaultConnection")
    if not connection:
        settings: dict = {}
        for filename in ("appsettings.json", "appsettings.Development.json"):
            path = WEB / filename
            if path.is_file():
                settings.update(json.loads(path.read_text(encoding="utf-8-sig")))
        connection = settings["ConnectionStrings"]["DefaultConnection"]
    parts = dict((k.strip().lower(), v.strip()) for k, v in
                 (item.split("=", 1) for item in connection.split(";") if "=" in item))
    database = parts["database"]
    mysql_home = Path(r"C:\Program Files\MySQL\MySQL Server 8.0\bin")
    mysql = os.environ.get("MYSQL_EXE") or shutil.which("mysql") or str(mysql_home / "mysql.exe")
    dump = os.environ.get("MYSQLDUMP_EXE") or shutil.which("mysqldump") or str(mysql_home / "mysqldump.exe")
    environment = os.environ.copy()
    environment["MYSQL_PWD"] = parts.get("pwd", parts.get("password", ""))
    common = ["--protocol=TCP", "--host=" + parts.get("server", "localhost"),
              "--port=" + parts.get("port", "3306"),
              "--user=" + parts.get("uid", parts.get("user id", "root")),
              "--default-character-set=utf8mb4"]
    client = [mysql, *common, "--batch", "--skip-column-names", "--raw"]

    def query(sql: str, schema: str | None = database) -> str:
        result = subprocess.run(client + ([schema] if schema else []),
                                input=sql.encode("utf-8"), env=environment,
                                capture_output=True, timeout=180)
        if result.returncode:
            raise RuntimeError(result.stderr.decode("utf-8", errors="replace"))
        return result.stdout.decode("utf-8").replace("\r\n", "\n").strip()

    object_rows = query("SELECT TABLE_NAME,TABLE_TYPE FROM information_schema.TABLES "
                        "WHERE TABLE_SCHEMA=DATABASE() ORDER BY TABLE_NAME;")
    objects = dict(row.split("\t") for row in object_rows.splitlines())
    if not objects:
        raise RuntimeError("The configured database has no tables.")
    tables = [name for name, kind in objects.items() if kind == "BASE TABLE"]
    views = [name for name, kind in objects.items() if kind == "VIEW"]
    engines = query("SELECT DISTINCT ENGINE FROM information_schema.TABLES "
                    "WHERE TABLE_SCHEMA=DATABASE() AND TABLE_TYPE='BASE TABLE';")
    if engines != "InnoDB":
        raise RuntimeError("A consistent transactional export requires all tables to use InnoDB.")

    def snapshot(schema: str) -> dict:
        counts = query("\n".join("SELECT COUNT(*) FROM " + identifier(name) + ";"
                                 for name in objects), schema).splitlines()
        checksums = query("CHECKSUM TABLE " + ",".join(identifier(t) for t in tables) + " EXTENDED;",
                          schema).splitlines()
        return {"row_counts": dict(zip(objects, map(int, counts))),
                "checksums": {line.split("\t")[0].split(".", 1)[1]: line.split("\t")[1]
                              for line in checksums}}

    def table_structures(schema: str) -> dict:
        # --raw preserves SHOW CREATE TABLE's multiline DDL for exact comparison.
        output = query("\n".join("SHOW CREATE TABLE " + identifier(table) + ";" for table in tables), schema)
        sections = re.split(r"(?m)^([^\t\n]+)\t(?=CREATE TABLE )", output)
        # mysqldump makes implicit column charsets explicit. A collation already
        # identifies its charset, so normalize that redundant display difference.
        return {name: re.sub(r" CHARACTER SET (\w+)(?= COLLATE \1_)", "", ddl.strip())
                for name, ddl in zip(sections[1::2], sections[2::2])}

    before = snapshot(database)
    structures = table_structures(database)
    now = datetime.now(timezone(timedelta(hours=7)))
    export_root = ROOT / "database/exports"
    bundle = export_root / ("PRJ36_CSDL_MacOS_" + now.strftime("%Y%m%d_%H%M%S"))
    bundle.mkdir(parents=True, exist_ok=False)
    sql_path = bundle / "ql_thuctap_doan_full.sql"
    result = subprocess.run([dump, *common, "--single-transaction", "--quick", "--routines",
                             "--events", "--triggers", "--hex-blob", "--no-tablespaces",
                             "--set-gtid-purged=OFF", "--column-statistics=0", "--skip-add-locks",
                             database], capture_output=True, env=environment, timeout=180)
    if result.returncode:
        raise RuntimeError(result.stderr.decode("utf-8", errors="replace"))
    sql = result.stdout.decode("utf-8").replace("\r\n", "\n")
    # Remove the Windows server account from executable DDL comments only.
    # INSERT statements, password hashes, and user content remain byte-for-byte intact.
    sql = re.sub(r"(?m)^(/\*!\d+ )DEFINER=`(?:``|[^`])*`@`(?:``|[^`])*`\s+",
                 r"\1", sql)
    sql_path.write_text(sql, encoding="utf-8")
    if snapshot(database) != before or table_structures(database) != structures:
        raise RuntimeError("Source changed during export; stop application writes and export again.")

    app_data = WEB / "App_Data"
    if app_data.is_dir():
        shutil.copytree(app_data, bundle / "App_Data")
        original_files = {p.relative_to(app_data).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
                          for p in app_data.rglob("*") if p.is_file()}
        copied_files = {p.relative_to(bundle / "App_Data").as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
                        for p in (bundle / "App_Data").rglob("*") if p.is_file()}
        if original_files != copied_files:
            raise RuntimeError("App_Data changed during export; export again after stopping writes.")
    else:
        (bundle / "App_Data").mkdir()
        copied_files = {}

    temporary = "prj36_restore_check_" + uuid.uuid4().hex[:12]
    assert temporary != database and re.fullmatch(r"prj36_restore_check_[a-f0-9]{12}", temporary)
    created = False
    try:
        query("CREATE DATABASE " + identifier(temporary) +
              " CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;", None)
        created = True
        query(sql, temporary)
        restored_objects = query("SELECT TABLE_NAME,TABLE_TYPE FROM information_schema.TABLES "
                                 "WHERE TABLE_SCHEMA=DATABASE() ORDER BY TABLE_NAME;", temporary)
        restored = snapshot(temporary)
        if restored_objects != object_rows or restored != before:
            raise RuntimeError("Restored table/view list, row counts, or checksums differ from source.")
        restored_structures = table_structures(temporary)
        if restored_structures != structures:
            differences = "\n".join("\n".join(difflib.unified_diff(
                structures[table].splitlines(), restored_structures[table].splitlines(),
                fromfile="source/" + table, tofile="restored/" + table))
                for table in tables if structures[table] != restored_structures[table])
            raise RuntimeError("Restored table definitions differ from source:\n" + differences[:6000])
        source_views = {view: query("SELECT * FROM " + identifier(view) + " ORDER BY assignment_id;")
                        for view in views if view == "v_s3_assignment_progress"}
        for view, expected in source_views.items():
            if query("SELECT * FROM " + identifier(view) + " ORDER BY assignment_id;", temporary) != expected:
                raise RuntimeError("Restored progress view returns different results.")
        if snapshot(database) != before:
            raise RuntimeError("Source changed while verifying; export again after stopping writes.")
    finally:
        if created:
            query("DROP DATABASE " + identifier(temporary) + ";", None)

    # New, independent credentials for the destination MySQL instance.
    root_password, app_password = secrets.token_hex(24), secrets.token_hex(24)
    (bundle / ".env").write_text("MYSQL_ROOT_PASSWORD=" + root_password + "\nMYSQL_PASSWORD=" +
                                 app_password + "\nMYSQL_PORT=3307\n", encoding="utf-8")
    save_json(bundle / "appsettings.macos.json", {
        "ConnectionStrings": {"DefaultConnection":
            "Server=127.0.0.1;Port=3307;Database=ql_thuctap_doan;Uid=prj36;Pwd=" +
            app_password + ";CharSet=utf8mb4;"},
        "Database": {"SeedDemoData": False}})
    for filename in ("compose.yaml", "restore-macos.sh", "README.md"):
        shutil.copy2(TEMPLATES / filename, bundle / filename)
    statements = ["-- Expected row counts from the Windows snapshot; every line must start with OK.",
                  "SELECT IF(COUNT(*)=" + str(len(objects)) +
                  ", 'OK object_count', 'FAIL object_count') FROM information_schema.TABLES "
                  "WHERE TABLE_SCHEMA=DATABASE();"]
    for name, count in before["row_counts"].items():
        label = name.replace("'", "''")
        statements.append(f"SELECT IF(COUNT(*)={count}, 'OK {label}: {count}', "
                          f"'FAIL {label}: expected {count}') FROM {identifier(name)};")
    (bundle / "verify.sql").write_text("\n".join(statements) + "\n", encoding="utf-8")
    manifest = {"created_at": now.isoformat(), "source_database": database,
                "mysql_version": query("SELECT VERSION();"),
                "lower_case_table_names": int(query("SELECT @@lower_case_table_names;")),
                "table_count": len(tables), "view_count": len(views),
                "row_counts": before["row_counts"], "table_checksums": before["checksums"],
                "app_data_file_count": len(copied_files),
                "app_data_sha256": copied_files,
                "routines": int(query("SELECT COUNT(*) FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA=DATABASE();")),
                "triggers": int(query("SELECT COUNT(*) FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE();")),
                "events": int(query("SELECT COUNT(*) FROM information_schema.EVENTS WHERE EVENT_SCHEMA=DATABASE();"))}
    save_json(bundle / "manifest.json", manifest)
    save_json(bundle / "verification.json", {"status": "passed", "source_database_modified": False,
              "temporary_database_removed": True, "table_definitions_equal": True,
              "table_and_view_list_equal": True, "all_row_counts_equal": True,
              "all_table_checksums_equal": True, "progress_view_results_equal": True,
              "app_data_copy_hashes_equal": True,
              "macos_docker_runtime_tested": False,
              "verified_at": datetime.now(timezone(timedelta(hours=7))).isoformat()})
    files = sorted(p for p in bundle.rglob("*") if p.is_file())
    checksum_lines = [hashlib.sha256(path.read_bytes()).hexdigest() + "  " +
                      path.relative_to(bundle).as_posix() for path in files]
    (bundle / "SHA256SUMS").write_text("\n".join(checksum_lines) + "\n", encoding="utf-8")
    archive = bundle.with_suffix(".zip")
    with zipfile.ZipFile(archive, "x", compression=zipfile.ZIP_DEFLATED) as output:
        for path in sorted(bundle.rglob("*")):
            output.write(path, (Path(bundle.name) / path.relative_to(bundle)).as_posix())
    with zipfile.ZipFile(archive) as output:
        if output.testzip() is not None:
            raise RuntimeError("ZIP integrity verification failed.")
    print(json.dumps({"archive": str(archive), "sql": str(sql_path), "tables": len(tables),
                      "views": len(views), "total_rows_in_tables": sum(before["row_counts"][t] for t in tables),
                      "app_data_files": len(copied_files), "restore_verification": "passed",
                      "archive_bytes": archive.stat().st_size}, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
