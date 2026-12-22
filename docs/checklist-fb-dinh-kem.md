# Thử tay: đính kèm ảnh và Word (feedback F2)

Chưa thử với Claude Code thật và Revit thật. Cần máy đã đăng nhập, mở một dự án mới từ template mặc định. Chỉ dùng ảnh,
tài liệu tự tạo để thử, không dùng hồ sơ thật của khách.

| # | Làm gì | Phải thấy gì |
| --- | --- | --- |
| 1 | Bấm **Đính kèm file**, chọn một ảnh mặt bằng (PNG hoặc JPG) | Nhãn "Ảnh: <tên>" có nút **Bỏ**, dòng "File đính kèm được gửi tới máy chủ mô hình cùng tin nhắn." |
| 2 | Gõ "Mô tả những gì thấy trong ảnh" rồi Gửi | Trợ lý tả đúng ảnh; tin của bạn có dòng "Đính kèm: <tên>"; nhãn file biến mất |
| 3 | Gửi tiếp một câu chỉ có chữ, hỏi lại về ảnh đó | Trợ lý vẫn nhớ ảnh, không lỗi |
| 4 | Chụp màn hình (Win+Shift+S), bấm vào ô nhập, Ctrl+V | Có nhãn "Ảnh: ảnh dán 1.png" |
| 5 | Kéo một file .docx (ghi "Tường cao 3200 mm") từ Explorer vào khung chat, gõ "Vẽ một đoạn tường theo tài liệu" | Nhãn "Word: …"; trợ lý dùng đúng 3200 |
| 6 | Chụp một đoạn chữ trong Excel rồi Ctrl+V vào ô nhập | Vẫn dán thành bảng như trước, không thành ảnh đính kèm |
| 7 | Đính kèm một file PDF; một file .zip; một ảnh lớn hơn 10 MB | Mỗi file một câu báo tiếng Việt, không có nhãn file |
| 8 | Chọn 6 ảnh một lần | Chỉ 5 nhãn, báo "Mỗi tin đính kèm tối đa 5 file." |
| 9 | Đính kèm ảnh, chưa gửi, chuyển sang file Revit khác | Nhãn file biến mất, báo "Bạn đã chuyển sang file khác…" |
| 10 | Đính kèm ảnh, rút mạng, Gửi | Báo lỗi mạng, nhãn file còn lại để gửi lại |
| 11 | Ảnh chụp dọc bằng điện thoại | Trợ lý thấy ảnh đúng chiều |
| 12 | Đóng Revit, mở lại file | Lịch sử chỉ có tên file, không có nội dung file hay đường dẫn |
| 13 | Đổi giao diện sáng / tối, thu hẹp khung chat | Nhãn file đọc được, không che ô nhập |

Nếu bước 2 báo "Mình chưa gửi được ảnh này…": ghi lại số phiên bản Claude Code (mục Cài đặt > Kiểm tra hệ thống) và gửi
lại cho người làm add-in. Gửi tiếp một câu chỉ có chữ phải vẫn chạy.
