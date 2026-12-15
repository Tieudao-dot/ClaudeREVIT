# Checklist thử tay đợt nâng cấp N1 (xoay, lật đối xứng, lỗ mở, phòng kèm diện tích)

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình.

Đợt N1 thêm 5 lệnh cho Claude: **Xoay phần tử**, **Lật đối xứng phần tử**, **Tạo lỗ mở**, **Tạo phòng**, **Liệt kê
phòng**. Cả 5 lệnh **chưa chạy trên Revit thật** (tớ chỉ thử được bằng Revit giả trên máy Linux), nên mọi mục dưới đây đều
cần cậu xem.

Thời gian: khoảng 40 phút.

## Bước 1. Tải bản build và chuẩn bị dự án thử

1. Làm như bước 1 của `docs/checklist-gd3.md`, nhưng chọn lần chạy CI mới nhất của nhánh **`rvt/nc1-xoay-phong-lo-mo`**
   (hoặc nhánh gộp mới hơn luồng chính báo).
2. Mở Revit, tạo dự án mới từ template mặc định (Architectural Template). Không dùng dự án thật.
3. Mở khung chat AIchatREVIT, gõ lần lượt (mỗi dòng một tin nhắn, chờ Claude xong mới gõ tiếp):
   - `Vẽ lưới trục 5x4, trục số 1 đến 5 theo phương ngang cách nhau 6 m, trục chữ A đến D theo phương dọc cách nhau 6 m`
   - `Đặt cột ở mọi giao điểm lưới trục ở Level 1`
   - `Vẽ khung tường chữ nhật 9 m x 6 m ở Level 1, góc dưới trái ở (0, 0), rồi thêm hai vách ngăn ở x = 3000 và x = 6000 chia thành ba phòng`
   - `Đặt một cửa đi vào giữa vách ngăn ở x = 3000`

Phải thấy: lưới trục, 20 cột, khung tường có hai vách ngăn, một cửa trên vách. Nếu một trong các lệnh này hỏng thì đó là lỗi
của các giai đoạn cũ, ghi lại và báo.

## Bước 2. Xoay

Mỗi dòng một tin nhắn. Sau mỗi dòng có chữ "Ctrl+Z", bấm Ctrl+Z **một lần** trong Revit rồi mới làm dòng tiếp.

| # | Gõ / làm | Phải thấy |
| --- | --- | --- |
| 1 | `Xoay cột ở C3 góc 45 độ` | Dòng trạng thái "AIchatREVIT đang dùng lệnh Xoay phần tử…". Cột ở giao trục C-3 xoay 45° tại chỗ (không dời đi). Claude báo góc 45° và tâm xoay (12000, 12000). |
| 2 | Ctrl+Z một lần | Cột về đúng hướng cũ. Menu Undo (mũi tên cạnh nút Undo) có dòng "AIchatREVIT: rotate_elements". |
| 3 | `Xoay vách ngăn có cửa ở x = 3000 một góc 90 độ quanh điểm (3000, 3000)` | Vách quay thành nằm ngang, **cửa quay theo vách** và vẫn nằm trên vách. Claude báo đã xoay 2 phần tử (vách và cửa). |
| 4 | Ctrl+Z một lần | Vách và cửa về chỗ cũ cùng lúc. |
| 5 | `Xoay toàn bộ 20 cột 30 độ` | Không có hộp xác nhận (20 cột dưới ngưỡng 50). Các cột xoay quanh tâm cả cụm cột, Claude báo tâm. Ctrl+Z một lần thì 20 cột về như cũ. |
| 6 | Bấm chọn một cột, bấm nút ghim (Pin) trên ribbon. Gõ `Xoay cột đang chọn 45 độ` | Claude báo cột bị ghim, không xoay; mô hình không đổi. Bỏ ghim sau mục này. |

## Bước 3. Lật đối xứng (mirror)

| # | Gõ / làm | Phải thấy |
| --- | --- | --- |
| 1 | `Lật đối xứng 3 phòng tầng 1 qua trục 3, giữ bản gốc` (hoặc `Lật đối xứng các tường và cửa ở Level 1 qua trục 3`) | Bản đối xứng của khung tường, hai vách và cửa hiện bên phải trục 3 (từ x = 15000 tới x = 24000). Bản gốc còn nguyên. Cửa trên vách bản sao nằm trên vách bản sao. |
| 2 | Ctrl+Z một lần | Bản sao biến mất hết cùng lúc, bản gốc không đổi. |
| 3 | `Lật đối xứng vách ngăn ở x = 3000 qua trục B, không giữ bản gốc` | Vách (và cửa) bị lật tại chỗ qua trục B, không có bản sao. Ctrl+Z một lần thì về như cũ. |
| 4 | `Lật đối xứng toàn bộ cột qua trục 3` | Claude **không** nói gì về "không giữ" thì mặc định giữ bản gốc: thấy thêm cột bản sao (cột trùng chỗ có thể bị Revit cảnh báo, cảnh báo đó Claude nhận được, không có hộp thoại chặn). Ctrl+Z một lần. |
| 5 | Thêm một dòng chữ (Annotate → Text) trên mặt bằng, chọn nó và một bức tường. Gõ `Lật đối xứng hai phần tử đang chọn qua trục 2` | Claude báo không lật chung được chữ ghi chú (chỉ thuộc một khung nhìn) với tường; mô hình không đổi. Xoá dòng chữ sau mục này. |

