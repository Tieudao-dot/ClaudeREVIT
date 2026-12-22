# Bàn giao: đính kèm ảnh và Word theo tin (feedback F2, `rvt/fb-dinh-kem`)

Ngày 22/12/2026. Xuất phát `661343b`. **Chưa chạy Claude Code thật, chưa chạy Revit thật, CI không tự chạy cho tên nhánh
này** (ảnh giao diện và phần WPF mới chỉ build, chưa vẽ).

## Đã làm

- Nút "Đính kèm file", kéo thả vào khung chat, Ctrl+V ảnh chụp màn hình (hoặc file chép trong Explorer). Chỉ PNG, JPG,
  .docx; loại xét theo nội dung; PDF bị từ chối kèm lời giải thích.
- Ảnh: đọc kích thước từ đầu file trước khi giải mã; thu nhỏ, xoay theo hướng chụp, mã hoá lại (`WpfImagePreparer`), sau
  giao diện `IImagePreparer`.
- Word: `DocxReader` sẵn có (thêm tham số giới hạn cỡ; skill giữ giới hạn cũ). Chữ đặt giữa hai dòng đánh dấu có mã ngẫu
  nhiên, ghi rõ là dữ liệu, không phải lời dặn; cả khối đi qua `FileMentionGuard`.
- Tin không có ảnh: dòng lệnh và stdin y như trước (có test so từng byte). Tin có ảnh: thêm `--input-format stream-json`,
  và `--fork-session` khi nối phiên; stdin là một dòng JSON có `client_composed: true`. Công cụ có sẵn vẫn tắt, không thêm
  `--allowedTools`, thư mục làm việc không đổi.
- Lượt có ảnh hỏng khi chưa có chữ hay lệnh nào: trở về phiên trước lượt đó; lỗi nhắc "image" / "input-format" thì hiện câu
  riêng.
- File chờ gửi: giữ khi bị thẻ xác nhận chặn; trả lại khi lượt lỗi hay bị Dừng mà chưa có gì trả về; bỏ khi "Cuộc trò
  chuyện mới" hay đổi file dự án; tin chờ mang theo file và không tự gửi sang file khác.
- Lịch sử: không sửa mã lịch sử; tin của khách thêm dòng "Đính kèm: tên…".

## Tài liệu đã đọc (22/12/2026)

| Trang | Ghi rõ | Suy ra |
| --- | --- | --- |
| <https://code.claude.com/docs/en/cli-reference> | `--input-format` (text, stream-json) cho chế độ `-p`; `--fork-session` dùng cùng `--resume`; `--replay-user-messages` cần stream-json | Trang không tả dạng dòng JSON vào |
| <https://code.claude.com/docs/en/agent-sdk/streaming-vs-single-mode> | Tin `{"type":"user","message":{role, content:[text, image base64]},"parent_tool_use_id":null}` | Đây là ví dụ của Agent SDK; dùng cho dòng lệnh là suy ra |
| <https://code.claude.com/docs/en/agent-sdk/typescript> | `client_composed: true`: không mở `@path`, không chạy `/`; 2.1.248+ | Áp cho JSON tự viết là suy ra |
| <https://code.claude.com/docs/en/agent-sdk/troubleshooting> | Ảnh thiếu `source` thì thành ghi chú, không lỗi | |
| <https://code.claude.com/docs/en/headless> | stdin chữ tối đa 10 MB | Áp cho stream-json là chưa rõ: add-in giữ dưới 10 MB (5 × 1,2 MB trước base64) |
| <https://code.claude.com/docs/en/changelog> | 2.1.89 – 2.1.122 sửa lỗi ảnh gửi qua SDK; 2.1.284 ảnh hỏng không còn làm sập | |
| <https://platform.claude.com/docs/en/build-with-claude/vision> | 10 MB base64 mỗi ảnh (Bedrock 5 MB), tối đa 8000 px; PNG, JPEG, GIF, WebP | |

**Phiên bản tối thiểu:** giữ 2.1.248 (đã mới hơn các bản sửa đường ảnh và đủ `client_composed`). Bản dưới 2.1.284 xử lý ảnh
hỏng kém hơn; add-in đã mã hoá lại ảnh nên khó gặp.

## Câu chữ, con số chờ chủ dự án duyệt

Con số ở `Chat.Core/Attachments/AttachmentLimits.cs`; chữ ở `Chat.Core/ChatTexts.DinhKem.cs` (câu báo ảnh bị từ chối ở
`Agent/ClaudeCode/AgentTexts.cs`, lời đóng khung tài liệu gửi mô hình ở `AttachmentPrompt.cs`).

| Con số | Giá trị | Ghi chú |
| --- | --- | --- |
| File mỗi tin | 5 | chủ dự án chốt |
| Cỡ mỗi file ảnh, Word | 10 MB | chủ dự án chốt |
| Cạnh dài ảnh gửi đi | 2000 điểm ảnh | |
| Cỡ ảnh sau mã hoá lại | 1,2 MB | |
| Ảnh gốc từ chối | cạnh > 20000 hoặc > 50 triệu điểm ảnh | |
| Chữ mỗi file Word / mỗi tin | 40 000 / 80 000 ký tự | có báo khi cắt |
| Giải nén tối đa một file Word | 30 MB | chỉ tính phần chữ được đọc |
| Tên file hiện | 80 ký tự | |

