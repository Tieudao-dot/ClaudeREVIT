# Thử tay: 12 lỗi của đợt dùng thử 24/12 (Revit 2024)

Chuẩn bị: một dự án mới từ mẫu mặc định, có ba tầng (Level 1, 2, 3). Thử trên file mới, không thử trên file thật đang làm. Trước mục 1, mở thư mục
`%LocalAppData%\AIchatREVIT\logs\` và nhớ giờ bắt đầu thử.

| # | Gõ trong khung chat | Phải thấy | Lỗi |
| --- | --- | --- | --- |
| 1 | "Vẽ 4 bức tường 8 × 6 m ở Level 1, rồi vẽ mái bằng ở Level 2 theo chu vi tường" | Có mái; trong Properties là mái thường (Basic Roof), không phải mái đùn | S1 |
| 2 | "Vẽ thêm mái dốc 30 độ cho khối 8 × 6 m bên cạnh" | Có mái dốc bốn phía | S1 |
| 3 | "Tạo loại sàn bê tông dày 120, rồi vẽ sàn 8 × 6 m bằng loại đó" | Loại sàn mới tên bắt đầu bằng "AIchatREVIT", sàn dùng đúng loại, dày 120 | S2 |
| 4 | "Tạo loại trần thạch cao dày 12" | Có loại trần mới | S2 |
| 5 | "Đặt một cửa đi và hai cửa sổ trên tường Level 1, rồi chép tường và cửa đó lên Level 2" | Tường và cửa có ở Level 2, đúng cao độ, đỉnh tường bám Level 3; một lần Ctrl+Z là mất hết phần vừa chép | S3 |
| 6 | "Chép một cột từ Level 1 lên Level 2" và "chép sàn Level 1 lên Level 2" | Cả hai nằm đúng tầng, đúng cao độ | S3 |
| 7 | "Dựng 3 phòng: khách 4 × 5 m, ngủ 3,5 × 5 m, bếp 7,5 × 3 m, có sàn" | Đủ tường, sàn, phòng; không báo tạo thừa | S4 |
| 8 | Nhờ xoá 5 thứ khác nhau, mỗi thẻ bấm **Đồng ý** | Không thẻ nào tự thành "Không". Nếu có: ghi giờ, giữ file `errors.log` | S5 |
| 9 | Đóng khung chat (nút X của bảng) ngay sau khi gửi "xoá bức tường vừa vẽ" | Thẻ hiện lại và chờ bạn bấm. Nếu trợ lý báo bạn từ chối: ghi giờ, giữ `errors.log` | S5 |
| 10 | "Đặt 4 cột rồi hạ chân cả 4 cột xuống 200 mm" | Cột đổi, không báo "2 parameters" | S6 |
| 11 | "Vẽ cầu thang từ Level 1 lên Level 2, vẽ thêm một tường kính, rồi kiểm tra mô hình" | Không báo trùng thanh lan can hay đố tường kính | S7 |
| 12 | Chép một cái bàn đè đúng chỗ cũ, rồi "kiểm tra mô hình" | Vẫn báo hai cái bàn trùng | S7 |
| 13 | Chọn một đố của tường kính, gõ "xoá cái đang chọn" | Trợ lý nói vì sao không xoá riêng được; **không** có thẻ hỏi | S8 |
| 14 | "Tự tạo phòng cho mọi vùng kín ở Level 1" trên mặt bằng có một khe hẹp giữa hai tường | Các phòng thật được tạo; trợ lý nói bỏ mấy vùng | S9 |
| 15 | "Vẽ cầu thang từ Level 1 lên Level 2, không lan can" (trong file đã có một cầu thang có lan can) | Cầu thang mới không có lan can, cầu thang cũ còn nguyên lan can; một lần Ctrl+Z là mất cầu thang mới | S10 |
| 16 | "Tạo vật liệu Sơn xanh, mẫu tô Solid fill" | Tạo được ngay lần đầu | S11 |
| 17 | Mở `errors.log` bằng Notepad | Chỉ có giờ, tên lệnh, loại lỗi, tên hàm. Không có tên file, đường dẫn, nội dung chat. Không có file này nghĩa là không có lỗi nào | S12 |
