# Thẻ hỏi hiện sau khi đã bấm Dừng, 23/12/2026

**Kết luận:** đã sửa trên nhánh `rvt/the-sau-dung` (từ `282f504`): bấm Dừng đúng lúc thẻ sắp hiện thì thẻ bị gỡ ngay và
tính là "Không". Cổng chỉ chặt hơn; không đổi chữ, không đổi con số. **Chưa chạy trên Windows hay Revit thật; chưa đẩy.**

## Lỗi và cách sửa

- `ApprovalBroker` kiểm bộ đếm "gạt mọi thẻ" trước `Present`. Dừng rơi vào khe giữa hai bước thì thẻ vẫn hiện và chờ tới
  hết giờ. Nay kiểm lại ngay sau `Present`; số đã đổi thì gỡ thẻ theo đường huỷ sẵn có và trả "Không".
- Đủ kín vì `DeclineAll` tăng bộ đếm trước rồi mới khoá để chụp hàng đợi, còn `Present` chèn thẻ dưới cùng khoá đó: thẻ
  hoặc nằm trong hàng bị chụp, hoặc lần kiểm lại thấy số mới.
- Khách bấm "Có" rồi Dừng ngay trong khe này: Dừng thắng.
- `QuestionBroker` (`ask_user`) có cùng khe và không kiểm bộ đếm: sửa cùng cách.
- `ApprovalProjectReadConsent` hỏi qua `ApprovalBroker` nên được sửa theo, không đổi mã.

## Test

`tests/AIchatREVIT.Tests/Gop/TheSauDungTests.cs`: bề mặt bọc ngoài thẻ thật gọi `DeclineAll` ngay trong `Present`, không
ngủ chờ. 4 ca: đỏ cả 4 trên mã cũ, xanh trên mã mới.

- Add-in Revit 2024 và test net48 (biên dịch) trước, rồi 2025 đến 2027: 0 lỗi.
- `dotnet test -c Release` (net10.0): 5593/5593. `-p:AllTestFrameworks=true`: 0 lỗi, 123 cảnh báo (bằng mốc).
- Lớp `GopDocLapTheTests` chạy lặp 100 lần: 100 lần đạt (43 ca mỗi lần). Riêng `ADoubleClick` thêm 150 lần trên mã mới
  và 150 lần trên mã cũ: đều đạt. **Không tái hiện được chập chờn**, nên chưa chứng minh được nó do khe này (đọc mã thì
  khớp: lời hỏi thứ ba đang tới lượt có thể đưa thẻ lên ngay sau `DeclineAll` của bài test).

## Còn lại, không sửa

- Khách bấm "Có", thẻ đã nhận câu trả lời và `Present` đã qua lần kiểm lại, rồi mới Dừng trước khi luồng lệnh chạy tiếp:
  kết quả vẫn là "Có" như trước (cú bấm có trước Dừng).
- Dừng xảy ra trước khi lời hỏi vào tới broker: không thuộc bộ đếm này, dựa vào cờ huỷ của lượt như trước.
