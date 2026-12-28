# Bàn giao: tự nén do add-in làm, nấc 1 — đo độ dài cuộc trò chuyện (23/12/2026)

Nhánh `rvt/fb-tu-nen-addin`, xuất phát `b76d654` (bản phương án `docs/feedback/tu-nen-addin-phuong-an.md`). Chủ dự án
duyệt "đo trước": **chỉ đọc và ghi lại số token**. Không nén, không đặt ngưỡng, không thêm tin báo cho khách, không đổi
`--settings`, dòng lệnh, lịch sử. **Chưa chạy trên Revit thật, chưa thử trên Claude Code thật.** Chưa có người test độc lập.

## Đã làm

- `Agent/ClaudeCode/ContextUsage.cs` (mới): đọc `usage`, cửa sổ; số thiếu, sai kiểu, lẻ, âm, lớn hơn 100.000.000, tổng 0
  thì bỏ. Cửa sổ nhỏ hơn số token đo được thì bỏ cửa sổ. Nhiều mục khớp model mà cửa sổ
  khác nhau (vd có cả bản thường lẫn `[1m]` trong `modelUsage`) thì cũng bỏ cửa sổ.
- `ClaudeStreamParser` / `ClaudeStreamEvents`: `message_start` (usage, model), `message_delta` (usage), `result`
  (`modelUsage.*.contextWindow`). Sự kiện có `parent_tool_use_id` đã bị bỏ từ trước.
- `ClaudeCodeBackend.LastContextUsage`: gắn với đúng phiên. Về "chưa đo" khi: "Cuộc mới", `RestoreConversation` (đổi
  file, mở lại phiên), mã phiên đổi hay mất, Claude Code vừa nén xong mà chưa có lần gọi mới. Mở Revit lại: chưa đo.
  Khi tắt "Lưu lịch sử" mà đổi file, add-in giữ nguyên phiên thì số giữ theo phiên (chưa thử trên Revit).
- Nơi xem: Cài đặt > Kiểm tra hệ thống, dòng cuối của khung thông tin phiên bản; nút **Chép** chép cả dòng đó (bấm Chép
  thì đọc lại số mới). Gói báo lỗi (.zip) **không** đổi.
- Nhật ký `logs\context.log` (`Addin/ContextUsageLog.cs`): mỗi lượt một dòng `context | tokens=… | window=…`; lượt thành
  công mà không đọc được số ghi `tokens=?`. Lượt nhiều lần gọi chỉ ghi số của lần cuối. Lượt bị Dừng / lỗi trước khi đo
  được thì không ghi.
- Con số của nấc 2 (150.000, 70 %, …) chưa đưa vào đâu trong mã.

## Trường JSON: tài liệu và suy ra (đọc 23/12/2026; Claude Code mới nhất trong CHANGELOG là 2.1.357)

| Điều | Mức | Nguồn |
| --- | --- | --- |
| `message_start.message.usage` (`input_tokens`, `cache_*_input_tokens`), `message.model` | tài liệu ghi (API) | https://platform.claude.com/docs/en/build-with-claude/streaming |
| `message_delta.usage.output_tokens` là số cộng dồn của tin; có thể kèm cả số đầu vào | tài liệu ghi (API) | cùng trang |
| `stream_event` chỉ của phiên chính (`parent_tool_use_id` null) | tài liệu ghi (SDK) | https://code.claude.com/docs/en/agent-sdk/typescript (`SDKPartialAssistantMessage`) |
| `output_tokens` trên tin `assistant` chỉ là số tạm | tài liệu ghi | https://code.claude.com/docs/en/agent-sdk/cost-tracking |
| `result.modelUsage[model].contextWindow`, `canonicalModel` | tài liệu ghi (SDK) | agent-sdk/typescript (`ModelUsage`) |
| `claude -p --output-format stream-json` in đúng các trường trên | **suy ra**, chưa thử | — |
| Khớp tên model trong `message_start` với khoá của `modelUsage` (đúng tên, hậu tố `[1m]`, `canonicalModel`) | **suy ra** | — |

Số đầu vào chỉ lấy từ `message_delta` khi `message_start` không có (hay bằng 0).

## Câu chữ chờ duyệt

