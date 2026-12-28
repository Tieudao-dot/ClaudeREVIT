# Checklist thử tay đợt nâng cấp N3 (view, sheet, bảng thống kê)

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình.

Đợt N3 thêm bốn lệnh cho Claude: **Xem danh sách view**, **Tạo view** (mặt bằng, mặt cắt, 3D), **Tạo sheet** (kèm đặt
view lên sheet) và **Lập bảng thống kê**. Bốn lệnh này **chưa chạy trên Revit thật** (tớ chỉ thử được bằng Revit giả trên
máy Linux), nên mọi bước dưới đây đều cần cậu xem.

Thời gian: khoảng 30 phút.

## Bước 1. Tải bản build, chuẩn bị dự án thử

- [ ] Làm như bước 1 của `docs/checklist-gd3.md`, nhưng chọn lần chạy CI mới nhất của nhánh
  **`rvt/nc3-view-sheet-schedule`** (hoặc nhánh mới hơn luồng chính báo).
- [ ] Tạo dự án mới từ template kiến trúc hệ mét mặc định của Revit (không dùng dự án thật). Template này có sẵn Level 1,
  Level 2, mặt bằng của hai tầng, bốn mặt đứng và khung tên A1.
- [ ] Mở khung chat AIchatREVIT, gõ lần lượt (mỗi dòng một tin nhắn, chờ Claude xong mới gõ tiếp):
  1. `Thêm tầng Level 3 cao độ 8000 mm, không tạo mặt bằng`
  2. `Vẽ lưới trục 3x3 cách nhau 6 m`
  3. `Vẽ tường bao hình vuông 12 x 12 m ở Level 1 theo lưới trục`
  4. `Đặt 3 cửa đi trên tường phía nam`

## Bước 2. Xem danh sách view

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Trong dự án có những view nào?` | Dòng trạng thái hiện "AIchatREVIT đang dùng lệnh Xem danh sách view…". Claude kể mặt bằng Level 1, Level 2, mặt bằng trần, bốn mặt đứng (East, North, South, West), nói view đang mở. So với **Project Browser**: không thiếu, không có view mẫu (View Templates) lẫn vào. |
| 2 | `Mặt bằng nào đang nằm trên sheet?` | Claude nói chưa có view nào trên sheet (dự án mới). |

## Bước 3. Tạo view

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Tạo mặt bằng cho mọi tầng chưa có` | Claude xem tầng và mặt bằng rồi chỉ tạo **một** mặt bằng cho Level 3. Project Browser → Floor Plans có thêm "Level 3". View mới **không tự mở**. Mở nó: thấy đúng cao độ Level 3 (không thấy tường của Level 1 cắt ngang). |
| 2 | `Cắt một mặt cắt dọc qua trục 2` | Claude đọc lưới trục rồi tạo mặt cắt theo trục 2. Project Browser → Sections có view mới. Mở mặt bằng Level 1: ký hiệu mặt cắt nằm đúng trên trục 2, dài hơn công trình một chút. Mở mặt cắt: thấy cả ba tầng (từ dưới Level 1 khoảng 1 m tới trên Level 3 khoảng 1 m), thấy tường cắt qua. |
| 3 | `Mặt cắt đó nhìn ngược lại` | Claude tạo mặt cắt mới, đổi đầu và cuối đường cắt. Mũi tên ký hiệu mặt cắt trên mặt bằng chỉ sang phía ngược với mặt cắt trước. |
| 4 | `Tạo view 3D riêng cho tầng 1` | Project Browser → 3D Views có view mới. Mở: hộp cắt (Section Box) bật, chỉ thấy phần từ Level 1 tới Level 2, quanh mô hình có lề khoảng 1 m. |
| 5 | `Tạo mặt bằng tên "Level 1" cho tầng 1` | Claude báo đã có mặt bằng tên đó và hỏi tên khác. Mô hình không đổi. |
| 6 | Bấm **Ctrl+Z** một lần | View 3D vừa tạo ở mục 4 mất (mỗi yêu cầu là một bước hoàn tác). Ctrl+Y để lấy lại. |

