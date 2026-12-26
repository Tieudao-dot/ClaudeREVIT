# Quyền tính năng theo máy: điểm chờ chủ dự án duyệt

Chưa có mã. Cột "Đề xuất" là thứ sẽ làm nếu không chọn khác.

## 0. Đã chốt (26/12/2026, nút bấm, luồng chính chuyển lại)

| # | Điểm | Chốt |
| --- | --- | --- |
| C1 (a) | Máy mới, máy chưa tick (bản có quản lý thiết bị) | **Mặc định tắt**; bản thử dùng được như nay |
| C2 (b) | Máy không có quyền thì khách thấy gì | **Ẩn hẳn nút thư mục**; dự án, quy tắc không bị xoá, cấp lại là dùng tiếp |

## 1. Hành vi còn chờ

| # | Câu hỏi | Đề xuất | Lựa chọn khác và hệ quả |
| --- | --- | --- | --- |
| C3 | Vẽ shop (19 lệnh) có khoá theo không? | **Khoá theo**: vẽ shop cần dự án | Để vẽ shop chạy khi Thư mục dự án bị khoá: làm thêm đường riêng, và phải quyết vẽ shop có đọc quy tắc dự án không. Muốn cấp riêng vẽ shop thì thêm cột thứ hai (bản này chỉ làm một cột) |
| C4 | Máy bị tắt quyền mở file đã gắn dự án có quy tắc: quy tắc đã lưu có còn tự áp dụng không? | **Không áp dụng**, không báo gì (đúng với ẩn hẳn) | Không áp dụng nhưng báo một dòng: khách biết vì sao bản vẽ khác trước, đổi lại lộ tính năng. Vẫn áp dụng: khách vẫn hưởng một phần tính năng đã tắt |
| C5 | Bản chưa nối máy chủ (gồm bộ cài "-thu") | Đã nêu trong câu hỏi (a): **dùng được như nay** | |
| C6 | Phạm vi khoá ở bảng mục 1 của `ke-hoach.md`; đính kèm file (ảnh, Word) | Khoá mục 1 đến 8, ẩn mục 12, 13; **không** khoá đính kèm | Khoá cả đính kèm: máy bị khoá không gửi được file cho trợ lý |
| C7 | Khi điền link máy chủ vào add-in thì không còn build được bản "-thu" (CI đỏ, có sẵn từ trước) | Làm việc riêng: CI build hai lần, bản "-thu" để trống cấu hình, bản đầy đủ có cấu hình | Bỏ hẳn bản "-thu" khi đã nối máy chủ. Cả hai đều sửa bộ cài / CI, chỉ làm khi cậu đồng ý |

## 2. Câu chữ

| Chỗ | Câu đề xuất |
| --- | --- |
| Tên trang Sheet / cột | "Tính năng" / "Thư mục dự án" |
| Cảnh báo bật "Tự động" khi máy bị khoá | Giữ câu đã duyệt 25/12, chỉ bỏ cụm "đọc file trong thư mục dự án và" (còn "… và gửi ảnh view" sau các việc kể trước đó; soát lại dấu câu khi viết) |
| Bảng Trợ giúp khi máy bị khoá | Bỏ cả dòng "Dự án: …" |
| Mục Giới thiệu khi được cấp | "Thư mục dự án: đã cấp" (chưa cấp thì không hiện) |
| Nhật ký trên Sheet | "Đổi quyền tính năng" |

## 3. Con số

Không thêm số mới. Dùng số đang có: hỏi máy chủ mỗi 60 phút; gửi tin sau 15 phút thì hỏi lại; mở lại Revit trong 30
phút thì chưa hỏi; mất mạng dùng tiếp tối đa 7 ngày; mã ngoại tuyến tối đa 30 ngày. Hệ quả khách thấy: tick hay bỏ
tick có hiệu lực chậm nhất khoảng 90 phút (máy có mạng).

## 4. Quyết định tự chọn

- Add-in mới gặp máy chủ chưa cập nhật: coi là chưa được cấp.
- Máy không ở tình trạng Active (khoá, hết hạn, chờ duyệt…): không được dùng, kể cả bảng "Dự án" (chat đã bị chặn sẵn,
  nay nút thư mục cũng ẩn).
- Quyền chốt theo lượt chat, cả chiều bật lẫn tắt.
- Nhiều dòng cùng mã máy trên trang Tính năng: một dòng chưa tick là không cấp.
