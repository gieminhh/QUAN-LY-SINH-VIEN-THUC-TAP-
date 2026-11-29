# #27 — Phân công giảng viên hướng dẫn và kiểm tra hạn mức

## Sử dụng

Trong **Hồ sơ & quota giảng viên**, chọn đợt thuộc phạm vi quản lý.

- Lưu chính sách **Ưu tiên GV đăng đề tài** và **Chỉ gợi ý GV có chuyên môn khớp**.
  Mặc định chưa ưu tiên tác giả và yêu cầu khớp chuyên môn.
- Chọn **Xem trước gợi ý phân công**. Hệ thống xét sinh viên đã ghép đề tài được
  duyệt, giữ các phân công/yêu cầu ngoại lệ hiện có, rồi đề xuất GV còn quota trong
  toàn học kỳ. GET chỉ đọc, chưa lưu phân công.
- Thứ tự ưu tiên: tác giả đề tài khi bật chính sách, GV chính đã khai báo trên đề
  tài, rồi GV có chuyên môn phù hợp và tỷ lệ tải thấp hơn. Các bước đều phải thỏa
  quota và chính sách chuyên môn. Nhiều GV chính trên cùng đề tài thì để cán bộ xử lý.
- Cán bộ kiểm tra rồi **Áp dụng gợi ý**. Không tự duyệt ngoại lệ hoặc vượt quota
  trong bước này. Nếu quota, chính sách, chuyên môn hoặc phân công đã thay đổi thì
  phải xem lại; token duyệt gắn với cán bộ/đợt và hết hạn sau 30 phút.
- Có thể gán thủ công. Nếu chưa khớp chuyên môn thì phải có lý do; nếu vượt tải thì
  lưu `PENDING_EXCEPTION`, chỉ tính là đang hướng dẫn sau khi cán bộ duyệt ngoại lệ.
- Tại dòng phân công, mở **Đổi / hủy phân công**, nhập lý do và thực hiện. Đổi sang
  GV đã đủ quota chuyển phân công thay thế sang chờ duyệt, đồng thời giải phóng tải
  của GV cũ. UI ghi rõ hành vi này trước khi bấm. Hủy giữ nguyên lịch sử, không xóa.

Chuyên môn được so theo nhãn đã nhập, phân tách bằng dấu phẩy/chấm phẩy/dấu gạch
chéo/dòng mới, bỏ dấu và không phân biệt hoa thường. Không suy luận ngữ nghĩa hoặc
đồng nghĩa bằng AI. Ví dụ `AI` không khớp với `Blockchain`. Chưa nhập lĩnh vực hoặc
không có GV phù hợp thì để cán bộ kiểm tra, không tự gán tùy ý.

Quota giữ quy tắc US-04: tổng số dòng phân công có hiệu lực trong mọi đợt cùng học
kỳ; `ASSIGNED` và `APPROVED_EXCEPTION` tính vào tải. Yêu cầu đang chờ duyệt, đã bị từ
chối và đã hủy không tính vào tải. Phân công thủ công trước khi ghép đề tài vẫn được
hỗ trợ như US-04; gợi ý tự động chỉ xét sinh viên đã ghép đề tài hợp lệ.

## Quyền và chống xung đột

- Kiểm tra vai trò Admin/TrainingManager/FacultyManager đang hoạt động và scope
  quản lý ở server. GET quản lý dùng danh sách phạm vi được duyệt; POST kiểm tra lại.
- Những endpoint quota, gán thủ công và duyệt ngoại lệ cũ trong `ProfilesController`
  đã chuyển sang cùng `SupervisionService` để tránh bỏ qua kiểm tra ở luồng cũ.
- Mọi cập nhật khóa học kỳ bằng transaction Serializable. Hai cán bộ gán cùng một
  sinh viên cho hai GV khác nhau hoặc cạnh tranh chỗ quota cuối trong hai đợt cùng
  học kỳ không thể tạo phân công trùng/vượt tải âm thầm.
- Khóa duy nhất `(campaign_id, ActiveStudentId)` ở DB chặn trùng cả khi bỏ qua
  service. `ActiveStudentId` chỉ có giá trị với các trạng thái đang hiệu lực/chờ duyệt;
  do đó vẫn giữ được lịch sử đã hủy/từ chối.
- Cột `revision` chống form điều chỉnh/duyệt ngoại lệ cũ. Chính sách cũng có revision.
  Mọi POST có anti-forgery token. Đợt lưu trữ chỉ đọc.
- `supervision_assignment_audits` lưu người thực hiện, GV cũ/mới, thao tác, lý do và
  thời gian. Nếu lưu audit lỗi thì hoàn tác cả phân công liên quan trong transaction.

## Migration và phạm vi

Migration `20261129090000_AddSupervisionPolicyAndSafeguards` thêm 2 bảng policy/audit,
2 cột `revision`/`ActiveStudentId` và khóa duy nhất trên `lecturer_campaign_assignments`.
Không sửa bảng hoặc dữ liệu ghép đề tài/công bố của #26.

Trước khi áp dụng trên CSDL triển khai, chạy file **chỉ đọc**
`database/migrations/issue27_supervision_preflight.sql`. Nếu có dòng trùng hiện hữu
thì cần cán bộ xử lý trước khi chạy migration; migration không tự xóa/ghép dữ liệu.
MySQL DDL không hoàn tác đầy đủ như transaction dữ liệu nên cần kiểm tra trước.

SQL nâng cấp ở `database/migrations/issue27_supervision.sql`, chạy một lần sau migration
`20261128141303_Issue32Applications` của main, trên schema đã có
`__EFMigrationsHistory`. Migration #27 không tạo/xóa/sửa bảng vị trí thực tập.

Migration không tự chạy khi khởi động web. Phần triển khai nằm trên nhánh
`codex/issue-27-supervision`, tách biệt với checkout CNPM gốc; không áp dụng
migration vào CSDL CNPM local trong quá trình phát triển và kiểm thử.

## Kiểm thử

```sh
dotnet test InternshipManagement.slnx
```

Harness yêu cầu **máy chủ MySQL tạm riêng** ở `127.0.0.1:33327`, schema
`issue27_test` chưa tồn tại; từ chối endpoint/schema khác hoặc schema đã tồn tại.
Nó tạo fixture, kiểm tra migration nâng cấp thực tế, chạy HTTP trên cổng tạm và tự
tắt web; không chạy startup/seed của ứng dụng chính. Xác thực giả chỉ có trong harness.

```sh
SUPERVISION_TEST_MYSQL='Server=127.0.0.1;Port=33327;Database=issue27_test;Uid=root;SslMode=Disabled' \
SUPERVISION_ALLOW_FIXTURES=1 \
dotnet run --project tests/SupervisionChecks --no-launch-profile
```

Bao gồm test quota liên đợt cùng học kỳ, gán đồng thời, ngăn trùng ở DB, ngoại lệ,
đổi/hủy/duyệt với revision, chuyên môn, scope/CSRF/token, xem trước cũ và rollback
khi ghi lịch sử lỗi. CSDL tạm không liên quan CSDL đang dùng trên máy.
