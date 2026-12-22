# Bàn giao TM4: giao diện thư mục dự án

Nhánh `rvt/tmda-4-giao-dien`, tách từ `63b7c4d`. **Chưa chạy trên Windows, Revit hay Claude Code thật**; XAML mới chỉ biên
dịch, chưa dựng lên lần nào.

## Tiến độ

Đã làm cả bảy việc (nút và bảng Dự án, quy tắc, dòng "Dự án" và công tắc, thẻ ý, thẻ hai bản lệch, hỏi sau "Lưu thành").
Còn: test độc lập, CI, chụp ảnh trên Windows, chủ dự án thử tay.

## Mã

| Chỗ | Việc |
| --- | --- |
| `Chat.Core/ViewModels/ProjectPanelViewModel.cs` | Mọi việc của bảng và thẻ; `IProjectIdeaSink` |
| `Chat.Core/ViewModels/ProjectCards.cs` | Dòng dự án, quy tắc, file nhập, thẻ ý, thẻ lệch, thẻ lưu thành |
| `Chat.Core/ViewModels/ChatViewModel.DuAn.cs` | Gắn bảng vào khung chat (một lúc một bảng, Esc) |
| `Chat.Core/ChatTexts.DuAnGiaoDien.cs` | Mọi chữ mới |
| `Chat/Views/ProjectButton`, `ProjectArea`, `ProjectPanelView` | Vỏ WPF |
| `Chat/WpfProjectFolderPicker.cs` | Hộp chọn thư mục của Windows (COM `IFileOpenDialog`) |
| `Addin/ProjectHost.cs`, `HistoryHost.cs`, `ChatPaneHost.cs` | Nối file đang mở, "Lưu thành", nơi hiện thẻ ý |
| `tests/.../Projects/ProjectPanelTests.cs`, `tests/AIchatREVIT.UiSnapshot/ProjectScenes.cs` | Test view model; ba cảnh ảnh |

`ApprovalBroker.cs`, `SafetyServices.cs`, `ApprovalCardViewModel.cs` không sửa; thẻ ý và thẻ lệch không đi qua cổng an toàn.

## Con số chờ chủ dự án duyệt

| Số | Dùng ở đâu | Khách thấy gì | Vì sao |
| --- | --- | --- | --- |
| 10 | `ProjectLimits.MaxPendingIdeaCards` | Đang có 10 thẻ ý chưa xử lý thì thẻ thứ 11 không hiện (trợ lý được báo "chưa hiện được") | Chặn thẻ chất đống |

## Vị trí nút và câu chữ chờ duyệt

**Nút:** hình thư mục, trên thanh trên cùng, ngay trước nút Cài đặt. Khung hẹp nút vẫn ở trên thanh (chữ "Cuộc mới" co lại
trước), **không** chuyển vào "Thêm ▾": hai test cũ (`UiHygieneTests.Toolbar_…`, `Ux3BTests.Toolbar_…`) khoá đúng danh sách nút
của thanh và của "Thêm ▾". Nút nằm bên trong `SettingsBar` nên không đụng hai test. Muốn đưa vào "Thêm ▾" thì phải sửa hai
test đó: cần chủ dự án đồng ý.

| Chỗ | Chữ |
| --- | --- |
| Toàn bộ chữ của bảng, thẻ, lỗi | `src/AIchatREVIT.Chat.Core/ChatTexts.DuAnGiaoDien.cs` (chờ duyệt cả file) |
| Trợ giúp | Dự án: gắn file Revit với thư mục hồ sơ, đọc tài liệu rồi giữ quy tắc chung cho cả dự án (bấm nút hình thư mục). |

## Quyết định tự chọn

1. Ô tick của ý và của file nhập mặc định **bỏ trống**: khách tự chọn.
2. Xoá quy tắc, gỡ dự án, lấy lại danh sách: hỏi hai bước ngay trong bảng, không dùng thẻ của cổng an toàn.
3. Đóng bảng giữa lúc đang kiểm thư mục: việc vẫn chạy tiếp và tạo dự án; mở lại thấy kết quả.
4. Đang sửa quy tắc thì không cho chuyển hay tạo dự án, để không mất chữ.
5. Kiểm hai bản lệch khi: đổi sang file thuộc dự án, mở bảng, chọn dự án, sau khi lưu / nhập / thêm ý. Không kiểm theo từng
   tin chat.
6. Kết quả của thẻ hiện ở một dòng phía trên khung chat (nút Đóng), không dùng dòng báo của lượt chat vì dòng đó chỉ hiện khi
   có lượt.
7. Thẻ lưu thành chỉ gắn khi file cũ vẫn thuộc đúng dự án ghi trên thẻ.
8. Bảng và thẻ nằm trong vùng thẻ ghim: cao tối đa 40 % khung chat, dài hơn thì cuộn.

## Chưa kiểm được

- XAML chạy thật (lỗi buộc dữ liệu, tài nguyên, bố cục 240 px, sáng / tối): chỉ biết khi CI chụp ảnh hoặc thử trên Revit.
- Hộp chọn thư mục (COM) trên Windows thật, cả ba nền.
- Sự kiện "Lưu thành" của Revit; thứ tự với đổi view.
- Ô tick (`CheckBox`) không có style riêng: ô vuông theo Windows, chữ theo theme (giống chỗ đang có).
- Trình đọc màn hình; thứ tự Tab.
- Bảng Dự án dài trong vùng 40 % có dễ dùng không.

## Cách test

`dotnet test tests/AIchatREVIT.Tests --filter FullyQualifiedName~ProjectPanelTests`.
