# Khảo sát tính năng "Gửi ngay"

Ngày khảo sát: 15/12/2026. **Chưa viết mã.** Đây là tài liệu để thread làm sau dùng; việc làm là một việc riêng, sau UX 2.

## 1. Khách thấy gì

Khách đang để Claude làm một việc dài (việc A). Khách nhớ ra một việc gấp (tin B) và muốn chen vào ngay.

Hiện nay khách chỉ có hai cách: bấm Dừng (việc A bị bỏ, phải gõ lại), hoặc để tin B chờ (tối đa 1 tin, tự gửi khi việc A xong, hết hạn sau 10 phút).

"Gửi ngay" làm như sau:

1. Khách gõ tin B, bấm nút **Gửi ngay**.
2. Khung chat hiện dòng "Đang tạm dừng việc trước để làm tin của bạn…". Lệnh Revit đang chạy dở được chờ cho xong (tối đa 30 giây), không bị cắt ngang.
3. Claude làm tin B.
4. Xong B, add-in tự gửi một tin nhắc Claude làm tiếp việc A, khung chat hiện dòng "Đang làm tiếp việc trước: <tin A rút gọn>".
5. Claude kiểm tra mô hình hiện tại và chỉ làm phần còn thiếu của việc A. Phần đã vẽ xong được giữ nguyên, không vẽ lại.

Bấm Hoàn tác thì lùi từng tin riêng (B trước, rồi A), không lùi gộp.

## 2. Chủ dự án đã chốt (15/12/2026)

- Tự làm tiếp việc cũ sau khi xong tin chen.
- Chờ lệnh Revit đang dở tối đa 30 giây rồi mới tạm dừng.
- Giữ phần đã xong, chỉ làm phần còn thiếu.
- Ngưỡng 50 phần tử hỏi lại tính cộng dồn cả việc cũ, việc chen và phần làm tiếp.
- Hoàn tác lùi từng tin riêng.
- Làm thành việc riêng SAU UX 2, trên nhánh riêng, đủ trình tự (thread làm, sub-thread test, vì chạm cổng an toàn và hoàn tác).
- Phải thử với Claude Code thật trước khi tin cậy.

## 3. Hiện trạng

- Mỗi tin chạy một tiến trình `claude -p` riêng, stdin đóng; các tin nối phiên bằng `--resume` (`ClaudeCommandLine.ForTurn`).
- Dừng (`ChatViewModel.Stop()`): `ToolProgressHub.RequestCancel` (hoàn tác Transaction của lệnh đang dở) + `KillTree` + từ chối thẻ đang mở + trả tin chờ về ô nhập.
- Tin chờ (U1, `ChatViewModel.HangCho.cs`): tối đa 1 tin, tự gửi khi lượt xong, hết hạn 10 phút.

## 4. Các cách làm đã xét

Nguồn đọc 15/12/2026: `code.claude.com/docs/en/headless`, `/docs/en/agent-sdk/streaming-vs-single-mode`, `/docs/en/agent-sdk/typescript`. `claude --version` là 2.1.347; `--help` có `--input-format stream-json`, `--replay-user-messages`, `--fork-session`.

**Cách A (chọn): dừng rồi nối phiên.** Bấm "Gửi ngay" thì dừng lượt A, chạy tin B bằng `--resume`, B xong thì add-in tự gửi lượt C với một câu cố định kèm danh sách lệnh A đã xong (lấy từ "Việc đã làm" U11, do add-in viết, không do Claude kể). Điều chưa chắc: tài liệu headless nói SIGTERM để lượt dang dở, lệnh MCP dở có thể là `tool_use` không có `tool_result`; **phải thử thật**. Cờ `CLAUDE_CODE_RESUME_INTERRUPTED_TURN` chưa kiểm.

**Cách B (đi kèm A): chờ lệnh đang chạy.** Chờ `ToolProgressHub` báo hết lệnh đang chạy (tối đa 30 giây) rồi mới `KillTree`. Hết hạn thì huỷ như Dừng. Lệnh vừa gửi sang Revit vẫn chạy nốt.

**Cách C (không chọn): gửi tin giữa lượt qua stdin kiểu stream-json.** Tài liệu nói tin tới sau khi các lệnh đang gọi xong, Claude có thể gộp trả lời; có `interrupt` / `still_queued`. Phải đổi backend sang tiến trình sống lâu, công gấp 3 đến 4 lần, và không bảo đảm "làm xong tin chen rồi mới quay lại".