## Bước 4. Lỗ mở

Trước bước này: `Thêm Level 3 ở cao độ 8000 mm` và `Vẽ sàn 9 m x 6 m ở Level 2, góc dưới trái ở (0, 0)`.

| # | Gõ / làm | Phải thấy |
| --- | --- | --- |
| 1 | `Mở lỗ thang máy 2 x 2 m xuyên từ Level 1 tới Level 3, góc dưới trái ở (6000, 6000)` | Dòng trạng thái "… Tạo lỗ mở…". Claude báo một lỗ shaft, diện tích 4 m². Xem mặt bằng và 3D: có Shaft Opening 2 × 2 m từ Level 1 tới Level 3, cắt mọi sàn nó đi qua. |
| 2 | `Khoét một lỗ 1 x 1 m trên sàn Level 2, tâm ở (4500, 3000)` | Sàn Level 2 có lỗ 1 × 1 m đúng chỗ (xem 3D hoặc mặt bằng Level 2). Claude báo diện tích 1 m². |
| 3 | `Mở một lỗ rộng 1200 mm cao 1000 mm trên tường dưới (y = 0), tâm lỗ cách đầu tường 4500 mm, cách sàn 900 mm` | Tường có lỗ chữ nhật đúng kích thước. Claude báo bề rộng, chiều cao thực. Bấm chọn lỗ, kiểm Properties. |
| 4 | Ctrl+Z ba lần | Ba lỗ biến mất lần lượt, mỗi lần một lệnh. |
| 5 | `Mở lỗ 2 x 2 cm trên sàn Level 2` | Claude báo lỗ nhỏ hơn 50 mm bị từ chối (đề nghị kiểm lại đơn vị), mô hình không đổi. |
| 6 | Vẽ một tường cong (Wall → Start-End-Radius Arc). Gõ `Mở lỗ 1 x 1 m trên tường cong vừa vẽ` | Claude báo chỉ nhận tường thẳng; mô hình không đổi. |

## Bước 5. Phòng kèm diện tích

| # | Gõ / làm | Phải thấy |
| --- | --- | --- |
| 1 | `Tạo phòng cho mọi vùng kín ở Level 1 rồi báo diện tích` | Ba phòng trong ba ô của khung 9 × 6 m (và ba ô bản sao nếu còn từ bước 3). Claude báo diện tích từng phòng và tổng. **So với Revit**: chọn một phòng, xem ô Area trong Properties: số Claude báo phải khớp (Revit đo diện tích phòng theo mặt trong tường nên nhỏ hơn 3 × 6 = 18 m² một chút; con số Claude báo là con số Revit đo, không phải tự tính). |
| 2 | `Liệt kê các phòng ở Level 1` | Claude kể tên, số, diện tích m², chu vi, trạng thái từng phòng, khớp Properties. |
| 3 | Vẽ ba tường thành hình chữ U hở một cạnh ở chỗ trống (ví dụ từ (20000, 0)). Gõ `Tạo phòng ở giữa hình chữ U vừa vẽ` | Claude báo điểm đó nằm ở vùng chưa kín, **không tạo phòng nào**; Project Browser / bảng phòng không có phòng mới. |
| 4 | `Tạo phòng ở giữa ô bên trái khung 9 x 6 m` (ô đã có phòng) | Claude báo đã có phòng ở đó, không tạo trùng. |
| 5 | `Tạo phòng tên "Kho", số 101 ở giữa hình chữ U, và phòng tên "Bếp" ở ô giữa` sau khi đã xoá phòng ô giữa | Vì một điểm hở, **cả lệnh bị từ chối**, phòng "Bếp" cũng không được tạo (đúng quyết định đã chốt: hở một chỗ là từ chối cả lệnh). |
| 6 | Ctrl+Z một lần sau mục 1 | Mọi phòng của lần tạo đó biến mất cùng lúc. |

## Bước 6. Ngưỡng hỏi lại và Ctrl+Z

