# #28 — Gợi ý độ phù hợp đề tài

Sinh viên mở **Gợi ý đề tài phù hợp** ở thanh bên. Chỉ đọc hồ sơ của người đăng nhập,
lọc đề tài đã duyệt/công khai cùng ngành, đợt đang mở trong thời gian đăng ký và còn
chỉ tiêu sinh viên/nhóm. Trang không tạo nguyện vọng, không ghép cặp và không loại SV.

Trong **Hồ sơ cá nhân**, sinh viên có thể nhập GPA tự khai theo thang 4 hoặc 10.
Hệ thống kiểm tra thang điểm, quy đổi và lưu về thang 4, làm tròn 2 số lẻ; bỏ trống
nghĩa là chưa có dữ liệu. GPA này chưa được xác thực với hệ thống đào tạo.

Người tạo/sửa đề tài có thể đặt **GPA tham khảo (thang 4)** theo quyền hiện có.
Không suy ra yêu cầu GPA từ nội dung mô tả và không đặt mốc mặc định cho dữ liệu cũ.

Cách tính hiển thị trên trang:

- Kỹ năng/công nghệ: 50%, tỷ lệ nhãn công nghệ đề tài khớp kỹ năng hồ sơ.
- Lĩnh vực: 30%, tỷ lệ nhãn chuyên ngành đề tài khớp lĩnh vực quan tâm.
- GPA: 20%, `min(100, GPA tự khai / mốc tham khảo * 100)` khi cả hai hợp lệ.
- Tiêu chí thiếu dữ liệu không tính; điểm chuẩn hóa theo trọng số của các tiêu chí
  có dữ liệu. Luôn hiển thị số tiêu chí có dữ liệu và lời giải thích từng phần.
- Xếp theo số tiêu chí có dữ liệu giảm dần, điểm giảm dần, mã đề tài tăng dần.
  Điểm cao dựa trên ít tiêu chí không được trình bày như có đầy đủ bằng chứng.

Đối chiếu nhãn phân tách bằng dấu phẩy/chấm phẩy/dòng mới; bỏ dấu, không phân biệt
hoa thường, giữ `C#`/`C++`/`.NET`. Không dùng AI để suy luận đồng nghĩa. `SQL` không
được coi là khớp tự động với `MySQL`. Đây là gợi ý tham khảo có thể điều chỉnh sau
nghiệm thu, không phải công thức chấm học tập hoặc điều kiện xét duyệt chính thức.

Migration `20261130090000_AddTopicFitGpa` chỉ thêm hai cột decimal nullable:
`AspNetUsers.gpa4` và `topics.recommended_gpa4`. SQL tại
`database/migrations/issue28_topic_fit.sql`, chạy một lần trên schema triển khai đã
nâng cấp qua `Issue36TaiLieuThucTap`, có bảng lịch sử EF. Chưa chạy vào CSDL CNPM local.

Kiểm tra:

```sh
dotnet test InternshipManagement.slnx
TOPIC_FIT_TEST_MYSQL='Server=127.0.0.1;Port=33328;Database=issue28_test;Uid=root;SslMode=Disabled' \
TOPIC_FIT_ALLOW_FIXTURES=1 dotnet run --project tests/TopicFitChecks --no-launch-profile
```

Harness chỉ nhận máy chủ MySQL tạm riêng ở port/schema trên, schema chưa tồn tại;
kiểm tra migration, phân quyền, không lộ hồ sơ khác, bộ lọc đề tài, dữ liệu thiếu,
đổi thang GPA và từ chối giá trị không hợp lệ. Không khởi động/seed web chính.
