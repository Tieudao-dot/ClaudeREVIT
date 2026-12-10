# Bàn giao — đợt N7: lịch sử trò chuyện theo từng file dự án

*09/12/2026. Nhánh `rvt/nc7-lich-su`, tách từ `origin/rvt/qltb-skill-admin-test` (`767e21f`); `origin/rvt/quy-tac-lam-viec`
(`290e327`) đã có sẵn trong lịch sử (gộp báo "Already up to date"); kế hoạch `docs/nang-cap/ke-hoach.md` lấy từ
`origin/rvt/nang-cap-ke-hoach` (commit `9f9ff8d`). Làm theo mục "N7" của kế hoạch nâng cấp. **Chưa chạy trên Revit thật.***

## Tiến độ

| Bước | Commit | Kết quả |
| --- | --- | --- |
| Lấy kế hoạch nâng cấp | `9f9ff8d` | — |
| Mã + test (Chat.Core/History, thanh "Lịch sử", HistoryHost, nối lại phiên, lời văn lần chạy đầu) | `e364ef5` | .NET 1312/1312 (net10.0; trước khi sửa 1259/1259); build bốn đời Revit đạt, 0 cảnh báo; `AllTestFrameworks` biên dịch đạt |
| Checklist, bàn giao này | `da4568d` | — |
| Kết quả CI | `da4568d` | xanh ngay lượt đầu, lần chạy `48352565437` (xem mục "CI") |

## Đã làm

- **Hai lớp "nhớ"** (kế hoạch mục N7):
  1. *Lịch sử hiện trong khung chat*: `src/AIchatREVIT.Chat.Core/History/` lưu câu của người dùng, câu trả lời và thông báo
     vào `%LocalAppData%\AIchatREVIT\history\<mã>.json`. `<mã>` là 32 chữ số hex băm từ danh tính file dự án
     (`ProjectIdentity.HistoryCode`), nên tên file lịch sử không lộ tên file dự án; nội dung file cũng không ghi đường dẫn
     hay tên file (chỉ mã tạo file `CreationGUID`, mã phiên, thời điểm, các tin).
  2. *Claude nhớ tiếp*: lưu kèm mã phiên Claude Code và "mã nối lại" (`ClaudeCodeBackend.ResumeCode`: bản add-in + tên file
     quy tắc gửi Claude, vốn mang mã băm nội dung, + tên MCP server). Mở lại file: mã nối lại khớp và phiên chưa quá
     `HistoryKeepDays` thì `ClaudeCodeBackend.RestoreConversation(mã phiên)` → lượt sau chạy `--resume <mã>`; không khớp thì
     Claude bắt đầu phiên mới, lịch sử vẫn hiện, khung chat báo một dòng. Claude Code báo mất phiên thì dùng đường
     `SessionLost` đã có.
