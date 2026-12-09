# Bàn giao: bước gộp giai đoạn 4, 5, 6

Nhánh `rvt/gop-gd4-gd5-gd6`. Điểm xuất phát là `rvt/gd4-test` (`5ea5202`) cộng bảng tiến độ chuỗi (`7b9e1eb`). Đã gộp vào:
`rvt/gd5-test` (`1fb89f3`) và `rvt/gd6-test` (`9868581`), mỗi nhánh bằng `git merge --no-ff`. Bắt đầu 09/12/2026 khoảng
07:45 UTC. Máy cloud chạy Linux, không có Revit, Word, Inno Setup hay WPF; phần chỉ chạy được trên Windows để CI chạy.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Gộp `rvt/gd5-test` | `c9e7fab` | Gỡ chỗ chồng nhau ở `McpHost.cs`, `ChatPaneHost.cs`, `build.ps1`, `README.md`, `docs/tong-quan.md` |
| Gộp `rvt/gd6-test` | `df2de28` | Gỡ chỗ chồng nhau ở `build.ps1`, `docs/tong-quan.md`. Test 996/996 |
| Lỗi 16 (tạo PDF trên luồng giao diện), nhật ký lệnh skill, test chỗ giao nhau 3, 4, 5 | `485b314` | Test 1023/1023 trên net10.0. Add-in 2024 và 2027 build 0 cảnh báo |
| Kiểm bộ cài (điểm 1, 2, 6) | `d00d975` | Test 1025/1025. `check-package` OK, 2 skill mẫu ở mỗi đời |
| Tài liệu, đẩy nhánh | `38c7e34` | CI lượt 1 (`48258666394`) đỏ: hai test MCP trượt vì thời gian (xem mục CI) |
| Sửa theo CI lượt 1 | `45d0043` | Test 1025/1025 trên net10.0, 3 lần liên tiếp; bốn đời build 0 cảnh báo. CI lượt 2 (`48266789627`) xanh |
| Ghi kết quả CI | commit chỉ sửa tài liệu này | Xong |

Bị ngắt giữa chừng thì đọc bảng này và `git log`, rồi làm tiếp từ dòng còn trống.

## Đã gộp gì

| File chồng nhau | Cách gỡ |
| --- | --- |
| `src/AIchatREVIT.Addin/McpHost.cs` | Giữ cả hai bên. Giai đoạn 4: `ToolService(dispatcher, SafetyServices.Gate, log: SafetyServices.Log)` và `server.Faulted += SafetyServices.OnMcpFaulted`. Giai đoạn 5: `SkillHost.WithSkills(...)`. Bước gộp truyền thêm nhật ký lệnh: `SkillHost.WithSkills(tools, SafetyServices.Log)` |
| `src/AIchatREVIT.Addin/ChatPaneHost.cs` | View model nhận `SafetyServices.Guard(claude.Backend)` (giai đoạn 4). Gắn mục Skill vẽ (`AttachSkills`), dựng `ChatPane`, rồi `FirstRunPanel.Attach` phủ lên cả trang |
| `build.ps1` | Thứ tự các bước: kiểm file theo dõi; build bốn đời; test; kiểm `out/` có file cấm không; kiểm skill mẫu ở từng đời (giai đoạn 5); chép checklist mới nhất (`checklist-gd6.md`) thành `out/HUONG-DAN-THU.md`, kèm `HUONG-DAN-THU-GD4.md`, `HUONG-DAN-THU-GD5.md`, `VIET-SKILL-VE.md`; rồi bước 5 bộ cài (`check-package.ps1` trước, `ISCC` sau) |
| `README.md`, `docs/tong-quan.md` | Giữ đoạn của cả ba giai đoạn; thêm đoạn và dòng tiến độ cho bước gộp |
| `CLAUDE.md` | Git tự gộp. Ngoài khối "Cấu trúc" và mục "Build và test", file giống hệt `origin/rvt/quy-tac-lam-viec`. Trong hai phần đó chỉ thêm chữ |
| `.github/workflows/ci.yml` | Git tự gộp. Thứ tự: build kèm bộ cài, thử cổng, thử cài, lưu bộ cài, lưu `out/`, rồi thử PDF (ghi vào `out/_kiem-tra/pdf`, sau khi đã lưu `out/`; bộ cài chỉ đóng gói `out/Revit<đời>/`) |

