# Bàn giao bước test giai đoạn 1 (kiêm kiểm việc đổi tên)

Agent con của bước test giai đoạn 1, chưa viết phần nào của giai đoạn 1 hay bước đổi tên. Nhánh `rvt/gd1-test`, bản
clone duy nhất trên máy cloud Linux (Ubuntu 24.04). Xuất phát từ `be3b741` (= commit cuối bước đổi tên
`b146b14` + bảng tiến độ + gộp quy tắc `641c678`). Ngày 09/12/2026.

## Tiến độ

Đọc mục này trước nếu làm tiếp sau khi bị dừng.

- [x] Đọc `CLAUDE.md`, kế hoạch (mục 2.5, 2.6, giai đoạn 1), bàn giao `gd1.md`, `doi-ten.md`, `gd0-test.md`,
  checklist, README, tổng quan.
- [x] Lấy log CI `48187663408`, tìm nguyên nhân 3 test trượt trên net48; tái hiện bằng Mono trên máy cloud.
- [x] Sửa lớp giả trong test (nguyên nhân gốc), rà mã giai đoạn 1, sửa các lỗi tìm được, thêm test.
- [x] Kiểm việc đổi tên (mục C), siết test chặn tên cũ, thêm test khoá GUID của bảng.
- [x] Build bốn đời, test net10.0, biên dịch test ba nền, kiểm cú pháp `.ps1` trên commit mã `3bca816`.
- [x] Commit mã `3bca816`, kiểm repo riêng tư (`true`), đẩy nhánh `rvt/gd1-test` (lần đẩy đầu, CI tự chạy).
- [x] Đọc kết quả CI lần chạy `48191117464` (commit `3bca816`): **xanh** cả ba nền và mọi bước sau; ghi ở mục "Đã
  kiểm thế nào". Không cần lượt sửa nào theo CI (1/3 lượt đã dùng là lần đẩy đầu).
- [x] Cập nhật `docs/checklist-gd1.md` (thêm 2 mục thử, làm rõ mục "Cuộc trò chuyện mới" khi đang trả lời),
  `README.md`, `docs/tong-quan.md`, bàn giao này.
- [x] Chạy lại toàn bộ test trên commit tài liệu (test quét cả tài liệu), commit tài liệu, kiểm repo riêng tư, đẩy.
- [ ] Chủ dự án thử tay theo `docs/checklist-gd1.md`. **Chưa chạy trên Revit thật.**

## Nguyên nhân 3 test hỏng trên net48

**Kết luận: lỗi của lớp giả trong test, không phải lỗi của khung chat.** Khách dùng Revit 2024 bấm Dừng / Cuộc trò
chuyện mới / đóng Revit lúc đang trả lời thì giao diện vẫn trở lại đúng.

Ba test trượt (`NewConversation_ClearsMessages_StopsRunningTurn_AndResetsBackend`,
`Stop_BeforeAnyText_RemovesEmptyAnswer_AndIsReadyAgain`, `Dispose_CancelsRunningTurn_AndDisablesCommands`) đều trượt ở
cùng một dòng: `Assert.True(await Within(backend.Cancelled.Task))` (dòng 130, 270, 285 trong log CI). Các kiểm tra về
giao diện đứng **trước** dòng đó (nút trở lại Gửi, `IsRunning = false`, tin "Đã dừng…", danh sách xoá sạch) đều đạt
trên net48. Chỉ tín hiệu "bên trả lời giả đã nhận lệnh huỷ" là không bao giờ bật.

Lớp giả `ControlledBackend` cũ:

```csharp
using (cancellationToken.Register(() => Cancelled.TrySetResult(true)))   // (1) đăng ký trước
{
    Started.TrySetResult(true);
    var cancelledTask = Task.Delay(Timeout.Infinite, cancellationToken); // (2) Task.Delay đăng ký sau
    await Task.WhenAny(_finish.Task, cancelledTask).ConfigureAwait(false);
    cancellationToken.ThrowIfCancellationRequested();
}                                                                         // (3) gỡ đăng ký (1)
```

