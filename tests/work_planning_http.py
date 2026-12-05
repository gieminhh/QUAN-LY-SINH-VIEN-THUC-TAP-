"""HTTP checks against ONLY the disposable issue38 app at 127.0.0.1:5138.

Run after WorkPlanningChecks; app must use 127.0.0.1:33338/issue38_tests.
Python standard library only. Creates a test milestone, weekly plan and task.
"""
import http.cookiejar
import re
import subprocess
import urllib.error
import urllib.parse
import urllib.request
from html import unescape
from html.parser import HTMLParser

BASE = "http://127.0.0.1:5138"
passed = 0


def check(ok, message):
    global passed
    assert ok, message
    passed += 1
    print("PASS", message)


class Form(HTMLParser):
    def __init__(self, body):
        super().__init__()
        self.fields = {}
        self.feed(body)

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag == "input" and attrs.get("name"):
            self.fields.setdefault(attrs["name"], attrs.get("value", ""))


class Client:
    def __init__(self, user=None):
        self.opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
        if user:
            _, body, _ = self.get("/Account/Login")
            code, _, url = self.post("/Account/Login", {"UserName": "test38-" + user, "Password": "Test38@123", "__RequestVerificationToken": Form(body).fields["__RequestVerificationToken"]})
            check(code == 200 and "/Account/Login" not in url, "login as " + user)

    def request(self, path, data=None):
        try:
            with self.opener.open(urllib.request.Request(BASE + path, data=data, headers={"Content-Type": "application/x-www-form-urlencoded"} if data is not None else {}), timeout=30) as response:
                return response.status, response.read().decode(), response.url
        except urllib.error.HTTPError as error:
            return error.code, error.read().decode(errors="replace"), error.url

    def get(self, path):
        return self.request(path)

    def post(self, path, fields):
        return self.request(path, urllib.parse.urlencode(fields).encode())


def sql(query):
    return subprocess.check_output(["/usr/local/mysql/bin/mysql", "--no-defaults", "--protocol=TCP", "--host=127.0.0.1", "--port=33338", "--user=root", "--batch", "--skip-column-names", "issue38_tests", "-e", query], text=True).strip()


campaign = sql("SELECT id FROM campaigns WHERE code='TEST38';")
anonymous = Client()
check("/Account/Login" in anonymous.get("/WorkPlanning")[2], "anonymous visitor must authenticate")
teacher = Client("gv")
root = f"?campaignId={campaign}&studentId=test38-s1"
code, body, _ = teacher.get("/WorkPlanning" + root)
check(code == 200 and "Tạo kế hoạch tuần" in body and "Tạo milestone" in body, "supervisor board and create actions render")
code, body, _ = teacher.get("/WorkPlanning/Milestone" + root)
check(code == 200 and 'name="ExpectedResult"' in body and 'name="DueOn"' in body, "milestone create form has outcome and deadline")
fields = Form(body).fields
fields.update(Title="HTTP milestone", ExpectedResult="HTTP outcome <script>unsafe</script>", Description="HTTP description", StartsOn="2026-12-01", DueOn="2026-12-31")
check(teacher.post("/WorkPlanning/Milestone", {k: v for k, v in fields.items() if k != "__RequestVerificationToken"})[0] == 400, "milestone mutation requires antiforgery token")
code, body, url = teacher.post("/WorkPlanning/Milestone", fields)
check(code == 200 and "HTTP milestone" in body and "/Milestone" not in url, "supervisor creates milestone through POST and redirect")
check("<script>unsafe</script>" not in body and "&lt;script&gt;" in body, "untrusted outcome is encoded on board")
milestone = sql("SELECT Id FROM work_milestones WHERE Title='HTTP milestone' ORDER BY Id DESC LIMIT 1;")
code, body, _ = teacher.get("/WorkPlanning/Milestone" + root + "&weekly=true")
weekly = Form(body).fields
weekly.update(Title="HTTP weekly plan", ExpectedResult="Weekly deliverables", StartsOn="2026-12-18")
weekly.pop("DueOn", None)
code, body, _ = teacher.post("/WorkPlanning/Milestone", weekly)
check(code == 200 and "HTTP weekly plan" in body and "14/12/2026" in body and "20/12/2026" in body, "weekly form calculates a complete calendar week without posted deadline")

code, body, _ = teacher.get(f"/WorkPlanning/TaskForm?milestoneId={milestone}")
check(code == 200 and "test38-s1" in body and 'name="MilestoneId"' in body, "task form identifies executor and scoped milestone")
task_fields = Form(body).fields
task_fields.update(MilestoneId=milestone, Title="HTTP task", Description="Task description", ExpectedResult="Verified deliverable", StartsOn="2026-12-01", DueOn="2026-12-06")
missing_deadline = dict(task_fields)
missing_deadline.pop("DueOn")
code, body, url = teacher.post("/WorkPlanning/TaskForm", missing_deadline)
check(code == 200 and "/TaskForm" in url and 'validation-summary-errors' in body, "omitted task deadline does not create a task")
bad_range = dict(task_fields, DueOn="2027-01-02")
code, body, url = teacher.post("/WorkPlanning/TaskForm", bad_range)
check(code == 200 and "/TaskForm" in url and "Lịch nhiệm vụ phải nằm trong" in unescape(body), "task cannot exceed milestone through forged form")
code, body, url = teacher.post("/WorkPlanning/TaskForm", task_fields)
check(code == 200 and "/WorkPlanning/Details/" in url and "Verified deliverable" in body, "task creation renders executor, expected result and deadline")
task_id = urllib.parse.urlparse(url).path.rsplit("/", 1)[1]

student = Client("s1")
code, body, _ = student.get(f"/WorkPlanning/Details/{task_id}")
check(code == 200 and "HTTP task" in body and "Sửa nhiệm vụ" not in body, "student reads assigned task without edit actions")
check("/Account/AccessDenied" in student.get(f"/WorkPlanning/TaskForm/{task_id}")[2], "student cannot open lecturer edit route")
other_student = Client("s2")
check(other_student.get(f"/WorkPlanning/Details/{task_id}")[0] == 404, "another student cannot read task")
outsider = Client("other")
check(outsider.get(f"/WorkPlanning/Details/{task_id}")[0] == 404 and outsider.get(f"/WorkPlanning/TaskForm?milestoneId={milestone}")[0] == 404, "unrelated lecturer cannot read task or open assignment form")
manager = Client("manager")
code, body, _ = manager.get("/WorkPlanning" + root)
check(code == 200 and "HTTP task" in body and "Tạo kế hoạch tuần" not in body, "scoped manager can inspect work without write controls")

code, body, _ = teacher.get(f"/WorkPlanning/TaskForm/{task_id}")
editing = Form(body).fields
editing.update(MilestoneId=milestone, Title="HTTP task approved", Description="Verified", ExpectedResult="Verified deliverable", StartsOn="2026-12-01", DueOn="2026-12-06", Status="COMPLETED", Reason="Đã xem kết quả")
code, body, url = teacher.post("/WorkPlanning/TaskForm", editing)
check(code == 200 and "/Details/" in url and "Hoàn thành" in unescape(body) and "Hoàn thành lúc" in body, "supervisor completes task with timestamp and history")
code, body, url = teacher.post("/WorkPlanning/TaskForm", editing)
check(code == 200 and "/TaskForm" in url and "Biểu mẫu đã cũ" in unescape(body), "stale edit is rejected through HTTP")
print(f"All {passed} work-planning HTTP checks passed.")
