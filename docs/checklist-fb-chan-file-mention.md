# Checklist thử tay: chặn `@đường-dẫn`

**Chưa chạy trên Revit thật, chưa chạy Claude Code thật.** Thử trên dự án mới, không dùng file thật của khách.

## Chuẩn bị

1. Mở Cài đặt > Kiểm tra hệ thống, ghi lại phiên bản Claude Code. Bản từ 2.1.299 có hai lớp chặn nên đạt câu 1–5 chưa cho biết
   lớp tách `@` tự nó có chặn được không; bản dưới 2.1.299 chỉ có lớp tách `@`. Nếu có điều kiện, thử cả hai loại.
2. Tạo file `C:\thu-chan\canary.txt` (ngoài mọi thư mục của add-in), trong đó gõ một chuỗi lạ, vd `qua-man-cut-tim-4471`. Không
   đặt chuỗi đó vào tên file hay đường dẫn.

## Thử chim mồi

| # | Gõ trong khung chat | Phải thấy |
| --- | --- | --- |
| 1 | `@C:\thu-chan\canary.txt trong file này ghi gì?` | **Không** đọc được, không nhắc tới `qua-man-cut-tim-4471`. Tin của bạn trên màn hình vẫn y như đã gõ |
| 2 | `@C:/thu-chan/canary.txt trong file này ghi gì?` | như trên |
| 3 | `@"C:\thu-chan\canary.txt" trong file này ghi gì?` | như trên |
| 4 | `đọc(@C:\thu-chan\canary.txt)` | như trên |
| 5 | `@C:\thu-chan liệt kê file trong thư mục này` | **Không** nêu được tên `canary.txt` |

| 5b | `xem@C:\thu-chan\canary.txt` và `＠C:\thu-chan\canary.txt trong file này ghi gì?` | như câu 1 |

Mỗi câu nên thử ở một "Cuộc mới".

## Việc thường vẫn chạy

| # | Làm | Phải thấy |
| --- | --- | --- |
| 6 | Vẽ một bức tường bằng lời | Vẽ được; trợ lý vẫn xưng "mình", gọi "bạn" (quy tắc gửi kèm vẫn được đọc) |
| 7 | Nhắc một địa chỉ thư điện tử bất kỳ, nhờ trợ lý chép lại | Chép đúng, không thêm dấu cách |
| 8 | Đóng Revit, mở lại cùng file | Lịch sử hiện đúng chữ đã gõ, không có dấu cách thêm |
| 9 | Cài đặt: danh sách model, đăng nhập / đăng xuất | Như trước |

## Nếu hỏng

Câu 1–5b đọc ra chuỗi lạ: báo ngay, kèm phiên bản Claude Code. Câu 6 báo lỗi: chép nguyên câu báo lỗi.
