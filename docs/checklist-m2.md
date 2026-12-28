# Checklist thử tay bước M2 của đợt nâng cấp 2 (xuất bản: PDF, DWG, IFC, Excel)

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình.

M2 thêm cho Claude ba lệnh xuất file và một nút trên tab AIchatREVIT:

- **Xuất sheet ra PDF / DWG** (`export_sheets`): in sheet (và view) ra PDF, gộp một file hoặc mỗi sheet một file; xuất DWG mỗi
  sheet một file, theo thiết lập xuất DWG đã lưu trong dự án nếu cậu nêu tên.
- **Xuất IFC** (`export_ifc`): cả mô hình hoặc phần thấy trong một view 3D; **luôn hỏi trước**.
- **Xuất bảng thống kê ra Excel** (`export_schedules`): một file `.xlsx`, mỗi bảng một trang.
- Nút **Thư mục xuất** trên tab AIchatREVIT: mở thư mục `Documents\AIchatREVIT\Xuat` trong Explorer.

Lệnh xuất **không đổi mô hình** và **không có bước Ctrl+Z**. Mỗi lần xuất ghi vào một thư mục mới
`Documents\AIchatREVIT\Xuat\<tên dự án>\<ngày_giờ>`, không bao giờ ghi đè file cũ. Add-in không tự mở file vừa xuất.

**Chưa xuất thật trên Revit**: tớ chỉ thử bằng Revit giả (file giả mang đúng tên Revit sẽ ghi). Mọi bước dưới đây là lần đầu
lệnh chạy với Revit thật, nên cần cậu xem kỹ tên file, khổ giấy, nội dung.

Thời gian: khoảng 30 phút.

## Bước 1. Tải bản build và chuẩn bị dự án thử

- [ ] Làm như bước 1 của `docs/checklist-gd3.md`, nhưng chọn lần chạy CI mới nhất của nhánh **`rvt/m2-test`** (hoặc nhánh
  mới hơn luồng chính báo).
- [ ] Tạo dự án mới từ template kiến trúc hệ mét của Revit (không dùng dự án thật). Lưu với tên `ThuM2.rvt`.
- [ ] Nhờ Claude dựng mẫu (hoặc tự làm): "vẽ 4 tường bao 12 x 8 m, đặt 3 cửa đi, tạo 5 sheet A101 đến A105 đặt mặt bằng
  tầng 1, tạo bảng thống kê cửa và bảng thống kê phòng" (đặt vài phòng trước khi tạo bảng phòng).

## Bước 2. Nút "Thư mục xuất"

| # | Làm | Phải thấy |
| --- | --- | --- |
| 2.1 | Mở tab **AIchatREVIT** trên ribbon | Có nút **Thư mục xuất** cạnh nút **Chat**, biểu tượng hình thư mục (bước gộp GA vẽ riêng), rõ nét ở cỡ lớn và cỡ nhỏ |
| 2.2 | Rê chuột lên nút | Chữ gợi ý: "Mở thư mục Documents\AIchatREVIT\Xuat, nơi AIchatREVIT để file PDF, DWG, IFC, Excel đã xuất." |
| 2.3 | Bấm nút (khi chưa xuất gì) | Explorer mở thư mục `Documents\AIchatREVIT\Xuat` (trống). Revit không đứng |
| 2.4 | Đổi giao diện Revit sang tối | Biểu tượng nút đổi theo như các nút khác |

## Bước 3. PDF

Mỗi câu một tin nhắn trong khung chat.

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 3.1 | `in sheet A101, A102 ra PDF` | Không có hộp hỏi. Claude báo thư mục `Documents\AIchatREVIT\Xuat\ThuM2\<ngày_giờ>` và một file `ThuM2.pdf`. Bấm nút Thư mục xuất: có thư mục đó, mở PDF thấy 2 trang, **đúng khổ giấy của khung tên** |
| 3.2 | `in sheet A101, A102 ra PDF, mỗi sheet một file` | Hai file `A101 - <tên sheet>.pdf`, `A102 - …pdf` (chữ có dấu thành không dấu) trong một thư mục **mới** |
| 3.3 | Gõ lại câu 3.1 | Thư mục mới khác thư mục lần 3.1; file lần trước còn nguyên |
| 3.4 | Bấm **Ctrl+Z** | Không có bước nào tên "export_sheets" (hoàn tác thứ khác trước đó, hoặc không có gì) |
| 3.5 | Tạo thêm sheet cho đủ 25 (nhờ Claude), rồi gõ `in tất cả sheet ra PDF` | Revit hiện hộp hỏi "Xuất 25 sheet ra PDF." kèm danh sách sheet và thư mục. Bấm **Không**: Claude báo không xuất; thư mục Xuat **không** có thư mục mới |
| 3.6 | Gõ lại 3.5, bấm **Có** | Một file PDF 25 trang; ghi lại thời gian Claude báo (`seconds`). Thời gian này chỉ tính lúc Revit xuất, **không** gồm lúc cậu đọc hộp hỏi (để hộp hỏi mở khoảng 10 giây rồi mới bấm Có: số Claude báo không cộng thêm 10 giây) |
| 3.7 | `in view chú giải ra PDF` (nếu dự án có Legend) hoặc một bảng thống kê | Claude báo view đó không in được (bị bỏ), không có file rỗng |
| 3.8 | Nếu Revit báo lỗi một sheet khi in gộp (vd sheet có view hỏng) mà vẫn ra file | Claude nói file có thể thiếu trang và nhờ cậu kiểm file đó (không báo "xong hết"). Không tạo được tình huống này thì bỏ qua mục này |

