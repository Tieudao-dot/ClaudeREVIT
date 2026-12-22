# Bàn giao giai đoạn 6: Bộ cài một file

Nhánh `rvt/gd6-bo-cai`, xuất phát `644540d` (= `origin/rvt/gd2-test` `0d62f14` + gộp quy tắc `origin/rvt/quy-tac-lam-viec`
`3db7d97`). Làm 09/12/2026 trên máy cloud Linux, luồng bộ cài chạy song song với chuỗi (mục "Chạy song song trên cloud"
của `CLAUDE.md`). **Chưa chạy trên Revit thật, chưa thử trên máy chỉ có Revit.** Phần chạy được trên Windows đã thử
thật trên máy Windows của GitHub (CI, xem mục "CI").

## Tiến độ

- [x] Đọc quy tắc, kế hoạch (2.2, 2.6, giai đoạn 5, 6), bàn giao gd1-test / gd2 / gd2-test, mã tìm `claude.exe`.
- [x] Tra tài liệu Inno Setup 6.7.1 (mã nguồn trợ giúp và `Default.isl` trong repo `jrsoftware/issrc` trên GitHub, tag
  `is-6_7_1`), danh sách phần mềm của ảnh `windows-latest`, trang cài đặt Claude Code.
- [x] Viết `installer/AIchatREVIT.iss`, `Vietnamese.isl`, `HuongDan.txt`, `check-package.ps1`; bước 5 của `build.ps1`;
  CI; script thử cài `tests/AIchatREVIT.InstallerTest/test-installer.ps1`; test `InstallerTests.cs`.
- [x] Build bốn đời trên máy cloud, chạy toàn bộ test, kiểm biên dịch ba nền; chạy `build.ps1` trên Linux (bỏ qua bước
  ISCC đúng như thiết kế); làm hỏng mã 5 chỗ để xem test bắt.
- [x] Đẩy commit mã `938bf82`, chờ CI.
- [x] CI: lần đầu đỏ ở đúng một bước (cài bằng tài khoản thường); sửa 2 lượt trong script thử cài, lần chạy
  `48214249929` trên `afb15aa` xanh cả 10 bước. Bộ cài không phải sửa.
- [x] Viết bàn giao, checklist `docs/checklist-gd6.md`, thêm đoạn bộ cài vào README, tổng quan, CLAUDE.md.

Bị ngắt thì: đọc mục "CI" để biết lần chạy cuối, `git log origin/rvt/gd6-bo-cai` để biết commit cuối; còn lượt sửa
theo CI thì sửa tiếp (tối đa 3 lượt tính từ `938bf82`; đã dùng 2).

Commit của bước này: `938bf82` (mã), `9fe5d0a` (sửa script thử cài lượt 1, thêm tài liệu), `afb15aa` (sửa script thử
cài lượt 2, commit mã cuối), rồi commit bàn giao này.

## Đã làm gì

