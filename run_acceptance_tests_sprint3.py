# -*- coding: utf-8 -*-
"""
Sprint 3 Acceptance Test Suite
Website Quản lý thực tập và đồ án sinh viên - Đề tài 36
Kiểm thử 4 User Stories:
- US-07: Sinh viên cập nhật trạng thái nhiệm vụ (work_tasks, task_status_history, work_milestones)
- US-08: Sinh viên nộp báo cáo tiến độ và nhật ký thực tập (progress_reports, report_attachments)
- US-09: Giảng viên nhận xét, duyệt hoặc yêu cầu chỉnh sửa (report_reviews)
- US-14: Tính toán và hiển thị tỷ lệ hoàn thành (v_s3_assignment_progress)
"""

import sys
import os
import re
import json
import html as html_parser
import urllib.request
import urllib.parse
import http.cookiejar
import uuid
import datetime
from decimal import Decimal, ROUND_HALF_UP

sys.stdout.reconfigure(encoding='utf-8', errors='replace')

BASE_URL = os.environ.get("TEST_BASE_URL", "http://localhost:5064")
STUDENT_USER = os.environ.get("TEST_STUDENT_USER", "demo_prj36_sv")
STUDENT_PASS = os.environ.get("TEST_STUDENT_PASS", "Admin@123")
LECTURER_USER = os.environ.get("TEST_LECTURER_USER", "demo_prj36_gv")
LECTURER_PASS = os.environ.get("TEST_LECTURER_PASS", "Admin@123")
OTHER_USER = os.environ.get("TEST_OTHER_USER", "hquang123")
OTHER_PASS = os.environ.get("TEST_OTHER_PASS", "Admin@123")

passed_tests = []
failed_tests = []

class TestClient:
    def __init__(self):
        self.cookie_jar = http.cookiejar.CookieJar()
        self.opener = urllib.request.build_opener(
            urllib.request.HTTPCookieProcessor(self.cookie_jar),
            urllib.request.HTTPRedirectHandler()
        )

    def get(self, url):
        full_url = BASE_URL + url if url.startswith("/") else url
        req = urllib.request.Request(full_url, headers={
            "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Sprint3Tester"
        })
        try:
            with self.opener.open(req) as resp:
                content = resp.read().decode("utf-8", errors="ignore")
                return resp.status, html_parser.unescape(content), resp.geturl()
        except urllib.error.HTTPError as e:
            content = e.read().decode("utf-8", errors="ignore") if e.fp else ""
            return e.code, html_parser.unescape(content), e.geturl()

    def post(self, url, data, is_multipart=False, boundary=None):
        full_url = BASE_URL + url if url.startswith("/") else url
        headers = {
            "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Sprint3Tester"
        }
        if is_multipart:
            headers["Content-Type"] = f"multipart/form-data; boundary={boundary}"
            body = data
        else:
            headers["Content-Type"] = "application/x-www-form-urlencoded"
            body = urllib.parse.urlencode(data).encode("utf-8")

        req = urllib.request.Request(full_url, data=body, headers=headers)
        try:
            with self.opener.open(req) as resp:
                content = resp.read().decode("utf-8", errors="ignore")
                return resp.status, html_parser.unescape(content), resp.geturl()
        except urllib.error.HTTPError as e:
            content = e.read().decode("utf-8", errors="ignore") if e.fp else ""
            return e.code, html_parser.unescape(content), e.geturl()

    def extract_csrf_token(self, html_text):
        match = re.search(r'name="__RequestVerificationToken"\s+type="hidden"\s+value="([^"]+)"', html_text)
        if not match:
            match = re.search(r'value="([^"]+)"\s+name="__RequestVerificationToken"', html_text)
        return match.group(1) if match else None

    def extract_version(self, html_text):
        match = re.search(r'<input\b(?=[^>]*\bname="ExpectedVersion")(?=[^>]*\bvalue="(\d+)")[^>]*>', html_text)
        assert match, "Không tìm thấy ExpectedVersion"
        return match.group(1)

    def login(self, username, password):
        status, html_text, _ = self.get("/Account/Login")
        token = self.extract_csrf_token(html_text)
        if not token:
            raise Exception("Cannot find CSRF token on Login page")
        status, html_text, final_url = self.post("/Account/Login", {
            "__RequestVerificationToken": token,
            "UserName": username,
            "Password": password,
            "RememberMe": "false"
        })
        return status, html_text, final_url


