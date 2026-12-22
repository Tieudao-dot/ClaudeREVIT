# Bàn giao: feedback F6, tự nén cuộc trò chuyện khi gần quá dài (nhánh `rvt/fb-tu-nen`, 22/12/2026)

Xuất phát: `rvt/fb-bot-thong-bao-test` @ `661343b`. **Chưa chạy trên Revit thật, chưa thử với Claude Code thật.**

Lời chủ dự án: "Tự nén phiên khi lượng token đến ngưỡng gần giới hạn" (cuộc chat dài, không phải hạn mức gói).

## Tài liệu Claude Code (đọc 22/12/2026)

| Điều | Nguồn (`https://code.claude.com/docs/en/…`) | Mức |
| --- | --- | --- |
| `-p` không đặt cửa sổ nén thì dùng `auto` theo từng model, tức phiên `-p` có tự nén | `headless`, mục "Change when a session compacts" | tài liệu ghi |
| Gần đầy thì tự tóm tắt phần cũ, không làm đứt phiên | `context-window`, "When your context fills up" | tài liệu ghi |
| `autoCompactEnabled` mặc định `true`; `false` hoặc `DISABLE_AUTO_COMPACT` thì không tự nén, và `-p` trả "Prompt is too long" | `settings-reference`, `env-vars`, `errors` ("Prompt is too long") | tài liệu ghi |
| Sự kiện `system/status` (`status: "compacting"`, `compact_result`, `compact_error`) và `system/compact_boundary` (`compact_metadata.trigger`, `pre_tokens`) | `agent-sdk/typescript`: `SDKStatusMessage`, `SDKCompactBoundaryMessage` | ghi cho Agent SDK; coi dòng lệnh `stream-json` in giống vậy là **suy ra** |
| Sau khi nén, lời dặn hệ thống vẫn áp dụng | `context-window`, "What survives compaction" | tài liệu ghi |
| Bản tóm tắt tới dưới dạng tin `user` (add-in bỏ qua), không chảy ra `text_delta` | không thấy tài liệu | **suy ra** |
| `--settings` đè cài đặt người dùng; cài đặt quản lý (managed) đè tất cả | `settings`, "Settings precedence" | tài liệu ghi |

Kết luận: không tự làm việc tóm tắt; dùng việc tự nén có sẵn.

## Vì sao vẫn có thể báo quá dài

Trong mã add-in **không thấy chỗ nào tắt hay giấu việc tự nén**: cờ chạy không có gì liên quan, `--settings` chỉ tắt hook,
`--resume` dùng bình thường. Trước việc này sự kiện nén bị coi là "còn sống" nên khách không thấy gì. Câu quá dài nhận ra qua
loại `prompt_too_long` hoặc chữ "Prompt is too long", "Context limit reached", "Conversation too long". Chưa có nhật ký nào
của khách cho thấy lỗi này đã xảy ra. Các đường còn lại (đọc từ tài liệu, chưa dựng lại):

1. máy tắt tự nén: biến `DISABLE_AUTO_COMPACT` / `DISABLE_COMPACT` (add-in nay gỡ khỏi môi trường của `claude`), hoặc
   `"autoCompactEnabled": false` hay khối `env` trong file cài đặt của Claude Code trên máy (**chưa chặn**, xem "Còn hỏi");
2. tự nén hỏng (lỗi mạng, hạn mức, model): "Prompt is too long · automatic compaction failed: …";
3. một tin / một lượt đơn lẻ quá lớn (nén không cứu được);
4. Claude Code cũ (vd trước 2.1.269 không nén được khi không tóm tắt trọn lượt nào), hoặc model / gateway lạ.

Câu "quá dài" hiện có vẫn đúng cho các trường hợp này nên giữ nguyên, cùng nút "Cuộc mới".

## Đã làm

- `ClaudeCompaction.cs` (mới): đọc hai sự kiện; `CompactionReporter` đổi dòng trạng thái và thêm đúng một dòng mỗi lượt.
  `ActivityEvent` có thêm thuộc tính `Compaction` (test cũ vẫn đòi `system/status` ra `ActivityEvent`).
- `ClaudeStreamParser`, `ClaudeCodeBackend`: nối vào, vài dòng.
- `ClaudeCommandLine.ChildEnvironment`: gỡ `DISABLE_AUTO_COMPACT`, `DISABLE_COMPACT`. Dòng lệnh không đổi; không nới giới
  hạn nào của "Chạy Claude Code".
- `FakeClaude`: `@compact`, `@compact failed`. Test: `tests/AIchatREVIT.Tests/Agent/CompactionTests.cs`.
- Không đụng lịch sử, `ApprovalBroker`, `SafetyServices`, thư mục dự án, thiết bị; không thêm thư viện.

**Lời dặn sau khi nén:** `ClaudeCommandLine.ForTurn` thêm `--append-system-prompt-file` ở **mọi** lượt, kể cả lượt
`--resume` (có test). Các cổng an toàn (xác nhận, ngưỡng, hoàn tác) nằm trong mã add-in nên nén không đụng tới.

## Giới hạn

- Nén là tóm tắt: trợ lý có thể quên kích thước, loại đã nói, kết quả lệnh cũ, và nội dung skill đã đọc qua lệnh MCP của
  add-in (tài liệu chỉ cam kết nạp lại skill của chính Claude Code).
- Đang nén lâu hơn mốc "vẫn đang chờ" thì dòng nhắc chờ lâu có thể hiện thêm.

## Câu chữ, con số chờ chủ dự án duyệt

| Chỗ | Chữ |
| --- | --- |
| Dòng trạng thái lúc đang nén | "AIchatREVIT đang tóm tắt phần trò chuyện cũ…" |
| Dòng tin sau khi nén (một dòng mỗi lượt) | "Cuộc trò chuyện đã dài nên mình vừa tóm tắt phần cũ để chat tiếp. Mình có thể quên vài chi tiết, bạn nhắc lại nếu cần nhé." |

Không có con số mới. Ngưỡng nén là của Claude Code, add-in không đặt.

## Quyết định tự chọn

1. Dùng việc tự nén có sẵn, không tự tóm tắt.
2. Gỡ hai biến tắt nén khỏi môi trường của `claude` do add-in chạy (không đụng máy khách). Người dùng gateway đặt
   `CLAUDE_CODE_MAX_CONTEXT_TOKENS` kèm `DISABLE_COMPACT` cho model Claude Code nhận ra thì trong khung chat biến đó mất tác dụng.
3. **Không** thêm `autoCompactEnabled: true` vào `--settings`: test `ForTurn_SessionSettings_OnlyDisableHooks` đang khoá đúng
   một khoá, đổi điều được kiểm thì phải hỏi chủ dự án.
4. Dòng tin hiện dù F4 đã bớt tin hệ thống: tin này liên quan việc trợ lý nhớ gì.
5. Dòng trạng thái giữ tên "AIchatREVIT" (chốt 15/12), dòng tin xưng "mình".

## Còn hỏi chủ dự án

Máy khách đã tắt tự nén trong cài đặt Claude Code thì add-in có nên bật lại cho riêng khung chat không? (Đề xuất: có; thêm
`"autoCompactEnabled": true` vào `--settings` và sửa test trên.)

## Kiểm

- `dotnet test tests/AIchatREVIT.Tests` (net10.0): 4558/4558 đạt. Build add-in bốn đời (2024–2027): 0 cảnh báo, 0 lỗi. net48 / net8 chưa chạy
  (cần Windows); nhánh này không chạy CI.
