# Thử tay: vẽ shop B2 (Revit 2024)

Lệnh shop (việc A5 trở đi) chỉ hiện khi file thuộc một dự án; phần A và B dưới đây kiểm mọi thứ khác vẫn chạy **như trước**.

## A. Không đổi gì
1. Mở một file chưa thuộc dự án, nhắn "cho mình danh sách tầng" rồi "vẽ một tường dài 5 m ở Level 1". Phải chạy như bản trước.
2. Bấm nút "Dự án", tạo dự án và gắn file, nhắn lại hai câu trên. Vẫn chạy như trước (hỏi đọc quy tắc nếu dự án có quy tắc).
3. Đóng mở Revit: dự án còn nguyên.

## B. Công tắc "nạp lệnh theo nhu cầu" với Claude Code thật (chưa ai thử)
Cần Claude Code bản 2.1.285 trở lên (Cài đặt > Kiểm tra hệ thống xem bản).
1. Cài đặt > bật "Nạp lệnh theo nhu cầu (thử nghiệm)". Nhắn "cho mình danh sách tầng". Phải trả đúng, không báo lỗi công cụ.
2. Nhắn "tạo một bảng thống kê cửa đi" (lệnh không nạp sẵn). Trợ lý phải tự tìm ra lệnh và hỏi/làm như thường; Ctrl+Z hoàn tác được.
3. Nhắn "vẽ 4 tường thành phòng 4×3 m rồi đặt 1 cửa" và xem cả hai lệnh chạy, không có câu "mình không có lệnh đó".
4. Ghi lại: có lỗi gì, trả lời có chậm hơn không. Nếu hỏng thì tắt công tắc (mặc định tắt).

## C. Khi đã có lệnh shop (sau A5 trở đi)
1. File chưa thuộc dự án: nhờ một việc cần lệnh shop. Trợ lý phải bảo tạo hoặc chọn dự án ở nút "Dự án".
2. Gắn dự án rồi nhắn lại đúng yêu cầu: lệnh shop phải chạy, không cần khởi động lại Revit hay bấm "Cuộc mới".
