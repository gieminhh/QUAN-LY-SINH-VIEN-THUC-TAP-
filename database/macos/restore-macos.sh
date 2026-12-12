#!/usr/bin/env bash
set -euo pipefail

bundle="$(cd "$(dirname "$0")" && pwd)"
project_arg="${1:-}"
if [[ -z "$project_arg" || ! -f "$project_arg/InternshipManagement.Web/InternshipManagement.Web.csproj" ]]; then
  echo 'Cach dung: bash restore-macos.sh "/duong/dan/thu-muc-du-an"' >&2
  exit 1
fi
project="$(cd "$project_arg" && pwd)"
command -v docker >/dev/null || { echo 'Hay cai va mo Docker Desktop truoc.' >&2; exit 1; }
cd "$bundle"
shasum -a 256 -c SHA256SUMS
set -a
source "$bundle/.env"
set +a
docker compose up -d --wait --wait-timeout 240

query() {
  docker compose exec -T -e "MYSQL_PWD=$MYSQL_ROOT_PASSWORD" db \
    mysql --default-character-set=utf8mb4 -uroot --batch --skip-column-names "$@"
}
objects="$(query -e "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA='ql_thuctap_doan';")"
if [[ "$objects" != "0" ]]; then
  echo 'Dung lai: CSDL dich da co bang/view. Khong nhap de du lieu dang co.' >&2
  echo 'Neu da khoi phuc thanh cong, chi can docker compose up -d va chay du an.' >&2
  exit 1
fi
case_mode="$(query -e 'SELECT @@lower_case_table_names;')"
[[ "$case_mode" == "1" ]] || { echo 'MySQL can lower_case_table_names=1.' >&2; exit 1; }

target_data="$project/InternshipManagement.Web/App_Data"
if [[ -d "$target_data" ]] && [[ -n "$(find "$target_data" -type f -print -quit)" ]]; then
  echo 'Dung lai: App_Data dich da co tep. Hay dung ban sao du an moi, chua co App_Data.' >&2
  exit 1
fi

echo 'Dang nhap day du CSDL...'
query ql_thuctap_doan < ql_thuctap_doan_full.sql
verification="$(query ql_thuctap_doan < verify.sql)"
printf '%s\n' "$verification"
if printf '%s\n' "$verification" | grep -q '^FAIL'; then
  echo 'Kiem tra so luong ban ghi khong khop; xem lai ket qua tren.' >&2
  exit 1
fi
mkdir -p "$target_data"
cp -R "$bundle/App_Data/." "$target_data/"
config="$project/InternshipManagement.Web/appsettings.Development.json"
if [[ -f "$config" ]]; then
  cp -p "$config" "$config.before-macos.$(date +%Y%m%d%H%M%S).bak"
fi
cp "$bundle/appsettings.macos.json" "$config"
echo 'Da khoi phuc CSDL, tep dinh kem va cau hinh ket noi.'
echo "Chay: cd \"$project\""
echo 'dotnet run --project InternshipManagement.Web --launch-profile http'
