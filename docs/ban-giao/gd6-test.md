# Bàn giao test giai đoạn 6: Bộ cài một file

Trạng thái: xong

Nhánh `rvt/gd6-test`, xuất phát `0a64c41` (commit cuối của giai đoạn 6 trên `rvt/gd6-bo-cai`; commit mã cuối của giai
đoạn 6 là `afb15aa`; nhánh quy tắc `origin/rvt/quy-tac-lam-viec` không có gì mới sau `3db7d97`, đã gộp sẵn). Làm
09/12/2026 trên máy cloud Linux bằng agent test chưa viết phần nào của giai đoạn 6. **Chưa chạy trên Revit thật, chưa
thử trên máy chỉ có Revit.** Phần chạy được trên Windows đã thử thật trên máy Windows của GitHub (CI).

## Tiến độ

- [x] Đọc quy tắc, kế hoạch (giai đoạn 5, 6, mục 2.2), bàn giao `gd6.md`, `checklist-gd6.md`, mã giai đoạn 6
  (`git diff 644540d 0a64c41`), `ClaudeLocator.cs`, thư mục dữ liệu trong `src/`.
- [x] Đọc log CI xanh của giai đoạn 6 (`48214249929`); so `Vietnamese.isl` với `Default.isl` 6.7.1 (tải từ repo
  `jrsoftware/issrc` tag `is-6_7_1`): đủ câu, không thừa.
- [x] Sửa 3 lỗi (mục "Lỗi tìm được"), thêm kịch bản thử cài và test.
- [x] Build bốn đời, toàn bộ test net10.0, biên dịch test ba nền, parse mọi `.ps1`, thử test mới bắt lỗi.
- [x] Commit mã `49895cf`, đẩy, CI `48225540719` xanh cả 10 bước ngay lần đầu (0 lượt sửa).
- [x] Sửa README, `docs/tong-quan.md`, `docs/checklist-gd6.md`; viết bàn giao này.

Bị ngắt thì: `git log origin/rvt/gd6-test`; mọi việc đã xong, chỉ còn bước gộp của luồng chuỗi.

Commit của bước này: `49895cf` (mã, commit mã cuối), rồi commit tài liệu và bàn giao này (chỉ `docs/**`, `*.md`: không
chạy CI).

## Đối chiếu kế hoạch

| Mục | Kết quả | Cách kiểm |
| --- | --- | --- |
| Một file `AIchatREVIT-Setup.exe` | Đạt (tên `AIchatREVIT-Setup-0.0.1.exe`, có số phiên bản: quyết định tự chọn 1 của gd6) | CI dựng file 2,1 MB |
| `build.ps1` build đủ ba nền rồi đóng gói, số phiên bản trong tên | Đạt | CI bước 6; Linux bỏ qua ISCC đúng thiết kế |
| Dò đời Revit, danh sách tích sẵn, chép đúng bản vào từng đời | Đạt trên CI với dấu hiệu thư mục; dò bằng registry chưa kiểm được | Kịch bản 3; `check-package.ps1` nay kiểm dll mỗi đời đúng nền (2024 net48, 2025/2026 net8.0, 2027 net10.0) theo `build/Revit.props`, mọi file cài giống từng byte `out/Revit<đời>` |
| Kiểm Claude Code, trang đề nghị cài bằng trình cài chính thức, cho bỏ qua | Đạt (rà mã); trang chỉ xem được bằng mắt | Lệnh `irm https://claude.ai/install.ps1 \| iex` và link `https://code.claude.com/docs/en/setup` khớp khung chat (test); bộ cài chỉ mở link khi khách bấm, không tải / chạy gì |
| Gỡ cài đặt chỉ xoá file của add-in, không đụng Claude Code | Đạt | Kịch bản 5–9: `.local\bin\claude.exe`, `.claude\settings.json` giả còn nguyên |
| Cài kèm skill mẫu giai đoạn 5; cài đè / gỡ không xoá skill người dùng | Skill người dùng: đạt. Skill mẫu: chưa có (giai đoạn 5 chưa gộp), cơ chế đóng gói đệ quy đã thử | Kịch bản 5, 6, 9; test `check-package` nhận `Skills/<tên>/SKILL.md`, `.txt`, `.png` |
| Ký số | Không làm (chưa có chứng thư, việc chủ dự án quyết) | Test `Script_IsNotSigned_…` |
| Trang hướng dẫn một màn hình, câu "chạy Claude Code" đúng quy định tên | Đạt (rà chữ) | `HuongDan.txt` 4 bước, câu "AIchatREVIT chạy Claude Code…", dòng nhãn hiệu Anthropic / Autodesk |
| **Điều kiện xong:** máy chỉ có Revit, cài rồi mở Revit thấy nút | Chưa kiểm được trên cloud | Checklist bước 2–3 |
| **Điều kiện xong:** sau một lần đăng nhập thì vẽ được | Chưa kiểm được (bản này là add-in giai đoạn 2, chưa có lệnh vẽ) | Checklist bước 9, sau bước gộp |
| **Điều kiện xong:** máy có hai đời khác nhóm, cả hai dùng được | Phần bộ cài đạt (2024 + 2025 cài cùng lúc, đúng nền); chạy trong Revit chưa kiểm được | Kịch bản 4, 9; checklist bước 5 |
| **Test kiểm:** cài, cài đè, gỡ, cài lại | Đạt | Kịch bản 3–9 trên CI |
| **Test kiểm:** không cần quyền admin | Đạt | Kịch bản 8: token của tài khoản thường không có nhóm Administrators, mức toàn vẹn Medium; log Setup `User privileges: None`, `Administrative install mode: No`, `Install mode root key: HKEY_CURRENT_USER`; không có gì ở HKLM, Program Files |
| **Test kiểm:** không file nào của Autodesk hay Claude Code trong bộ cài | Đạt | `check-package.ps1` (mở rộng, xem lỗi 3) chạy trước ISCC; build.ps1 bước 1, 4; test đặt file giả vào `out/Revit<đời>/` |

