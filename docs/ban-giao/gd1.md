# Bàn giao giai đoạn 1: Khung add-in và khung chat

Agent triển khai giai đoạn 1, nhánh `rvt/gd1-khung-chat`, thư mục `wt/gd1`. Xuất phát từ `35402ac` (gộp quy tắc mới
nhất vào nhánh). Ngày 09/12/2026.

Tên dự án đã đổi thành AIchatREVIT; tên trong mã còn là ClaudeREVIT, bước đổi tên làm sau.

## Tiến độ

Đọc mục này trước nếu làm tiếp sau khi bị dừng.

- [x] Tra tài liệu Autodesk (dockable pane, theme, ribbon), kiểm API theme / pane có ở cả bốn đời (đọc metadata
  `RevitAPIUI.dll` trong gói `Nice3point` 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0).
- [x] Project mới `src/ClaudeREVIT.Chat.Core` (netstandard2.0): view model, markdown, file theme, chữ giao diện.
- [x] Lớp trung gian `IChatBackend` và trả lời giả `EchoChatBackend` trong `ClaudeREVIT.Agent`.
- [x] Giao diện WPF: khung chat (`ChatPane`), kiểu nút / ô nhập / thanh cuộn / tooltip theo theme, cửa sổ Giới thiệu
  theo theme, biểu tượng ribbon vẽ bằng mã.
- [x] Add-in: đăng ký dockable pane lúc khởi động, nút **Chat** bật / tắt, "Giới thiệu" trong slide-out, theo dõi đổi
  theme, gỡ đăng ký khi tắt.
- [x] Test: 134 test (thêm 6 file test mới, cập nhật `BuildLayoutTests`, `RepoHygieneTests`).
- [x] Commit mã `3e1c446`.
- [x] Dọn việc tồn trong `CLAUDE.md` (số giai đoạn của bộ cài, câu "CI chạy tay", cấu trúc, "Build và test");
  `build.ps1` chép `docs/checklist-gd1.md` thành `out/HUONG-DAN-THU.md`.
- [x] Tài liệu: `README.md`, `docs/tong-quan.md`, bàn giao này, `docs/checklist-gd1.md`.
- [x] Build lại bốn đời, chạy lại toàn bộ test sau lần sửa cuối (kết quả ở dưới).
- [x] Commit `d23a477` (tài liệu, test, `build.ps1`). Kiểm repo riêng tư trước khi đẩy: `404`. Đã đẩy nhánh
  `rvt/gd1-khung-chat` (09/12/2026); lần đẩy này có sửa mã test nên CI tự chạy.
- [ ] Đã đẩy, chờ chủ dự án xem CI (agent không xem được CI).
- [ ] Bước test giai đoạn 1 (agent riêng).
- [ ] Chủ dự án thử tay theo `docs/checklist-gd1.md`. **Chưa thử trên Revit thật.** Phần "trông có giống Revit"
  chỉ chủ dự án kiểm được bằng mắt; agent không tự nhận là đạt.

## Đã làm

### Các project

| Project | Nền build | Tham chiếu | Giai đoạn 1 thêm gì |
| --- | --- | --- | --- |
| `src/ClaudeREVIT.Agent` | netstandard2.0 | không gì | `IChatBackend`, `EchoChatBackend` |
| `src/ClaudeREVIT.Chat.Core` (mới) | netstandard2.0 | Agent | view model, markdown, theme, chữ giao diện |
| `src/ClaudeREVIT.Chat` | net48; net8.0-windows; net10.0-windows | Chat.Core; WPF | khung chat, kiểu, biểu tượng |
| `src/ClaudeREVIT.Addin` | theo đời Revit | Chat, Chat.Core, Agent, Mcp, Tools; Revit API | pane, ribbon, theme |

Không thêm thư viện ngoài nào vào add-in.

### Lớp trung gian (Agent)

