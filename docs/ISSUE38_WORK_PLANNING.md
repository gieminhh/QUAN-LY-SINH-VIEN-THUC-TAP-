# Issue #38 — Kế hoạch tuần, milestone và giao nhiệm vụ

Menu **Kế hoạch & giao việc** (`/WorkPlanning`) hiển thị hồ sơ theo sinh viên và đợt. GVHD đang được phân công chính thức chọn hồ sơ, tạo kế hoạch tuần/milestone rồi giao nhiệm vụ. Mỗi nhiệm vụ có người thực hiện là sinh viên của hồ sơ, ngày bắt đầu, hạn hoàn thành, kết quả cần đạt và trạng thái. Có sửa kế hoạch/mốc/nhiệm vụ kèm lý do, lịch sử người thao tác và cảnh báo quá hạn.

## Phạm vi quyền

- Chỉ GV có vai trò `Lecturer` đang hoạt động và phân công `ASSIGNED` hoặc `APPROVED_EXCEPTION` hiện hành được tạo/sửa. `PENDING_EXCEPTION` chưa cấp quyền. Tác giả đề tài hoặc GV cùng khoa không tự có quyền giao việc nếu không là GVHD của hồ sơ.
- Sinh viên xem công việc của chính mình. Admin/CBQL xem theo phạm vi quản lý còn hiệu lực; màn hình của CBQL chỉ đọc. Vai trò quản lý khác không được hưởng scope của vai trò đã bị gỡ. Sinh viên cập nhật nhiệm vụ là phạm vi issue #39, chưa bổ sung trong #38.
- Hồ sơ dựa trên cặp `CampaignId` + `StudentId`, nên đổi GVHD không làm mất công việc/lịch sử cũ. GV thay thế thấy công việc hiện có; GV bị gỡ phân công mất quyền xem/sửa. Việc ghi dùng chung khóa học kỳ với `SupervisionService`, rồi kiểm tra lại phân công trong transaction.
- Đợt `DRAFT` hoặc `ARCHIVED` không được sửa công việc; `CLOSED` vẫn cho theo dõi thực hiện sau khi đóng đăng ký. Sinh viên nhận việc phải đang hoạt động, giữ vai trò Student và thuộc ngành của đợt.

## Kế hoạch và thời gian

Kế hoạch tuần là một loại milestone (`IsWeeklyPlan=true`). Chọn bất kỳ ngày nào trong tuần: hệ thống chuẩn hóa thứ Hai–Chủ nhật, cắt ở ngày bắt đầu/kết thúc đợt. Mỗi hồ sơ có tối đa một kế hoạch cho một tuần; có unique index và khóa để chặn tạo trùng đồng thời. Milestone thường có khoảng ngày riêng, có thể dài hơn một tuần và trùng thời gian với kế hoạch tuần. Không đổi loại mốc sau khi tạo.

Task bắt buộc thuộc một milestone/kế hoạch của cùng hồ sơ và có lịch nằm trong cả mốc lẫn thời gian hiện tại của đợt. Có thể chuyển nhiệm vụ sang mốc khác của **cùng sinh viên, cùng đợt**; không chuyển sang hồ sơ khác kể cả GV đang phụ trách cả hai. Không thu hẹp mốc nếu nhiệm vụ hiện có nằm ngoài khoảng mới; cần điều chỉnh nhiệm vụ trước. Hạn tính đến hết ngày theo giờ Việt Nam; quá hạn từ ngày tiếp theo. Nhiệm vụ hoàn thành hoặc đã hủy không được tính quá hạn.

## Trạng thái và lịch sử

Nhiệm vụ mới luôn `TODO`. GV có thể điều chỉnh trạng thái `TODO`, `IN_PROGRESS`, `PENDING_REVIEW`, `COMPLETED`, `CANCELLED` và phải nhập lý do khi sửa. `COMPLETED` có thời điểm hoàn thành UTC; sửa nội dung khi vẫn hoàn thành giữ thời điểm đó, mở lại thì xóa thời điểm hoàn thành. Không tự đổi trạng thái dựa vào ngày hạn. Thống kê trên màn hình loại nhiệm vụ đã hủy khỏi tổng đang áp dụng.

