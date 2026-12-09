# Ký số bộ cài AIchatREVIT — hướng dẫn cho chủ dự án

Viết ngày 09/12/2026 ở đợt nâng cấp N9 (nhánh `rvt/nc9-ky-so`). Tài liệu này dành cho cậu, không cần biết code. Thread
không mua, không tạo, không đọc chứng thư thật nào; mọi bước dưới đây là việc cậu tự làm khi quyết định ký (điểm Đ12 của
`docs/nang-cap/ke-hoach.md`, đề xuất: chưa mua, khi nào phát hành rộng thì mua).

## 1. Ký số là gì, vì sao cần

"Ký số" là gắn tên người phát hành vào file, kèm bằng chứng file không bị sửa sau khi ký. Muốn ký phải có **chứng thư ký
số mã nguồn** (code signing certificate) do một nhà cấp được Windows tin cấp cho cậu, sau khi họ kiểm giấy tờ của cậu.

Bản AIchatREVIT hiện **chưa ký**. Add-in vẫn chạy bình thường, nhưng khách gặp hai cảnh báo:

| Lúc nào | Khách thấy gì | Khi đã ký |
| --- | --- | --- |
| Chạy file cài | Windows SmartScreen: "Windows protected your PC", người phát hành "Unknown publisher"; phải bấm "More info" → "Run anyway" | Hiện tên của cậu (hoặc công ty) là người phát hành. SmartScreen vẫn có thể cảnh báo một thời gian với file mới, giảm dần khi nhiều người tải (Windows tính "uy tín" theo số lượt tải) |
| Mở Revit lần đầu sau khi cài | Hộp "Security - Unsigned Add-In", phải bấm "Always Load" | Revit thấy add-in có chữ ký và tên người phát hành. Revit có thể vẫn hỏi một lần có tin người phát hành này không — **chưa thử trên Revit thật**, xem checklist |

## 2. Thread đã chuẩn bị gì (đợt N9)

- `build.ps1` có bước "4b. Code signing (optional)". **Không có chứng thư** thì bước này in
  `NOT SIGNED (chua ky)` và mọi thứ chạy như cũ. **Có chứng thư** thì nó ký các file `AIchatREVIT*.dll` của add-in cho
  cả bốn đời Revit, rồi Inno Setup ký file cài và trình gỡ cài đặt. Chữ ký có **dấu thời gian** (timestamp): chứng thư hết
  hạn sau này thì chữ ký đã đóng vẫn còn giá trị.
- Việc ký do `installer/sign.ps1` làm, dùng `signtool.exe` của Windows SDK. Chứng thư và mật khẩu chỉ đọc từ biến môi
  trường, không bao giờ in ra màn hình hay nhật ký.
- CI (`.github/workflows/ci.yml`): nếu repo có secret `AICHAT_SIGN_PFX_BASE64` thì CI ký bản build, file cài tải về từ
  trang Actions là bản đã ký. Không có secret thì CI build như cũ và vẫn xanh. File chứng thư chỉ nằm tạm trên máy CI
  trong lúc build rồi bị xoá ngay sau đó.
- Mỗi lần CI chạy, một bước thử ký bằng **chứng thư tự ký** (do máy CI tự sinh lúc chạy, Windows không tin, không lưu lại,
  xoá ở cuối bước) để chắc đường ký hoạt động và mật khẩu không lọt vào nhật ký. Bước này không gửi gì ra ngoài. Từ bước
  test N9 nó thử thêm: mật khẩu có ký tự lạ, sai mật khẩu (phải báo lỗi, không ký), Windows PowerShell 5.1 (bản có sẵn
  trong Windows, cách A có thể dùng) và thư mục có tên lạ.
- Không có bước phát hành, không tạo tag hay release.

## 3. Chọn loại chứng thư

