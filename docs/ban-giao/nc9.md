# Bàn giao — đợt nâng cấp N9: chuẩn bị ký số bộ cài; ghi chú MCP server của Autodesk

*09/12/2026. Nhánh `rvt/nc9-ky-so`, tách từ `origin/rvt/qltb-skill-admin-test` (`767e21f`, cuối bước 17c), gộp
`origin/rvt/quy-tac-lam-viec` (`a1f86d1`), lấy `docs/nang-cap/ke-hoach.md` từ `origin/rvt/nang-cap-ke-hoach` (commit
`350f4ef`). Commit mã `79e46bb`, sửa theo CI `c6d895b`. Lượt 3 (làn khung chat), chạy song song với N7, N8. Chưa chạy trên Revit thật, chưa ký
bằng chứng thư thật (không có, không mua, không tạo, không đọc).*

## Tiến độ

| Bước | Kết quả |
| --- | --- |
| Đọc kế hoạch (mục N9, 5, 7 Đ11–Đ12, 9, 11), `CLAUDE.md`, bàn giao gd6 | xong |
| `installer/sign.ps1` (mới), bước 4b trong `build.ps1`, `-PackageOnly`, `SignTool` có điều kiện trong `AIchatREVIT.iss` | xong |
| CI: chuẩn bị chứng thư từ secret, xoá sau build, bước thử ký bằng chứng thư tự ký | xong |
| Test: 4 test mới thay `Script_IsNotSigned_…`, `sign.ps1` vào test ASCII, nới một dòng `BuildLayoutTests` | xong |
| Tài liệu `ky-so.md`, `mcp-autodesk.md`, checklist `checklist-nc9.md` | xong |
| Build bốn đời, toàn bộ test, `-p:AllTestFrameworks=true`, chạy thử `build.ps1` trên Linux | xong (mục "Đã kiểm") |
| CI | xanh ở lượt sửa thứ nhất, lần chạy `48404497498` trên `c6d895b` (mục "CI") |

## Đã làm

**Ký số tuỳ chọn** (không có chứng thư thì không đổi gì so với trước):

- `installer/sign.ps1` (mới, ASCII): ký các file được truyền vào bằng `signtool.exe` (`/fd SHA256`, `/tr` + `/td SHA256`
  dấu thời gian RFC 3161, `/d AIchatREVIT`). Chứng thư chỉ lấy từ biến môi trường: `AICHAT_SIGN_PFX` +
  `AICHAT_SIGN_PFX_PASSWORD` (file `.pfx`) hoặc `AICHAT_SIGN_CERT_SHA1` (kho Windows: USB token, dịch vụ trên mây có
  phần mềm đưa chứng thư vào kho); đặt cả hai thì báo lỗi. Tuỳ chọn `AICHAT_SIGN_TIMESTAMP_URL` (`none` = không dấu thời
  gian, chỉ để thử) và `AICHAT_SIGNTOOL`. Tìm `signtool.exe` trong Windows SDK mới nhất, rồi PATH. Không in danh sách đối
  số; chữ signtool in ra được che mật khẩu; ký xong kiểm `Get-AuthenticodeSignature` có người ký. Không phải Windows thì
  báo lỗi rõ.
- `build.ps1`: bước `== 4b. Code signing (optional)` sau bước kiểm `out/`, trước `check-package.ps1`. Không có chứng thư
  (`Test-SigningConfigured` sai) thì in `NOT SIGNED (chua ky)`. Có thì ký `out/Revit<đời>/AIchatREVIT/AIchatREVIT*.dll`
  (chỉ DLL của dự án, không ký thư viện của bên khác) và truyền cho ISCC `/DSignToolName=aichatrevit` cùng
  `/Saichatrevit=$q<powershell>$q … -File $q<repo>\installer\sign.ps1$q $f`: Inno Setup ký file cài và trình gỡ cài đặt.
  Lệnh truyền cho ISCC chỉ có đường dẫn, không có mật khẩu (ISCC kế thừa biến môi trường). Có chứng thư mà file cài ra không
  có chữ ký thì báo lỗi. `build.ps1` không đọc biến mật khẩu.
- `build.ps1 -PackageOnly` (mới): không xoá `out/`, không build, không test; dùng bản add-in đã có trong `out/` để ký (nếu
  có chứng thư) và đóng gói lại. Dùng cho: chủ dự án cắm USB token, giải nén artifact của CI vào `out/` rồi ký trên máy
  mình (cách A của `ky-so.md`); bước CI thử ký.
- `installer/AIchatREVIT.iss`: `SignTool={#SignToolName}` + `SignedUninstaller=yes` trong khối `#ifdef SignToolName`;
  sửa chú thích đầu file. Không thêm mục, không thêm file vào gói.
