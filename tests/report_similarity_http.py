"""HTTP checks only against the disposable issue19 app (127.0.0.1:5119).

Start it against issue19_tests:33319 with provider disabled and WebhookSecret='s'*32.
Run after ReportSimilarityChecks. Uses no external Python packages or provider requests.
"""
import hashlib
import hmac
import http.cookiejar
import json
import subprocess
import urllib.error
import urllib.parse
import urllib.request
from html import unescape
from html.parser import HTMLParser

BASE = "http://127.0.0.1:5119"
passed = 0


def check(ok, message):
    global passed
    assert ok, message
    passed += 1
    print("PASS", message)


class Form(HTMLParser):
    def __init__(self, body):
        super().__init__()
        self.inputs, self.campaigns = {}, []
        self.selected = None
        self.feed(body)

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag == "input" and attrs.get("name"):
            self.inputs.setdefault(attrs["name"], attrs.get("value", ""))
        if tag == "select":
            self.selected = attrs.get("name")
        if tag == "option" and self.selected == "CampaignId" and attrs.get("value"):
            self.campaigns.append(attrs["value"])

    def handle_endtag(self, tag):
        if tag == "select":
            self.selected = None


class Client:
    def __init__(self, user=None):
        self.opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
        if user:
            _, body, _ = self.get("/Account/Login")
            code, _, url = self.post("/Account/Login", {"UserName": "test19-" + user, "Password": "Test19@123", "__RequestVerificationToken": Form(body).inputs["__RequestVerificationToken"]})
            check(code == 200 and "/Account/Login" not in url, "login as " + user)

    def request(self, path, data=None, headers=None):
        try:
            with self.opener.open(urllib.request.Request(BASE + path, data=data, headers=headers or {}), timeout=30) as response:
                return response.status, response.read().decode("utf-8", errors="replace"), response.url
        except urllib.error.HTTPError as error:
            return error.code, error.read().decode("utf-8", errors="replace"), error.url

    def get(self, path):
        return self.request(path)

    def post(self, path, fields):
        return self.request(path, urllib.parse.urlencode(fields).encode(), {"Content-Type": "application/x-www-form-urlencoded"})


anonymous = Client()
check("/Account/Login" in anonymous.get("/ReportSimilarity")[2], "anonymous visitors must authenticate")
student = Client("s1")
code, body, _ = student.get("/ReportSimilarity")
check(code == 200 and "chưa được cấu hình" in unescape(body) and 'href="/ReportSimilarity"' in body, "optional provider state and sidebar render")
code, body, _ = student.get("/ReportSimilarity/Upload")
form = Form(body)
check(code == 200 and form.campaigns and 'accept=".pdf,.docx"' in body, "authorized PDF/Word upload form renders")

# Minimal PDF with a correct cross-reference offset; fictional content only.
pdf = "%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\n"
offset = len(pdf)
pdf += f"xref\n0 2\n0000000000 65535 f \n0000000009 00000 n \ntrailer\n<< /Root 1 0 R /Size 2 >>\nstartxref\n{offset}\n%%EOF\n"
fields = {"CampaignId": form.campaigns[0], "Title": "HTTP <script>untrusted-title</script>", "HasDocumentRights": "true", "AllowExternalScan": "false", "__RequestVerificationToken": form.inputs["__RequestVerificationToken"]}
boundary = "issue19HttpFixtureBoundary"
parts = [f'--{boundary}\r\nContent-Disposition: form-data; name="{key}"\r\n\r\n{value}\r\n'.encode() for key, value in fields.items()]
parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="File"; filename="http-report.pdf"\r\nContent-Type: application/pdf\r\n\r\n{pdf}\r\n--{boundary}--\r\n'.encode())
code, body, url = student.request("/ReportSimilarity/Upload", b"".join(parts), {"Content-Type": "multipart/form-data; boundary=" + boundary})
check(code == 200 and "/ReportSimilarity/Details/" in url, "multipart upload stores private report")
report_id = int(urllib.parse.urlparse(url).path.rsplit("/", 1)[1])
check("<script>untrusted-title</script>" not in body and "&lt;script&gt;" in body, "report title renders as text")
check("0.00%" not in body and "0,00%" not in body, "unconfigured and unscanned report has no fabricated score")
check(student.get(f"/ReportSimilarity/Download/{report_id}")[1].startswith("%PDF-1.4"), "owner downloads stored PDF")
outsider = Client("unscoped")
check(outsider.get(f"/ReportSimilarity/Details/{report_id}")[0] == 404 and outsider.get(f"/ReportSimilarity/Download/{report_id}")[0] == 404, "out-of-scope manager cannot read or download")
teacher = Client("gv")
check(teacher.get(f"/ReportSimilarity/Details/{report_id}")[0] == 200, "assigned supervisor can view report")
check(student.post(f"/ReportSimilarity/Permission/{report_id}", {"revision": "0", "allow": "true"})[0] == 400, "permission action requires antiforgery token")
form = Form(body)
code, body, _ = student.post(f"/ReportSimilarity/Permission/{report_id}", {"revision": "0", "allow": "true", "__RequestVerificationToken": form.inputs["__RequestVerificationToken"]})
check(code == 200 and "đã cho phép" in unescape(body), "owner grants sending permission through form")
token = Form(body).inputs["__RequestVerificationToken"]
code, body, _ = student.post(f"/ReportSimilarity/Start/{report_id}", {"consent": "true", "__RequestVerificationToken": token})
check(code == 200 and "tài liệu chưa được gửi ra ngoài" in unescape(body), "disabled provider blocks outbound scan through HTTP")

# Use an existing queued sandbox fixture created only by the mocked integration checks.
row = subprocess.check_output(["/usr/local/mysql/bin/mysql", "--no-defaults", "--protocol=TCP", "--host=127.0.0.1", "--port=33319", "--user=root", "--batch", "--skip-column-names", "issue19_tests", "-e", "SELECT Id, ReportId FROM report_similarity_scans WHERE Status='QUEUED' AND IsSandbox=1 ORDER BY CreatedAt LIMIT 1;"], text=True).strip()
scan_id, scanned_report = row.split("\t")
payload = {"status": 0, "scannedDocument": {"scanId": scan_id}, "results": {"score": {"aggregatedScore": 42.5}, "internet": [{"title": "<script>unsafe-source</script>", "url": "javascript:alert(1)", "introduction": "<img onerror=bad>", "matchedWords": 5}, {"title": "Source", "url": "https://example.test/source", "matchedWords": 10}]}}
path = f"/api/report-similarity/copyleaks/{scan_id}/completed"
headers = {"Content-Type": "application/json", "X-Copyleaks-Token": "forged"}
check(anonymous.request(path, json.dumps(payload).encode(), headers)[0] == 401, "forged callback rejected without user cookie")
headers["X-Copyleaks-Token"] = hmac.new(b"s" * 32, scan_id.encode(), hashlib.sha256).hexdigest()
check(anonymous.request(path, json.dumps(payload).encode(), headers)[0] == 200, "signed callback accepted without browser session")
code, body, _ = student.get(f"/ReportSimilarity/Details/{scanned_report}")
check(code == 200 and ("42.50%" in body or "42,50%" in body) and "dữ liệu mô phỏng" in unescape(body), "stored sandbox score is visibly labeled simulated")
check("javascript:" not in body and "<script>unsafe-source</script>" not in body and "<img onerror=bad>" not in body and "https://example.test/source" in body, "provider content is encoded and unsafe links are not rendered")
check(anonymous.request(path, b"{}", headers)[0] == 400, "malformed completed payload rejected")
print(f"All {passed} report-similarity HTTP checks passed.")