## Lỗi tìm được

| # | Mức | Lỗi | Xử lý |
| --- | --- | --- | --- |
| 1 | Trung bình | **Bước so chữ tiếng Việt với `Default.isl` không chạy trên CI.** `build.ps1` tìm `ISCC.exe` trên PATH trước thư mục cài; ảnh Windows của GitHub có bản chuyển tiếp của Chocolatey `C:\ProgramData\Chocolatey\bin\ISCC.exe`, cạnh đó không có `Default.isl`, nên bước kiểm chỉ in `WARNING … not compared` (log CI `48214249929`). Bàn giao gd6 ghi là "báo lỗi nếu thiếu câu", thực tế chưa từng chạy | Đã sửa: tìm thư mục cài Inno Setup 6 trước PATH; với `-RequireInstaller` thiếu `Default.isl` là lỗi. CI mới in `OK: Vietnamese.isl covers every message of C:\Program Files (x86)\Inno Setup 6\Default.isl`. Test `BuildScript_ChecksPackage_BeforeCompilingInstaller` chặn tái phát |
| 2 | Trung bình | **Cài đè có thể để bản cũ nằm lại ở một đời.** Đời đã có AIchatREVIT được tích sẵn nhưng bỏ tích được; cài im lặng `/REVIT=2025` bỏ qua đời 2024 đã cài. Hệ quả: Revit 2024 chạy bản cũ, Apps & features ghi bản mới; không có cách gỡ riêng một đời | Đã sửa: đời đã có AIchatREVIT luôn được cập nhật cùng (dòng đó tích sẵn và khoá, ghi "đã có AIchatREVIT, sẽ cập nhật"; `/REVIT` cũng cộng thêm các đời đó). Quyết định tự chọn 1. Kịch bản 9 trên CI, test `PreviouslyInstalledVersions_AreAlwaysUpdated` |
| 3 | Thấp | **`check-package.ps1` hẹp:** không bắt `RevitAddInUtility.dll`, `RevitNET.dll`, `Autodesk*.dll`, script `.py`, `.sh`, `.psm1`, `.mjs`, `.lnk`, `.reg`… (skill mẫu kiểu Claude hay kèm `scripts/*.py`); không kiểm dll của từng đời đúng nền | Đã sửa: chặn `Revit*.dll`, `Autodesk*.dll` và thêm các đuôi script / file chạy được; kiểm `AIchatREVIT.Addin.dll` mỗi đời mang đúng TargetFramework theo `build/Revit.props` (thử: đổi dll 2025 vào 2024 thì bị từ chối). Không chặn nhầm `.md`, `.txt`, `.png`, `.json`, dll bên thứ ba |
| 4 | Thấp | Chữ giải thích trên trang Chọn đời bị thay bằng câu dài hơn ("không tìm thấy Revit…") sau khi trang đã dựng, có thể đè lên danh sách | Đã sửa: đo lại chiều cao, đẩy danh sách xuống. Chỉ xem được bằng mắt (checklist) |
| 5 | Thấp, để lại | Dò "Revit đang mở" bằng WMI thấy cả Revit của **tài khoản Windows khác** trên cùng máy (máy dùng chung, Remote Desktop): bộ cài bắt đóng một Revit không giữ file của mình | Để lại: hiếm với máy trạm Revit, hướng an toàn (chỉ chặn thừa); sửa cần lọc theo phiên đăng nhập. Ghi vào việc còn lại |
| 6 | Thấp, để lại | Cài đè bản mới bỏ một file của bản cũ (vd một dll) thì file cũ nằm lại tới khi gỡ cài đặt (kịch bản 9 xác nhận: gỡ cài đặt có xoá) | Để lại: đúng quyết định tự chọn 6 của gd6 (không xoá gì khi cài đè để không xoá nhầm file người dùng); vô hại với Revit vì không file `.addin` nào trỏ tới |
| 7 | Rất thấp, để lại | Bước "Kiểm Inno Setup 6" của CI in `version 0.0.0.0` (ISCC không ghi số phiên bản trong file) | Để lại: chỉ là dòng in; phiên bản thật 6.7.1 thấy ở log Setup |

