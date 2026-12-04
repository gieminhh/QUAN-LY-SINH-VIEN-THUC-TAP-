"""HTTP checks against ONLY the disposable issue37 app at 127.0.0.1:5137.

Run after AssignmentChangeChecks fixtures; the app must use issue37_tests on port 33337.
Uses Python's standard library. Creates and reviews one additional test request.
"""
import http.cookiejar
import re
import urllib.error
import urllib.parse
import urllib.request
from html.parser import HTMLParser
from html import unescape

BASE = "http://127.0.0.1:5137"
PASSED = 0


class Form(HTMLParser):
    def __init__(self, body):
        super().__init__()
        self.inputs, self.options = {}, {}
        self.select, self.option = None, None
        self.feed(body)

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag == "input" and attrs.get("name"):
            self.inputs[attrs["name"]] = attrs.get("value", "")
        if tag == "select":
            self.select = attrs.get("name")
        if tag == "option":
            self.option = [attrs.get("value", ""), ""]

    def handle_data(self, text):
        if self.option is not None:
            self.option[1] += text

    def handle_endtag(self, tag):
        if tag == "option" and self.option is not None:
            self.options.setdefault(self.select, []).append(self.option)
            self.option = None
        if tag == "select":
            self.select = None


def check(ok, message):
    global PASSED
    assert ok, message
    PASSED += 1
    print("PASS", message)


class Client:
    def __init__(self, user=None):
        self.opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
        if user:
            _, body, _ = self.get("/Account/Login")
            token = Form(body).inputs["__RequestVerificationToken"]
            code, body, url = self.post("/Account/Login", {"UserName": "test37-" + user, "Password": "Test37@123", "__RequestVerificationToken": token})
            check(code == 200 and "/Account/Login" not in url, "login as " + user)

    def request(self, path, data=None, headers=None):
        try:
            with self.opener.open(urllib.request.Request(BASE + path, data=data, headers=headers or {}), timeout=30) as response:
                return response.status, unescape(response.read().decode("utf-8", errors="replace")), response.url
        except urllib.error.HTTPError as error:
            return error.code, unescape(error.read().decode("utf-8", errors="replace")), error.url

    def get(self, path):
        return self.request(path)

    def post(self, path, fields, document=False):
        if not document:
            return self.request(path, urllib.parse.urlencode(fields).encode(), {"Content-Type": "application/x-www-form-urlencoded"})
        boundary = "issue37TestBoundary"
        parts = []
        for key, value in fields.items():
            parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="{key}"\r\n\r\n{value}\r\n'.encode())
        parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="Document"; filename="http-proof.pdf"\r\nContent-Type: application/pdf\r\n\r\n%PDF-1.4\nHTTP fixture\n%%EOF\r\n--{boundary}--\r\n'.encode())
        return self.request(path, b"".join(parts), {"Content-Type": "multipart/form-data; boundary=" + boundary})


anonymous = Client()
_, _, url = anonymous.get("/AssignmentChanges")
check("/Account/Login" in url, "anonymous visitors must authenticate")
student = Client("s1")
code, body, _ = student.get("/AssignmentChanges")
check(code == 200 and "Yêu cầu đổi đề tài" in body and 'href="/AssignmentChanges"' in body, "list and sidebar render for student")
code, body, _ = student.get("/AssignmentChanges/Create?kind=INTERNSHIP_PLACE")
check(code == 200 and 'name="TargetValueId"' in body, "internship place form renders")
code, body, _ = student.get("/AssignmentChanges/Create?kind=TOPIC")
check(code == 200 and 'name="TargetGroupId"' in body, "topic and group form render")
form = Form(body)
target = next(value for value, text in form.options["TargetValueId"] if "TEST37_NEW" in text or "TEST37_OLD" in text)
fields = {key: form.inputs[key] for key in ("Kind", "SourceId", "__RequestVerificationToken")}
fields.update(TargetValueId=target, Reason="Đổi đề tài qua form HTTP", TargetGroupId="")
code, _, _ = student.post("/AssignmentChanges/Create", {k: v for k, v in fields.items() if k != "__RequestVerificationToken"})
check(code == 400, "missing antiforgery token rejected")
code, body, url = student.post("/AssignmentChanges/Create", fields, document=True)
check(code == 200 and "/AssignmentChanges/Details/" in url and "Chờ duyệt" in body, "multipart submission redirects to pending details")
request_id = int(urllib.parse.urlparse(url).path.rsplit("/", 1)[1])
code, content, _ = student.get(f"/AssignmentChanges/Download/{request_id}")
check(code == 200 and content.startswith("%PDF-1.4"), "owner downloads supporting PDF")
unrelated = Client("outsider")
check(unrelated.get(f"/AssignmentChanges/Details/{request_id}")[0] == 404 and unrelated.get(f"/AssignmentChanges/Download/{request_id}")[0] == 404, "out-of-scope manager cannot view or download request")
lecturer = Client("gv")
code, body, _ = lecturer.get(f"/AssignmentChanges/Details/{request_id}")
check(code == 200 and "Duyệt và áp dụng" in body, "assigned lecturer sees review form")
form = Form(body)
fields = {key: form.inputs[key] for key in ("revision", "__RequestVerificationToken")}
fields.update(decision="REJECT", comment="")
code, body, _ = lecturer.post(f"/AssignmentChanges/Review/{request_id}", fields)
check(code == 200 and "Khi từ chối cần nhập lý do" in body and "Chờ duyệt" in body, "rejection without a reason preserves pending request")
form = Form(body)
fields.update(__RequestVerificationToken=form.inputs["__RequestVerificationToken"], decision="APPROVE", comment="Đã kiểm tra minh chứng")
code, body, _ = lecturer.post(f"/AssignmentChanges/Review/{request_id}", fields)
check(code == 200 and "Đã duyệt" in body and "Hiệu lực thay đổi" in body and 'value="APPROVE"' not in body, "approval renders history and effective time and removes decision buttons")
print(f"All {PASSED} HTTP checks passed.")
