# Test độc lập "thẻ hỏi hiện sau khi đã bấm Dừng", 23/12/2026

**Kết luận: ĐẠT** (phần local). Nhánh `rvt/the-sau-dung-test` từ `rvt/the-sau-dung` @ `4ad9c28`. Không tìm thấy lỗi trong
phần sửa, không đổi mã trong `src/`; chỉ thêm test. **Chưa chạy trên Windows hay Revit thật; chưa đẩy, chưa có CI.**

## Đã rà và thử phá

`tests/AIchatREVIT.Tests/Gop/TheSauDungThuPhaTests.cs` (6 ca, một luồng hoặc đồng bộ tất định, không ngủ chờ):

- Ma trận: Dừng, đóng khung chat, cửa sổ thẻ lỗi, huỷ token, hết giờ, đặt vào từng điểm cổng gọi ra ngoài (ba lần đọc bộ
  đếm, mở khung chat, hỏi câu đang chờ, trước / sau `Present`, trước / sau lúc chờ), ghép với cú bấm "Đồng ý" ở mọi điểm có
  thẻ; bốn nguồn: cổng ghi, xem ảnh view, đọc file dự án, `ask_user`. Bộ đếm được đọc trước rồi mới phá (thứ tự bất lợi nhất).
  Kiểm: không "Có" nếu chưa bấm hoặc bấm sau Dừng; không chờ thẻ sau Dừng; không còn thẻ; đồng hồ lệnh không còn dừng;
  không ngoại lệ, không treo; lời hỏi của lượt sau vẫn hiện và nhận "Có".
- Gọi lồng từ trong lúc chờ: lời hỏi bên trong là "Không" ngay.
- Một thẻ đang mở, hai lời hỏi xếp hàng, một câu của trợ lý, một thẻ báo tin, rồi Dừng: đều "Không", không thẻ nào hiện thêm.

Cấy lỗi (bản sao trong thư mục tạm), test đều đỏ: mã cũ của `282f504`; bỏ lần kiểm sau `Present` ở cổng; bỏ lần kiểm của
`ask_user`; bỏ lần kiểm trước `Present`; bỏ kiểm token sau khi chờ; không trả lượt; không gỡ thẻ; đọc bộ đếm sau khi tới lượt.

Hoàn tác (`UndoController`) và `CardPrompts` (xoá lịch sử, đăng xuất) không đi qua hai broker nên bản sửa không đụng tới
chúng (đọc mã; test Lv1Tb và Undo sẵn có vẫn đạt). Thẻ báo tin đưa lên sau Dừng vẫn ở lại, đúng thiết kế.

## Số liệu

- Add-in 2024 và test net48 (biên dịch) trước, rồi 2025, 2026, 2027: 0 lỗi.
- `dotnet test -c Release` (net10.0): 5599/5599. `-p:AllTestFrameworks=true`: 0 lỗi, 123 cảnh báo (bằng mốc).
- Lặp `GopDocLapTheTests`, `TheSauDung*`, `Lv1At`, `Lv1Tb` (176 bài): 40 vòng máy rảnh, 18 vòng máy bận (4 nhân, thêm 12
  vòng lặp chiếm CPU): 58/58 đạt. Một đợt máy bận trước đó bị cắt vì quá giờ lệnh, không in lỗi nào, không tính vào số trên.

## Còn lại, không sửa

- Lệnh tới broker **sau** khi Dừng (lệnh MCP của lượt đã dừng còn nằm trong hàng) vẫn có thể hiện thẻ; phải bấm mới thành
  "Có". Có từ trước, bản sửa không nhằm tới.
- Bấm "Có" rồi mới Dừng, sau lần kiểm cuối: vẫn là "Có" (cú bấm có trước). Đã ghi ở bàn giao của bản sửa.
- Đọc mã, chưa thử: Dừng rơi đúng khe với lời hỏi từ luồng nền thì thẻ có thể nháy lên rồi mất (kèm tiếng báo); trong khe đó
  khách vừa tích "Tắt hẳn" rồi Dừng thì lựa chọn không được ghi (lần sau hỏi lại).
- Chờ thẻ bằng `DispatcherFrame` thật (WPF) chỉ chạy được trên Windows; ở đây gọi lồng được giả bằng cách chờ của test.
