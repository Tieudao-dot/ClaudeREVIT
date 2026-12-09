# Bàn giao — test đợt nâng cấp N9 (chuẩn bị ký số bộ cài)

*09/12/2026. Nhánh `rvt/nc9-test`, tách từ `origin/rvt/nc-gop-3` (`493b2de`), gộp `origin/rvt/quy-tac-lam-viec` (đã có,
không đổi gì). Agent test mới, chưa viết N9. Chạy song song với test N7, N8; chỉ sửa file của N9. Chưa chạy trên Revit thật,
chưa ký bằng chứng thư thật (không có, không mua, không tạo, không đọc); chứng thư tự ký chỉ sinh trong CI lúc chạy.*

## Tiến độ

| Bước | Commit | Kết quả |
| --- | --- | --- |
| Rà mã `installer/sign.ps1`, phần ký của `build.ps1`, `ci.yml`, `AIchatREVIT.iss`, `ky-so.md`, log CI của G3 | — | 4 lỗi, xem dưới |
| Sửa lỗi, thêm 2 test chạy thật, mở rộng bước CI thử ký | `ee5eaa8` | CI xanh lần đầu (`48416983196`) |
| Cấy 18 lỗi | — | test bắt cả 18 |
| Tài liệu `ky-so.md`, `checklist-nc9.md` | `8bbbb5d` | chỉ tài liệu (CI bỏ qua lần đẩy chỉ sửa `docs/**`) |
| Bàn giao này, kết quả CI | (commit này) | — |

## Đã kiểm

Đối chiếu "Điều kiện xong" của N9 (kế hoạch mục LƯỢT 3) và lời dặn của brief:

- **Không có chứng thư thì bỏ qua sạch, vẫn build được:** chạy `pwsh build.ps1 -PackageOnly` trên Linux: bước 4b in
  `NOT SIGNED (chua ky)`, kiểm gói đạt, ISCC bỏ qua (không có). Trên CI: build chính in hai dòng `NOT SIGNED (chua ky)`,
  bước thử ký xác nhận file cài và 40 DLL bốn đời chưa ký. Hàm `Test-SigningConfigured` nay được test chạy thật.
- **Chỉ hai secret** `AICHAT_SIGN_PFX_BASE64` / `AICHAT_SIGN_PFX_PASSWORD` trong `ci.yml`, đọc qua `env:` của bước
  (`BuildLayoutTests`, `InstallerTests`; cấy secret thứ ba thì hai test đỏ).
- **Không in mật khẩu / base64:** `sign.ps1` chỉ đọc mật khẩu một lần, chỉ đưa cho signtool và dùng để che chữ; không lời in
  hay câu báo lỗi nào chứa nó (test tĩnh + test chạy thật 17 trường hợp với mật khẩu dấu hiệu). CI: log bước thử ký không có
  mật khẩu nào (chỉ có dòng mã nguồn sinh mật khẩu, giá trị sinh ra được che); thêm kiểm mọi lời in của sign.ps1 khi gọi trực
  tiếp. Bước chuẩn bị không in base64.
- **File chứng thư tạm bị xoá kể cả khi lỗi:** bước xoá `if: always()` ngay sau build (cấy `success()` thì test đỏ); bước thử
  ký xoá thư mục và chứng thư trong `finally` (CI: `cleanup: test certificate removed: True`).
- **Không ký file của Autodesk / Claude Code:** `build.ps1` chỉ truyền `AIchatREVIT*.dll`; nay `sign.ps1` cũng tự từ chối tên
  `RevitAPI*`, `RevitAddInUtility*`, `AdWindows*`, `UIFramework*`, `Autodesk*`, `claude*` (lớp chặn thứ hai). `out/` không có
  file của bên khác (`check-package.ps1`).
- **Chứng thư thử chỉ sinh lúc chạy:** `New-SelfSignedCertificate` trong CI, gỡ khỏi kho ngay sau khi xuất, hạn 1 ngày; repo
  không có `.pfx` / `.pem` (`RepoHygieneTests`, bước 1 của `build.ps1`).
