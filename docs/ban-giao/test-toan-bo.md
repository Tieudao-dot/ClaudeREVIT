# Bàn giao bước test toàn bộ cuối chuỗi

Nhánh `rvt/test-toan-bo`, tách từ `rvt/ux-khep` (tip `49f0470`, mã `dca255b`; quy tắc `origin/rvt/quy-tac-lam-viec` đã có sẵn, gộp không đổi gì).
Nhánh `rvt/test-toan-bo` trên GitHub trước đó nằm ở `eea8532` (bước MT cũ, tổ tiên của `rvt/ux-khep`); đã tiến lên bằng fast-forward, không mất commit nào.
Soạn 10/12/2026 bởi agent test toàn bộ (chưa viết hay test bước nào trước đó). **Chưa chạy trên Revit thật, chưa thử Claude Code thật.**

## Kết luận một dòng

Không có lỗi hành vi mức nặng. Tìm 4 điểm mức vừa và nhẹ đều là lỗ hổng test hoặc tài liệu lệch (đã sửa), 4 điểm nhẹ còn lại ghi rõ ở "Lỗi còn lại". CI xanh ngay lượt đầu trên commit mã cuối. **Đạt tiêu chí "ổn thỏa"** của chủ dự án (CI xanh, test đạt, bộ cài đạt, không còn lỗi nặng), trong phạm vi một bên chưa có Windows và Revit thật.

## Build và test trên đúng commit gốc (`49f0470`, máy cloud Linux, SDK 10.0.405)

