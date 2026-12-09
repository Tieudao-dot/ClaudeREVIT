# Bàn giao — bước gộp G3 (đợt nâng cấp 1, lượt 3, làn khung chat)

*09/12/2026. Nhánh `rvt/nc-gop-3`, tách từ `origin/rvt/qltb-skill-admin-test` (`767e21f`, cuối bước 17c). Làm theo
`docs/nang-cap/ke-hoach.md` mục 3.3 bước 2, mục 5 và đoạn "Gộp G3" cuối phần lượt 3. Chỉ gộp, test chỗ giao nhau và sửa file
dùng chung; không thêm tính năng, không sửa lệnh Revit, `src/AIchatREVIT.Device/`, `server/`. **Chưa chạy trên Revit thật.***

## Đã gộp

| Thứ tự | Nhánh | Tip | Kết quả gộp | Commit gộp |
| --- | --- | --- | --- | --- |
| 1 | `origin/rvt/quy-tac-lam-viec` | `a1f86d1` | tự gộp (chỉ `CLAUDE.md`, mục "bộ cài thử gửi vào thread bộ cài") | `285d356` |
| 2 | `origin/rvt/nc7-lich-su` | `c9bc916` | tự gộp | `b3f310d` |
| 3 | `origin/rvt/nc8-goi-y-lam-lai-bang` | `1cb49cf` | một chỗ chồng (`ChatPaneHost.cs`), gỡ tay | `a0ef404` |
| 4 | `origin/rvt/nc9-ky-so` | `ed9719f` | tự gộp (N9 không chạm file của N7, N8) | `157992a` |

## Chỗ chồng đã gỡ

- **`src/AIchatREVIT.Addin/ChatPaneHost.cs`, hàm `Register`:** N7 thêm `HistoryHost.Start(application)`, N8 thêm
  `PromptHost.Register(application)` cùng một chỗ (git báo chồng). Giữ cả hai; **lịch sử đăng ký trước**: cả hai nghe
  `ViewActivated`, Revit gọi handler theo thứ tự đăng ký, nên khi đổi view khung chat đổi sang cuộc trò chuyện của file đó
  rồi phần gợi ý mới đọc tình trạng mô hình. Ghi chú trong mã.
- **`ChatPaneHost.cs`, lúc dựng khung chat:** git tự gộp; thứ tự là `AttachDevice` → `PromptHost.Attach` (N8) →
  `HistoryHost.Attach` (N7) → `new ChatPane` → `FirstRunPanel.Attach`. Thứ tự gắn gợi ý / lịch sử không đổi kết quả (phần
  gợi ý nghe `Messages.CollectionChanged`, lịch sử nạp lại bằng `Clear` + `Add` nên phần gợi ý thấy đủ), test tĩnh mới giữ thứ
  tự này.
- **Dòng `partial`** của `ChatViewModel` / `ChatTexts`: hai nhánh đổi giống hệt, git lấy một bản.
- **Dòng khởi tạo trong `ChatViewModel.cs`:** chỉ N8 thêm `InitGoiY();` (N7 không thêm dòng nào ở hàm dựng: lịch sử gắn
  qua `AttachHistory`). Không chồng.
- **`ChatPane.xaml`:** N7 `<views:HistoryBar …/>` ở thanh trên cùng, N8 `<views:PromptBar …/>` trên ô nhập: khác chỗ, git tự
  gộp; giữ cả hai.
- **`docs/nang-cap/ke-hoach.md`:** hai nhánh thêm cùng nội dung; bản sau gộp giống hệt bản của từng nhánh.
- **`PrivacyVersion`:** chỉ N7 tăng (1 → 2). N8, N9 không sửa `FirstRunTexts.cs` hay `FirstRunTests.cs` (đã so với `767e21f`);
  dấu vân tay `B35F8C95447E6C23` của N7 đúng với lời văn sau gộp (`FirstRunTests` xanh).

## Lỗi tìm được khi gộp và đã sửa

