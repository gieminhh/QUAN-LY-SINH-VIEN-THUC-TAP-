# Sprint 4 Quản lý tiến độ và nhật ký thực tập

Sprint 4 mở rộng phần SP3 hiện có. Nhiệm vụ, lịch sử trạng thái, phần trăm tiến độ và báo cáo dùng lại module cũ. GitHub Issues không quyết định cách chia sprint của môn học.

| Yêu cầu | Cách triển khai |
|---|---|
| Kế hoạch tuần | Mở rộng `work_milestones` bằng `is_weekly_plan`, `expected_result`; dùng chung mốc với nhiệm vụ và nhật ký. SV tạo/sửa kế hoạch từ 1–7 ngày, trong đợt; chặn trùng khoảng ngày và sửa hồi tố khi đã có nhật ký gửi. |
| Nhật ký nháp | Thêm DRAFT vào `progress_reports`; chỉ SV sở hữu đọc/sửa nháp và tải tệp. Nháp không xuất hiện ở GV, DN hoặc thống kê của người khác. Bỏ chọn lưu nháp để gửi. |
| Mentor doanh nghiệp | Dùng `company_mentors` và phân công hiện có; kiểm tra tài khoản, vai trò DN, doanh nghiệp được duyệt, ngành và SV được giao. Xác nhận DN độc lập với trạng thái phê duyệt GV. |
| Theo dõi tổng hợp | `/InternshipTracking`: phần trăm hoàn thành, nhiệm vụ quá hạn, nhật ký chờ duyệt, lần cập nhật gần nhất, kế hoạch đã hết tuần nhưng thiếu nhật ký. |
| Lịch hướng dẫn | Bảng `guidance_meetings`; SV và GV được giao đặt/cập nhật lịch, kết quả, công việc tiếp theo. Chặn trùng lịch GV; GV xác nhận sau buổi gặp và khóa sửa. DN không đọc ghi chú gặp riêng SV–GV. |
| Quyền và đồng thời | Kiểm tra ở service, chống đổi ID; khóa theo đợt/cửa sổ SUBMISSION hoặc ASSESSMENT; version token chống ghi đè; xác nhận và yêu cầu sửa lưu cùng lịch sử xét duyệt với vai trò người thực hiện. |

## Nâng cấp

1. Sao lưu MySQL và `InternshipManagement.Web/App_Data`.
2. CSDL đã có migration 004: chạy `database/migrations/005_sprint4_tracking.sql` bằng MySQL CLI/Workbench. Chọn đúng schema. Migration thêm cột và bảng, không xóa dữ liệu cũ; có thể chạy lại. Tài khoản chạy migration cần quyền ALTER, CREATE, CREATE ROUTINE và ALTER ROUTINE trên schema.
3. Chạy `dotnet build InternshipManagement.Web` và khởi động lại ứng dụng.
4. Cấu hình cửa sổ SUBMISSION và ASSESSMENT tại `/CampaignRules` cho đợt thực tập đang OPEN. Nếu chưa cấu hình, ứng dụng chặn thao tác và hiển thị lý do. Phân công mentor thuộc doanh nghiệp được duyệt cho SV tại màn hình phân công.

Sau nâng cấp có 36 bảng và 1 view trên bản SQL đầy đủ 35 bảng/1 view trước đó. Không dùng riêng bản SQL demo Sprint 1 để chạy SP4.

## Quy tắc nghiệp vụ

- Mỗi kế hoạch dài tối đa 7 ngày. Kế hoạch tuần là một mốc, các nhiệm vụ có thể liên kết bằng MilestoneId.
- Chỉ cảnh báo tuần đã kết thúc trước ngày hiện tại theo giờ Việt Nam. Nhật ký đã gửi phải bao phủ đủ khoảng ngày kế hoạch; có thể dùng một nhật ký tuần hoặc nhiều nhật ký ngày. Không có kế hoạch hiển thị “Chưa có kế hoạch”, không tự suy ra tuần thiếu.
- Nhật ký yêu cầu sửa vẫn được tính là đã gửi nhưng có trạng thái cần xử lý riêng. Bản nháp không được tính đã gửi.
- Mentor xác nhận hoặc yêu cầu sửa; SV sửa/nộp lại làm mất hiệu lực xác nhận DN của bản trước. Lịch sử vẫn giữ nguyên.
- Khi DN đã xác nhận, SV không sửa âm thầm; GV có thể yêu cầu sửa để mở vòng chỉnh sửa tiếp theo. Nếu đã phân công mentor, GV chỉ phê duyệt khi DN xác nhận bản hiện tại.
- Nhật ký APPROVED không thể chỉnh sửa. Báo cáo đồ án tiếp tục dùng luồng SP3.
- Thời gian lịch hẹn nhập/hiển thị theo giờ Việt Nam; thời gian audit lưu UTC.