- `.github/workflows/ci.yml`:
  - bước **Chuẩn bị chứng thư ký số (chỉ khi có secret)**: không có secret `AICHAT_SIGN_PFX_BASE64` thì in
    "NOT SIGNED (chua ky)", thoát 0; có thì giải base64 ra `RUNNER_TEMP\aichat-sign-<guid>\cert.pfx`, báo đường dẫn qua
    `GITHUB_ENV`, không in nội dung;
  - bước build nhận `AICHAT_SIGN_PFX_PASSWORD` từ secret qua `env:`;
  - bước **Xoá chứng thư ký số tạm** (`if: always()`) ngay sau build: xoá thư mục tạm, xoá biến;
  - bước cuối **Thử bước ký bằng chứng thư tự ký (sinh lúc chạy, không lưu)**: không có secret thì kiểm file cài và DLL của
    bản build chính **chưa ký** (bỏ qua sạch); sinh chứng thư tự ký và mật khẩu ngẫu nhiên (che bằng `::add-mask::`), xuất
    `.pfx` vào thư mục tạm, gỡ khỏi kho ngay; chạy `build.ps1 -PackageOnly -RequireInstaller` với
    `AICHAT_SIGN_TIMESTAMP_URL=none` (không gửi gì ra ngoài); kiểm log không chứa mật khẩu, file cài và mọi DLL bốn đời ký
    đúng chứng thư đó; `finally` xoá chứng thư và thư mục. Bước nằm sau mọi bước lưu artifact (nó ghi đè `out/` bằng bản ký
    thử). Bước này chặn CI (không `continue-on-error`): đỏ là đường ký hỏng;
  - các bước thử cài, thử cổng, PDF, ảnh giao diện giữ nguyên. Không thêm bước phát hành.

**Tài liệu:** `docs/nang-cap/ky-so.md` (cho chủ dự án: ký số là gì, khách thấy gì, chọn OV / EV / dịch vụ trên mây, mua
và xác minh, cách A USB token trên máy mình, cách B secret trong repo, biến môi trường, cách thử, sự cố, phần chưa kiểm;
chi phí ghi "tra lại lúc mua"), `docs/nang-cap/mcp-autodesk.md` (chép mục 9 của kế hoạch, cập nhật theo kết quả tìm kiếm
cùng ngày), `docs/checklist-nc9.md`.

## File đã chạm

| File | Ghi chú |
| --- | --- |
| `build.ps1`, `.github/workflows/ci.yml`, `installer/AIchatREVIT.iss` | file của N9 theo mục 5 của kế hoạch |
| `installer/sign.ps1` | **file mới ngoài bảng mục 5**: cần một script riêng để ISCC gọi khi ký file cài mà không đưa mật khẩu lên dòng lệnh ISCC có thể in ra |
| `tests/AIchatREVIT.Tests/InstallerTests.cs` | file của N9 (mục 5 ghi "có thể"): thay `Script_IsNotSigned_UntilTheOwnerHasACertificate` bằng `Installer_IsSignedOnlyWhenBuildScriptPassesASignTool`, `BuildScript_SignsOnlyWithACertificate_AndOtherwiseSaysNotSigned`, `SignScript_ReadsTheCertificateOnlyFromTheEnvironment_AndNeverPrintsThePassword`, `Ci_SignsOnlyWithTheRepoSecret_AndDeletesTheTemporaryCertificate`; thêm `sign.ps1` vào test ASCII |
| `tests/AIchatREVIT.Tests/BuildLayoutTests.cs` | **file chung ngoài bảng**, sửa tối thiểu: `CiWorkflow_CallsExistingScripts_AndHasNoReleaseMode` trước cấm mọi `secrets.` trong `ci.yml`; nay chỉ cho đúng hai secret ký số `AICHAT_SIGN_PFX_BASE64`, `AICHAT_SIGN_PFX_PASSWORD` (kế hoạch yêu cầu CI đọc secret) |
| `docs/nang-cap/ky-so.md`, `docs/nang-cap/mcp-autodesk.md`, `docs/checklist-nc9.md`, `docs/ban-giao/nc9.md` | mới |
| `docs/nang-cap/ke-hoach.md` | lấy nguyên từ `rvt/nang-cap-ke-hoach` (commit riêng `350f4ef`), không sửa |

Không sửa `src/`, `installer/check-package.ps1` (đã chặn `.pfx` trong `out/`, không cần đổi), `README.md`,
`docs/tong-quan.md`, `CLAUDE.md`, phần quản lý thiết bị.