- `IChatBackend.cs`: `RunTurnAsync(ChatTurnRequest, IChatTurnSink, CancellationToken)`, `ResetConversation()`,
  `ModeDescription`. Sink nhận `AppendText` (chữ trả lời từng đoạn), `ReportStatus`, `ReportNotice`. Sink gọi được từ
  luồng bất kỳ; giao diện không chờ bên trả lời. `ChatBackendException` mang câu lỗi cho người dùng đọc.
- `EchoChatBackend.cs`: trả lời giả, lặp lại câu gõ, chia từng từ gửi dần để thấy hiệu ứng chữ hiện dần và thử được
  nút Dừng. Độ trễ ở `EchoChatBackendOptions` (xem "Con số chờ chủ dự án duyệt").

### Lõi khung chat (Chat.Core, test chạy thật được trên Mac)

- `ViewModels/ChatViewModel.cs`: danh sách tin (người dùng / trợ lý / hệ thống), ô nhập, nút chính Gửi ↔ Dừng, dòng
  trạng thái, "Cuộc trò chuyện mới", bật / tắt mục Skill vẽ. Mỗi lượt chạy trên `Task.Run`; sự kiện đến muộn của lượt
  đã dừng bị bỏ qua; Dừng cập nhật giao diện ngay, không chờ bên trả lời.
