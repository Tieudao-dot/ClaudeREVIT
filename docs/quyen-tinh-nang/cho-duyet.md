# Quyền tính năng theo máy: điểm chờ chủ dự án duyệt

Chưa có mã. Cột "Đề xuất" là thứ sẽ làm nếu không chọn khác.

## 1. Hành vi

| # | Câu hỏi | Đề xuất | Lựa chọn khác và hệ quả |
| --- | --- | --- | --- |
| C1 (a) | Máy mới, máy chưa tick: được dùng Thư mục dự án không? | **Tắt.** Cậu tick máy nào thì máy đó mới có (kể cả máy của cậu) | Bật: máy nào duyệt xong cũng có, cậu chỉ bỏ tick khi muốn chặn |
| C2 (b) | Máy không có quyền thì khách thấy gì? | **Vẫn hiện nút thư mục**, bấm vào thấy lời giải thích, mã máy, liên hệ, nút "Kiểm tra lại" | Ẩn hẳn: gọn hơn, nhưng khách không biết có tính năng; khách đang dùng mà bị tắt sẽ tưởng lỗi |
| C3 | Vẽ shop (19 lệnh) có khoá theo không? | **Khoá theo**: vẽ shop cần dự án | Để vẽ shop chạy khi Thư mục dự án bị khoá: làm thêm đường riêng, và phải quyết vẽ shop có đọc quy tắc dự án không. Muốn cấp riêng vẽ shop thì thêm cột thứ hai (bản này chỉ làm một cột) |
| C4 | Máy bị khoá mở file đã gắn dự án có quy tắc: vẽ thế nào? | **Vẽ không theo quy tắc**, khung chat báo một dòng | Vẫn áp quy tắc đã có (chỉ khoá quản lý và đọc file): khách vẫn được lợi một phần tính năng |
| C5 | Bản chưa nối máy chủ (gồm bộ cài "-thu") | **Giữ như nay**: không hỏi máy chủ, dùng được | Khoá luôn: bản thử không thử được tính năng |
| C6 | Phạm vi khoá ở bảng mục 1 của `ke-hoach.md`; đính kèm file (ảnh, Word) | Khoá mục 1 đến 8; **không** khoá đính kèm | Khoá cả đính kèm: máy bị khoá không gửi được file cho trợ lý |
| C7 | Khi điền link máy chủ vào add-in thì không còn build được bản "-thu" (CI đỏ, có sẵn từ trước) | Làm việc riêng: CI build hai lần, bản "-thu" để trống cấu hình, bản đầy đủ có cấu hình | Bỏ hẳn bản "-thu" khi đã nối máy chủ. Cả hai đều sửa bộ cài / CI, chỉ làm khi cậu đồng ý |

## 2. Câu chữ (dùng khi C2 = hiện)

`{liên hệ}` là liên hệ ghi sẵn trong add-in; `{dự án}` là tên dự án.

| Chỗ | Câu đề xuất |
| --- | --- |
| Tên trang Sheet / cột | "Tính năng" / "Thư mục dự án" |
| Tiêu đề bảng khi khoá | "Thư mục dự án" |
| Nội dung | "Máy này chưa được cấp tính năng Thư mục dự án. Bạn gửi mã máy bên dưới cho {liên hệ} để được cấp nhé." |
| Nút | "Chép mã máy", "Kiểm tra lại" |
| Kiểm tra lại, vẫn chưa cấp | "Máy này vẫn chưa được cấp." |
| Không hỏi được máy chủ | Dùng câu quản lý thiết bị đang có |
| Dòng báo khi file thuộc dự án (C4) | "File này thuộc dự án «{dự án}», nhưng máy này chưa được cấp Thư mục dự án nên mình không áp dụng quy tắc dự án." |
| Mục Giới thiệu | "Thư mục dự án: đã cấp" / "Thư mục dự án: chưa cấp" |
| Nhật ký trên Sheet | "Đổi quyền tính năng" |

## 3. Con số

Không thêm số mới. Dùng số đang có: hỏi máy chủ mỗi 60 phút; gửi tin sau 15 phút thì hỏi lại; "Kiểm tra lại" tối đa 1
lần mỗi phút; mất mạng dùng tiếp tối đa 7 ngày; mã ngoại tuyến tối đa 30 ngày.

## 4. Quyết định tự chọn

- Add-in mới gặp máy chủ chưa cập nhật: coi là chưa được cấp.
- Máy không ở tình trạng Active (khoá, hết hạn, chờ duyệt…): không được dùng, kể cả bảng "Dự án" (chat đã bị chặn sẵn,
  nay bảng cũng không sửa được).
- Quyền chốt theo lượt chat, cả chiều bật lẫn tắt.
- Nhiều dòng cùng mã máy trên trang Tính năng: một dòng chưa tick là không cấp.