## Đã kiểm

- Build bốn đời Revit (`-p:RevitVersion=2024..2027 -p:EnableWindowsTargeting=true`): 0 cảnh báo, 0 lỗi.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): **1262/1262** đạt. `-p:AllTestFrameworks=true`: biên dịch
  đủ ba nền, 0 cảnh báo, 0 lỗi.
- `pwsh build.ps1 -SkipTests` trên Linux: bước 4b in `NOT SIGNED (chua ky)`, check-package đạt, ISCC bỏ qua (không có).
  `-PackageOnly`: không build, dùng `out/` sẵn có. Đặt `AICHAT_SIGN_PFX` trên Linux: dừng với "Signing needs Windows".
  Gọi `sign.ps1` không có biến nào: dừng với "No certificate…".
- Cấy lỗi: thêm `Write-Host` in mật khẩu vào `sign.ps1` → `SignScript_…` đỏ; bỏ lại thì xanh.
- `RepoHygieneTests` và bước 1 của `build.ps1` vẫn chặn `.pfx`, `.p12`, `.pem`, `.key` trong repo (đã có, kiểm lại).
- Repo riêng tư (kiểm bằng `gh api`, 09/12/2026).

## CI

| Lần chạy | Commit | Kết quả |
| --- | --- | --- |
| `48402681095` | `79e46bb` | **đỏ** ở bước cuối "Thử bước ký…": phần ký thật đạt hết (signtool ký 10 DLL × 4 đời, ISCC ký file cài qua `sign.ps1`, `SIGNED: …AIchatREVIT-Setup-0.0.1.exe (status UnknownError, signer CN=AIchatREVIT CI self-signed test)`), nhưng script kiểm liệt kê DLL bằng `Get-ChildItem -Path 'out/Revit*/AIchatREVIT' -Filter …` không thấy file nào trên Windows (lỗi của bước kiểm, không phải của đường ký). Mọi bước khác xanh |
| `48404497498` | `c6d895b` | **xanh** (lượt sửa 1/3): liệt kê DLL theo từng đời, đời nào không có DLL thì báo lỗi; thêm test chặn ký tự đại diện ở thư mục giữa |

Số liệu lần chạy xanh `48404497498`: test 1262/1262 đạt ở cả ba nền (net48, net8.0, net10.0; ba dòng `Total tests: 1262`,
`Passed: 1262`); build chính in `NOT SIGNED (chua ky)` ở bước 4b và bước 5; thử cài `RESULT: all checks passed.`; ảnh giao
diện `UI snapshot exit=0 images=32`; bước thử ký: `== SIGNTEST no secret: installer and DLLs are not signed (skipped
cleanly): 41 files`, `== SIGNTEST signed with the self-signed test certificate: 41 files (installer + DLLs), password not in
the log`, `== SIGNTEST cleanup: test certificate removed: True`. `signtool.exe` tìm được ở
`C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\`. Trạng thái `UnknownError` là đúng với chứng thư tự ký
(Windows không tin gốc); chứng thư mua sẽ là `Valid`. Bước thử ký mất khoảng 10 giây (không build lại).

## Quyết định tự chọn

| # | Quyết định | Lý do | Đổi lại thế nào |
| --- | --- | --- | --- |
| 1 | Thêm `installer/sign.ps1` (file ngoài bảng mục 5) thay vì để ISCC gọi thẳng `signtool … /p <mật khẩu>` | ISCC có thể in lệnh ký ra log khi lỗi; script đọc mật khẩu từ biến môi trường nên lệnh ISCC chỉ có đường dẫn | Bỏ script, đưa lệnh signtool vào `/S` (không khuyên) |
| 2 | Máy chủ dấu thời gian mặc định `http://timestamp.digicert.com` (hằng số đầu `sign.ps1`), đổi bằng `AICHAT_SIGN_TIMESTAMP_URL` | Miễn phí, dùng được với chứng thư của nhà cấp bất kỳ, có trong tài liệu signtool của Microsoft (theo hiểu biết; trang Microsoft bị mạng chặn) | Sửa hằng số hoặc đặt biến |
| 3 | Thêm `build.ps1 -PackageOnly` | Ký bằng USB token phải làm trên máy chủ dự án, không cần build lại; CI dùng để thử ký mà không build lại (đỡ phút CI) | Bỏ cờ và bước thử ký trên CI |
| 4 | Hỗ trợ cả `.pfx` và dấu vân tay trong kho Windows | Từ khoảng giữa 2023 chứng thư OV / EV giao trên USB token hoặc dịch vụ trên mây, thường không có `.pfx`; chỉ `.pfx` thì cách B khó dùng thật | — |
| 5 | Chỉ ký `AIchatREVIT*.dll` | Không ký thay thư viện của bên khác (nếu sau này có, ví dụ PDFsharp dự phòng) | Đổi bộ lọc trong bước 4b |
| 6 | Bước CI thử ký chặn CI, đặt cuối, không lấy dấu thời gian | Đỏ nghĩa là đường ký hỏng; không gửi gì ra ngoài; không làm bẩn artifact | Thêm `continue-on-error: true` nếu máy CI thiếu Windows SDK |
| 7 | Dịch vụ ký trên mây trên CI chưa làm | Mỗi dịch vụ cần phần nối riêng, chưa biết cậu chọn dịch vụ nào | Một đợt nhỏ khi chọn |