Giá và điều kiện thay đổi theo nhà cấp và theo thời gian: **tra lại lúc mua**. Thread chưa đọc được trang của các nhà cấp
(mạng của phiên chặn), nên bảng dưới đây chỉ là các điểm chung để cậu hỏi lại nhà cấp.

| Loại | Ai mua được | Khách thấy gì | Thủ tục | Ghi chú |
| --- | --- | --- | --- | --- |
| **OV** (chứng thư thường) | Công ty; một số nhà cấp bán cả cho cá nhân | Tên người phát hành; SmartScreen giảm cảnh báo dần theo lượt tải | Gửi giấy tờ (đăng ký kinh doanh hoặc giấy tờ cá nhân), nhà cấp gọi điện / email xác minh; thường vài ngày | Rẻ nhất trong ba loại |
| **EV** (xác minh mở rộng) | Chỉ tổ chức có đăng ký kinh doanh | Như OV | Kiểm kỹ hơn, lâu hơn | Đắt hơn OV. Trước đây EV được SmartScreen tin ngay; theo hiểu biết của thread, Microsoft đã bỏ ưu đãi này từ năm 2024 — **hỏi lại nhà cấp** trước khi trả thêm tiền cho EV |
| **Dịch vụ ký trên mây** (ví dụ dịch vụ ký của Microsoft trên Azure, hoặc dịch vụ của chính các nhà cấp) | Tuỳ dịch vụ; có dịch vụ chỉ nhận người mua ở một số nước | Như OV | Đăng ký tài khoản, xác minh danh tính | Trả theo tháng. CI phải cài thêm phần nối với dịch vụ: **chưa làm ở N9**, cần một đợt nhỏ khi cậu chọn cách này |

Điểm quan trọng: theo quy định chung của các nhà cấp từ khoảng giữa năm 2023, khoá bí mật của chứng thư OV / EV phải nằm
trong **thiết bị phần cứng** (USB token) hoặc dịch vụ trên mây, nhà cấp không giao file `.pfx` để tải về như trước. Vì
vậy:

- Mua dạng **USB token**: cậu ký trên máy Windows của cậu (cách A ở mục 5). CI không ký được vì token không cắm vào máy
  CI.
- Mua dạng **dịch vụ trên mây**: ký được trên máy cậu (qua phần mềm của dịch vụ, cách A) và, sau một đợt nối thêm, trên CI.
- Đường "secret `.pfx` trong repo" (cách B) chỉ dùng được khi nhà cấp hoặc dịch vụ cho cậu một file `.pfx`. Tớ vẫn làm sẵn
  vì nó rẻ, và vì CI dùng đúng đường này để tự thử bằng chứng thư tự ký.

**Đề xuất của thread:** khi phát hành rộng, mua **OV** đứng tên công ty (hoặc tên cậu nếu nhà cấp bán cho cá nhân), dạng
USB token, ký trên máy Windows của cậu theo cách A. Hỏi nhà cấp: giá theo năm, giao token tới Việt Nam mất bao lâu, giấy tờ
cần gửi, có địa chỉ máy chủ dấu thời gian riêng không.

## 4. Mua và xác minh danh tính

1. Chọn nhà cấp (các nhà cấp lớn đều bán chứng thư "Code Signing"). Đọc kỹ: loại OV hay EV, giao dạng USB token hay trên
   mây, thời hạn (1–3 năm), giá gia hạn.
2. Đặt mua bằng tên đúng như trên giấy tờ. Tên này là chữ khách sẽ thấy ở dòng "người phát hành".
3. Gửi giấy tờ nhà cấp yêu cầu; nghe điện thoại / trả lời email xác minh.
4. Nhận USB token (hoặc tài khoản dịch vụ). Cài phần mềm đi kèm token theo hướng dẫn của nhà cấp. **Giữ mật khẩu (PIN) của
   token cho riêng cậu**: không gửi cho ai, không dán vào chat với Claude, không ghi vào file trong repo.
5. Ghi lại ngày hết hạn để gia hạn trước khi hết.

## 5. Ký bản build

