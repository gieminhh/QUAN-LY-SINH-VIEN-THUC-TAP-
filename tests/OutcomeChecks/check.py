"""HTTP workflow on a fresh disposable local database. See docs/OUTCOMES.md."""
import os, re, sys, hmac, hashlib, json, uuid, urllib.request, urllib.error, io, zipfile
from pathlib import Path

sys.path.insert(0,str(Path(__file__).resolve().parents[2]))
from run_acceptance_tests_sprint3 import TestClient, BASE_URL, make_pdf, encode_multipart_form

if not BASE_URL.startswith("http://127.0.0.1:") or os.getenv("TEST_ALLOW_WRITES")!="1":
    raise SystemExit("Disposable local server required")
def login(role):
    c=TestClient()
    status,_,url=c.login("demo_prj36_"+role,os.environ["TEST_STUDENT_PASS"])
    assert status==200 and "/Account/Login" not in url, (role,url)
    return c
def page(c,url):
    status,body,path=c.get(url)
    assert status==200 and "AccessDenied" not in path,(url,status,body[:200])
    return body
def post(c,path,expected=200,**values):
    token=c.extract_csrf_token(page(c,"/"))
    if not token:token=c.extract_csrf_token(page(c,"/Inbox"))
    assert token
    payload=list(values.items())+[("__RequestVerificationToken",token)]
    data=[(k,x) for k,v in payload for x in (v if isinstance(v,list) else [v])]
    st,html,url=c.post(path,data)
    assert st==expected and "AccessDenied" not in url,(path,st,url,html[:300])
    print("PASS",path,st)
    return html
admin,gv,sv,dn=map(login,("admin","gv","sv","dn"))
for client in (admin,gv,sv,dn):
    page(client,"/Outcomes");page(client,"/Outcomes/Details/3");page(client,"/Inbox")
assert dn.get("/Outcomes/Details/1")[0]==404
assert sv.post("/Outcomes/GradeAction/3",{})[0]==400
suffix=uuid.uuid4().hex[:8]
criteria="Phân tích|60|10\nKết quả|40|5"
post(admin,"/Outcomes/Rubric/3",400,name="Bad",audience="GV",criteria="X|80|10")
def rubric(id,role,client):
    name=role+suffix
    post(admin,f"/Outcomes/Rubric/{id}",name=name,audience=role,criteria=criteria)
    text=page(client,f"/Outcomes/Details/{id}")
    section=text.split(name+"</summary>")[-1].split("</details>")[0]
    return re.search(r'name="rubricId" value="(\d+)"',section).group(1)
def evaluate(client,id,r,marks,expected=200):
    return post(client,f"/Outcomes/Evaluate/{id}",expected,rubricId=r,marks=marks,feedback="Nhận xét "+suffix)
teacher=rubric(3,"GV",gv)
mentor=rubric(3,"DN",dn)
evaluate(gv,3,teacher,[11,5],400)
evaluate(gv,3,teacher,[8,4])
evaluate(dn,3,mentor,[10,5])
assert "Nhận xét "+suffix not in page(sv,"/Outcomes/Details/3")
assert "8.80" in post(admin,"/Outcomes/GradeAction/3",actionName="publish",weight=60).replace(",",".")
assert "Nhận xét "+suffix in page(sv,"/Outcomes/Details/3")
post(sv,"/Outcomes/GradeAction/3",actionName="appeal",note="Xem lại")
post(admin,"/Outcomes/GradeAction/3",400,actionName="resolve",note="Chưa chấm")
evaluate(gv,3,teacher,[9,5])
post(admin,"/Outcomes/GradeAction/3",actionName="resolve",note="Đã điều chỉnh")
post(admin,"/Outcomes/GradeAction/3",actionName="lock")
evaluate(gv,3,teacher,[10,5],400)
post(sv,"/Outcomes/Review/3",rating=5,employment="HIRED",comment="Tốt")
post(dn,"/Outcomes/Attend/3",day="2026-11-30",present="true",note="Có mặt")
when="2026-11-29T08:00"
post(admin,"/Outcomes/Defense/1",400,reviewer=4,chair=601,secretary=602,startsAt=when,room="P1")
post(admin,"/Outcomes/Defense/1",reviewer=603,chair=601,secretary=602,startsAt=when,room="P1")
post(admin,"/Outcomes/Defense/3",400,reviewer=603,chair=601,secretary=602,startsAt=when,room="P2")
post(admin,"/Outcomes/Minutes/1",note="Biên bản "+suffix)
post(admin,"/Inbox/Announce",campaignId=5,students="SV_DEMO_PRJ36",message=suffix)
assert suffix in page(sv,"/Inbox") and suffix not in page(dn,"/Inbox")
assert "Evaluation" in page(admin,"/Inbox/Audit")
result=post(admin,"/Matching/Run/3",preferences="701 601 602\n702 601 602",priorities="601 702 701\n602 701 702")
assert "1 cặp bất ổn" in result and "0 cặp bất ổn" in result
run=re.search(r'name="replay" value="(\d+)"',result).group(1)
post(admin,"/Matching/Run/3",replay=run)
post(admin,"/Matching/Run/3",400,preferences="701 601\n702 601",locked="701 601\n702 601")
with admin.opener.open(BASE_URL+"/Outcomes?format=xlsx") as response:
    with zipfile.ZipFile(io.BytesIO(response.read())) as book:
        assert len([f for f in book.namelist() if re.match("xl/worksheets/sheet[0-9]+.xml$",f)])==4
        assert suffix in book.read("xl/sharedStrings.xml").decode()
