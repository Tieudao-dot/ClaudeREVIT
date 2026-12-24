# Cần thử lại trên Revit 2024 thật

**Kết luận: chưa bản sửa nào chạy trên Revit thật.** File này viết để thread Dùng thử đọc từ GitHub và làm theo được ngay. Cài bản
này lên máy chủ dự án phải được chủ dự án đồng ý trong thread Dùng thử.

## Bản cần cài

| Mục | Giá trị |
| --- | --- |
| Nhánh, commit | `rvt/fb-dung-thu-test` @ `c489f531de11c1d6f3245665d6ae43bffa66b464` |
| CI | xanh, lần chạy `51637726460` của repo `Tieudao-dot/ClaudeREVIT` (mức thường: build Revit 2024, test net48) |
| File tải | artifact `AIchatREVIT-addin-c489f531de11c1d6f3245665d6ae43bffa66b464-chi-2024-chua-du`, khoảng 6 MB, ở cuối trang lần chạy đó; GitHub tự xoá ngày 07/01/2027 |

Không lấy file của lần chạy `51635196140`: lần đó đỏ. Thread sửa lỗi chưa mở được file tải (mạng máy cloud chặn chỗ GitHub lưu file),
nên kiểm phiên bản ở bước 3 trước khi thử.

Loại bản: bản build của lần CI thường, chỉ dùng cho Revit 2024. Không phải bộ cài, không phải bản thử mới.

Cài:

1. Đóng Revit. Chép dự phòng thư mục `AIchatREVIT` và file `AIchatREVIT.addin` trong `%AppData%\Autodesk\Revit\Addins\2024\` ra chỗ khác.
2. Giải nén file tải, chép hai thứ cùng tên trong `Revit2024\` vào `%AppData%\Autodesk\Revit\Addins\2024\`.
3. Mở Revit, vào Cài đặt > Kiểm tra hệ thống: phiên bản phải là `26.12.7+c489f531…` (số phiên bản không đổi, chỉ phần sau
   dấu + khác).

Về bản cũ: đóng Revit, chép bản dự phòng lại.

## Cách thử

- Chỉ thử trên **bản sao** của dự án. Không gửi file `.rvt`, ảnh hay cả file nhật ký ra ngoài máy; chỉ chép câu lỗi và các dòng cần.
- Tên tầng, tên loại, id dưới đây lấy từ đợt thử 26.12.6: đổi cho khớp file đang mở.
- Sau mục 2, 5, 6, 7: bấm Ctrl+Z, đếm đúng **một** bước mỗi lệnh; làm lại rồi thử nút Hoàn tác nếu công tắc đang bật.
- Nhật ký ở `%LocalAppData%\AIchatREVIT\logs\`: `commands.log`, `errors.log` (chỉ có khi từng gặp lỗi bất ngờ).

| Thứ tự | Mã | Lệnh, tham số | Phải thấy | Ghi lại |
| --- | --- | --- | --- | --- |
| 1 | **S1** (cách sửa thử, chưa chứng minh) | `create_roof` `{"level":"Tầng 2","roof_type":"Basic Roof: Generic - 9\"","boundary":[{"x_mm":30000,"y_mm":0},{"x_mm":38000,"y_mm":0},{"x_mm":38000,"y_mm":5000},{"x_mm":30000,"y_mm":5000}]}`; thêm một lần dốc 30 độ | Có mái | Được hay không. Còn hỏng: cả khối `create_roof` trong `errors.log` (loại lỗi, `param`, tên hàm), so bảng giả thuyết ở `docs/ban-giao/fb-dung-thu-s1-nghien-cuu.md` |
| 2 | **S4** | `create_room_layout` `{"level":"Tầng 1","floors":true,"rooms":[{"name":"A","x_mm":30000,"y_mm":0,"w_mm":4000,"h_mm":3000}]}`; lặp lại với 3 phòng | Tạo được, không tự huỷ | Còn huỷ: nguyên câu lỗi, nhất là phần "New elements by category". Trên file lớn: thời gian chạy lệnh |
| 3 | **S8** | `delete_elements` `{"element_ids":[<id đố tường kính>]}`; rồi một tường thường | Đố: KHÔNG có thẻ hỏi, câu lỗi nêu id và tường chủ. Tường thường: có thẻ hỏi | Có thẻ hay không, nguyên câu lỗi. Thẻ vẫn hiện với đố nghĩa là Revit không báo trước được: ghi câu lỗi sau khi đồng ý |
| 4 | S2 | `create_type` với hai bộ tham số sàn, trần ở mục S2 của `selftest-26-12-6.md`; thêm sàn gốc có tôn sóng | Tạo được, Edit Structure đúng bề dày | câu lỗi |
| 5 | S3 | `copy_elements` `{"element_ids":[…],"to_level":"Tầng 3"}` với: (a) một **sàn**, thử đầu tiên; (b) tường có cửa, cửa sổ; (c) cột có đỉnh gắn tầng trên, cột có đỉnh gắn chính tầng chân; (d) đồ đạc; (e) lặp lại (b) xuống tầng dưới; (f) một đường phân phòng | (a) đến (e): đủ cửa, đúng cao độ, chiều cao không đổi, bảng thống kê ghi tầng mới. (f): từ chối, không đổi gì | câu lỗi; tầng chân, tầng đỉnh, độ lệch của bản sao trong Properties |
| 6 | S10 | `create_stairs` có `"railings":false`; lặp lại kèm `through_levels`; lặp lại trong `run_steps` | Không lan can, lan can có sẵn còn nguyên, không thẻ hỏi | câu lỗi; `railings_removed`, `railings_note` trong kết quả so với lan can thật còn lại |
| 7 | S9 | `create_rooms` `{"level":"…","auto":true}` trên tầng có khe kín rất nhỏ | Phòng khác được tạo, số liền nhau; phòng diện tích 0 đặt từ trước còn nguyên | kết quả JSON |
| 8 | S6 | `set_parameters_by_filter` trên cột kết cấu, `Base Offset` = 150 | Properties đổi đúng 150 | câu lỗi |
| 9 | S7 | `check_model` `{"checks":["duplicates"]}` | Không còn thanh lan can, đố, tấm kính; hai bàn chồng nhau vẫn báo | kết quả JSON |
| 10 | S11 | `create_material` `{"name":"Thử","surface_pattern":"Solid fill","cut_pattern":"<Solid fill>"}` | Tạo được | câu lỗi |
| 11 | **S5** (chưa chữa gốc, chỉ ghi lý do) | Xoá 20 thứ lần lượt, có lần Đồng ý, có lần Không; lặp lại khi khung chat đang đóng và khi thẻ khác đang mở; thêm `create_openings` kiểu shaft khi đã vượt 50 phần tử | Mỗi dòng `commands.log` có cột "thẻ:". Không bấm thì không được ghi `ButtonNo` | Mọi dòng có mã khác `Yes`, `ButtonNo`, `EscapeOrClose`, kèm thời gian lệnh và việc đang làm lúc đó: đây là dữ liệu để tìm gốc |
| 12 | S12 | Cài đặt > Kiểm tra hệ thống > Xuất gói báo lỗi | Có `chan-doan-loi.txt` nếu từng có lỗi bất ngờ; không đường dẫn thư mục người dùng, không tên file dự án | chỉ xem trên máy, không gửi đi |

## Báo thread Dùng thử

24/12/2026: thread Sửa lỗi dùng thử nhắn thẳng một lần, hệ thống từ chối (thread đó đang nối máy của chủ dự án), không thử lại. Chủ dự án
mở thread Dùng thử và bảo đọc file này.