| Việc | Kết quả |
| --- | --- |
| Build add-in bốn đời (`-p:RevitVersion=2024` đến `2027`, `-p:EnableWindowsTargeting=true`) | 0 cảnh báo, 0 lỗi mỗi đời. Làm hai lần: trên cây có sẵn và trên một bản clone mới tinh (không `bin`/`obj`), để cảnh báo không bị che bởi build tăng dần |
| `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0) | **3154 / 3154** trước bước này; **3172 / 3172** sau (thêm 18 ca của `Gop/TtbTests.cs`) |
| `-p:AllTestFrameworks=true` (kiểm biên dịch net48, net8.0, net10.0) | 0 lỗi; 6 cảnh báo xUnit1031 / xUnit2029 trong code test (có từ đợt UX, không phải của bước này) |
| Node `node --test server/apps-script/test/*.test.js` | `# pass 146`, `# fail 0` |
| `tests/AIchatREVIT.UiSnapshot`, `tests/AIchatREVIT.PdfProbe` (build) | 0 cảnh báo, 0 lỗi |
| `installer/check-package.ps1 -OutRoot out` (pwsh trên Linux) | `OK, 95 files in 4 Revit version folders, none forbidden, 2 sample skills in each` |
| `tools/list` (test `MtTests.ToolsList_Do_50Lenh_DuoiTran_KhongNoiTran`) | **50 lệnh (48 Revit + 2 skill), 77 776 / 80 000 ký tự**, còn 2 224; không đổi so với trước đợt UX, trần không nới |

## CI (commit mã cuối `55194ef`)

- Lần chạy **`48548016174`**, nhánh `rvt/test-toan-bo`, commit `55194ef`: **thành công ngay lượt đầu**, không rerun, không phải sửa theo CI. (Lần chạy `48546770713` trên `2472be0` bị hủy vì có lần đẩy mới; không có kết quả.)
- Đọc bằng `gh api` từ log: `Total tests: 3172` ba lần (net48, net8.0, net10.0); Node `# pass 146` `# fail 0`; `RESULT: all checks passed.` (thử cài); `UI snapshot exit=0 images=68`, `images=68 blank=0 failed=0`; PDF probe exit 0 ở cả ba nền; `SIGNTEST` bốn dòng đạt (không có secret thì bỏ qua gọn 41 file; ký bằng chứng thư tự ký sinh lúc chạy 41 file, mật khẩu không có trong log; sai mật khẩu bị từ chối, PowerShell 5.1 ký được với đường dẫn có dấu cách, nháy, `$`, `;`; chứng thư thử đã xoá).
- Thử cài (`test-installer.ps1`, kể cả tài khoản Windows thường): 261 dòng `ok`, các kịch bản 0 đến 9 (không có Revit, đời không hỗ trợ, Revit đang chạy, dò Revit, cài `/REVIT=2024,2025`, cài đè, gỡ khi Revit chạy bị từ chối, gỡ, cài lại, nâng cấp từ bản cũ, tài khoản thường). Thư mục `Documents\AIchatREVIT\Xuat` (file đã xuất và ghi chú của khách) còn nguyên sau cài đè và gỡ. `installer/check-package.ps1` trên CI: `OK, 95 files … none forbidden`.
- Không có test chập chờn ở lượt này; hai test MCP từng chập chờn đạt (`InvalidUtf8Body_Is400` 6 ms, `IdleConnections_AreCut_AndTheServerRecovers` 8 giây, `StopWithIdleConnectionsOpen_IsQuick` 131 ms).

## Bộ cài và artifact

- Tên artifact (kiểm tồn tại bằng `gh api …/artifacts`, không tải về, không giải nén): `AIchatREVIT-Setup-55194ef160bf5d5714c3b0637236a3de2c4910b3` (2 301 579 byte, chứa `AIchatREVIT-Setup-0.0.1.exe`, **2,7 MB** theo log build, **chưa ký số** vì chưa có chứng thư); `AIchatREVIT-addin-55194ef…` (8 759 852 byte); `AIchatREVIT-pdf-probe-55194ef…` (604 508 byte); `AIchatREVIT-ui-55194ef…` (3 964 940 byte, 68 ảnh giao diện). Tất cả chưa hết hạn.
- Thử phá `check-package.ps1` ngoài các test sẵn có (thả từng file vào bản sao của `out/`): bắt file Autodesk (`Autodesk.*.dll`, `RevitNET.dll`, `RevitAddInUtility.dll`), `.rvt`, `.rfa`, `.rte`, `.pem`, `.pfx`, `claude`, `claude-code.exe`, `Claude.Exe`, thư mục `@anthropic-ai`, mọi dạng script và chương trình (`.ps1`, `.vbs`, `.msi`, `.com`, `.scr`, `.hta`, `.wsf`, `.reg`, `.lnk`, `.py` trong skill), khoá riêng và link Google Sheet nằm trong DLL hay file chữ. **Không bắt** `.env`, `.jar`, `.dll.config`, `.dwg` (mức nhẹ, xem "Lỗi còn lại").

## Đã kiểm gì, theo từng nhóm của brief

| Nhóm | Cách kiểm | Kết quả |
| --- | --- | --- |
| Kịch bản nghiệm thu giai đoạn 7, số lệnh, tên lệnh, `tools/list`, MCP đủ lệnh và Bearer | chạy lại `NghiemThu/` (8 kịch bản, 6 tình huống lỗi, Skill vẽ qua đường thật) và `MtTests`; cấy lỗi M06, M24, M25 (mã Bearer, Host lạ, nhiều Authorization) | đạt; cả ba lỗi cấy bị bắt |
| An toàn xuyên đợt | `SafetyBypassTests`, `Gd4AttackTests`, `MtTests`, `Dot2Tests` chạy lại; cấy lỗi vào cổng (IFC luôn hỏi, đếm lệnh xuất, cộng dồn, ngưỡng, xoá đã xác nhận đặt lại cộng dồn, Xem trước chặn lệnh xuất, đếm bước chặn, lượt mới báo cổng) | đạt; mọi lỗi cấy vào cổng bị bắt (M01 đến M05, M19, M26, M27, M33, M34) |
| Skill vẽ (ba nhãn, Word / PDF / Markdown, Admin theo máy) | chạy lại `Skills/`, `Device/AdminSkill*`; cấy lỗi M13, M16, M31, M32 (bật Admin khi chưa xem, bỏ so băm nội dung, sửa Default không tắt bản gốc, xoá được Default / Admin) | đạt; cả bốn bị bắt |
| Quản lý thiết bị | chạy lại `Device/` và Node 146; cấy lỗi M10, M11, M18, M21, M28, M29, M30 (máy khác, phát lại, lỗi không ký, cấu hình dở dang, bỏ kiểm khoá công khai, máy hết hạn vẫn chạy, không đọc được trạng thái) | đạt; 5 bị bắt ngay, 1 lỗ hổng test (M30, đã vá), 1 lỗi tương đương (M21: `WebApp` và `PublicKey` luôn cùng có hoặc cùng không, nên `&&` hay `||` cho cùng kết quả). `DeviceServerSettings.cs` đang để trống đúng thiết kế (chưa nối, không chặn oan) |
| Bộ cài | `check-package.ps1` (trên máy và trên CI), thử phá (ở trên), `test-installer.ps1` và bước ký thử trên CI | đạt |
| Giao diện | `ThemeKeyCollisionTests`, `UiHygieneTests` trong 3172 test; ảnh chụp CI | đạt; 68 ảnh, exit 0, không ảnh trắng |
| Đợt UX | `UxAttackTests`, `UxAgentTests`, `UxAccountTests`, `UxTienDoTests`, `ToolProgressTests`, `GreetingAndExpiryTests`; cấy lỗi M07, M08, M09, M12, M14, M15, M20, M22, M23 (cờ an toàn của dòng lệnh Claude, luật chữ ký Anthropic, che chữ gói báo lỗi, Dừng không huỷ lệnh, ngưỡng tiến độ) | đạt; 8 bị bắt ngay, 1 lỗ hổng test (M12, đã vá). Đăng nhập ẩn và cài ngầm chỉ thử với Claude giả; không chạy `claude` thật |
| Bí mật và dữ liệu | `git grep` khoá riêng, token dịch vụ, email; thêm test quét cả repo; `git ls-files` không có `.pfx`, `.pem`, `.rvt`, `.rfa`, `RevitAPI*`, `claude.exe` | sạch (chỉ có chuỗi giả của test bộ che chữ như `sk-ant-api03-ABCDEFGH`) |
| Tài liệu | đối chiếu `README.md`, `docs/tong-quan.md`, `CLAUDE.md` (Cấu trúc, Build và test) với mã; `build.ps1` so với `docs/checklist-*.md` | sửa 1 chỗ lệch (README, xem lỗi 1); số lệnh 48 (12 đọc, 36 ghi / xuất), thư mục và checklist khớp; mọi checklist (trừ `checklist-gd0.md`, đã được checklist giai đoạn 1 thay) có trong `build.ps1` |

## Test thêm: `tests/AIchatREVIT.Tests/Gop/TtbTests.cs` (18 ca)

- quét mọi file chữ của repo tìm khoá riêng (PEM có thân thật) và token dịch vụ (GitHub, Google, AWS, Slack); thử riêng bộ quét bằng mẫu dựng lúc chạy và kiểm không báo oan các chuỗi giả của test;
- kiểu mạng (`HttpClient`, `Socket`, `TcpClient`…) chỉ xuất hiện ở `McpHttpServer.cs` và `DeviceTransport.cs`; MCP chỉ nghe `IPAddress.Loopback` và kiểm lại mỗi kết nối vào; đường thiết bị không tự theo chuyển hướng;
- số lệnh Revit (và số đọc / ghi) trong `docs/tong-quan.md`, `CLAUDE.md`, `README.md` bằng số thật của danh mục lệnh; đoạn "Trạng thái" đầu README không kẹt ở giai đoạn cũ;
- mọi `docs/checklist-*.md` (trừ giai đoạn 0) có trong `build.ps1`;
- bộ che chữ của gói báo lỗi (`SupportBundleSanitizer.Clean`) che email và token khi đứng một mình (không nhờ bộ lọc nhật ký bỏ cột trước);
- khoá thiết bị: hàm hỏi trạng thái ném lỗi thì lượt bị chặn với câu tiếng Việt, Claude không được gọi, chữ lỗi thô không lộ ra.

## Cấy lỗi

**43 lỗi hiệu lực**, mỗi lỗi chạy trong bản sao ngoài repo (`dotnet test` đầy đủ net10.0 cho 34 lỗi mã; bộ test lọc cho 9 lỗi tài liệu / kiểu mạng), phục hồi sau mỗi lỗi (kiểm `git status` sạch trước khi commit).

| Kết quả | Số |
| --- | --- |
| Bị test sẵn có bắt ngay | 31 |
| Lọt, là lỗ hổng test thật (đã thêm test, chạy lại thì bắt) | 2 (M12 bộ che chữ gói báo lỗi; M30 khoá thiết bị khi không đọc được trạng thái) |
| Lọt, lỗi tương đương (kiểm dư, kết quả không đổi) | 1 (M21) |
| Lỗi tài liệu / kiểu mạng / bí mật cấy để thử các test mới: bị test mới bắt (một lỗi cũng có test cũ bắt) | 9 (README và `CLAUDE.md` ghi sai số lệnh, token và khoá riêng lọt vào repo, `build.ps1` quên một checklist, lệnh Revit mở `HttpClient`, MCP nghe mọi địa chỉ, thiết bị tự theo chuyển hướng, khung chat tự khởi chạy tiến trình) |

Chỗ cấy: cổng an toàn và Xem trước, máy chủ MCP (Bearer, Host, Authorization), dòng lệnh Claude Code (cờ an toàn), luật chữ ký Anthropic, phong bì có chữ ký của thiết bị (máy khác, phát lại, khoá công khai, lỗi không ký, hết hạn), skill ba nhãn và skill Admin, tên thư mục xuất, gói báo lỗi, Dừng và tiến độ, các con số khách gặp.

## Lỗi tìm được và xử lý

| # | Mức | Lỗi (lời thường) | Xử lý |
| --- | --- | --- | --- |
| 1 | Vừa | Đoạn "Trạng thái" đầu `README.md`, thứ chủ dự án đọc đầu tiên, vẫn ghi "giai đoạn 3, 13 lệnh" và skill `Admin` là "bản sau", trong khi dự án đã xong cả chuỗi, 48 lệnh | Viết lại đoạn đó cho đúng hiện trạng; test `Readme_StatusParagraph_IsNotStuckAtAnEarlierStage` và `Docs_StateTheRealNumberOfRevitCommands` giữ cho nó không lệch nữa |
| 2 | Vừa | Bộ che email và token của gói báo lỗi không có test riêng: bỏ nó đi thì mọi test vẫn xanh, vì bộ lọc nhật ký đang bỏ sẵn cột chứa chúng. Sau này ai cho một cột đi qua là lộ | Thêm `Sanitizer_Clean_HidesEmailsAndTokensOnItsOwn` (cấy lỗi M12) |
| 3 | Vừa | Nhánh "không đọc được trạng thái máy thì chặn lượt" của khoá thiết bị không có test: đổi thành "cho chạy" thì mọi test vẫn xanh | Thêm `DeviceGuard_WhenTheStateCannotBeRead_BlocksTheTurn_AndNeverReachesClaude` (cấy lỗi M30) |
| 4 | Nhẹ | Chưa có test nào quét bí mật cho cả repo (chỉ thư mục `server/`), giữ kiểu mạng ở đúng hai file, đối chiếu số lệnh trong tài liệu, hay đòi mọi checklist có trong `build.ps1` | Thêm các test tương ứng ở `TtbTests.cs` |

Không đổi hành vi nào khách thấy, không đổi con số nào, không đụng `ci.yml`, `chuoi-cloud.md`, quy tắc trong `CLAUDE.md`, `src/AIchatREVIT.Device/`, `server/`. Mã `src/` không đổi dòng nào.

## Lỗi còn lại (cho chủ dự án quyết có làm thêm lượt không)

Không còn lỗi mức nặng hay vừa. Mức nhẹ, để lại:

1. `installer/check-package.ps1` không bắt `.env`, `.jar`, `.dll.config`, `.dwg` trong thư mục được đóng gói. Bản build do `build.ps1` xuất không bao giờ có các file này, nên chưa gây hại; muốn chặt hơn thì thêm vào danh sách của script.
2. Lệnh bị bấm **Dừng** khi còn xếp hàng chờ Revit vẫn chạy khi tới lượt (hành vi cũ, đã ghi ở đợt UX).
3. Sáu cảnh báo xUnit1031 / xUnit2029 trong code test (`UxAgentTests.cs`, `UxAccountTests.cs`), chỉ hiện khi build test; không ảnh hưởng add-in (0 cảnh báo).
4. `checklist-gd0.md` không được chép vào `out/` (cố ý: checklist giai đoạn 1 thay nó); test mới ghi sẵn ngoại lệ này.

## Chưa kiểm được

Chưa chạy trên Revit thật (hình học, hộp xác nhận, Ctrl+Z thật, Dừng một lệnh thật và rollback `Transaction` thật, xuất PDF / DWG / IFC / Excel thật, nạp family thật). Chưa thử Claude Code thật (đăng nhập ẩn, cài ngầm bằng PowerShell thật, chữ ký thật của `claude.exe`, danh sách model và gói tài khoản, thang phần trăm hạn mức). Chưa chạy trên Windows có Word. Apps Script và Sheet thật chưa nối (máy chủ chỉ thử bằng bản giả của dịch vụ Google). Giao diện chỉ kiểm bằng mắt (68 ảnh CI chưa ai xem). Test net48 và net8.0 chạy thật chỉ ở CI (đạt 3172 mỗi nền); trên máy cloud chỉ biên dịch. Bộ cài chưa ký số, SmartScreen chưa thử. Ổ đĩa ánh xạ mạng (xuất file) chỉ có ở Windows.

## Việc chủ dự án làm được

1. Tải artifact `AIchatREVIT-Setup-55194ef…` ở trang Actions (lần chạy `48548016174`), cài thử trên Windows (tốt nhất tài khoản thường) theo `docs/checklist-cai-dat.md` (bản trong bộ cài: `HUONG-DAN-THU-CAI-DAT.md`) và `docs/checklist-gd7.md` (`HUONG-DAN-THU.md`).
2. Mở Sheet quản lý thiết bị, dán mã máy chủ mới (`server/apps-script/mot-file/MayChu.js`), điền hai ô liên hệ và "Bản mới nhất", triển khai bản mới của web app (theo `docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md`); điền `DeviceServerSettings.cs` bằng giá trị thật rồi build lại.
3. Xem 68 ảnh giao diện trong artifact `AIchatREVIT-ui-55194ef…` (sáng / tối, 100% / 150%).
4. Duyệt các bảng "Con số chờ chủ dự án duyệt" và "Quyết định tự chọn" của `docs/nang-cap/bao-cao.md`, `docs/nang-cap-2/bao-cao.md`, `docs/ban-giao/ux-bao-cao.md`; chốt chính sách tài khoản Team / Enterprise / API key, chọn chứng thư ký số, hỏi Anthropic và người hiểu luật như đã ghi ở các báo cáo đó.

## Con số chờ chủ dự án duyệt

Không có số mới ở bước này (không đổi con số nào khách gặp).

## Quyết định tự chọn

1. Vá lỗ hổng test bằng test mới, không đổi mã `src/`. Đổi lại: không có gì để đổi.
2. Danh sách file được dùng kiểu mạng (hai file) viết cứng trong test; thêm chỗ dùng mạng hợp lệ thì sửa danh sách ở `TtbTests.Static_NetworkTypes_…` kèm lý do.
3. Không sửa `check-package.ps1` (lỗi nhẹ, bản build không bao giờ có các file đó); để chủ dự án quyết.
4. Viết lại đoạn "Trạng thái" README ngắn và trỏ sang báo cáo các đợt, giữ nguyên các đoạn lịch sử bên dưới (kể cả chữ "bản sau" của lúc đó, đã ghi chú ở cuối đoạn).

## Thời gian

Khoảng 3 giờ (ước lượng, không xem được số token chính xác). Tốn nhất: ba lượt cấy lỗi (mỗi lỗi mã phải build lại bộ test, khoảng 50 giây) và chờ CI (khoảng 9 phút mỗi lượt).