def encode_multipart_form(fields, files):
    boundary = '----WebKitFormBoundary' + uuid.uuid4().hex
    body = bytearray()
    for name, value in fields.items():
        body.extend(f'--{boundary}\r\n'.encode('utf-8'))
        body.extend(f'Content-Disposition: form-data; name="{name}"\r\n\r\n'.encode('utf-8'))
        body.extend(f'{value}\r\n'.encode('utf-8'))
    for name, (filename, file_bytes, content_type) in files.items():
        body.extend(f'--{boundary}\r\n'.encode('utf-8'))
        body.extend(f'Content-Disposition: form-data; name="{name}"; filename="{filename}"\r\n'.encode('utf-8'))
        body.extend(f'Content-Type: {content_type}\r\n\r\n'.encode('utf-8'))
        body.extend(file_bytes)
        body.extend(b'\r\n')
    body.extend(f'--{boundary}--\r\n'.encode('utf-8'))
    return bytes(body), boundary


def run_test(test_id, description, test_func):
    try:
        test_func()
        passed_tests.append((test_id, description))
        print(f"[{test_id}] PASS: {description}")
    except Exception as e:
        failed_tests.append((test_id, description, str(e)))
        print(f"[{test_id}] FAIL: {description}\n       Chi tiết lỗi: {e}")


# Shared test state
STATE = {
    "assignment_id": int(os.environ.get("TEST_ASSIGNMENT_ID", "1")),
    "milestone_id": None,
    "task_id": None,
    "report_id": None,
    "attachment_id": None
}

def test_01_lecturer_create_milestone():
    client = TestClient()
    client.login(LECTURER_USER, LECTURER_PASS)
    status, html, _ = client.get(f"/WorkTasks/CreateMilestone?assignmentId={STATE['assignment_id']}")
    assert status == 200, f"Cannot open CreateMilestone, status={status}"
    token = client.extract_csrf_token(html)
    assert token, "CSRF token missing on CreateMilestone"

    due_date = (datetime.datetime.now() + datetime.timedelta(days=20)).strftime("%Y-%m-%d")
    start_date = datetime.datetime.now().strftime("%Y-%m-%d")

    status, html, url = client.post("/WorkTasks/CreateMilestone", {
        "__RequestVerificationToken": token,
        "AssignmentId": str(STATE["assignment_id"]),
        "Title": "Giai đoạn 1: Khảo sát & Đặc tả yêu cầu",
        "Description": "Hoàn thiện SRS và thiết kế tổng thể hệ thống",
        "StartsOn": start_date,
        "DueOn": due_date
    })

    assert status == 200
    assert "Đã tạo mốc công việc thành công" in html


def test_02_milestone_date_validation():
    client = TestClient()
    client.login(LECTURER_USER, LECTURER_PASS)
    status, html, _ = client.get(f"/WorkTasks/CreateMilestone?assignmentId={STATE['assignment_id']}")
    token = client.extract_csrf_token(html)

    # Invalid: DueOn before StartsOn
    status, html, _ = client.post("/WorkTasks/CreateMilestone", {
        "__RequestVerificationToken": token,
        "AssignmentId": str(STATE["assignment_id"]),
        "Title": "Mốc sai thời gian",
        "StartsOn": "2026-11-20",
        "DueOn": "2026-11-10"
    })

    assert status == 200 and "Hạn hoàn thành mốc (DueOn) phải sau hoặc bằng ngày bắt đầu" in html


