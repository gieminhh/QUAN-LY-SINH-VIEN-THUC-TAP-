# Issue #19 — Tương đồng báo cáo qua Copyleaks

Mở menu **Tương đồng báo cáo** (`/ReportSimilarity`). Sinh viên tải PDF/DOCX lên trong đợt mình đã đăng ký tham gia, được ghép đề tài hoặc có hồ sơ thực tập đã duyệt. Tệp được lưu riêng trong CSDL và chưa gửi ra ngoài. Chủ tài liệu có thể cấp/thu hồi quyền gửi tới Copyleaks. Chủ tài liệu, GVHD đang được phân công chính thức hoặc CBQL đúng phạm vi mới xem/tải được báo cáo và kết quả.

Đây là luồng tải báo cáo dành cho kiểm tra tương đồng, độc lập với nộp/duyệt/chấm báo cáo. `main` tại thời điểm triển khai chưa có module báo cáo của DA36-042. Bản tích hợp không tự đổi điểm, trạng thái nghiệm thu hoặc kết luận đạo văn. Khi module báo cáo chính thức được tích hợp, có thể liên kết tới các tệp bất biến này qua cùng tầng phân quyền.

## Trạng thái tích hợp

Đã tích hợp hợp đồng API Copyleaks và kiểm thử bằng HTTP giả lập. **Chưa có tài khoản/API key để kiểm chứng quét Internet thật.** Mặc định `Enabled=false`, `Sandbox=true`. Thiếu cấu hình thì không gửi tệp và không tạo tỷ lệ giả. Trong sandbox, kết quả do nhà cung cấp mô phỏng và được đánh dấu rõ trên giao diện; không dùng đánh giá bài nộp.

## Nâng cấp và cấu hình

1. Nâng schema hiện có trên `main` qua `20261203035543_Issue37InternshipChangeRequests`, rồi áp dụng migration **AddReportSimilarity** hoặc import `database/migrations/issue19_report_similarity.sql` một lần. Migration chỉ thêm `similarity_reports`, `similarity_report_contents`, `similarity_permission_audits`, `report_similarity_scans` và index/FK; không sửa dữ liệu hay bảng nghiệp vụ hiện có. Không tự chạy migration khi khởi động app. Chỉ chọn một cách nâng cấp. `Down` xóa bốn bảng mới và dữ liệu trong đó.
2. Có tài khoản được cấp quyền Copyleaks API và hạn mức phù hợp. Quyền dùng API/dataset và chi phí cần xác nhận với đơn vị/nhà cung cấp; không mặc định tài khoản web có quyền API.
3. Triển khai app ở địa chỉ HTTPS công khai nhận được webhook. Không dùng localhost hoặc IP nội bộ. Nếu có reverse proxy hoặc đường dẫn con, cấu hình URL và định tuyến đúng môi trường; không tự mở tunnel cho máy local.
4. Cấu hình bằng biến môi trường hoặc user secrets, không commit khóa thật. `config/copyleaks.example.json` chỉ là mẫu, app không tự nạp file này.

```text
Copyleaks__Enabled=true
Copyleaks__Sandbox=true
Copyleaks__Email=<email tài khoản API>
Copyleaks__ApiKey=<API key>
Copyleaks__PublicBaseUrl=https://ten-mien-ung-dung
Copyleaks__WebhookSecret=<chuỗi ngẫu nhiên tối thiểu 32 ký tự>
```

Khởi động lại sau khi cấu hình. Thử sandbox trước để kiểm tra xác thực và callback. Bản ghi sandbox và thật không được đổi lẫn nhau; mã quét đã tạo giữ nguyên chế độ. Chỉ chuyển `Sandbox=false` cho các báo cáo mới sau khi đã xác nhận tài khoản, quyền gửi tài liệu và hạn mức. Nếu cần kiểm tra lại cùng bản đã thử sandbox, quản trị viên phải đối soát bản ghi cũ với nhà cung cấp trước; giao diện không tự tạo mã mới hay xóa lịch sử để vượt chặn này.

## Quyền, dữ liệu và trạng thái

