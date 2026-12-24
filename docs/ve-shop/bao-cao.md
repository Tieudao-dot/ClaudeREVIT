# Báo cáo: phần lõi vẽ shop, bản thử 26.12.7

**Kết luận: đã làm xong mã cho cả 11 việc của kế hoạch, bộ cài thử đã có. Chưa phần nào chạy trên Revit thật**, nên mọi chữ "đạt" dưới đây là đạt trên
mô hình giả lập và trên máy Windows của CI. Bước quyết định bây giờ là cậu thử tay trên Revit 2024.

## Kết quả kiểm

- Mỗi việc do một agent viết, một agent khác test. Thêm một lượt test tổng thể bằng agent chưa làm việc nào.
- CI Windows xanh toàn bộ: bốn đời Revit build được, hơn 6 000 bài test trên cả ba nền, thử cài, cài đè và gỡ thật.
- Lệnh ghi cũ cho kết quả như bản 26.12.6. Chốt an toàn chỉ chặt hơn.

## Dùng được gì

| Bước | Gõ ví dụ | Add-in làm |
| --- | --- | --- |
| Đọc mẫu | "đọc các bản DWG và PDF trong thư mục dự án" | Đọc DWG, DXF, PDF, Word, Excel, `.rvt`, `.rfa`; hỏi trước khi đọc; rút ý cho cậu duyệt thành quy tắc |
| Danh sách tờ | "đề xuất danh sách tờ theo quy tắc rồi lưu" | Lập bảng, cậu đồng ý mới lưu |
| Vẽ | "tạo mặt cắt 1-1", "tự ghi kích thước mặt bằng tầng 1" | View, tỷ lệ, mẫu view, kích thước, cao độ, ghi chú, nét chi tiết |
| Mã và bảng | "đánh mã tường, giống nhau chung mã, lập bảng, đặt lên tờ S-01" | Đánh mã, lập bảng, xếp tờ, đối chiếu mã trên bản vẽ với bảng |
| Kiểm | "dò va chạm dầm và cửa đi", "tự kiểm bộ tờ" | Tìm va chạm (cả file liên kết), tờ trống, thiếu kích thước, thiếu tag |
| Trình | "xuất bộ A101, A102 ra một PDF", "đọc góp ý rồi ghi vào sổ" | Xuất PDF / DWG, ghi sổ trình duyệt, tạo lần sửa và mây |

Lệnh vẽ shop chỉ hiện khi file Revit đang mở thuộc một dự án. Skill `ve-shop` chưa nằm trong bộ cài, cậu thêm tay (`docs/ve-shop/skill/README.md`).

## Lỗi cũ đã sửa kèm

- Đổi sang file Revit khác lúc lệnh đang chờ: trước đây có thể vẽ nhầm vào file kia, nay lệnh dừng và không file nào bị đổi.
- Nhãn "Đang chọn" và thẻ "Đã tạo" đọc sai kiểu số của loại phần tử, có thể báo lỗi trên Revit thật.

## Chưa kiểm được, nói thẳng

- Mọi phần gọi Revit. Dễ lỗi nhất: kích thước bám mép cửa, cột, dầm; cao độ; hướng mặt đứng; mở ngầm file Revit; khối hình khi dò va chạm; thứ tự
  trang PDF gộp; layer DWG.
- DWG thật của cậu so với AutoCAD, PDF góp ý thật của tư vấn, trợ lý thật có làm đúng tám bước không.

## Giới hạn

- Tự ghi kích thước chỉ cho tường thẳng ngang / dọc.
- Đọc file Revit thì Revit bận, khó dừng giữa chừng; file làm việc nhóm có thể đếm thiếu.
- Đánh mã so rất chặt nên có thể ra nhiều mã hơn mong đợi.
- Gỡ một dự án rồi tạo lại thì sổ mới trống (file cũ còn trên máy).
- Danh sách lệnh gần chạm trần tự đặt: muốn thêm gói kết cấu, kiến trúc, cơ điện thì phải nâng trần hoặc bật "nạp lệnh theo nhu cầu".

## Cần từ cậu

1. Thử tay theo danh sách bên dưới, trên bản sao file.
2. Xem bảng chờ duyệt bên dưới; ba điểm cần quyết ở đầu bảng.
3. Gửi khi có: vài DWG thật (có font TCVN3 / VNI), vài file Revit mẫu, file khung tên, một PDF góp ý thật.
