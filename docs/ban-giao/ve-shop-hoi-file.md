# Vẽ shop: thẻ "ghi vào file này?" khi đổi file sau khi gửi tin

Nhánh `rvt/ve-shop-hoi-file`, tách từ `rvt/ve-shop` @ `116bcd4`. Chủ dự án chốt 24/12/2026: "Thêm thẻ hỏi". **Chưa chạy trên Revit thật.**

## Đã làm

- Khung chat lấy file đang xem lúc khách BẤM GỬI (`ChatViewModel.DocumentAtSend` → `McpHost.DocumentNow`), mang theo lượt
  (`ChatTurnRequest.Document` → `TurnDocumentChatBackend` → `FileSwitchGate`). Cùng loại mã với `DocumentKey`.
- Đường bắt đầu lượt: Gửi và Enter (lúc bấm), tin chờ (lúc xếp hàng), "Lưu cách vẽ" (lúc bấm), "Làm thật" và "Tiếp tục việc dở"
  (file của lượt trước: file của lệnh ghi được cho phép gần nhất, không có thì file lúc gửi). Mẫu câu, gợi ý, "Làm lại câu trước" chỉ điền ô nhập
  nên đi theo Gửi. Câu "Đang chọn" lấy cùng lúc với file.
- Hỏi ở `ToolContext.Write` (mọi lệnh ghi mô hình và xuất), `ToolContext.SaveProjectData`, và trước lượt chạy thử của `run_steps`
  (một lần cho cả nhóm). Lệnh đọc không hỏi. Xem trước không hỏi.
- "Ghi vào file này": cả lượt coi file đó đúng. "Không", đóng thẻ, hết giờ, Dừng, khung chat đóng: không ghi, các lệnh ghi sau vào file đó
  trong lượt bị từ chối không hỏi. Đổi file lúc thẻ đang mở: từ chối, câu trả lời không được giữ.
- Thẻ cộng thêm: thẻ xoá, quá ngưỡng, phát hành, ghi đè mã vẫn hỏi; bộ đếm ngưỡng không đổi. Dùng `ApprovalBroker` và cửa sổ thẻ có sẵn.
- Không biết file lúc gửi (chưa mở file nào, đã đóng hết file, đọc lỗi): không hỏi. Chốt đổi file lúc lệnh chờ vẫn giữ nguyên.
- Nhật ký: dòng lệnh "khách từ chối", không ghi tên file.

File chính: `Tools.Core/TurnDocument.cs`, `ApprovalBroker.cs`, `ToolContext.cs`, `ToolService.cs`, `RunSteps/RunStepsRunner.cs`, `Backend.cs`
(`DocumentTitle`), `Chat.Core/Safety/TurnDocumentChatBackend.cs`, `ViewModels/ChatViewModel.FileLucGui.cs`, `Addin/McpHost.cs`, `SafetyServices.cs`,
`ChatPaneHost.cs`.

## Cách test

`tests/AIchatREVIT.Tests/Tools/DoiFile/FileAtSendTests.cs`: khung chat → lớp bọc → MCP HTTP → cổng và thẻ thật, ba Revit giả; chạy mọi mẫu
`WriteToolSamples` và `PackWriteSamples`. Bỏ chốt trong `FileSwitchGate.Check` thì các bài đỏ (lệnh ghi vào file kia không hỏi).
Hai bài canh cũ thêm một mục vào danh sách, kèm lý do, không bỏ điều được kiểm: `ApprovalBrokerTests` (thêm câu hỏi `ConfirmFileSwitch`),
`UxAttackTests` (`ChatTurnRequest` thêm `Document`, kèm kiểm mới: project Agent không đọc nó).

Kết quả: add-in 2024 – 2027 0 lỗi 0 cảnh báo; test biên dịch ba nền 0 lỗi; `test-shards.sh` 6089 bài GREEN (net10.0). Không chạy CI.

## Quyết định tự chọn

| # | Chọn | Vì sao |
| --- | --- | --- |
| 1 | "Làm thật", "Tiếp tục việc dở" theo file của lượt trước | đó là làm tiếp việc của file kia; lấy file lúc bấm nút thì ghi sang file mới không hỏi |
| 2 | Không biết file lúc gửi thì không hỏi | không chặn oan |
| 3 | Đóng hết file: dựa vào `Document.IsValidObject`, không nghe thêm sự kiện đóng file | chỉ ba nơi được nghe sự kiện đóng (có test canh) |
| 4 | Tên file cắt ở `ToolLimits.MaxRevitNameChars` | dùng số đã có |

## Câu chữ chờ chủ dự án duyệt

Ở `FileSwitchTexts`; bảng trong `docs/ve-shop/cho-duyet.md`.

## Giới hạn, chưa kiểm được

- Chưa thử trên Revit thật: `IsValidObject` và `Title` đọc lúc bấm gửi (ngoài lệnh API, trên luồng chính); `ViewActivated` khi đổi thẻ file.
- Đóng rồi mở lại đúng file đó giữa lúc gửi và lúc ghi: Revit cấp mã mới nên thẻ hỏi (tên hai lần giống nhau).
- Lệnh đến muộn của lượt trước bị từ chối (sửa ở bước test, `ve-shop-hoi-file-test.md`).
- Ghi file trong thư mục dự án (quy tắc, ý của dự án, qua thẻ riêng của lớp dự án) không đi qua `ToolContext`, không có thẻ này.
- Lệnh cần gói shop: gói bật theo file đang xem như trước.

## Tiến độ

Xong.
