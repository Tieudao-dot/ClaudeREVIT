# Thử tay: vẽ shop A6 (đánh số, bảng khối lượng, đặt lên tờ, đối chiếu; Revit 2024)

Dùng file dự án mới từ template mặc định đã gắn vào một dự án (nút "Dự án"). Vẽ sẵn: ba tường dài 4 m, hai tường dài 2,5 m, hai cột cùng loại, một cửa, một sàn, hai trục mỗi phương, một mặt cắt; nạp khung tên và tag tường.

| # | Gõ trong khung chat | Phải thấy |
| --- | --- | --- |
| 1 | "đánh mã tường T-01, T-02… tường giống nhau cùng mã" | hai mã; ba tường dài cùng mã, hai tường ngắn cùng mã; Ctrl+Z một lần là hết |
| 2 | vẽ thêm một tường dài 4 m, "đánh mã tiếp cho tường chưa có mã" | tường mới nhận đúng mã của tường dài; mã cũ không đổi |
| 3 | sửa tay Mark một tường dài thành T-99, "đánh mã lại" | trợ lý báo nhóm có hai mã khác nhau, không tự ghi đè |
| 4 | "đánh mã cột theo lưới trục, mỗi cột một mã" | mã kiểu A-1; kiểm trục đúng |
| 5 | "gắn tag tường trên mặt bằng tầng 1 và trên mặt cắt" | tag hiện đúng mã; trên mặt cắt tag đặt đúng tường |
| 6 | "lập bảng khối lượng tường: Mark, Type, Length (mm, 0 số lẻ), Count, gộp theo Mark, có tổng" | bảng đúng cột; số lượng theo mã khớp đếm tay |
| 7 | "bảng khối lượng tường chỉ tầng 1" và "bảng bóc vật liệu tường" | bảng lọc đúng; bảng vật liệu có Material: Name, Volume |
| 8 | "đặt mặt bằng tầng 1 và bảng khối lượng lên tờ S-01" | tờ mới có khung tên; hai thứ không chồng nhau, nằm trong khung; bảng không đè ô khung tên (nếu đè, nói "chừa 180 mm bên phải") |
| 9 | "đặt thêm mặt cắt lên tờ S-01" | thêm vào chỗ trống |
| 10 | "ghi người vẽ là An, ngày 24/12, tên công trình Nhà thử lên khung tên tờ S-01" | đúng ô; trợ lý nói ô nào là thông tin dự án (hiện trên mọi tờ) |
| 11 | "đối chiếu mã giữa tờ S-01 và bảng" | số lượng theo mã; nói rõ mã thiếu hay thừa |

## Chung mã phải giống nhau thật (bắt buộc thử, phần đọc hình chưa chạy trên Revit thật)

| # | Làm | Phải thấy |
| --- | --- | --- |
| 12 | hai tường 4 m rời nhau, cửa cách đầu trái 0,5 m ở tường này và cách đầu phải 0,5 m ở tường kia (cùng mặt ngoài), "đánh mã tường" | hai mã khác nhau |
| 13 | chép (Copy) một tường có cửa, xoay (Rotate) bản chép 90°, đánh mã | hai tường cùng mã |
| 14 | hai dầm cùng dài, một dầm cắt vát một đầu; hai sàn chữ L là gương của nhau | mã khác nhau |
| 15 | chép nhiều cột, đồ đạc cùng loại | cùng mã (nếu khác: ghi lại loại family) |
| 16 | đánh mã vài trăm phần tử | Revit không đứng quá lâu (ghi số giây) |

Ghi lại mọi lỗi Revit (nhất là bước 6, 7: định dạng đơn vị, tổng, lọc; bước 8: kích thước bảng trên tờ).