### Cách A — trên máy Windows của cậu (USB token hoặc chứng thư trong kho Windows)

Cần: máy Windows, bản clone repo, Inno Setup 6, **Windows SDK** (khi cài chỉ cần tích "Signing Tools for Desktop Apps"),
PowerShell. Không cần build lại: lấy bản build từ CI.

1. Cắm token, mở phần mềm của token, kiểm chứng thư đã hiện.
2. Lấy **dấu vân tay** (thumbprint) của chứng thư: mở PowerShell, chạy
   `Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Format-List Subject, NotAfter, Thumbprint`. Dấu vân tay là
   chuỗi 40 ký tự chữ và số (không phải bí mật, nhưng cũng không cần đưa vào repo).
3. Trên trang Actions của repo, mở lần chạy CI xanh của nhánh muốn phát hành, tải artifact `AIchatREVIT-addin-<commit>`,
   giải nén vào thư mục `out\` ở gốc bản clone (để có `out\Revit2024\` … `out\Revit2027\`). Bản clone phải ở đúng commit
   đó.
4. Trong PowerShell, ở gốc bản clone:
   ```
   $env:AICHAT_SIGN_CERT_SHA1 = '<dấu vân tay 40 ký tự>'
   powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -PackageOnly -RequireInstaller
   ```
   `-PackageOnly` nghĩa là không build lại, chỉ ký và đóng gói lại bộ cài. Token có thể hỏi PIN vài lần (mỗi lần ký).
   Dòng thứ hai gọi `powershell … -ExecutionPolicy Bypass` vì Windows mặc định chặn chạy file `.ps1` (gõ thẳng
   `./build.ps1` thường báo "running scripts is disabled on this system"); cờ này chỉ có hiệu lực cho lần chạy đó. Máy có
   PowerShell 7 thì dùng `pwsh` thay cho `powershell` cũng được. Máy cần có `git` (bước 1 của `build.ps1` kiểm file trong
   repo) và Inno Setup 6.
5. Phải thấy các dòng `signed: AIchatREVIT.Addin.dll …` cho bốn đời và dòng
   `SIGNED: …\out\installer\AIchatREVIT-Setup-<phiên bản>.exe (status Valid, …)`. File cài đã ký nằm ở `out\installer\`.

### Cách B — secret trong repo, CI tự ký (chỉ khi có file `.pfx`)

1. Trên máy cậu, đổi file `.pfx` thành chữ base64 rồi chép vào bộ nhớ tạm:
   `[Convert]::ToBase64String([IO.File]::ReadAllBytes('C:\duong-dan\chung-thu.pfx')) | Set-Clipboard`.
2. GitHub → repo → **Settings** → **Secrets and variables** → **Actions** → **New repository secret**:
   - tên `AICHAT_SIGN_PFX_BASE64`, giá trị: dán từ bộ nhớ tạm;
   - tên `AICHAT_SIGN_PFX_PASSWORD`, giá trị: mật khẩu của file `.pfx`.
3. Chép một đoạn chữ khác vào bộ nhớ tạm để xoá base64 khỏi đó. Không commit file `.pfx` vào repo (`build.ps1` và test
   chặn), không gửi file hay mật khẩu cho ai, kể cả các thread.
4. Lần đẩy nhánh `rvt/…` kế tiếp, log bước "Build bốn đời Revit…" có các dòng `signed:` và `SIGNED:`; artifact
   `AIchatREVIT-Setup-<commit>` là file cài đã ký. Gỡ secret là CI quay lại build chưa ký.

### Các biến môi trường (cho người làm kỹ thuật)

| Biến | Dùng cho | Ghi chú |
| --- | --- | --- |
| `AICHAT_SIGN_CERT_SHA1` | Cách A | Dấu vân tay chứng thư trong kho "Personal" của người dùng hiện tại |
| `AICHAT_SIGN_PFX` | Cách B (CI tự đặt) | Đường dẫn file `.pfx`. Chỉ đặt một trong hai biến này |
| `AICHAT_SIGN_PFX_PASSWORD` | Cách B | Mật khẩu `.pfx`; chỉ `installer/sign.ps1` đọc, không in ra. Mật khẩu có dấu nháy kép (`"`) chỉ dùng được với PowerShell 7.3 trở lên (CI dùng bản này); Windows PowerShell 5.1 không truyền đúng dấu này cho `signtool.exe` nên `sign.ps1` dừng và báo rõ |
| `AICHAT_SIGN_TIMESTAMP_URL` | Tuỳ chọn | Máy chủ dấu thời gian; mặc định `http://timestamp.digicert.com` (dùng được với chứng thư của nhà cấp bất kỳ). Nhà cấp cho địa chỉ riêng thì đặt vào đây. `none` = không lấy dấu thời gian, chỉ để thử |
| `AICHAT_SIGNTOOL` | Tuỳ chọn | Đường dẫn `signtool.exe` nếu không tự tìm được trong Windows SDK |

