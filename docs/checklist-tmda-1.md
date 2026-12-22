# Thử trên Windows thật: thư mục dự án (TM1)

TM1 chưa có giao diện nên **chưa bấm được gì**. Mọi việc dưới đây thử ở TM4, trên Windows có Revit. Đời 2024 (nền
.NET Framework 4.8) thử riêng vì cloud không chạy được nền này.

| # | Làm gì | Phải thấy gì |
| --- | --- | --- |
| 1 | Tạo dự án, chọn thư mục trong OneDrive (cá nhân, công ty) | Từ chối, nói rõ không hỗ trợ OneDrive |
| 2 | Chọn thư mục thư viện SharePoint / Teams đã đồng bộ về máy; thư mục Dropbox nếu có cài | Từ chối như OneDrive |
| 3 | Chọn thư mục thường trên ổ máy và trên ổ mạng (cả đường `\\máy-chủ\thư-mục` và ổ chữ cái) | Tạo được, liệt kê đúng |
| 4 | Ổ mạng của Windows Server có bật "Data Deduplication" (hỏi người quản trị) | File vẫn liệt kê, không bị coi là lối tắt |
| 5 | Tạo lối tắt junction (`mklink /J`) rồi chọn nó làm thư mục; đặt một junction bên trong thư mục dự án | Cái đầu bị từ chối; cái trong bị bỏ qua, danh sách ghi rõ |
| 6 | Thư mục có file đường dẫn dài hơn 260 ký tự (Revit 2024 và một đời mới) | Danh sách vẫn hiện các file khác; file dài đọc được hoặc báo không mở được |
| 7 | Đang mở file Excel / Word trong Office rồi cho add-in đọc | Đọc được, hoặc báo không mở được; Office không bị ảnh hưởng |
| 8 | Mở file quy tắc `.md` bằng Word (giữ khoá) rồi lưu quy tắc trong add-in | Báo chưa ghi được vào thư mục; đóng Word, kiểm lại thì tự ghi |
| 9 | Đặt file quy tắc thành "Chỉ đọc", lưu quy tắc | Báo chưa ghi được, file giữ nguyên |
| 10 | Lưu quy tắc 2 lần liên tiếp vào thư mục trên ổ mạng, ổ USB định dạng exFAT | File trong thư mục đổi đúng, không còn file `~….tmp` |
| 11 | Rút mạng giữa chừng: liệt kê, đọc file, lưu quy tắc | Báo lỗi sau tối đa 60 giây, Revit không treo |
| 12 | Sửa tay file quy tắc bằng Notepad (lưu UTF-8 và ANSI) | Thẻ "đã đổi", không tự ghi đè |
| 13 | File `.docx`, `.xlsx` thật do Office tạo (có đầu trang, chú thích, trang ẩn) | Nội dung đủ, trang ẩn ghi "(trang ẩn)" |
| 14 | Mở hai Revit cùng lúc, mỗi bên lưu cùng một quy tắc | Bên lưu sau được báo quy tắc đã đổi, không mất chữ |
