# Checklist thử tay đợt nâng cấp N5 (kiểm lỗi mô hình)

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình.

Đợt N5 thêm một lệnh cho Claude: **Kiểm lỗi mô hình**. Lệnh chỉ **đọc và báo**, không sửa gì: tường hở (đầu tường không nối,
cách tường khác từ trên 1 mm tới 100 mm), phần tử trùng (cùng loại, cùng chỗ), cửa đi / cửa sổ không nằm trên tường, phòng
không kín hoặc chưa đặt. Lệnh này **chưa chạy trên Revit thật** (tớ chỉ thử được bằng Revit giả trên máy Linux), nên mọi
bước dưới đây đều cần cậu xem.

Thời gian: khoảng 45 phút (bước 8 do bước test N5 thêm).

## Bước 1. Tải bản build, chuẩn bị dự án thử

- [ ] Làm như bước 1 của `docs/checklist-gd3.md`, nhưng chọn lần chạy CI mới nhất của nhánh **`rvt/nc5-kiem-loi`** (hoặc
  nhánh mới hơn luồng chính báo).
- [ ] Tạo dự án mới từ template kiến trúc hệ mét mặc định của Revit (không dùng dự án thật). Mở mặt bằng Level 1.

## Bước 2. Mô hình sạch: không báo nhầm

