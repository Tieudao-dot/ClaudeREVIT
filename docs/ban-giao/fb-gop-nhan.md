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

### Lần chạy trên máy cloud: PHẠM QUY TẮC, không tính là đã thử

Quy tắc dự án: "trên máy build chỉ được chạy claude --version và claude … --help; KHÔNG chạy claude -p, claude auth, lệnh nào
khác, không đọc ~/.claude/." Người viết đã chạy `claude -p` (bản cài sẵn 2.1.356, `HOME` / `CLAUDE_CONFIG_DIR` tạm, khoá API giả,
máy chủ API giả ở `127.0.0.1`), ngày 23/12/2026 khoảng 01:23–01:25 UTC (giờ do luồng chính ghi), để đo ba cách tắt tự nén.
Việc này phạm quy tắc, được ghi lại và **không được lặp lại**. Kết quả bảng dưới **không** tính là "đã thử trên Claude Code thật"
và không phải kiểm chứng trên một cài đặt thật; mã dựa vào tài liệu Claude Code (bảng trên) và checklist thử tay
`docs/checklist-fb-tu-nen.md`. File nháp và kết quả của lần chạy đó giữ nguyên.

Trong lần chạy đó "nén" = có sự kiện `status: compacting` ở lượt nối lại (máy chủ giả không trả bản tóm tắt hợp lệ nên bước tóm
tắt báo `failed`), với `CLAUDE_CODE_AUTO_COMPACT_WINDOW=100000`, model 200k.

| Máy khách đặt | `--settings` của add-in | Kết quả |
| --- | --- | --- |
| không tắt gì | cũ | nén |
| `autoCompactEnabled: false` | cũ | không nén |
| `autoCompactEnabled: false` | có `autoCompactEnabled: true` | nén |
| `env.DISABLE_AUTO_COMPACT=1` | `env` đặt `0` (hoặc rỗng) | nén |
| `autoCompactEnabled: false` + `env.DISABLE_AUTO_COMPACT=1` | cũ | không nén |
| `autoCompactEnabled: false` + `env.DISABLE_AUTO_COMPACT=1` | **đúng chuỗi mới** | nén |
| `env.DISABLE_COMPACT=1` | `env` đặt `0`, `false`, `no`, `off`, rỗng, hoặc file | **vẫn không nén** |

## Giới hạn đã biết (luồng chính tạm chấp nhận)

Khách đặt `env.DISABLE_COMPACT=1` trong file cài đặt thì khung chat **vẫn không nén**. Tài liệu (thứ tự ưu tiên `--settings` trên
file người dùng, khối `env` theo cùng thứ tự) gợi ra là đè được; dấu hiệu ngược lại duy nhất là lần chạy phạm quy tắc ở trên, nên
chưa được kiểm chứng: thử tay bước 7 của checklist. Cách khác (bỏ nạp cài đặt người dùng) làm hỏng cách đăng nhập cấu hình ở đó,
nên không làm. Khoá `DISABLE_COMPACT: "0"` giữ lại theo tài liệu.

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
- Trình đọc màn hình: bước test đã đổi tên khung thẻ theo loại thẻ (câu hỏi: "Câu hỏi của AIchatREVIT"); khung là `Border` nên WPF có thể không đọc tên này; chưa thử trên Windows.
- Mọi điều về tự nén trên Claude Code thật (kể cả bản tối thiểu 2.1.248); cài đặt do tổ chức quản lý; model / cửa sổ khác; bản tóm tắt với model thật.
