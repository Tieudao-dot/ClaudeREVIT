# Thử tay quyền "Thư mục dự án" theo máy (Revit 2024 trước)

Chưa chạy trên Revit thật và Google thật. Dùng dự án mới từ template mặc định và một thư mục hồ sơ giả.

## A. Bản thử (chưa nối máy chủ)

1. Mở khung chat: nút hình thư mục **vẫn có**; tạo dự án, gắn file, hỏi "kiểm tra thư mục dự án" chạy như trước.
2. Mục Giới thiệu trong Cài đặt: **không** có dòng "Thư mục dự án: …".

## B. Bản đã nối máy chủ (chỉ khi đã điền link và khoá công khai)

Làm mục 13.6 của `quan-ly-thiet-bi/huong-dan-chu-du-an.md` (máy chủ trước). Máy thử đã Active.

1. Trang Tính năng có dòng của máy, ô "Thư mục dự án" chưa tick. Mở Revit, mở file đã gắn dự án có quy tắc:
   - không có nút thư mục, không có dòng "Dự án: …", không có công tắc hay thẻ nào, không có dòng báo nào;
   - bảng Trợ giúp ("?") không có dòng "Dự án: …";
   - gõ "vẽ một bức tường 4 m": vẽ luôn, không nói gì về quy tắc dự án;
   - gõ "kiểm tra thư mục dự án": trợ lý trả lời máy này không có chức năng đó, không bảo bấm nút "Dự án";
   - nhờ "lập danh sách tờ bản vẽ shop": không lệnh vẽ shop nào chạy;
   - tick "Tự động" lần đầu: thẻ cảnh báo không nhắc "thư mục dự án"; dòng nhắc không có "đọc file".
2. Mục Giới thiệu trong Cài đặt: phần Quản lý thiết bị **không** có dòng về Thư mục dự án.
3. Tick ô trên Sheet, đợi tới lần hỏi kế tiếp (hoặc đóng Revit hơn 30 phút rồi mở lại): nút thư mục hiện; dự án và quy
   tắc cũ còn nguyên; Giới thiệu có dòng "Thư mục dự án: đã cấp".
4. Đang chạy một việc dài, bỏ tick trên Sheet: lượt đang chạy làm xong như cũ; lượt sau mới mất chức năng.
5. Bảng "Dự án" đang mở lúc quyền bị tắt: bảng tự đóng. Thư mục hồ sơ và thư mục `%AppData%\AIchatREVIT\projects` không
   đổi (xem giờ sửa file).
6. Ngắt mạng, mở lại Revit: giữ quyền lần cuối (tối đa 7 ngày).
7. Nhật ký trên Sheet có dòng "Đổi quyền tính năng".
8. Đổi giao diện sáng / tối khi nút thư mục đang hiện: nút vẫn đúng màu.

## C. Hai điểm nhẹ chưa sửa ở bản này (thử để biết)

9. Máy đã bỏ tick, chat một câu về thư mục dự án trong một cuộc; tick lại, đợi nút thư mục hiện rồi **chat tiếp cuộc cũ**:
   trợ lý có thể vẫn nói máy không có chức năng đó (nó còn đọc lời dặn cũ trong cuộc). Bấm "Cuộc mới" thì hết. Chưa thử
   thật.
10. Mở hai cửa sổ Revit, đổi tick trên Sheet rồi để một phiên hỏi được máy chủ trước: nút thư mục ở phiên còn lại đổi
    chậm, tới lượt chat hay lần hỏi kế của phiên đó; thao tác trong bảng "Dự án" đã bị chặn ngay.
