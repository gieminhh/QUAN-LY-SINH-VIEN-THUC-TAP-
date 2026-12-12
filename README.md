> **Bản CNPM · #42–#76** — [Cài đặt, kiểm thử và bàn giao](docs/OUTCOMES.md). Bản local dùng migration 001–007 và có thêm các mục **Tiến độ và kết quả**, **Thông báo và GitHub**. Các mục Sprint 1–4 bên dưới mô tả từng giai đoạn trước đó.

<div align="center">
  <img src="assets/logo_dhv.png" alt="Logo Trường Đại học Vinh" width="100">
  <h1>Hệ thống quản lý thực tập và đồ án sinh viên</h1>
  <p><strong>Trường Đại học Vinh · Nhóm N10 · Đề tài 36</strong></p>
  <p>Đồ án học phần Công nghệ phần mềm — Hoàn thành Sprint 1, Sprint 2 và Sprint 3</p>
  <p>ASP.NET Core MVC · .NET 10 · Entity Framework Core · MySQL 8 · Bootstrap 5</p>
</div>

> **Trạng thái Sprint 3:** Đã hoàn thành 4 User Stories trọng tâm (`US-07`, `US-08`, `US-09`, `US-14`) về Quản lý tiến độ công việc, Báo cáo thực tập / đồ án và Tỷ lệ hoàn thành nhiệm vụ. Tích hợp 6 bảng mới (`work_milestones`, `work_tasks`, `task_status_history`, `progress_reports`, `report_attachments`, `report_reviews`) và 1 View (`v_s3_assignment_progress`), nâng tổng quy mô cơ sở dữ liệu lên **35 bảng và 1 view**. Bộ 20 kịch bản chấp thuận đã được cập nhật sau rà soát và cần chạy lại trên CSDL kiểm thử riêng.

---

<a id="gioi-thieu"></a>
## 1. Giới thiệu đề tài

Thực tập và đồ án là những hoạt động quan trọng trong quá trình đào tạo sinh viên, có sự phối hợp giữa phòng đào tạo, khoa/ngành, giảng viên, sinh viên và doanh nghiệp. Việc tổ chức các đợt, quản lý tài khoản, quản lý hồ sơ chuyên môn, xét duyệt đề tài trực tuyến và theo dõi tiến độ, nộp báo cáo định kỳ là nền tảng cốt lõi để theo dõi quá trình thực hiện một cách thống nhất, minh bạch.

**Hệ thống quản lý thực tập và đồ án sinh viên** được nhóm N10 xây dựng trong khuôn khổ đề tài 36, học phần Công nghệ phần mềm. Hệ thống được triển khai trên nền tảng ASP.NET Core 10 MVC, kết nối cơ sở dữ liệu MySQL 8 (`ql_thuctap_doan`), kế thừa nhận diện cổng USMART Trường Đại học Vinh.

---

### Mục lục