- **Thử phá** (brief mục 2, phần N9): đường dẫn có dấu cách, nháy đơn, `$`, `;` (test chạy thật và CI với Windows PowerShell
  5.1); mật khẩu có `"`, `$`, `;`, `&`, dấu cách (CI, pwsh); sai mật khẩu (CI: thoát mã 1, file không được ký, không in mật
  khẩu); secret rỗng (đường không secret của CI); biến chỉ có dấu cách; dấu vân tay sai dạng; URL dấu thời gian có dấu cách /
  nháy kép / không phải http; file cần ký không có; cả hai cách cùng lúc.
- Repo vẫn riêng tư (`gh api`, 09/12/2026).

## Lỗi tìm được và đã sửa (4)

1. **Windows PowerShell 5.1 dừng `sign.ps1` giữa chừng.** Script đặt `ErrorActionPreference = 'Stop'` rồi gọi signtool với
   `2>&1`. Ở PowerShell 5.1 (bản có sẵn trong Windows, cách A của `ky-so.md` có thể dùng) dòng đầu tiên signtool ghi ra stderr
   (mọi cảnh báo, lỗi) làm script dừng ngay: không đọc mã thoát, không qua bước che mật khẩu, câu báo lỗi là chữ thô của
   signtool. Sửa: đặt `Continue` đúng lúc gọi signtool rồi trả lại `Stop`. CI nay chạy `sign.ps1` bằng Windows PowerShell 5.1
   thật: ký được.