`CancellationTokenSource.Cancel()` gọi lần lượt các hàm đã đăng ký, cái đăng ký sau chạy trước: hàm của `Task.Delay`
(2) chạy trước, làm `Task.Delay` xong, nên lượt trả lời giả chạy tiếp (trên luồng khác), ném huỷ và ra khỏi khối
`using`: đăng ký (1) bị gỡ **trước khi** `Cancel()` tới lượt gọi nó. Đăng ký đã gỡ thì không bao giờ được gọi, nên
`Cancelled` không bao giờ bật và test chờ hết 10 giây. Đây là một cuộc chạy đua giữa luồng đang gọi `Cancel()` và luồng
chạy tiếp lượt trả lời: trên .NET 8 / .NET 10 luồng gọi `Cancel()` gần như luôn thắng, trên .NET Framework 4.8 gần như
luôn thua.

Bằng chứng:

- Log CI `48187663408`: `Expected: Task<bool> { Status = WaitingForActivation }`, tức đúng task `Cancelled` chưa
  xong; ba test trượt đều là ba test duy nhất chờ `Cancelled` với bên trả lời có tôn trọng lệnh huỷ.
  `Stop_AfterSomeText_…` (dùng `IgnoreCancellation`, khối `using` còn sống tới khi test gọi `Finish`) đạt.
- Tái hiện trên máy cloud bằng một chương trình nhỏ đúng mẫu trên, biên dịch net48 chạy bằng Mono 6.8 (Mono dùng mã
  thư viện TPL của .NET Framework) và net10.0 chạy bằng .NET 10, mỗi bên 50 lần:

  | Cách viết | .NET 10 | Mono (mã .NET Framework) |
  | --- | --- | --- |
  | Cũ: chỉ bật `Cancelled` trong hàm đăng ký | 0/50 lần mất tín hiệu | **47/50** lần mất tín hiệu |
  | Mới: bật thêm trong `finally` khi token đã huỷ | 0/50 | 0/50 |

  Chương trình nằm ở thư mục nháp của phiên, không commit (không phải mã của dự án).

Cách sửa (`tests/AIchatREVIT.Tests/Chat/ChatViewModelTests.cs`, lớp `ControlledBackend`): giữ hàm đăng ký, và thêm
`finally` bật `Cancelled` khi `cancellationToken.IsCancellationRequested`, trước khi gỡ đăng ký. Không bỏ, không
`Skip`, không nới thời gian chờ. Tín hiệu giờ đúng nghĩa "bên trả lời đã thấy lệnh huỷ", không phụ thuộc thứ tự gọi.

Khung chat không dựa vào thứ tự này: `Stop()`, `NewConversation()`, `Dispose()` cập nhật giao diện ngay trên luồng
giao diện rồi mới huỷ, không chờ bên trả lời. Cách mã sản phẩm dùng lệnh huỷ đã rà lại (mục "Lỗi tìm được", lỗi 2 và
ghi chú cho giai đoạn 2).

Cài thêm trên máy cloud để tái hiện: `mono-runtime` (gói Ubuntu, Mono 6.8.0.105). Chạy cả bộ test net48 bằng Mono
(qua trình chạy xUnit dạng console) bị hệ thống từ chối, nên chỉ chạy chương trình tái hiện tự viết; kết quả cuối cùng
lấy từ CI Windows.

## Lỗi tìm được

