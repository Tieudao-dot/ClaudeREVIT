# Checklist thử tay đợt nâng cấp 2, bước M5 (đặt family gắn chủ, thư viện family)

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình.

M5 thêm ba lệnh cho Claude: **Đặt family gắn chủ** (tủ treo, đèn tường, lavabo gắn tường, đèn ốp trần), **Tìm family trong
thư viện** và **Nạp family** (từ thư viện Revit đã cài trên máy cậu). Cả ba **chưa chạy trên Revit thật**: tớ chỉ thử được bằng
Revit giả trên máy Linux, thư viện giả là thư mục tạm, không có file family thật nào. Quan trọng nhất là **bước 3** (tủ treo
đúng mặt tường, đúng cao độ), **bước 5** (nạp không ghi đè, một Ctrl+Z) và **bước 7** (nạp xong vẫn an toàn).

Thời gian: khoảng 30–40 phút.

## Bước 1. Tải bản build và chuẩn bị

- [ ] Làm như bước 1 của `docs/checklist-gd3.md`, nhưng chọn lần chạy CI mới nhất của nhánh **`rvt/m5-dat-family`** (hoặc
  nhánh mới hơn luồng chính báo).
- [ ] Kiểm Revit đã có thư viện family: Revit › **Options › File Locations › Places**. Từ Revit 2023 thư viện chuẩn tải riêng
  (Insert › Load Autodesk Family, hoặc bộ cài "Content" của Autodesk). Ghi lại tên các thư viện trong danh sách (ví dụ
  "Metric Library") và đường dẫn có phải ổ mạng `\\...` không.
- [ ] Tạo dự án mới từ template mặc định (Metric). Không dùng dự án thật.
- [ ] Vẽ tay một tường thẳng dài khoảng 4 000 mm trên Level 1 (Basic Wall Generic - 200mm), một sàn và một trần
  (Ceiling) trong một phòng nhỏ. Chọn tường, xem id của tường (Manage › IDs of Selection), ghi lại.

## Bước 2. Mọi thứ cũ vẫn đạt

- [ ] Đặt bàn bằng lệnh cũ (`Đặt bàn M_Table ở (1000, 1000) tầng Level 1`) vẫn chạy như trước.

## Bước 3. Đặt family gắn tường

Template Metric thường không có sẵn family gắn tường; nạp trước bằng bước 5 (ví dụ tủ treo bếp "Upper Cabinet" trong thư mục
Casework) hoặc tự Load Family.

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Đặt 3 tủ treo bếp dọc tường <id tường> cách đầu tường 500, 1400, 2300, cao 1500, phía trong` | Dòng trạng thái hiện "AIchatREVIT đang dùng lệnh Đặt family gắn chủ…". Ba tủ nằm **trên tường**, đáy tủ cao 1 500 mm so với chân tường (Properties: Elevation / Offset), quay mặt ra **phía trong** (phía ngược với mũi tên lật của tường). Claude báo id, vị trí, cao độ thực. |
| 2 | `Đặt thêm một tủ ở phía ngoài cách đầu tường 3000` | Tủ quay ra **phía ngoài**. Nếu tủ quay nhầm phía: ghi lại loại family (Hosted hay Face-based, xem Family Category and Parameters). |
| 3 | `Đặt tủ cách đầu tường 9000` | Claude báo vị trí vượt quá chiều dài tường (nêu chiều dài thật). **Không có gì được vẽ.** |
| 4 | Bấm **Ctrl+Z** một lần (sau dòng 1) | Cả ba tủ mất cùng lúc. Menu Undo ghi **AIchatREVIT: place_hosted_families**. Tường không đổi. |
| 5 | `Đặt bàn M_Table gắn vào tường <id tường>` | Claude được báo bàn là family theo tầng, dùng lệnh đặt family thường. |
| 6 | (Bước test M5) Tường có **Location Line** khác "Wall Centerline" (ví dụ "Finish Face: Exterior"): lặp dòng 1 và 2 trên tường đó | Tủ vẫn nằm **sát mặt tường** đúng phía, không lún vào tường, không lơ lửng cách tường. Ghi lại nếu lệch (add-in dời điểm đặt nửa bề dày tường tính từ đường định vị). |
| 7 | (Bước test M5) Dựng một tường kính (lệnh vẽ tường kính hoặc tay), gõ `Đặt tủ treo vào tường kính <id>` | Claude báo tường kính / tường xếp chồng không gắn được family gắn chủ, gợi ý đặt lên tường thường, sàn hoặc trần. **Không có gì được vẽ**, không hộp thoại Revit. Làm tương tự với một tường xếp chồng (Stacked Wall) nếu có. |

## Bước 4. Đặt family trên sàn, dưới trần

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Đặt đèn ốp trần <loại đèn trần face-based> ở giữa trần <id trần>` | Đèn nằm sát **mặt dưới** của trần, đúng điểm. |
| 2 | `Đặt đèn đó ở (99000, 99000) trên trần <id trần>` | Claude báo điểm nằm ngoài trần, nêu khung biên. Không có gì được vẽ. |
| 3 | `Xoay đèn 45 độ khi đặt` (đặt cái mới trong trần) | Đèn mới quay 45°. |