2. **Mật khẩu có dấu nháy kép hỏng ở PowerShell 5.1.** PowerShell 5.1 (và 7 trước 7.3) không thoát dấu `"` trong đối số của
   file `.exe`, nên signtool nhận mật khẩu sai hoặc bị cắt — lỗi khó hiểu. Sửa: ở các bản PowerShell đó, mật khẩu có `"` (hoặc
   có dấu cách và kết thúc bằng `\`) thì `sign.ps1` dừng với câu báo rõ, gợi ý dùng `pwsh` hay đổi mật khẩu. CI kiểm cả hai
   phía: pwsh ký được với mật khẩu có `"`, 5.1 từ chối rõ.
3. **`build.ps1` và `sign.ps1` hiểu khác nhau biến chỉ có dấu cách.** `build.ps1` bỏ dấu cách khi xét có chứng thư không,
   `sign.ps1` thì không: `AICHAT_SIGN_PFX="  "` cùng dấu vân tay thật thì `build.ps1` bật ký còn `sign.ps1` báo "Set only one".
   Sửa: `sign.ps1` cũng bỏ dấu cách hai đầu (cả dấu vân tay, URL dấu thời gian). Đồng thời mọi giá trị nay được kiểm trước
   bước "Signing needs Windows", nên giá trị sai luôn có câu báo đúng (và test chạy được trên Linux).
4. **Dấu `$` trong đường dẫn làm hỏng lệnh ký của Inno Setup.** Lệnh `/S` truyền cho ISCC ghép đường dẫn PowerShell và
   `sign.ps1`; Inno Setup đọc `$` như đầu của `$q` / `$f` / `$p`. Sửa: viết `$$` (Inno Setup đọc là một `$`). **Chưa thử trên
   CI với thư mục có `$`** (máy CI không có), chỉ đúng theo cú pháp của Inno Setup; đường dẫn thường không đổi gì (CI xanh).

Thêm test (tất cả trong `tests/AIchatREVIT.Tests/InstallerTests.cs`):

- `SignScript_ChecksEveryInputBeforeSigning_AndNeverPrintsThePassword`: chạy thật `sign.ps1` bằng PowerShell trên máy test
  (Linux: `pwsh`; Windows CI: `pwsh.exe`) với 17 trường hợp; không bao giờ gọi signtool thật (`AICHAT_SIGNTOOL` trỏ file không
  có); không lấy biến `AICHAT_*` của môi trường đang chạy.
- `BuildScript_SigningIsOnOnlyWhenACertificateVariableHasAValue`: lấy nguyên hàm `Test-SigningConfigured` của `build.ps1` chạy
  với 6 bộ biến.
- Sửa `SignScript_ReadsTheCertificateOnlyFromTheEnvironment_AndNeverPrintsThePassword` (mật khẩu đọc một lần vào `$password`,
  các chỗ dùng; `Continue` quanh lời gọi signtool), `BuildScript_SignsOnlyWithACertificate_AndOtherwiseSaysNotSigned` (`$$`),
  `Ci_SignsOnlyWithTheRepoSecret_AndDeletesTheTemporaryCertificate` (các kiểm mới của bước thử ký).

Bước CI "Thử bước ký bằng chứng thư tự ký" thêm dòng `== SIGNTEST edge cases: …`: mật khẩu có ký tự lạ, sai mật khẩu, Windows
PowerShell 5.1 ký được và từ chối mật khẩu có `"`, thư mục `thu ky 'a' $b;c`, không lời in nào chứa mật khẩu.

## Cấy lỗi (18, test bắt cả 18)

Chạy lại các test `InstallerTests`, `BuildLayoutTests`, `RepoHygiene` sau mỗi lỗi, rồi trả lại.

| # | Lỗi cấy | Test bắt |
| --- | --- | --- |
| 1 | `sign.ps1` in mật khẩu | `SignScript_ReadsTheCertificate…` |
| 2 | bỏ che mật khẩu trong lời signtool | như trên |
| 3 | bỏ `Continue` quanh lời gọi signtool | như trên |
| 4 | bỏ việc bỏ dấu cách của `AICHAT_SIGN_PFX` | `SignScript_ChecksEveryInput…` (mới) |
| 5 | kiểm Windows trước khi kiểm giá trị | như trên |
| 6 | bỏ chặn file của bên khác | như trên |
| 7 | nới URL dấu thời gian (nhận dấu cách, nháy kép) | như trên |
| 8 | câu báo lỗi kèm mật khẩu | cả hai test của `sign.ps1` |
| 9 | `build.ps1` bật ký khi chỉ có mật khẩu | `BuildScript_SigningIsOnOnly…` (mới) và test tĩnh |
| 10 | bỏ `$$` | `BuildScript_SignsOnlyWithACertificate…` |
| 11 | ký mọi `*.dll` | như trên |
| 12 | bước xoá chứng thư chỉ chạy khi thành công | `Ci_SignsOnlyWithTheRepoSecret…` |
| 13 | in base64 của secret | như trên |
| 14 | `continue-on-error` cho bước thử ký | như trên |
| 15 | bỏ kiểm sai mật khẩu | như trên |
| 16 | thêm secret thứ ba | `BuildLayoutTests.CiWorkflow…` và `Ci_SignsOnly…` |
| 17 | bỏ `SignedUninstaller=yes` | `Installer_IsSignedOnlyWhenBuildScriptPassesASignTool` |
| 18 | `SignTool` không điều kiện | như trên (cùng hai test bộ cài khác) |

Lỗi 4–7 và 9 trước bước test này không test nào bắt (chỉ có test đọc chữ).

## Kết quả build, test, CI

- Build bốn đời Revit (`-p:RevitVersion=2024..2027 -p:EnableWindowsTargeting=true`): 0 cảnh báo, 0 lỗi.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0, Linux): **1381/1381** đạt (1379 trước bước test + 2 test mới). `-p:AllTestFrameworks=true`:
  biên dịch đủ ba nền (net48, net8.0, net10.0), 0 cảnh báo, 0 lỗi.
- Test máy chủ (Node): 139/139 đạt.

| Lần chạy CI | Commit | Kết quả |
| --- | --- | --- |
| `48416983196` | `ee5eaa8` | **xanh** (lượt đầu, không cần sửa theo CI) |