| # | Mức | Mô tả | File | Cách sửa / lý do để lại |
| --- | --- | --- | --- | --- |
| 1 | Nặng (chặn CI) | 3 test `ChatViewModelTests` trượt trên net48: lớp giả gỡ đăng ký huỷ trước khi `Cancel()` gọi tới (chi tiết ở trên) | `tests/…/Chat/ChatViewModelTests.cs` | **Đã sửa** lớp giả. |
| 2 | Vừa | Bấm Dừng rồi gửi ngay câu mới: khung chat gọi `RunTurnAsync` của lượt mới khi lượt cũ chưa trả về (bên trả lời chậm dừng). Trái với quy ước ghi trong `IChatBackend` ("không gọi lượt mới khi lượt cũ chưa xong"); giai đoạn 2 sẽ thành hai `claude.exe` chạy cùng một phiên | `src/AIchatREVIT.Chat.Core/ViewModels/ChatViewModel.cs` | **Đã sửa:** lượt mới chờ mọi lượt trước trả về hẳn rồi mới gọi bên trả lời (giao diện vẫn trở lại ngay khi Dừng); Dừng lượt mới trong lúc chờ thì không gọi bên trả lời nữa. Test `SendRightAfterStop_WaitsForPreviousBackendTurn_NeverOverlaps`, `StopWhileWaitingForPreviousTurn_SkipsBackendCall`; thử bỏ phần sửa thì hai test trượt. |
| 3 | Vừa | Markdown chậm theo bình phương độ dài khi một dòng có nhiều dấu mở không đóng (`*a *a …`, `**a …`, `_a …`): 90 000 ký tự mất 3,8 giây, 180 000 ký tự mất 15 giây, chạy trên luồng giao diện của Revit và chạy lại mỗi lần chữ hiện thêm | `src/AIchatREVIT.Chat.Core/Markdown/MarkdownParser.cs` | **Đã sửa:** nhớ chỗ đã tìm mà không thấy dấu đóng (theo từng loại `*`, `**`, `_`, `__`) và chỗ không còn liên kết phía sau, không quét lại. Nay vài mili giây. Test `Parse_ManyUnclosedMarkersOnOneLine_IsLinear` (5 trường hợp, trước khi sửa 3 trường hợp mất 11–15 giây) và `Inline_UnclosedMarkerBeforeClosedPair_StillFormatsThePair` (cặp đúng vẫn định dạng như cũ). |
| 4 | Nhẹ | `Dispose()` đặt thẳng `_isRunning = false`, không báo giao diện, câu trả lời đang hiện dần vẫn mang cờ "đang hiện" | `ChatViewModel.cs` | **Đã sửa:** kết thúc lượt như Dừng (báo `IsRunning`, nút, tắt cờ đang hiện). Test `Dispose_EndsStreaming_AndTellsTheUi`. |
| 5 | Nhẹ | Chữ đậm trong câu trả lời viết cứng `FontWeights.Bold`, không theo độ đậm của file theme (`CR.StrongFontWeight`, bảng con số giai đoạn 1 ghi SemiBold cho chữ đậm); test vệ sinh giao diện không bắt `FontWeights.` hay `FontSize = <số>` trong C# | `src/AIchatREVIT.Chat/Controls/MarkdownView.cs`, `tests/…/UiHygieneTests.cs` | **Đã sửa:** dùng khoá theme; test bắt thêm hai mẫu này. Thử cố ý viết cứng lại thì test trượt. |
| 6 | Nhẹ | GUID của dockable pane không có test giữ (đổi thì Revit quên vị trí bảng người dùng đã chỉnh) | `tests/…/BuildLayoutTests.cs` | **Đã thêm** `ChatPaneGuid_IsUnchanged`. |
| 7 | Nhẹ | Test chặn tên cũ bỏ qua hẳn file nhị phân; mẫu tên cũ không bắt cách viết có hai dấu cách, xuống dòng, gạch dài ở giữa | `tests/…/ProjectNameTests.cs` | **Đã sửa:** file nhị phân được dò tên cũ dạng ASCII và UTF-16; mẫu nhận tới 3 ký tự ngăn (cách, xuống dòng, tab, `-`, `–`, `—`, `.`, `_`). Có tự kiểm cho cả hai. |
| 8 | Nhẹ | Mỗi đoạn chữ mới, khung chat phân tích lại cả câu trả lời và dựng lại toàn bộ chữ của tin đó (câu 20 000 ký tự đến từng mảnh 4 ký tự: khoảng 1,6–1,9 giây cộng dồn chỉ riêng phần phân tích, chưa tính WPF) | `ChatMessageViewModel.cs`, `MarkdownView.cs` | **Để lại:** trả lời giả của giai đoạn 1 tối đa 3 giây nên không ảnh hưởng; cách nhận luồng chữ là việc của giai đoạn 2 (xem ghi chú bên dưới). |
| 9 | Nhẹ | Hàm đăng ký huỷ của bên trả lời chạy ngay trên luồng giao diện khi bấm Dừng; `ResetConversation()` có thể chạy khi lượt vừa huỷ còn đang kết thúc | `src/AIchatREVIT.Agent/IChatBackend.cs` | **Đã ghi quy ước** vào `IChatBackend` để giai đoạn 2 làm đúng (không chờ tiến trình con trong hàm đăng ký huỷ; khoá khi đọc / ghi mã phiên). Không đổi mã vì bên trả lời giả không bị ảnh hưởng. |
| 10 | Nhẹ | Nút **Chép** chỉ hiện khi rê chuột, người chỉ dùng bàn phím không chép được | `src/AIchatREVIT.Chat/Views/ChatPane.xaml` | **Để lại:** là thiết kế giao diện; không đổi theo ý riêng. Chủ dự án quyết khi xem trên Revit. |
| 11 | Nhẹ | Câu giới thiệu trong cửa sổ Giới thiệu viết thẳng trong XAML, không ở `ChatTexts.cs` như chữ của khung chat | `src/AIchatREVIT.Chat/Views/AboutWindow.xaml` | **Để lại:** chỉ là chỗ để chữ, không phải giá trị theme; câu này sẽ viết lại ở giai đoạn 2 (khi đã nối Claude). |
| 12 | Nhẹ | `CancellationTokenSource` của mỗi lượt không được `Dispose` | `ChatViewModel.cs` | **Để lại:** không dùng hẹn giờ nên không giữ tài nguyên hệ thống; `Dispose` khi lượt cũ có thể còn đang chạy dễ gây lỗi hơn. |

