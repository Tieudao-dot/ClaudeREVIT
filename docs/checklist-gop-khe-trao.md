# Thử tay: giữ file / thư mục khi nạp family và khi xuất

Chưa chạy trên Revit thật. Việc mới: trong lúc Revit nạp hay xuất, add-in giữ file / thư mục để không ai đổi tên, xoá,
tráo được. Chỗ dễ hỏng: Revit đòi quyền rộng hơn add-in cho phép, khi đó nạp / xuất báo lỗi.

**Thử trên Revit 2024 trước, làm hết dòng 1–21.** Revit 2024 chạy trên nền khác (.NET Framework 4.8) với các đời sau, và đường
dẫn dài (dòng 3) dễ hỏng ở đó nhất. Đạt trên 2024 rồi mới thử Revit 2025, 2026, 2027 (nếu có trên máy); mỗi đời đó chỉ cần
dòng 1, 9, 10, 11, 12.

Mở một dự án mới từ template mặc định, lưu với tên `Thu khe.rvt`.

## Làm trước (nếu một dòng hỏng thì dừng, gửi nguyên câu lỗi trong khung chat)

Nạp family (gõ trong khung chat: "tìm family bàn trong thư viện", rồi "nạp family <tên>"; mỗi lần một family chưa có
trong dự án):

| # | Thư viện ở đâu (thêm ở Options > File Locations > Places) | Phải thấy |
|---|---|---|
| 1 | Thư viện mặc định của Revit (`C:\ProgramData\Autodesk\…`) | Family nạp xong, đặt được, có một bước Ctrl+Z |
| 2 | Một thư mục thường của cậu, chép vài file `.rfa` vào | Như dòng 1 |
| 3 | Thư mục có tên tiếng Việt có dấu và đường dẫn dài (lồng vài cấp, khoảng 200 ký tự) | Như dòng 1 |
| 4 | File `.rfa` đặt thuộc tính Read-only | Như dòng 1 |
| 5 | Family có file danh mục loại `.txt` bên cạnh, nạp 2 loại | Đúng 2 loại được nạp |
| 6 | Thư mục trong OneDrive (nếu có) | Như dòng 1. Đang đồng bộ thì có thể báo "could not lock", thử lại sau là được |
| 7 | Ổ mạng gán chữ (Z:) hoặc `\\máy\thư mục` | Add-in **không** tìm trong đó, báo là thư mục mạng (như trước đây) |
| 8 | Đang mở chính file `.rfa` đó trong Revit (family editor) rồi nạp vào dự án | Nạp được, hoặc báo "could not lock the family file" (đóng file trong family editor rồi nạp lại); không treo. Ghi lại kết quả nào xảy ra |

Xuất (gõ: "xuất sheet A101 ra PDF", "… ra DWG", "xuất IFC", "xuất bảng thống kê cửa ra Excel"):

| # | Documents ở đâu | Phải thấy |
|---|---|---|
| 9 | Thư mục Documents thường: PDF | Đúng file trong `Documents\AIchatREVIT\Xuat\…`, mở được; không còn file `~….tmp` trong thư mục |
| 10 | … DWG (nhiều sheet) | Đủ file; file kèm (nếu có) nằm cùng thư mục |
| 11 | … IFC | Một file `.ifc` mở được |
| 12 | … Excel | File `.xlsx` mở được bằng Excel |
| 13 | Xuất lần hai cùng tên ngay sau đó (cả bốn loại) | Thư mục mới, file mới, không đè file cũ |
| 14 | File PDF của lần trước đang mở trong trình đọc, xuất lại | Vẫn xuất được sang thư mục mới |
| 15 | Documents chuyển sang OneDrive (nếu máy cậu đang vậy) | Như dòng 9–12 |
| 16 | Documents chuyển sang ổ mạng gán chữ (nếu có máy như vậy) | Như dòng 9–12. Nếu báo "could not lock the export folder" thì gửi lại câu đó: đây là chỗ có thể hỏng |
| 17 | Documents là đường `\\máy\…` | Báo không ghi được vào đường mạng (như trước đây) |
| 18 | Bấm nút "Thư mục xuất" trên ribbon | Explorer mở đúng thư mục |

Nhìn thêm sau mỗi dòng: Revit không treo; xong thì đổi tên / xoá được file và thư mục vừa dùng (add-in đã nhả).

## Thêm sau bước test độc lập

Dòng 1 báo "could not be read" / "could not lock" với family bình thường nghĩa là Revit đòi quyền mà việc giữ không cho:
dừng, gửi câu lỗi (cách gỡ: `Holding = false` trong `PathPin.cs`).

| # | Làm gì | Phải thấy |
|---|---|---|
| 19 | Documents trong OneDrive, xuất DWG / PDF **nhiều sheet một lần** | Đủ file. Nếu dừng giữa chừng với "a link appeared in the export folder" thì gửi lại câu đó |
| 20 | Thư viện vài nghìn family: gõ "tìm family cửa" | Revit không đứng lâu hơn bản trước (ước bằng mắt) |
| 21 | Xuất IFC / DWG rồi mở thư mục vừa xuất | Không còn file `~….tmp`; danh sách file trong khung chat không có file `.tmp` |
