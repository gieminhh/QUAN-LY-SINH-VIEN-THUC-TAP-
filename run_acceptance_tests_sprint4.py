"""Read-only HTTP smoke checks for SP4; point at an isolated test server."""
import os
import urllib.parse
from run_acceptance_tests_sprint3 import TestClient, BASE_URL

def main():
    if urllib.parse.urlparse(BASE_URL).hostname not in ("localhost", "127.0.0.1", "::1"):
        raise SystemExit("Use a local test server.")
    client = TestClient()
    _, _, url = client.login(os.environ.get("TEST_STUDENT_USER", "demo_prj36_sv"), os.environ["TEST_STUDENT_PASS"])
    assert "/Account/Login" not in url, "Login failed; check isolated fixture credentials."
    assignment = int(os.environ.get("TEST_INTERNSHIP_ASSIGNMENT_ID", "3"))
    for path in ["/InternshipTracking", f"/InternshipTracking/Details/{assignment}",
                 f"/InternshipTracking/Plan?assignmentId={assignment}", f"/InternshipTracking/Meeting?assignmentId={assignment}",
                 f"/ProgressReports?assignmentId={assignment}", f"/ProgressReports/Create?assignmentId={assignment}"]:
        status, _, url = client.get(path)
        assert status == 200 and "/Account/Login" not in url, (path, status, url)
        print("PASS rendered", path)
    status, _, _ = client.get("/InternshipTracking/Details/999999")
    assert status == 404
    print("PASS unknown assignment returns 404")

if __name__ == "__main__":
    main()