Tổng: tìm 12, sửa 8 (lỗi 1–7 và phần quy ước của lỗi 9), để lại 4 (8, 10, 11, 12) có lý do.

## Đã kiểm gì

### Mục B: test giai đoạn 1 theo kế hoạch

1. **View model có test tự động, đủ tình huống.** `tests/AIchatREVIT.Tests/Chat/ChatViewModelTests.cs` nay 23 test
   (thêm 4): gửi và lặp lại đúng chữ, chữ hiện dần, Gửi ↔ Dừng, Enter không dừng, Dừng trước / sau khi có chữ, sự kiện
   đến muộn của lượt đã dừng bị bỏ qua, lỗi của bên trả lời (lỗi cho người đọc và lỗi bất ngờ), cuộc trò chuyện mới khi
   đang chạy, Dispose (hai lần, báo giao diện), Enter / Shift+Enter / Ctrl+Enter / Alt+Enter, nhiều lượt liên tiếp,
   **gửi ngay sau Dừng không chạy chồng**, **Dừng khi đang chờ lượt trước**, **gọi từ nhiều luồng**: 8 luồng cùng đẩy
   1 600 mảnh chữ, trạng thái, tin hệ thống qua một "luồng giao diện giả" riêng: không mất chữ nào, mọi thay đổi thuộc
   tính và danh sách tin đều xảy ra trên luồng giao diện.
2. **Không tham chiếu thứ chỉ có ở một nền.** `Agent`, `Chat.Core` là netstandard2.0 (test `ChatCore_IsNetStandard_…`
   kiểm không WPF / Revit / gói ngoài); `Chat` build ba nền một lần; không có `#if` nào trong `src/` và `tests/`
   (`git grep "#if"`). Revit API về giao diện chỉ gọi ở `src/AIchatREVIT.Addin/RevitUiCompat.cs` (test
   `Addin_UnsubscribesEverythingOnShutdown` kiểm `UIThemeManager` và `.ThemeChanged +=` không xuất hiện ở file khác).
   Build bốn đời đạt, 0 cảnh báo.
3. **Đóng mở nhiều lần không rò tài nguyên.** Rà `App.OnShutdown` → `RibbonSetup.Dispose` (gỡ đăng ký theme của biểu
   tượng), `ChatPaneHost.Dispose` → `ChatPane.Dispose` (gỡ theme, `ChatViewModel.Dispose` huỷ lượt đang chạy),
   `ThemeCoordinator.Dispose` (gỡ `ThemeChanged` của Revit và `SystemEvents.UserPreferenceChanged`). Nội dung bảng
   tạo một lần (`GetOrCreateContent`), ẩn / hiện không tạo lại gì, nên không nhân đôi đăng ký; cửa sổ Giới thiệu gỡ theme
   trong `OnClosed`. Test: `ThemeState_UnsubscribeLeavesNoHandlers_EvenAfterManyOpenClose`,
   `Addin_UnsubscribesEverythingOnShutdown`. Sự kiện Windows chuyển về luồng giao diện bằng dispatcher, không gọi
   Revit API trong đó.
