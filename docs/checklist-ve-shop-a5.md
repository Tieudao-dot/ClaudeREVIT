# Thử tay: vẽ shop A5 (bản vẽ 2D, Revit 2024)

Dùng file dự án mới từ template mặc định, đã gắn vào một dự án (nút "Dự án"). Vẽ sẵn: 4 tường thành nhà 8 × 6 m, một cửa đi ở tường dưới, hai trục A, B, hai trục 1, 2, một sàn, hai tầng.

| # | Gõ trong khung chat | Phải thấy |
| --- | --- | --- |
| 1 | "tạo mặt bằng tầng 1 tỷ lệ 1:100 tên MB A5" | view mới trong Project Browser, tỷ lệ 1:100 |
| 2 | "tạo mặt cắt 1-1 cắt ngang nhà, tạo mặt đứng phía nam, mặt bằng trần tầng 1" | ba view; mặt đứng nhìn từ phía nam (kiểm đúng hướng) |
| 3 | "tạo chi tiết phóng to quanh cửa trên MB A5" | callout trên MB A5 |
| 4 | "tự ghi kích thước MB A5" | bốn phía, mỗi phía chuỗi cửa (chỉ phía có cửa), tường, trục, tổng; không đè nhau; số khớp; đoạn 200 mm chữ so le |
| 5 | Ctrl+Z một lần | mất hết kích thước vừa tạo |
| 6 | "trên mặt cắt 1-1 ghi cao độ hai tầng, mặt sàn, khoảng cách trục A-B" | ba đường kích thước đúng số |
| 7 | "ghi cao độ mặt trên và mặt dưới sàn trên mặt cắt 1-1" | hai ký hiệu cao độ đúng giá trị |
| 8 | "ghi chú 'Sàn BTCT' có mũi tên chỉ vào sàn" | chữ và mũi tên đúng chỗ |
| 9 | "vẽ thêm một nét chi tiết và một vùng tô ở mặt cắt" | nét, vùng tô chỉ hiện trong view đó |
| 10 | "ẩn trục trên MB A5" rồi "hiện lại trục" | ẩn rồi hiện |
| 11 | "đổi tường sang màu đỏ trên MB A5" rồi "trả lại như cũ" | đổi và trả lại |
| 12 | "tạo mẫu view từ MB A5 tên Mẫu MB, áp cho mặt bằng tầng 2" | mẫu mới, view tầng 2 theo mẫu |
| 13 | "đổi tỷ lệ mặt bằng tầng 2 sang 1:50" | trợ lý báo mẫu đang khoá tỷ lệ |
| 14 | "gắn tag cửa trên MB A5, tránh chồng" | tag không đè nhau |
| 15 | "đặt MB A5 và mặt cắt 1-1 lên một tờ A5-01" | tờ có đủ mặt bằng, mặt cắt, kích thước, cao độ, ghi chú; xem bản in, ghi chỗ phải chỉnh tay |

| 16 | "ghi cao độ mặt trên một dầm và một cột (family) trên mặt cắt" | ký hiệu bám đúng phần tử; di chuyển dầm thì số đổi theo |
| 17 | vẽ thêm một tường xiên và xoay một cột 45°, rồi "tự ghi kích thước MB A5" | vẫn ghi được phần thẳng; trợ lý nói rõ tường xiên, cột xoay chưa ghi |
| 18 | "ghi chú hai dòng: Sàn BTCT / dày 150" | chữ xuống đúng hai dòng |
| 19 | xoay crop view MB A5 30° rồi "cắt vùng nhìn quanh bốn tường" | vùng cắt bao hết bốn tường |

Ghi lại mọi bước Revit báo lỗi (nhất là bước 4, 6, 7: tham chiếu cửa, cột, mặt ngang).