def test_03_create_work_task():
    client = TestClient()
    client.login(LECTURER_USER, LECTURER_PASS)
    status, html, _ = client.get(f"/WorkTasks/CreateTask?assignmentId={STATE['assignment_id']}")
    assert status == 200
    token = client.extract_csrf_token(html)
    assert token

    due_at = (datetime.datetime.now() + datetime.timedelta(days=5)).strftime("%Y-%m-%dT17:00")

    status, html, _ = client.post("/WorkTasks/CreateTask", {
        "__RequestVerificationToken": token,
        "AssignmentId": str(STATE["assignment_id"]),
        "Title": "Thiết kế kiến trúc CSDL MySQL 8 và View tiến độ",
        "Description": "Thiết kế 6 bảng Sprint 3 và View v_s3_assignment_progress",
        "ExpectedResult": "File script SQL và sơ đồ ERD hoàn chỉnh",
        "DueAt": due_at
    })

    assert status == 200
    assert "Đã tạo nhiệm vụ thành công" in html

    # Extract task id from html
    task_ids = [int(x) for x in re.findall(r'/WorkTasks/Details/(\d+)', html)]
    assert task_ids, "Cannot find created task in WorkTasks Index"
    STATE["task_id"] = max(task_ids)


def test_04_student_view_task_and_details():
    client = TestClient()
    client.login(STUDENT_USER, STUDENT_PASS)
    status, html, _ = client.get(f"/WorkTasks/Details/{STATE['task_id']}")
    assert status == 200
    assert "Thiết kế kiến trúc CSDL MySQL 8" in html
    assert "Cần làm (To-do)" in html


def test_05_student_update_task_status_pending_review():
    client = TestClient()
    client.login(STUDENT_USER, STUDENT_PASS)
    status, html, _ = client.get(f"/WorkTasks/Details/{STATE['task_id']}")
    token = client.extract_csrf_token(html)
    assert token

    stale_version = client.extract_version(html)
    # Move from TODO to IN_PROGRESS
    status, html, _ = client.post("/WorkTasks/UpdateStatus", {
        "__RequestVerificationToken": token,
        "taskId": str(STATE["task_id"]),
        "ExpectedVersion": client.extract_version(html),
        "newStatus": "IN_PROGRESS",
        "note": "Bắt đầu triển khai thiết kế DB"
    })
    assert status == 200
    assert "Đang thực hiện" in html

    status, html, _ = client.post("/WorkTasks/UpdateStatus", {
        "__RequestVerificationToken": client.extract_csrf_token(html),
        "taskId": str(STATE["task_id"]),
        "ExpectedVersion": stale_version,
        "newStatus": "PENDING_REVIEW",
        "note": "Bản gửi từ form cũ",
    })
    assert status == 200 and "Dữ liệu đã thay đổi" in html
    assert "Bản gửi từ form cũ" not in html

    # Move from IN_PROGRESS to PENDING_REVIEW
    token = client.extract_csrf_token(html)
    status, html, _ = client.post("/WorkTasks/UpdateStatus", {
        "__RequestVerificationToken": token,
        "taskId": str(STATE["task_id"]),
        "ExpectedVersion": client.extract_version(html),
        "newStatus": "PENDING_REVIEW",
        "note": "Đã thiết kế xong script SQL, gửi thầy nghiệm thu"
    })
    assert status == 200
    assert "Chờ duyệt" in html
    assert "Đã thiết kế xong script SQL" in html


def test_06_student_cannot_complete_task():
    client = TestClient()
    client.login(STUDENT_USER, STUDENT_PASS)
    # The student has no status form after submitting, so use their own token
    # from a different form and the displayed version from the lecturer's form.
    _, owner_form, _ = client.get(f"/WorkTasks/CreateTask?assignmentId={STATE['assignment_id']}")
    token = client.extract_csrf_token(owner_form)
    lecturer = TestClient()
    lecturer.login(LECTURER_USER, LECTURER_PASS)
    _, html, _ = lecturer.get(f"/WorkTasks/Details/{STATE['task_id']}")
    assert token

    # Student attempts to force COMPLETED
    status, html, _ = client.post("/WorkTasks/UpdateStatus", {
        "__RequestVerificationToken": token,
        "taskId": str(STATE["task_id"]),
        "ExpectedVersion": client.extract_version(html),
        "newStatus": "COMPLETED",
        "note": "Tự động đánh dấu hoàn thành"
    })

    assert status == 200
    assert "Bạn không có quyền thực hiện chuyển trạng thái này" in html
    assert "Tự động đánh dấu hoàn thành" not in html