## Kiểm thử

Chỉ sử dụng database MySQL local có tên kết thúc `_test`, đã nhập SQL đầy đủ và migration 005; tuyệt đối không dùng database demo đang chạy. Bộ SP4 ghi fixture và dữ liệu kiểm thử; khôi phục lại database kiểm thử trước mỗi lần chạy.

```sh
dotnet run --project tests/Sprint3Checks
# Đặt biến môi trường bên dưới bằng chuỗi kết nối CSDL kiểm thử riêng.
SPRINT4_CHECKS_MYSQL='Server=127.0.0.1;Port=13376;Database=prj36_s4_test;Uid=root;Pwd=;CharSet=utf8mb4;' dotnet run --project tests/Sprint4Checks
```

Để kiểm thử HTTP trên bản sao CSDL, có thể chuẩn hóa mật khẩu fixture bằng `dotnet run --project tests/Sprint4Checks -- --prepare-http` với cùng biến `SPRINT4_CHECKS_MYSQL`. Thao tác này chỉ được phép trên CSDL local `_test`; mật khẩu fixture là `Sprint4@Test2026`. Khởi động web trên bản sao bằng biến môi trường `ConnectionStrings__DefaultConnection`, tắt `Database__SeedDemoData` và đặt content root riêng để tệp tải lên không ghi vào App_Data thật.

```sh
TEST_BASE_URL=http://127.0.0.1:5068 TEST_STUDENT_PASS='Sprint4@Test2026' python3 run_acceptance_tests_sprint4.py
```

Kiểm tra bao gồm quyền đọc nháp, ghép đúng mentor, yêu cầu sửa/nộp lại/xác nhận/duyệt, xung đột phiên bản, khóa bản duyệt, tuần tương lai, bao phủ nhật ký ngày, trùng kế hoạch/lịch, quyền xác nhận buổi gặp và đợt đã đóng.

## Demo

1. SV mở “Theo dõi thực tập”, tạo kế hoạch tuần; mở nhiệm vụ hiện có để liên kết mốc kế hoạch.
2. Vào “Nhật ký thực tập”, lưu nháp, kiểm tra GV/DN chưa thấy; sửa và bỏ chọn nháp để gửi.
3. Mentor được phân công mở nhật ký, yêu cầu sửa kèm lý do.
4. SV sửa/nộp lại; mentor xác nhận; GV phê duyệt. SV xem được lịch sử và không còn quyền sửa.
5. SV đặt lịch hướng dẫn; sau buổi gặp, GV ghi kết quả/công việc tiếp theo và xác nhận.
6. GV kiểm tra tổng quan, so sánh kế hoạch thiếu nhật ký và tuần đã gửi đủ.

## Kết quả kiểm chứng trên máy triển khai

Migration 005 đã được chạy hai lần trên CSDL kiểm thử. Schema local đã được nâng cấp sau khi sao lưu; 35 bảng cũ giữ nguyên số bản ghi, thêm bảng lịch hướng dẫn. Các bài kiểm tra dùng CSDL và App_Data riêng. Build: 0 lỗi, 0 cảnh báo. Bộ service SP4: 34/34 đạt; hồi quy HTTP SP3: 20/20 đạt; smoke HTTP SP4: 7/7 đạt. Log lần chạy ở `outputs/sprint4/`.

SP4 không triển khai rubric, chấm điểm, báo cáo cuối kỳ hay điều phối bảo vệ.