## Con số chờ chủ dự án duyệt

Không có số nào khách thấy. (Số kỹ thuật bên trong: bước CI thử ký giới hạn 15 phút; chứng thư tự ký hạn 1 ngày.)

## Lời văn chờ duyệt

Không có chữ mới khách thấy trong add-in hay bộ cài. Chữ mới chỉ nằm trong log build (tiếng Anh, ASCII) và tài liệu cho chủ
dự án.

## Việc cho bước gộp G3

- `build.ps1` (danh sách checklist, mục 3.4 kế hoạch): thêm `@('docs/checklist-nc9.md', 'HUONG-DAN-THU-NC9.md')`. N9 không
  sửa danh sách đó. Chỗ chồng có thể có với N7 / N8: không (N7, N8 không sửa `build.ps1`, `ci.yml`, `installer/`).
- Đề xuất cho mục "Build và test" của `CLAUDE.md` (luồng chính hoặc G3 ghi): "Ký số (đợt N9, 09/12/2026, chi tiết
  `docs/ban-giao/nc9.md`, hướng dẫn chủ dự án `docs/nang-cap/ky-so.md`): tuỳ chọn, chỉ khi có biến môi trường
  `AICHAT_SIGN_PFX` (+ `AICHAT_SIGN_PFX_PASSWORD`) hoặc `AICHAT_SIGN_CERT_SHA1`; `build.ps1` bước 4b ký `AIchatREVIT*.dll`,
  ISCC ký file cài và trình gỡ cài đặt qua `installer/sign.ps1` (chỉ script này gọi signtool và đọc mật khẩu); không có thì
  in `NOT SIGNED (chua ky)`. `build.ps1 -PackageOnly` ký và đóng gói lại `out/` sẵn có. CI ký khi repo có secret
  `AICHAT_SIGN_PFX_BASE64` / `AICHAT_SIGN_PFX_PASSWORD` (chỉ hai secret này được phép trong `ci.yml`), bước cuối thử ký bằng
  chứng thư tự ký sinh lúc chạy."
- `README.md`, `docs/tong-quan.md`: câu "Chưa ký số" thành "Chưa ký số; chỗ ký đã chuẩn bị (`docs/nang-cap/ky-so.md`)".

## Việc cho bước test N9

- Đọc log CI bước thử ký: ba dòng `== SIGNTEST …`; kiểm không có mật khẩu (kể cả dạng che) ở chỗ lạ.
- Thử lách: `AICHAT_SIGN_PFX` trỏ file không có; cả hai biến; dấu vân tay sai định dạng; URL dấu thời gian có dấu ngoặc kép
  hay khoảng trắng; đường dẫn repo có khoảng trắng (lệnh `/S` dùng `$q`); mật khẩu có ký tự đặc biệt (`"`, `$`, `;`).
- Cân nhắc thử trên CI cả Windows PowerShell 5.1 (`shell: powershell`) cho `sign.ps1` (script ghi là chạy được trên 5.1;
  chưa thử).
- Kiểm trình gỡ cài đặt có chữ ký trong bản ký thử (hiện chỉ kiểm file cài và DLL; trình gỡ nằm trong file cài, phải cài
  mới thấy).

## Phần chưa kiểm được

- Chưa ký bằng chứng thư thật; chưa xem SmartScreen và hộp "Unsigned Add-In" của Revit với bản đã ký; dấu thời gian chỉ
  kiểm được khi có chứng thư thật (checklist phần B).
- Trang Microsoft (`learn.microsoft.com`) và Autodesk (`www.autodesk.com`, `help.autodesk.com`) bị mạng của phiên chặn:
  cờ signtool viết theo hiểu biết, đối chiếu bằng bước CI thử ký; ghi chú MCP Autodesk chỉ theo phần tóm tắt của kết quả
  tìm kiếm.
- Chưa chạy trên Revit thật.
