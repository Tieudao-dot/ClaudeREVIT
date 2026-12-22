# Thử tay chỗ giao nhau của bản gộp 23/12

Cần Revit trên Windows, Claude Code đã đăng nhập, một file dự án có thư mục dự án và ít nhất một quy tắc, một file thứ hai
không thuộc dự án. Dùng dự án mẫu, không dùng dữ liệu khách.

| # | Làm | Phải thấy |
| --- | --- | --- |
| 1 | Gõ: "hỏi mình chiều cao tường bằng nút bấm, rồi vẽ một bức tường" | Cửa sổ câu hỏi có nút lựa chọn và nút "Đóng"; bấm một nút thì trợ lý vẽ theo |
| 2 | Lượt đọc file dự án: khi thẻ "Đọc / Không đọc" đang mở, bấm Dừng | Cửa sổ thẻ đóng, không file nào được đọc, không thẻ nào hiện thêm |
| 3 | Như 2 nhưng bấm X trên cửa sổ thẻ, rồi lần khác bấm Esc trong khung chat | Đều là không đọc |
| 4 | Đóng khung chat trong lúc trợ lý đang làm việc với dự án | Không đọc file nào; không có gì được vẽ mà chưa hỏi |
| 5 | Lệnh xoá trong file dự án | Trợ lý đọc quy tắc trước; thẻ xác nhận xoá hiện riêng, chỉ "Đồng ý" trên thẻ đó mới xoá |
| 6 | Đã đọc quy tắc, chuyển qua lại giữa hai view cùng file rồi vẽ tiếp | Vẽ ngay, không đọc lại |
| 7 | Chuyển sang file không thuộc dự án, hỏi trợ lý về file dự án | Trợ lý không có lệnh dự án; chuyển về thì có lại |
| 8 | "Lưu thành" tên mới | Bảng Dự án hỏi có gắn file mới không; lịch sử chat đi theo file mới |
| 9 | Đóng Revit, mở lại, nối tiếp cuộc cũ, bảo vẽ | Trợ lý đọc lại quy tắc trước khi vẽ |
| 10 | Đính kèm một file Word và một ảnh tên có dấu `@`, gửi trong file dự án | Trả lời bình thường; không nội dung file nào trên máy bị kéo vào ngoài hai file đó |
| 11 | Xuất cuộc trò chuyện sau khi trợ lý đọc file dự án | File xuất chỉ có tên file đính kèm, không có nội dung Word đính kèm |
| 12 | Thu khung chat hẹp nhất (khoảng 240 px), mở lần lượt Dự án, Lịch sử, Skill, Trợ giúp | Nút thư mục và "Cuộc mới" không bị che; một lúc một bảng; Esc đóng bảng |
| 13 | Bật "nạp lệnh theo nhu cầu", làm lại 1 và 5 | Trợ lý tìm được lệnh hỏi đáp và lệnh quy tắc |