4. **Không viết cứng màu, cỡ chữ, khoảng cách ngoài file theme.** Tìm thấy và sửa một chỗ (lỗi 5). Thử cố ý: thêm
   `FontSize="12"` và `Background="#FF0000"` vào `ChatPane.xaml`, `Color.FromRgb` và `FontSize = 13` vào
   `ChatPane.xaml.cs`, trả `FontWeights.Bold` vào `MarkdownView.cs`: `Xaml_HasNoHardCodedThemeValues` và
   `CSharpUiCode_HasNoHardCodedColorsOrFonts` trượt, chỉ đúng từng dòng; đã khôi phục file (`git status` sạch).
5. **Chọn bộ màu sáng / tối có test.** `ThemeTests.FromRevitThemeName` (7 trường hợp), `Resolve` (6 trường hợp: theo
   Revit, theo Windows sáng / tối, theo Windows mà không đọc được Windows, không đọc được gì), `FromWindowsRegistryValue`,
   `ThemeState_RaisesOnlyOnRealChange`.
6. **Nguồn tra cứu về giao diện:** có trong `docs/ban-giao/gd1.md`, mục "Nguồn tra cứu (đọc 09/12/2026)" (Revit API
   `UIThemeManager`, `ThemeChanged`, `RegisterDockablePane`, hướng dẫn dockable pane, ribbon guidelines, blog Autodesk
   về giao diện tối, What's New 2024 / 2025 / 2027, metadata Revit API bốn đời).
7. **Rà mã như người review khó tính:**
   - Luồng: không có lời gọi Revit API từ luồng nền; mọi thay đổi view model qua `IUiDispatcher` (test nhiều luồng ở
     trên); `WpfUiDispatcher` bỏ việc khi Revit đang đóng.
   - Lỗi không ném ra Revit: `OnStartup`, `OnShutdown`, `SetupDockablePane`, hai lệnh ribbon, sự kiện theme đều có
     try/catch (test `Addin_NeverLetsExceptionsEscapeToRevit`).
   - Tranh chấp trong view model: tìm và sửa lỗi 2 và 4.
   - Markdown đầu vào xấu: chạy thử 20 loại đầu vào 50 000–200 000 ký tự (dấu `*`, `_`, `` ` ``, `[`, `\`, tab, khối mã,
     tiêu đề, danh sách, lồng nhau) trên luồng có ngăn xếp 1 MB như luồng thường: không lỗi, không tràn ngăn xếp; tìm và
     sửa lỗi 3 (chậm bình phương). Chữ tiếng Việt có dấu: có test trong `MarkdownParserTests`, `ChatViewModelTests`.
   - DPI: WPF tự co giãn; khung chat đặt `UseLayoutRounding`, `SnapsToDevicePixels`; biểu tượng ribbon vẽ ở 96 DPI cỡ
     16 / 32 như tài liệu Autodesk. Chỉ kiểm được bằng mắt (checklist bước 8).
   - Đối chiếu "Quy tắc kỹ thuật khi làm với Revit" phần áp dụng cho giai đoạn 1 (luồng chính, giao diện theo kiểu
     Revit, ba nền một bộ mã, thư viện ngoài, tách phần test được): đạt; không thêm thư viện ngoài nào.
8. **"Điều kiện xong" của giai đoạn 1 cần Revit thật** đều có bước trong `docs/checklist-gd1.md`: bấm nút thì khung
   hiện (bước 3), gõ câu thấy lặp lại (bước 4), đóng mở Revit không lỗi (bước 9), đặt cạnh Properties ở sáng và tối
   (bước 6, 7), đổi sáng / tối đổi theo ngay (bước 7), neo / thả nổi / gộp tab (bước 5), phóng to 125–200% (bước 8).
   Bổ sung: bấm **Cuộc trò chuyện mới** khi chữ đang hiện (nhấn mạnh cho Revit 2024), **Dừng rồi gửi ngay**, dán **chữ
   lạ** có dấu `*`, `[` lẻ.

### Mục C: việc đổi tên

- `git grep -i "claude.\?revit"` ngoài các file được giữ: không còn. Test `ProjectNameTests` (7 test) chạy trên mọi
  file git theo dõi và file mới chưa add; danh sách cho phép gồm 7 file giữ nguyên cả file (`CLAUDE.md` với khối Cấu
  trúc và mục Build và test vẫn bị kiểm riêng, kế hoạch, bảng tiến độ cloud, 4 bàn giao viết trước khi đổi tên) và 2
  cụm chữ trong `docs/checklist-gd1.md` (bước gỡ bản tên cũ). Mỗi mục có lý do, đúng các chỗ được giữ ở điểm chốt
  09/12/2026 và mục 2.6. Lỗ hổng tìm được và đã bịt: file nhị phân, cách viết có nhiều ký tự ngăn (lỗi 7). Tên thư mục
  được kiểm (test `PathNames_…`), kiểu hoa thường lạ được kiểm (`Scanner_FindsOldName_InEveryCasing`), file chưa add
  được kiểm (`git ls-files --others --exclude-standard`).
- Chữ khách thấy: tab và nhóm ribbon `AIchatREVIT`, tooltip "Mở hoặc đóng khung chat AIchatREVIT.", tiêu đề bảng
  (`ChatTexts.PaneTitle`), cửa sổ Giới thiệu, mọi `TaskDialog` đều dùng `AIchatREVIT`. Chữ "Claude" còn lại trong
  `src/` (5 chỗ: "chưa nối Claude", "để Claude vẽ theo", chú thích "Claude đang vẽ tường…") đều nói về sản phẩm của
  Anthropic.
- AddInId `A0F15A4B-7FD3-47E8-B558-3B3B2B8569ED` và GUID bảng `6B0E6A8E-3C1F-4F55-9A43-2D6C3A1B7E21` giống hệt
  `origin/rvt/gd1-khung-chat` (so bằng `git show origin/rvt/gd1-khung-chat:<đường dẫn cũ>` của file `.addin` và `ChatPaneHost.cs`). AddInId đã có
  test giữ; GUID bảng nay có test giữ (lỗi 6).
- File `.addin` (`<Assembly>AIchatREVIT\AIchatREVIT.Addin.dll</Assembly>`, `FullClassName AIchatREVIT.Addin.App`),
  bước xếp bản trong `AIchatREVIT.Addin.csproj` và `out/Revit<đời>/AIchatREVIT.addin` + `out/Revit<đời>/AIchatREVIT/`
  (6 dll `AIchatREVIT.*`) khớp nhau sau khi build bốn đời. Checklist có "Bước 0. Gỡ bản tên cũ" đứng đầu (có test giữ).
- Tài liệu: lệnh build / test trong `README.md`, mục "Build và test" và khối "Cấu trúc" của `CLAUDE.md` chép ra chạy
  được trên máy cloud (đã chạy đúng các lệnh đó, kết quả ở dưới); `docs/tong-quan.md` khớp cấu trúc hiện tại.

## Đã kiểm thế nào

Máy cloud Linux, .NET SDK 10.0.405, PowerShell 7.7.1, 09/12/2026, trên commit mã `3bca816`:

| Kiểm | Kết quả |
| --- | --- |
| `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024` (xoá `bin`, `obj` trước mỗi đời) | đạt, 0 cảnh báo, 0 lỗi |
| … `RevitVersion=2025` | đạt, 0 cảnh báo, 0 lỗi |
| … `RevitVersion=2026` | đạt, 0 cảnh báo, 0 lỗi |
| … `RevitVersion=2027` | đạt, 0 cảnh báo, 0 lỗi |
| `out/Revit<đời>/` | mỗi đời có `AIchatREVIT.addin` và thư mục `AIchatREVIT/` với 6 dll `AIchatREVIT.*` |
| `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0) | **152 đạt / 152**, 0 bỏ qua (trước bước này 141) |
| `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true` (net48, net8.0, net10.0) | đạt, 0 cảnh báo, 0 lỗi |
| Parser PowerShell: `build.ps1`, `tests/AIchatREVIT.LoopbackProbe/run-as-standard-user.ps1` | 0 lỗi cú pháp |
| Thử bỏ từng phần sửa (lượt nối tiếp, markdown, theme) | đúng các test tương ứng trượt; đã khôi phục |

Test thêm (11): `ChatViewModelTests` 4, `MarkdownParserTests` 6 (một `Theory` 5 trường hợp + 1), `BuildLayoutTests` 1.
`ProjectNameTests` và `UiHygieneTests` mở rộng trong test có sẵn.

**CI Windows:** lần chạy `48191117464` trên commit `3bca816` (máy `windows-latest`, Windows 10.0.26100), kết luận
**success**, mọi bước đạt:

| Bước CI | Kết quả |
| --- | --- |
| `build.ps1` bước 1: kiểm file cấm git theo dõi | đạt |
| bước 2: build bốn đời | đạt, mỗi đời 0 cảnh báo, 0 lỗi |
| bước 3: test net48 (.NET Framework 4.8.9363) | **152 đạt / 152** (trước: 3 trượt) |
| bước 3: test net8.0 (.NET 8.0.34) | 152 đạt / 152 |
| bước 3: test net10.0 (.NET 10.0.16) | 152 đạt / 152 |
| bước 4: kiểm `out/` không có file Autodesk; chép `docs/checklist-gd1.md` thành `out/HUONG-DAN-THU.md` | đạt (lần đầu chạy tới bước này kể từ giai đoạn 1) |
| Thử mở cổng 127.0.0.1 bằng tài khoản thường | đạt: tài khoản tạm không phải admin mở được `TcpListener 127.0.0.1:0`, `HttpListener http://127.0.0.1:<cổng>/` và `http://localhost:<cổng>/` trên cả net48, net8.0, net10.0 (chạy bằng `Start-Process -Credential`) |
| Lưu artifact | `AIchatREVIT-addin-3bca81689029b4b9eeae4c21e360f59971da3f3f` (khoảng 530 KB): `Revit2024` … `Revit2027` mỗi đời `AIchatREVIT.addin` + `AIchatREVIT/`, `HUONG-DAN-THU.md`, 3 file `.trx` |

`HUONG-DAN-THU.md` trong artifact này là checklist lúc commit `3bca816`, chưa có hai mục thử thêm ở commit tài liệu sau
(bước 4 mục 8–10); bản mới nhất ở `docs/checklist-gd1.md` trên nhánh. Lần đẩy chỉ sửa tài liệu không chạy CI.

## Con số chờ chủ dự án duyệt

Không có. Bước này không đổi con số nào khách thấy. Chữ đậm trong câu trả lời nay theo độ đậm "chữ nhấn" của file
theme (SemiBold), đúng như bảng con số của giai đoạn 1 đã ghi; nếu chủ dự án muốn chữ đậm đậm hơn thì đổi
`RevitTheme.StrongFontWeight`.

Số kỹ thuật trong test (không phải duyệt): ngưỡng 3 giây cho phân tích 60 000 lần lặp chữ lạ; chờ 200 ms để chắc lượt
sau chưa gọi bên trả lời; 8 luồng × 200 mảnh trong test nhiều luồng.

## Quyết định tự chọn

1. **Sửa lớp giả trong test, không sửa khung chat** cho lỗi net48: lỗi nằm ở cách test lấy tín hiệu "đã huỷ"; khung
   chat đã đúng (kiểm giao diện trước dòng trượt đều đạt trên net48).
2. **Nối tiếp các lượt gọi bên trả lời** (lỗi 2) ngay trong view model thay vì để giai đoạn 2 tự lo: rẻ, có test, giữ
   đúng quy ước đã viết trong `IChatBackend`. Giao diện vẫn trở lại ngay khi bấm Dừng như quyết định 13 của giai đoạn 1;
   chỉ lời gọi bên trả lời của lượt sau là chờ. Đổi lại được bằng cách bỏ tham số `previousBackend`.
3. **`ResetConversation()` vẫn gọi ngay** khi bấm Cuộc trò chuyện mới (không xếp hàng sau lượt cũ), và ghi quy ước để
   giai đoạn 2 tự khoá: ít thay đổi nhất cho giai đoạn này.
4. **Bộ nhớ "không có dấu đóng" trong markdown** theo từng loại dấu, chỉ trong một dòng; chữ lạ có thể được định dạng
   khác một chút so với CommonMark ở trường hợp rất hiếm (dấu lẻ chồng chéo), đổi lại không bao giờ chậm. Định dạng
   của các ví dụ có sẵn và test cũ không đổi.
5. **Cài Mono** (`mono-runtime` từ kho Ubuntu) chỉ để tái hiện lỗi net48; không thêm gì vào dự án.

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (máy cloud Linux, không có Revit, không chạy được WPF). Giao diện WPF chỉ kiểm biên
  dịch và kiểm tĩnh bằng test.
- "Trông có giống Revit không", DPI 125–200%, phím tắt Revit có bị bắt khi gõ trong ô nhập, bộ gõ tiếng Việt, theo
  Windows khi Revit chọn "Use system setting": chỉ chủ dự án kiểm được (checklist bước 4–8).
- Test net48 và net8.0 không chạy được trên máy cloud; chỉ chạy trên CI Windows.
- Chưa chạy cả bộ test bằng Mono (trình chạy bị từ chối); bằng chứng net48 trên máy cloud chỉ là chương trình tái
  hiện nhỏ.

## Ghi chú cho giai đoạn 2

- **Luồng chữ trả lời:** mỗi lần `AppendText` khung chat phân tích lại cả câu trả lời và dựng lại toàn bộ chữ của tin
  (lỗi 8). Nếu nhận chữ từng mảnh nhỏ (vd `--include-partial-messages`), gom mảnh trước khi đẩy vào sink (vd tối đa
  khoảng 10 lần mỗi giây) hoặc sửa `ChatMessageViewModel` / `MarkdownView` chỉ dựng lại khối cuối. Nếu chỉ nhận cả khối
  chữ (mặc định của `stream-json`) thì không cần.
- **Huỷ:** hàm đăng ký huỷ chạy trên luồng giao diện của Revit khi người dùng bấm Dừng: chỉ phát lệnh kết thúc cây
  tiến trình rồi trả về, không `WaitForExit` trong đó. Khung chat đã chờ lượt cũ trả về hẳn trước khi gọi lượt mới, nên
  `RunTurnAsync` chỉ cần trả về khi tiến trình đã tắt.
- **`ResetConversation()`** có thể chạy khi lượt vừa huỷ còn đang kết thúc: khoá khi đọc / ghi mã phiên, hoặc gắn mã
  phiên vào từng lượt.
- Test mới dùng lớp giả `GatedBackend` (bên trả lời không chịu dừng) và `SingleThreadUiDispatcher` (luồng giao diện
  giả) trong `ChatViewModelTests.cs`: dùng lại được cho test của lớp nối Claude Code.
- Khi viết lớp giả có `CancellationToken.Register` + `Task.Delay(…, token)` trong `using`: đừng chỉ dựa vào hàm đăng ký
  để biết "đã huỷ" (xem mục nguyên nhân ở trên); trên .NET Framework nó có thể bị gỡ trước khi được gọi.

## Ghi chú cho giai đoạn 3

- CI lần chạy `48191117464` trả lời câu hỏi kỹ thuật (a) của giai đoạn 0 trên máy Windows của GitHub: tài khoản thường
  (không phải admin) mở được cổng `127.0.0.1` ngẫu nhiên bằng cả `TcpListener` lẫn `HttpListener` (`127.0.0.1` và
  `localhost`) trên cả ba nền. Chưa kiểm trên máy có phần mềm diệt virus / tường lửa của công ty.

## Thời gian

Khoảng 30 phút làm việc liên tục trong một phiên (09/12/2026), chưa tính thời gian chờ CI. Tốn nhất: lập luận và tái
hiện lỗi chạy đua của lệnh huỷ trên .NET Framework, chạy thử markdown với đầu vào xấu. Không xem được số token chính
xác.