Dấu cách thừa ở hai đầu giá trị (khi dán) được bỏ qua. `sign.ps1` kiểm mọi giá trị (file `.pfx` có thật, dấu vân tay đủ
40 ký tự, địa chỉ dấu thời gian) trước khi ký, và không bao giờ ký file của bên khác (Revit API, Autodesk, Claude Code) dù
được truyền nhầm.

Lúc ký, `signtool.exe` gửi **mã băm** của file (không phải nội dung file) tới máy chủ dấu thời gian. Đó là thứ duy nhất
bước ký gửi ra ngoài.

## 6. Cách thử

Theo `docs/checklist-nc9.md`: chuột phải file cài → **Properties** → thẻ **Digital Signatures** → chọn chữ ký →
**Details**: phải thấy "This digital signature is OK", tên người phát hành và ngày giờ ở mục dấu thời gian. Làm như vậy với
trình gỡ cài đặt và một file `.dll` của add-in sau khi cài, rồi mở Revit xem còn hộp "Unsigned Add-In" không.

## 7. Khi có sự cố

- Mất USB token, lộ mật khẩu `.pfx`: báo ngay nhà cấp để **thu hồi** chứng thư; gỡ secret trong repo (cách B).
- Chứng thư hết hạn: bản đã ký trước đó vẫn hợp lệ nhờ dấu thời gian; bản mới phải ký bằng chứng thư đã gia hạn.
- `build.ps1` báo `signtool.exe not found`: cài Windows SDK (mục "Signing Tools for Desktop Apps") hoặc đặt `AICHAT_SIGNTOOL`.
- Báo `signtool.exe failed with exit code 1` kèm dòng "The specified PFX password is not correct": sai mật khẩu `.pfx`
  (cách B: sửa secret `AICHAT_SIGN_PFX_PASSWORD`). Không file nào được ký, bộ cài không được đóng gói.
- Báo `cannot pass a .pfx password that has a double quote`: chạy bằng `pwsh` (PowerShell 7) thay cho `powershell`, hoặc
  xuất lại file `.pfx` với mật khẩu không có dấu `"`.
- Đổi tên người phát hành (ví dụ chuyển từ tên cá nhân sang công ty) cần chứng thư mới; SmartScreen tính lại uy tín từ đầu.

## 8. Phần chưa kiểm được

- Chưa ký bằng chứng thư thật nào; chưa xem SmartScreen và hộp cảnh báo của Revit với bản đã ký (cần Windows có Revit và
  chứng thư của cậu).
- Dấu thời gian chỉ được kiểm bằng mắt khi có chứng thư thật (bước thử trên CI cố ý không gửi gì ra ngoài).
- Giá, điều kiện, các thay đổi của Microsoft về SmartScreen và EV: chưa đọc được nguồn chính (mạng của phiên chặn
  `learn.microsoft.com`); tra lại lúc mua.
