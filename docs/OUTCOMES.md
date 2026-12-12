# Bàn giao chức năng CNPM · #42–#76

Áp dụng cho nhánh `codex/cnpm-remaining-issues` phát triển từ bản CNPM trên máy, dùng `student_assignments`, `student_profiles` và `lecturer_profiles`. Nhánh main có mô hình khác. Không trộn trực tiếp migration giữa hai nhánh.

## Cài đặt

Dùng .NET 10 và MySQL 8. Bản local đã có migration 006 chỉ cần sao lưu rồi chạy `database/migrations/007_outcomes.sql`. Migration bổ sung 13 bảng có tiền tố `prj_` và hai loại báo cáo. Không nhập lại SQL demo trên dữ liệu đang dùng.

Với máy mới, tạo schema trống với utf8mb4_unicode_ci. Ví dụ Bash dưới đây dùng tài khoản MySQL đã cấu hình qua login path và tên CSDL mới. Lệnh CREATE sẽ dừng nếu trùng tên. Thư mục chạy là gốc dự án.

```bash
set -e
mysql -e 'CREATE DATABASE prj36_outcomes_test CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci'
mysql prj36_outcomes_test < database/ql_thuctap_doan_demo.sql
for f in database/migrations/00[1-7]*.sql; do mysql prj36_outcomes_test < "$f"; done
mysql prj36_outcomes_test < tests/OutcomeChecks/fixture.sql
dotnet restore InternshipManagement.slnx
dotnet build InternshipManagement.Web
```

Đặt `ConnectionStrings__DefaultConnection` qua biến môi trường trỏ tới 127.0.0.1, schema trên và tài khoản MySQL local của bạn. Chỉ chạy fixture trên database thử nghiệm. Lệnh chuẩn bị HTTP đặt lại mật khẩu các tài khoản mẫu.

```bash
export SPRINT4_CHECKS_MYSQL="$ConnectionStrings__DefaultConnection"
dotnet run --project tests/Sprint4Checks -- --prepare-http
export Database__SeedDemoData=false ASPNETCORE_ENVIRONMENT=Development
export GitHub__Repository=fixture/repo GitHub__WebhookSecret=local-fixture-only-not-a-real-secret
export Mail__NotificationsEnabled=true Mail__PickupOnly=true Mail__From=school@example.test
dotnet publish InternshipManagement.Web -c Release -o ./output/cnpm-demo
dotnet ./output/cnpm-demo/InternshipManagement.Web.dll --contentRoot "$PWD/output/cnpm-demo" --urls http://127.0.0.1:5098
```

Dùng các tài khoản `demo_prj36_admin`, `demo_prj36_sv`, `demo_prj36_gv`, `demo_prj36_dn`, mật khẩu fixture `Sprint4@Test2026`. Dữ liệu kiểm thử có hai đợt chính #3, #5 và đợt #8 dành cho rút/chuyển. Dải ngày mẫu 2026–2028. Chỉ mở demo trên loopback.

## Kiểm thử

Ở terminal khác, đặt lại hai biến kết nối như trên. Bộ HTTP ghi dữ liệu, chốt điểm và lưu trữ một đợt. Dùng schema mẫu mới cho mỗi lượt. Chạy Sprint 4 service trên bản sao riêng vì bài cuối đóng đợt.

```bash
export TEST_BASE_URL=http://127.0.0.1:5098 TEST_ALLOW_WRITES=1
export TEST_STUDENT_PASS='Sprint4@Test2026' TEST_LECTURER_PASS='Sprint4@Test2026' TEST_OTHER_PASS='Sprint4@Test2026'
python3 run_acceptance_tests_sprint3.py
python3 run_acceptance_tests_sprint4.py
dotnet run --project tests/Sprint3Checks
dotnet run --project tests/OutcomeChecks
python3 tests/OutcomeChecks/check.py
```

Với CSDL thử riêng, `SPRINT3_CHECKS_MYSQL` bật kiểm tra chỉ đọc với phân công có nhiệm vụ và báo cáo. `dotnet run --project tests/Sprint4Checks` cần `SPRINT4_CHECKS_MYSQL`, một tài khoản mentor và đợt còn mở bao phủ tuần trước. Kiểm tra OAuth dùng HTTP handler giả lập, không gửi token ra mạng. Webhook thử gửi cùng một delivery hai lần, kiểm tra `prj_pushcommit` chỉ có một dòng. Email thử ghi vào `App_Data/NoticeOutbox`. Bản publish loại cấu hình Development, Local và App_Data.

## Luồng sử dụng

