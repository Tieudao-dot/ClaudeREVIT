# Bàn giao: nhãn thẻ câu hỏi và bật tự nén cho khung chat (nhánh `rvt/fb-gop-nhan`, 23/12/2026)

Xuất phát: `rvt/tmda-gop-23-12-test` @ `8c7d63b`. Hai việc chủ dự án chốt bằng nút bấm 23/12. **Chưa chạy trên Windows, Revit
hay với model thật.** Người viết chưa tự coi là đã test độc lập.

## 1. Nhãn trên thẻ câu hỏi của trợ lý

- Cửa sổ thẻ có dòng cố định `ChatTexts.QuestionCardLabel` trên đầu, **ngoài** vùng cuộn, khi thẻ đang hiện là câu hỏi
  (`ask_user`). Điều khiển bằng `ApprovalRequest.IsQuestion` (chỉ `QuestionBroker` đặt, có test canh), qua
  `ApprovalCardViewModel.ShowsQuestionLabel`. Không theo chữ nào trên thẻ.
- Thẻ xin phép thật (xoá, sửa nhiều, đọc file, xem ảnh view, hoàn tác) và thẻ báo tin không có dòng này.
- Thẻ hỏi chỉ hiện ở cửa sổ thẻ; thẻ trong khung chat chỉ có thẻ hoàn tác. Khung chat lúc chờ chỉ có dòng nhắc, không có
  chữ của câu hỏi.
- Không đổi `ApprovalBroker.cs`, không đổi luật nào của cổng.

## 2. Bật tự nén cho khung chat

Lượt chat dùng `ClaudeCommandLine.ChatSettings` (lượt hỏi thông tin tài khoản vẫn dùng `SessionSettings` cũ):

```json
{"disableAllHooks":true,"autoCompactEnabled":true,"env":{"DISABLE_AUTO_COMPACT":"0","DISABLE_COMPACT":"0"}}
```

Chỉ nằm trên dòng lệnh của lần chạy đó; add-in không ghi file cài đặt nào của khách. Không đổi cờ nào khác.

### Tài liệu Claude Code (đọc 23/12/2026, `https://code.claude.com/docs/en/…`)

| Điều | Nguồn | Mức |
| --- | --- | --- |
| Ưu tiên: managed > dòng lệnh (`--settings`) > local > project > user | `settings`, "Settings precedence" | tài liệu ghi |
| Cài đặt do tổ chức quản lý không bị `--settings` đè | `settings`, "Settings precedence" | tài liệu ghi; chưa thử |
| `autoCompactEnabled`: mặc định `true`, đặt ở file cài đặt nào cũng được; `DISABLE_AUTO_COMPACT` và khoá này, cái nào tắt thì cái kia không bật lại được | `settings-reference`, "autoCompactEnabled" | tài liệu ghi |
| Khối `env` của file cài đặt ghi đè biến môi trường của tiến trình; giữa các tầng theo đúng thứ tự ưu tiên; `--settings` áp lúc khởi động | `settings-reference`, "env"; `env-vars`, "Precedence" | tài liệu ghi |
| Biến bật / tắt: `0`, `false`, `no`, `off` là tắt | `env-vars`, "Variables" | tài liệu ghi |
| `DISABLE_COMPACT` tắt mọi việc nén, kể cả `/compact` | `env-vars` | tài liệu ghi |

### Đo thử trên máy cloud

Claude Code 2.1.356 thật, `-p --output-format stream-json`, `CLAUDE_CONFIG_DIR` tạm, khoá API giả, máy chủ giả ở
`127.0.0.1` báo cuộc trò chuyện đã đầy; `CLAUDE_CODE_AUTO_COMPACT_WINDOW=100000`, model 200k. "Nén" = có sự kiện
`status: compacting` ở lượt nối lại (máy chủ giả không trả bản tóm tắt hợp lệ nên bước tóm tắt báo `failed`).