1. **`ChatHistoryControllerTests.SaveFailure_IsReportedOnce_AndTheChatKeepsWorking` đỏ sau khi gộp N8** (file của N7): lịch sử
   ghi đĩa qua `IUiDispatcher.Post` trong handler `Messages.CollectionChanged`; test dùng `InlineUiDispatcher` (chạy ngay), nên
   câu báo "không lưu được" được thêm vào danh sách tin ngay trong sự kiện đó. Trước khi gộp danh sách chỉ có một nơi nghe
   (lịch sử) nên `ObservableCollection` cho phép; N8 thêm nơi nghe thứ hai (`OnMessagesChangedGoiY`) nên nó ném "Cannot
   change ObservableCollection during a CollectionChanged event". **Add-in thật không bị:** chỉ dùng `WpfUiDispatcher`
   (`Dispatcher.BeginInvoke`, luôn chạy sau sự kiện); `InlineUiDispatcher` không được dùng trong mã sản phẩm. Sửa trong test:
   dùng `QueuedUiDispatcher` (như WPF) và bơm việc sau mỗi lượt; vẫn kiểm câu báo hiện đúng một lần và khung chat chạy tiếp.
   Không sửa được ở mã lịch sử (khoá chống sửa của `ObservableCollection` giữ suốt lúc phát sự kiện tới mọi nơi nghe), nên ghi
   quy tắc vào `CLAUDE.md` mục "Build và test".

## Test chỗ giao nhau mới (`tests/AIchatREVIT.Tests/Gop/NcGop3Tests.cs`)

Khung chat dựng như trong add-in: bên trả lời bọc `GuardedChatBackend`, gắn gợi ý (`AttachPromptTools`) rồi lịch sử
(`AttachHistory`), bên trả lời giả "nhớ phiên" như Claude Code.

- `TinCoBangDinhKem_LuuVaoLichSu_MoLaiRevit_HienDungTungKyTu_VaLamLaiDienDungCau`: đính kèm CSV 150 dòng (dấu chấm phẩy,
  phẩy thập phân, chữ có dấu, ô có `|`) → chèn → gửi; lịch sử trên đĩa giữ đúng từng ký tự tin của khách; mở lại (khung chat
  mới cùng thư mục dữ liệu) thì tin hiện lại đúng từng ký tự, gợi ý không hiện, "Làm lại câu trước" điền đúng câu đó kèm bảng,
  không gửi, không nhắc Ctrl+Z.
- `DoiFileQuaLai_LamLaiLayCauCuoiCuaDungFile_GoiYChiHienKhiFileTrong_KhongNhacCtrlZSai`: hai file xen kẽ; làm lại lấy câu cuối
  của đúng file; gợi ý chỉ hiện ở file chưa có gì; câu nhắc Ctrl+Z chỉ có ngay sau lượt trong cùng file, đổi file rồi quay
  lại thì không nhắc (bước hoàn tác của Revit không theo từng file).
- `ChuaDongYLoiVanBanMoi_LichSuVanHien_NhungLamLai_GoiY_BangDinhKem_DeuKhongGuiGi`: khách đã đồng ý bản lời văn cũ
  (`PrivacyVersion - 1`); lịch sử cũ vẫn hiện, nhưng "Làm lại câu trước", bấm gợi ý, đính kèm bảng rồi Gửi đều bị chặn bằng
  `MustAcceptFirst`, Claude Code không được gọi lần nào; đồng ý bản mới thì gửi được.
- `Static_ChatPane_HasBothBars_AndTheHostWiresBothParts_BeforeTheFirstRunScreen`: `ChatPane.xaml` có đúng một `HistoryBar`
  (trên) và một `PromptBar` (dưới); `InitGoiY();` gọi một lần; thứ tự đăng ký / gắn trong `ChatPaneHost.cs` như mục trên,
  màn hình lần chạy đầu phủ lên sau cùng.
