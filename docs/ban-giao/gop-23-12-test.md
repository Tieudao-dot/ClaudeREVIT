# Test độc lập bước gộp 23/12 (`rvt/tmda-gop-23-12-test`)

Tách từ `38573e3`. Không đẩy, không tag, không đổi số phiên bản, không đụng `main`. **Chưa chạy trên Windows, Revit hay Claude
Code thật.**

## Lỗi tìm được và đã sửa

| Khách gặp gì | Sửa | Test (đỏ trước khi sửa) |
| --- | --- | --- |
| Câu hỏi `ask_user` đang mở, lệnh xoá / đọc file xin xác nhận: thẻ xác nhận nằm sau câu hỏi nhưng hạn 210 giây đã chạy; khách trả lời muộn hay không trả lời thì thẻ chỉ hiện một thoáng rồi tự là "Không" | Thẻ vẫn xếp hàng như cũ; `ApprovalBroker` chỉ tính hạn trả lời từ khi các câu hỏi đứng trước nó đã xong. Chỉ kéo dài lúc chờ: Dừng, đóng khung chat, huỷ vẫn là "Không" | `GopDocLapTheTests.AConfirmationBehindAQuestion_IsNotOnTheClockUntilTheQuestionIsAnswered` (cổng ghi, đọc file; hạn thẻ 3 giây trong test) |

Đã sửa `ApprovalBroker.cs` (thêm `IApprovalQuestions`, `ApprovalRequest.IsQuestion`), `ApprovalCardViewModel.cs` (cho biết câu
hỏi nào còn chờ), `QuestionBroker.cs` (đánh dấu câu hỏi). Không đổi ai được trả lời thẻ, không đổi điều kiện "Có".

Tổng chờ tối đa một thẻ: 210 (lượt) + 210 (câu hỏi) + 210 (trả lời), bằng `ApprovalPauseBudget`, vẫn trong `ClaudeToolTimeout`.

## Test thêm

- `Gop/GopDocLapTheTests.cs`: ba nguồn thẻ, mọi thứ tự hai và ba thẻ; bấm đồng ý, nút thẻ cũ, bấm đúp, Dừng, đóng khung chat,
  bấm X, cửa sổ thẻ lỗi, Esc, huỷ.
- `Gop/GopDocLapTests.cs`: chuỗi lệnh MCP với bộ lệnh thật ở hai chế độ nạp (mọi lệnh ghi bị giữ cả khi xem trước); byte gửi ra
  stdin và tham số (có / không ảnh, lượt đầu / nối lại); lịch sử ↔ dự án nối như `HistoryHost` (đổi view, lưu, đóng bị huỷ,
  cuộc mới, đổi file, mở lại); file Word ác ý qua ba đường đọc trên luồng ngăn xếp 384 KB.
- Cấy lỗi (đổi file luôn quên quy tắc; bỏ chặn `@`; bỏ kiểm Dừng khi xếp hàng; cho nút thẻ cũ trả lời): test đỏ.

Không test cũ nào bị sửa. `build.ps1` thêm checklist mới (test `TtbTests` đòi). Đối chiếu file test với `28ca98d`, `4614402`, `3e596a4`: không mất hay nới điều kiểm nào so với nguồn.

## Ba chỗ F2 đã nới test canh (chờ chủ dự án duyệt, giữ nguyên)

| File | Trước | Sau (`3e596a4`) |
| --- | --- | --- |
| `Ux/UxAttackTests.cs` (~355) | `ChatTurnRequest` chỉ có `Preview`, `Text` | thêm `Attachments`; kèm điều kiểm mới: `TurnAttachment` kín, đúng sáu thuộc tính |
| `Tools/Lv1Tb/LvTbStaticTests.cs` (~53, ~62) | ba file được gọi `ShowDialog` | thêm `Chat/WpfAttachments.cs`; kèm điều kiểm: đúng một hộp mở file, không hộp hỏi |
| `Tools/Nc6/Nc6KiemLaiTests.cs` (~377) | chỉ `McpToken.cs` được gọi `ToBase64String` | thêm đúng một biểu thức `Convert.ToBase64String(image.ImageBytes!)` trong `AttachmentPrompt.cs` |

## Hiện trạng ghi lại, chưa sửa (cần chủ dự án quyết nếu muốn đổi)

- **`ask_user` giả được thẻ xác nhận.** Thẻ không hiện tiêu đề; trợ lý đặt được đúng câu "… Bạn đồng ý?" và nút "Đồng ý" /
  "Không" hay "Đọc" / "Không đọc". Khác biệt còn lại: thêm nút "Đóng", không có phần giải thích / danh sách. Cùng dòng nhắc
  dưới nút. Bấm vào đó chỉ gửi chữ cho trợ lý, không cấp quyền gì.
- Câu hỏi nằm sau thẻ xác nhận vẫn bị tính giờ lúc chờ (hết giờ thì "không trả lời", không phải đồng ý).
- Cửa sổ thẻ không mở được lúc hỏi đọc file: không đọc gì, nhưng trợ lý được báo "khách không đồng ý" cho cả lượt.
- `ask_user` / `record_choice` / bốn lệnh dự án không có trong lời dặn liệt kê tên của chế độ "nạp lệnh theo nhu cầu" (vẫn có
  trong `tools/list`; trợ lý phải tự tìm bằng ToolSearch). Chưa thử với Claude Code thật.
- Trần 20 triệu ký tự: không đổi việc nhập skill hợp lệ (skill dài vậy trước cũng bị từ chối), chỉ câu báo lỗi khác.

## Chỉ đọc mã, không chạy

- `HistoryHost.cs`, `ProjectHost.cs`, `McpHost.cs`, `CardWindows.cs`, XAML (phần Addin / WPF không chạy được ở đây). Binding XAML
  chỉ đối chiếu tên thuộc tính bằng script.
- Thứ tự Esc: khung chat đang có thẻ thì Esc là "Không" của thẻ (kể cả khi bảng Dự án đang mở).
- Lịch sử và dữ liệu dự án ở hai thư mục khác nhau nên xoá bên này không đụng bên kia; xuất cuộc trò chuyện và gói hỗ trợ chỉ
  lấy tin nhắn và nhật ký.

## Chưa kiểm được

Windows, net48 / net8.0 (chỉ biên dịch), WPF `DispatcherFrame` thật, Revit, Claude Code thật, bố cục ở khung 240 px.
Thử tay: `docs/checklist-gop-23-12.md`.
