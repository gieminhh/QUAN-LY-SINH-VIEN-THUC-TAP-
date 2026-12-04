# #29 — Kiểm thử ghép cặp và giải thích dùng cho demo

## Bộ kiểm tra

```sh
dotnet test InternshipManagement.slnx
```

Ngoài bộ test hiện có, `MatchingScenarioTests` kiểm tra chỉ tiêu âm/0/1/nhiều,
danh sách SV lặp, lựa chọn trùng/không hợp lệ/đầy, thiếu nguyện vọng, thứ tự phá
hòa và tính lặp lại của trace; xác nhận đầu vào không bị sửa.

Các ca nghiệp vụ dùng service và MySQL thật trên máy chủ tạm riêng:

```sh
MATCHING_SCENARIO_MYSQL='Server=127.0.0.1;Port=33329;Database=issue29_test;Uid=root;SslMode=Disabled' \
MATCHING_SCENARIO_ALLOW_FIXTURES=1 \
dotnet run --project tests/MatchingScenarios --no-launch-profile -- --output=/tmp/matching-demo.json
```

Harness từ chối endpoint/schema khác và schema đã tồn tại. Mỗi kịch bản có ngành,
đợt và SV mẫu riêng để không trộn danh sách xét ghép hoặc vi phạm khóa nguyện vọng
liên đợt đang có trên main. Không chạy startup/seed của ứng dụng chính, không mở web
và không dùng CSDL CNPM local.

Các ca MySQL gồm:

- Chỉ tiêu 0/1/3, nhiều SV cùng chọn, thời gian đăng ký bằng nhau phá hòa theo mã SV.
- Bốn chính sách không có nguyện vọng, gồm ghép ngẫu nhiên vào chỗ còn trống.
- Cặp đã khóa được giữ và chiếm chỉ tiêu; chuyển lựa chọn tiếp khi lựa chọn đầu đầy.
- Chạy lại không đổi cặp đã ghép; loại nguyện vọng tới đề tài chưa được duyệt.
- Thứ tự ngẫu nhiên với cùng seed và dữ liệu tương đương có kết quả lặp lại.
- Ghép tay/tự động đồng thời cùng SV vào hai đề tài và hai SV tranh chỗ cuối.
- Người không có scope bị từ chối kể cả khi đề tài còn chỗ.
- Đăng ký và xếp hạng trong hạn; từ chối đăng ký, rời đăng ký và sửa xếp hạng sau hạn,
  đồng thời giữ nguyên dữ liệu đã nhận. Cửa sổ này thuộc đăng ký/xếp hạng; cán bộ
  thực hiện xét ghép sau khi đợt đăng ký được chốt.

## Thay đổi đi kèm

`GreedyMatchResult.Trace` mô tả lựa chọn bị bỏ qua, đề tài hết chỉ tiêu, lần ghép và
kết quả chưa ghép. Có chỉ tiêu trước/sau khi ghép. `ChoiceOrder` là vị trí trong
danh sách đầu vào Greedy, không phải số NV gốc khi service đã lọc nguyện vọng.

Hai overload ghép tay/tự động trong `TopicAssignmentService` cùng khóa đợt rồi khóa
đề tài, dùng ReadCommitted để đọc trạng thái mới sau khi đợi khóa. Khóa từng đề tài
riêng không đủ bảo vệ cùng SV tranh hai đề tài khác nhau. Sau khóa, kiểm tra lại
đợt của đề tài, cặp hiện có, trạng thái khóa và chỉ tiêu trước khi ghi.

Không thay chính sách ưu tiên/xếp thứ tự của thuật toán, không thêm migration.
Khóa theo đợt phối hợp với luồng công bố đã khóa đợt của #26.

## Báo cáo demo

`docs/examples/issue29_matching_demo.json` là báo cáo đã chạy bằng dữ liệu tổng hợp.
Có kết quả từng check và trace cho các ca 0/1/3 chỉ tiêu; các trace được replay từ
cùng đầu vào Greedy và đối chiếu với kết quả service đã lưu vào MySQL. Chính sách
không có nguyện vọng được giải thích riêng ở cấp service.

Trace chứa mã SV từ đầu vào, vì vậy chỉ xuất dữ liệu mẫu khi demo công khai.
Ứng dụng không tự ghi toàn bộ trace hoặc hồ sơ sinh viên vào log production.