- `Static_RealInstallTest_KeepsTheChatHistory_AndTheBuildCopiesTheRound3Checklists`: kịch bản thử cài thật kiểm `history\`,
  `settings\chat-history.json`, `settings\view-images.json`; `build.ps1` chép ba checklist lượt 3.

`UiHygieneTests` và `ThemeKeyCollisionTests` quét mọi XAML (cả `HistoryBar.xaml`, `PromptBar.xaml`): xanh.

## File dùng chung đã sửa

| File | Thay đổi |
| --- | --- |
| `build.ps1` | danh sách checklist thêm `docs/checklist-nc7.md`, `-nc8.md`, `-nc9.md` → `out/HUONG-DAN-THU-NC7.md`, `-NC8.md`, `-NC9.md` (đặt sau GD6, cùng kiểu lượt 1); chú thích |
| `tests/AIchatREVIT.Tests/BuildLayoutTests.cs` | ba dòng `InlineData` cho ba checklist |
| `tests/AIchatREVIT.InstallerTest/test-installer.ps1` | dữ liệu phải còn nguyên sau cài đè, gỡ, cài lại: thêm `history\<mã>.json`, `settings\chat-history.json` (N7), `settings\view-images.json` (N6, làn khác; installer không bao giờ đụng `settings\` nên kiểm sẵn) |
| `tests/AIchatREVIT.UiSnapshot/Program.cs`, `SampleData.cs` | ba cảnh mới: `09-goi-y-va-lich-su` (khung chat trống của một file: nút Lịch sử, gợi ý, nút Đính kèm bảng), `10-lam-lai-cau-truoc` (câu cũ điền lại kèm nhắc Ctrl+Z), `11-xem-truoc-bang` (khung xem trước bảng CSV). Bảng của nút "Lịch sử" là Popup nên không có trong ảnh. Từ 32 thành 44 ảnh |
| `README.md` | đoạn lượt 3, dòng `Chat.Core` trong khối cấu trúc, gạch "Build và test", bộ cài giữ lịch sử và câu "Chưa ký số; chỗ ký đã chuẩn bị", checklist lượt 3 |
| `docs/tong-quan.md` | ngày cập nhật, `Chat.Core` (History/, Tables/), bộ cài (giữ dữ liệu, chỗ ký số), tài liệu đợt nâng cấp, dòng tiến độ lượt 3 |
| `CLAUDE.md` | khối "Cấu trúc": `Chat.Core/History/`, `Chat.Core/Tables/`; mục "Build và test": một gạch lượt 3 (câu đề xuất của ba bàn giao, kèm quy tắc dispatcher ở lỗi 1) |
| `tests/AIchatREVIT.Tests/Chat/History/ChatHistoryControllerTests.cs` (file của N7) | lỗi 1 |

## Kết quả build và test (máy cloud Linux, .NET SDK 10.0.405)

- Build bốn đời Revit (`-p:RevitVersion=2024`…`2027`, `-p:EnableWindowsTargeting=true`): đạt, 0 cảnh báo.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): **1379/1379** (trước G3: N7 1312, N8 1315 trên CI; sau khi gộp,
  trước khi sửa: 1377/1378, đỏ ở lỗi 1).
- `-p:AllTestFrameworks=true`: biên dịch net48, net8.0, net10.0 đạt, 0 cảnh báo.
- `tests/AIchatREVIT.UiSnapshot` biên dịch đạt (chỉ CI Windows chạy).
- Máy chủ: `node --test "server/apps-script/test/*.test.js"` **139/139**.
- `pwsh` kiểm cú pháp `build.ps1`, `test-installer.ps1`: 0 lỗi.

## CI

Lần chạy `48408620109` trên commit mã `f2acd4e`, job "Build và test (Windows)" (`148677730516`): **xanh** ngay lượt đầu, không
phải sửa theo CI (0/3 lượt). Đọc từ log bằng `gh api`:

- test: `Total tests: 1379`, `Passed: 1379` ở cả ba nền (net48, net8.0, net10.0);
- máy chủ Node: `# pass 139`, `# fail 0`;
- `RESULT: all checks passed.` (build bốn đời, kiểm file cấm, kiểm `out/`, đóng gói bộ cài);
- thử cài / cài đè / gỡ / cài lại: đạt; dòng mới `[5]`, `[6]`, `[7] kept / unchanged` cho `history\…json`,
  `settings\chat-history.json`, `settings\view-images.json` đều `ok`;
- thử PDF Skill vẽ: `exit 0` cả ba nền;
- ảnh giao diện: `UI snapshot exit=0 images=44` (32 cũ + 12 của ba cảnh mới);
- ký số: `NOT SIGNED (chua ky)` (không có secret); bước thử ký: `SIGNTEST … 41 files … password not in the log`, chứng thư
  thử đã xoá.

Không gặp chỗ treo ở net48 (nhóm test Skill vẽ / `Gd4AttackTests`).

## Con số chờ chủ dự án duyệt, lời văn chờ duyệt, quyết định tự chọn

G3 không thêm con số hay chữ khách thấy (ba cảnh ảnh giao diện chỉ dùng câu mẫu sẵn có và một bảng CSV mẫu). Xem bảng của
từng đợt:

- N7 `docs/ban-giao/nc7.md`: "Con số chờ chủ dự án duyệt" (số 32–36 của kế hoạch, `HistoryLimits.cs`), "Lời văn chờ duyệt"
  (`ChatTexts.LichSu.cs`, hai đoạn mới của màn hình lần chạy đầu), "Quyết định tự chọn".
- N8 `docs/ban-giao/nc8.md`: "Con số chờ chủ dự án duyệt" (số 37–41 và `MaxTableMarkdownChars`, `PromptLimits.cs`; số ví dụ
  trong câu gợi ý), "Lời văn chờ duyệt" (câu gợi ý, chữ giao diện, thông báo, lỗi), "Quyết định tự chọn" (11 điểm).