print("PASS Excel and role scopes")
for kind in ("FINAL","INTERNSHIP_PROGRESS"):
    fields=dict(AssignmentId=3,ReportType=kind,Title="E2E "+kind+suffix,PeriodStart="2026-11-20",PeriodEnd="2026-11-21",
        WorkDone="Kiểm tra báo cáo",ResultSummary="https://example.test/evidence",CampaignKind="INTERNSHIP",MilestoneId=10,
        __RequestVerificationToken=sv.extract_csrf_token(page(sv,"/ProgressReports/Create?assignmentId=3")))
    body,boundary=encode_multipart_form(fields,{"Attachment":("test.pdf",make_pdf(),"application/pdf")})
    st,html,_=sv.post("/ProgressReports/Create",body,True,boundary)
    assert st==200 and fields["Title"] in html and "/ProgressReports/Details/" in html,(st,html[:300])
    rid=max(map(int,re.findall(r'/ProgressReports/Details/(\d+)',html)))
    details=page(gv,f"/ProgressReports/Details/{rid}")
    assert fields["Title"] in details
    version=re.search(r'name="version"><option value="(\d+)"',details).group(1)
    post(gv,f"/ProgressReports/Discuss/{rid}",400,version=1,message="stale")
    assert suffix in post(gv,f"/ProgressReports/Discuss/{rid}",version=version,message="Ý kiến "+suffix)
    assert "Ý kiến "+suffix in page(sv,f"/ProgressReports/Details/{rid}")
print("PASS staged reports, attachments, discussion and final submission")
delivery=str(uuid.uuid4())
body=json.dumps({"repository":{"full_name":"fixture/repo"},"commits":[{"id":uuid.uuid4().hex+"abcdabcd","author":{"username":"fixture"}}]}).encode()
def push(key):
    req=urllib.request.Request(BASE_URL+"/GitHub/Webhook",data=body,headers={"X-GitHub-Event":"push","X-GitHub-Delivery":delivery,
        "X-Hub-Signature-256":"sha256="+hmac.new(key,body,hashlib.sha256).hexdigest(),"Content-Type":"application/json"})
    try:return urllib.request.urlopen(req).status
    except urllib.error.HTTPError as e:return e.code
assert push(b"invalid")==401
for _ in range(2):assert push(b"local-fixture-only-not-a-real-secret")==204
print("PASS webhook verification and replay")
html=post(admin,'/Matching/Publish/3',runId=1)
assert 'Đã phân công' in html
post(admin,'/Matching/Publish/3',404,runId=1)
assert "Đã cập nhật điểm" in page(sv,"/Inbox")
post(admin,'/Campaigns/ChangeStatus/5',newStatus='CLOSED')
post(sv,'/Outcomes/GradeAction/3',400,actionName='appeal',note='X')
post(admin,'/Campaigns/ChangeStatus/5',newStatus='ARCHIVED')
post(admin,'/Campaigns/ChangeStatus/5',400,newStatus='OPEN')
assert "Hồ sơ chỉ đọc" in page(sv,'/Outcomes/Details/3')

post(admin,'/Outcomes/Transfer/803',400,mentorId=9999,reason='Sai đơn vị')
assert 'Mentor B' in post(admin,'/Outcomes/Transfer/803',mentorId=2,reason='Chuyển đơn vị')
assert 'Rút' in post(admin,'/Outcomes/Transfer/803',reason='Rút khỏi đợt')
assert dn.get('/Outcomes/Details/803')[0]==404
print('PASS transfer, withdrawal and mentor revocation')