| File | Việc |
| --- | --- |
| `installer/AIchatREVIT.iss` | Script Inno Setup 6. Cài theo người dùng, dò Revit, trang chọn đời, trang Claude Code, hỏi đóng Revit, xoá file `.addin` tên cũ của chính add-in này, gỡ cài đặt |
| `installer/Vietnamese.isl` | Toàn bộ chữ của Inno Setup bằng tiếng Việt (tự viết, đủ mọi câu của `Default.isl` 6.7.1) và chữ riêng của bộ cài (`[CustomMessages]`) |
| `installer/HuongDan.txt` | Trang hướng dẫn một màn hình, hiện ở bước cuối của bộ cài và chép vào `%LocalAppData%\Programs\AIchatREVIT\` |
| `installer/check-package.ps1` | Kiểm mọi file sẽ đóng gói trong `out/Revit<đời>/`: không file Autodesk, không Claude Code, không chứng thư / khoá, không file chạy được hay script; đủ bố cục `.addin` + `AIchatREVIT\AIchatREVIT.Addin.dll` |
| `build.ps1` | Thêm bước 5: kiểm gói, tìm `ISCC.exe`, so chữ tiếng Việt với `Default.isl`, đọc số phiên bản từ `Directory.Build.props`, gọi ISCC ra `out/installer/`. Không có ISCC thì báo rồi bỏ qua (`-RequireInstaller` thì báo lỗi). Thêm `-SkipInstaller`, `-Iscc` |
| `.github/workflows/ci.yml` | Kiểm Inno Setup (có sẵn 6.7.1 trên ảnh; thiếu thì `choco install innosetup --version=6.7.1`), `build.ps1 -RequireInstaller`, bước thử cài thật, artifact `AIchatREVIT-Setup-<commit>`; giữ nguyên các bước cũ; thời hạn job 30 → 40 phút |
| `tests/AIchatREVIT.InstallerTest/test-installer.ps1` | Thử cài im lặng thật trên máy CI: 8 kịch bản (mục "Cách thử cài") |
| `tests/AIchatREVIT.Tests/InstallerTests.cs` | 15 test chạy được trên Linux (mục "Test") |
| `tests/AIchatREVIT.Tests/ProjectNameTests.cs` | Thêm hai mục hẹp vào danh sách cho phép tên cũ: `.addin` tên cũ trong `.iss` và script thử cài |
| `README.md`, `docs/tong-quan.md`, `CLAUDE.md` | Chỉ thêm đoạn / dòng về bộ cài (CLAUDE.md: dòng `installer/` trong khối Cấu trúc, dòng "Bộ cài:" trong Build và test) |

**Không sửa gì trong `src/`.**

### Bộ cài làm gì (theo thứ tự khách thấy)

1. Chạy không hỏi quyền admin (`PrivilegesRequired=lowest`, không có `PrivilegesRequiredOverridesAllowed`). Chỉ chạy trên
   Windows 10 trở lên, 64-bit (`x64compatible`, Revit chỉ có bản 64-bit).
2. Trang chào (tiếng Việt).
3. **Chọn đời Revit:** bốn dòng Revit 2024 → 2027, đời tìm thấy đã tích sẵn ("đã tìm thấy"), đời đã có AIchatREVIT từ
   lần cài trước cũng tích sẵn ("đã có AIchatREVIT"), đời khác không tích ("không thấy trên máy") nhưng khách tích được
   (Revit cài ở chỗ lạ). Không tìm thấy đời nào thì dòng giải thích đổi thành câu báo rõ (không hỗ trợ 2023 trở về
   trước, cài Revit trước). Không tích gì mà bấm Tiếp thì báo phải tích ít nhất một đời.
4. **Cài Claude Code** (chỉ hiện khi không tìm thấy `claude.exe`): câu "AIchatREVIT chạy Claude Code…", lệnh của trình
   cài chính thức trong ô chép được, nút mở trang `https://code.claude.com/docs/en/setup` (chỉ khi khách bấm), nút Kiểm
   lại. Bấm Tiếp là bỏ qua.
5. **Sẵn sàng cài:** liệt kê các đời và thư mục sẽ chép vào; câu "Không đụng tới Claude Code, skill vẽ bạn tự thêm và dữ
   liệu của bạn".
6. **Revit đang mở** (dò bằng WMI, dự phòng `tasklist`): hộp "Revit đang mở… bấm Thử lại", Hủy thì dừng, chưa có gì bị
   đổi. Bộ cài không tự đóng Revit (`CloseApplications=no`).
7. Xoá file `.addin` mang tên cũ của dự án trong thư mục add-in của đời được chọn **chỉ khi** file có AddInId của add-in
   này; thư mục dll tên cũ để nguyên (không còn `.addin` trỏ tới thì vô hại).
