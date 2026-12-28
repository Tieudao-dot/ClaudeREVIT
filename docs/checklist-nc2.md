# Checklist thử tay đợt nâng cấp N2 (dầm, mái, cầu thang)

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình.

Đợt N2 thêm ba lệnh vẽ cho Claude: **Vẽ dầm**, **Vẽ mái**, **Vẽ cầu thang**. Cả ba **chưa chạy trên Revit thật** (tớ chỉ
thử được bằng Revit giả trên máy Linux), nên mọi mục dưới đây đều cần cậu xem. Quan trọng nhất là **bước 5** (cầu thang:
Ctrl+Z một lần có bỏ hết không, lỗi giữa chừng có để lại gì không): phần này dùng một cách mở bước hoàn tác riêng của
Revit cho cầu thang mà Revit giả không mô phỏng được hết.

Thời gian: khoảng 30 phút.

## Bước 1. Tải bản build và chuẩn bị dự án

- [ ] Làm như bước 1 của `docs/checklist-gd3.md`, nhưng chọn lần chạy CI mới nhất của nhánh
  **`rvt/nc2-dam-mai-cau-thang`** (hoặc nhánh mới hơn luồng chính báo).
- [ ] Tạo dự án mới từ template mặc định (Metric). Không dùng dự án thật.
- [ ] Nạp một loại dầm: **Insert → Load Family → Structural → Framing → Concrete → M_Concrete-Rectangular Beam**, chọn
  loại **300 x 600mm** (nếu không có đúng loại này thì chọn loại bất kỳ rồi ghi lại tên).
- [ ] Mở mặt bằng **Level 1**. Mở khung chat AIchatREVIT.

## Bước 2. Mọi thứ cũ vẫn đạt

- [ ] Bước 3 của `docs/checklist-gd3.md` (lưới trục, tường, cột; mỗi lệnh một bước Ctrl+Z) vẫn đạt.

## Bước 3. Dầm

Mỗi dòng một tin nhắn, cùng một cuộc trò chuyện.

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Vẽ lưới trục 5x4 cách nhau 6 m và đặt cột ở mọi giao điểm, từ Level 1 lên Level 2` | Lưới trục và 20 cột (như checklist giai đoạn 3). |
| 2 | `Đặt dầm 300x600 nối các đầu cột trục A` | Dòng trạng thái hiện "AIchatREVIT đang dùng lệnh Vẽ dầm…". Mở 3D: 4 dầm nằm ở **đỉnh cột trục A** (Level 2), nối đúng tâm các cột, mỗi dầm dài 6000 mm. Chọn một dầm, xem Properties: loại 300 x 600mm, Reference Level = Level 2. Claude báo lại số dầm và chiều dài thực. |
| 3 | Bấm **Ctrl+Z** một lần | Cả 4 dầm mất cùng lúc. Menu Undo (mũi tên cạnh nút Undo) ghi **AIchatREVIT: create_beams**. Bấm Redo cho dầm quay lại. |
| 4 | `Hạ các dầm trục B xuống 150 mm so với Level 2` (hoặc `Đặt dầm trục B thấp hơn Level 2 là 150 mm`) | Dầm mới thấp hơn đỉnh cột 150 mm. Properties: Start / End Level Offset = -150. |
| 5 | Xoá mọi loại dầm khỏi dự án (Project Browser → Families → Structural Framing → xoá), rồi gõ `Đặt một dầm từ (0,0) đến (6000,0) ở Level 2` | Claude báo dự án chưa có loại dầm và chỉ cách nạp (Insert → Load Family → Structural → Framing). Không có gì được vẽ. |

## Bước 4. Mái

Nạp lại loại dầm nếu cần. Tạo dự án mới cho bước này cũng được.

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Vẽ tường bao hình chữ nhật 10 x 8 m ở Level 2, góc dưới trái tại (0,0)` | 4 tường trên Level 2. |
| 2 | `Lợp mái dốc 30° có đua 600 mm theo tường bao tầng 2` | Trạng thái "AIchatREVIT đang dùng lệnh Vẽ mái…". Mở 3D: mái 4 mái dốc (mái hông) **dốc về phía ngoài**, mép mái thò ra ngoài đường bao Claude dùng 600 mm mỗi phía (đo trên mặt bằng Level 2; Claude thường lấy tim tường làm đường bao, mô tả lệnh gợi ý mặt ngoài tường: ghi lại Claude lấy theo đường nào, xem các điểm "boundary" trong kết quả). Chọn mái → Edit Footprint: cả 4 cạnh có ký hiệu dốc, Slope = 30°. Claude báo độ dốc bằng độ và tỉ số (30° ≈ 0,5774). |
| 3 | Bấm **Ctrl+Z** một lần | Cả mái mất. Menu Undo ghi **AIchatREVIT: create_roof**. |
| 4 | `Lợp mái bằng theo tường bao tầng 2` | Mái phẳng, không cạnh nào có ký hiệu dốc. Claude nói rõ đây là mái bằng. |
| 5 | `Lợp mái hai mái dốc 25° theo tường bao tầng 2, hai đầu hồi ở hai cạnh ngắn` | Chỉ hai cạnh dài có dốc 25°, hai cạnh ngắn là đầu hồi (mái dạng chữ A). |
| 6 | `Lợp mái dốc 80°` | Claude báo dốc quá 75° bị từ chối, không vẽ gì. |
| 7 | Vẽ tường bao hình chữ L ở Level 2 (vd các góc (0,0), (12000,0), (12000,5000), (5000,5000), (5000,9000), (0,9000)), rồi `Lợp mái dốc 30° đua 600 mm theo tường bao chữ L, mép mái cao hơn Level 2 là 300 mm` | Mép mái chạy song song với mọi tường, cách đường bao Claude dùng đúng 600 mm ở cả góc lồi lẫn góc lõm (đo trên mặt bằng). Chọn mái: Properties ghi **Base Offset From Level = 300**. Claude báo base offset 300 mm. |