| # | Gõ / làm | Phải thấy |
| --- | --- | --- |
| 1 | `Vẽ 60 vách ngăn ngắn dài 1 m song song, cách nhau 500 mm, ở chỗ trống` rồi `Xoay cả 60 vách đó 90 độ` | Có hộp xác nhận của AIchatREVIT ghi 60 phần tử và chữ "Xoay phần tử". Bấm **Không**: Claude báo người dùng từ chối, các vách không xoay. |
| 2 | Gõ lại `Xoay cả 60 vách đó 90 độ`, lần này bấm **Có** | Các vách xoay; Ctrl+Z một lần thì cả 60 về như cũ. |

## Bước 7. Các mục bước test N1 thêm (09/12/2026)

Bước test N1 (một agent khác, chưa viết N1) sửa ba chỗ; các chỗ này chỉ xem được trên Revit thật.

| # | Gõ / làm | Phải thấy |
| --- | --- | --- |
| 1 | Bấm chọn **riêng cái cửa** trên vách ngăn x = 3000 (không chọn vách). Gõ `Lật đối xứng cửa đang chọn qua trục B, không giữ bản gốc` | Hoặc cửa lật tại chỗ trên vách, **không có cửa thứ hai** xuất hiện; hoặc Claude báo Revit không lật được và mô hình không đổi. Nếu thấy hai cửa (một cửa cũ, một cửa lật) thì ghi lại: đó là lỗi tớ đã chặn trong mã, không được xảy ra. Ctrl+Z một lần nếu có đổi. |
| 2 | Chọn riêng cái cửa đó. Gõ `Xoay cửa đang chọn 90 độ` | Revit thường không cho xoay cửa ra khỏi tường: Claude báo lỗi rõ ràng, mô hình không đổi. Nếu Revit xoay được thì cửa vẫn nằm trong vách và Ctrl+Z một lần về như cũ. |
| 3 | `Lật đối xứng 60 cột` (vẽ thêm cột cho đủ 60 nếu cần) `qua trục 3, giữ bản gốc` | Hộp xác nhận ghi đúng 60 phần tử. Bấm **Có**: Claude báo đã tạo 60 phần tử (`created`), đúng bằng số trong hộp xác nhận. Nếu Claude báo nhiều hơn số trong hộp thì ghi lại cả hai số. Ctrl+Z một lần. |
| 4 | Lật vách ngăn có cửa, giữ bản gốc (bước 3 mục 1). Đếm số phần tử mới trong mô hình (chọn vùng bản sao, xem số ở góc dưới phải màn hình) | Số phần tử mới bằng số Claude báo "Tạo mới …" (vách và cửa). Ghi lại nếu khác. |
| 5 | Chỉ khi có sẵn một file trung tâm (worksharing) và một tài khoản Revit thứ hai: người thứ hai mượn (borrow) một bức tường có cửa. Ở máy cậu, chọn **riêng cái cửa** trên tường đó, gõ `Xoay cửa đang chọn 90 độ` rồi `Lật đối xứng cửa đang chọn qua trục 2` | Claude báo tường đang do người khác giữ, **không hỏi xác nhận**, mô hình không đổi. Không có file trung tâm thì bỏ qua mục này. |
| 6 | Cũng với file trung tâm: người thứ hai mượn một sàn. Ở máy cậu gõ `Mở lỗ thang máy 2 x 2 m xuyên từ Level 1 tới Level 3` ở chỗ có sàn đó | Ghi lại Revit làm gì: tạo được shaft cắt sàn người khác giữ, hay báo lỗi. Lệnh shaft chưa kiểm workshared các sàn bị cắt (chưa biết trước sàn nào bị cắt); kết quả mục này quyết định có cần thêm kiểm tra không. |

## Ghi lại khi thấy khác

Ghi số bước, số mục, câu đã gõ, câu Claude trả lời và ảnh chụp màn hình. Đặc biệt cần biết:

- diện tích Claude báo có khớp ô Area trong Properties không (bước 5 mục 1, 2);
- mirror tường có cửa: cửa có đi theo đúng vách bản sao không (bước 3 mục 1);
- lỗ mở tường: lỗ có nằm đúng chỗ (tâm lỗ cách đầu tường đúng khoảng đã nói) và đúng cao độ bậu không (bước 4 mục 3);
- phòng tạo ra có ở đúng phase của khung nhìn đang mở không;
- lật tại chỗ (không giữ bản gốc) có bao giờ để lại hai bản (bước 7 mục 1);
- số Claude báo "Tạo mới" khi lật giữ bản gốc có bằng số phần tử thật Revit tạo không (bước 7 mục 3, 4).
