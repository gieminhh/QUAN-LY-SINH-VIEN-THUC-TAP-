# Kiểm tra tương đồng PDF và Word qua Copyleaks

Chức năng bổ sung cho tệp đính kèm báo cáo/nhật ký. Sau khi nộp tệp, mở chi tiết báo cáo và chọn **Kiểm tra tương đồng / đạo văn** bên cạnh tệp. Chủ bài nộp hoặc giảng viên được phân công có thể gửi quét sau khi đồng ý gửi toàn bộ file tới Copyleaks. Người xem báo cáo hợp lệ có thể xem kết quả; bản nháp tiếp tục chỉ chủ sở hữu xem.

Hệ thống hiển thị tỷ lệ tương đồng và danh sách nguồn/đoạn giới thiệu nguồn từ phản hồi completed. Đây là đối chiếu nguồn Internet, không phải công cụ kết luận đạo văn hoặc phát hiện người viết bằng AI. Giảng viên quyết định cách xem xét trích dẫn và nguồn. Bản hiện tại không tô màu các vị trí trùng trên từng trang PDF/Word; muốn làm điều đó cần bổ sung bước export chi tiết vị trí từ API.

## Trạng thái hiện tại

Tích hợp theo hợp đồng API chính thức và được kiểm thử bằng HTTP giả lập. Chưa có tài khoản/key nên chưa thực hiện quét thật. Mặc định Enabled=false, Sandbox=true: không có outbound request khi chưa cấu hình. Không tạo tỷ lệ giả khi dịch vụ chưa sẵn sàng.

## Cấu hình

1. Chạy migration `database/migrations/006_plagiarism_copyleaks.sql` trên schema đã có migration 005. Có thể chạy lại; chỉ thêm bảng `plagiarism_scans`, không đổi/xóa bài nộp cũ.
2. Chuẩn bị tài khoản có quyền dùng Copyleaks API và hạn mức phù hợp. Quyền API/tính phí cần xác nhận với nhà cung cấp; tài khoản web thông thường không đảm bảo có quyền API.
3. Triển khai ứng dụng ở địa chỉ HTTPS mà Copyleaks có thể gọi tới. Localhost hiện tại không nhận được webhook từ dịch vụ. Không tự mở tunnel hoặc công khai máy local. Nếu triển khai sau reverse proxy, cấu hình HTTPS/proxy chính xác theo môi trường.
4. Cấu hình bằng biến môi trường hoặc user secrets. Không ghi khóa thật vào Git, giao diện trình duyệt hoặc chat. Có thể tham khảo `config/copyleaks.example.json`; đây là mẫu, ứng dụng không tự nạp file này.

Các biến:

```text
Copyleaks__Enabled=true
Copyleaks__Sandbox=true
Copyleaks__Email=<email tài khoản API>
Copyleaks__ApiKey=<API key>
Copyleaks__PublicBaseUrl=https://ten-mien-ung-dung
Copyleaks__WebhookSecret=<chuỗi ngẫu nhiên tối thiểu 32 ký tự>
```

Khởi động lại ứng dụng sau khi thay cấu hình. Thử bằng sandbox trước; mọi kết quả sandbox được gắn nhãn **dữ liệu mô phỏng**, không dùng đánh giá bài nộp. Sau khi đã kiểm chứng tài khoản, hạn mức và callback, đặt Sandbox=false để quét thật. Không đổi chế độ đối với lần quét đã tạo; quản trị viên cần đối soát/xóa riêng bản ghi sandbox trước khi quét lại cùng tệp ở chế độ thật.

## Luồng và quyền dữ liệu

- POST đăng nhập tại `https://id.copyleaks.com/v3/account/login/api`, cache token tối đa một giờ.
- PUT tệp base64 tới `https://api.copyleaks.com/v3/scans/submit/file/{scanId}`. Tên gửi đi là `attachment-<id>.pdf/docx` để tránh chuyển tên gốc có thông tin cá nhân. Toàn bộ nội dung file vẫn được gửi; người thao tác phải đồng ý trước.
- Quét nguồn Internet; tắt Shared Data Hub và indexing, không tự xuất bản tài liệu thành nguồn đối chiếu cho người khác. Không bật tính năng AI-generated text detection.
- Yêu cầu bỏ phần trích dẫn, trích dẫn trong ngoặc, tài liệu tham khảo và mục lục khỏi so khớp; việc nhận diện các phần này phụ thuộc dịch vụ.
- Yêu cầu retention 24 giờ. Copyleaks có chu kỳ dọn dẹp riêng; không cam kết xóa chính xác vào thời điểm 24 giờ.
- Webhook `POST /api/copyleaks/{scanId}/{completed|error}` giới hạn 2 MiB; xác thực header `X-Copyleaks-Token` bằng HMAC-SHA256 ràng buộc scanId. Không đặt bí mật trong URL. Không yêu cầu cookie người dùng cho webhook.
- Một attachment bất biến có một scanId duy nhất. Các lần bấm trùng bị chặn ở database. Retry lỗi xác định dùng lại ID; lỗi mạng không rõ đã nhận hay chưa chuyển sang AWAITING, không tự tạo thêm lần quét tính phí.
- Kết quả completed không bị ghi đè bởi callback error/duplicate đến muộn. Nội dung nguồn hiển thị dưới dạng văn bản Razor đã encode; chỉ tạo link http/https, không render HTML do dịch vụ cung cấp.
- Các kết quả chỉ gắn với tệp đính kèm, không tự đổi trạng thái báo cáo, xác nhận mentor, phê duyệt GV hoặc điểm.

## Đối soát sự cố

QUEUED/AWAITING: kiểm tra địa chỉ webhook, HTTPS, reverse proxy, header bí mật, giới hạn request và lịch sử gửi webhook tại dịch vụ. Không xóa bản ghi rồi gửi lại khi chưa xác nhận tình trạng scan cũ, để tránh tiêu tốn hạn mức hai lần. Khi cần, quản trị viên dùng chức năng resend webhook chính thức cho scanId tương ứng. FAILED: kiểm tra quyền API, hạn mức, định dạng file và cấu hình; nút thử lại giữ nguyên scanId. Không đưa API key hoặc toàn bộ nội dung tệp vào log.

## Kiểm thử

```sh
# Chỉ dùng CSDL local có hậu tố _test, đã nhập SQL đầy đủ và migration 005, 006.
PLAGIARISM_CHECKS_MYSQL='<chuỗi kết nối CSDL kiểm thử>' dotnet run --project tests/PlagiarismChecks
```

Bộ kiểm tra dùng HttpMessageHandler giả lập, không gửi tệp/tài khoản thật tới Internet. Bao phủ cấu hình, token webhook, payload quét, phân quyền, đồng ý gửi, chặn quét trùng, parse kết quả, link không an toàn, callback lặp và lỗi mạng không rõ kết quả. CSDL kiểm thử cần được khôi phục trước khi chạy lại.

## Tài liệu chính thức

- https://docs.copyleaks.com/reference/actions/account/login/
- https://docs.copyleaks.com/reference/actions/authenticity/submit-file
- https://docs.copyleaks.com/guides/authenticity/detect-plagiarism-text/
- https://copyleaks.com/pricing
