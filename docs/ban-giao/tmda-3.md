# Bàn giao TM3: lệnh cho trợ lý, thẻ hỏi trước khi đọc, áp dụng quy tắc

Nhánh `rvt/tmda-3-lenh`, tách từ `2f2f941`. Chưa có bảng "Dự án" hay thẻ chọn ý (TM4): khách chưa tạo được dự án nên
chưa thấy gì mới. **Chưa chạy trên Windows, Revit hay Claude Code thật.**

## Mã

| Chỗ | Việc |
| --- | --- |
| `Chat.Core/Projects/ProjectToolProvider.cs` | Bốn lệnh MCP và lớp "đọc quy tắc trước khi vẽ" |
| `Chat.Core/Projects/ProjectSession.cs` | File đang mở, lượt chat, quy tắc đã đọc, dòng mục lục (`ProjectChatBackend`) |
| `Chat.Core/Projects/ProjectReadConsent.cs` | Thẻ hỏi, qua `ApprovalBroker` |
| `Chat.Core/Projects/ProjectIdeas.cs` | Mô hình ý, `IProjectIdeaSink`, `AddToRules` |
| `Chat.Core/ChatTexts.DuAn.cs` | Mọi chữ tiếng Việt mới |
| `Addin/ProjectHost.cs` | Nối vào MCP, khung chat, lịch sử |
| `Tools.Core/ApprovalBroker.cs` | `Ask` nhận cách kiểm khung đang hiện và token huỷ; chờ lượt thẻ không chặn cứng luồng giao diện |
| `Agent` | `ClaudeCodeBackend.ConversationChanged`, `ChatTurnRequest.WithText`, một đoạn trong `RevitRules` |

## Lệnh

`list_project_files {page?}`, `read_project_files {list_id, numbers, full_check?}` hoặc `{cursor}`,
`propose_project_ideas {list_id, ideas:[{text, file, where?}]}`, `read_project_rules {rule?, part?}`. Chỉ có trong
`tools/list` khi file đang mở thuộc dự án.

## Cách áp dụng quy tắc

- Mỗi lượt: một dòng tiếng Anh đầu lời gửi (tên dự án, tên và độ dài từng quy tắc), qua `FileMentionGuard`.
- Lệnh ghi mô hình (mọi lệnh không chỉ-đọc, trừ `export_*`) bị trả lại tới khi `read_project_rules` đã trả hết mọi
  phần của bản mới nhất. Tính lại khi: quy tắc đổi, cuộc trò chuyện mới hay mở lại cuộc khác, đổi file, đổi dự án.
- Dữ liệu dự án hỏng, quy tắc hỏng: vẽ bình thường, một dòng báo. Tắt cả lớp: `ProjectLimits.RequireRulesBeforeDrawing`.

## Quyết định tự chọn (chờ chủ dự án xem)

1. Giới hạn 20 / 100 file tính cho cả một tin chat (cộng dồn các thẻ), không chỉ một thẻ.
2. `full_check` do trợ lý đặt theo lời khách; thẻ vẫn nêu đủ số file và tên.
3. Khách từ chối thì cả lượt đó không hiện thẻ đọc nữa.
4. Mốc 300 000 ký tự do add-in chặn bằng một thẻ nữa, không dựa vào việc trợ lý chịu hỏi.
5. Thẻ đọc không tự mở khung chat đang đóng (đóng là không đọc).
6. Lệnh xuất file không bị lớp quy tắc chặn.
7. Liệt kê không hỏi (chỉ tên file, như kế hoạch mục 4).
8. Đề xuất ý chỉ nhận file đã đọc trong cuộc trò chuyện này.
9. Một lần gọi đọc trả tối đa khoảng 20 000 ký tự và không bắt đầu file mới sau 60 giây.
10. Chế độ "nạp lệnh theo nhu cầu": không đánh dấu nạp sẵn bốn lệnh mới; trợ lý tự tìm (chờ thử thật).

## Câu chữ chờ duyệt

| Chỗ | Chữ |
| --- | --- |
| Thẻ hỏi | Mình sắp đọc N file trong thư mục dự án «tên». Nội dung các file này sẽ được gửi đi để phân tích, giống như tin nhắn bạn gõ. |
| Thẻ đọc tiếp | Mình đã đọc khoảng N ký tự. Đọc tiếp M file còn lại trong thư mục dự án «tên»? Nội dung sẽ được gửi đi để phân tích, giống như tin nhắn bạn gõ. |
| Nút | Đọc / Không đọc |
| Dòng danh sách trên thẻ | 1. thư-mục/tên file (12 KB) |
| Dòng báo | Mình chưa mở được dữ liệu dự án, nên lần này mình vẽ mà không kèm quy tắc dự án. |
| Dòng báo | Mình không đọc được quy tắc dự án «tên», nên quy tắc này chưa được áp dụng. |
| Dòng trạng thái (tên lệnh) | Xem danh sách file dự án / Đọc file dự án / Đề xuất ý từ tài liệu / Đọc quy tắc dự án |
| Trong file quy tắc | - ý (Nguồn: file, trang; kiểm lại số liệu với bản gốc) |

## TM4 cần cắm

- `ProjectHost.Session.IdeaSink`: `Offer` gọi trên luồng nền, trả ngay; khách bấm thì gọi `ProjectIdeas.AddToRules`
  (luồng nền), `ProjectIdea.WithText` khi khách sửa chữ.
- Sau khi tạo / gắn / gỡ dự án, `BindSaveAs`, bật tắt công tắc: phiên tự đọc lại ở lần gọi sau, không cần báo.
- Dùng `session.Store`, `session.Rules` thay vì tạo kho mới. `Check` / `Resolve` và thẻ hai bản lệch chưa nối.
- Dòng "Dự án: tên" và công tắc: danh tính file lấy từ `HistoryHost`.

## Cách test

`dotnet test tests/AIchatREVIT.Tests` (`--filter FullyQualifiedName~ProjectToolTests`). `NghiemThuRig` thêm hai tham số
tuỳ chọn `wrapTools`, `wrapBackend`; không sửa điều test cũ kiểm, không thêm mục vào danh sách cho phép nào.

## Chưa kiểm được

Claude Code thật (thời gian chờ lệnh, giới hạn độ dài kết quả lệnh, có nghe lời dặn hay không, chế độ nạp theo nhu
cầu); Revit thật (thẻ hỏi trong lúc lệnh vẽ cũng đang chờ thẻ, `Dispatcher` kiểm khung đang hiện, sự kiện đổi file);
net48 chỉ biên dịch.
