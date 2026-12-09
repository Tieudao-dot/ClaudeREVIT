# Bàn giao — nghiên cứu quản lý thiết bị

*Ghi chú: tên dự án trong file này đổi sang AIchatREVIT 09/12/2026 ở bước máy chủ quản lý thiết bị (nhánh `rvt/qltb-may-chu`);
phần còn lại của bàn giao giữ nguyên như lúc viết.*

Thread nghiên cứu quản lý thiết bị, mở 09/12/2026 theo lời chủ dự án ("mở thread mới nghiên cứu triển khai file sheet
quản lý thiết bị theo mẫu này… áp dụng tương tự cho thiết bị sử dụng plugin cho Revit của dự án này"). Nhánh
`rvt/quan-ly-thiet-bi`, tách từ `rvt/quy-tac-lam-viec` tại `ccd223a`, thư mục `wt/qltb`. Kết quả là tài liệu, không có
mã, không tạo tài nguyên Google nào.

## Tiến độ

| Mốc | Trạng thái |
| --- | --- |
| Đọc `CLAUDE.md`, `docs/ke-hoach-trien-khai.md` (mục 2.2, 2.5, 4), bản mẫu | Xong 09/12/2026 |
| Tra tài liệu Google, Microsoft, GitHub, Inno Setup | Xong 09/12/2026 (danh sách nguồn bên dưới) |
| `docs/quan-ly-thiet-bi/spec.md` | Xong bản đầu 09/12/2026 |
| `docs/quan-ly-thiet-bi/ke-hoach.md` (phần việc, vị trí trong chuỗi, việc của chủ dự án, rủi ro, bảng con số, điểm cần chốt) | Xong bản đầu 09/12/2026: 17 điểm cần chốt, 24 con số chờ duyệt |
| Rà lần cuối: không tên sản phẩm hay nội dung riêng của dự án kia, không bí mật | Xong 09/12/2026 (tìm theo tên sản phẩm, tên file, số phiên bản, tên định dạng của bản mẫu: không thấy) |
| Commit, đẩy nhánh | Mốc 1 `dc00627` đã đẩy; mốc 2 (kế hoạch) đã đẩy |

Việc còn lại sau thread này: chủ dự án duyệt `ke-hoach.md` mục 6, 7; luồng chính sửa `CLAUDE.md` và
`docs/ke-hoach-trien-khai.md` theo mục 3 của `ke-hoach.md` nếu được duyệt.

Bị dừng giữa chừng thì: đọc bảng trên, mở file đang làm, làm tiếp mục còn thiếu theo tin giao việc (mục "Việc phải
làm" 1–6).

## Nguồn đã đọc (09/12/2026)

Google:

- Quotas for Google services (Apps Script): <https://developers.google.com/apps-script/guides/services/quotas>
- Class Utilities: <https://developers.google.com/apps-script/reference/utilities/utilities>; enum DigestAlgorithm:
  <https://developers.google.com/apps-script/reference/utilities/digest-algorithm>; enum RsaAlgorithm:
  <https://developers.google.com/apps-script/reference/utilities/rsa-algorithm>
- Web Apps: <https://developers.google.com/apps-script/guides/web>
- Content Service: <https://developers.google.com/apps-script/guides/content>
- Create and manage deployments: <https://developers.google.com/apps-script/concepts/deployments>
- Simple triggers: <https://developers.google.com/apps-script/guides/triggers>; Installable triggers:
  <https://developers.google.com/apps-script/guides/triggers/installable>
- LockService và Lock: <https://developers.google.com/apps-script/reference/lock/lock-service>,
  <https://developers.google.com/apps-script/reference/lock/lock>
- Properties Service: <https://developers.google.com/apps-script/reference/properties/properties-service>,
  <https://developers.google.com/apps-script/guides/properties>
- MailApp: <https://developers.google.com/apps-script/reference/mail/mail-app>
- Giới hạn file trên Drive: <https://support.google.com/drive/answer/37603>

Microsoft (đọc qua danh sách nền áp dụng ở siêu dữ liệu trang, vì bảng "Applies to" không hiện khi lấy về):

- `RSA.VerifyData`, `RSA.ImportParameters`, `RSA.Create`, `RSA.ImportFromPem`, `AsymmetricAlgorithm.ImportSubjectPublicKeyInfo`,
  `RSASignaturePadding.Pkcs1`, `SHA256`, `HMACSHA256`, `CryptographicOperations.FixedTimeEquals`, `ProtectedData`,
  `Microsoft.Win32.Registry`, `System.Management`, `HttpClient` trên <https://learn.microsoft.com/en-us/dotnet/api/>

GitHub:

- About releases: <https://docs.github.com/en/repositories/releasing-projects-on-github/about-releases>
- Release assets (REST): <https://docs.github.com/en/rest/releases/assets>
- Rate limits for the REST API: <https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api>
- Linking to releases: <https://docs.github.com/en/repositories/releasing-projects-on-github/linking-to-releases>

Inno Setup:

- Support functions: <https://jrsoftware.org/ishelp/topic_scriptfunctions.htm>; Event functions:
  <https://jrsoftware.org/ishelp/topic_scriptevents.htm>; `PrivilegesRequired`:
  <https://jrsoftware.org/ishelp/topic_setup_privilegesrequired.htm>; hằng số khóa registry:
  <https://jrsoftware.org/ishelp/topic_consts.htm>

Tài liệu trong repo: `CLAUDE.md`, `docs/ke-hoach-trien-khai.md`. Bản mẫu do chủ dự án đưa ngày 09/12/2026 (đọc ngoài
repo, không chép vào repo).

## Chưa kiểm được

- Tên các lựa chọn "Who has access" của web app và việc "Bất kỳ ai" gọi được mà không đăng nhập Google: trang Google
  không liệt kê.
- Câu trả lời của web app sau chuyển hướng tới `script.googleusercontent.com` khi gọi bằng POST từ `HttpClient` của
  .NET Framework 4.8.
- Loại khóa PEM `computeRsaSha256Signature` nhận.
- Số lần gọi web app mỗi ngày, thời gian chờ khóa tối đa của LockService, số ký tự tối đa một ô Sheets.
- Tải qua `releases/latest/download/…` có tính vào giới hạn API GitHub không; `latest` có bỏ qua bản thử không.
- Tài liệu chính thức về `MachineGuid`; người dùng thường đọc được không cần admin.
- `System.Management` trên .NET 8 / 10 cần gói NuGet (suy ra từ trang, chưa thử).
- Inno Setup: gọi HTTP bằng `WinHttp` qua `CreateOleObject`; `DownloadTemporaryFile` dùng để gửi báo gỡ cài đặt.
- Quy định của Anthropic với việc khóa add-in theo thiết bị và bán theo thời hạn: cần hỏi Anthropic.
- Quy định Việt Nam về dữ liệu cá nhân: theo trí nhớ, chưa kiểm.

## Quyết định tự chọn

(Theo tin giao việc: không hỏi, làm theo lựa chọn đề xuất; danh sách đầy đủ ở "Điểm cần chủ dự án chốt" trong
`ke-hoach.md`.)

- Thuật toán ký: RSA-2048, PKCS#1 v1.5, SHA-256. Lý do: Apps Script không có hàm ký nào khác ngoài RSA và HMAC; .NET
  Framework 4.8 kiểm được không cần thư viện ngoài.
- Khóa công khai viết trong mã dạng modulus + exponent, vì `ImportFromPem` / `ImportSubjectPublicKeyInfo` không có trên
  .NET Framework 4.8 / .NET Standard 2.0.
- Mã máy lấy từ `MachineGuid` qua registry, không qua WMI (tránh thêm gói trên .NET 8 / 10).
- Một phong bì có chữ ký cho mỗi lần hỏi, thay vì nhiều dòng ký riêng như bản mẫu.
- Bí mật của máy chủ để trong Script Properties thay vì một file mã riêng.
- Tên hàm chạy tay của máy chủ đặt mới (`kiemTraMayChu`, `dungSheet`, `taoMaNgoaiTuyen`, `batEmailTuan`,
  `tatEmailTuan`), không theo bản mẫu.
- Tách hai mức: mức 1 (bản đầu) và mức 2 (làm sau), chi tiết ở `ke-hoach.md`.