8. Chép nguyên `out\Revit<đời>\*` (đệ quy) vào `{userappdata}\Autodesk\Revit\Addins\<đời>\`. Trình gỡ cài đặt và
   `HuongDan.txt` vào `{userpf}\AIchatREVIT` = `%LocalAppData%\Programs\AIchatREVIT`. Thông tin gỡ cài đặt ở HKCU.
9. Trang **Hướng dẫn dùng** (`InfoAfterFile=HuongDan.txt`), rồi Xong.

Gỡ cài đặt: hỏi đóng Revit nếu đang mở (Thử lại / Hủy), rồi Inno Setup xoá đúng các file đã ghi trong nhật ký gỡ cài
đặt. Không có `[UninstallDelete]`, `[InstallDelete]`, `[Registry]`: skill người dùng (`%AppData%\AIchatREVIT\skills\` theo
kế hoạch giai đoạn 5, hay file người dùng đặt trong thư mục add-in), dữ liệu trong `%LocalAppData%\AIchatREVIT\` và
Claude Code không bị đụng. Thư mục chỉ bị xoá khi đã rỗng.

### Dò Revit

Một đời được coi là "có trên máy" nếu một trong các dấu hiệu sau đúng (chỉ đọc, không cần quyền admin):

- có file `C:\Program Files\Autodesk\Revit <đời>\Revit.exe` (`{commonpf64}`);
- có khoá `HKLM\SOFTWARE\Autodesk\Revit\<đời>` hoặc `HKLM\SOFTWARE\Autodesk\Revit\Autodesk Revit <đời>` (bản 64-bit);
- trong danh sách gỡ cài đặt của máy (`HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*`) có dòng tên đúng
  "Revit <đời>" hoặc "Autodesk Revit <đời>" (không nhận "Revit LT", vì LT không chạy add-in).

**Dựa vào trí nhớ, chưa tra được** (trang trợ giúp Autodesk bị chặn): tên các khoá registry và tên trong danh sách gỡ cài
đặt của Revit. Thư mục cài mặc định thì chắc hơn. CI chỉ thử được dấu hiệu thư mục (tạo `Revit.exe` giả trong Program
Files). Nếu máy thật không được tích sẵn, khách vẫn tự tích được; checklist bước 2 mục 5 hỏi chủ dự án ghi lại.

### Tìm Claude Code

Cùng các chỗ như `src/AIchatREVIT.Agent/ClaudeCode/ClaudeLocator.cs` (test giữ hai bên khớp): biến
`AIchatREVIT_CLAUDE_PATH`; `%USERPROFILE%\.local\bin\claude.exe` (trình cài chính thức); PATH của tiến trình, của người
dùng (HKCU) và của máy, bỏ qua `WindowsApps`, có `claude.cmd` thì lấy bản npm; `%APPDATA%\npm\...\claude.exe`;
`%LOCALAPPDATA%\Microsoft\WinGet\Links\claude.exe`. Khác add-in: bộ cài **không** kiểm hai byte "MZ" đầu file (đọc cả
file chạy vài trăm MB bằng hàm của Inno Setup quá nặng); hệ quả: trường hợp hiếm có file giữ chỗ hỏng của npm thì bộ cài
coi là đã có Claude Code, còn khung chat vẫn báo đúng.

Lệnh cài và link (`irm https://claude.ai/install.ps1 | iex`, `https://code.claude.com/docs/en/setup`) kiểm lại trên trang
`code.claude.com/docs/en/setup.md` ngày 09/12/2026: trang ghi trình cài chạy không cần quyền Administrator; có thêm lệnh
cho CMD và WinGet (bộ cài chỉ đưa lệnh PowerShell, giống khung chat).

## Cách build bộ cài

Trên Windows có Inno Setup 6 (bản đã thử: 6.7.1):

```
./build.ps1                    # build bốn đời, test, kiểm gói, đóng gói → out/installer/AIchatREVIT-Setup-<phiên bản>.exe
./build.ps1 -SkipTests         # nhanh hơn
./build.ps1 -Iscc 'D:\Inno Setup 6\ISCC.exe'   # ISCC ở chỗ lạ
```

`build.ps1` tìm `ISCC.exe` theo thứ tự: `-Iscc`, biến `ISCC`, PATH, `Program Files (x86)\Inno Setup 6`,
`Program Files\Inno Setup 6`, `%LocalAppData%\Programs\Inno Setup 6`. Số phiên bản đọc từ `<Version>` trong
`Directory.Build.props` (từ 15/12/2026 dạng `YY.M.N`, hiện `26.12.4`) và truyền cho ISCC bằng `/DAppVersion`; ngày đóng gói `dd/MM/yyyy` truyền bằng
`/DBuildDate`; `.iss` không có số phiên bản hay ngày riêng (thiếu một trong hai thì ISCC báo lỗi). Trước khi gọi ISCC, `build.ps1` so danh sách câu của `installer/Vietnamese.isl` với `Default.isl` của
chính bản Inno Setup đang dùng: thiếu câu nào là báo lỗi (để bản Inno Setup mới thêm câu thì không lọt chữ tiếng Anh).