- N9 `docs/ban-giao/nc9.md`: không có số hay chữ khách thấy; "Quyết định tự chọn" (7 điểm).

Quyết định tự chọn của G3:

| # | Quyết định | Lý do | Đổi lại |
| --- | --- | --- | --- |
| 1 | `HistoryHost.Start` đăng ký trước `PromptHost.Register` | Đổi cuộc trò chuyện trước, rồi đọc mô hình của file | Đổi hai dòng |
| 2 | Sửa test lỗi 1 bằng `QueuedUiDispatcher`, không đổi mã lịch sử | Add-in thật luôn chạy việc sau sự kiện; không có cách sửa ở mã lịch sử mà vẫn dùng được dispatcher chạy ngay | — |
| 3 | Checklist lượt 3 chép vào `out/` dạng `HUONG-DAN-THU-NC<N>.md`, đặt sau GD6 trong danh sách | Cùng kiểu bước gộp lượt 1 (`rvt/nc-gop-1`), khép K3 / N10 gộp dòng đó dễ | — |
| 4 | Kiểm sẵn `settings\view-images.json` (N6, làn khác) trong kịch bản thử cài | Giao việc ghi "nếu có"; bộ cài không đụng `settings\`, kiểm sẵn thì khi gộp hai làn khỏi phải nhớ | Bỏ một dòng |

## Ghi chú cho ba agent test N7, N8, N9 (tách từ commit cuối của G3)

- **Test N7:** lịch sử nay có nơi nghe thứ hai trên `Messages` (phần gợi ý N8): test mới nào cho lịch sử báo lỗi / thêm tin
  trong lúc ghi thì dùng `QueuedUiDispatcher` (lỗi 1). Đáng rà thêm: tin rất dài có bảng (tới `MaxTableMarkdownChars` =
  60 000 ký tự) nhiều lần liên tiếp và giới hạn 2 MB một file (bỏ tin cũ / cắt chữ `[…]`): sau khi cắt, "Làm lại câu trước"
  sẽ điền bản đã cắt; xem có cần báo khách không. Đổi file trong lúc đang có bảng chờ chèn (khung xem trước của N8 không bị
  xoá khi đổi file) — hành vi hiện tại: bảng vẫn chờ, ô nhập giữ nguyên chữ.
- **Test N8:** "Làm lại câu trước" sau khi nạp lịch sử dựa vào thứ tự `Clear` → `Add` của `ChatHistoryController`; tin của
  phần lịch sử (dòng "đã khôi phục…") là tin hệ thống nên không tính là "có câu của khách". `PromptHost` nghe `ViewActivated`
  sau `HistoryHost` (thứ tự đăng ký). Bước đếm Ctrl+Z đếm chung mọi tài liệu của phiên Revit; khung chat chỉ nhắc ngay sau
  lượt trong cùng cuộc trò chuyện.
- **Test N9:** G3 không đổi `ci.yml`, `sign.ps1`, `AIchatREVIT.iss`; chỉ thêm checklist vào `build.ps1` (danh sách sau bước
  kiểm `out/`, trước bước 4b ký số).
- Cả ba: ảnh giao diện có thêm ba cảnh (`09`–`11`); đọc dòng `UI snapshot exit=… images=…` trong log CI (44 ảnh khi đủ).

## Phần chưa kiểm được

- **Chưa chạy trên Revit thật:** sự kiện `ViewActivated` / `DocumentChanged` của hai phần cùng lúc, thanh "Lịch sử" và
  thanh gợi ý trên WPF thật, dán từ Excel thật, hộp chọn file. Máy Linux chỉ kiểm biên dịch WPF; ảnh giao diện chỉ CI vẽ.
  Checklist: `docs/checklist-nc7.md`, `-nc8.md`, `-nc9.md`.
- Test chạy thật trên net10.0; net48 và net8.0 chỉ kiểm biên dịch trên máy này (CI Windows chạy đủ ba nền).
- Chưa ký bằng chứng thư thật (N9).

## Tiến độ

| Bước | Commit | Kết quả |
| --- | --- | --- |
| Gộp quy tắc, N7, N8, N9 | `285d356`, `b3f310d`, `a0ef404`, `157992a` | một chỗ chồng, đã gỡ |
| Test giao nhau, file dùng chung, sửa lỗi 1, ảnh giao diện, tài liệu | `f2acd4e` | xem "Kết quả build và test" |
| Kết quả CI vào bàn giao | (commit này) | xem "CI" |