Ghi lại: mép mái nằm ở cao độ nào (mép đua đặt ở Level 2 + "base offset", phần mái dốc lên từ đó); mái có dốc **ngược vào
trong** không (nếu có là lỗi).

## Bước 5. Cầu thang (cần xem kỹ nhất)

| # | Gõ / làm | Phải thấy |
| --- | --- | --- |
| 1 | `Đặt thang thẳng rộng 1200 từ Level 1 lên Level 2 tại (2000, 3000) hướng lên trên` | Trạng thái "AIchatREVIT đang dùng lệnh Vẽ cầu thang…". Mặt bằng Level 1: một vế thang thẳng bắt đầu ở (2000, 3000), đi theo chiều +Y (lên trên màn hình), rộng 1200. Mở 3D: thang đi từ sàn Level 1 tới đúng Level 2. Claude báo số bậc, chiều cao bậc, bề rộng mặt bậc **khớp** Properties của thang (Actual Number of Risers, Actual Riser Height, Actual Tread Depth). Số bậc hợp lý (chiều cao bậc không quá mức tối đa của loại thang). |
| 2 | Xem có **lan can** không | Ghi lại: Revit có tự tạo lan can không (nếu có: ghi tên loại lan can và nó nằm một bên hay hai bên), và Claude báo số lan can có khớp không. Add-in **không** tự tạo lan can; nếu không có lan can, Claude phải nhắc cách thêm (Architecture → Railing → Place on Stair/Ramp). |
| 2b | Nếu dự án có từ hai loại cầu thang trở lên (Project Browser → Families → Stairs): `Đặt thang thẳng loại <tên loại khác loại mặc định> từ Level 1 lên Level 2 tại (8000, 3000) hướng lên trên` | Thang dùng đúng loại đã nói. Chiều cao bậc thực (Actual Riser Height) **không lớn hơn** chiều cao bậc tối đa của loại đó (Edit Type → Maximum Riser Height); Revit không hiện cảnh báo về bậc. Ghi lại số bậc Claude báo và số trong Properties. |
| 3 | Bấm **Ctrl+Z** **một lần** | **Cả cầu thang biến mất, kể cả lan can** (nếu có). Menu Undo chỉ có **một** dòng **AIchatREVIT: create_stairs**, không có các dòng lẻ như "Create Stairs", "Run". Bấm Redo cho thang quay lại đủ. |
| 4 | `Đặt thang thẳng từ Level 2 xuống Level 1 tại (0,0)` (tầng trên thấp hơn tầng dưới) | Claude báo tầng trên không cao hơn tầng dưới, gợi ý đổi chỗ hai tầng. Không có gì được vẽ, Ctrl+Z không có bước mới. |
| 5 | `Đặt thang thẳng rộng 400 từ Level 1 lên Level 2` | Claude báo bề rộng dưới 600 mm bị từ chối. |
| 6 | **Lỗi giữa chừng:** `Đặt thang thẳng từ Level 1 lên Level 2, bắt đầu (0,0), kết thúc (0,1000)` (vế quá ngắn so với số bậc cần) | Claude báo vế thang không đủ dài, nêu chiều dài cần. **Mô hình không còn gì** của lần thử này: không có cầu thang dở, không có vế lẻ, không có lan can lẻ; menu Undo **không** có bước mới. |
| 7 | **Lỗi giữa chừng (cách 2):** để một hộp thoại của Revit đang mở (vd Properties của một loại đang sửa) rồi gửi câu ở mục 1 | Claude báo "Revit đang bận" hoặc lỗi rõ ràng; không có cầu thang dở. Đóng hộp thoại rồi gửi lại thì vẽ được. |
| 8 | Trong **một tin nhắn**: `Đặt 50 dầm dài 1 m ở Level 2 thành một hàng, rồi đặt thêm một thang thẳng từ Level 1 lên Level 2 tại (30000, 0)` | 50 dầm vẽ không hỏi. Trước khi vẽ cầu thang, hộp xác nhận của AIchatREVIT hiện ra (cộng dồn cả lượt chat là 51 phần tử: cầu thang cũng đi qua cổng hỏi lại). Bấm **Không** thì không có cầu thang, 50 dầm vẫn còn. |
| 9 | `Đặt 3 cầu thang ...` trong một câu | Claude gọi lệnh ba lần (mỗi lần một cầu thang; bản này mỗi lần gọi chỉ một thang), mỗi thang **một** bước Ctrl+Z riêng. |

Ghi lại nguyên văn mọi lỗi Claude báo ở bước 5, và ảnh menu Undo sau mục 1 và mục 6.

## Bước 6. Dự án workshared (nếu có thể)

- [ ] Mở một dự án workshared mẫu (tạo bằng Collaborate → Collaborate), lưu central, mở bản local. Vẽ dầm, mái, cầu thang
  như trên: phải vẽ được bình thường. Nếu có hai máy: máy kia giữ (borrow) Level 2 rồi thử lại, ghi lại điều Claude báo.

## Gửi kết quả

Gửi luồng chính: đời Revit đã thử; bảng bước 3, 4, 5 (số mục + điều thấy khác + ảnh); đặc biệt kết quả **bước 5 mục 3
(Ctrl+Z một lần)** và **mục 6, 7 (lỗi giữa chừng không để lại gì)**, và việc lan can có tự tạo không.