- Chủ báo cáo xác nhận quyền cung cấp/xử lý tài liệu khi tải lên. Quyền gửi ra ngoài mặc định chưa cấp. Người thao tác phải đồng ý gửi **toàn bộ tệp** trước từng lần gửi. GVHD/CBQL không thể tự cấp quyền thay chủ báo cáo. Quyền xem của GVHD hết hiệu lực khi phân công bị hủy; manager cần scope thuộc vai trò quản lý hiện có.
- Thu hồi quyền chặn lần gửi mới; không thu hồi được nội dung đã gửi/đang xử lý tại Copyleaks. Thao tác cấp/thu hồi có revision và lịch sử. Lần gửi lưu actor, revision quyền, chế độ sandbox và thời gian.
- PDF/DOCX tối đa 15 MB, kiểm tra cấu trúc cơ bản, tên tệp và kích thước thực; chặn Word chứa macro, DTD hoặc liên kết gốc ra ngoài. Tệp bất biến, có SHA-256, không đặt tại `wwwroot`; truy vấn danh sách không tải nội dung tệp. Tệp giống nhau của cùng chủ trong cùng đợt không được tạo lại để tránh gửi trùng. Bản sửa phải tải một tệp có nội dung mới.
- Gửi base64 tới endpoint file chính thức. Tên gửi đi dùng mã quét thay tên gốc; toàn bộ nội dung vẫn được gửi. Chỉ đối chiếu Internet; không so với kho chia sẻ, không indexing, không bật AI text detection. Yêu cầu loại trích dẫn, tài liệu tham khảo, mục lục phụ thuộc khả năng nhận diện của dịch vụ.
- Yêu cầu retention **24 giờ sau khi quét hoàn tất**; việc xóa thực tế theo lịch dọn dẹp của Copyleaks. Không cam kết xóa chính xác sau 24 giờ. Không tạo hoặc xuất bản kho tài liệu dùng chung.
- Mỗi báo cáo có duy nhất một mã quét. Khóa DB chặn bấm đồng thời. Lỗi xác định trước khi được nhận (`FAILED`) có thể thử gửi lại **cùng mã**, không đổi chế độ. Lỗi mạng, timeout hoặc HTTP 5xx sau khi gửi chuyển `AWAITING`, không tự retry để tránh tiêu tốn hạn mức thêm. Lỗi dịch vụ qua callback là `PROVIDER_ERROR`, cần quản trị viên đối soát thay vì tự tạo lần mới.
- Webhook `POST /api/report-similarity/copyleaks/{scanId}/{completed|error}` giới hạn 2 MiB, không dùng cookie, xác thực header `X-Copyleaks-Token` bằng HMAC-SHA256 riêng cho mã quét. `scannedDocument.scanId` trong kết quả completed phải trùng URL. Không ghi bí mật trong URL/log. Chỉ nhận score thực trong khoảng 0–100; callback thiếu/sai score không biến thành 0%. Callback trễ/lặp không ghi đè kết quả completed.
- Kết quả hiển thị nguồn Internet và đoạn giới thiệu nguồn từ callback; không tô màu từng vị trí trùng trên PDF/Word. Văn bản được Razor encode, link chỉ cho HTTP/HTTPS; không render HTML nhà cung cấp. API chưa cấu hình hoặc chưa hoàn tất thì không có tỷ lệ. Dữ liệu không đi ra ngoài trong các bộ test.

## Đối soát khi chờ lâu

Với `SUBMITTING`, `QUEUED`, `AWAITING`: kiểm tra scan ID trên phía Copyleaks, endpoint HTTPS, header và lịch sử webhook. Không xóa bản ghi rồi gửi mã mới khi chưa rõ lần cũ, vì có thể phát sinh phí lặp. Dùng khả năng resend webhook của nhà cung cấp khi phù hợp. `PROVIDER_ERROR`: kiểm tra lỗi/quota ở phía dịch vụ. `FAILED`: sửa cấu hình/quyền API/hạn mức trước khi thử lại cùng mã. Chỉ thay webhook secret khi đã có kế hoạch xử lý callback đang chờ; không tự đổi secret theo từng lần khởi động.

## Kiểm thử

```sh
dotnet test InternshipManagement.slnx
```

Kiểm tra tích hợp chỉ cho phép CSDL MySQL 8 bỏ đi tại `127.0.0.1:33319/issue19_tests`. Không dùng CSDL CNPM đang sử dụng.

```sh
export SIMILARITY_TEST_MYSQL='Server=127.0.0.1;Port=33319;Database=issue19_tests;Uid=root;Pwd=;'
dotnet run --project tests/ReportSimilarityChecks -- --prepare
# Để kiểm tra script nâng cấp, xóa CHỈ bốn bảng mới trong CSDL bỏ đi vừa dựng,
# rồi import database/migrations/issue19_report_similarity.sql.
dotnet run --project tests/ReportSimilarityChecks --no-build
```

Các request tới Copyleaks trong test đều dùng `HttpMessageHandler` giả lập. Bao phủ quyền tài liệu và phạm vi, quyền chủ sở hữu, đồng ý gửi, gửi trùng/đồng thời, thiếu cấu hình, quét lỗi, retry cùng ID, sandbox, callback giả mạo/sai ID/lặp/đến sớm, dữ liệu sai định dạng và URL không an toàn.

Kiểm tra HTTP trên app thật với CSDL bỏ đi đó:

```sh
ConnectionStrings__DefaultConnection="$SIMILARITY_TEST_MYSQL" Copyleaks__WebhookSecret=ssssssssssssssssssssssssssssssss ASPNETCORE_ENVIRONMENT=Development dotnet run --project InternshipManagement.Web --no-build --no-launch-profile --urls http://127.0.0.1:5119
# Trong terminal khác:
python3 tests/report_similarity_http.py
```

Chuỗi `s` ở trên chỉ dùng cho fixture local, không dùng khi triển khai. `Enabled=false` và không có API key, nên HTTP test chỉ gửi callback mô phỏng vào app local, không liên hệ Copyleaks.

Kết quả ngày 04/12/2026: **73 unit test, 43 kiểm tra tích hợp MySQL và 20 kiểm tra HTTP pass**. Đã thử SQL nâng cấp trên schema bỏ đi, và EF xác nhận không còn model change thiếu migration. Baseline trước triển khai có 47 test pass và một cảnh báo nullable tại `TopicsController.cs:537`; giữ nguyên cảnh báo sẵn có. Đối chiếu 482 file nội dung trong checkout CNPM gốc không thấy thay đổi/thêm/xóa; không nâng cấp CSDL gốc.

## Tài liệu hợp đồng API

- [Login](https://docs.copyleaks.com/reference/actions/account/login/)
- [Submit File](https://docs.copyleaks.com/reference/actions/authenticity/submit-file)
- [Scan Completed](https://docs.copyleaks.com/reference/data-types/authenticity/webhooks/scan-completed)
- [Data Hubs](https://docs.copyleaks.com/concepts/features/data-hubs)