| Chỗ | Câu |
| --- | --- |
| Nút | "Đính kèm file" |
| Rê chuột | "Đính kèm ảnh (PNG, JPG) hoặc file Word (.docx) vào tin này. Bạn cũng có thể kéo file vào khung chat, hoặc dán ảnh chụp màn hình bằng Ctrl+V." |
| Hộp chọn file | "Chọn ảnh hoặc file Word để đính kèm"; "Ảnh và Word"; "Mọi file" |
| Khi có file (chủ dự án chốt) | "File đính kèm được gửi tới máy chủ mô hình cùng tin nhắn." |
| Chưa gõ chữ | "Gõ thêm lời nhắn rồi bấm Gửi." |
| Đang đọc | "Mình đang đọc file đính kèm…" |
| Nhãn file | "Ảnh: <tên>"; "Word: <tên>"; "(đã cắt bớt)"; nút "Bỏ" ("Bỏ file <tên>") |
| Trong tin | "Đính kèm: <các tên>"; ảnh dán tên "ảnh dán 1.png" |
| Tin chờ | "(kèm N file)" |
| Quá số file | "Mỗi tin đính kèm tối đa 5 file." |
| Quá cỡ | "File <tên> lớn quá 10 MB nên mình chưa đính kèm." |
| PDF | "Mình chưa đọc được PDF (<tên>). Bạn gửi ảnh PNG, JPG hoặc file Word (.docx) nhé." |
| Loại khác | "Mình chỉ nhận ảnh PNG, JPG và file Word (.docx), chưa nhận <tên>." |
| Ảnh | "Ảnh <tên> có kích thước quá lớn. Bạn thu nhỏ rồi gửi lại nhé."; "Mình không mở được ảnh <tên>. File có thể bị hỏng." |
| Word | "Mình không đọc được file Word <tên>. File có thể bị hỏng hoặc quá lớn."; "File Word <tên> không có chữ (mình chỉ đọc chữ, không đọc hình trong đó)."; "File <tên> dài quá nên mình chỉ lấy phần đầu."; "Các file Word trong tin này đã dài tối đa nên mình chưa đính kèm <tên>." |
| Đọc hụt | "Mình không đọc được file <tên>. Bạn đóng chương trình đang mở file rồi thử lại." |
| Đổi file | "Bạn đã chuyển sang file khác nên mình bỏ file đính kèm chưa gửi." |
| Trả lại | "Mình giữ lại file đính kèm để bạn gửi lại."; "File đính kèm của tin đó chưa được gửi. Bạn đính kèm lại nhé." |
| Ảnh bị từ chối | "Mình chưa gửi được ảnh này. Bạn thử ảnh khác hoặc gửi tin không kèm ảnh. Nếu ảnh nào cũng vậy, hãy cập nhật Claude Code: mở PowerShell rồi chạy `claude update`." |

## Quyết định tự chọn

- Phải gõ chữ mới gửi được (không gửi tin chỉ có file): giữ nguyên luật nút Gửi.
- `--fork-session` cho lượt có ảnh, để ảnh bị từ chối không làm hỏng phiên cũ.
- Ảnh PNG giữ PNG khi đủ nhỏ (chữ trong ảnh chụp màn hình nét hơn), còn lại JPEG.
- Ba test canh được nới đúng một chỗ mỗi cái vì tính năng mới (không tắt test): `UxAttackTests` (lượt gửi có thêm
  `Attachments`), `LvTbStaticTests` (thêm hộp mở file của Windows), `Nc6KiemLaiAnhTests` (ảnh khách tự đính kèm được đổi
  base64 ở `AttachmentPrompt.cs`; ảnh view vẫn chỉ ở `McpTools`).

## Chưa kiểm được, giới hạn

- Claude Code thật: dạng tin ảnh qua stdin, `--fork-session` cùng stream-json, `client_composed`, câu báo lỗi ảnh thật.
- WPF: giải mã, xoay, dán, kéo thả, giao diện (chỉ build trên Linux).
- Claude Code tự giữ bản ghi phiên (có ảnh và chữ tài liệu) trên máy khách; lượt có ảnh tạo thêm một bản chép phiên.
- Đổi file lúc trợ lý đang trả lời rồi mới đính kèm: file tính theo dự án cũ, xong lượt thì bị bỏ kèm câu báo.
- Lịch sử không gắn (khung chat dựng lỗi phần này) thì không nhận ra đổi file.
- "Làm lại câu trước" chỉ điền lại chữ, không đính kèm lại file.
- Trang dữ liệu trong bộ cài và lời bước dữ liệu thiết bị không đổi.

## Chạy test

```
dotnet test tests/AIchatREVIT.Tests -c Release
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 -p:EnableWindowsTargeting=true   # 2025, 2026, 2027
```