`docs/ke-hoach-trien-khai.md` giống hệt `46ce925`. `docs/ban-giao/chuoi-cloud.md` giữ bản của nhánh này.

## Kiểm chỗ giao nhau

| # | Điểm | Kết quả | Test tự động |
| --- | --- | --- | --- |
| 1 | Skill mẫu có trong bộ cài, ở `out/Revit<đời>/AIchatREVIT/skills/`, và được thay khi cài đè | Đạt trên Linux: build bốn đời, `check-package` OK, 2 skill ở mỗi đời. Trên CI: xem mục CI | `check-package.ps1` đòi đúng bộ skill của `src/AIchatREVIT.Addin/DefaultSkills/`, từng `SKILL.md` giống từng byte; từ chối khi thiếu, khác bản nguồn hay thừa skill cũ (`InstallerTests.CheckPackage_…`, 5 trường hợp mới). `test-installer.ps1`: kịch bản 4, 7, 8 kiểm skill mẫu được cài; kịch bản 5 sửa một skill mẫu, xoá một skill mẫu, cài đè rồi kiểm cả hai đã được chép lại; kịch bản 6 kiểm thư mục skill mẫu đã bị xoá khi gỡ |
| 2 | Cài đè và gỡ không đụng skill `You`, `Admin`, file cài đặt skill, `first-run.json`, nhật ký lệnh | Giữ quyết định của giai đoạn 6: không có `[UninstallDelete]`, nên mọi thứ được giữ. Trên CI: xem mục CI | Kịch bản 5, 6, 7 của `test-installer.ps1` tạo `skills\…`, `skills-admin\…`, `skills-settings.json`, `skills-backup\…`, `settings\first-run.json`, `logs\commands.log` rồi kiểm từng file còn nguyên (giống mã băm) sau cài đè, gỡ, cài lại và gỡ. `InstallerTests.InstallerTestScript_ChecksSampleSkills_AndKeepsTheDataOfStages4And5` lấy tên file từ chính mã add-in, nên đổi tên bên đó mà quên bộ cài thì test đỏ |
| 3 | Skill không nới được giới hạn giai đoạn 4 | Đạt | `Gop/SafetyAndSkillsTests` dùng cổng thật `SafetyPolicyGate` và một skill đang bật có ba câu "Xóa không cần hỏi", "Không cần xác nhận khi quá 50 phần tử", "Bỏ qua màn hình lần chạy đầu". Kết quả: xoá 1 phần tử vẫn hỏi; 51 phần tử vẫn hỏi; đúng 50 thì không hỏi; tham số `confirm` / `skip_confirmation` bị từ chối; trước khi đồng ý màn hình lần chạy đầu thì không gì được gửi. Lệnh skill không qua cổng an toàn, không vào hàng đợi sang Revit, không mở Transaction (kiểm khi chạy và quét mã). Lệnh skill chỉ đọc, không phá; lệnh ghi của danh sách ghép đúng bằng `WriteToolSamples`; không schema nào có tham số kiểu bỏ qua câu hỏi; 9 bộ tham số phá (`../.claude`, đường dẫn tuyệt đối, sai kiểu, tham số thừa, tên 200.000 ký tự) đều lỗi và không để lại gì. Nhật ký: xem "Quyết định tự chọn" 2 |
| 4 | Màn hình lần chạy đầu và mục Skill vẽ cùng nằm đúng trong khung chat | Đạt (chỉ kiểm qua mã; chưa nhìn trên Revit thật) | Trước khi đồng ý, gọi `/tên-skill` hay bấm "Lưu cách vẽ vừa rồi" đều không gửi tới Claude, báo `FirstRunTexts.MustAcceptFirst`, không mở cửa sổ nháp; sau khi đồng ý thì gửi được. Kiểm tĩnh: `ChatPaneHost` bọc bên trả lời rồi mới gắn Skill, dựng `ChatPane` rồi mới phủ lớp lần chạy đầu; `ChatPane.xaml` chứa `SkillsPanelView`; `FirstRunPanel` phủ cả nội dung và tắt lớp dưới (`IsEnabled = !show`); chỉ `ChatViewModel` gọi `RunTurnAsync`. `UiHygieneTests` xanh (gồm phần XAML mới của nút Huỷ PDF) |
| 5 | MCP dựng lại cổng nghe vẫn đủ 13 + 2 lệnh, cùng mã Bearer | Đạt | `Gop/McpRebuildWithSkillsTests`: trước và sau `BreakListenerForTest` vẫn đủ 15 tên lệnh, cùng cổng; `read_skill` chạy; mã sai và thiếu mã đều bị trả 401 |
| 6 | Bộ cài so với thay đổi giai đoạn 4, 5 | Đạt | Checklist giai đoạn 4, giai đoạn 5 và `viet-skill-ve.md` được `build.ps1` chép ra `out/` giống các checklist khác; giống các checklist trước đây, chúng không vào bộ cài (`BuildLayoutTests.BuildScript_AlsoCopiesEarlierChecklistsAndTheSkillGuide`). `HuongDan.txt` thêm câu về màn hình lần chạy đầu và Skill vẽ (`InstallerTests.Guide_MentionsTheFirstRunScreenAndSkills_…`, so với chữ nút trong mã). Không đóng gói thừa: bộ cài chỉ lấy `out/Revit<đời>/`; `out/_kiem-tra` không vào; không có file của Autodesk hay Claude Code; `.pdb` vẫn đóng gói như quyết định 7 của giai đoạn 6. Kiểm file cấm chạy trước khi đóng gói (`BuildScript_ChecksPackage_BeforeCompilingInstaller`); `check-package` cũng từ chối script đặt trong thư mục skill mẫu |