Mỗi thay đổi tăng `Revision`; biểu mẫu cũ bị từ chối. `work_change_audits` lưu giá trị trước/sau, ID/tên người thao tác, thời gian, tóm tắt và lý do. Ghi nghiệp vụ và audit trong cùng transaction; lỗi ghi audit hoàn tác thay đổi. UI hiển thị tối đa 50 lần gần nhất, lịch sử trong DB được giữ đầy đủ. Không có thao tác xóa mốc/nhiệm vụ/lịch sử; dùng trạng thái hủy cho nhiệm vụ không còn thực hiện.

## CSDL và tích hợp

Migration **AddWeeklyWorkPlanning**, sau `20261203035543_Issue37InternshipChangeRequests`, chỉ thêm ba bảng `work_milestones`, `work_tasks`, `work_change_audits`, index/FK/CHECK. Không sửa các bảng phân công/công bố kết quả hoặc dữ liệu cũ. Có SQL nâng cấp `database/migrations/issue38_weekly_work.sql` cho schema `main` tương ứng. Chạy một trong hai cách, một lần:

```sh
dotnet ef database update AddWeeklyWorkPlanning --project InternshipManagement.Web
# Hoặc import database/migrations/issue38_weekly_work.sql bằng MySQL client.
```

Không chạy migration tự động lúc khởi động app. Các bảng `work_*` trong bản local cũ có cấu trúc `StudentAssignment` khác; script này dành cho schema `main`, không dùng để ghi đè CSDL local đó. Rollback `Down` xóa ba bảng mới và dữ liệu trong đó, cần giữ dữ liệu cần thiết trước khi rollback.

## Kiểm thử và demo

```sh
dotnet test InternshipManagement.slnx
```

Bộ tích hợp chỉ nhận MySQL bỏ đi ở `127.0.0.1:33338/issue38_tests`:

```sh
export WORK_PLANNING_TEST_MYSQL='Server=127.0.0.1;Port=33338;Database=issue38_tests;Uid=root;Pwd=;'
dotnet run --project tests/WorkPlanningChecks -- --prepare
# --prepare dựng schema hiện tại. Để kiểm tra SQL nâng cấp, gỡ CHỈ ba bảng mới
# trong CSDL bỏ đi này, rồi import database/migrations/issue38_weekly_work.sql.
dotnet run --project tests/WorkPlanningChecks --no-build
```

Kiểm tra HTTP sau khi chạy bộ tích hợp:

```sh
ConnectionStrings__DefaultConnection="$WORK_PLANNING_TEST_MYSQL" ASPNETCORE_ENVIRONMENT=Development dotnet run --project InternshipManagement.Web --no-build --no-launch-profile --urls http://127.0.0.1:5138
# Terminal khác:
python3 tests/work_planning_http.py
```

Fixture dùng các tài khoản `test38-gv`, `test38-s1`, `test38-manager` với mật khẩu `Test38@123`, chỉ trong CSDL bỏ đi. Demo: GV chọn SV/đợt → tạo kế hoạch tuần hoặc milestone → giao task có hạn và kết quả → SV xem → GV sửa/đánh dấu hoàn thành → xem lịch sử. Thử SV khác/GV khác truy cập, sửa thiếu kết quả/hạn, sửa bằng form cũ và tạo hai kế hoạch cùng tuần. Bộ test cũng kiểm tra đổi GVHD, scope đã mất vai trò, ghi đồng thời và rollback khi lỗi audit.

Kết quả ngày 05/12/2026: **68 unit test, 47 kiểm tra tích hợp MySQL và 23 kiểm tra HTTP pass**. Đã thử script nâng cấp trên schema bỏ đi; EF xác nhận không còn model change thiếu migration. Baseline có 47 test pass và cảnh báo nullable sẵn có tại `TopicsController.cs:537`, được giữ nguyên. Toàn bộ triển khai ở clone riêng; 482 file nội dung trong checkout CNPM gốc không bị thay đổi/thêm/xóa và CSDL gốc không được nâng cấp.