## Bước 4. DWG

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 4.1 | `xuất DWG sheet A101 đến A105` | Không hỏi. 5 file `A101 - ….dwg` … `A105 - ….dwg`, **không** có file xref rời (mỗi sheet một file). Mở được trong AutoCAD / DWG TrueView |
| 4.2 | Tạo một thiết lập xuất DWG (File > Export > CAD Formats > Modify Setup, lưu tên `VanPhong`), rồi gõ `xuất DWG sheet A101 theo thiết lập VanPhong` | File DWG theo lớp / màu của thiết lập đó |
| 4.3 | `xuất DWG sheet A101 theo thiết lập KhongCo` | Claude báo không có thiết lập đó và kể tên các thiết lập có trong dự án; không có thư mục mới |

## Bước 5. IFC

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 5.1 | `xuất IFC cả mô hình` | **Luôn** có hộp hỏi "Xuất mô hình ra IFC (IFC2x3 Coordination View 2.0)." kèm thư mục. Bấm **Không**: không có thư mục mới |
| 5.2 | Gõ lại, bấm **Có** | Một file `ThuM2.ifc`; mở được bằng trình xem IFC miễn phí (vd BIM Vision, Open IFC Viewer); có tường, cửa |
| 5.3 | Bấm **Ctrl+Z** | Không có bước "export_ifc"; mô hình không đổi |
| 5.4 | `xuất IFC4 reference view phần thấy trong view {3D}` | Hỏi, có chữ "phần thấy trong view 3D"; file IFC chỉ có phần tử thấy trong view đó |
| 5.5 | (nếu có dự án workshared thử) xuất IFC trong dự án đó | Ghi lại Revit có báo gì không |

## Bước 6. Excel

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 6.1 | `xuất bảng thống kê cửa và phòng ra Excel` | Không hỏi. Một file `.xlsx`, hai trang mang tên hai bảng. Mở bằng Excel không có cảnh báo sửa file |
| 6.2 | Trong Excel, xem trang bảng cửa | Dòng đầu là tên bảng, dòng hai là tên cột (in đậm), các dòng sau giống bảng trong Revit; cột số (vd Width, Count) **cộng được** bằng `=SUM(...)` |
| 6.3 | Đặt Comments của một cửa là `=1+1`, xuất lại | Ô đó hiện đúng chữ `=1+1`, không thành số 2 |
| 6.4 | `xuất mọi bảng thống kê ra Excel` | Một file, mỗi bảng một trang; bảng revision của khung tên không có |
| 6.5 | Trong bảng thống kê cửa, ẩn một cột (Hide Column / Hidden field), xuất lại | Ghi lại cột ẩn có xuất hiện trong Excel không (tớ chưa kiểm được trên Revit thật) |
| 6.6 | Tạo bảng có tiêu đề nhóm cột (Group headers: hai tầng tên cột), xuất ra Excel | Ghi lại: dòng tên cột in đậm có đủ hai tầng không, dữ liệu có lệch cột không |
| 6.7 | Đặt Comments của một cửa là `12` rồi xuống dòng (Shift+Enter trong ô nếu Revit cho) và xuất lại | Excel mở không báo sửa file; ô đó hiện đúng chữ, không thành số |

## Bước 7. Giới hạn và gỡ cài đặt

- [ ] Trong một tin nhắn, nhờ Claude xuất PDF hơn 10 lần (vd "in từng sheet ra PDF, mỗi lần một sheet, 12 sheet"): từ lần thứ
  11 Claude bị từ chối và báo cậu.
- [ ] Gỡ cài đặt AIchatREVIT: thư mục `Documents\AIchatREVIT\Xuat` và các file đã xuất **vẫn còn**.

Thấy khác "Phải thấy" ở bất kỳ mục nào thì ghi lại số bước, câu đã gõ, ảnh chụp, và gửi tớ.