def test_07_lecturer_approve_task_completed():
    client = TestClient()
    client.login(LECTURER_USER, LECTURER_PASS)
    status, html, _ = client.get(f"/WorkTasks/Details/{STATE['task_id']}")
    token = client.extract_csrf_token(html)
    assert token

    # Lecturer marks as COMPLETED
    status, html, _ = client.post("/WorkTasks/UpdateStatus", {
        "__RequestVerificationToken": token,
        "taskId": str(STATE["task_id"]),
        "ExpectedVersion": client.extract_version(html),
        "newStatus": "COMPLETED",
        "note": "Kiến trúc CSDL rất tốt, đồng ý nghiệm thu"
    })

    assert status == 200
    assert "Đã hoàn thành" in html
    assert "Hoàn thành lúc" in html


def test_08_lecturer_revert_task_to_inprogress():
    client = TestClient()
    client.login(LECTURER_USER, LECTURER_PASS)
    status, html, _ = client.get(f"/WorkTasks/Details/{STATE['task_id']}")
    token = client.extract_csrf_token(html)
    assert token

    # Lecturer reverts to IN_PROGRESS
    status, html, _ = client.post("/WorkTasks/UpdateStatus", {
        "__RequestVerificationToken": token,
        "taskId": str(STATE["task_id"]),
        "ExpectedVersion": client.extract_version(html),
        "newStatus": "IN_PROGRESS",
        "note": "Cần bổ sung thêm chỉ mục index"
    })

    assert status == 200
    assert "Đang thực hiện" in html

    assert "Hoàn thành lúc:" not in html

    # Send through review again before completing it.
    for next_status in ("PENDING_REVIEW", "COMPLETED"):
        status, html, _ = client.post("/WorkTasks/UpdateStatus", {
            "__RequestVerificationToken": client.extract_csrf_token(html),
            "taskId": str(STATE["task_id"]),
            "ExpectedVersion": client.extract_version(html),
            "newStatus": next_status,
        })
        assert status == 200
        assert "Đã cập nhật trạng thái nhiệm vụ sang:" in html
    assert "Hoàn thành lúc:" in html


def test_09_progress_view_calculation():
    client = TestClient()
    client.login(STUDENT_USER, STUDENT_PASS)
    status, html, _ = client.get(f"/WorkTasks/GetProgress?assignmentId={STATE['assignment_id']}")
    assert status == 200
    data = json.loads(html)
    assert data["totalTasks"] > 0, "Total tasks should be > 0"
    assert data["completedTasks"] >= 1, "Completed tasks should be >= 1"
    expected_pct = (Decimal(100) * data["completedTasks"] / data["totalTasks"]).quantize(
        Decimal("0.01"), rounding=ROUND_HALF_UP)
    assert Decimal(str(data["progressPercent"])) == expected_pct
    status, html, _ = client.get(f"/ProgressReports?assignmentId={STATE['assignment_id']}")
    assert status == 200
    assert f'aria-valuenow="{expected_pct:.2f}"' in html


def make_pdf():
    document = bytearray(b"%PDF-1.4\n")
    offsets = []
    for index, data in enumerate((
        b"<< /Type /Catalog /Pages 2 0 R >>",
        b"<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
        b"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] >>",
    ), 1):
        offsets.append(len(document))
        document.extend(f"{index} 0 obj\n".encode() + data + b"\nendobj\n")
    xref = len(document)
    document.extend(b"xref\n0 4\n0000000000 65535 f \n")
    for offset in offsets:
        document.extend(f"{offset:010d} 00000 n \n".encode())
    document.extend(f"trailer\n<< /Size 4 /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n".encode())
    return bytes(document)


