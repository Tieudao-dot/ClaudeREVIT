# Bàn giao test: chặn `@đường-dẫn` (`rvt/fb-chan-file-mention-test`)

Ngày 22/12/2026. Test `rvt/fb-chan-file-mention` @ `2112c74` bằng agent chưa viết phần này.
**Chưa chạy trên Revit thật, chưa chạy Claude Code thật.**

## Thay đổi ở bước test

- **Bỏ lớp `permissions.blockReadsOutsideWorkingDirectories`** (quyết định của luồng chính). `--settings` và
  `LineReaderAndCommandLineTests` trở lại đúng bản gốc. Cách thử trước khi thêm lại: `fb-chan-file-mention.md`.
- **Lớp tách `@`, vá các dạng lọt khi `@` đứng liền sau chữ / số ASCII** (tài liệu không nói lần nhắc phải đứng đầu từ):
  `x@sub/../../etc/passwd`, `x@file:///etc/passwd`, `x@$HOME/a`, `x@%USERPROFILE%/a` trước đây giữ nguyên, nay bị tách.
  Đây là gia cố phòng ngừa: chưa biết Claude Code có mở các dạng này không.
- Coi `＠`, `﹫` như `@` (cũng là phòng ngừa).
- Thêm test: các dạng trên; thư điện tử không bị đổi; qua cả khung chat (màn hình giữ chữ gõ, claude nhận chữ đã tách);
  chỉ có một đường đưa lời khách vào stdin của claude.

## Đã rà

- Mọi lần chạy `claude` (chat, `--version`, `auth status / login / logout`, hỏi gói / model, trình cài PowerShell) đều nhận
  `CLAUDE_CODE_DISABLE_FILE_MENTIONS=1`. Trình cài Inno Setup không chạy `claude`.
- Lời khách (gõ tay, mẫu câu, gợi ý, tin chờ, "Tiếp tục việc dở", nháp skill, câu báo hoàn tác) đều qua
  `ChatViewModel.StartTurn` → `ClaudeCodeBackend` → `FileMentionGuard` rồi mới tới stdin. Yêu cầu `initialize` là chuỗi cố định.
  Lời dặn hệ thống (`RevitRules.Text`) cố định trong mã. Kết quả lệnh MCP không phải lời gửi.

## Cấy lỗi (đều đỏ)

Bỏ biến; bỏ lời gọi lớp tách; bỏ `Environment` ở từng chỗ chạy (trình cài, `--version`, đăng nhập, hỏi model, lượt chat);
bỏ từng quy tắc mới (`＠﹫`, `/..`, `//`, `$ %`, `\`).

## Kiểm

- `dotnet test` net10.0: 4499/4499 đạt.
- Build bốn đời: xem cuối file.

## Chưa kiểm được

Claude Code thật (ngữ pháp `@`; `@ đường-dẫn` có dấu cách không được mở), Revit thật. Trên Claude Code dưới 2.1.299 chỉ còn
lớp tách `@`. Phiên cũ nối lại bằng `--resume` giữ nội dung đã đính từ trước.

## Kết quả build

Bốn đời 2024, 2025, 2026, 2027: 0 cảnh báo, 0 lỗi. Test biên dịch được trên ba nền (`-p:AllTestFrameworks=true`).
CI: xem trang Actions của nhánh.