Trên Linux / Mac: `pwsh ./build.ps1` chạy đủ bước 1–4, bước 5 kiểm gói rồi báo `SKIPPED: ISCC.exe (Inno Setup 6) not
found` (đã thử trên máy cloud). Biên dịch thẳng: `ISCC.exe /DAppVersion=26.12.3 /DBuildDate=15/12/2026 /DOutRoot=<repo>\out /O<repo>\out\installer installer\AIchatREVIT.iss`.

## Cách thử cài

Tự động (CI, `tests/AIchatREVIT.InstallerTest/test-installer.ps1`): chỉ chạy trên máy Windows của GitHub, có quyền admin,
và khi có cờ `-RunOnGitHubRunner` (chạy ở máy khác thì từ chối, không làm gì). Cài im lặng thật cho người dùng của máy CI:

| # | Kịch bản | Phải đúng |
| --- | --- | --- |
| 1 | Không có Revit, không `/REVIT` | Setup thoát mã khác 0, không ghi gì |
| 2 | Một `Revit.exe` đang chạy (bản sao `ping.exe`) | Setup thoát mã khác 0, không ghi gì |
| 3 | `C:\Program Files\Autodesk\Revit 2026\Revit.exe` giả, không `/REVIT` | Chỉ cài 2026; mọi file giống hệt `out/Revit2026` (so mã băm); khoá gỡ cài đặt ở HKCU; không có ở HKLM; không có gì trong Program Files |
| 4 | Cài đè `/REVIT=2024,2025` | 2024, 2025 giống hệt `out/`; 2026 vẫn còn |
| 5 | Tạo skill người dùng, file dữ liệu, file người dùng trong thư mục add-in, file `.addin` của add-in khác, `.addin` tên cũ có AddInId này và `.addin` tên cũ có AddInId khác; làm hỏng `AIchatREVIT.Addin.dll`; cài đè | File người dùng còn; `.addin` tên cũ của add-in này bị xoá, của add-in khác còn; dll được thay đúng |
| 6 | Gỡ cài đặt | Mọi file đã cài biến mất; file người dùng còn; khoá gỡ cài đặt biến mất |
| 7 | Cài lại `/REVIT=2027` rồi gỡ | Cài được sau khi đã gỡ; gỡ sạch |
| 8 | Tài khoản Windows **thường** tạo tạm (không thuộc Administrators), cài `/REVIT=2025` rồi gỡ | Mã thoát 0 (không cần nâng quyền); file vào hồ sơ của tài khoản đó; gỡ sạch; xoá tài khoản và hồ sơ sau khi thử |

**Cách giả lập "máy có Revit" không làm bộ cài khác đi với khách:** `/REVIT=` là tham số dòng lệnh có thật của bộ cài
(chọn đời khi cài im lặng hàng loạt), không phải cờ riêng cho test; kịch bản 3 tạo file `Revit.exe` giả đúng chỗ Revit
thật nằm và xoá ngay sau đó; kịch bản 2 chạy một chương trình tên `Revit.exe`. Không có khoá registry giả, không có nhánh
mã nào chỉ chạy trên CI.

Bằng tay: `docs/checklist-gd6.md`.

## Test

`tests/AIchatREVIT.Tests/InstallerTests.cs` (15 test, chạy trên Linux và cả ba nền trên CI):

- `.iss`, `.isl`, `HuongDan.txt` là UTF-8 có BOM, không có ký tự hỏng.
- `[Setup]`: `PrivilegesRequired=lowest`, không có cách nâng quyền, thư mục `{userpf}\AIchatREVIT`, `CloseApplications=no`;
  ngoài `[Code]` không có hằng nào trỏ chỗ chung của máy (`{commonpf…}`, `{autopf}`, `{sys}`, `HKLM`…); `[Code]` không ghi
  / xoá registry, không xoá thư mục, không chạy chương trình nào ngoài `tasklist`.
- Chỉ có bốn mục `[Setup]`, `[Languages]`, `[Files]`, `[Code]` (không `[UninstallDelete]`, `[InstallDelete]`, `[Registry]`,
  `[Run]`, `[Icons]`).
- `[Files]`: đúng một dòng `out\Revit<đời>\*` đệ quy cho mỗi đời, khớp `build/Revit.props` và danh sách đời trong
  `[Code]`; không tên file `.dll` / `.addin`, không `Excludes`.