Số đọc từ log lần `48416983196`: test `Total tests: 1381`, `Passed: 1381` ở cả ba nền (net48, net8.0, net10.0); Node
`# pass 139`, `# fail 0`; build chính `NOT SIGNED (chua ky)` ở bước 4b và bước 5; thử cài `RESULT: all checks passed.`; ảnh
giao diện `UI snapshot exit=0 images=44`; bước thử ký: `SIGNTEST no secret: … 41 files`, `SIGNTEST signed with the
self-signed test certificate: 41 files …, password not in the log`, `SIGNTEST edge cases: wrong password refused (exit 1),
Windows PowerShell 5.1 signed (path with space, quote, $, ;) and refused a password with a double quote, no password in any
output`, `SIGNTEST cleanup: test certificate removed: True`. Không gặp chỗ treo net48 (run 48326421684).

## Con số chờ chủ dự án duyệt

Không có số mới khách thấy.

## Quyết định tự chọn

| # | Quyết định | Lý do | Đổi lại |
| --- | --- | --- | --- |
| 1 | Ở PowerShell truyền đối số kiểu cũ, mật khẩu có `"` thì dừng và báo, không tự thoát dấu | Rẻ, rõ; tự thoát dấu theo luật Windows cần thêm mã chỉ thử được trên Windows; CI và `pwsh` không bị | Viết hàm thoát dấu và gọi signtool bằng `Process` |
| 2 | `sign.ps1` tự từ chối tên file của Autodesk / Claude Code (danh sách cấm, không danh sách cho phép) | Tên file ISCC truyền cho trình gỡ cài đặt không cố định; danh sách cấm không làm hỏng đường ký đang chạy | Sửa `$otherVendor` |
| 3 | Kiểm mọi giá trị trước bước "Signing needs Windows" | Câu báo đúng ở mọi máy, test chạy được trên Linux | Đưa kiểm Windows lên đầu (test đỏ) |
| 4 | `ky-so.md` cách A dùng `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 …` | Windows mặc định chặn chạy `.ps1`; cờ chỉ áp cho lần chạy đó | — |
| 5 | Kiểm trình gỡ cài đặt có chữ ký vẫn để thử tay (checklist phần B mục 4) | ISCC chạy `/Qp` nên log không hiện lần ký trình gỡ; muốn thấy phải cài thật bản ký thử, nặng và chạm kịch bản thử cài của giai đoạn 6 | Thêm bước cài bản ký thử trên CI |

## File đã sửa

`installer/sign.ps1`, `build.ps1` (chỉ khối ký trong bước 5), `.github/workflows/ci.yml` (chỉ bước thử ký),
`tests/AIchatREVIT.Tests/InstallerTests.cs` (test của N9), `docs/nang-cap/ky-so.md`, `docs/checklist-nc9.md`, bàn giao này.
Không sửa `.iss`, `check-package.ps1`, `src/`, file của N7, N8 hay file chung.

## Lỗi ngoài phạm vi (cho K3)

Không tìm thấy lỗi ngoài phần ký số. Ghi chú: `README.md` / `docs/tong-quan.md` có thể thêm một dòng "ký số chạy được bằng
Windows PowerShell 5.1 và PowerShell 7" khi khép K3 (không bắt buộc).

## Phần chưa kiểm được

- Chưa ký bằng chứng thư thật; chưa thấy dấu thời gian thật (CI cố ý dùng `none`, không gửi gì ra ngoài); chưa xem SmartScreen
  và hộp "Unsigned Add-In" của Revit với bản đã ký; **chưa chạy trên Revit thật** (checklist `docs/checklist-nc9.md` phần B).
- Trình gỡ cài đặt có chữ ký: chỉ suy ra (ISCC ký thành công, `SignedUninstaller=yes`), chưa nhìn thấy (checklist B mục 4).
- Ký qua dấu vân tay trong kho Windows (`AICHAT_SIGN_CERT_SHA1`, USB token): chỉ kiểm dạng giá trị, chưa ký thật.
- Thư mục repo có dấu `$` (lỗi 4): chưa thử trên Windows.