Không tìm thấy lỗi ở: `PrivilegesRequired=lowest`, không HKLM / Program Files / `{commonappdata}`; bảng `[Files]` đệ quy
không tên file; giữ skill và dữ liệu người dùng; xoá `.addin` tên cũ chỉ khi đúng AddInId; tìm `claude.exe` khớp
`ClaudeLocator` (trừ kiểm "MZ", đã ghi trong gd6); tham số `/REVIT=` không đổi hành vi với khách bấm đúp (chỉ đọc khi có
trên dòng lệnh); chữ tiếng Việt (UTF-8 BOM, đủ câu, không lỗi mã hoá, không tên cũ ngoài hai chỗ được phép trong
`ProjectNameTests`).

## Test thêm

`tests/AIchatREVIT.InstallerTest/test-installer.ps1` (CI, máy Windows của GitHub), so với gd6:

| # | Kịch bản mới / chặt hơn |
| --- | --- |
| 1, 2 | Mã thoát phải đúng **7** (dừng ở "Chuẩn bị cài"), không chỉ "khác 0" (trước đây Setup hỏng vì lý do khác cũng đạt); kiểm không có thư mục `%LocalAppData%\Programs\AIchatREVIT`, không mục gỡ cài đặt |
| 1b | `/REVIT=2023,2025` (đời không hỗ trợ lẫn đời hợp lệ): mã 7, không ghi gì |
| 3 | Mục gỡ cài đặt ở HKCU: tên `AIchatREVIT`, phiên bản `0.0.1`, nhà phát hành, trình gỡ nằm trong hồ sơ người dùng; log Setup không ở chế độ quản trị |
| 4 | Đời 2026 đã cài được cập nhật cùng dù `/REVIT=2024,2025` |
| 5 | Thêm `.local\bin\claude.exe` và `.claude\settings.json` giả (chỉ tạo khi chưa có, xoá sau khi thử): phải còn nguyên qua cài đè và gỡ |
| 5b | Gỡ cài đặt khi `Revit.exe` đang chạy: bị từ chối, trình gỡ, mục gỡ cài đặt và mọi file còn nguyên |
| 6, 7 | Sau khi gỡ: không file nào ngoài file người dùng dưới `Addins`, không thư mục rỗng sót lại, thư mục `%LocalAppData%\Programs\AIchatREVIT` biến mất |
| 8 | Tài khoản thường tên `cri ầ<6 ký tự>` (dấu cách và chữ có dấu, nên đường dẫn hồ sơ không phải ASCII); kiểm **token thật** của tài khoản (`whoami /groups`): không nhóm Administrators, mức toàn vẹn Medium; log `User privileges: None`; gỡ xong không để rác |
| 9 | Nâng cấp: dịch chính `.iss` thành bản cũ `0.0.0` (có thêm một file chỉ bản cũ có, dll khác byte), cài cho 2024 + 2025; rồi cài bản này với `/REVIT=2025`: cả hai đời được cập nhật đúng từng byte, chỉ một dòng AIchatREVIT trong Apps & features, phiên bản `0.0.1`; gỡ xoá sạch cả file chỉ bản cũ có |

