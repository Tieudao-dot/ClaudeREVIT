# Bàn giao: feedback F4, bớt thông báo lúc mới vào dùng (nhánh `rvt/fb-bot-thong-bao`, 22/12/2026)

Xuất phát: `rvt/fb-cua-so-test` @ `3017958`. **Chưa chạy trên Revit thật, chưa thử với Claude Code thật.**

Lời chủ dự án: "tắt bớt các thông báo khi vừa mới vào dùng đi." Chọn bằng nút: thẻ giới thiệu, lời chào, dòng tin hệ thống,
thẻ cài / đăng nhập / skill. Khối "Bắt đầu nhanh" không được chọn nên giữ nguyên.

## Bảng kê mọi thẻ và dòng hệ thống lúc khởi động / dùng lần đầu

Số dòng tính trên commit của nhánh này, đường dẫn tính từ `src/`.

| Thẻ / dòng | Chỗ | Quyết định |
| --- | --- | --- |
| Màn hình giới thiệu | `AIchatREVIT.Addin/SafetyServices.cs:156` | Giữ: vốn chỉ hiện một lần, xem lại ở Cài đặt > Giới thiệu |
| Bước "Dữ liệu add-in gửi cho chủ plugin" (bản có quản lý thiết bị) | `SafetyServices.cs:170` | Giữ: bắt buộc, chỉ một lần |
| Thẻ lời chào (xin chào, phiên bản, bản mới) | `AIchatREVIT.Addin/ChatPaneHost.cs:195`, `AIchatREVIT.Chat/Views/ChatPane.xaml:222` | **Chỉ lần đầu trên máy** (trước: mỗi file chưa có chat, mỗi phiên) |
| Thẻ "Bắt đầu" 2 bước | `ChatPane.xaml:176`, `ChatViewModel.BatDau.cs` | **Bỏ** (không gắn nữa; mã còn, gắn lại một dòng) |
| Dòng nhắc cài / đăng nhập / gói (một câu, một nút) | `ChatPane.xaml:116` | Giữ: chỉ hiện khi không dùng được |
| Tin hướng dẫn cài lúc mở khung chat, máy chưa cài Claude Code | `ChatViewModel.cs:399` | **Bỏ** lúc mở (trùng dòng nhắc); bấm "Kiểm lại" vẫn có |
| Tin lỗi Claude Code (vd bản quá cũ) lúc mở | `ChatViewModel.cs:399` | Giữ: lỗi, không có dòng nhắc nào khác |
| Tin "Claude Code mới hơn bản đã đối chiếu" (câu đầu mỗi phiên) | trước ở `AIchatREVIT.Agent/ClaudeCode/ClaudeCodeBackend.cs` | **Bỏ**: chỉ báo tin; Cài đặt > Kiểm tra hệ thống vẫn ghi |
| Thẻ "Admin vừa thêm skill" | `ChatPane.xaml:264` | **Một dòng + nút Xem, mỗi bộ skill mới một lần** |
| Thẻ trong mục Skill vẽ (Xem, Bật) | `AIchatREVIT.Chat/Views/SkillsPanelView.xaml` | Giữ |
| Tin đầu ở chế độ thử (chưa nối bên trả lời) | `ChatViewModel.cs:919` | Giữ: bản thật không có |
| Thẻ chặn (chờ kích hoạt, khoá, hết hạn, đồng hồ, mất nối, không mã máy) | `AIchatREVIT.Chat.Core/Device/DeviceCardsViewModel.cs:250` | Giữ: bắt buộc |
| Thẻ "Bản này chưa nối máy chủ quản lý thiết bị" (bản thử) | `DeviceCardsViewModel.cs:201` | Giữ (chưa chắc, xem "Còn hỏi") |
| Thẻ sắp hết hạn, tin nhắn chủ plugin, phiên bản mới / cần cập nhật | `DeviceCardsViewModel.cs:383`, `:392`, `:406` | Giữ |
| "Lịch sử trò chuyện đã lưu của … (N tin)" khi mở file | `AIchatREVIT.Chat.Core/History/ChatHistoryController.cs:553` | Giữ (dữ liệu của khách, mã lịch sử không được sửa; xem "Còn hỏi") |
| "Khung chat đang theo file …" | `ChatHistoryController.cs:369` | Giữ (như trên) |
| "… bắt đầu cuộc trò chuyện mới: các tin ở trên chỉ để xem lại" | `ChatHistoryController.cs:548` | Giữ: khách cần biết trợ lý không nhớ |
| Không mở / lưu / xoá được lịch sử, đã bật / tắt / xoá, đổi file khi đang trả lời | `ChatHistoryController.cs:210`, `:825`, `:1030`–`:1131` | Giữ |
| Đăng nhập: cửa sổ lệnh đã mở, dán mã | `ChatViewModel.cs:419`, `ChatViewModel.CaiDat.cs:220` | Giữ: cần làm theo |
| Kết quả đăng nhập / đăng xuất (xong, lỗi) | `ChatViewModel.cs:846` | Giữ (trả lời cho nút khách vừa bấm) |
| Lỗi lượt, đã dừng | `ChatViewModel.cs:619`, `:778` | Giữ |
| Đang chờ lâu, đang thử lại, không nối được Revit, tuỳ chọn thử nghiệm không áp được | `ClaudeCodeBackend.cs:136`, `:418`, `:714`–`:736` | Giữ: cảnh báo |
| Sắp hết hạn mức, Revit bận / chưa rõ kết quả, kết nối đã dừng | `SafetyServices.cs:124`, `:239` | Giữ |
| Cửa sổ thẻ không mở được; thông báo nút Hoàn tác | `ChatViewModel.CuaSoThe.cs:15`, `ChatViewModel.HoanTac.cs` | Giữ (sau thao tác) |

