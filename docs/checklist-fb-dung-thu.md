# Thử tay: các lỗi dùng thử S1–S12 (Revit 2024 trước)

Kết luận trước: các bản sửa mới qua Revit giả của bộ test, **chưa chạy trên Revit thật**. Mỗi mục dưới đây là một câu gõ
trong khung chat và điều phải thấy. Làm trên **bản sao** của dự án, không làm trên file đang dùng. Chỉ thử được khi đã có
bản cài mới hơn 26.12.6 chứa các bản sửa này (chưa có; chủ dự án chưa yêu cầu ra bản). S1 mới có cách sửa thử, S5 mới ghi
đúng lý do nên mục 1 và 5 vẫn có thể hỏng như cũ: xem trạng thái từng lỗi ở `docs/dung-thu/selftest-26-12-6.md`.

| # | Gõ gì | Phải thấy | Lỗi |
| --- | --- | --- | --- |
| 1 | "Vẽ mái bằng cho tầng tum, chu vi theo tường bao" | Có mái thường (Basic Roof), không phải mái đùn | S1 |
| 2 | "Tạo loại sàn BTCT dày 120 rồi vẽ sàn tầng 2 bằng loại đó" | Có loại sàn mới dày 120, sàn vừa vẽ dùng đúng loại đó. Làm thêm: "Tạo loại trần thạch cao dày 50" | S2 |
| 3 | "Chép toàn bộ tường và cửa tầng 2 lên tầng 3" | Tầng 3 đủ tường, cửa đi, cửa sổ, đúng cao độ; bấm Ctrl+Z **một lần** là mất hết phần chép | S3 |
| 4 | "Dựng 3 phòng: khách 4×5 m, ngủ 3,5×5 m, bếp 7,5×3 m, có sàn" | Có tường, sàn, phòng; nhiều nhất một thẻ kế hoạch; không báo tạo nhiều hơn kế hoạch | S4 |
| 5 | Nhờ xoá 5 thứ, từng thứ một, mỗi thẻ bấm Đồng ý | Năm thẻ đều hiện và đứng yên chờ bấm; không thẻ nào tự mất hay tự thành "Không" | S5 |
| 6 | "Hạ chân tất cả cột tầng 1 xuống 200 mm" | Cột đổi, không báo có 2 thông số trùng tên | S6 |
| 7 | "Kiểm tra mô hình" trên file có cầu thang và tường kính | Không báo trùng thanh lan can, đố, tấm kính. Vẽ hai cái bàn chồng đúng chỗ nhau rồi hỏi lại: vẫn phải báo trùng | S7 |
| 8 | Chọn một thanh đố tường kính, gõ "Xoá cái đố này" | Không có thẻ hỏi; trợ lý nói rõ vì sao không xoá riêng được và nên xoá gì thay; mô hình không đổi | S8 |
| 9 | "Tự tạo phòng cho mọi vùng kín ở tầng 1" (tầng có ít nhất một khe kín rất nhỏ) | Có phòng ở các vùng thường; trợ lý báo số vùng bị bỏ qua | S9 |
| 10 | "Vẽ cầu thang tầng 1 lên tầng 2, không lan can" | Cầu thang không có lan can; lan can của cầu thang khác có sẵn vẫn còn; một lần Ctrl+Z là hết | S10 |
| 11 | "Tạo vật liệu sơn trắng, hoạ tiết bề mặt Solid fill" | Tạo được, hoạ tiết là "<Solid fill>" | S11 |
| 12 | Khi một lệnh báo lỗi lạ của Revit: Cài đặt > Kiểm tra hệ thống > Xuất gói báo lỗi | Trong gói có file chẩn đoán ghi loại lỗi và tên hàm; không có tên file, đường dẫn cá nhân, chữ chat | S12 |

Mục nào khác bảng trên thì ghi lại: số mục, câu đã gõ, trợ lý trả lời gì, và gói báo lỗi ở mục 12.