- **Danh tính file (Đ2 phương án a):** cloud → mã mô hình; workshared → đường dẫn file trung tâm (mọi bản local dùng chung);
  file thường → đường dẫn; chưa lưu → chỉ giữ trong bộ nhớ. `CreationGUID` khác thì coi là file khác, bắt đầu lịch sử mới.
  Đường dẫn chuẩn hoá (chữ hoa, `\`, bỏ `\` cuối). Đọc danh tính gom ở `RevitUiCompat.ReadDocumentFacts` (mỗi trường một
  `try`; lỗi thì lùi về bước sau).
- **Theo file đang mở:** `src/AIchatREVIT.Addin/HistoryHost.cs` nghe `ViewActivated`, `DocumentClosing`, `DocumentSaved`,
  `DocumentSavedAs`, `ApplicationClosing`. Đổi view sang file khác thì khung chat đổi cuộc trò chuyện; đang có lượt chạy thì
  báo một dòng và đổi sau khi lượt xong. Lưu lần đầu / Save As: lịch sử đi theo file mới. Đóng file: ghi rồi bỏ khỏi bộ
  nhớ (đang chạy thì đợi lượt xong). Đóng Revit: ghi hết rồi gỡ đăng ký sự kiện. Mọi handler bọc `try/catch`, không ném ra
  Revit.
- **Giới hạn:** `HistoryLimits.cs` (một chỗ): 200 tin mỗi file (bỏ tin cũ nhất), 2 MB mỗi file (bỏ tin cũ, một tin quá to
  thì cắt chữ thêm `[…]`), 100 file (bỏ file lâu không dùng nhất), xoá file không dùng quá 30 ngày (lúc mở khung chat và
  khi tạo file mới). File hỏng / quá cỡ / sai định dạng: bỏ qua, báo một dòng, lần lưu sau ghi đè.
- **Thanh "Lịch sử"** (`src/AIchatREVIT.Chat/Views/HistoryBar.xaml`): nút cạnh "Cuộc trò chuyện mới", mở bảng nhỏ (Popup,
  màu theo theme) có dòng trạng thái, "Tắt / Bật lưu lịch sử trò chuyện", "Xoá lịch sử của file này", "Xoá toàn bộ lịch
  sử" (hai mục xoá hỏi lại). Công tắc lưu ở `settings\chat-history.json`. "Cuộc trò chuyện mới" xoá lịch sử của file đó.
- **Riêng tư:** không mã hoá (Đ1 a); tin hệ thống (lỗi, thông báo) lưu qua `SensitiveText.Redact`; không lưu lời chào, tin
  đang hiện dở, thông báo riêng của lịch sử. Ghi file tạm rồi `File.Replace`/`File.Move`; không đọc / ghi qua symlink /
  junction (`ChatHistoryStore.PassesThroughLink`, cách của `SkillFileStore`; cả file cài đặt). Băm bằng FNV-1a 2 × 64 bit.
- **Lần chạy đầu:** `FirstRunTexts.PrivacyVersion` 1 → 2 (một lần cho cả hai câu: lịch sử lưu trên máy; ảnh chụp view của N6
  chỉ gửi tới Anthropic khi khách cho phép); dấu vân tay mới `B35F8C95447E6C23` trong `FirstRunTests`.
- **Test:** `tests/AIchatREVIT.Tests/Chat/History/` (danh tính bốn kiểu file, mã băm, ghi / đọc, cắt theo số tin và dung lượng,
  quá hạn, dọn file, file hỏng, file khác cùng đường dẫn, junction, hai file tách nhau, đóng / mở lại có nối phiên, không nối
  khi add-in đổi bản hoặc phiên cũ, xoá, tắt, file chưa lưu, Save As, đổi file khi đang trả lời, che chữ nhạy cảm, lỗi ghi
  báo một lần); `Agent/ClaudeCodeBackendResumeTests.cs` (nối lại đúng mã, mã nối lại đổi khi quy tắc / tên server đổi, lượt
  cũ xong muộn không ghi đè); nghiệm thu `NghiemThu/Nc7Tests.cs` (Claude giả chạy thành tiến trình: đóng rồi mở lại rig thấy
  lịch sử và lượt sau chạy `--resume` đúng mã; hai file xen kẽ không lẫn lịch sử, mỗi file nối lại đúng phiên).

## Con số chờ chủ dự án duyệt

Dùng cột "Đề xuất" của kế hoạch (mục 6), tất cả ở `src/AIchatREVIT.Chat.Core/History/HistoryLimits.cs`.

| Số | Giá trị | Tên trong mã | Khách thấy gì |
| --- | --- | --- | --- |
| 32 | 200 tin | `HistoryMaxMessages` | Mỗi file dự án giữ 200 tin gần nhất |
| 33 | 30 ngày | `HistoryKeepDays` | Lịch sử không dùng quá 30 ngày tự xoá; phiên Claude cũ hơn 30 ngày không nối lại |
| 34 | 2 MB | `HistoryMaxFileBytes` | Lịch sử một file dự án tối đa 2 MB |
| 35 | 100 | `HistoryMaxProjects` | Lịch sử tối đa 100 file dự án (bỏ file lâu không dùng) |
| 36 | Bật | `HistoryEnabledByDefault` | Lịch sử lưu mặc định, tắt được |

Số kỹ thuật (khách không thấy): đọc tối đa 2 × 2 MB một file, file cài đặt tối đa 4096 ký tự, ghi thử lại 3 lần cách 50 ms
(`HistoryLimits`, internal); file `.tmp` sót lại cũ hơn 1 ngày thì dọn.

## Lời văn chờ duyệt

- Toàn bộ `src/AIchatREVIT.Chat.Core/ChatTexts.LichSu.cs`: tên nút "Lịch sử", ba mục menu và chú thích, hai hộp hỏi xoá (nút
  "Xoá"), dòng trạng thái (đang lưu / đang tắt / chưa mở file / file chưa lưu), các dòng báo (đã khôi phục lịch sử, đang theo
  file …, Claude không nhớ vì add-in vừa cập nhật / vì đã lâu, lịch sử hỏng, không lưu được, sẽ chuyển file khi trả lời
  xong, đã tắt / bật / xoá toàn bộ, không xoá hết được).
- Hai đoạn mới trong `FirstRunTexts.PrivacyParagraphs` (sau đoạn nói về nhật ký): lịch sử lưu trên máy, không gửi đi, không
  mã hoá, tắt / xoá ở menu "Lịch sử"; ảnh chụp view chỉ gửi tới Anthropic khi bạn cho phép.

## Quyết định tự chọn

- **Băm bằng FNV-1a (hai lần 64 bit, tiền tố khác nhau → 32 hex)**, không dùng SHA của .NET: máy bật chế độ FIPS có thể từ
  chối lớp SHA; cùng cách `ClaudeWorkspace.ContentCode`. Mã chỉ để đặt tên file, không phải bảo mật.
- **Lịch sử nói thẳng với `ClaudeCodeBackend`** qua `IChatSessionMemory` (khung chat gọi bên trả lời qua `GuardedChatBackend`,
  không thấy mã phiên).
- **`ChatViewModel.cs` chỉ đổi khai báo `partial`**: phần lịch sử nhận biết lượt xong và tin thay đổi qua `PropertyChanged`
  / `CollectionChanged`; "Cuộc trò chuyện mới" xoá file vì không còn tin để lưu. Việc sau lượt chạy qua `IUiDispatcher.Post`
  (sau khi khung chat thêm tin "đã dừng" / tin lỗi).
- **Thời hạn 30 ngày tính từ lần ghi cuối** (`ChatHistoryStore.Save` đóng dấu `lastOpened`; mở file cũng ghi lại), không
  tính từ lần tạo.
- **Khi tắt lưu:** không đọc, không ghi đĩa, nhưng trong phiên Revit vẫn tách cuộc trò chuyện của từng file đang mở.
- **Bảng "Lịch sử" dùng Popup có theme**, không dùng ContextMenu (ContextMenu của WPF không theo màu Revit).
- **Dòng "Khung chat đang theo file …"** khi đổi sang file chưa có cuộc trò chuyện, để khách biết vì sao khung chat trống.
- **Hai bản local của cùng file trung tâm mở cùng lúc** (hoặc hai cửa sổ Revit cùng một file): bản ghi sau thắng.
- **`ChatPaneHost.cs` chạm hai dòng** (kế hoạch ghi một): một dòng `HistoryHost.Start` trong `Register` (sự kiện phải đăng ký
  lúc Revit khởi động, trước khi khung chat được tạo) và một dòng `HistoryHost.Attach` lúc tạo khung chat.
- **Test nối lại phiên đặt ở file mới** `ClaudeCodeBackendResumeTests.cs`, không sửa `ClaudeCodeBackendTests.cs`, để bước gộp
  ít chồng.
- **`FirstRunTests.FileStore_RoundTrips…`** đổi chỗ kiểm `"version":1` thành theo `FirstRunTexts.PrivacyVersion` (test cũ viết
  cứng số bản).
- Không thêm cảnh HistoryBar vào `tests/AIchatREVIT.UiSnapshot` (không thuộc file của N7).

## File chung đã chạm

| File | Chỗ chạm |
| --- | --- |
| `src/AIchatREVIT.Chat.Core/ViewModels/ChatViewModel.cs` | chỉ dòng khai báo: thêm `partial` (giống N8) |
| `src/AIchatREVIT.Chat.Core/ChatTexts.cs` | chỉ dòng khai báo: thêm `partial` (giống N8) |
| `src/AIchatREVIT.Chat/Views/ChatPane.xaml` | một dòng `<views:HistoryBar …/>` ngay sau nút "Cuộc trò chuyện mới" (thanh trên) |
| `src/AIchatREVIT.Addin/ChatPaneHost.cs` | hai dòng: `HistoryHost.Start(application)` sau `RegisterDockablePane`; `HistoryHost.Attach(…)` trước `new ChatPane(…)` |
| `src/AIchatREVIT.Addin/RevitUiCompat.cs` | thêm `DocumentKey`, `ReadDocumentFacts`, đoạn remarks nguồn API |
| `src/AIchatREVIT.Agent/ClaudeCode/ClaudeCodeBackend.cs` | thêm `ResumeCode`, `RestoreConversation`; `ResetConversation` gọi `RestoreConversation(null)` |
| `src/AIchatREVIT.Chat.Core/Safety/FirstRunTexts.cs` | `PrivacyVersion = 2`, hai đoạn mới |
| `tests/AIchatREVIT.Tests/Chat/FirstRunTests.cs` | dấu vân tay bản 2, kiểm số bản theo hằng |

Không sửa `README.md`, `docs/tong-quan.md`, `CLAUDE.md`, `docs/ban-giao/chuoi-cloud.md`, `src/AIchatREVIT.Device/`, `server/`.

## Nguồn đã đối chiếu

- `RevitAPI.xml` / `RevitAPIUI.xml` của gói `Nice3point.Revit.Api.*` 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0 (trong kho NuGet
  của máy build): `Document.IsModelInCloud`, `GetCloudModelPath`, `ModelPath.GetModelGUID`, `IsWorkshared`,
  `GetWorksharingCentralModelPath`, `ModelPathUtils.ConvertModelPathToUserVisiblePath`, `PathName`, `Title`, `CreationGUID`,
  `GetHashCode`; `UIControlledApplication.ViewActivated`, `ApplicationClosing`; `ControlledApplication.DocumentClosing`,
  `DocumentSaved`, `DocumentSavedAs`; `ViewActivatedEventArgs.CurrentActiveView`; `RevitAPIEventStatus`. Có ở cả bốn đời, cùng
  chữ ký: không cần `#if`.
- Cờ `--resume` đã có trong `ClaudeCommandLine.ForTurn` (giai đoạn 2); N7 không đổi dòng lệnh, không chạy `claude` thật.

## Việc cho bước gộp G3

- `README.md`, `docs/tong-quan.md`: thêm mục lịch sử trò chuyện (nơi lưu `%LocalAppData%\AIchatREVIT\history\`, menu "Lịch
  sử", màn hình lần chạy đầu hỏi lại một lần).
- `CLAUDE.md`: khối "Cấu trúc" ghi `src/AIchatREVIT.Chat.Core/History/`; mục "Build và test" đề xuất thêm dòng: *"Lịch sử trò
  chuyện (đợt N7, `docs/ban-giao/nc7.md`): mã ở `src/AIchatREVIT.Chat.Core/History/` (con số ở `HistoryLimits.cs`, chữ ở
  `ChatTexts.LichSu.cs`), nối vào add-in ở `src/AIchatREVIT.Addin/HistoryHost.cs`, danh tính file ở `RevitUiCompat.cs`. File
  `history\<mã băm>.json` không chứa đường dẫn / tên file dự án; không đọc / ghi qua junction. Nối lại phiên Claude chỉ khi
  `ClaudeCodeBackend.ResumeCode` khớp. Test ở `tests/AIchatREVIT.Tests/Chat/History/` và `NghiemThu/Nc7Tests.cs`."*
- `tests/AIchatREVIT.InstallerTest/test-installer.ps1`: kiểm gỡ cài đặt không xoá `history\` và `settings\chat-history.json`
  (kế hoạch: gỡ cài đặt giữ lịch sử).
- `build.ps1`: nếu muốn, chép `docs/checklist-nc7.md` thành `out/HUONG-DAN-THU-NC7.md`.
- Gộp với N8: dòng `partial` của `ChatViewModel.cs` / `ChatTexts.cs` giống hệt; `ChatPane.xaml` N7 ở thanh trên, N8 trên ô
  nhập; `ChatPaneHost.cs` hai dòng của N7 ở `Register` và trước `new ChatPane`. Nếu N6 / N8 cũng tăng `PrivacyVersion` thì
  chỉ giữ một lần tăng và tính lại dấu vân tay.
- Tuỳ chọn: thêm cảnh thanh "Lịch sử" (bảng mở) vào `tests/AIchatREVIT.UiSnapshot`.

## Việc cho bước test N7

- Rà `ChatHistoryController` chỗ đổi file khi đang chạy, đóng file khi đang chạy, Dừng rồi đổi file (đã có test dùng
  `QueuedUiDispatcher`; thử thêm thứ tự sự kiện khác).
- Thử lách: tên mã lạ (`..\`), file lịch sử là junction / symlink, file cực lớn, JSON lồng sâu, `settings\chat-history.json`
  hỏng.
- Kiểm lại trên Windows (CI) test junction của `ChatHistoryStoreTests` chạy cả ba nền.
- Đối chiếu checklist `docs/checklist-nc7.md` với hành vi trong mã.

## Phần chưa kiểm được

- Chưa chạy trên Revit thật: sự kiện `ViewActivated` / `DocumentSavedAs` / `DocumentClosing` thật, file workshared, cloud,
  thanh "Lịch sử" trên WPF thật (máy Linux chỉ kiểm biên dịch WPF). Checklist: `docs/checklist-nc7.md`.
- Chưa thử `--resume` với Claude Code thật (test dùng Claude giả), nhất là phiên đã bị Claude Code tự xoá.
- Test chạy thật trên net10.0; net48 và net8.0 chỉ kiểm biên dịch trên máy này (CI Windows chạy đủ ba nền).

## CI

Lần chạy `48352565437` trên commit `da4568d` (commit mã `e364ef5` + tài liệu), job "Build và test (Windows)": **success**, lượt
đầu, không phải sửa theo CI. Log: `Total tests: 1312`, `Passed: 1312` ở cả ba nền (net48, net8.0, net10.0); `RESULT: all
checks passed.`; `UI snapshot exit=0 images=32`. Commit cuối này chỉ sửa bàn giao (CI bỏ qua lần đẩy chỉ sửa `*.md`).
