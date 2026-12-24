# Cần thử lại trên Revit 2024 thật

Kết luận: chưa bản sửa nào chạy trên Revit thật. Thử trên **bản sao** của dự án, bằng bản add-in build từ nhánh
`rvt/fb-dung-thu-test` (chưa có bản cài; chủ dự án chưa yêu cầu ra bản). Thử theo thứ tự dưới; mục nào hỏng thì chép nguyên
câu lỗi và lấy `logs\errors.log`, `logs\commands.log`.

| Thứ tự | Mã | Lệnh, tham số | Phải thấy | Cần lấy gì nếu khác |
| --- | --- | --- | --- | --- |
| 1 | S1 (cách sửa thử) | `create_roof` `{"level":"Tầng 2","roof_type":"Basic Roof: Generic - 9\"","boundary":[{"x_mm":30000,"y_mm":0},{"x_mm":38000,"y_mm":0},{"x_mm":38000,"y_mm":5000},{"x_mm":30000,"y_mm":5000}]}`; thêm một lần có độ dốc 30 độ | Có mái thường. Còn hỏng: `errors.log` có loại lỗi và tên hàm, so bảng giả thuyết ở `docs/ban-giao/fb-dung-thu-s1-nghien-cuu.md` | khối `create_roof` trong `errors.log` |
| 2 | S4 (chờ thử Revit thật) | `create_room_layout` `{"level":"Tầng 1","floors":true,"rooms":[{"name":"A","x_mm":30000,"y_mm":0,"w_mm":4000,"h_mm":3000}]}` | Tạo được, không tự huỷ | câu lỗi, phần "New elements by category" |
| 3 | S8 (chờ thử Revit thật) | `delete_elements` `{"element_ids":[<id đố tường kính>]}`; sau đó một tường thường | Đố: KHÔNG có thẻ hỏi, lỗi nêu id và tường chủ. Tường thường: thẻ hỏi như cũ | có thẻ hỏi hay không, câu lỗi |
| 4 | S2 | `create_type` với hai bộ tham số sàn, trần ở `selftest-26-12-6.md`; thêm sàn gốc có tôn sóng | Tạo được, Edit Structure đúng bề dày | câu lỗi |
| 5 | S3 | `copy_elements` `{"element_ids":[<tường có cửa, cửa sổ>],"to_level":"Tầng 3"}`; thêm cột, sàn có độ lệch, đồ đạc | Đủ cửa, đúng cao độ, một Ctrl+Z | câu lỗi; ảnh mặt cắt nếu lệch |
| 6 | S10 | `create_stairs` `railings:false`; lặp lại kèm `through_levels`; lặp lại trong `run_steps` | Không lan can, lan can có sẵn còn nguyên, một Ctrl+Z, không thẻ hỏi | câu lỗi (chú ý lỗi mở chế độ sửa cầu thang trong nhóm) |
| 7 | S9 | `create_rooms` `{"level":"…","auto":true}` trên tầng có khe kín rất nhỏ | Phòng khác được tạo, số liền nhau; phòng diện tích 0 đặt từ trước còn nguyên | kết quả JSON |
| 8 | S6 | `set_parameters_by_filter` trên cột kết cấu, `Base Offset` = 150 | Properties đổi đúng 150 | câu lỗi |
| 9 | S7 | `check_model` `{"checks":["duplicates"]}` | Không còn thanh lan can, đố, tấm kính; hai bàn chồng nhau vẫn báo | kết quả JSON |
| 10 | S11 | `create_material` `{"name":"Thử","surface_pattern":"Solid fill","cut_pattern":"<Solid fill>"}` | Tạo được | câu lỗi |
| 11 | S5 | Xoá 20 thứ lần lượt (xoá thật trên bản sao, bấm Đồng ý hoặc Không); lặp lại khi khung chat đang đóng hoặc nằm sau thẻ khác | Mỗi dòng `commands.log` có cột "thẻ:"; không bấm thì không được ghi `ButtonNo` | mọi dòng có mã khác `Yes`, `ButtonNo`, `EscapeOrClose` |
| 12 | S12 | Cài đặt > Kiểm tra hệ thống > Xuất gói báo lỗi | Có `chan-doan-loi.txt` nếu từng có lỗi bất ngờ; không đường dẫn, không tên file | file zip (chỉ xem trên máy, không gửi đi) |

Sau mục 2, 5, 6, 7: bấm thử nút Hoàn tác và Ctrl+Z, đếm đúng một bước mỗi lệnh.
