# Thử tay: bớt thông báo lúc mới vào dùng (feedback F4)

Cần Windows có Revit. Để thử "lần đầu": đóng Revit, xoá `greeting.json`, `admin-skill-card.json`, `first-run.json` trong
`%LocalAppData%\AIchatREVIT\settings\` (không xoá thư mục khác).

| # | Làm gì | Phải thấy |
| --- | --- | --- |
| 1 | Mở Revit, mở dự án mới, mở khung chat; bấm "Bắt đầu" ở màn hình giới thiệu | Một thẻ lời chào; khối "Bắt đầu nhanh" như cũ |
| 2 | Đóng Revit, mở lại, mở khung chat | Không có màn hình giới thiệu, không có lời chào |
| 3 | Cài đặt > Giới thiệu | Vẫn xem được tên, liên hệ, số phiên bản |
| 4 | Đăng xuất Claude, mở lại Revit | Chỉ một dòng nhắc và nút "Đăng nhập"; không có thẻ "Bắt đầu"; không có tin dài |
| 5 | Bấm "Đăng nhập", làm theo | Đăng nhập được; dòng nhắc biến mất |
| 6 | (Máy chưa cài Claude Code) mở khung chat | Một dòng nhắc và nút; không có tin hướng dẫn dài. Cài đặt > "Kiểm lại" thì có |
| 7 | Gửi câu đầu tiên trong phiên | Không có tin "Claude Code … mới hơn bản đã đối chiếu" |
| 8 | (Bản có quản lý thiết bị) gán một skill Admin trên Sheet, mở khung chat | Thẻ một dòng kèm nút "Xem" |
| 9 | Không bấm gì, đóng Revit, mở lại | Thẻ ở đầu khung không hiện lại; Thêm ▾ > Skill vẽ vẫn thấy skill chờ xem, tắt |
| 10 | Bấm "Xem", đọc, bật | Skill bật được; chưa xem thì không bật được |
| 11 | Sửa nội dung skill đó trên Sheet, chờ add-in tải | Thẻ một dòng hiện lại |
| 11b | Đóng khung chat, gán skill Admin mới trên Sheet, chờ add-in tải, đóng Revit; mở lại | Thẻ một dòng hiện (chưa ai thấy nên chưa tính) |
| 11c | Gỡ skill đã xem trên Sheet, mở khung chat; gán lại đúng skill đó | Thẻ một dòng hiện lại, skill đang tắt, phải xem lại |
| 12 | (Máy bị khoá / hết hạn) | Thẻ chặn vẫn hiện như cũ |
| 13 | Mở khung hẹp nhất, giao diện tối | Thẻ một dòng đọc được, nút không che chữ |
