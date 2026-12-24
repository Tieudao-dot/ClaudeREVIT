# Thử tay: skill khung quy trình vẽ shop (Revit 2024)

Chưa chạy trên Revit thật và với Claude Code thật. Cần: Revit 2024, một mô hình nhỏ có sẵn trục, tường, cửa, phòng và ít nhất
một khung tên; hai thư mục công trình trên ổ máy, mỗi thư mục một file chữ ghi quy cách **khác nhau** (số hiệu tờ, tên view,
tỷ lệ, cách đánh số cửa, định dạng nộp).

## A. Thêm skill

1. Khung chat → **Thêm ▾** → **Skill vẽ** → **Thêm…** → chọn `SKILL-VE-SHOP.md`. Phải thấy bản xem trước, không báo lỗi.
2. Để trống ô **Bật skill sau khi lưu**, bấm **Thêm**: có skill `you/ve-shop`, đang tắt. Tích ô cạnh tên để bật.

## B. File chưa thuộc dự án

3. Mở một file Revit chưa gắn dự án, gõ `/ve-shop làm bộ shop`. Phải thấy: trợ lý không vẽ gì, nhờ bấm nút **Dự án** để tạo
   hoặc chọn dự án rồi gắn file.

## C. Dự án thứ nhất

4. Tạo dự án, chọn thư mục thứ nhất, gắn file. Gõ `/ve-shop làm bộ shop tường và cửa tầng 1`.
5. Phải thấy: liệt kê file, **thẻ xin phép** trước khi đọc. Bấm Không một lần: trợ lý không đọc, không xin lại trong lượt.
6. Đồng ý đọc. Phải thấy ba thẻ "Các ý rút ra" và trợ lý nói thẻ nào là nhóm nào;
   ở mỗi thẻ chọn **Tạo quy tắc mới** tại ô **Thêm vào**, đặt tên "Chuẩn trình bày", "Quy cách số liệu", "Quy trình trình
   duyệt".
7. Gõ "xong rồi": trợ lý đọc lại quy tắc, tóm tắt, hỏi chỗ còn thiếu (không tự điền số), rồi đưa bảng danh sách tờ và chờ.
8. Duyệt danh sách: trợ lý làm từng tờ, dừng sau mỗi tờ; tên, số hiệu đúng như quy tắc; phần chưa có lệnh (tỷ lệ, ghi chú,
   cao độ, lần sửa) được liệt kê để làm tay.
9. Tự kiểm: có gọi soát lỗi mô hình, liệt kê lỗi và nói rõ chỗ phải kiểm bằng mắt. Xuất PDF vào thư mục xuất của add-in.
10. Chép một file góp ý vào thư mục, nhờ sửa: trợ lý lập bảng góp ý → tờ → cách sửa và chờ duyệt trước khi sửa.

## D. Dự án thứ hai

11. Mở file khác, tạo dự án với thư mục thứ hai, **không sửa skill**, làm lại bước 4–8. Kết quả phải theo đúng chuẩn thứ hai,
    không lẫn số hiệu hay tên của dự án thứ nhất.