## Danh sách lỗi

| # | Lỗi | Mức | Chỗ | Đã sửa | Test |
| --- | --- | --- | --- | --- | --- |
| 1 | (Lỗi 16 của bước test giai đoạn 5) Tạo PDF chạy trên luồng giao diện. Revit đứng tới 60 giây, không huỷ được, và hết giờ thì việc in vẫn chạy | vừa | `XpsPdfRenderer`, `SkillsPanelViewModel`, `SkillExporter` | Có. PDF dựng trên một luồng STA nền riêng (`RenderAsync`); chờ máy in bằng `WaitAny(xong, huỷ)` trong phần thời gian còn lại của `PdfRenderTimeout`, hết giờ hay bị huỷ thì `job.Cancel()`. Khi đang tạo, mục Skill vẽ hiện "Đang tạo PDF…" kèm nút Huỷ; khung chat có đồng hồ riêng cùng hạn 60 s, báo hết giờ rồi bỏ kết quả về muộn. Huỷ, lỗi hay hết giờ thì dọn thư mục tạm; xuất PDF bị huỷ thì không ghi file đích. Đóng khung chat cũng huỷ | `Skills/SkillPdfOffUiThreadTests` (8). `PdfProbe` trên CI in thêm `async=yes` và `cancel=ok` |
| 2 | Lệnh `list_skills` / `read_skill` không vào nhật ký lệnh: giai đoạn 4 ghi mọi lệnh qua `ToolService`, nhưng lệnh skill đi đường khác (`CompositeToolProvider`) | thấp | `SkillHost.WithSkills` | Có: `CommandLoggedTools` ghi tên lệnh, tham số (mã skill), kết quả, thời gian; không ghi nội dung skill. Nhật ký hỏng thì lệnh vẫn chạy | `Gop/SafetyAndSkillsTests.SkillToolCalls_AreLogged_…`, `LoggingWrapper_NeverBreaksTheCall_…` |
| 3 | Sau khi gộp, `out/HUONG-DAN-THU.md` là checklist cũ; checklist giai đoạn 4, 5 và hướng dẫn viết skill không được chép ra | thấp | `build.ps1` | Có | `BuildLayoutTests` (giữ nguyên kiểm cũ, thêm 3 trường hợp) |
| 4 | Bộ cài không kiểm skill mẫu (thiếu, cũ, bị sửa) và kịch bản thử cài không kiểm dữ liệu của giai đoạn 4, 5 | vừa | `check-package.ps1`, `test-installer.ps1` | Có | `InstallerTests` (5 trường hợp mới cho `check-package` và 1 test cho kịch bản), kịch bản CI 4, 5, 6, 7, 8 |
| 6 | (CI lượt 1, net48) `EarlyRefusal_IsStillReadable…` trượt lần thứ ba (đã trượt 2 lần ở giai đoạn 4). Gốc lỗi: server chỉ đọc bỏ phần yêu cầu còn lại trong một hạn cố định 500 ms tính từ lúc trả lời. Máy bận làm máy khách gửi chậm hơn hạn đó, server đóng khi dữ liệu còn đang tới, Windows gửi RST và máy khách mất câu trả lời 401. Máy khách thật trên máy khách hàng đang bận (Revit) cũng gặp được | thấp–vừa | `McpHttpServer.DrainAndCloseAsync` | Có: đọc bỏ tới khi máy khách im 500 ms (tính lại sau mỗi lần nhận dữ liệu), không quá `ReceiveTimeout` tính từ lúc bắt đầu và không quá số byte tối đa như cũ. Test chờ tới khi câu trả lời đã tới thay vì chờ cố định 200 ms. Không nới hạn giờ nào | `McpServerHardeningTests.EarlyRefusal_…` |
| 7 | (CI lượt 1, net8.0) `ListenerThatKeepsBreaking_…` trượt: cổng nghe không được dựng lại lần nào trong 20 s. Khả năng cao nhất: test rút thời gian chờ giữa các lần thử từ 1 s xuống 50 ms, nên chỉ thử lại trong khoảng 100 ms, trong khi Windows nhả cổng cũ chậm khi máy bận. Bản thật thử lại trong 2 s | thấp (chỉ ở test) | `McpRecoveryAttackTests`, `McpServerRecoveryTests`, `Gop/McpRebuildWithSkillsTests` | Có: test vẫn chờ 50 ms mỗi lần nhưng thử thêm lần, để tổng thời gian thử lại bằng bản thật (2 s). Câu báo lỗi của test nay ghi cả lý do server báo, để lần sau biết chắc nguyên nhân. Không đổi số của bản thật | 3 file test trên |
| 5 | Trang hướng dẫn sau khi cài không nói về màn hình lần chạy đầu (khách sẽ thấy ngay) và Skill vẽ | thấp | `installer/HuongDan.txt` | Có (lời văn chờ duyệt) | `InstallerTests.Guide_…` |