- Số phiên bản chỉ ở `Directory.Build.props`.
- Chỗ tìm Claude Code khớp `ClaudeLocator`; lệnh cài và link khớp `AgentTexts.InstallHint`; chỉ mở link khi khách bấm.
- `Vietnamese.isl`: mã ngôn ngữ 1258 / `$042A`, đủ các câu khách chắc chắn thấy, ≥ 250 câu, không câu rỗng; mọi
  `CustomMessage('…')` trong `.iss` có trong `[CustomMessages]`.
- Quy định về tên (mục 2.2): `AppName`, `AppPublisher`, tên gỡ cài đặt là "AIchatREVIT"; câu "AIchatREVIT chạy Claude Code";
  trang hướng dẫn ≤ 30 dòng.
- Chưa ký số (không `SignTool`, không `.pfx`).
- `build.ps1` kiểm gói trước khi gọi ISCC; `ci.yml` có `-RequireInstaller`, artifact `AIchatREVIT-Setup-${{ github.sha }}`,
  ghim Inno Setup 6.7.1, bước thử cài.
- Script thử cài có đoạn chặn đứng trước mọi việc cài / tạo / xoá.
- Script mới chỉ có ASCII; thư mục `installer/` không có email.
- `check-package.ps1` (chạy thật bằng `pwsh`): nhận gói hợp lệ (kể cả `SKILL.md` trong thư mục con, `claude.exe` trong
  `out/_kiem-tra`), từ chối 11 loại file cấm và gói thiếu `.addin`. Máy không có PowerShell thì test này tự bỏ qua.

Cố ý làm hỏng 5 chỗ, test bắt cả 5: `PrivilegesRequired=admin`; thêm dòng `[Files]` có tên dll; thêm `[UninstallDelete]`;
bỏ mẫu `claude.exe` khỏi `check-package.ps1`; đổi một đời trong `[Code]`.

## Kết quả build và test (máy cloud, commit mã `938bf82`; `afb15aa` chạy lại test: 443/443)

