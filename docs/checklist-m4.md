# Checklist thử tay đợt nâng cấp 2, bước M4 (tường kính có lưới và đố, mái đùn, đường phân phòng)

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình.

M4 thêm ba lệnh vẽ cho Claude: **Vẽ tường kính** (tường kính chia ô, có đố), **Vẽ mái đùn** (mái vòm, mái hai dốc vẽ theo mặt
cắt rồi kéo dài) và **Vẽ đường phân phòng** (đường chia một không gian thành nhiều phòng mà không cần tường). Cả ba **chưa chạy
trên Revit thật**: tớ chỉ thử được bằng Revit giả trên máy Linux. Có ba chỗ tớ phải đoán cách Revit làm, chỉ cậu kiểm được:

- **bước 3**, dòng 1: đường lưới đứng có thật là đứng không (nếu Revit đặt ngược, Claude sẽ báo lỗi "placed a curtain grid line
  … where the add-in expected the other direction" và không vẽ gì; khi đó chép nguyên câu gửi luồng chính);
- **bước 4**, dòng 1: mái có nằm đúng phía (bên trái hướng vẽ, xem hình ở dưới) không;
- **bước 5**, dòng 2: Claude có báo đúng diện tích phòng trước / sau không.

Thời gian: khoảng 30–40 phút.

## Bước 1. Tải bản build và chuẩn bị dự án

- [ ] Làm như bước 1 của `docs/checklist-gd3.md`, nhưng chọn lần chạy CI mới nhất của nhánh **`rvt/m4-tuong-kinh-mai-phong`**
  (hoặc nhánh mới hơn luồng chính báo).
- [ ] Tạo dự án mới từ template mặc định (Metric). Không dùng dự án thật. Template có sẵn Level 1, Level 2, mặt bằng Level 1,
  ít nhất một loại tường kính không tự chia lưới (template Metric thường có "Curtain Wall: Curtain Wall 1"; "Storefront" thường tự chia), một loại đố (ví dụ "Rectangular Mullion: 50 x 150mm") và một
  loại mái.
- [ ] Mở mặt bằng **Level 1**. Mở khung chat AIchatREVIT.

## Bước 2. Mọi thứ cũ vẫn đạt

- [ ] Bước 3 của `docs/checklist-gd3.md` (vẽ tường thường, một bước Ctrl+Z) vẫn đạt.

## Bước 3. Tường kính có lưới và đố

Mỗi dòng một tin nhắn, cùng một cuộc trò chuyện.

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Dựng mặt tiền kính loại Curtain Wall 1 dài 12 m cao 7 m từ (0,0) đến (12000,0), chia ô 1500 × 1750, có đố 50 x 150` | Dòng trạng thái hiện "AIchatREVIT đang dùng lệnh Vẽ tường kính…". Revit hiện **hộp hỏi lại** (63 phần tử, quá ngưỡng 50) ghi "Vẽ 1 tường kính, 10 đường lưới, 52 đố.". Bấm Có. Một tường kính dài 12 m cao 7 m; mở mặt đứng South (hoặc 3D): **7 đường lưới đứng** cách nhau 1500 mm tính từ đầu tường (0,0), **3 đường ngang** cách nhau 1750 mm tính từ chân tường; đố trên mọi đường lưới vừa thêm. Claude báo 32 ô, ô 1500 × 1750. |
| 2 | Chọn tường, xem mặt đứng | Ghi lại: lưới có bị chồng với lưới sẵn có của loại tường không (nếu có, lẽ ra Claude phải từ chối ở dòng 1 với câu "already divides itself"; xem dòng 5). Đố ở viền tường (do loại tường tự thêm) không tính trong 52 đố. |
| 3 | Bấm **Ctrl+Z** một lần | Tường, lưới và đố mất cùng lúc. Menu Undo ghi **AIchatREVIT: create_curtain_walls**. Bấm Redo cho tường quay lại. |
| 4 | `Vẽ tường kính loại Basic Wall: Generic - 200mm dài 5 m` | Claude báo loại này **không phải tường kính** và gợi ý dùng lệnh vẽ tường thường. Không có gì được vẽ nếu Claude chưa tự gọi lệnh khác. |
| 5 | `Vẽ tường kính loại Storefront dài 6 m từ (0,3000), chia ô 1500` (Storefront tự chia lưới theo loại: Properties của loại, Vertical Grid Layout khác "None") | Claude báo loại này **đã tự chia** (kèm kiểu chia) và không thêm lưới; nếu Claude vẽ lại không lưới thì tường mang lưới của loại. Ghi lại tên loại đã thử và kiểu chia Claude báo. |
| 6 | `Vẽ tường kính dài 6 m chia ô 200 mm` | Claude báo khoảng chia phải từ 300 đến 12 000 mm. Không có gì được vẽ. |

## Bước 4. Mái đùn

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Lợp mái vòm cung cao 2 m trên hiên rộng 6 m dài 10 m: mặt cắt theo đường từ (20000,0) đến (26000,0), mép mái cao 3000, kéo dài 10 m về phía bắc` | Dòng trạng thái hiện "Vẽ mái đùn". Không có hộp hỏi lại (2 phần tử). Một mái vòm: mặt cắt là cung tròn từ (20000,0) lên đỉnh cao 5000 mm tại giữa rồi xuống (26000,0); mái kéo dài **về phía bắc** (y dương, tức **bên trái** khi nhìn từ (20000,0) về (26000,0)) từ y = 0 tới y = 10000. Trên mặt bằng có một **mặt phẳng tham chiếu** tên **AIchatREVIT roof 1** chạy theo đường (20000,0)–(26000,0). Claude báo đỉnh cao 5000 mm, chiều dài đùn 10000 mm, nhắc không xoá mặt phẳng tham chiếu. |
| 2 | Mở 3D | Mái liền, đúng phía, cong đều. **Nếu mái nằm phía nam (y âm)**: ghi lại, đây là chỗ tớ đoán sai chiều pháp tuyến. |
| 3 | `Vẽ thêm mái hai dốc: mặt cắt theo đường (30000,0)–(30000,8000), mép mái cao 2800 ở hai đầu, đỉnh cao 5300 ở giữa, kéo dài 12 m` | Mái hai dốc, mặt phẳng tham chiếu mới tên **AIchatREVIT roof 2**. Ghi lại mái nằm phía nào của đường (bên trái hướng vẽ (30000,0) → (30000,8000) là phía tây, x nhỏ hơn). |
| 4 | Bấm **Ctrl+Z** một lần | Mái hai dốc và mặt phẳng **AIchatREVIT roof 2** mất cùng lúc. Menu Undo ghi **AIchatREVIT: create_extrusion_roof**. |
| 5 | `Lợp mái theo mặt cắt khép kín (0,3000) → (3000,5000) → (6000,3000) → (0,3000)` | Claude báo mặt cắt mái đùn phải **hở** (không khép lại). Không có gì được vẽ. |
| 6 | Xoá thử mặt phẳng **AIchatREVIT roof 1** bằng tay (rồi Ctrl+Z ngay) | Ghi lại Revit làm gì với mái vòm (mất mái, báo lỗi, hay không sao). |

## Bước 5. Đường phân phòng

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Vẽ tường bao 8 × 5 m từ (0,20000) và tạo một phòng tên Khách ở giữa` | Bốn tường, một phòng khoảng 40 m² (tính theo tim tường; Revit có thể báo nhỏ hơn vì tính theo mặt tường). Ghi diện tích Revit hiện. |
| 2 | `Chia phòng khách bếp bằng đường phân phòng ở x = 5000 rồi tạo phòng Bếp ở phần còn lại` | Dòng trạng thái hiện "Vẽ đường phân phòng" rồi "Tạo phòng". Một đường phân phòng từ (5000,20000) tới (5000,25000) trên mặt bằng Level 1. Claude báo **phòng Khách đổi diện tích** (từ khoảng 40 m² còn khoảng 25 m²) và **một vùng mới chưa có phòng** khoảng 15 m² kèm toạ độ, rồi tạo phòng Bếp ở đó. Hai phòng hiện đúng hai bên đường. |
| 3 | Bấm **Ctrl+Z** hai lần | Lần 1 bỏ phòng Bếp; lần 2 bỏ đường phân phòng (menu Undo ghi **AIchatREVIT: create_room_separation_lines**), phòng Khách trở lại khoảng 40 m². |
| 4 | Tạo tầng mới chưa có mặt bằng (Level 3, bỏ tích "Make Plan View"), rồi gõ `Vẽ đường phân phòng trên Level 3 từ (0,0) đến (0,5000)` | Claude báo tầng này **chưa có mặt bằng**, gợi ý tạo mặt bằng trước. Nếu Claude tự tạo mặt bằng rồi gọi lại thì đường phải nằm trên mặt bằng mới. |

## Bước 6. Một bước hoàn tác và lỗi giữa chừng

- [ ] Sau mỗi lệnh ở bước 3–5, **Ctrl+Z một lần** bỏ hết những gì lệnh đó vẽ. Không còn phần tử lẻ (đường lưới, đố, mặt phẳng
  tham chiếu, đường phân phòng).
- [ ] Đang trong lệnh khác của Revit (ví dụ đang vẽ tường dở), gõ một yêu cầu ở bước 3: Claude báo "Revit đang bận" hoặc báo
  lỗi rõ; không có gì dở dang.
- [ ] Bật **Xem trước** (nếu bản build có) rồi gõ yêu cầu ở bước 3 dòng 1: Claude chỉ mô tả, mô hình không đổi.
- [ ] Nếu ở bước nào Revit từ chối (Claude báo "Revit could not…", "Revit created … more than …", "Revit placed a curtain grid
  line…"): chép nguyên văn câu Claude báo, chụp màn hình, ghi loại đang dùng. Mô hình phải không đổi gì.

## Bước 6b. Bổ sung của bước test (chỉ kiểm được trên Revit thật)

Các chỗ này Revit giả không bắt được; tớ rà mã và tài liệu `RevitAPI.xml` bốn đời nhưng chưa chạy trên Revit thật.

- [ ] **Dự án đổi gốc toạ độ** (Manage › Position › Relocate Project hoặc Shared Coordinates, Elevation Base = Shared): lặp
  bước 3 dòng 1, bước 4 dòng 1 và bước 5 dòng 2. Tường kính, mái, mặt phẳng tham chiếu và đường phân phòng phải nằm đúng tầng
  (lệnh dùng cao độ tầng theo gốc dự án). Nếu đường phân phòng báo lỗi "curve must lie in the sketch plane" thì chép nguyên câu.
- [ ] **Hai mặt bằng cùng tầng** (một mặt bằng tên khác, ví dụ "Level 1 - copy"): mở mặt bằng thứ hai rồi gõ bước 5 dòng 2.
  Đường phân phòng phải thuộc mặt bằng **đang mở** (Claude báo tên mặt bằng ở trường `view`).
- [ ] **Mở 3D rồi vẽ mái đùn** (đang không ở mặt bằng): mặt phẳng tham chiếu vẫn tạo được, hoặc Claude báo lỗi rõ; mô hình không
  đổi khi lỗi.
- [ ] **Vùng kín mới** (bước 5 dòng 2): danh sách `new_areas_without_room` không có vùng ngoài công trình hay vùng 0 m²; điểm
  Claude báo nằm trong đúng vùng (thử bằng cách tạo phòng tại điểm đó).
- [ ] **Số đố** (bước 3 dòng 1): đếm đố bằng Schedule hoặc chọn hết đố (Select All Instances): đúng 52 đố cộng đố viền của loại
  (nếu loại có đố viền, không tính trong 52). Nếu Revit tạo khác 52 thì lệnh báo "Revit created … mullions" và không vẽ gì.
- [ ] **Tường kính nhiều đoạn** (một lần gọi 3–4 tường): mỗi tường có lưới riêng, Ctrl+Z một lần bỏ hết.

## Bước 7. Ghi kết quả

- [ ] Ghi đời Revit đã thử (2024 / 2025 / 2026 / 2027).
- [ ] Ghi mục nào đạt, mục nào không, kèm câu Claude báo; gửi luồng chính. Ba chỗ cần nhất: hướng đường lưới (bước 3 dòng 1),
  phía mái (bước 4 dòng 1–3), diện tích phòng (bước 5 dòng 2).