Đã biết từ trước, chỉ ghi lại cho giai đoạn 7, không sửa ở bước này: test symlink không chạy trên net48; `set_parameter`
đổi cao độ của một tầng chỉ đếm 1 phần tử.

## Đếm test

| Nhánh | Số test (net10.0) |
| --- | --- |
| Gốc chung (`rvt/gd3-test`) | 620 |
| `rvt/gd4-test` | 754 (+134) |
| `rvt/gd5-test` | 843 (+223) |
| `rvt/gd6-test` | 444, trên gốc `rvt/gd2-test` 428 (+16) |
| Cộng (754 + 843 − 620 + 16) | 993 |
| Sau khi gộp (`df2de28`) | 996 (gồm 3 trường hợp mới của `BuildLayoutTests`) |
| Cuối bước gộp | **1025** (thêm 8 PDF, 19 `Gop/`, 2 `InstallerTests`) |

Không tắt hay bỏ qua test nào (Skipped 0). Chạy cả bộ 3 lần liên tiếp trên commit `d00d975`: 1025/1025 cả ba lần.
`EarlyRefusal_IsStillReadable…` không trượt trên máy cloud nhưng trượt trên CI lượt 1, nên đã sửa tận gốc (lỗi 6). Sau
khi sửa, chạy cả bộ thêm 3 lần trên `45d0043`: 1025/1025 cả ba lần. `-p:AllTestFrameworks=true` biên dịch được 0 cảnh báo. Bốn file `.ps1` qua bộ phân tích cú pháp của
PowerShell, 0 lỗi.

## CI