| Chỗ | Chữ |
| --- | --- |
| Kiểm tra hệ thống, đã đo | "Độ dài cuộc trò chuyện: 45.230 token (cửa sổ 200.000), đo lúc 14:05." (không biết cửa sổ thì bỏ phần trong ngoặc) |
| Kiểm tra hệ thống, chưa đo | "Độ dài cuộc trò chuyện: chưa đo (bạn gửi một tin rồi mở lại mục này)." |

## Con số chờ chủ dự án duyệt

Không có số nào khách gặp. Số kỹ thuật: trần số token nhận được 100.000.000.

## Kiểm

`tests/AIchatREVIT.Tests/Agent/ContextUsageTests.cs`, `FakeClaude` thêm `@usage`. Thử tay: `docs/checklist-fb-tu-nen-nac-1.md`.

## Dòng "ước tính … USD": chỉ hiện khi chắc (23/12/2026)

**Trước khi sửa:** với Claude Code từ 2.1.277, từ lượt thứ hai của một cuộc trò chuyện, dòng "xong sau …, Claude Code ước tính
X USD theo giá API" hiện **tiền cộng dồn của cả cuộc**, không phải của lượt vừa xong. Bản 2.1.248 đến 2.1.276 hiện
đúng tiền của lượt. Suy từ tài liệu và mã; **chưa thử trên Claude Code thật**.

| Bằng chứng (đọc 23/12/2026) | Nguồn |
| --- | --- |
| "A call that resumes a session also counts the session's earlier spend"; "Before v2.1.277, a session that you resumed through the SDK or `claude -p` started its totals at zero" | https://code.claude.com/docs/en/agent-sdk/cost-tracking |
| "When you continue an earlier conversation with `--continue` or `--resume`, the run reports the conversation's whole total" | https://code.claude.com/docs/en/headless |
| 2.1.277: "Fixed a headless resume (`claude -p --resume`, …) starting the session's cost and usage totals at zero; headless sessions now save their totals at exit" | https://raw.githubusercontent.com/anthropics/claude-code/main/CHANGELOG.md |
| Trước bản sửa, `ClaudeCodeBackend.Finish` đưa thẳng `total_cost_usd` vào `AgentTexts.Completed`; mọi lượt sau lượt đầu có `--resume` | mã ở `4d1630b` |

Chủ dự án chốt (nút bấm, 23/12): **"Chỉ hiện khi chắc"**. Không đổi câu chữ: không chắc thì dòng chỉ còn "xong sau …".
Quy tắc **dựa trên tài liệu và CHANGELOG ở trên, chưa thử trên Claude Code thật**.

**Quy tắc "chắc"** (`Agent/ClaudeCode/TurnCost.cs`). Phiên bản lấy từ sự kiện mở đầu của chính lượt đó (`claude_code_version`,
chỉ nhận dạng "x.y.z"). Hiện tiền khi:

1. lượt không `--resume` (lượt đầu của cuộc trò chuyện, kể cả lượt đầu có ảnh): hiện `total_cost_usd`;
2. lượt `--resume`, không `--fork-session`, Claude Code **cũ hơn 2.1.277**: hiện `total_cost_usd`;
3. lượt `--resume`, không fork, từ 2.1.277: hiện **hiệu** `total_cost_usd` − tổng nhớ, chỉ khi tổng nhớ là của **đúng lượt
   liền trước** trong lần mở Revit này, cùng cuộc và cùng mã phiên, lượt đó chạy bản từ 2.1.277, có kết quả thành công, tự
   thoát mã 0, không bị add-in tắt, không fork; và hiệu không âm.

Còn lại bỏ phần tiền: nối lại có ảnh (`--fork-session`), ngay sau khi mở Revit hay đổi file, sau lượt bị Dừng / lỗi /
treo / không có kết quả / thoát khác mã 0, không biết phiên bản, mã phiên đổi. Sau một lượt bị ẩn mà xong sạch thì lượt kế
hiện lại (riêng sau lượt fork thì phải thêm một lượt nữa). Tổng chỉ nhớ trong bộ nhớ, không ghi đĩa.

**Rủi ro còn lại của phép trừ (chưa thử được):** nếu Claude Code không lưu được tổng dù thoát sạch, hoặc tính thêm chi phí
sau khi đã in kết quả, số của lượt sau sẽ thiếu hoặc dư phần đó (hiệu âm thì ẩn). Checklist U1 để kiểm.

Test: `tests/AIchatREVIT.Tests/Agent/TurnCostTests.cs`; `FakeClaude` thêm `@turn-cost`.