def test_10_student_submit_progress_report():
    client = TestClient()
    client.login(STUDENT_USER, STUDENT_PASS)
    status, html, _ = client.get(f"/ProgressReports/Create?assignmentId={STATE['assignment_id']}")
    assert status == 200
    token = client.extract_csrf_token(html)
    assert token

    dummy_pdf = make_pdf()
    fields = {
        "__RequestVerificationToken": token,
        "AssignmentId": str(STATE["assignment_id"]),
        "ReportType": "PROJECT_PROGRESS",
        "Title": "Báo cáo tiến độ tuần 1: Hoàn thành thiết kế hệ thống",
        "PeriodStart": "2026-11-10",
        "PeriodEnd": "2026-11-17",
        "WorkDone": "Đã khảo sát yêu cầu, thiết kế ERD và viết script CSDL",
        "ResultSummary": "Hoàn thành 100% nhiệm vụ tuần",
        "Difficulties": "Không có vướng mắc lớn",
        "NextPlan": "Tiến hành code giao diện và API",
        "CampaignKind": "PROJECT"
    }
    files = {
        "Attachment": ("BaoCao_Tuan1.pdf", dummy_pdf, "application/pdf")
    }

    body, boundary = encode_multipart_form(fields, files)
    status, html, _ = client.post("/ProgressReports/Create", body, is_multipart=True, boundary=boundary)

    assert status == 200
    assert "Đã nộp báo cáo tiến độ thành công" in html

    report_ids = [int(x) for x in re.findall(r'/ProgressReports/Details/(\d+)', html)]
    assert report_ids, "Cannot find created report in ProgressReports Index"
    STATE["report_id"] = max(report_ids)


def test_11_student_edit_submitted_report():
    client = TestClient()
    client.login(STUDENT_USER, STUDENT_PASS)
    status, html, _ = client.get(f"/ProgressReports/Edit/{STATE['report_id']}")
    assert status == 200
    token = client.extract_csrf_token(html)
    assert token

    fields = {
        "__RequestVerificationToken": token,
        "ReportId": str(STATE["report_id"]),
        "ExpectedVersion": client.extract_version(html),
        "AssignmentId": str(STATE["assignment_id"]),
        "ReportType": "PROJECT_PROGRESS",
        "Title": "Báo cáo tiến độ tuần 1: Cập nhật chi tiết thiết kế hệ thống",
        "PeriodStart": "2026-11-10",
        "PeriodEnd": "2026-11-17",
        "WorkDone": "Đã khảo sát yêu cầu, hoàn thiện ERD và bổ sung index",
        "ResultSummary": "Nghiệm thu thành công",
        "Difficulties": "Không có",
        "NextPlan": "Tiến hành code giao diện",
        "Status": "SUBMITTED"
    }
    body, boundary = encode_multipart_form(fields, {})
    status, html, _ = client.post(f"/ProgressReports/Edit/{STATE['report_id']}", body, is_multipart=True, boundary=boundary)

    assert status == 200
    assert "Đã cập nhật báo cáo tiến độ thành công" in html
    assert "Cập nhật chi tiết thiết kế hệ thống" in html
    assert "Hoàn thành thiết kế hệ thống" in html

    fields["Title"] = "Nội dung từ form cũ"
    body, boundary = encode_multipart_form(fields, {})
    status, html, _ = client.post(f"/ProgressReports/Edit/{STATE['report_id']}", body,
                                  is_multipart=True, boundary=boundary)
    assert status == 200 and "Dữ liệu đã thay đổi" in html
    _, html, _ = client.get(f"/ProgressReports/Details/{STATE['report_id']}")
    assert "Cập nhật chi tiết thiết kế hệ thống" in html
    assert "Nội dung từ form cũ" not in html


def test_12_invalid_attachment_rejected():
    client = TestClient()
    client.login(STUDENT_USER, STUDENT_PASS)
    status, html, _ = client.get(f"/ProgressReports/Create?assignmentId={STATE['assignment_id']}")
    token = client.extract_csrf_token(html)

    dummy_exe = b"MZ\x90\x00\x03\x00\x00\x00"
    fields = {
        "__RequestVerificationToken": token,
        "AssignmentId": str(STATE["assignment_id"]),
        "ReportType": "PROJECT_PROGRESS",
        "Title": "Báo cáo thử file sai",
        "PeriodStart": "2026-11-10",
        "PeriodEnd": "2026-11-17",
        "WorkDone": "Thử upload file không hợp lệ",
        "CampaignKind": "PROJECT"
    }
    files = {
        "Attachment": ("malicious.exe", dummy_exe, "application/x-msdownload")
    }

    body, boundary = encode_multipart_form(fields, files)
    status, html, _ = client.post("/ProgressReports/Create", body, is_multipart=True, boundary=boundary)

    assert status == 200 and "Chỉ chấp nhận tệp PDF hoặc DOCX có nội dung đúng định dạng" in html


