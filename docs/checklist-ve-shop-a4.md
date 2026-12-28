# Thử tay: đọc file Revit (.rvt, .rfa) trong thư mục dự án (Revit 2024)

Phần này CHỈ kiểm được trên Revit thật; bản build chưa chạy trên Revit lần nào. Làm trên bản sao file thử, không dùng file
đang làm việc thật.

## Chuẩn bị

Thư mục thử chứa: một `.rvt` thường (có tờ, khung tên, mẫu view, bảng thống kê) lưu bằng Revit 2024; một `.rvt` lưu bằng
Revit 2023 hoặc cũ hơn; một `.rvt` lưu bằng Revit 2025+ (nếu có); một file trung tâm nhóm làm việc (workshared) kèm file
liên kết; một `.rfa` cửa hoặc khung tên; một `.txt` đổi đuôi thành `.rvt`; một `.rvt` rất lớn (trên 100 MB nếu có). Ghi lại
ngày sửa và dung lượng từng file. Mở Revit 2024, vẽ một dự án khác (chưa lưu cũng được), tạo dự án trỏ vào thư mục thử.

| Bấm / gõ | Phải thấy |
| --- | --- |
| "Liệt kê file trong thư mục dự án" | `.rvt`, `.rfa` có trong danh sách, kèm đời Revit lưu và "nhóm làm việc / trung tâm" đúng; file 2025+ ghi không đọc được, đề nghị mở bằng đúng đời; Revit không đơ |
| So đời lưu với Manage > hộp thoại mở file (hoặc mở tay) | Khớp. Nếu trợ lý nói "chưa rõ đời lưu" thì ghi lại tên file (bộ xem nhanh chưa hiểu file đó) |
| "Đọc file số N" (rvt thường) | Thẻ hỏi có dung lượng, đời lưu, câu nhắc Revit sẽ bận. Bấm "Đọc": Revit bận một lúc, không hộp thoại đứng chờ, không view mới nào hiện lên |
| Đối chiếu tóm tắt với khi mở file bằng tay | Danh sách tờ (số, tên, khung tên, lần sửa), mẫu view và tỷ lệ, kiểu chữ, kiểu kích thước, khung tên và thông số, tầng và trục, loại cấu kiện, cột bảng thống kê khớp. Ghi mọi chỗ lệch |
| Bấm "Không đọc" một lần | Không có gì được mở |
| Đọc file đời cũ hơn | Mở được (lâu hơn), không hỏi lưu khi đóng; file gốc không đổi |
| Đọc file đời mới hơn | Báo đời của file, không mở; Revit vẽ tiếp bình thường |
| Đọc file trung tâm workshared | Không nạp file liên kết, không tạo file local, không chạm file trung tâm (xem thời gian sửa, không có thư mục _backup mới cạnh nó); tóm tắt nói số lượng có thể thiếu vì workset đóng |
| Ghi lại: số đếm ở file workshared so với mở bằng tay | (ghi số lệch; chủ dự án quyết có mở workset hay không) |
| Đọc file có file liên kết thiếu / cần add-in khác | Không đơ vì hộp thoại; trợ lý nói Revit hiện hộp thoại và phần có thể thiếu. Nếu vẫn hiện hộp thoại phải bấm tay: ghi tên hộp thoại |
| Đọc `.txt` đổi đuôi `.rvt` | Báo hỏng; Revit vẽ tiếp bình thường |
| Đọc `.rfa` | Category, loại, thông số, công thức khớp với Family Types |
| Đọc 2 file Revit một lượt | Mỗi lệnh mở một file, hỏi một lần; sau đó vẽ tường bình thường |
| Sau khi đọc: nhìn view đang vẽ | Không đổi view, không đổi tài liệu đang xem |
| Sau khi đọc: nhìn khung chat | Cuộc trò chuyện giữ nguyên (không nhảy sang lịch sử của file mở ngầm), không báo "đổi file"; nút Hoàn tác không có thêm bước nào; thẻ gắn dự án không đổi |
| Bấm Ctrl+Z | Chỉ lùi việc của bạn, không lùi gì của việc đọc |
| Đang mở một file rồi đọc chính file đó trong thư mục | Trợ lý nói đọc bản đã lưu trên đĩa; file đang mở không đổi |
| Xem ngày sửa và dung lượng mọi file thử | Không đổi |
| Mở `%LocalAppData%\AIchatREVIT\temp\revit-read` | Trống (hoặc chỉ còn đúng bản đang mở) |
| Đọc file rất lớn, xem thời gian | Ghi số giây; Revit không treo vĩnh viễn |
| Tắt ngang Revit (Task Manager) giữa lúc đọc, mở lại Revit | Bản tạm sót được dọn sau khi mở lại |
| Trong cùng một tin, yêu cầu đọc lại đúng file Revit vừa đọc | Thẻ hỏi hiện lại trước khi Revit mở |
| Nhờ vẽ quá 50 phần tử kèm đọc file Revit trong cùng tin; để thẻ xác nhận vẽ treo khoảng 2 phút rồi mới bấm | Revit không mở file giữa lúc thẻ đang chờ; không lỗi giao dịch; việc đọc file báo "Revit đang bận" hoặc chạy sau |
| Đọc file đời cũ có cảnh báo khi nâng cấp | Mở xong, không bị báo "không mở được" chỉ vì cảnh báo; không hộp thoại đứng chờ |
| Đọc file có liên kết Revit, CAD và bảng keynote | Tóm tắt nêu tên file liên kết; Manage Links của file gốc (mở tay) vẫn như cũ |
| Cài add-in khác có hộp thoại khi mở file (nếu có), đọc một file | Ghi tên hộp thoại nào còn đứng chờ; sau khi đọc, hộp thoại của Revit ở việc khác (ví dụ đóng file chưa lưu) vẫn hiện như thường |
