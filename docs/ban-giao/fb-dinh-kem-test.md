# Test độc lập: feedback F2, đính kèm ảnh và Word (nhánh `rvt/fb-dinh-kem-test`, 22/12/2026)

Xuất phát `rvt/fb-dinh-kem` @ `dd9ce59`. Nhánh này gộp đủ phần feedback: thêm `rvt/fb-cua-so-test` (`423e8d7`) và
`rvt/fb-tu-nen-test` (`20314b0`). Chỗ chồng duy nhất là danh sách checklist trong `build.ps1` (giữ cả hai).
**Chưa chạy trên Revit thật, chưa thử với Claude Code thật.**

## Lỗi tìm được và đã sửa

| Lỗi | Mức | Sửa |
| --- | --- | --- |
| File `.docx` dựng để phá (thẻ lồng rất sâu, hay chuỗi kiểu `basedOn` rất dài) làm tràn ngăn xếp: tắt cả Revit, mất phần chưa lưu. Có cả ở đường thêm skill từ Word (lỗi có từ trước) | cao | `DocxReader`: từ chối thẻ lồng quá 256 mức; chuỗi kiểu chỉ theo 64 mức |
| Mở lại cuộc trò chuyện khác của cùng file thì file chờ gửi vẫn còn, sẽ đi theo tin của cuộc đó | vừa | màn hình đổi sang cuộc khác thì bỏ file chờ; đổi file dự án vẫn báo như cũ |
| Lượt có ảnh bị Dừng khi chưa có trả lời: phiên chuyển sang bản chép dở trong khi file được trả về ô nhập; bản chép chưa kịp ghi thì lượt sau mất mạch trò chuyện | vừa | trở về phiên trước lượt ngay khi Dừng |
| Lượt có ảnh hỏng vì hạn mức, đăng nhập… (chưa làm được gì) cũng giữ bản chép phiên | vừa | trở về phiên trước lượt với mọi loại lỗi |
| Trả file sau lỗi có thể vượt tổng 80 000 ký tự chữ tài liệu | thấp | vượt thì không trả, báo đính kèm lại |
| Tên file dài cắt đôi một ký tự (emoji) | thấp | cắt trọn ký tự |

## Ba test canh đã nới, nay thu hẹp

- `UxAttackTests`: trước `dd9ce59`, `ChatTurnRequest` chỉ có `Preview`, `Text`. Người viết thêm `Attachments` vào danh sách.
  Nay kiểm thêm: đúng kiểu `IReadOnlyList<TurnAttachment>`, lớp đóng, chỉ có `FileName`, `ImageBytes`, `IsImage`,
  `MediaType`, `Text`, `Truncated`.
- `LvTbStaticTests`: người viết cho cả file `WpfAttachments.cs` được gọi `ShowDialog`. Nay file đó chỉ được đúng một
  `ShowDialog` của `OpenFileDialog`; không `MessageBox`, `TaskDialog`, cửa sổ riêng.
- `Nc6KiemLaiAnhTests`: người viết miễn cả `AttachmentPrompt.cs` khỏi lệnh cấm `ToBase64String`. Nay chỉ bỏ qua đúng một
  biểu thức `Convert.ToBase64String(image.ImageBytes!)`, một lần; chỗ đổi base64 khác trong file vẫn đỏ.

## Đối chiếu tài liệu (đọc 22/12/2026)

- Có ghi: `--input-format text|stream-json`, `--fork-session` (dùng với `--resume`), `client_composed` (không mở `@`, không
  chạy `/`, từ 2.1.248), dạng `SDKUserMessage` (của Agent SDK), stdin tối đa 10 MB, API tối đa 32 MB mỗi yêu cầu và Claude
  Code bỏ ảnh cũ rồi thử lại khi quá.
- Suy ra, chưa chứng minh: dòng lệnh `claude -p` nhận đúng dạng dòng JSON của Agent SDK; `client_composed` có tác dụng với
  dòng JSON tự viết; `--fork-session` chạy cùng `stream-json`; giới hạn 10 MB áp cho stream-json (lượt lớn nhất khoảng
  8,6 MB).

## Còn lại, chưa sửa

- Ảnh ở lại trong phiên Claude Code và gửi lại mỗi lượt; cuộc dài nhiều ảnh dựa vào việc Claude Code tự bỏ ảnh cũ. Quá 20
  ảnh thì giới hạn mỗi cạnh là 3000 px (ảnh gửi đi tối đa 2000 px).
- Nếu Claude Code báo ảnh hỏng dưới dạng câu trả lời thường (không đánh dấu lỗi) thì bản chép phiên có ảnh đó được giữ.
- "Làm lại câu trước" và "Lưu mẫu câu" sau khi mở lại lịch sử lấy cả dòng "Đính kèm: …" (không kèm file).
- Đóng một file khi lượt đang chạy rồi mở file khác được Revit cấp trùng mã nội bộ: dựa vào việc màn hình đổi nội dung để bỏ
  file chờ; hai file đều chưa có câu nào thì không nhận ra.
- Phiên Claude Code trên máy khách giữ ảnh và chữ tài liệu; lượt có ảnh tạo thêm một bản chép.
- WPF (giải mã, xoay, dán, kéo thả, giao diện) chỉ build, chưa chạy.
- Con số kỹ thuật mới: 256 mức lồng thẻ, 64 mức kiểu (khách không gặp với file Word thường).

## Test

- Thêm `Chat/AttachmentGuardTests.cs` và ba bài trong `Agent/AttachmentSendTests.cs`; không bỏ, không nới test nào.
- Cấy lỗi (bỏ từng bản sửa, thêm một chỗ đổi base64): test đỏ; bỏ giới hạn độ sâu thì tiến trình test sập vì tràn ngăn xếp.
- `dotnet test tests/AIchatREVIT.Tests` (net10.0) sau khi gộp: 4607/4607 đạt.
- Build add-in Revit 2024, 2025, 2026, 2027: 0 cảnh báo, 0 lỗi.