def test_13_download_report_attachment():
    client = TestClient()
    client.login(STUDENT_USER, STUDENT_PASS)
    status, html, _ = client.get(f"/ProgressReports/Details/{STATE['report_id']}")
    assert status == 200

    m = re.search(r'/ProgressReports/DownloadAttachment/(\d+)', html)
    assert m, "Cannot find attachment download link"
    attachment_id = int(m.group(1))
    STATE["attachment_id"] = attachment_id

    status, content, _ = client.get(f"/ProgressReports/DownloadAttachment/{attachment_id}")
    assert status == 200
    assert "%PDF-" in content


def test_14_lecturer_add_comment_to_report():
    client = TestClient()
    client.login(LECTURER_USER, LECTURER_PASS)
    status, html, _ = client.get(f"/ProgressReports/Details/{STATE['report_id']}")
    assert status == 200
    token = client.extract_csrf_token(html)
    assert token

    # Submit comment
    status, html, _ = client.post("/ProgressReports/Review", {
        "__RequestVerificationToken": token,
        "ReportId": str(STATE["report_id"]),
        "ExpectedVersion": client.extract_version(html),
        "Action": "COMMENT",
        "CommentText": "Tiến độ tuần 1 rất khả quan, tiếp tục duy trì"
    })

    assert status == 200
    assert "Tiến độ tuần 1 rất khả quan" in html
    assert "Đã nộp (Chờ duyệt)" in html  # Status should remain SUBMITTED


def test_15_request_revision_requires_comment():
    client = TestClient()
    client.login(LECTURER_USER, LECTURER_PASS)
    status, html, _ = client.get(f"/ProgressReports/Details/{STATE['report_id']}")
    token = client.extract_csrf_token(html)

    # Empty comment with REQUEST_REVISION
    status, html, _ = client.post("/ProgressReports/Review", {
        "__RequestVerificationToken": token,
        "ReportId": str(STATE["report_id"]),
        "ExpectedVersion": client.extract_version(html),
        "Action": "REQUEST_REVISION",
        "CommentText": ""
    })

    assert status == 200 and "Vui lòng nhập nội dung nhận xét hoặc lý do yêu cầu sửa" in html


def test_16_lecturer_request_revision_with_comment():
    client = TestClient()
    client.login(LECTURER_USER, LECTURER_PASS)
    status, html, _ = client.get(f"/ProgressReports/Details/{STATE['report_id']}")
    token = client.extract_csrf_token(html)

    # Request revision with clear comments
    status, html, _ = client.post("/ProgressReports/Review", {
        "__RequestVerificationToken": token,
        "ReportId": str(STATE["report_id"]),
        "ExpectedVersion": client.extract_version(html),
        "Action": "REQUEST_REVISION",
        "CommentText": "Em cần bổ sung mô tả về các ràng buộc toàn vẹn dữ liệu và Foreign Key."
    })

    assert status == 200
    assert "Yêu cầu chỉnh sửa" in html
    assert "ràng buộc toàn vẹn dữ liệu" in html


def test_17_student_resubmit_after_revision_request():
    client = TestClient()
    client.login(STUDENT_USER, STUDENT_PASS)
    status, html, _ = client.get(f"/ProgressReports/Edit/{STATE['report_id']}")
    assert status == 200
    token = client.extract_csrf_token(html)

    fields = {
        "__RequestVerificationToken": token,
        "ReportId": str(STATE["report_id"]),
        "ExpectedVersion": client.extract_version(html),
        "AssignmentId": str(STATE["assignment_id"]),
        "ReportType": "PROJECT_PROGRESS",
        "Title": "Báo cáo tiến độ tuần 1: Đã bổ sung ràng buộc toàn vẹn",
        "PeriodStart": "2026-11-10",
        "PeriodEnd": "2026-11-17",
        "WorkDone": "Đã bổ sung đầy đủ 14 foreign keys và 6 CHECK constraints theo góp ý của thầy.",
        "ResultSummary": "Hoàn thiện theo nhận xét",
        "Difficulties": "Đã giải quyết",
        "NextPlan": "Bắt đầu code giao diện",
        "Status": "REVISION_REQUESTED"
    }
    body, boundary = encode_multipart_form(fields, {})
    status, html, _ = client.post(f"/ProgressReports/Edit/{STATE['report_id']}", body, is_multipart=True, boundary=boundary)

    assert status == 200
    assert "Đã cập nhật báo cáo tiến độ thành công" in html
    assert "Đã nộp (Chờ duyệt)" in html
    assert "Cập nhật chi tiết thiết kế hệ thống" in html
    assert f'/ProgressReports/DownloadAttachment/{STATE["attachment_id"]}' in html


