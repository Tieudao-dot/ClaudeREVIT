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
| 15 | `mklink /J D:\LoiTat D:\Thuong`, chọn `D:\LoiTat\NhaA` làm thư mục dự án; làm lại với lối tắt trỏ vào OneDrive | Cái đầu nhận, đọc và lưu quy tắc được; cái sau từ chối như OneDrive |
| 16 | Chọn thư mục trên ổ ánh xạ (vd `Z:\HoSo`), trên ổ tạo bằng `subst`, và trên ổ ảo nếu có (ổ RAM, VeraCrypt) | Nhận được. Ổ nào bị báo "không lần ra vị trí thật" thì ghi lại loại ổ |
| 17 | Tạo dự án bằng `Z:\HoSo`, rồi tạo dự án thứ hai bằng đường `\\máy\chia-sẻ\HoSo` cùng chỗ | Cái thứ hai báo thư mục đã thuộc dự án khác |
| 18 | Chọn `D:\`, chọn `Z:\`, gõ `\\máy\chia-sẻ` (nguyên ổ chung); rồi chọn một thư mục con trong ổ chung đó | Ba cái đầu bị từ chối, bảo chọn một thư mục cụ thể; thư mục con nhận |
| 19 | Mở một file Word trong thư mục dự án rồi liệt kê | Không thấy file `~$…` |
| 20 | Dự án có vài quy tắc trên ổ mạng, rút mạng, kiểm quy tắc; cùng lúc mở Revit thứ hai lưu quy tắc | Chờ tối đa khoảng 60 giây một lần (không nhân số file); Revit thứ hai không bị báo "bận" |
| 21 | Xoá một file trong `%AppData%\AIchatREVIT\projects\rules\…` rồi kiểm quy tắc | Báo đúng tên quy tắc hỏng, quy tắc khác vẫn áp dụng, lấy lại được từ thư mục dự án |
| 22 | Mở file quy tắc trong `AIchatREVIT\` bằng Word, để nguyên; tạo dự án mới trên thư mục đó (sau khi gỡ dự án cũ) | Danh sách nhập quy tắc không có file `~$…` |
| 23 | Trên Revit 2024 và một đời mới: thư mục dự án ở ổ máy, ổ mạng `\\máy\chia-sẻ\thư-mục`, ổ ánh xạ, ổ `subst`, đường DFS nếu có, chọn bằng tên ngắn kiểu `HOSOCU~1`, gõ sai hoa thường; đọc tài liệu, lưu và kiểm quy tắc | Đọc và lưu được. **Không** cái nào báo "không an toàn" (nếu có: ghi lại loại ổ và đường dẫn) |
| 24 | Mở file Word / Excel trong thư mục, bấm Lưu liên tục trong lúc cho add-in đọc; hai Revit cùng lưu một quy tắc | Đọc được hoặc báo không mở được, không báo "không an toàn" |
| 25 | (Cần Developer Mode) trong thư mục dự án: `mklink bi-mat.txt C:\Users\<tên>\ngoai.txt`, liệt kê rồi đọc; thay một file đang có bằng lối tắt như vậy sau khi liệt kê | Bị bỏ qua khi liệt kê; đọc thì báo không an toàn, không thấy chữ của file ngoài |
| 26 | Ổ mạng có người dùng không được xem thư mục cha của thư mục dự án; NAS (Synology, QNAP) nếu có | Đọc và lưu được |
