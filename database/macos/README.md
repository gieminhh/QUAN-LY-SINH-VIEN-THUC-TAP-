# Chuyển toàn bộ CSDL sang macOS

Đây là bản sao CSDL **đang dùng trên Windows**, gồm cấu trúc, dữ liệu, khóa chính/ngoại, chỉ mục, CHECK, AUTO_INCREMENT, tài khoản Identity, phân quyền và view tiến độ. Không phải bản SQL demo Sprint 1. Số bảng, số bản ghi, phiên bản máy nguồn và mã kiểm tra tệp nằm trong `manifest.json`.

`App_Data/` đi kèm chứa các tệp đính kèm, lịch sử phiên bản báo cáo và các bản sao lưu cũ có trên máy nguồn. Tên đăng nhập và mật khẩu ứng dụng được giữ nguyên. Mật khẩu MySQL của máy Mac được tạo riêng trong `.env`, không dùng mật khẩu MySQL máy Windows.

## 1. Chuyển tệp

Chép cả thư mục mã nguồn hiện tại của dự án và gói ZIP này sang Mac. Mã nguồn phải bao gồm những thay đổi Sprint 3 hiện có trên máy Windows; chỉ tải bản đã commit có thể thiếu các tệp chưa commit. Khi chép mã nguồn, bỏ `bin`, `obj` và `InternshipManagement.Web/App_Data` vì dữ liệu App_Data đã có trong gói này.

Giải nén ZIP vào một thư mục riêng. Các lệnh bên dưới chạy trong thư mục vừa giải nén, nơi có `compose.yaml`. Cần Docker Desktop đang mở và .NET SDK 10 để chạy ứng dụng. Chọn bộ cài phù hợp với chip Apple Silicon hoặc Intel của máy.

## 2. Khôi phục tự động

Ví dụ mã nguồn ở `~/Documents/CNPM - N10 PRJ36`:

```bash
bash restore-macos.sh "$HOME/Documents/CNPM - N10 PRJ36"
```

Script kiểm tra mã SHA-256 của gói, tạo MySQL, nhập SQL vào CSDL trống, đối chiếu số bản ghi của từng bảng/view, chép App_Data và ghi cấu hình kết nối cho dự án. Cấu hình Development cũ được sao lưu trước khi thay. Script dừng nếu CSDL hoặc App_Data đích đã có dữ liệu.

MySQL chạy tại `127.0.0.1:3307`, database `ql_thuctap_doan`, user `prj36`. Xem mật khẩu trong `.env`. Cổng 3307 giúp dùng song song với MySQL đã cài sẵn trên Mac. Mật khẩu này đã khớp với `appsettings.macos.json`; giữ hai tệp đồng bộ nếu tự thay đổi. `.env` chỉ có tác dụng khởi tạo user/mật khẩu khi volume MySQL còn trống.

## 3. Chạy dự án

```bash
cd "$HOME/Documents/CNPM - N10 PRJ36"
dotnet restore InternshipManagement.Web
dotnet run --project InternshipManagement.Web --launch-profile http
```

Mở địa chỉ HTTP xuất hiện trong Terminal. Đăng nhập bằng tài khoản và mật khẩu đang dùng trên Windows. Cấu hình Mac tắt việc thêm dữ liệu demo lúc khởi động (`Database:SeedDemoData=false`).

Nếu máy Mac đã đặt biến môi trường `ConnectionStrings__DefaultConnection`, hãy bỏ giá trị cũ (`unset ConnectionStrings__DefaultConnection`) trước khi chạy để ứng dụng đọc cấu hình vừa chép.

Những lần sau, khởi động CSDL bằng `docker compose up -d` trong thư mục gói rồi chạy ứng dụng. Dừng CSDL bằng `docker compose stop`. Giữ thư mục gói và volume Docker để tiếp tục sử dụng dữ liệu.

## Nhập thủ công vào MySQL có sẵn

Chạy `SELECT @@lower_case_table_names;` trước. Giá trị phải là `1` hoặc `2` vì mã nguồn dùng cả `AspNetUsers` và `aspnetusers`. Với giá trị `0`, dùng MySQL trong Compose đi kèm. Thiết lập này phải có từ lúc khởi tạo thư mục dữ liệu MySQL, không thể đổi trực tiếp trên một instance đã có dữ liệu.

Tạo **database trống** rồi nhập (MySQL 8.0.16 trở lên):

```bash
mysql -u root -p -e 'CREATE DATABASE ql_thuctap_doan CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;'
mysql --default-character-set=utf8mb4 -u root -p ql_thuctap_doan < ql_thuctap_doan_full.sql
mysql --default-character-set=utf8mb4 -u root -p ql_thuctap_doan < verify.sql
```

Tất cả dòng kiểm tra cần bắt đầu bằng `OK`. SQL không chứa `CREATE DATABASE`/`USE`, nên có thể chọn tên database khác và sửa chuỗi kết nối tương ứng. File chứa `DROP TABLE`/`DROP VIEW` phục vụ khôi phục; chỉ nhập vào database trống. Đây là bản đầy đủ, không cần chạy lại các migration `000`–`004` hay nhập bản demo.

Chép toàn bộ `App_Data` vào `InternshipManagement.Web/App_Data`. Đặt cấu hình kết nối theo tài khoản/cổng MySQL thực tế; `appsettings.macos.json` đi kèm dành cho Compose nên cần chỉnh nếu nhập thủ công.

Tài khoản máy chủ MySQL (`root`, quyền quản trị server) không nằm trong SQL dự án. Tài khoản đăng nhập website nằm trong các bảng Identity và đã được giữ nguyên.

## Kiểm chứng và tài liệu

`verification.json` ghi kết quả thử nhập lại vào một CSDL tạm trên máy nguồn: so sánh cấu trúc bảng, số bản ghi và CHECKSUM dữ liệu; CSDL nguồn không bị sửa. Kiểm thử đó không thay thế việc chạy ứng dụng thực tế trên Mac. `SHA256SUMS` dùng để kiểm tra các tệp không bị thay đổi khi chuyển máy.

- [MySQL: xuất và khôi phục bằng mysqldump](https://dev.mysql.com/doc/refman/8.0/en/mysqldump.html)
- [MySQL: phân biệt hoa thường trong tên bảng](https://dev.mysql.com/doc/refman/8.0/en/identifier-case-sensitivity.html)
- [Docker: image MySQL chính thức](https://hub.docker.com/_/mysql)