**Cách D (không chọn): chỉ đẩy tin lên đầu hàng chờ.** Không đúng ý, vì không chen vào việc đang chạy.

## 5. Rủi ro và cách xử lý

| Rủi ro | Xử lý đề xuất |
| --- | --- |
| Phần A đã tạo vẫn còn, Claude làm lại thì tạo trùng | Câu gửi lượt C kèm danh sách việc đã xong và dặn "không tạo lại phần đã có" |
| `SafetyPolicy.BeginTurn` đặt lại ngưỡng cộng dồn và trần xuất / nạp family / ảnh mỗi lượt, nên chen sẽ làm khách vượt ngưỡng mà không bị hỏi | Sửa `GuardedChatBackend` / `SafetyServices.Guard` để A + B + C tính chung một việc |
| Thẻ xác nhận đang mở | `CanQueue` đã chặn khi `IsApprovalPending`; bấm Gửi ngay lúc thẻ mở thì chặn (không tự đồng ý) |
| `UndoLedger` đánh dấu theo lượt (`MarkTurnStart`) | Thành 3 nhóm; chốt lùi từng tin riêng |
| Nhật ký lệnh | Thêm một dòng mốc "chen", không tham số |
| Thẻ "Đã tạo" mỗi lượt | Mỗi lượt vẫn hiện thẻ của riêng nó |
| Lượt chưa có mã phiên (`_sessionId`) | Không cho chen (không nối phiên được) |
| Bấm Gửi ngay chồng nhau | Chặn bấm chồng |
| Đang hoàn tác | Chặn Gửi ngay (như Gửi thường) |

## 6. Con số đề xuất (chờ duyệt theo quy tắc "Con số")

Để ở `Ux2BLimits` hoặc một file giới hạn mới, một chỗ dễ đổi.

| Con số | Đề xuất | Khách thấy gì |
| --- | --- | --- |
| Số lần chen mỗi việc | 1 | Đã chen một lần thì nút Gửi ngay tắt cho tới hết việc |
| Chờ lệnh đang chạy | 30 giây | Dòng "Đang tạm dừng…" tối đa 30 giây; quá thì huỷ như Dừng |
| Tin chờ hết hạn | 10 phút (giữ nguyên U1) | Không đổi |

## 7. Lời văn đề xuất (chờ duyệt)

- Nút: "Gửi ngay".
- Tooltip: "Tạm dừng việc đang làm, làm tin này trước, rồi làm tiếp việc trước đó."
- Dòng trạng thái: "Đang tạm dừng việc trước để làm tin của bạn…"
- Dòng trạng thái sau B: "Đang làm tiếp việc trước: <tin A rút gọn>"
- Câu cố định gửi Claude (lượt C): "Việc ở yêu cầu trước bị tạm dừng giữa chừng để làm một việc khác. Đã xong trước khi dừng: <danh sách lệnh>. Hãy kiểm tra mô hình hiện tại rồi chỉ làm phần còn thiếu của yêu cầu: <tin A>. Không tạo lại phần đã có."

Chữ do khách gõ (tin A) đi qua `OneLineText.Flatten` và rút gọn trước khi đưa vào câu cố định.

## 8. File sẽ chạm

`ChatViewModel.HangCho.cs`, `ChatViewModel.cs` (Stop, FinishTurn, StartTurn), `ChatTexts.Ux2B.cs`, `Ux2BLimits.cs`, XAML thanh gửi, `ToolProgress`, `GuardedChatBackend` / `SafetyServices.Guard` / `SafetyPolicy`, `UndoController`, `CommandLog`, checklist thử tay.

## 9. Công và test

Ước tính 10 đến 14 giờ agent, 25 đến 35 test mới, gồm: chặn khi thẻ mở / đang hoàn tác / chưa có mã phiên; ngưỡng cộng dồn xuyên lượt chen; câu gửi Claude đúng từng chữ; bấm đôi; `FakeClaude` bị kill giữa lúc đang gọi lệnh MCP.

## 10. Điều kiện trước khi tin cậy

- Thử với Claude Code thật: lượt bị dừng giữa lệnh MCP rồi `--resume` có chạy đúng không, có sinh `tool_use` mồ côi không.
- Thử trên Revit thật: chen giữa việc dựng nhiều phần tử, kiểm không tạo trùng, Hoàn tác lùi đúng từng tin.
- Công tắc thử nghiệm mặc định TẮT cho tới khi chủ dự án thử đạt (như Hoàn tác).