- `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=<đời>` cho 2024, 2025, 2026, 2027: **0 cảnh báo, 0 lỗi**
  cả bốn. Thư mục add-in mỗi đời vẫn 7 dll `AIchatREVIT.*` (+ pdb; 2025–2027 thêm `AIchatREVIT.Addin.deps.json`).
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true`: net48, net8.0, net10.0, 0 cảnh báo, 0 lỗi.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): **443/443 đạt** (428 cũ + 15 mới).
- `pwsh build.ps1 -SkipTests` trên Linux: bước 1–4 đạt, bước 5 `check-package: OK, 63 files in 4 Revit version folders`,
  rồi bỏ qua ISCC; với `-RequireInstaller` thì báo lỗi đúng.
- Ba script `.ps1` mới / sửa qua bộ phân tích cú pháp PowerShell 7.7.1: 0 lỗi.

## CI

Đọc bằng `gh api` (job ubuntu không có; CI chỉ có một job `windows-latest`).

| Lần chạy | Commit | Kết quả | Ghi chú |
| --- | --- | --- | --- |
| `48211632895` | `938bf82` | đỏ ở bước 8 | Bước 1–7, 9, 10 xanh: có sẵn Inno Setup, build bốn đời, test ba nền, ISCC dịch xong, hai artifact. Bước 8 kịch bản 0–7 đạt cả; kịch bản 8 (tài khoản thường) Setup trả mã 1 |
| `48212721287` | `9fe5d0a` | đỏ ở bước 8 | Lượt sửa 1: cho tài khoản thử TEMP riêng. Log Setup cho thấy tạo được thư mục tạm, rồi `Failed to expand shell folder constant "userappdata"` (`SHGetFolderPath` lỗi 0x80070005): tiến trình con vẫn mang `USERPROFILE` của tài khoản runner |
| `48214249929` | `afb15aa` | **xanh cả 10 bước** | Lượt sửa 2: tạo hồ sơ tài khoản thử trước bằng một lần chạy `cmd`, đặt `USERPROFILE`, `APPDATA`, `LOCALAPPDATA`, `TEMP`, `TMP` của tài khoản đó cho riêng tiến trình con |

Lần chạy xanh `48214249929`:

- Build bốn đời 0 cảnh báo, 0 lỗi; test net48, net8.0, net10.0 đều **443/443**; `check-package: OK, 63 files in 4
  Revit version folders`; ISCC dịch ra `AIchatREVIT-Setup-0.0.1.exe` (2,1 MB).
- Bước thử cài: kịch bản 0–8 đạt hết, `RESULT: all checks passed`. Kịch bản 8: tài khoản thường mới tạo (không thuộc
  nhóm Administrators) cài `/REVIT=2025` mã 0, 16 file đúng từng byte, trình gỡ nằm trong
  `%LocalAppData%\Programs\AIchatREVIT` của tài khoản đó, không có gì trong HKLM hay Program Files; gỡ mã 0, sạch.
- Artifact: `AIchatREVIT-Setup-afb15aaa644a5e5a415c0c76f5d8bb3110114e5f` (file cài) và
  `AIchatREVIT-addin-afb15aaa644a5e5a415c0c76f5d8bb3110114e5f` (bản build kèm `_kiem-tra/`), giữ 14 ngày.
- Bước "Kiểm Inno Setup 6" in `version 0.0.0.0` vì `ISCC.exe` không ghi số phiên bản trong file; phiên bản thật 6.7.1
  thấy ở log Setup (`Inno Setup version 6.7.1`), không phải cài qua choco. Chỉ là dòng in, không sửa để khỏi tốn thêm
  một lượt CI.
- Sửa của hai lượt chỉ nằm ở `tests/AIchatREVIT.InstallerTest/test-installer.ps1` (cách CI chạy Setup dưới tài khoản
  khác); `installer/` và `build.ps1` không đổi so với `938bf82`. Khách bấm đúp file cài từ Explorer thì đã có môi
  trường của chính mình, không gặp lỗi này.

## Chỗ dựa vào trí nhớ hoặc chưa tra được

- Trang `jrsoftware.org` (tài liệu Inno Setup) bị chặn; đã tra **mã nguồn trợ giúp** của Inno Setup 6.7.1 trên GitHub
  (`ISHelp/isetup.xml`, `isx.xml`, `isxfunc.xml`, `isxclasses.pas`, `Files/Default.isl`, tag `is-6_7_1`) cho:
  `PrivilegesRequired`, chế độ cài không admin (HKCU, `{userpf}`), `CloseApplications`, `InfoAfterFile` (UTF-8),
  `ArchitecturesInstallIn64BitMode`, mã thoát của Setup, tham số của trình gỡ, các hàm Pascal đã dùng, danh sách câu
  `Default.isl`. Còn dựa vào trí nhớ: cách gọi WMI qua `CreateOleObject('WbemScripting.SWbemLocator')` trong Pascal
  Script, việc `{param:REVIT|}` nhận tham số không phân biệt hoa thường; CI kiểm cả hai (kịch bản 2 và các lần `/REVIT`).
- Danh sách phần mềm của ảnh `windows-latest` (Windows Server 2025, ảnh `20261129`): đọc trên GitHub
  `actions/runner-images`, có **InnoSetup 6.7.1** và Chocolatey 2.7.5.
- Khoá registry và tên gỡ cài đặt của Revit (mục "Dò Revit"); hộp "Security - Unsigned Add-In" của Revit với nút
  "Always Load" (giống checklist các giai đoạn trước). Trang trợ giúp Autodesk bị chặn.
- Hành vi SmartScreen với file chưa ký (cảnh báo "Windows protected your PC", More info → Run anyway): theo hiểu biết
  chung, chưa thử được.

## Con số chờ chủ dự án duyệt

| Con số | Ở đâu | Khách thấy gì | Vì sao đề xuất |
| --- | --- | --- | --- |
| Số phiên bản `0.0.1` | `<Version>` trong `Directory.Build.props` (chỗ duy nhất) | Tên file `AIchatREVIT-Setup-0.0.1.exe`, dòng "AIchatREVIT 0.0.1" khi cài, phiên bản trong Apps & features | Giữ số đang có của dự án để không đụng file dùng chung; đề xuất đổi thành `0.1.0` khi phát hành bản v0.1 (đổi một dòng) |
| Các đời Revit 2024–2027 | `[Files]` và `RevitVersions` trong `[Code]` của `.iss` (test giữ khớp `build/Revit.props`) | Bốn dòng trên trang Chọn đời Revit | Đã chốt 08/12/2026, không phải số mới |
| Windows 10 trở lên, 64-bit | `MinVersion=10.0`, `ArchitecturesAllowed=x64compatible` | Máy cũ hơn hoặc 32-bit: bộ cài báo không chạy được | Revit 2024–2027 chỉ có bản 64-bit và cần Windows 10 trở lên (theo hiểu biết, chưa tra trang Autodesk) |

Số kỹ thuật (khách không thấy): CI chờ trình gỡ tối đa 180 giây; job CI 40 phút; artifact giữ 14 ngày (như artifact cũ).

## Quyết định tự chọn

1. **Tên file cài** `AIchatREVIT-Setup-<phiên bản>.exe` (kế hoạch: "có số phiên bản trong tên"; CLAUDE.md gọi chung là
   `AIchatREVIT-Setup.exe`). Đổi bằng `OutputBaseFilename` trong `.iss` và đường dẫn trong `build.ps1`, `ci.yml`.
2. **Thư mục của bộ cài** `%LocalAppData%\Programs\AIchatREVIT` (`{userpf}`) chỉ chứa trình gỡ và trang hướng dẫn; tách
   khỏi `%LocalAppData%\AIchatREVIT\` (dữ liệu của khung chat) để gỡ cài đặt không bao giờ đụng dữ liệu đó.
3. **Hiện cả bốn đời**, tích sẵn đời tìm thấy và đời đã có AIchatREVIT; khách tích thêm được (Revit cài ở chỗ lạ). Rẻ,
   an toàn: đời không có Revit thì file chép vào chỉ nằm yên.
4. **Tham số `/REVIT=`** cho cài im lặng; không có thì dùng kết quả dò. Cài im lặng mà không tìm thấy đời nào: dừng với
   mã thoát 7, không ghi gì.
5. **Revit đang mở:** hỏi khách tự đóng (Thử lại / Hủy) thay vì để Windows tự đóng Revit (có thể mất việc chưa lưu).
   Cài im lặng: dừng luôn. Gỡ cài đặt cũng hỏi.
6. **Không xoá gì khi cài đè** ngoài file `.addin` tên cũ có đúng AddInId của add-in này. File dll cũ không còn dùng (nếu
   bản sau bỏ một dll) nằm lại tới khi gỡ cài đặt: vô hại, đổi lại không có rủi ro xoá nhầm skill / file người dùng.
7. **Đóng gói cả file `.pdb`** (mọi thứ trong `out/Revit<đời>/`): giúp đọc lỗi có số dòng; vài trăm KB.
8. **`check-package.ps1` chặn mọi `.exe`, `.msi`, `.bat`, `.cmd`, `.ps1`, `.vbs`, `.js`** trong gói, không chỉ
   `claude.exe`: add-in là thư viện dll, skill chỉ là chữ. Giai đoạn sau cần đóng gói một loại file như vậy thì phải sửa
   script này có chủ ý.
9. **Bộ cài không kiểm "MZ"** khi tìm `claude.exe` (mục "Tìm Claude Code").
10. **Tiếng Việt tự viết đủ mọi câu** của Inno Setup trong `Vietnamese.isl` (không chép bản dịch cộng đồng), đọc sau
    `Default.isl`; `build.ps1` báo lỗi nếu bản Inno Setup mới có câu chưa dịch.
11. **Inno Setup trên CI:** dùng bản có sẵn trên ảnh; thiếu thì cài đúng 6.7.1 bằng Chocolatey. Không ghim ảnh Windows.
12. **Không tạo lối tắt** trong menu Start (một add-in không có chương trình để mở; trang hướng dẫn đã hiện khi cài và nằm
    trong `%LocalAppData%\Programs\AIchatREVIT`).
13. **`build.ps1` vẫn chép `docs/checklist-gd2.md`** thành `out/HUONG-DAN-THU.md` (không đổi để bước gộp với giai đoạn
    3–5 ít chỗ chồng; checklist bộ cài ở `docs/checklist-gd6.md`).

## Ký số

**Chưa ký** file cài và các file `.dll`: chưa có chứng thư (điểm 9 mục 5 của kế hoạch, việc chủ dự án quyết). Hệ quả
khách thấy: SmartScreen "Windows protected your PC" khi chạy file cài (phải bấm More info → Run anyway; trình duyệt có
thể cảnh báo khi tải), và hộp "Security - Unsigned Add-In" của Revit lần đầu nạp add-in (bấm Always Load). Một số công
ty chặn hẳn file chưa ký.

Khi có chứng thư (chủ dự án mua hoặc chọn dịch vụ ký): (1) ký các dll trong `out/Revit<đời>/AIchatREVIT/` ở `build.ps1`,
sau bước 4 và trước `check-package.ps1`; (2) thêm `SignTool=…` và `SignedUninstaller=yes` vào `[Setup]` của `.iss`, đăng
ký công cụ ký bằng tham số `/S` của ISCC trong `build.ps1`; (3) trên CI lấy chứng thư từ GitHub secret (cần chủ dự án tạo
secret); (4) sửa test `Script_IsNotSigned_UntilTheOwnerHasACertificate`. Không commit file chứng thư hay mật khẩu.

## Chưa kiểm được

- **Chưa chạy trên Revit thật**, chưa thử trên máy chỉ có Revit: Revit nạp add-in từ thư mục bộ cài chép, đăng nhập một
  lần, máy có hai đời khác nhóm. Checklist `docs/checklist-gd6.md`.
- **Giao diện bộ cài** (chữ có dấu, chữ không bị cắt ở trang Chọn đời và trang Claude Code, nút) chỉ xem được bằng mắt;
  CI chỉ cài im lặng.
- **Dò Revit** bằng khoá registry và danh sách gỡ cài đặt (CI chỉ thử được dấu hiệu thư mục).
- **Vẽ được sau một lần đăng nhập** (điều kiện xong của kế hoạch): bản này là add-in giai đoạn 2, chưa có lệnh vẽ; thử
  lại sau bước gộp với giai đoạn 3–5 (checklist bước 9).
- **Skill mẫu của giai đoạn 5** đi theo bộ cài: chưa có skill mẫu. Bộ cài đóng gói nguyên `out/Revit<đời>/` nên skill
  mẫu nằm dưới đó sẽ tự đi theo; nếu giai đoạn 5 đặt skill mẫu chỗ khác (vd ngoài `out/Revit<đời>/`) thì bước gộp phải
  thêm dòng `[Files]`. Bước gộp kiểm lại.
- SmartScreen, Apps & features, gỡ từ Settings bằng tay.

## Việc chủ dự án phải làm

- Thử tay theo `docs/checklist-gd6.md` trên máy Windows có Revit (tốt nhất có hai đời khác nhóm, đăng nhập Windows bằng
  tài khoản thường).
- Duyệt số phiên bản (bảng trên) và tên file cài.
- Quyết việc ký số (mua / dùng chứng thư), xem mục "Ký số".

## Gợi ý cho bước test giai đoạn 6

- Đọc log của các lần cài trên CI (artifact `AIchatREVIT-addin-<commit>`, thư mục `_kiem-tra/installer/`: `setup-NN.log`,
  `uninstall-NN.log`, `installer-test-summary.txt`).
- Thử thêm: cài khi `%AppData%\Autodesk\Revit\Addins\<đời>` chưa có (đã có trên CI: thư mục được tạo, gỡ thì xoá nếu rỗng);
  đường dẫn hồ sơ người dùng có dấu tiếng Việt hoặc dấu cách; `/REVIT=` sai (`2023`, `abc`) phải dừng với thông báo rõ;
  cài lần hai với ít đời hơn lần đầu (đời bỏ tích vẫn giữ bản cũ tới khi gỡ, kiểm có hợp ý không).
- Xem lại câu chữ `Vietnamese.isl` (tự dịch, chưa ai đọc lại).
- Kiểm `check-package.ps1` không chặn nhầm file hợp lệ mà giai đoạn 3–5 sinh ra (bước gộp chạy lại `build.ps1`).
- Phần nhân bản cách tìm `claude.exe` giữa add-in và bộ cài: nếu giai đoạn sau đổi `ClaudeLocator`, test
  `ClaudeCodeSearch_LooksWhereTheAddinLooks` phải được cập nhật cùng.

## Thời gian

Khoảng 01:55 → 02:45 UTC 09/12/2026 (giờ bắt đầu ước theo giờ tạo file trên máy cloud), tính cả ba lần CI (mỗi lần
khoảng 5–7 phút). Tốn nhất: tra tài liệu Inno Setup 6.7.1 và viết, dịch `Vietnamese.isl`; rồi tới script thử cài trên
CI và hai lượt sửa phần tài khoản thường. Không thấy số token chính xác.