def test_18_lecturer_approve_report():
    client = TestClient()
    client.login(LECTURER_USER, LECTURER_PASS)
    status, html, _ = client.get(f"/ProgressReports/Details/{STATE['report_id']}")
    token = client.extract_csrf_token(html)

    status, html, _ = client.post("/ProgressReports/Review", {
        "__RequestVerificationToken": token,
        "ReportId": str(STATE["report_id"]),
        "ExpectedVersion": client.extract_version(html),
        "Action": "APPROVE",
        "CommentText": "Báo cáo đã sửa rất chuẩn, đồng ý phê duyệt."
    })

    assert status == 200
    assert "Đã phê duyệt" in html
    assert "đồng ý phê duyệt" in html


def test_19_approved_report_locked_from_editing():
    client = TestClient()
    client.login(STUDENT_USER, STUDENT_PASS)
    status, html, _ = client.get(f"/ProgressReports/Edit/{STATE['report_id']}")
    # Should redirect or reject because report is APPROVED
    assert status in [200, 302]
    if status == 200:
        assert "không có quyền sửa" in html or "báo cáo đã được duyệt" in html


def test_20_access_control_isolation():
    # 1. Student cannot review reports (blocked with 403 / AccessDenied)
    client_student = TestClient()
    client_student.login(STUDENT_USER, STUDENT_PASS)
    _, form, _ = client_student.get(f"/ProgressReports/Create?assignmentId={STATE['assignment_id']}")
    token = client_student.extract_csrf_token(form)
    assert token, "Token missing on report creation page"
    status, _, url = client_student.post("/ProgressReports/Review", {
        "__RequestVerificationToken": token,
        "ReportId": str(STATE["report_id"]),
        "ExpectedVersion": 0,
        "Action": "APPROVE",
        "CommentText": "Sinh viên tự duyệt"
    })
    assert status == 403 or "AccessDenied" in url, f"Student should be forbidden from reviewing, got {status} at {url}"

    # 2. Lecturer who is not assigned cannot view other student's report details
    client_other_lecturer = TestClient()
    status, _, login_url = client_other_lecturer.login(OTHER_USER, OTHER_PASS)
    assert status == 200 and "/Account/Login" not in login_url
    status, _, _ = client_other_lecturer.get(f"/ProgressReports/Details/{STATE['report_id']}")
    assert status in [403, 404], f"Unassigned lecturer should not see private report details, got {status}"
    for path in (f"/ProgressReports/DownloadAttachment/{STATE['attachment_id']}",
                 f"/WorkTasks/Details/{STATE['task_id']}",
                 f"/WorkTasks/GetProgress?assignmentId={STATE['assignment_id']}"):
        assert client_other_lecturer.get(path)[0] in (403, 404), path