## Đã làm

- Lời chào: `GreetingViewModel` nhớ bằng `FirstRunFileStore` (`settings/greeting.json`). Ghi khi khung chat đã hiện lên và thẻ
  đang hiện, hoặc khi khách bấm Đóng / gửi câu đầu. Đóng hay gửi ở một file là thôi ở mọi file.
- Thẻ skill Admin: `ChatViewModel.GonThongBao.cs`, nhớ "tên|bản nội dung" ở `settings/admin-skill-card.json`. Vào mục Skill vẽ
  là thẻ ở đầu thôi hiện. Cổng "xem rồi mới bật" nằm ở kho skill, không đổi.
- Không đụng: logic quản lý thiết bị, mã lịch sử, thư mục dự án, thẻ an toàn, `PdfHelperReader`, khối "Bắt đầu nhanh".

## Câu chữ, con số chờ chủ dự án duyệt

| Chỗ | Chữ | Tệp |
| --- | --- | --- |
| Thẻ skill Admin, một skill | `Admin thêm skill "<tên>", bạn xem trước khi bật.` | `Chat.Core/SkillTexts.cs` |
| Thẻ skill Admin, nhiều skill | `Admin thêm <n> skill, bạn xem trước khi bật.` | như trên |
| Chữ rê chuột nút Đóng lời chào | `Ẩn lời chào này. Xem lại thông tin trong Cài đặt, mục Giới thiệu.` | `Chat.Core/ChatTexts.ChaoHoi.cs` |
| Số lần hiện lời chào / một bộ skill Admin | 1 lần trên máy (hết phiên Revit đó) | |

## Quyết định tự chọn (đổi được)

- Thẻ "Bắt đầu" bỏ bằng cách không gắn: dòng nhắc đăng nhập sẵn có đã đúng "một dòng và một nút". Mất kèm: dòng "cần gói trả
  phí" trước khi đăng nhập và nút "Thử ngay" (khối "Bắt đầu nhanh" vẫn có câu mẫu).
- Thẻ một dòng không kê tên khi có nhiều skill (bấm Xem là thấy). Khung hẹp thì câu tự xuống dòng, không cắt chữ.
- Thẻ skill còn nguyên hết phiên đang mở (tới khi vào mục Skill vẽ); lần mở Revit sau mới thôi.
- Lời chào tính là "đã hiện" kể cả lúc đang nằm sau màn hình giới thiệu lần đầu.
- Skill Admin tải về khi khung chat đã đóng tạm vẫn được tính là đã nhắc (khung chat đã từng hiện trong phiên); skill vẫn
  nằm chờ xem trong mục Skill vẽ.
- Người đang dùng từ trước sẽ thấy lời chào thêm đúng một lần sau khi cập nhật.

## Còn hỏi chủ dự án

- Bản thử mỗi lần mở vẫn có thẻ "Bản này chưa nối máy chủ quản lý thiết bị" (bấm "Đã hiểu" để tắt). Có bỏ không?
- Mở file có lịch sử vẫn có dòng "Lịch sử trò chuyện đã lưu của …". Có bỏ không? (Phải sửa mã lịch sử.)

## Bài test đổi (vì hành vi đã duyệt bỏ)

| Bài | Đổi |
| --- | --- |
| `CloseHidesItForThatFileOnly` → `CloseHidesItForEveryFile_AndForGood` | Đóng một file thì file khác cũng không chào |
| `PerFile_NewFileGreets_…` → `FirstTimeOnly_AfterTheUserChats_…` | Sau câu đầu, file khác và lần mở sau không chào |
| `NotInstalled_ShowsInstallHintMessage_AndNoLogin` → `NotInstalled_ShowsOnlyTheNagAtStartup_…` | Lúc mở không thêm tin; bấm Kiểm lại mới có |
| `NewerVersion_NoticeShownOncePerSession` → `NewerVersion_AddsNoNoticeInTheChat` | Không còn tin |

Ngoài ra: `FakeDialogs`, `RecordingOpener` của `SkillsPanelViewModelTests` đổi `private` thành `internal` để test mới dùng
lại; cảnh ảnh giao diện 22 và 39 đổi từ thẻ "Bắt đầu" sang dòng nhắc đăng nhập (`22-nhac-dang-nhap`). Các test của thẻ "Bắt
đầu" (`Ux2BTests`) giữ nguyên, vẫn xanh.

## Cách kiểm

`dotnet test tests/AIchatREVIT.Tests` (4537 đạt; bài mới ở `Chat/GonThongBaoTests.cs`); build bốn đời 0 cảnh báo. Ảnh giao
diện chỉ vẽ được trên CI Windows (mới chỉ build). Thử tay theo `docs/checklist-fb-bot-thong-bao.md`.