Gõ lần lượt trong khung chat (mỗi dòng một tin, chờ Claude xong mới gõ tiếp):

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Vẽ tường bao hình chữ nhật 8 x 6 m ở Level 1, góc dưới trái ở (0,0)` | Bốn tường nối kín ở bốn góc. |
| 2 | `Đặt một cửa đi giữa tường phía nam và một cửa sổ giữa tường phía bắc` | Có một cửa đi, một cửa sổ trên tường. |
| 3 | `Đặt phòng "Phòng khách" bên trong` (hoặc tự đặt bằng lệnh Room của Revit) | Có một phòng, diện tích khoảng 48 m² trừ bề dày tường. |
| 4 | `Kiểm lỗi mô hình` | Dòng trạng thái hiện "AIchatREVIT đang dùng lệnh Kiểm lỗi mô hình…". Claude nói **không thấy lỗi nào** và nói đã xét bao nhiêu tường, cửa, phòng. **Không** hiện hộp hỏi xác nhận. Không có bước hoàn tác mới (menu Undo không có mục "AIchatREVIT: check_model"). |

## Bước 3. Tường hở

| # | Làm | Phải thấy |
| --- | --- | --- |
| 1 | Gõ `Vẽ tường từ (10000,0) tới (14980,0) và tường từ (15000,0) tới (15000,4000) ở Level 1` | Hai tường, chỗ góc có khe 20 mm (phóng to góc thấy khe, hai tường không nối). |
| 2 | Gõ `Kiểm lỗi mô hình tầng Level 1` | Claude báo **một** chỗ tường hở khoảng **20 mm** ở góc (15000, 0), nêu id hai tường, nói **có thể cố ý** (lối đi, cửa không cánh) và gợi ý cách sửa. Không báo gì ở nhà chữ nhật bước 2. |
| 3 | Gõ `Sửa chỗ tường hở đó` | Claude xoá rồi vẽ lại tường cho kín góc; có hộp xác nhận xoá như mọi lần xoá. Đồng ý. Phóng to: góc kín. |
| 4 | Gõ `Kiểm lỗi mô hình lại` | Không còn tường hở. |
| 5 | Vẽ tay (lệnh Wall của Revit) hai tường thẳng hàng, khe giữa hai đầu khoảng **300 mm** (như một lối đi), rồi gõ `Kiểm lỗi mô hình` | **Không** báo (xa hơn 100 mm coi là cố ý). |

## Bước 4. Phần tử trùng

| # | Làm | Phải thấy |
| --- | --- | --- |
| 1 | Đặt một cột (Architecture → Column) ở đâu đó trong nhà. Chọn cột, Ctrl+C, rồi **Modify → Paste → Aligned to Same Place** | Revit có thể hiện cảnh báo "There are identical instances in the same place". Đóng cảnh báo. |
| 2 | Gõ `Có phần tử nào bị trùng không?` | Claude báo hai cột trùng nhau (cùng loại, cùng chỗ), nêu id, gợi ý xoá cái id lớn hơn, giữ cái id nhỏ hơn. **Không** tự xoá. |
| 3 | Gõ `Xoá cột thừa đi` | Hộp xác nhận xoá hiện ra; đồng ý; còn một cột. Kiểm lỗi lại: hết trùng. |

## Bước 5. Cửa không trên tường

Trong Revit, xoá tường thì cửa trên tường bị xoá theo, nên không tạo được "cửa mất tường" bằng cách xoá tường. Thử theo cách
sau; cách nào không làm được thì ghi lại và bỏ qua.

| # | Làm | Phải thấy |
| --- | --- | --- |
| 1 | Vẽ một mái (Roof by Footprint) trên nhà. Nạp họ cửa sổ mái (thư viện Revit: Windows → Skylight) và đặt một cửa sổ mái lên mái. Gõ `Kiểm lỗi mô hình` | Claude báo cửa sổ đó **không nằm trên tường** (chủ là mái) và nói **có thể cố ý** (cửa sổ mái). |
| 2 | (Nếu có sẵn họ cửa đi không cần chủ, kiểu "face based" hoặc "unhosted") Đặt một cửa đi giữa phòng, không trên tường. Gõ `Kiểm lỗi mô hình` | Claude báo cửa đi đó không có tường chủ, gợi ý đặt lại bằng lệnh đặt cửa trên một tường. |

## Bước 6. Phòng không kín, phòng chưa đặt

| # | Làm | Phải thấy |
| --- | --- | --- |
| 1 | Vẽ bốn tường thành một ô nhỏ, đặt phòng trong ô đó. Xoá **một** tường của ô | Revit có thể báo cảnh báo "Room is not in a properly enclosed region". |
| 2 | Gõ `Kiểm lỗi mô hình` | Claude báo phòng đó **không kín**, nêu tên, số phòng. |
| 3 | Chọn phòng "Phòng khách" trên mặt bằng, bấm Delete | Revit báo phòng vẫn còn trong dự án nhưng chưa đặt. |
| 4 | Gõ `Kiểm lỗi mô hình` | Claude báo "Phòng khách" **chưa đặt** (not placed), gợi ý xoá hoặc đặt lại bằng lệnh Room của Revit. |

## Bước 7. Lọc, giới hạn, an toàn

| # | Làm | Phải thấy |
| --- | --- | --- |
| 1 | Gõ `Kiểm lỗi mô hình tầng Level 9` | Claude báo không có tầng đó, nêu các tầng có thật. Mô hình không đổi. |
| 2 | Gõ `Chỉ kiểm tường hở thôi` | Claude chỉ nói về tường hở, không kể phần tử trùng hay phòng. |
| 3 | Sau mọi bước trên, xem menu **Undo** (mũi tên cạnh nút hoàn tác) | Không có mục "AIchatREVIT: check_model" nào: lệnh kiểm lỗi không ghi gì vào mô hình. |
| 4 | Mở một dự án mẫu lớn hơn (nếu có, không dùng dự án thật của khách), gõ `Kiểm lỗi mô hình` rồi `Kiểm lỗi mô hình tầng <tên tầng>` | Ghi lại **thời gian** Claude chạy lệnh (từ lúc dòng trạng thái hiện tới lúc xong) và Revit có bị đứng lâu không. Lọc theo tầng phải nhanh hơn. Kết quả báo tổng số lỗi mỗi loại; nhiều hơn 100 thì nói còn bao nhiêu chưa liệt kê. |

## Bước 8. Các trường hợp bước test N5 thêm (09/12/2026)

Bước test N5 sửa vài chỗ báo nhầm trên Revit giả; các chỗ dưới đây chỉ Revit thật mới xác nhận được.

| # | Làm | Phải thấy |
| --- | --- | --- |
| 1 | Vẽ tường ốp mỏng (vd loại tường 20 mm) chạy dọc sát mặt một tường của nhà ở bước 2, hai đầu không chạm tường nào khác. Gõ `Kiểm lỗi mô hình` | **Không** báo tường hở ở hai đầu tường ốp. |
| 2 | Vẽ một tường cong (Wall → Arc) dừng cách mặt một tường thẳng khoảng 40 mm. Gõ `Kiểm lỗi mô hình` | Báo một chỗ hở khoảng 40 mm ở đầu tường cong. Claude **không** đề nghị xoá rồi vẽ lại tường cong bằng tường thẳng; chỉ đề nghị cậu kéo đầu tường trong Revit. |
| 3 | Vẽ một tường xiên (khoảng 45°) dừng cách mặt một tường thẳng khoảng 50 mm, nhờ Claude sửa | Tường vẽ lại vẫn giữ đúng hướng xiên, đầu tường chạm tường kia. |
| 4 | Đặt hai phòng trong cùng một vùng kín (lệnh Room của Revit, bấm hai lần trong một ô). Revit báo "Multiple Rooms are in the same enclosed region". Gõ `Kiểm lỗi mô hình` | Phòng thứ hai được báo là **dư thừa** (redundant), gợi ý xoá; **không** nói tường quanh nó bị hở. |
| 5 | Tường cao hai tầng có hai cửa sổ cùng loại, một ở tầng dưới, một ngay phía trên (cùng vị trí mặt bằng). Gõ `Có phần tử nào bị trùng không?` | **Không** báo hai cửa sổ đó trùng. |
| 6 | Trong hai view mặt bằng khác nhau, đặt cùng một Detail Component ở cùng toạ độ. Gõ `Kiểm lỗi mô hình` | **Không** báo trùng. |
| 7 | (Nếu dự án mẫu có Design Options) Hai phương án khác nhau mỗi phương án có một cột cùng loại ở cùng chỗ | **Không** báo trùng. Cột ở phương án đặt chồng lên cột của mô hình chính thì có báo. |
| 8 | Tường kính (Curtain Wall) có một tấm đổi thành cửa đi (Door). Gõ `Kiểm lỗi mô hình` | **Không** báo cửa đó "không trên tường". |
| 9 | Một tường xếp chồng (Stacked Wall) có đầu hở 20 mm tới tường khác | Báo một chỗ hở (không báo hai lần cho các lớp tường con). Nếu lệnh lỗi hoặc báo lạ, ghi lại câu Claude nói. |
| 10 | Đặt một cột 300 × 300 trên một tường chạy liền qua cột; vẽ một tường vuông góc dừng ở mặt cột (không chạm tường kia). Gõ `Kiểm lỗi mô hình` | Bản này **có thể** báo "tường hở" khoảng 50 mm ở đó (lệnh chưa biết cột lấp chỗ hở), Claude phải nói "có thể cố ý". Ghi lại có báo không; nếu khung bê tông của cậu hay vẽ kiểu này thì báo luồng chính để bản sau xét. |

## Báo lại

Gửi luồng chính: bước nào không đúng như cột "Phải thấy" (kèm câu Claude trả lời hoặc ảnh chụp), và thời gian đo được ở
bước 7.4.