if __name__ == "__main__":
    if urllib.parse.urlparse(BASE_URL).hostname not in ("localhost", "127.0.0.1", "::1"):
        sys.exit("Bộ test Sprint 3 chỉ hỗ trợ máy chủ local.")
    if os.environ.get("TEST_ALLOW_WRITES") != "1":
        sys.exit("Bộ test ghi dữ liệu. Chỉ đặt TEST_ALLOW_WRITES=1 khi máy chủ dùng CSDL kiểm thử riêng.")
    tests = [
        ("TC-S3-01", "Giảng viên tạo Mốc công việc (Milestone) mới cho sinh viên", test_01_lecturer_create_milestone),
        ("TC-S3-02", "Ràng buộc kiểm tra hợp lệ thời gian mốc (DueOn >= StartsOn)", test_02_milestone_date_validation),
        ("TC-S3-03", "Tạo nhiệm vụ (Task) mới khởi tạo TODO (US-07)", test_03_create_work_task),
        ("TC-S3-04", "Sinh viên xem chi tiết nhiệm vụ và lịch sử (US-07)", test_04_student_view_task_and_details),
        ("TC-S3-05", "Sinh viên cập nhật trạng thái TODO -> IN_PROGRESS -> PENDING_REVIEW (US-07)", test_05_student_update_task_status_pending_review),
        ("TC-S3-06", "Kiểm soát quyền: Sinh viên KHÔNG thể tự duyệt hoàn thành COMPLETED (US-07)", test_06_student_cannot_complete_task),
        ("TC-S3-07", "Giảng viên hướng dẫn phê duyệt hoàn thành nhiệm vụ COMPLETED (US-07)", test_07_lecturer_approve_task_completed),
        ("TC-S3-08", "Giảng viên chuyển ngược COMPLETED về IN_PROGRESS (tự động xóa completed_at)", test_08_lecturer_revert_task_to_inprogress),
        ("TC-S3-09", "Tính toán và hiển thị tỷ lệ hoàn thành từ view v_s3_assignment_progress (US-14)", test_09_progress_view_calculation),
        ("TC-S3-10", "Sinh viên nộp Báo cáo tiến độ đồ án kèm file PDF (US-08)", test_10_student_submit_progress_report),
        ("TC-S3-11", "Sinh viên chỉnh sửa báo cáo khi đang ở trạng thái SUBMITTED (US-08)", test_11_student_edit_submitted_report),
        ("TC-S3-12", "Chặn tệp đính kèm không đúng định dạng PDF/DOCX (US-08)", test_12_invalid_attachment_rejected),
        ("TC-S3-13", "Tải xuống an toàn tệp đính kèm báo cáo tiến độ (US-08)", test_13_download_report_attachment),
        ("TC-S3-14", "Giảng viên gửi nhận xét (COMMENT) mà không đổi trạng thái báo cáo (US-09)", test_14_lecturer_add_comment_to_report),
        ("TC-S3-15", "Ràng buộc CHECK: Yêu cầu sửa bắt buộc phải nhập nhận xét (US-09)", test_15_request_revision_requires_comment),
        ("TC-S3-16", "Giảng viên yêu cầu chỉnh sửa báo cáo REQUEST_REVISION (US-09)", test_16_lecturer_request_revision_with_comment),
        ("TC-S3-17", "Sinh viên cập nhật báo cáo sau khi có yêu cầu sửa -> chuyển về SUBMITTED (US-08)", test_17_student_resubmit_after_revision_request),
        ("TC-S3-18", "Giảng viên phê duyệt báo cáo tiến độ APPROVED (US-09)", test_18_lecturer_approve_report),
        ("TC-S3-19", "Báo cáo đã APPROVED bị khóa quyền chỉnh sửa đối với sinh viên (US-08/09)", test_19_approved_report_locked_from_editing),
        ("TC-S3-20", "Phân quyền và cô lập dữ liệu: Người ngoài phân công không thể xét duyệt", test_20_access_control_isolation),
    ]

    print("======================================================================")
    print("CHẠY BỘ KIỂM THỬ TỰ ĐỘNG SPRINT 3 (US-07, US-08, US-09, US-14)")
    print("======================================================================")

    for test_id, desc, fn in tests:
        run_test(test_id, desc, fn)

    print("\n======================================================================")
    print(f"KẾT QUẢ TỔNG HỢP: {len(passed_tests)}/{len(tests)} TEST CASES ĐẠT (PASS)")
    if failed_tests:
        print(f"CÁC TEST THẤT BẠI: {len(failed_tests)}")
        for fid, fdesc, ferr in failed_tests:
            print(f"- [{fid}] {fdesc}: {ferr}")
        sys.exit(1)
    else:
        print("Tất cả kịch bản Sprint 3 trong lần chạy này đã ĐẠT HOÀN HÀO.")
        sys.exit(0)