| Issue | Thao tác và quy tắc |
|---|---|
| #42–46, #69 | Vào Báo cáo và Nhật ký. Tiến độ thực tập yêu cầu mốc thuộc chính phân công. Cuối kỳ cần PDF/DOCX và URL HTTPS trong ô tóm tắt. Chi tiết cho phép tải tệp, xem phiên bản, thảo luận và yêu cầu nộp lại. Theo dõi thực tập quản lý tuần, nhật ký, xác nhận mentor và lịch gặp. |
| #47–49, #51, #53 | Vào Tiến độ và kết quả, bấm tên sinh viên. Quản lý tạo rubric theo đợt và vai trò. Mỗi dòng gồm tên, trọng số %, điểm tối đa, phân cách bằng dấu gạch đứng. GV và mentor được phân công chấm trong cửa sổ ASSESSMENT. Hệ thống quy đổi về thang 10. Quản lý chọn trọng số khi công bố, GV 100% nếu không có DN, nếu có DN thì GV từ 1–99%. Sinh viên có một lượt phúc khảo trước khi khóa. Phải chấm lại trước khi giải quyết. |
| #52, #55, #57, #61, #64–67 | Lọc theo năm bắt đầu, đợt, GV và DN. Xem tỷ lệ nhiệm vụ, bài nộp, tuần thiếu, điểm, phân bố điểm, đánh giá đơn vị, tình hình việc làm và commit. Excel gồm phân công, bảng điểm, hội đồng, biên bản. In / Lưu PDF dùng hộp thoại trình duyệt. Đây là mẫu của dự án, chưa có mẫu riêng của trường. |
| #54, #56, #71, #76 | Chuông thông báo chứa nhắc hạn trong 48 giờ và tổng hợp tuần trước theo giờ Việt Nam. Worker chạy lúc khởi động và mỗi 15 phút. Quản lý gửi theo đợt, mã lớp hoặc nhóm MSSV. Hàng đợi email gồm phân công, lịch, điểm và thông báo. |
| #58, #62–63 | Lọc một đợt, chọn So sánh ghép cặp. Nhập ID theo hướng dẫn, hạn mức còn lại lấy từ CSDL. So sánh Serial Dictatorship với Deferred Acceptance theo số NV1, cặp bất ổn ngoài cặp khóa. Lịch sử lưu đầu vào, thứ tự, hạn mức và kết quả. Chạy lại dùng ảnh chụp đầu vào. Chỉ áp dụng trực tiếp với đồ án, có kiểm tra lại quyền, hạn mức, điều kiện, cửa sổ MATCHING và trùng phân công. Thực tập cần gán thêm mentor ở mục Phân công. |
| #59–60 | Sinh viên mở Thông báo và GitHub để liên kết hoặc ngắt liên kết. Push được xác minh bằng chữ ký SHA-256 trên payload gốc, lọc đúng repo và chống trùng theo repo/SHA. Đếm commit theo username tác giả trong payload khớp với tài khoản đã liên kết tại thời điểm nhận. Không tự nhập lịch sử trước khi kết nối. |
| #66, #74–75 | Quản lý xếp ca bảo vệ 60 phút và ba GV khác nhau trong khoa, loại GVHD, chặn trùng phòng hoặc thành viên. Lập biên bản sau ca. GV hoặc mentor điểm danh. Quản lý rút/chuyển trước khi có đánh giá DN hoặc công bố, lưu lý do và thu hồi phạm vi mentor cũ. |
| #68, #72 | Admin mở nhật ký thay đổi trong hộp thông báo. Lưu tài khoản, UTC, loại, khóa bản ghi và tên trường thay đổi cho các thao tác nghiệp vụ qua EF. Đóng đợt ngừng ghi nghiệp vụ, lưu trữ chặn mở lại. Dùng bộ lọc đợt để xem lại. |
| #50, #70, #73 | Tệp tải qua controller kiểm tra quyền, nằm ngoài wwwroot. Xem kiểm thử, triển khai local và sao lưu bên dưới. |

## Kết nối thực

Cấu hình bằng biến môi trường bên ngoài Git. Không dùng giá trị fixture trên môi trường thật.

- GitHub OAuth App dùng `GitHub__ClientId`, `GitHub__ClientSecret` và callback HTTPS `/signin-github`. Không lưu access token. Repo webhook gửi push JSON tới `/GitHub/Webhook`, đặt `GitHub__Repository` theo owner/repo và `GitHub__WebhookSecret` ngẫu nhiên ít nhất 32 ký tự.
- Mail dùng `Mail__NotificationsEnabled=true`, `Mail__Host`, `Mail__Port`, `Mail__User`, `Mail__Password`, `Mail__From` và SMTP STARTTLS. Chỉ gửi tới tài khoản hoạt động đã xác minh email. Tắt PickupOnly khi dùng SMTP. Chạy một worker để tránh gửi đồng thời. Chưa xác nhận khả năng chuyển phát tới hộp thư bên ngoài.
- Sao lưu khi tạm dừng ghi, chạy `python3 tools/export_database_for_macos.py` với `MYSQL_EXE`, `MYSQLDUMP_EXE` và biến kết nối đã nêu. Cần quyền tạo/xóa schema tạm để đối chiếu bản khôi phục. ZIP tại database/exports là dữ liệu riêng, gồm CSDL và App_Data. Xem database/macos/README.md để phục hồi vào đích trống. Không dùng gói demo thay cho bản sao lưu thật.

## Kết quả trên máy phát triển

Build và publish .NET 10. Sprint 3 có 23 kiểm tra service/tệp và 20 kịch bản HTTP đạt. Sprint 4 có 34 kiểm tra service và 7 kiểm tra HTTP đạt. Bộ mới đã kiểm tra bốn vai trò, điểm, hội đồng, xuất Excel, phiên bản, webhook, ghép, khóa đợt và chuyển đơn vị. Đã chạy OAuth với provider giả lập và xuất thư .eml cục bộ. Chrome 390 px đã mở tổng quan, chi tiết, ghép và thông báo, thử in PDF. Kiểm tra khôi phục sao lưu trên MySQL 8 đạt với 50 bảng và một view. Chưa triển khai lên máy chủ ngoài.