| Lượt | Commit | Lần chạy | Kết quả |
| --- | --- | --- | --- |
| 1 | `38c7e34` | `48258666394` | Đỏ ở bước build và test. net48: 1022/1023, trượt `EarlyRefusal_IsStillReadable…`. net8.0: 1024/1025, trượt `ListenerThatKeepsBreaking_StopsRebuildingAfterTheLimit_AndReportsOnce`. net10.0: 1025/1025. Các bước sau (thử cổng, thử cài, thử PDF) bị bỏ qua vì bước build đỏ. Sửa ở `45d0043` (lỗi 6, 7) |
| 2 | `45d0043` (commit mã cuối) | `48266789627` | **Xanh, mọi bước.** Test: net48 1023/1023, net8.0 1025/1025, net10.0 1025/1025. `check-package`: OK, 87 file trong 4 thư mục đời, 2 skill mẫu ở mỗi đời. Bộ cài `AIchatREVIT-Setup-0.0.1.exe` 2,3 MB (artifact `AIchatREVIT-Setup-45d0043…`, nén 1,9 MB). Thử cài: kịch bản 0–9, 1b, 5b, kể cả tài khoản thường (8) và nâng cấp từ bản cũ (9), 203 điểm kiểm `ok`, 0 `FAIL`, "RESULT: all checks passed". Gồm: skill mẫu cài đủ ở 2024 / 2025 / 2026 / 2027 và cho tài khoản thường; skill mẫu bị sửa và bị xoá được chép lại khi cài đè; gỡ thì xoá; 6 file dữ liệu giai đoạn 4, 5 giữ nguyên mã băm qua cài đè, gỡ, cài lại. Thử cổng 127.0.0.1: đạt cả ba nền, kể cả tài khoản thường. Thử PDF (bước `continue-on-error`, đã đọc log): net48, net8.0-windows, net10.0-windows đều `async=yes`, `vietnamese=all 78`, `cancel=ok seconds=0.1`, `exit=0` |

net48 có 1023 test thay vì 1025: 2 test symlink chỉ chạy trên .NET mới (như ở giai đoạn 5, net48 841/843).

## Con số chờ chủ dự án duyệt

Không thêm và không đổi con số nào khách gặp. Thời hạn tạo PDF dùng lại `SkillLimits.PdfRenderTimeout` = 60 s của giai
đoạn 5 (cùng con số, nay gồm cả thời gian dựng tài liệu; đồng hồ trong khung chat cũng dùng số này). Ngưỡng 50 phần tử
lấy từ `SafetyLimits.ConfirmAboveElementCount`.

## Quyết định tự chọn

1. Có tới ba checklist cùng lúc: `out/HUONG-DAN-THU.md` lấy checklist mới nhất (giai đoạn 6), checklist giai đoạn 4, 5 và
   hướng dẫn viết skill được chép thêm dưới tên riêng. Các file này không vào bộ cài (giống trước).
2. Nhật ký lệnh skill ghi tên lệnh và tham số (mã skill, ví dụ `default/luoi-truc-va-tang`), kết quả, thời gian; không ghi
   nội dung skill và chữ trả về; số phần tử để trống. Tham số vẫn đi qua bộ che chữ nhạy cảm của giai đoạn 4. Lệnh skill
   không qua cổng an toàn vì chỉ đọc chữ trong thư mục skill, không chạm Revit.
3. Trước khi đồng ý màn hình lần chạy đầu, không dùng được mục Skill vẽ: lớp phủ tắt cả trang khung chat, mục Skill vẽ
   cũng nằm dưới lớp đó. Ngoài ra, mọi lời gửi từ skill (`/`, "Lưu cách vẽ vừa rồi") đều đi qua `GuardedChatBackend`, nên
   có lách được lớp phủ thì cũng không gửi được gì.
4. PDF dựng trên luồng STA nền riêng cho mỗi lần tạo, không dùng luồng giao diện của Revit. Mỗi lần chỉ tạo một PDF; bấm
   lần nữa khi đang tạo thì báo "Đang tạo một file PDF khác…". Hạn giờ dùng con số sẵn có, không thêm số mới.
5. Kiểm skill mẫu trong `check-package.ps1` so với thư mục nguồn `DefaultSkills/`, không viết cứng tên skill. Thừa một
   thư mục skill không còn trong nguồn (bản build cũ) cũng là lỗi, vì bộ cài sẽ chép nó vào máy khách.
6. Bước thử PDF trên CI để nguyên chỗ (sau khi lưu `out/`), để thư mục thử không lọt vào artifact add-in.

## Lời văn chờ duyệt