Ghi lại nếu: mặt cắt nhìn ngược với câu Claude nói ("nhìn về phía …"), hộp cắt 3D lệch tầng, hoặc view mới tự mở ra.

## Bước 4. Tạo sheet

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Tạo sheet A101 đặt mặt bằng tầng 1` | Project Browser → Sheets có "A101 - …". Mở sheet: có khung tên A1, mặt bằng Level 1 nằm **trong** khung tên. Hỏi Claude `view nào đang nằm trên sheet A101` thì Claude trả đúng. |
| 2 | `Tạo sheet A102 đặt mặt bằng Level 2, mặt bằng Level 3 và mặt cắt qua trục 2` | Ba view trên một sheet, xếp thành hàng từ trái sang phải, từ trên xuống, **không chồng nhau**. Nếu view quá to so với khổ giấy, Claude báo có view tràn ra ngoài khung (đúng như cậu thấy). |
| 3 | `Đặt mặt bằng tầng 1 lên sheet A103` | Claude báo mặt bằng đó đã nằm trên A101 và gợi ý Duplicate View. Không có sheet A103 mới. |
| 4 | `Tạo sheet A101 khác` | Claude báo số sheet A101 đã có. |
| 5 | Bấm **Ctrl+Z** một lần | Sheet A102 và ba khung view trên đó mất cùng lúc; các view vẫn còn trong Project Browser. Ctrl+Y để lấy lại. |
| 6 | (Chỉ khi dự án có sẵn một chú giải, Project Browser → Legends; không có thì bỏ qua) `Tạo hai sheet L101 và L102, đặt chú giải lên cả hai` | Hai sheet mới, mỗi sheet có chú giải đó (chú giải được nằm trên nhiều sheet). Revit không báo lỗi. |

Ghi lại nếu: view nằm đè lên phần ghi chữ của khung tên (lề trong khung tên hiện là 20 mm, có thể cần lớn hơn với khung tên
có cột thông tin bên phải), hoặc view nằm ngoài khung.

## Bước 5. Lập bảng thống kê

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Lập bảng thống kê cửa gồm loại, rộng, cao, số lượng` | Project Browser → Schedules/Quantities có "Door Schedule". Mở: bốn cột Type, Width, Height, Count; 3 dòng (3 cửa), sắp theo Type nếu Claude chọn sắp. Bảng **không** tự mở, **không** tự đặt lên sheet. |
| 2 | `Lập bảng thống kê tường gồm loại và tổng chiều dài, gom theo loại` | "Wall Schedule": cột Type, Length; mỗi loại tường một dòng (bỏ "Itemize every instance"). |
| 3 | `Lập bảng thống kê cửa sổ gồm chiều rộng` | Claude dùng đúng tên cột Revit (Width). Nếu Revit của cậu dùng ngôn ngữ khác tiếng Anh, Claude thử tên tiếng Anh, nhận lỗi liệt kê tên cột thật rồi gọi lại đúng tên: bảng vẫn tạo được, Ctrl+Z chỉ cần một lần. |
| 4 | Bấm **Ctrl+Z** một lần | Bảng thống kê vừa tạo mất. |

## Bước 6. An toàn

- [ ] `Tạo 7 sheet, mỗi sheet 8 bản vẽ chi tiết` (cần có sẵn khoảng 56 view drafting; bỏ qua nếu không có): hộp xác nhận
  của AIchatREVIT hiện "Tạo 7 sheet, đặt 56 view lên sheet." vì vượt 50 phần tử. Bấm **Không**: không có sheet nào mới.
- [ ] Mở một file chỉ đọc (hoặc file family) rồi gõ `Tạo mặt bằng cho Level 1`: Claude báo không ghi được và nói lý do;
  `Trong dự án có những view nào?` vẫn trả lời được.

## Gửi lại cho luồng chính

Số bước và câu đã gõ ở mục không đạt, ảnh chụp Revit (Project Browser, sheet, mặt cắt), đời Revit đã thử (2024, 2025,
2026, 2027).
