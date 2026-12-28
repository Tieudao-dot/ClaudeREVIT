# Thử tay: đọc DWG, DXF trong thư mục dự án (Revit 2024)

Chuẩn bị: một thư mục thử, chép vào 2–3 file DWG thật (nhiều đời AutoCAD), 1 DXF, 1 DWG có chữ font `.VnTime` hay VNI,
1 file `.txt` đổi đuôi thành `.dwg`. Ghi lại ngày sửa của từng file. Mở Revit 2024, tạo dự án trỏ vào thư mục đó.

| Bấm / gõ | Phải thấy |
| --- | --- |
| "Liệt kê file trong thư mục dự án" | Các `.dwg`, `.dxf` có trong danh sách và được ghi là đọc được |
| "Đọc bản vẽ số N rồi tóm tắt layer, kiểu chữ, khung tên" | Cửa sổ hỏi trước khi đọc, nêu tên file; bấm "Đọc" thì có tóm tắt |
| Bấm "Không đọc" ở một lần khác | Không có nội dung nào được đọc |
| So tóm tắt với AutoCAD (LAYER, STYLE, DIMSTYLE, khung tên, layout, tỷ lệ khung nhìn) | Khớp; ghi lại mọi chỗ lệch kèm tên file |
| Chọn 3 kích thước trong AutoCAD, hỏi trợ lý về chúng | Số đo đúng; chỗ ghi đè thấy cả số đo và số ghi |
| Đọc DWG có font cũ | Trợ lý báo có N đoạn chữ font cũ không đọc; không đoán chữ |
| Đọc file `.txt` đổi đuôi `.dwg` | Báo file hỏng; Revit vẫn chạy |
| DWG có xref | Chỉ nêu tên file xref, không tự đọc |
| "Rút các quy tắc trình bày từ bản vẽ này" | Thẻ "Các ý rút ra", mỗi ý kèm tên file DWG; tick mới thành quy tắc |
| Xem ngày sửa các file | Không đổi |
| Xem Task Manager sau khi đọc xong | Không còn `AIchatREVIT.CadReader.exe` |