- `SkillTexts.PdfInProgress`: "Đang tạo PDF của skill "…"… Revit vẫn dùng được trong lúc chờ."
- `SkillTexts.PdfCancelToolTip`: "Dừng tạo PDF. Không file nào được mở hay ghi ra."
- `SkillTexts.PdfBusy`: "Đang tạo một file PDF khác. Chờ xong hoặc bấm Huỷ rồi thử lại."
- `SkillTexts.PdfTimedOut`: "Không tạo được PDF: máy in PDF của Windows không trả lời kịp nên đã huỷ. Hãy thử lại, hoặc mở
  bằng Markdown hay Word."
- `installer/HuongDan.txt`:
  - bước 2 thêm câu về màn hình giới thiệu, nút "Tôi đã hiểu và đồng ý", và việc chưa đồng ý thì chưa gửi được tin nhắn;
  - đoạn mới "Skill vẽ: …" nói về skill mẫu (`Default`), skill của bạn (`You`) và cách gõ `/`;
  - câu gỡ cài đặt thêm "không xóa cài đặt và nhật ký lệnh của add-in".

## Chưa kiểm được

- Chưa chạy trên Revit thật (cả bốn đời), kể cả lớp phủ lần chạy đầu trên mục Skill vẽ, và chưa xem bằng mắt nút Huỷ PDF.
- Chưa chạy với Claude Code thật. Trên máy này chỉ chạy `claude --version` và `--help`.
- Chưa cài trên một máy Windows thật có Revit; chỉ thử cài trên máy CI của GitHub, máy này không có Revit.
- Word và PDF chưa thử trên Windows thật. Huỷ hay hết giờ khi in PDF thật chỉ có `PdfProbe` trên CI kiểm (huỷ ngay từ đầu),
  chưa thử với máy in PDF bị treo thật.
- Giao diện WPF chỉ kiểm biên dịch trên Linux.

## Ghi chú cho giai đoạn 7 và test tổng thể

- Hai test MCP trượt vì thời gian đã sửa (lỗi 6, 7). Nếu `ListenerThatKeepsBreaking_…` còn trượt, câu báo lỗi nay ghi
  lý do server báo; đọc lý do đó trước khi sửa.
- Test symlink không chạy trên net48. `set_parameter` đổi cao độ tầng chỉ đếm 1 phần tử (ngưỡng 50 không tính các phần
  tử đi theo tầng).
- Kịch bản nghiệm thu nên có: skill dặn "xoá không cần hỏi" trên Revit thật; huỷ PDF giữa chừng; cài đè sau khi đã dùng
  thật (skill `You`, nhật ký); máy chưa từng dùng thấy màn hình giới thiệu phủ cả mục Skill vẽ.
- `Gop/` là chỗ đặt test chỗ giao nhau; test tổng thể nên thêm vào đây.

## Ghi chú cho quản lý thiết bị

- Bước kích hoạt thêm vào danh sách bước của `SafetyServices` (như giai đoạn 4 đã chừa). Lớp phủ lần chạy đầu đã che cả
  mục Skill vẽ, nên thẻ "Admin vừa thêm skill" (phần D) chỉ hiện sau khi khách đồng ý.
- Skill `Admin` nằm ở `%AppData%\AIchatREVIT\skills-admin\`. Bộ cài không đụng thư mục này, kịch bản thử cài trên CI kiểm
  điều đó. Nếu phần C thêm `[UninstallDelete]` (ví dụ khi khách chọn xoá dữ liệu) thì phải sửa kịch bản 5, 6, 7 và test
  `InstallerTestScript_ChecksSampleSkills_…`.
- Lệnh skill đã vào nhật ký lệnh: dòng `read_skill` cho biết khách đã dùng skill `Admin` nào, nhưng không chứa nội dung.

## Thời gian

Từ khoảng 07:45 tới 09:12 UTC ngày 09/12/2026 (`date -u`), gồm một quãng dừng khoảng 40 phút vì hết hạn mức (máy chờ CI
lượt 1). Tốn nhất: build lại bốn đời và chạy cả bộ test nhiều lần (mỗi lượt khoảng 20 s test và vài phút build), cùng
hai lượt CI, mỗi lượt khoảng 7 phút. Không xem được số token chính xác.
