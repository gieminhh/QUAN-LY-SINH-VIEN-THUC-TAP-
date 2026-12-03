# Issue #37 — Xin đổi đề tài / đơn vị thực tập

Menu **Yêu cầu xin đổi** mở tại `/AssignmentChanges`. Sinh viên chọn phân công đề tài hoặc hồ sơ thực tập đã duyệt, chọn nơi đến, nhập lý do và có thể đính kèm minh chứng. Gửi yêu cầu không thay đổi phân công hiện tại.

## Quy tắc đang áp dụng để nhóm review

Issue còn yêu cầu xác nhận người duyệt thực tế. Bản này cho phép **GVHD đang được phân công chính thức** (`ASSIGNED` / `APPROVED_EXCEPTION`) của sinh viên trong đợt, hoặc **Admin / CBQL đào tạo / CBQL khoa có quyền duyệt đúng phạm vi**, xử lý yêu cầu. Tác giả đề tài không tự có quyền duyệt nếu không phải GVHD. Người gửi không thể tự duyệt kể cả có thêm vai trò quản lý. Nhóm cần xác nhận quy tắc này trước khi nghiệm thu.

- Mỗi sinh viên có tối đa một yêu cầu chờ duyệt cho mỗi loại trong mỗi đợt. Từ chối phải nhập lý do. Sinh viên có thể hủy yêu cầu chưa xử lý rồi gửi yêu cầu mới.
- Khi duyệt, thay đổi có hiệu lực **ngay tại thời điểm duyệt**; thời gian lưu UTC, giao diện hiển thị giờ Việt Nam. Chưa hỗ trợ đặt lịch hiệu lực trong tương lai hoặc hai cấp phê duyệt.
- Có thể xin đổi trong đợt `OPEN` hoặc `CLOSED` (đóng đăng ký không đồng nghĩa đã kết thúc xử lý). Đợt `DRAFT` / `ARCHIVED`, phân công hoặc nhóm đã khóa không được áp dụng thay đổi.
- Đề tài mới phải cùng đợt/ngành, được duyệt và còn chỉ tiêu. Đề tài nhóm phải chọn một nhóm đã tồn tại, chưa khóa. Việc chuyển chỉ áp dụng cho sinh viên gửi yêu cầu; giữ nguyên các thành viên khác và GVHD hiện tại. Nếu cần đổi GVHD, dùng quy trình quản lý phân công riêng.
- Đổi đơn vị áp dụng cho `internship_registrations` đã `APPROVED`, theo luồng đăng ký/phân bổ hiện có. Đơn vị mới phải đang hoạt động, `ACTIVE_PARTNER` và còn hạn mức từ các vị trí đã duyệt trong cùng đợt. Cập nhật đơn vị và vị trí mặc định của đơn vị mới, giữ ID hồ sơ. Không tự tạo hồ sơ ứng tuyển, thay đổi phản hồi tuyển dụng hoặc thay thế giấy tờ của các quy trình khác.
- Cả hai loại đều kiểm tra lại dữ liệu gốc, quyền duyệt và chỉ tiêu lúc duyệt. Dữ liệu gốc đã thay đổi thì không ghi đè; từ chối/hủy và gửi yêu cầu mới.

## Lịch sử và tài liệu

`assignment_change_requests` lưu ID/nhãn trước–sau, ảnh chụp dữ liệu gốc và sau khi áp dụng, lý do, trạng thái, phiên bản, người duyệt, ngày duyệt và thời điểm hiệu lực. `assignment_change_events` lưu tên/ID người thao tác và các sự kiện gửi, duyệt, từ chối, hủy. Không có API sửa hoặc xóa lịch sử. Các ID nguồn/đích là giá trị lưu vết, không bị cascade xóa khi phân công gốc bị gỡ.

Phê duyệt cũng ghi vào lịch sử đề tài / lịch sử đăng ký thực tập hiện có. Nội dung các lịch sử mới không sửa lại lịch sử cũ. Toàn bộ cập nhật nghiệp vụ và lịch sử nằm trong một transaction, có khóa và kiểm soát phiên bản để tránh hai quyết định cùng có hiệu lực. Unique index bổ sung chặn hai yêu cầu cùng chờ duyệt.