`tests/AIchatREVIT.Tests/InstallerTests.cs`: thêm `PreviouslyInstalledVersions_AreAlwaysUpdated`; kiểm thứ tự tìm ISCC và
lỗi khi thiếu `Default.isl`; `check-package` thêm 5 file cấm (`RevitAddInUtility.dll`, `Autodesk.*.dll`, `.py`, `.sh`,
`.lnk` trong thư mục skill), 3 trường hợp dll sai nền / không rõ nền, và các file hợp lệ phải lọt qua (skill mẫu
`SKILL.md`, `.txt`, `.png` trong `Skills/<tên>/`, dll bên thứ ba, `.deps.json`). Cố ý làm hỏng hai chỗ (bỏ "đời đã cài"
khi đọc trang, tắt lỗi thiếu `Default.isl`): test bắt cả hai.

## Kết quả build và test (máy cloud)

- `pwsh build.ps1 -SkipTests`: build bốn đời 2024 / 2025 / 2026 / 2027 **0 cảnh báo, 0 lỗi**; `check-package: OK, 63
  files in 4 Revit version folders` (có kiểm nền); bỏ qua ISCC (Linux) đúng thiết kế.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): **444/444 đạt** (443 cũ + 1 mới; các trường hợp mới của
  `check-package` nằm trong test cũ).
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true`: net48, net8.0, net10.0, 0 cảnh báo, 0 lỗi.
- Parse bằng PowerShell 7.7.1: `build.ps1`, `installer/check-package.ps1`, `tests/AIchatREVIT.InstallerTest/test-installer.ps1`,
  `tests/AIchatREVIT.LoopbackProbe/run-as-standard-user.ps1`: 0 lỗi. Hai script mới / sửa vẫn chỉ ASCII. Script thử cài
  chạy trên Linux thì từ chối (mã 2), không làm gì.

## CI

Đọc bằng `gh api`. Lượt sửa theo CI đã dùng: **0 / 3**.

| Lần chạy | Commit | Kết quả |
| --- | --- | --- |
| `48225540719` | `49895cf` (commit mã cuối) | **Xanh cả 10 bước** (lấy mã, .NET, NuGet, kiểm Inno Setup, build + test + đóng gói, thử cổng, thử cài, hai artifact) |

- Build bốn đời 0 lỗi; test net48, net8.0, net10.0 đều **444/444**; `OK: Vietnamese.isl covers every message of
  C:\Program Files (x86)\Inno Setup 6\Default.isl`; ISCC ra `AIchatREVIT-Setup-0.0.1.exe`.
- Thử cài: 151 dòng kiểm `ok`, 0 `FAIL`, `RESULT: all checks passed`.
- Artifact: **`AIchatREVIT-Setup-49895cf774a08da28224b81bc8d75eb55620d8be`** (file cài) và
  `AIchatREVIT-addin-49895cf774a08da28224b81bc8d75eb55620d8be` (bản build kèm log thử cài trong `_kiem-tra/installer/`),
  giữ 14 ngày. Máy cloud không tải
  được artifact (máy lưu trữ của GitHub bị chặn); đọc log job thay.

## Con số chờ chủ dự án duyệt

Bước test không thêm con số nào khách thấy. Giữ nguyên bảng của `docs/ban-giao/gd6.md` (số phiên bản `0.0.1`, các đời
2024–2027, Windows 10 64-bit trở lên). Số kỹ thuật mới (khách không thấy): CI chờ trình gỡ bị từ chối tối đa 120 giây,
chờ thư mục bộ cài biến mất tối đa 30 giây.

## Quyết định tự chọn

1. **Đời đã có AIchatREVIT luôn được cập nhật cùng** khi cài đè (lỗi 2): rẻ, an toàn, đổi lại được (bỏ ba dòng trong
   `[Code]`). Muốn bỏ add-in khỏi hẳn một đời thì dùng Gỡ cài đặt rồi cài lại các đời còn lại. Nếu chủ dự án muốn bỏ tích
   được để gỡ riêng một đời thì phải viết thêm phần xoá file của đời đó (rủi ro xoá nhầm skill người dùng), chưa làm.
2. **`check-package.ps1` chặn mọi file script** kể cả trong thư mục skill (`.py`, `.sh`…), theo quy tắc "Skill vẽ chỉ là
   chữ". Giai đoạn 5 muốn kèm loại file khác chữ / ảnh thì phải sửa script này có chủ ý.
3. Giữ quyết định tự chọn của gd6, trừ ý "bỏ tích một đời" (nay không bỏ tích được đời đã cài).

## Chưa kiểm được

- **Chưa chạy trên Revit thật**: Revit nạp add-in từ thư mục bộ cài chép, nút trên ribbon, đăng nhập một lần, hai đời
  khác nhóm cùng chạy, vẽ được (sau bước gộp). Checklist `docs/checklist-gd6.md`.
- Giao diện bộ cài (chữ có dấu, chữ không bị cắt, dòng bị khoá ở trang Chọn đời, trang Claude Code, nút Kiểm lại): CI
  chỉ cài im lặng.
- Dò Revit bằng khoá registry và danh sách gỡ cài đặt (tên khoá theo trí nhớ của agent viết; CI chỉ thử dấu hiệu thư
  mục `Revit.exe`).
- SmartScreen với file chưa ký, gỡ từ Settings bằng tay, hộp "Revit đang mở" ở chế độ có giao diện.
- Tài liệu Inno Setup, Autodesk trên web bị chặn; đã đọc mã nguồn trợ giúp Inno Setup trên GitHub (như gd6).

## Việc chủ dự án phải làm

- Thử tay theo `docs/checklist-gd6.md` (đã sửa: tải từ nhánh `rvt/gd6-test`, bỏ chặn file trước khi giải nén, đời đã
  cài bị khoá ở trang Chọn đời), tốt nhất tài khoản Windows thường, máy có hai đời khác nhóm.
- Duyệt số phiên bản và tên file cài (bảng của gd6), quyết việc ký số.

## Ghi chú cho bước gộp (`rvt/gop-gd4-gd5-gd6`)

- Skill mẫu của giai đoạn 5 phải nằm **dưới `out/Revit<đời>/`** (vd `out/Revit<đời>/AIchatREVIT/Skills/<tên>/SKILL.md`)
  để tự vào bộ cài và tự bị gỡ; đặt chỗ khác thì phải thêm dòng `[Files]` (test `Files_CopyEachRevitFolderRecursively_…`
  sẽ báo, sửa có chủ ý). Skill mẫu chỉ được là chữ / ảnh: `check-package.ps1` từ chối `.py`, `.sh`, `.ps1`, `.js`, `.exe`…
- Skill người dùng (kế hoạch: `%AppData%\AIchatREVIT\skills\`) nằm ngoài chỗ bộ cài chép nên không bao giờ bị xoá. Nếu
  giai đoạn 5 cho người dùng sửa thẳng skill mẫu trong thư mục add-in thì bản sửa đó sẽ bị cài đè ghi lại và bị gỡ cùng
  add-in: nên chép skill mẫu sang thư mục người dùng trước khi cho sửa.
- Chạy lại `build.ps1` (CI làm) để `check-package.ps1` kiểm dll mới của giai đoạn 3–5 (dll bên thứ ba được phép, trừ tên
  bắt đầu bằng `Revit` / `Autodesk`).
- Nếu giai đoạn sau đổi `ClaudeLocator` thì cập nhật cùng `[Code]` của `.iss` và test `ClaudeCodeSearch_LooksWhereTheAddinLooks`.

## Thời gian

Khoảng 02:44 → 03:00 UTC (rà mã, đọc log CI, viết phần lớn sửa), bị ngắt vì hết hạn mức, làm tiếp 04:01 → 04:15 UTC
(test thêm, build, test, một lần CI khoảng 6 phút, tài liệu). Tốn nhất: rà `.iss` và log CI, viết các kịch bản thử cài
mới. Không thấy số token chính xác.