## Bước 5. Tìm và nạp family từ thư viện

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Tìm bàn ăn tròn trong thư viện` | Dòng trạng thái hiện "Tìm family trong thư viện". Claude liệt kê vài file (tên thư viện, đường dẫn trong thư viện, cỡ KB, đời Revit). Ghi lại **thời gian chờ** (thư viện chuẩn có vài nghìn file; Revit có đứng lâu không). |
| 2 | `Nạp bàn ăn tròn loại 1220 rồi đặt giữa phòng` (dùng tên file Claude vừa tìm) | Một family mới trong Project Browser › Families. Menu Undo có **AIchatREVIT: load_family** rồi **AIchatREVIT: place_family_instance**. Không hiện hộp thoại nào của Revit. |
| 3 | `Nạp lại đúng family đó` | Claude báo family đã có trong dự án, **không nạp đè**. |
| 4 | Bấm **Ctrl+Z** hai lần | Bàn mất, rồi family mất khỏi Project Browser. |
| 5 | Family có type catalog (nhiều cỡ, ví dụ thép hình "W Shapes" trong Structural Framing): `Nạp family W Shapes` | Claude hỏi lại cậu cần cỡ nào (nạp phải nêu tên loại). Nêu một cỡ: chỉ cỡ đó được nạp. |
| 6 | Trong **một tin nhắn**: `Nạp 11 family đèn khác nhau trong thư viện` | Nạp tối đa 10; lần thứ 11 Claude báo đã đủ 10 lần cho tin nhắn này. **Ghi lại**: ở tin nhắn sau, nạp tiếp có được không (bản này chưa nối "đếm lại từ đầu mỗi tin nhắn", xem bàn giao: nếu tin nhắn sau vẫn bị chặn thì đúng là chưa nối). |

## Bước 6. Thư viện lạ

- [ ] Options › File Locations › Places: thêm tạm một thư viện trỏ vào ổ mạng (`\\...`) nếu có. Gõ `Tìm family cửa trong thư
  viện`: Claude báo thư viện mạng bị bỏ qua, các thư viện khác vẫn tìm được. Xoá thư viện tạm sau khi thử.
- [ ] Đổi tên thư mục thư viện chuẩn tạm thời (hoặc thêm một thư viện trỏ vào thư mục không có): Claude báo thư viện đó
  không có, không lỗi Revit.

- [ ] (Bước test M5) Nếu máy có ổ đĩa ánh xạ (ví dụ `Z:` trỏ tới máy khác) chứa thư viện: thêm vào Places, gõ `Tìm family cửa trong thư
  viện`: Claude báo thư viện đó nằm trên ổ mạng ánh xạ nên bị bỏ qua. Xoá thư viện tạm sau khi thử.

## Bước 7. An toàn

- [ ] Bấm nút **Xem trước** của khung chat, gõ `Nạp family bàn tròn từ thư viện`: không có gì được nạp; khung chat báo là
  chế độ xem trước.
- [ ] Revit Options › Security (Macro): giữ mặc định. Nạp một family bất kỳ: **không** có hộp hỏi về macro, không có gì chạy.
- [ ] Mở `%LocalAppData%\AIchatREVIT\logs\commands.log`: có dòng `load_family` và `place_hosted_families`; không có nội dung file
  family.

## Ghi lại cho tớ

- Đời Revit đã thử; tên các thư viện trong Places.
- Bước 3 dòng 1–2: tủ quay đúng phía không; family là Hosted hay Face-based.
- Bước 5 dòng 1: thời gian tìm.
- Bước 5 dòng 6: tin nhắn sau có nạp tiếp được không.
- Mọi hộp thoại Revit hiện ra (chụp màn hình nếu được).