- `ViewModels/ChatInputKeys.cs`: Enter gửi (Ctrl+Enter, Alt+Enter cũng gửi); Shift+Enter để ô nhập tự xuống dòng.
- `Markdown/MarkdownParser.cs`: markdown cơ bản tự viết: đoạn, tiêu đề cấp 1–3, danh sách gạch đầu dòng và đánh số
  (lùi tối đa 3 mức), khối mã ``` / ~~~, chữ đậm, nghiêng, `mã`, ký tự thoát, liên kết hiện dạng "chữ (địa chỉ)".
- `Theming/RevitTheme.cs`: **file theme duy nhất**: phông, cỡ chữ, khoảng cách, kích thước, hai bộ màu sáng / tối.
  `ThemeKeys.cs` (tên khoá `CR.*`), `ThemeSelector.cs` (chọn sáng / tối từ Revit và Windows), `ThemeState.cs` (bộ màu
  hiện hành, báo đổi).
- `ChatTexts.cs`: mọi chữ tiếng Việt trên giao diện.

### Giao diện WPF (Chat)

- `Views/ChatPane.xaml`: `Page` gồm thanh công cụ (nút bật / tắt **Skill vẽ**, nút **Cuộc trò chuyện mới**), khung chừa
  chỗ cho Skill vẽ, danh sách tin trong `ScrollViewer` (nút **Chép** hiện khi rê chuột), ô nhập nhiều dòng có chữ gợi ý
  và nút chính, dòng trạng thái. Tự cuộn theo chữ mới khi đang ở cuối danh sách.
- `Theming/ThemeResources.cs`: dựng `ResourceDictionary` từ `RevitTheme`, thay cả bộ khi đổi sáng / tối; mọi phần
  giao diện dùng `DynamicResource` nên đổi ngay. Đây là chỗ duy nhất đổi mã màu thành `Color`.
- `Theming/Styles/RevitStyles.xaml`: kiểu ngầm định cho Button, ToggleButton, TextBox, ScrollBar (mảnh, không mũi
  tên), ToolTip; kiểu nút chữ, ô mã.
- `Controls/MarkdownView.cs`: dựng khối markdown thành `TextBlock` / ô mã.
- `Icons/RibbonIcons.cs`: biểu tượng **Chat** (khung lời thoại) và **Giới thiệu** (chữ i trong vòng tròn), cỡ 32 và
  16, 96 DPI, nét theo bộ màu sáng / tối; bỏ biểu tượng cam của giai đoạn 0.
- `Views/AboutWindow.xaml`: chuyển sang theme, đổi theo sáng / tối.

### Add-in

- `App.cs`: thứ tự khởi động `ThemeCoordinator` → `ChatPaneHost.Register` → `RibbonSetup.Create`. Mỗi bước có
  try/catch; lỗi hiện `TaskDialog`, không ném exception ra Revit. `OnStartup` luôn trả `Succeeded` để `OnShutdown`
  vẫn chạy và gỡ đăng ký. `OnShutdown` dispose ribbon, pane, theme.
- `RevitUiCompat.cs`: chỗ duy nhất đọc `UIThemeManager`, registry `AppsUseLightTheme` của Windows, đăng ký / gỡ
  `UIControlledApplication.ThemeChanged`.
- `ThemeCoordinator.cs`: nghe `ThemeChanged` của Revit và `SystemEvents.UserPreferenceChanged` của Windows (khi Revit
  chọn "theo Windows"); sự kiện Windows chuyển về luồng giao diện bằng dispatcher, không gọi Revit API trong đó.
- `ChatPaneHost.cs`: đăng ký dockable pane (GUID `6B0E6A8E-3C1F-4F55-9A43-2D6C3A1B7E21`, tiêu đề `ClaudeREVIT`),
  neo phải, rộng tối thiểu 240, mặc định ẩn; `Toggle` ẩn / hiện; nội dung tạo một lần, dùng `EchoChatBackend`. Dựng
  giao diện lỗi thì bảng hiện dòng báo lỗi thay vì làm hỏng Revit.
- `RibbonSetup.cs`: tab và nhóm **ClaudeREVIT**, nút lớn **Chat**, "Giới thiệu" trong slide-out, đổi biểu tượng khi
  đổi sáng / tối, gỡ đăng ký khi dispose.
- `Commands/ChatToggleCommand.cs`, `Commands/AlwaysAvailable.cs` (nút bấm được cả khi chưa mở dự án),
  `Commands/AboutCommand.cs`.

### Việc tồn đã dọn

- `CLAUDE.md`: bộ cài là giai đoạn 6 (không phải 5); câu CI "chạy tay" ghi rõ chỉ dùng được khi `ci.yml` nằm trên nhánh
  mặc định (hiện `rvt/quy-tac-lam-viec`, chưa có file), kèm nguồn tài liệu GitHub; khối cấu trúc thêm `Chat.Core`;
  mục "Build và test" thêm cách giữ giao diện. Không đụng bảng "Danh bạ thread".
- `build.ps1`: chép `docs/checklist-gd1.md` (thay `checklist-gd0.md`) thành `out/HUONG-DAN-THU.md`.
- `BuildLayoutTests`: thêm kiểm tầng project (Chat → Chat.Core → Agent, không dính Revit; Addin tham chiếu cả hai) và
  kiểm `build.ps1` chép đúng checklist hiện hành.

## Đã kiểm thế nào

Trên máy Mac của chủ dự án, .NET SDK 10.0.403, 09/12/2026, sau lần sửa cuối:

| Kiểm | Kết quả |
| --- | --- |
| `dotnet build src/ClaudeREVIT.Addin -c Release -p:RevitVersion=2024` | đạt, 0 cảnh báo, 0 lỗi |
| … `RevitVersion=2025` | đạt, 0 cảnh báo, 0 lỗi |
| … `RevitVersion=2026` | đạt, 0 cảnh báo, 0 lỗi |
| … `RevitVersion=2027` | đạt, 0 cảnh báo, 0 lỗi |
| `out/Revit<đời>/ClaudeREVIT/` | có 6 dll `ClaudeREVIT.*` (thêm `ClaudeREVIT.Chat.Core.dll`) |
| `dotnet test tests/ClaudeREVIT.Tests -c Release` (net10.0) | 134 đạt / 134, 0 bỏ qua |
| `dotnet build tests/ClaudeREVIT.Tests -c Release -p:AllTestFrameworks=true` (net48, net8.0, net10.0) | biên dịch đạt, 0 cảnh báo |

Test mới (số `[Fact]` / `[Theory]`):

- `Chat/MarkdownParserTests.cs` (22): từng loại khối và kiểu chữ, khối mã chưa đóng, chữ tiếng Việt, đầu vào rỗng.
- `Chat/ChatViewModelTests.cs` (19): gửi, chữ hiện dần, Gửi ↔ Dừng, Dừng giữa chừng và trước khi có chữ, sự kiện đến
  muộn của lượt cũ bị bỏ, lỗi của bên trả lời, cuộc trò chuyện mới, Enter / Shift+Enter, Dispose.
- `Chat/ThemeTests.cs` (12): đủ khoá ở cả hai bộ màu, mã màu hợp lệ, độ tương phản theo WCAG (chữ chính và chữ phụ
  ≥ 4,5:1, viền ô đang nhập và nét biểu tượng ≥ 3:1), màu không rực (không màu thương hiệu), chọn sáng / tối theo Revit và Windows, `ThemeState` báo đổi và gỡ
  đăng ký.
- `Chat/EchoChatBackendTests.cs` (6): lặp lại đúng câu, chia mảnh giữ nguyên chữ, huỷ dừng sớm, tổng thời gian có
  giới hạn.
- `UiHygieneTests.cs` (9): XAML không viết cứng màu / cỡ chữ / khoảng cách; khoá `CR.*` dùng trong XAML và C# đều có
  thật; C# giao diện không viết cứng màu; không còn màu cam; `Chat.Core` không dính WPF / Revit; sự kiện đăng ký đều có
  chỗ gỡ; điểm vào từ Revit đều có try/catch; có biểu tượng ribbon cỡ 16 và 32.

Thử cố ý làm hỏng (viết cứng `FontSize`, viết mã màu vào XAML, gọi khoá sai, hạ độ tương phản): đúng các test tương
ứng báo trượt; đã khôi phục file.

## Chưa kiểm được

- **Chưa thử trên Revit thật** (Mac không chạy được Revit hay WPF). Giao diện WPF chỉ kiểm biên dịch; chưa ai nhìn thấy
  khung chat chạy.
- "Trông có giống Revit không": chỉ chủ dự án kiểm được bằng mắt (bước 6–8 của checklist).
- Bấm **Chat** khi chưa mở dự án: tài liệu không nói Revit có hiện dockable pane ở màn hình Home không. Mã báo bằng hộp
  thoại nếu bảng không hiện.
- `UIThemeManager.CurrentTheme` khi Revit chọn "theo Windows": tài liệu không nói rõ trả về theme đang hiện hay giá trị
  đã lưu. Mã đọc thêm registry Windows trong trường hợp này.
- `ThemeChanged` có báo khi Windows đổi sáng / tối (Revit đang theo Windows) không: tài liệu không nói. Mã nghe thêm
  `SystemEvents.UserPreferenceChanged`.
- Revit 2026 trở lên có thể nạp add-in trong vùng nạp riêng (tách thư viện): chưa thử ảnh hưởng tới WPF / sự kiện.
- Gõ phím trong bảng: Revit có bắt mất phím tắt (vd `WA`, Delete, mũi tên) không; bộ gõ tiếng Việt (Unikey, EVKey…) có
  gõ dấu đúng trong ô nhập không.
- Ẩn / hiện bảng có làm WPF gọi `Unloaded` không (mã không dispose khi `Unloaded`, chỉ khi Revit tắt, nên dù có cũng
  không mất tin nhắn).
- Tooltip, menu chuột phải mặc định của ô nhập có theo bộ màu tối không.
- Mã màu là ước lượng (Autodesk không công bố bảng màu), cần so bằng mắt cạnh Properties.
- Phóng to màn hình 125 / 150 / 200%: WPF tự co giãn theo DPI; chưa nhìn thấy thực tế.
- CI chưa có kết quả cho nhánh này (agent không xem được CI).

## Quyết định tự chọn

Theo quy tắc "chọn cách rẻ, an toàn, đổi lại được", để chủ dự án xem lại:

1. **Project riêng `ClaudeREVIT.Chat.Core`** (netstandard2.0) cho view model, markdown, theme: để test chạy thật trên
   Mac và CI mà không cần WPF. Gộp lại vào `Chat` được nếu muốn ít project hơn.
2. **Lớp trung gian `IChatBackend` đặt trong `ClaudeREVIT.Agent`**: giai đoạn 2 cài phần nối Claude Code ngay cạnh, khung
   chat không phải sửa.
3. **Tab riêng "ClaudeREVIT"** thay vì tab Add-Ins như hướng dẫn ribbon của Autodesk gợi ý (giữ như giai đoạn 0 và kế
   hoạch). Lệch hướng dẫn; đổi sang Add-Ins chỉ sửa một dòng trong `RibbonSetup.cs`.
4. **"Giới thiệu" để trong slide-out** của nhóm (hướng dẫn Autodesk khuyên để Settings / Help / About ở đó); nút lớn
   duy nhất là **Chat**.
5. **Bảng mặc định ẩn** (`VisibleByDefault = false`): cài xong không tự chiếm chỗ; người dùng bấm Chat mới hiện, sau đó
   Revit nhớ vị trí và trạng thái.
6. **Nút Chat bấm được cả khi chưa mở dự án**; nếu Revit không hiện bảng thì báo hộp thoại giải thích.
7. **Dùng `Page`** làm nội dung bảng (tài liệu Autodesk gợi ý).
8. **Khi Revit chọn "theo Windows"** thì đọc registry `AppsUseLightTheme` và nghe `SystemEvents`; đọc không được thì
   theo tên theme của Revit, mặc định sáng.
9. **Markdown hiện bằng `TextBlock`** (không chọn bôi được từng phần); thay vào đó có nút **Chép** cả tin. Liên kết
   hiện dạng chữ, không bấm được (an toàn hơn, giai đoạn sau có thể thêm).
10. **`TextFormattingMode = Display`** cho chữ nét như bảng của Revit ở cỡ nhỏ.
11. **Biểu tượng vẽ bằng mã ở 96 DPI** (16 và 32 như tài liệu Autodesk), hai bộ nét sáng / tối; không thêm file ảnh.
12. **Bảng màu tự ước lượng** từ ảnh chụp giao diện công bố của Autodesk (không có số chính thức); xanh nhấn #0696D7 chỉ
    dùng cho viền ô đang nhập và vùng chọn chữ.
13. **Dừng thì giao diện trở lại ngay**, phần chữ đã nhận giữ lại kèm dòng "Đã dừng theo yêu cầu."; Enter khi đang
    trả lời không dừng câu trả lời (phải bấm Dừng).
14. **`OnStartup` luôn trả `Succeeded`** kể cả khi một phần lỗi (đã báo bằng hộp thoại), để `OnShutdown` luôn chạy và
    gỡ đăng ký sự kiện.
15. **Tên:** giữ nguyên "ClaudeREVIT" trong mã, tab, tiêu đề bảng; bước đổi tên sang AIchatREVIT làm sau.

## Con số chờ chủ dự án duyệt

Mọi số dưới đây ở `src/ClaudeREVIT.Chat.Core/Theming/RevitTheme.cs`, trừ độ trễ trả lời giả ở
`src/ClaudeREVIT.Agent/EchoChatBackend.cs` (`EchoChatBackendOptions.Default`) và độ rộng tối thiểu dùng trong
`ChatPaneHost`. Đổi số chỉ sửa một chỗ.

| Số | Giá trị đề xuất | Khách thấy gì | Vì sao |
| --- | --- | --- | --- |
| Phông chữ | Segoe UI; mã: Consolas | chữ trong khung chat | phông giao diện Windows, gần chữ của Revit |
| Cỡ chữ thường | 12 px | chữ tin nhắn, nút, ô nhập | gần cỡ chữ trong Properties |
| Cỡ tiêu đề markdown | 15 / 13,5 / 12 px (cấp 1/2/3) | tiêu đề trong câu trả lời | to hơn chữ thường vừa đủ |
| Cỡ tiêu đề cửa sổ Giới thiệu | 15 px | cửa sổ Giới thiệu | như trên |
| Độ đậm chữ nhấn | SemiBold | chữ đậm, nhãn "Bạn" / "Trợ lý" | nhẹ hơn Bold, giống giao diện Autodesk |
| Độ rộng tối thiểu của bảng | 240 px | không kéo hẹp hơn được | đủ cho nút Gửi + ô nhập |
| Chiều cao ô nhập | 40 → 160 px | ô nhập tự cao lên theo chữ rồi cuộn | khoảng 2 tới 10 dòng |
| Khoảng cách | đệm tin 8×6, giữa khối 4, đệm ô nhập 6, đệm nút 10×2… | độ thoáng của khung | gọn như bảng Revit |
| Nút tối thiểu | rộng 64 px | nút Gửi / Dừng | đủ chữ "Dừng" ở 200% |
| Thanh cuộn | 12 px, không mũi tên | thanh cuộn danh sách | mảnh như bảng mới của Revit |
| Lùi danh sách | 14 px mỗi mức, dấu đầu dòng rộng 18 px | danh sách trong câu trả lời | |
| Bảng màu sáng / tối | xem `RevitTheme.cs` (≈ 30 màu mỗi bộ) | toàn bộ màu khung chat | ước lượng, chờ so bằng mắt |
| Trả lời giả (tạm thời) | chờ 0,6 giây, mỗi từ 50 ms, tối đa 3 giây | độ trễ của câu lặp lại | đủ chậm để thử nút Dừng; bỏ ở giai đoạn 2 |

Số kỹ thuật bên trong (không phải duyệt): ngưỡng độ tương phản trong test 4,5:1 (chữ), 3:1 (viền ô đang nhập, nét
biểu tượng), 1,3:1 (thanh cuộn), độ bão hoà màu < 0,25; thời gian chờ tối đa trong test 10 giây (5 giây cho lượt bị
huỷ); mức lùi danh sách tối đa 3; tiêu đề markdown tối đa cấp 3; GUID của
bảng.

## Nguồn tra cứu (đọc 09/12/2026)

- Revit API 2026, `UIThemeManager`:
  <https://help.autodesk.com/cloudhelp/2026/ENU/Revit-API-MainReference/files/html/d6f7a05b-dd4b-275d-a7d4-6d0ba67c6f28.htm>;
  `CurrentTheme`: `…/0b4c281a-6f15-ff69-792f-ef52182c316e.htm`; `FollowSystemColorTheme`:
  `…/7cee2337-591b-14ec-dd41-401caba5c5bc.htm` (không nói `CurrentTheme` phản ánh theme thật khi theo Windows).
- `UIApplication.ThemeChanged`: `…/1038e6c9-bba1-d0ec-10cf-3a4fcbcc6351.htm` (báo sau khi đổi; không nói loại thay đổi
  nào gây ra). `ThemeChangedEventArgs.ThemeChangedType` chỉ có từ 2025 (kiểm metadata), nên không dùng.
- `RegisterDockablePane`: `…/3c913e04-4444-319e-04bb-61a4784b5d4d.htm` (ném `ArgumentException` nếu trùng mã; không có
  mục Remarks). `IDockablePaneProvider`: `…/cde36571-ccf1-f628-9e34-6a720388d348.htm`.
- Hướng dẫn "Dockable Dialog Panes" (bản 2018, bản mới nhất tìm thấy):
  <https://help.autodesk.com/cloudhelp/2018/ENU/Revit-API/Revit_API_Developers_Guide/Advanced_Topics/Dockable_Dialog_Panes.html>
  (dùng `Page`; `Show()` mở ở chỗ neo cuối). Việc chỉ đăng ký được trong `OnStartup` là kinh nghiệm trên diễn đàn
  Autodesk, không phải tài liệu; mã đăng ký trong `OnStartup`.
- Ribbon Guidelines: <https://help.autodesk.com/cloudhelp/2018/ITA/Revit-API/files/GUID-0843DE33-26E0-4D6C-B706-34F4303D8231.htm>.
- Blog Autodesk "Dark Theme Possibility Looming" (18/01/2023): <https://blog.autodesk.io/dark-theme-possibility-looming/>
  (biểu tượng 16 / 32 ở 96 DPI, bản sáng và tối, đổi trong `ThemeChanged`).
- What's New Revit 2024 "Revit Dark Theme":
  <https://help.autodesk.com/cloudhelp/2024/ENU/Revit-WhatsNew/files/GUID-7CFE6DFD-CD70-445B-A3A3-3F470364B18C.htm>
  (File > Options > Colors > UI active theme).
- What's New Revit 2025 Dark Theme (đọc qua kết quả tìm kiếm):
  <https://help.autodesk.com/cloudhelp/2025/ENU/Revit-WhatsNew/files/GUID-C461C58A-B5EC-47CF-ABC9-F75BE4857769.htm>.
- What's New Revit 2027 User Interface Updates:
  <https://help.autodesk.com/cloudhelp/2027/ENU/Revit-WhatsNew/files/GUID-CA3A831E-B9B5-40DE-BBEA-9D11AF9840EB.htm>.
- Diễn đàn Autodesk "2024 dark theme colouring addins": trả về 403, không đọc được.
- GitHub "Manually running a workflow":
  <https://docs.github.com/en/actions/how-tos/manage-workflow-runs/manually-run-a-workflow> ("your workflow must be in
  the default branch").
- Metadata `RevitAPIUI.dll` trong gói `Nice3point.Revit.Api.RevitAPIUI` 2024.0.0 / 2025.0.2 / 2026.0.4 / 2027.0.0:
  `UIThemeManager.CurrentTheme`, `FollowSystemColorTheme`, `ThemeChanged`, `DockablePaneProviderData`,
  `DockablePaneState`, `DockablePane.Show / Hide / IsShown` có ở cả bốn đời; `DockablePane.SetTitle` chỉ có ở 2027 (không
  dùng).

## Ghi chú cho giai đoạn sau

**Giai đoạn 2 (kết nối Claude Code):**

- Viết lớp cài `IChatBackend` trong `ClaudeREVIT.Agent` (vd `ClaudeCodeBackend`), thay `new EchoChatBackend()` trong
  `ChatPaneHost.GetOrCreateContent` (`src/ClaudeREVIT.Addin/ChatPaneHost.cs`).
- Khi `CancellationToken` bị huỷ phải dừng cả cây tiến trình `claude.exe`; giao diện đã trở lại ngay, không chờ.
- `ResetConversation()` bỏ mã phiên (session id) để lượt sau mở phiên mới.
- Lỗi người dùng đọc được: ném `ChatBackendException` (chữ tiếng Việt); lỗi khác giao diện hiện câu chung.
- `ReportStatus` cho dòng trạng thái (vd "Đang gọi lệnh…"), `ReportNotice` cho tin hệ thống.
- Nút Đăng nhập / Đăng xuất: thêm vào thanh công cụ trong `ChatPane.xaml`, chữ vào `ChatTexts.cs`.
- Đọc JSON: netstandard2.0 không có `System.Text.Json` sẵn; thêm gói là thêm thư viện ngoài, phải ghi lý do.

**Giai đoạn 5 (Skill vẽ):** chỗ chừa sẵn là `IsSkillsPanelOpen` / `ToggleSkillsCommand` trong `ChatViewModel`, khung
`SkillsPanel` trong `ChatPane.xaml`, chữ `SkillsHeader` / `SkillsPlaceholder` trong `ChatTexts.cs`.

## Thời gian

Làm trong ngày 09/12/2026, qua hai phiên (phiên đầu hết ngữ cảnh sau commit `3e1c446`, phiên sau làm tài liệu, build,
test, đẩy). Tốn nhất: tra tài liệu Autodesk và đọc metadata Revit API bốn đời, viết giao diện WPF không chạy thử được
nên phải viết test kiểm tĩnh. Không xem được số token chính xác.