Minh chứng nhận PDF, DOCX, PNG, JPG tối đa 10 MB. Kiểm tra phần mở rộng và chữ ký định dạng, chặn DOCX chứa macro. Tài liệu lưu trong bảng riêng `assignment_change_documents`, không đặt ở `wwwroot`, không được tải trong truy vấn danh sách. Chỉ chủ yêu cầu và người có quyền xem theo phạm vi mới tải được qua `/AssignmentChanges/Download/{id}`. Mỗi yêu cầu giữ nguyên tài liệu đã gửi.

## Nâng cấp CSDL

Migration EF `AddAssignmentChangeRequests` chỉ thêm ba bảng trên cùng index/FK; không sửa các bảng nghiệp vụ hiện có. Script tương ứng: `database/migrations/issue37_assignment_changes.sql`. Áp dụng **một trong hai cách**, vào đúng CSDL triển khai đã có schema `main`:

```sh
dotnet ef database update AddAssignmentChangeRequests --project InternshipManagement.Web
# Hoặc import database/migrations/issue37_assignment_changes.sql bằng MySQL client.
```

Script SQL được sinh cho bước nâng cấp sau `20261130040723_AddTopicApprovalStatus`, không phải script dựng toàn bộ CSDL. Không chạy lại trên CSDL đã có ba bảng. Không có migration tự động khi khởi động app. `Down` xóa ba bảng mới và toàn bộ yêu cầu trong đó; chỉ dùng rollback khi đã sao lưu dữ liệu cần giữ.

## Kiểm thử

```sh
dotnet build InternshipManagement.slnx
dotnet test InternshipManagement.slnx
```

Bộ tích hợp `tests/AssignmentChangeChecks` chỉ nhận CSDL bỏ đi `127.0.0.1:33337/issue37_tests`. Dùng MySQL 8 riêng, không trỏ vào CSDL học tập hay CSDL đang sử dụng.

```sh
export CHANGE_REQUEST_TEST_MYSQL='Server=127.0.0.1;Port=33337;Database=issue37_tests;Uid=root;Pwd=;'
dotnet run --project tests/AssignmentChangeChecks -- --prepare
# --prepare dựng schema hiện tại và fixture. Để kiểm tra script nâng cấp:
# xóa CHỈ ba bảng assignment_change_documents/events/requests vừa tạo trong CSDL bỏ đi,
# rồi import database/migrations/issue37_assignment_changes.sql vào CSDL đó.
dotnet run --project tests/AssignmentChangeChecks --no-build
```

Để kiểm tra HTTP, khởi động app riêng với cùng CSDL bỏ đi, rồi chạy script:

```sh
ConnectionStrings__DefaultConnection="$CHANGE_REQUEST_TEST_MYSQL" ASPNETCORE_ENVIRONMENT=Development dotnet run --project InternshipManagement.Web --no-build --no-launch-profile --urls http://127.0.0.1:5137
# Trong terminal khác:
python3 tests/assignment_change_http.py
```

Kết quả kiểm tra ngày 03/12/2026: build thành công, 39 test hiện có + 60 kiểm tra tích hợp MySQL + 14 kiểm tra HTTP đều pass. Đã áp dụng thử script SQL trên schema bỏ đi sau khi gỡ ba bảng mới; EF báo không còn thay đổi model chưa có migration. Build có một cảnh báo nullable có sẵn ở `TopicsController.cs:537`, cũng xuất hiện trước khi triển khai #37.

Kiểm tra gồm: hồ sơ của người khác, lý do/tệp không hợp lệ, quyền GVHD/CBQL theo phạm vi, tải tài liệu, hủy/từ chối/gửi lại, chỉ tiêu và nhóm, dữ liệu gốc cũ, khóa phân công, đợt lưu trữ, hai yêu cầu gửi đồng thời và hai quyết định duyệt đồng thời.

Demo: đăng nhập sinh viên có phân công → gửi yêu cầu → xem phân công chưa đổi → đăng nhập GVHD đang phụ trách → mở yêu cầu và tải minh chứng → duyệt → kiểm tra giá trị mới, người duyệt, hiệu lực và hai sự kiện lịch sử. Thử từ chối không có lý do, rồi từ chối có lý do và gửi lại.