| Máy khách đặt | `--settings` của add-in | Kết quả |
| --- | --- | --- |
| không tắt gì | cũ | nén |
| `autoCompactEnabled: false` | cũ | không nén |
| `autoCompactEnabled: false` | có `autoCompactEnabled: true` | nén |
| `env.DISABLE_AUTO_COMPACT=1` | `env` đặt `0` (hoặc rỗng) | nén |
| `autoCompactEnabled: false` + `env.DISABLE_AUTO_COMPACT=1` | cũ | không nén |
| `autoCompactEnabled: false` + `env.DISABLE_AUTO_COMPACT=1` | **đúng chuỗi mới** | nén |
| `env.DISABLE_COMPACT=1` | `env` đặt `0`, `false`, `no`, `off`, rỗng, hoặc file | **vẫn không nén** |

Biến khác trong khối `env` của khách (`ANTHROPIC_BASE_URL` trỏ máy chủ giả) vẫn có hiệu lực cùng lúc: khối `env` gộp theo
từng biến. File cài đặt của khách không bị đổi.

**Còn hở:** khách đặt `DISABLE_COMPACT=1` trong khối `env` thì khung chat vẫn không tự nén (tài liệu gợi ra là đè được, đo thì
không). Cách khác là bỏ nạp cài đặt người dùng (`--setting-sources` / `--restricted`), làm hỏng cách đăng nhập cấu hình ở đó,
nên không làm. Khoá `DISABLE_COMPACT: "0"` giữ lại theo tài liệu, đo được là không có tác dụng trên 2.1.356.

## Test đã đổi

`Agent/LineReaderAndCommandLineTests.cs`, hai bài (không bài nào khác phải sửa, không bỏ, không tắt):

| Bài | Trước | Sau |
| --- | --- | --- |
| `ForTurn_SessionSettings_OnlyDisableHooks` → `ForTurn_SessionSettings_OnlyTheAllowedKeys` (chủ dự án duyệt) | `Count == 1`, `disableAllHooks` là `true` | `Count == 3`: `disableAllHooks: true`, `autoCompactEnabled: true`, `env` là object đúng 2 biến `DISABLE_AUTO_COMPACT: "0"`, `DISABLE_COMPACT: "0"`; khoá thừa hay giá trị khác là đỏ |
| `ForTurn_HasEveryRequiredFlag_InOrder` (đổi theo, vì so nguyên văn dòng lệnh) | chuỗi sau `--settings` là `{"disableAllHooks":true}` | chuỗi mới ở trên; cờ và thứ tự giữ nguyên |

Test mới: `Chat/QuestionLabelTests.cs` (8 ca). Ảnh giao diện: cảnh `51-cau-hoi-giong-the-xoa`, `52-the-xoa-that`; cảnh
`23-cau-hoi` nay đánh dấu đúng là câu hỏi.

## Câu chữ chờ duyệt

| Chỗ | Chữ |
| --- | --- |
| Đầu cửa sổ thẻ khi trợ lý hỏi | "Câu hỏi của AIchatREVIT" |

Không có con số mới.

## Quyết định tự chọn

1. Nhãn là chữ đậm màu phụ, trên đầu cửa sổ, không thêm đường kẻ hay màu riêng.
2. Đè cả `env` (không chỉ `autoCompactEnabled`), để chủ dự án được đúng "bật kể cả khi máy khách đã tắt".
3. Lượt hỏi thông tin tài khoản không đổi (không có cuộc trò chuyện để nén).
4. Người đặt `DISABLE_COMPACT` kèm `CLAUDE_CODE_MAX_CONTEXT_TOKENS` cho gateway: không khác trước (biến của họ vẫn thắng).

## Kiểm

- `dotnet test tests/AIchatREVIT.Tests` (net10.0): 5348/5348 đạt. Bộ test còn các cảnh báo biên dịch có sẵn.
- Build add-in Revit 2024, 2025, 2026, 2027 và `UiSnapshot` (`-p:EnableWindowsTargeting=true`): 0 cảnh báo, 0 lỗi.
- Nhánh này không chạy CI; net48 / net8.0 chưa chạy test.

## Chưa kiểm được

- Bố cục cửa sổ thẻ có nhãn (WPF chỉ chạy trên Windows): cỡ chữ lớn, câu dài 500 ký tự, giao diện sáng / tối; chưa chụp ảnh.
- Trình đọc màn hình vẫn đọc tên khung thẻ là "Thẻ xác nhận" cho cả câu hỏi (có đọc thêm nhãn).
- Cài đặt do tổ chức quản lý; Claude Code cũ hơn 2.1.356; model / cửa sổ khác; bản tóm tắt với model thật.
