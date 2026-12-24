# Vẽ shop A9: test độc lập

Nhánh `rvt/ve-shop-a9-kiem` (từ `rvt/ve-shop-a9` @ `8a9035b`, đã gộp `rvt/ve-shop`). Agent chưa viết phần A9. **Chưa chạy
trên Windows, Revit thật, chưa thử PDF của Acrobat, Bluebeam, Foxit thật.**

## Cách đối chiếu

PDF dựng bằng PyMuPDF, pikepdf, reportlab (cài trong venv tạm, không vào repo) rồi đọc qua chương trình phụ thật:
16 loại ghi chú × 7 trang (xoay 0/90/180/270, CropBox lệch); object stream + xref stream; mật khẩu trống AES-256, AES-128,
RC4; UTF-16BE/LE, UTF-8 BOM, PDFDocEncoding, chữ tổ hợp và dựng sẵn; IRT, RT, trạng thái; UserUnit; lưu tăng dần (sửa,
xoá, thêm); vòng lặp IRT, 100 000 ghi chú, chuỗi 5 triệu ký tự, NaN, lồng tới 1 triệu lớp. Sau khi sửa: 112/112 mục đúng
trang, đúng chỗ, không thiếu, không trùng ở cả 5 biến thể file; không ca nào làm sập hay chậm quá 2 giây.

Hồi quy: 54 PDF không ghi chú, đầu ra chương trình phụ so từng byte với bản trước A9 (`ceb2e37`): 47 giống hệt; 7 file cố ý
làm hỏng chỉ thêm dòng `X` cho trang không mở được (xem lỗi 7).

## Lỗi tìm được và đã sửa

| # | Mức | Lỗi | Sửa |
| --- | --- | --- | --- |
| 1 | Cao | Tên người đặt trạng thái giữ nguyên xuống dòng: file dựng được dòng giả "## Trang 99" trong danh sách góp ý; tên người có "·" giả được trạng thái | Đưa về một dòng; "·" trong tên thành "-" |
| 2 | Vừa | Không có /NM: thêm một tô sáng sát bên (cùng phút) thì góp ý cũ đổi mã, góp ý mới lấy mã cũ | Mã theo khung trong file và ngày tới giây |
| 3 | Vừa | Hộp chữ có /CL thừa (không phải chú thích có đường dẫn): vị trí nhảy ra góc tờ, chữ gần đó sai | Chỉ dùng /CL khi /IT là FreeTextCallout |
| 4 | Vừa | Ghi chú khung hỏng bị bỏ im; lời chỉ ở RC dạng luồng ghi "không có lời"; trang lỗi chữ mất góp ý; PDF cắt vì quá dài có thể báo "không có góp ý" | Báo "chưa đọc hết góp ý"; trang lỗi chữ vẫn đọc góp ý |
| 5 | Vừa | `tên.0001.rvt` đứng một mình (file duy nhất nhận được) bị giấu khỏi danh sách | Chỉ bỏ khi `tên.rvt` nằm cạnh |
| 6 | Nhẹ | Cùng một ghi chú khai hai lần trong trang thành hai góp ý; ghi chú ẩn / NoView không được nói | Gộp; ghi "đang ẩn trên PDF" (`PdfComment.Hidden`) |

7. Hệ quả của lỗi 4: PDF hỏng có trang không mở được nay thêm ghi chú "chưa đọc hết góp ý" dù có thể không có góp ý.

Test mới: `Projects/ProjectPdfCommentReviewTests.cs`. Sửa hai test của A9 theo hành vi mới (file gốc cạnh bản sao lưu;
300 000 tham chiếu cùng một ghi chú đổi thành 60 000 ghi chú riêng). Cấy 12 lỗi vào mã: 11 bị bắt ngay; 1 lọt (thứ tự hai trạng thái cùng giờ) nên đã thêm test.
Bốn đời build 0 lỗi; 5944 test GREEN (net10.0).

## Kiểm, không thấy lỗi

Toạ độ, chữ bị đánh dấu (xoay, CropBox, QuadPoints ngược, UserUnit); mã hoá; xref / object stream; lưu tăng dần (góp ý xoá
thì mất, sửa thì giữ mã, mã cũ không đổi khi thêm / xoá góp ý khác); hai góp ý giống hệt khác mã; vòng IRT; trần số mục;
thẻ hỏi trước khi đọc và `comments_only` (test có sẵn). `DocumentContent.Comments`, `PdfComment` là public, đủ cho B1.

## Còn lại

- Lồng cực sâu không làm sập (PdfPig tự chặn): câu giới hạn cũ trong bàn giao đã sửa.
- Ghi chú giống hệt nhau (cùng khung, giây, người, lời, hoặc trùng /NM) phân biệt bằng đuôi theo thứ tự: xoá cái đầu thì
  cái sau đổi mã.
- RC dạng luồng chưa đọc; trạng thái ghi theo cột riêng của Bluebeam chưa đọc; phần mềm thật chưa thử.