- [1. Giới thiệu đề tài](#gioi-thieu)
- [2. Tổng quan các Sprint đã hoàn thành](#tong-quan-sprint)
  - [Sprint 1: Nền tảng xác thực, phân quyền & Quản lý đợt](#sprint-1)
  - [Sprint 2: Quản lý hồ sơ & Quy trình đăng ký, xét duyệt đề tài](#sprint-2)
  - [Sprint 3: Quản lý tiến độ, Giao việc & Báo cáo thực tập / đồ án](#sprint-3)
- [3. Chức năng chi tiết Sprint 2](#chuc-nang-sprint-2)
- [4. Chức năng chi tiết Sprint 3](#chuc-nang-sprint-3)
  - [US-07: Sinh viên cập nhật trạng thái nhiệm vụ](#us-07-s3)
  - [US-08: Sinh viên nộp báo cáo tiến độ và nhật ký thực tập](#us-08-s3)
  - [US-09: Giảng viên nhận xét, duyệt hoặc yêu cầu chỉnh sửa báo cáo](#us-09-s3)
  - [US-14: Tính toán và hiển thị tỷ lệ hoàn thành](#us-14-s3)
- [5. Cơ sở dữ liệu MySQL (35 bảng & 1 view)](#co-so-du-lieu)
- [6. Kiến trúc bảo mật, Ràng buộc kiểm tra & Lưu trữ tài liệu](#bao-mat)
- [7. Cài đặt và chạy dự án](#cai-dat)
- [8. Danh sách tài khoản thử nghiệm](#tai-khoan)
- [9. Kịch bản kiểm thử chấp thuận Sprint 3](#kiem-thu-sprint3)
- [10. Kịch bản trình diễn trước giảng viên (Sprint 3)](#demo-sprint3)
- [11. Kế hoạch phát triển Sprint 4](#phat-trien)

---

<a id="tong-quan-sprint"></a>
## 2. Tổng quan các Sprint đã hoàn thành

<a id="sprint-1"></a>
### Sprint 1: Nền tảng xác thực, phân quyền & Quản lý đợt
- **US-01: Đăng nhập & Đăng xuất:** Xác thực Identity, bảo mật cookie `.VinhUni.Internship.Auth`, tự động điều hướng theo vai trò, chống brute-force (khóa 15 phút sau 5 lần nhập sai).
- **US-02: Quản lý tài khoản (Admin):** CRUD người dùng, phân trang, tìm kiếm, lọc theo vai trò, toggle khóa/mở khóa, bảo vệ Admin cuối cùng.
- **US-03: Phân quyền theo phạm vi (Scope-based Authorization):** Tích hợp bảng `user_role_scopes` với 4 cấp độ: `GLOBAL` (Toàn trường), `FACULTY` (Khoa), `MAJOR` (Ngành), `CAMPAIGN` (Đợt cụ thể).
- **US-05: Quản lý đợt thực tập / đồ án:** Khởi tạo và quản lý đợt, kiểm tra trùng mã, kiểm tra ngày kết thúc sau ngày bắt đầu, chuyển đổi trạng thái: `DRAFT` $\rightarrow$ `OPEN` $\rightarrow$ `CLOSED` $\rightarrow$ `ARCHIVED`.

<a id="sprint-2"></a>
### Sprint 2: Quản lý hồ sơ & Quy trình đăng ký, xét duyệt đề tài
- **US-07 (S2): Quản lý hồ sơ sinh viên:** Xem thông tin học vụ, điểm GPA tích lũy thang 4 và 10, cập nhật kỹ năng chuyên môn, hướng quan tâm, tải lên và quản lý CV cá nhân an toàn.
- **US-08 (S2): Quản lý hồ sơ giảng viên:** Xem và cập nhật học hàm, học vị, bộ môn, chuyên môn, hướng nghiên cứu; Cán bộ quản lý phân bổ hạn mức hướng dẫn sinh viên theo đợt (`lecturer_campaign_quotas`).
- **US-10: Giảng viên đăng ký đề tài:** Quản lý đề tài của tôi, tạo đề tài (bản nháp `DRAFT` hoặc gửi duyệt `PENDING`), chỉnh sửa đề tài nháp/yêu cầu sửa, đính kèm đề cương chi tiết, theo dõi phản hồi.
- **US-11: Cán bộ khoa xét duyệt đề tài:** Lọc danh sách đề tài chờ duyệt theo phạm vi khoa/ngành được cấp, xem chi tiết đề tài, phê duyệt (`APPROVE`), yêu cầu chỉnh sửa (`REQUEST_REVISION` bắt buộc nhận xét), từ chối (`REJECT`), sinh viên xem danh mục đề tài đã duyệt.

<a id="sprint-3"></a>
### Sprint 3: Quản lý tiến độ, Giao việc & Báo cáo thực tập / đồ án
- **US-07: Sinh viên cập nhật trạng thái nhiệm vụ:** Xem danh sách mốc công việc (milestones) và nhiệm vụ (tasks) gắn với phân công (`student_assignments`). Sinh viên cập nhật trạng thái từ `TODO` $\rightarrow$ `IN_PROGRESS` $\rightarrow$ `PENDING_REVIEW`. Lưu vết lịch sử `task_status_history`. Giảng viên xét duyệt hoàn thành `COMPLETED` hoặc yêu cầu làm lại. Tự động đồng bộ `completed_at` (NOT NULL khi hoàn thành, xóa NULL khi hoàn tác).
- **US-08: Sinh viên nộp báo cáo tiến độ và nhật ký thực tập:** Nộp báo cáo định kỳ theo đợt (`PROJECT_PROGRESS`, `INTERNSHIP_DIARY`), tóm tắt công việc đã làm, kết quả đạt được, khó khăn và kế hoạch tiếp theo. Đính kèm tài liệu minh chứng (`report_attachments`: `.pdf`, `.docx` an toàn). Chỉnh sửa báo cáo khi ở trạng thái `SUBMITTED` hoặc sau khi có yêu cầu `REVISION_REQUESTED`.
- **US-09: Giảng viên nhận xét, duyệt hoặc yêu cầu chỉnh sửa:** Giảng viên hướng dẫn xem danh sách báo cáo của sinh viên, xem tệp đính kèm an toàn. Gửi nhận xét trao đổi (`COMMENT`), duyệt nghiệm thu (`APPROVE` $\rightarrow$ `APPROVED`), hoặc yêu cầu chỉnh sửa (`REQUEST_REVISION` $\rightarrow$ `REVISION_REQUESTED`, bắt buộc có nhận xét). Báo cáo đã `APPROVED` bị khóa quyền chỉnh sửa.
- **US-14: Tính toán và hiển thị tỷ lệ hoàn thành:** Tích hợp view `v_s3_assignment_progress` tính toán tỷ lệ % hoàn thành nhiệm vụ thời gian thực theo công thức:
  $$\text{progress\_percent} = \text{ROUND}\left(100.0 \times \frac{\text{completed\_tasks}}{\text{total\_tasks}}, 2\right)$$
  Hiển thị trực quan thanh tiến độ (Progress Bar), tổng số nhiệm vụ, số nhiệm vụ hoàn thành và đang xử lý trên giao diện sinh viên, giảng viên và cán bộ quản lý.

---

<a id="chuc-nang-sprint-2"></a>
## 3. Chức năng chi tiết Sprint 2

- **Quản lý hồ sơ sinh viên:** Hiển thị đầy đủ Mã sinh viên, Họ tên, Email, Lớp sinh hoạt, Ngành, Khoa, Điểm GPA thang 4 và thang 10 theo học kỳ, Kỹ năng và Lĩnh vực quan tâm. Tải lên và tải xuống CV định dạng `.pdf`, `.doc`, `.docx` tối đa 10MB.
- **Quản lý hồ sơ giảng viên & Hạn mức theo đợt:** Hiển thị và cập nhật Học vị, Học hàm, Bộ môn, Chuyên môn và Hướng nghiên cứu. Cán bộ khoa/đào tạo thiết lập số sinh viên tối đa (`max_students`) mà mỗi giảng viên được hướng dẫn trong từng đợt cụ thể.
- **Giảng viên đăng ký đề tài:** Nhập thông tin đề tài, mục tiêu, yêu cầu, lưu `DRAFT` hoặc gửi `PENDING`, đính kèm đề cương chi tiết. Kiểm tra duy nhất mã đề tài trong cùng một đợt.
- **Cán bộ khoa xét duyệt đề tài:** Lọc đề tài theo phạm vi quản lý (`user_role_scopes`). Ba hành động: Phê duyệt (`APPROVE`), Yêu cầu chỉnh sửa (`REQUEST_REVISION`), Từ chối (`REJECT`). Lưu nhật ký lịch sử xét duyệt (`topic_approval_history`). Sinh viên chỉ xem được các đề tài đã `APPROVED`.

---

<a id="chuc-nang-sprint-3"></a>
## 4. Chức năng chi tiết Sprint 3

<a id="us-07-s3"></a>
### US-07 — Sinh viên cập nhật trạng thái nhiệm vụ

1. **Khởi tạo và phân rã công việc:**
   - Giảng viên hướng dẫn khởi tạo các **Mốc công việc (Milestones)** theo giai đoạn của đợt phân công (`student_assignments`).
   - Kiểm tra ràng buộc hợp lệ ngày tháng mốc: `due_on >= starts_on` (hoặc `starts_on` là NULL).
   - Trong mỗi mốc, Giảng viên hoặc Sinh viên khởi tạo các **Nhiệm vụ (Tasks)** cụ thể. Mỗi nhiệm vụ khởi tạo có trạng thái mặc định `TODO`.
2. **Quy trình chuyển đổi trạng thái nhiệm vụ (State Machine):**
   - Sinh viên nhận nhiệm vụ: chuyển từ `TODO` $\rightarrow$ `IN_PROGRESS` (Đang thực hiện).
   - Sinh viên hoàn thành phần việc của mình: gửi nghiệm thu bằng cách chuyển từ `IN_PROGRESS` $\rightarrow$ `PENDING_REVIEW` (Chờ giảng viên duyệt).
   - **Bảo vệ quyền nghiệm thu:** Sinh viên **KHÔNG** thể tự ý chuyển nhiệm vụ sang trạng thái `COMPLETED`. Hành động duyệt hoàn thành chỉ dành riêng cho Giảng viên hướng dẫn của phân công.
   - Giảng viên kiểm tra kết quả và phê duyệt: chuyển từ `PENDING_REVIEW` $\rightarrow$ `COMPLETED`. Hệ thống tự động thiết lập `completed_at = NOW()`.
   - Giảng viên yêu cầu làm lại: có thể hoàn tác từ `COMPLETED` về `IN_PROGRESS`. Hệ thống tự động xóa `completed_at = NULL` để đảm bảo tuân thủ nghiêm ngặt ràng buộc toàn vẹn `chk_s3_task_completed`.
3. **Nhật ký thay đổi trạng thái (`task_status_history`):**
   - Mỗi lần chuyển đổi trạng thái đều ghi lại: trạng thái cũ, trạng thái mới, người thực hiện thay đổi, ghi chú kèm theo và dấu thời gian chính xác.
   - Giao diện chi tiết nhiệm vụ hiển thị dòng thời gian (Timeline) trực quan, minh bạch quá trình làm việc giữa sinh viên và giảng viên.

<a id="us-08-s3"></a>
### US-08 — Sinh viên nộp báo cáo tiến độ và nhật ký thực tập

1. **Nộp báo cáo định kỳ:**
   - Sinh viên lựa chọn loại báo cáo: Báo cáo tiến độ đồ án (`PROJECT_PROGRESS`) hoặc Nhật ký thực tập định kỳ (`INTERNSHIP_DIARY`).
   - Khai báo khoảng thời gian thực hiện (`period_start`, `period_end`), tiêu đề báo cáo, tóm tắt công việc đã hoàn thành (`work_done`), kết quả cụ thể (`result_summary`), khó khăn vướng mắc (`difficulties`) và kế hoạch tuần tiếp theo (`next_plan`).
   - Hệ thống tự động kiểm tra ràng buộc `period_end >= period_start`.
2. **Đính kèm tài liệu minh chứng (`report_attachments`):**
   - Hỗ trợ tải lên tệp tài liệu đi kèm (báo cáo chi tiết, minh chứng mã nguồn, biên bản thực tập...).
   - **Giới hạn định dạng nghiêm ngặt:** Chỉ chấp nhận `.pdf` và `.docx` (ngăn chặn các tệp thực thi độc hại `.exe`, `.bat`, `.js`...).
   - Giới hạn dung lượng tối đa 15MB, kiểm tra dung lượng `size_bytes > 0`.
   - File được lưu trữ ngoài thư mục công cộng `wwwroot` và băm tên file bằng GUID chống tấn công Path Traversal.
3. **Chỉnh sửa và cập nhật báo cáo:**
   - Khi báo cáo đang ở trạng thái Chờ duyệt (`SUBMITTED`), sinh viên có quyền chỉnh sửa nội dung và bổ sung tệp đính kèm. Hệ thống giữ tệp cũ và lưu phiên bản nội dung trước khi cập nhật.
   - Khi báo cáo nhận được yêu cầu sửa (`REVISION_REQUESTED`) từ giảng viên, sinh viên chỉnh sửa nội dung phản hồi. Khi lưu, hệ thống tự động đưa báo cáo quay trở lại trạng thái `SUBMITTED` để chờ duyệt lại.

<a id="us-09-s3"></a>
### US-09 — Giảng viên nhận xét, duyệt hoặc yêu cầu chỉnh sửa báo cáo

1. **Xem xét báo cáo của sinh viên:**
   - Giảng viên hướng dẫn xem danh sách báo cáo tiến độ của tất cả sinh viên do mình phụ trách trong đợt.
   - Tải về và kiểm tra tệp đính kèm an toàn qua Controller có thẩm định quyền (chặn truy cập trái phép từ sinh viên khác hoặc người ngoài phân công).
2. **Ba hành động đánh giá nghiệp vụ (`report_reviews`):**
   - **Gửi nhận xét trao đổi (`COMMENT`):** Nhận xét góp ý cho sinh viên mà không làm thay đổi trạng thái hiện tại của báo cáo.
   - **Yêu cầu chỉnh sửa (`REQUEST_REVISION`):** Bắt buộc phải nhập nhận xét lý do yêu cầu sửa (tuân thủ ràng buộc CHECK `chk_s3_review_reason` trong MySQL: nếu hành động là `REQUEST_REVISION` thì `comment_text` không được rỗng). Báo cáo chuyển sang trạng thái `REVISION_REQUESTED`.
   - **Phê duyệt báo cáo (`APPROVE`):** Đánh giá báo cáo đạt yêu cầu, chuyển trạng thái sang `APPROVED`.
3. **Khóa chỉnh sửa báo cáo:**
   - Ngay sau khi giảng viên duyệt `APPROVED`, báo cáo sẽ bị **khóa quyền chỉnh sửa**. Sinh viên không thể thay đổi thông tin hay xóa tệp đính kèm của báo cáo đã được nghiệm thu.

<a id="us-14-s3"></a>
### US-14 — Tính toán và hiển thị tỷ lệ hoàn thành

1. **View tính toán thời gian thực (`v_s3_assignment_progress`):**
   - Tích hợp View CSDL MySQL tính toán tức thời theo từng phân công sinh viên:
     - `total_tasks`: Tổng số nhiệm vụ được giao trong phân công.
     - `completed_tasks`: Số nhiệm vụ đã được Giảng viên phê duyệt `COMPLETED`.
     - `progress_percent`: Tỷ lệ phần trăm hoàn thành, làm tròn 2 chữ số thập phân (bằng `0.00` nếu chưa có nhiệm vụ nào).
2. **Hiển thị trực quan trên giao diện:**
   - Thanh tiến độ (Progress Bar) động hiển thị trên đầu trang Danh sách nhiệm vụ và Báo cáo tiến độ.
   - Tự động đổi màu sắc thanh tiến độ: màu đỏ cam (< 30%), màu vàng (30% - 70%), màu xanh dương (70% - 99%) và màu xanh lá cây đậm (100% khi hoàn thành xuất sắc).
   - Trang nhiệm vụ đếm riêng trạng thái `IN_PROGRESS` và `PENDING_REVIEW` từ danh sách nhiệm vụ. Hai trang dùng cùng tỷ lệ từ view.
   - Cung cấp API endpoint `/WorkTasks/GetProgress?assignmentId={id}` phục vụ cập nhật tiến độ bất đồng bộ trên giao diện.

---

<a id="co-so-du-lieu"></a>
## 5. Cơ sở dữ liệu MySQL (35 bảng & 1 view)

Database: **`ql_thuctap_doan`** (MySQL 8, InnoDB, UTF-8 MB4).

### Sơ đồ ERD Sprint 3 (Nhiệm vụ, Mốc, Báo cáo & Đánh giá)

```mermaid
erDiagram
    student_assignments ||--o{ work_milestones : "chứa các mốc"
    work_milestones ||--o{ work_tasks : "gồm các nhiệm vụ"
    work_tasks ||--o{ task_status_history : "lịch sử trạng thái"
    AspNetUsers ||--o{ task_status_history : "người đổi trạng thái"

    student_assignments ||--o{ progress_reports : "nộp các báo cáo"
    progress_reports ||--o{ report_attachments : "có tệp đính kèm"
    progress_reports ||--o{ report_reviews : "nhận xét duyệt"
    AspNetUsers ||--o{ report_reviews : "giảng viên nhận xét"

    student_assignments ||--|| v_s3_assignment_progress : "thống kê tiến độ view"

    student_assignments {
        bigint id PK
        bigint campaign_id FK
        bigint student_profile_id FK
        bigint lecturer_profile_id FK
        string assigned_by FK
    }

    work_milestones {
        bigint id PK
        bigint assignment_id FK
        string title
        text description
        date starts_on
        date due_on
    }

    work_tasks {
        bigint id PK
        bigint milestone_id FK
        string title
        text description
        string status
        datetime completed_at
    }

    task_status_history {
        bigint id PK
        bigint task_id FK
        string from_status
        string to_status
        string changed_by_user_id FK
        text note
        datetime changed_at
    }

    progress_reports {
        bigint id PK
        bigint assignment_id FK
        string report_type
        string title
        date period_start
        date period_end
        text work_done
        text result_summary
        string status
        datetime submitted_at
    }

    report_attachments {
        bigint id PK
        bigint report_id FK
        string original_file_name
        string storage_file_name
        bigint size_bytes
        string content_type
    }

    report_reviews {
        bigint id PK
        bigint report_id FK
        string reviewer_user_id FK
        string action
        text comment_text
        datetime reviewed_at
    }

    v_s3_assignment_progress {
        bigint assignment_id PK
        int total_tasks
        int completed_tasks
        decimal progress_percent
    }
```

### Danh mục 6 bảng mới và 1 view bổ sung trong Sprint 3

| STT | Tên bảng / View | Loại | Mô tả chức năng nghiệp vụ |
| :---: | :--- | :---: | :--- |
| 1 | `work_milestones` | Bảng | Quản lý các mốc tiến độ theo đợt phân công (`student_assignments`). Ràng buộc `due_on >= starts_on`. |
| 2 | `work_tasks` | Bảng | Danh sách nhiệm vụ cụ thể của mốc, trạng thái (`TODO`, `IN_PROGRESS`, `PENDING_REVIEW`, `COMPLETED`, `CANCELLED`). Ràng buộc `completed_at` tuân thủ trạng thái `COMPLETED`. |
| 3 | `task_status_history` | Bảng | Nhật ký chuyển trạng thái nhiệm vụ, lưu vết người thực hiện, ghi chú và thời điểm thay đổi. |
| 4 | `progress_reports` | Bảng | Báo cáo tiến độ và nhật ký thực tập của sinh viên. Trạng thái (`SUBMITTED`, `REVISION_REQUESTED`, `APPROVED`). Ràng buộc `period_end >= period_start`. |
| 5 | `report_attachments` | Bảng | Quản lý tệp tài liệu đính kèm báo cáo tiến độ (`.pdf`, `.docx`, dung lượng, SHA-256 hash). Ràng buộc `size_bytes > 0`. |
| 6 | `report_reviews` | Bảng | Nhật ký nhận xét, đánh giá và xét duyệt báo cáo của giảng viên hướng dẫn (`COMMENT`, `REQUEST_REVISION`, `APPROVE`). Ràng buộc: `REQUEST_REVISION` bắt buộc phải có nội dung nhận xét. |
| 7 | `v_s3_assignment_progress` | View | View tổng hợp thống kê số nhiệm vụ hoàn thành, số nhiệm vụ đang làm và % tiến độ theo phân công sinh viên thời gian thực. |

---

<a id="bao-mat"></a>
## 6. Kiến trúc bảo mật, Ràng buộc kiểm tra & Lưu trữ tài liệu

1. **Ràng buộc CHECK ở cấp độ Cơ sở dữ liệu MySQL 8:**
   - `chk_s3_milestone_dates`: Ngày kết thúc mốc phải lớn hơn hoặc bằng ngày bắt đầu (`starts_on IS NULL OR due_on >= starts_on`).
   - `chk_s3_task_completed`: Ràng buộc tính nhất quán của mốc thời gian hoàn thành nhiệm vụ:
     - Khi `status = 'COMPLETED'` thì `completed_at` bắt buộc **NOT NULL**;
     - Khi `status != 'COMPLETED'` thì `completed_at` bắt buộc **NULL**.
   - `chk_s3_report_period`: Khoảng thời gian báo cáo phải hợp lệ: `period_end >= period_start`.
   - `chk_s3_review_reason`: Khi giảng viên yêu cầu chỉnh sửa (`action = 'REQUEST_REVISION'`), nội dung nhận xét `comment_text` bắt buộc phải có dữ liệu (`CHAR_LENGTH(TRIM(comment_text)) > 0`).
   - `chk_s3_report_file_size`: Kích thước tệp đính kèm phải lớn hơn 0 byte (`size_bytes > 0`).
2. **Kiểm soát truy cập và phân quyền (Authorization & Scoping):**
   - Sinh viên chỉ được xem và cập nhật nhiệm vụ, nộp báo cáo trong phạm vi phân công (`assignment_id`) của chính mình.
   - Sinh viên **không có quyền** tự duyệt nhiệm vụ thành `COMPLETED` (hệ thống chặn ở cả giao diện và tầng Service).
   - Giảng viên chỉ được xem, phân công mốc/nhiệm vụ và duyệt báo cáo cho sinh viên mà mình được phân công hướng dẫn. Người ngoài phân công bị từ chối truy cập ngay lập tức.
3. **Lưu trữ tài liệu báo cáo an toàn:**
   - Tệp đính kèm báo cáo tiến độ được lưu trữ trong thư mục riêng biệt của máy chủ: `App_Data/Uploads/Reports/` (nằm ngoài thư mục công cộng `wwwroot`).
   - Tên tệp vật lý được băm bằng mã UUID, lưu trữ tên gốc trong bảng `report_attachments` để trả về đúng khi tải xuống.
   - Mọi thao tác tải file đều được kiểm soát bản quyền qua Action `ProgressReportsController.DownloadAttachment`: chỉ sinh viên sở hữu hoặc giảng viên/cán bộ trong phân công mới được phép tải về.

---

<a id="cai-dat"></a>
## 7. Cài đặt và chạy dự án

### Yêu cầu môi trường
- Hệ điều hành: Windows / Linux / macOS
- **.NET SDK 10** (`dotnet --version` hiển thị `10.x`)
- **MySQL Server 8.0** (cổng mặc định `3306`, Database: `ql_thuctap_doan`)
- **Python 3.8+** (để chạy bộ kiểm thử tự động)

### Khởi chạy ứng dụng
Tại thư mục gốc của dự án, mở Terminal (PowerShell):

```powershell
# Di chuyển vào thư mục web
cd InternshipManagement.Web

# Khởi chạy ứng dụng tại cổng 5064
dotnet run --urls http://localhost:5064
```

Mở trình duyệt truy cập: **[http://localhost:5064](http://localhost:5064)**

---

<a id="tai-khoan"></a>
## 8. Danh sách tài khoản thử nghiệm

Dữ liệu demo chuẩn của hệ thống (tương thích toàn diện với Sprint 1, 2 và 3):

| Tên đăng nhập | Mật khẩu | Họ và tên | Vai trò (Role) | Phân công / Phạm vi nhiệm vụ Sprint 3 |
| :--- | :--- | :--- | :--- | :--- |
| **`demo_prj36_sv`** | `Admin@123` | Đặng Thị Lan Anh | `Student` | Sinh viên K63 CNTT — Phân công đồ án ID #1, cập nhật nhiệm vụ và nộp báo cáo |
| **`demo_prj36_gv`** | `Admin@123` | TS. Nguyễn Văn Giảng Viên | `Lecturer` | Giảng viên hướng dẫn — Giao mốc, nhiệm vụ, duyệt hoàn thành và duyệt báo cáo |
| **`demo_prj36_khoa`**| `Admin@123` | Cán bộ Khoa CNTT | `FacultyManager` | Quản lý tiến độ đồ án & thực tập toàn Khoa CNTT |
| **`demo_prj36_admin`**| `Admin@123`| Quản trị viên Demo | `Admin` | Quản trị hệ thống, giám sát toàn diện |
| **`admin`** | `Admin@123` | Quản trị viên Hệ thống | `Admin` | Tài khoản quản trị cấp cao nhất |

---

<a id="kiem-thu-sprint3"></a>
## 9. Kịch bản kiểm thử chấp thuận Sprint 3

Kịch bản kiểm thử tích hợp tự động toàn diện cho Sprint 3 được cung cấp tại file **[`run_acceptance_tests_sprint3.py`](run_acceptance_tests_sprint3.py)**.

Bộ chấp thuận ghi dữ liệu. Chỉ chạy với máy chủ local kết nối CSDL kiểm thử riêng đã có schema Sprint 3.

```powershell
$env:TEST_ALLOW_WRITES = "1"
python run_acceptance_tests_sprint3.py
```

Kiểm tra upload, lịch sử phiên bản và quá hạn mà không cần MySQL.

```powershell
dotnet run --project tests/Sprint3Checks
```

### 20 kịch bản chấp thuận

Cột kết quả ghi lại lần chạy trước đợt rà soát. Bộ test đã sửa cần một lần chạy tích hợp mới.

| Mã Test | Nội dung kiểm tra | User Story | Kết quả |
| :---: | :--- | :---: | :---: |
| **TC-S3-01** | Giảng viên tạo Mốc công việc (Milestone) mới cho sinh viên | US-07 | **PASS** |
| **TC-S3-02** | Ràng buộc kiểm tra hợp lệ thời gian mốc (`due_on >= starts_on`) | US-07 | **PASS** |
| **TC-S3-03** | Tạo nhiệm vụ (Task) mới khởi tạo trạng thái mặc định `TODO` | US-07 | **PASS** |
| **TC-S3-04** | Sinh viên xem chi tiết nhiệm vụ và dòng thời gian lịch sử | US-07 | **PASS** |
| **TC-S3-05** | Sinh viên cập nhật trạng thái `TODO` $\rightarrow$ `IN_PROGRESS` $\rightarrow$ `PENDING_REVIEW` | US-07 | **PASS** |
| **TC-S3-06** | Kiểm soát quyền: Sinh viên KHÔNG thể tự duyệt hoàn thành `COMPLETED` | US-07 | **PASS** |
| **TC-S3-07** | Giảng viên hướng dẫn phê duyệt hoàn thành nhiệm vụ `COMPLETED` | US-07 | **PASS** |
| **TC-S3-08** | Giảng viên chuyển ngược `COMPLETED` về `IN_PROGRESS` (tự động xóa `completed_at`) | US-07 | **PASS** |
| **TC-S3-09** | Tính toán và hiển thị tỷ lệ hoàn thành từ view `v_s3_assignment_progress` | US-14 | **PASS** |
| **TC-S3-10** | Sinh viên nộp Báo cáo tiến độ đồ án kèm file PDF minh chứng | US-08 | **PASS** |
| **TC-S3-11** | Sinh viên chỉnh sửa báo cáo khi đang ở trạng thái `SUBMITTED` | US-08 | **PASS** |
| **TC-S3-12** | Chặn tệp đính kèm không đúng định dạng cho phép (chỉ nhận `.pdf`, `.docx`) | US-08 | **PASS** |
| **TC-S3-13** | Tải xuống an toàn tệp đính kèm báo cáo tiến độ qua Controller | US-08 | **PASS** |
| **TC-S3-14** | Giảng viên gửi nhận xét (`COMMENT`) mà không đổi trạng thái báo cáo | US-09 | **PASS** |
| **TC-S3-15** | Ràng buộc CHECK: Yêu cầu sửa bắt buộc phải nhập nhận xét lý do | US-09 | **PASS** |
| **TC-S3-16** | Giảng viên yêu cầu chỉnh sửa báo cáo `REQUEST_REVISION` | US-09 | **PASS** |
| **TC-S3-17** | Sinh viên cập nhật báo cáo sau yêu cầu sửa $\rightarrow$ chuyển về `SUBMITTED` | US-08 | **PASS** |
| **TC-S3-18** | Giảng viên phê duyệt báo cáo tiến độ đạt yêu cầu `APPROVED` | US-09 | **PASS** |
| **TC-S3-19** | Báo cáo đã `APPROVED` bị khóa quyền chỉnh sửa đối với sinh viên | US-08/09 | **PASS** |
| **TC-S3-20** | Phân quyền và cô lập dữ liệu: Người ngoài phân công không thể xét duyệt | US-09 | **PASS** |

---

<a id="demo-sprint3"></a>
## 10. Kịch bản trình diễn trước giảng viên (Sprint 3)

Thời lượng dự kiến: **10 – 12 phút**.

1. **Bước 1 — Giảng viên giao việc & tạo mốc tiến độ (US-07):**
   - Đăng nhập tài khoản Giảng viên: `demo_prj36_gv` / `Admin@123`.
   - Vào menu **Nhiệm vụ & Tiến độ** $\rightarrow$ Chọn sinh viên được phân công.
   - Nhấn **Tạo mốc công việc mới**: Nhập "Giai đoạn 1: Khảo sát và thiết kế kiến trúc", chọn hạn nộp.
   - Trong mốc vừa tạo, nhấn **Thêm nhiệm vụ**: "Thiết kế CSDL MySQL 35 bảng". Nhiệm vụ xuất hiện ở cột `TODO`.
2. **Bước 2 — Sinh viên tiếp nhận và cập nhật tiến độ (US-07 & US-14):**
   - Đăng xuất, đăng nhập tài khoản Sinh viên: `demo_prj36_sv` / `Admin@123`.
   - Vào menu **Nhiệm vụ của tôi**: Quan sát thanh tiến độ hiện tại (ví dụ: `0%`).
   - Mở nhiệm vụ "Thiết kế CSDL MySQL 35 bảng", nhấn cập nhật sang **Đang thực hiện (`IN_PROGRESS`)**, nhập ghi chú "Đang phân tích bảng và quan hệ".
   - Sau khi hoàn thành bản vẽ, chuyển trạng thái sang **Chờ duyệt (`PENDING_REVIEW`)**, đính kèm lời nhắn cho thầy cô.
   - Thử nghiệm: Sinh viên không thấy nút chuyển trực tiếp sang `COMPLETED` (đảm bảo tính toàn vẹn nghiệp vụ).
3. **Bước 3 — Giảng viên nghiệm thu nhiệm vụ & Xem tỷ lệ hoàn thành (US-07 & US-14):**
   - Đăng nhập lại `demo_prj36_gv`.
   - Vào chi tiết nhiệm vụ của sinh viên, xem dòng thời gian (Timeline) lịch sử các bước sinh viên đã làm.
   - Nhấn **Phê duyệt hoàn thành (`COMPLETED`)** kèm lời khen "Thiết kế rất chuẩn xác".
   - Quan sát thanh tiến độ và thống kê: Tỷ lệ hoàn thành nhiệm vụ tự động nhảy lên tương ứng (dữ liệu tính toán trực tiếp từ view `v_s3_assignment_progress`).
4. **Bước 4 — Sinh viên nộp báo cáo tiến độ định kỳ (US-08):**
   - Đăng nhập `demo_prj36_sv`, vào menu **Báo cáo tiến độ** $\rightarrow$ Nhấn **Nộp báo cáo mới**.
   - Chọn loại báo cáo `PROJECT_PROGRESS`, nhập tiêu đề "Báo cáo tiến độ tuần 1: Hoàn thành thiết kế hệ thống", chọn khoảng thời gian, nhập tóm tắt công việc và đính kèm file tài liệu `.pdf`.
   - Nhấn **Nộp báo cáo**: Báo cáo xuất hiện với trạng thái **Đã nộp (`SUBMITTED`)**.
5. **Bước 5 — Giảng viên nhận xét & Yêu cầu chỉnh sửa (US-09):**
   - Đăng nhập `demo_prj36_gv`, mở menu **Quản lý báo cáo tiến độ**.
   - Mở chi tiết báo cáo vừa nộp, nhấn tải tệp PDF để đọc nội dung nghiệm thu.
   - Thử nghiệm gửi Yêu cầu sửa không nhập nhận xét $\rightarrow$ Hệ thống cảnh báo bắt buộc nhập lý do.
   - Nhập phản hồi: "Cần bổ sung thêm sơ đồ luồng dữ liệu DFD mức 1" và nhấn **Yêu cầu chỉnh sửa (`REQUEST_REVISION`)**. Báo cáo chuyển sang màu vàng cảnh báo.
6. **Bước 6 — Sinh viên hoàn thiện và Giảng viên duyệt chính thức (US-08 & US-09):**
   - Đăng nhập `demo_prj36_sv`, mở báo cáo: thấy phản hồi yêu cầu sửa của giảng viên.
   - Nhấn **Chỉnh sửa báo cáo**, cập nhật tệp minh chứng mới và lưu lại $\rightarrow$ Trạng thái tự động trở về `SUBMITTED`.
   - Đăng nhập `demo_prj36_gv`, kiểm tra lại và nhấn **Phê duyệt (`APPROVE`)**.
   - Báo cáo chuyển sang màu xanh lá cây `APPROVED`. Đăng nhập lại sinh viên để xác nhận rằng báo cáo đã được nghiệm thu và bị **khóa quyền chỉnh sửa**.

---

<a id="phat-trien"></a>
## 11. Sprint 4 Quản lý tiến độ và Nhật ký thực tập

SP4 bổ sung kế hoạch tuần, nhật ký nháp, xác nhận của người hướng dẫn doanh nghiệp, tổng hợp tuần thiếu nhật ký và lịch gặp/hướng dẫn. Dùng lại nhiệm vụ, tiến độ và luồng duyệt báo cáo SP3.

Chạy migration `database/migrations/005_sprint4_tracking.sql` trước khi khởi động bản mới. Xem [phạm vi, nâng cấp, kiểm thử và demo SP4](docs/SPRINT4.md).

---

**Nhóm thực hiện:** Nhóm N10 — Đề tài 36, học phần Công nghệ phần mềm, Trường Đại học Vinh.
**Phiên bản hiện tại:** Sprint 3 Complete — Ngày 18/11/2026.

## Kiểm tra tương đồng PDF và Word

Tệp đính kèm báo cáo có thể được gửi kiểm tra nguồn Internet qua Copyleaks sau khi người dùng đồng ý. Chưa cấu hình tài khoản API thì không gửi file. Xem [hướng dẫn tích hợp Copyleaks](docs/COPYLEAKS.md); chạy migration `006_plagiarism_copyleaks.sql` trước khi dùng bản mới.

## Đóng góp (Contributors)

Thành viên nhóm N10 đóng góp qua lịch sử commit và pull request của repository. Ngoài ra, hai trợ lý AI tham gia hỗ trợ phát triển:

| Đóng góp | Phần việc |
| --- | --- |
| **Codex** (OpenAI) | Triển khai các hạng mục còn lại của backlog (#42–#76): báo cáo, chấm điểm, ghép cặp, thông báo và bàn giao. |
| **Claude** (Anthropic) | Rà soát logic và vá lỗi: kiểm tra điều kiện khi ghép cặp, thống kê commit GitHub, nhắc hạn, tuần thiếu nhật ký, rubric một bản chính thức, điểm danh/lịch bảo vệ sửa được; thêm migration `008_logic_fixes.sql`. |

Hai trợ lý AI không phải tài khoản GitHub nên không xuất hiện trong danh sách collaborator; phần ghi công nằm ở đây và ở dòng `Co-Authored-By` trong các commit liên quan.
