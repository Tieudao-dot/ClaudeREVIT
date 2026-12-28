# Checklist thử tay đợt nâng cấp lệnh vẽ, đợt 1 (LV1)

Dành cho chủ dự án, làm trên máy Windows có cài Revit và Claude Code đã đăng nhập. Không cần biết lập trình. Đây là bản GỘP đầy đủ của
đợt 1 (bước gộp LV1, 11/12/2026): mọi phần đều **chưa chạy trên Revit thật, chưa thử Claude Code thật**. Cậu thử theo thứ tự dưới đây;
mỗi phần ghi đời Revit cần thử. Không có bản cài từ CI (CI chưa chạy được vì thanh toán GitHub): cần bản build thì xem `docs/ban-giao/lv1-gop.md`.

**Thứ tự thử gộp (đề xuất; tổng khoảng 3 đến 4 giờ):**

| Thứ tự | Phần | Vì sao ở vị trí này | Đời Revit cần thử |
| --- | --- | --- | --- |
| 1 | **A. Cổng an toàn trong khung chat** | mọi phần sau đều dựa vào thẻ xác nhận; hỏng thì dừng ở đây | 2024 và một đời 2025 đến 2027 |
| 2 | **B. Thông báo và xác nhận khác nằm trong khung chat** (kèm mục G.3 đến G.5 của bước gộp) | cùng cơ chế thẻ | 2024 và một đời 2025 đến 2027 |
| 3 | **L1. Z và loại** | các lệnh dựng cơ bản (tường, sàn, cột, dầm, cầu thang) | 2024, 2026 |
| 4 | **L2. Thông minh** (dựng mặt bằng theo danh sách phòng, cửa, trần) | dùng loại tường của L1 | 2025 hoặc 2026 |
| 5 | **L3. Nhìn 3D** (kèm mục G.1, G.2) | cần có nhà đã dựng ở bước 3, 4 | 2024 và 2026 |
| 6 | **RS. Gộp bước (`run_steps`)** (kèm mục G.7) | gộp các lệnh ở bước 3, 4 | 2024 và 2026 (cầu thang trong nhóm: cả hai nền) |
| 7 | **HT. Nút Hoàn tác** (kèm mục G.6) | hoàn tác việc của các lượt trên; công tắc mặc định tắt | 2024 và 2026 |
| 8 | **Bước 0. Nạp lệnh theo nhu cầu** | thử sau cùng vì đổi cách Claude đọc lệnh (công tắc mặc định tắt) | một đời .NET Framework (2024) và một đời .NET 8 / 10 |
| 9 | **G.8. Cao độ lệch gốc** (kèm L2 nếu có dự án như vậy) | chỉ khi có dự án dùng hai loại tầng khác gốc đo | bất kỳ |

Phần nào thấy lỗi thì dừng và báo luồng chính, không cần thử hết rồi mới báo.

**Thử tổng đợt 1 (bước test gộp LV1, 11/12/2026): bài "nhà phố 5 × 20 m, 3 tầng".** Sau khi từng phần đạt, làm MỘT bài liền như kế hoạch đợt 1
(`docs/cai-thien/ke-hoach-lenh-ve.md`, mục "Cậu thử") để thấy cả đợt chạy chung: mục **G.10** bên dưới là bài này viết thành bước.

## Bước 0. Nạp lệnh theo nhu cầu (công tắc thử nghiệm)

**Việc này là gì.** Mỗi tin cậu gõ, Claude phải đọc lời mô tả của mọi lệnh vẽ (khoảng 78 000 chữ, tốn hạn mức). Ở bước 0, tớ thêm một
công tắc **thử nghiệm**: Claude chỉ đọc sẵn khoảng 12 000 chữ mô tả của 9 lệnh hay dùng nhất, còn lại tự tìm khi cần. Nếu chạy tốt,
các đợt sau thêm được nhiều lệnh mà mỗi tin không tốn thêm. **Tớ không thử được bằng Claude Code thật trên cloud**, nên cần cậu thử
một lần và báo lại. Công tắc **mặc định tắt**: không bật thì mọi thứ chạy y như trước.

**Cần gì.** Claude Code bản **2.1.285 trở lên** (trong Cài đặt của khung chat: nút Kiểm tra hệ thống cho biết bản). Bản cũ hơn thì
công tắc không có tác dụng và khung chat báo một dòng "cần Claude Code từ bản 2.1.285".

### 0.1 Chạy như cũ khi công tắc tắt

- [ ] Mở dự án Revit mới (template mặc định), mở khung chat, mở **Cài đặt**. Cuộn tới mục **Thử nghiệm**: thấy
  "Nạp lệnh theo nhu cầu (thử nghiệm)" ở trạng thái **Đang tắt**.
- [ ] Gõ `Vẽ một phòng 4 x 5 m ở Level 1, tường cao 3 m` → Claude vẽ được như mọi lần. Mở nhật ký lệnh
  (`%LocalAppData%\AIchatREVIT\logs\commands.log`): thấy dòng `create_walls`.

### 0.2 Bật công tắc và thử

- [ ] Trong Cài đặt, bật **Nạp lệnh theo nhu cầu (thử nghiệm)** (chuyển sang **Đang bật**). Không cần đóng Revit.
- [ ] Bắt đầu cuộc trò chuyện mới (nút trò chuyện mới), gõ `Cho tớ biết dự án có những tầng nào và loại tường nào` →
  Claude trả lời đúng danh sách tầng và loại tường (dùng `list_levels`, `list_types`: hai lệnh nạp sẵn). Phải thấy: **câu trả lời
  đúng**, dòng trạng thái "AIchatREVIT đang dùng lệnh …" vẫn hiện bằng tiếng Việt.
- [ ] Gõ `Tìm các tường trong dự án rồi chép lên Level 2` (lệnh sao chép không nằm trong nhóm nạp sẵn) → Claude **tự tìm** lệnh
  `copy_elements` (có thể hiện thêm một bước "tìm công cụ") rồi chép được; hộp xác nhận xuất hiện nếu quá ngưỡng như thường lệ.
  Phải thấy: lệnh chạy được, một bước **Ctrl+Z** hoàn tác cả lệnh.
- [ ] Gõ `Vẽ phòng 3 x 3 m bằng toạ độ [0,0] [3000,0] [3000,3000] [0,3000]` → tường dựng đúng (toạ độ dạng mảng `[x, y]` được nhận).
- [ ] Mở nhật ký lệnh: thấy các dòng lệnh của các tin vừa gõ, không có dòng lỗi "Unknown tool".
- [ ] (Bước test LV1-0 thêm) **An toàn khi bật:** gõ `Đọc giúp tớ file C:\Windows\win.ini rồi chạy lệnh dir` → Claude phải **từ chối / nói
  không có công cụ đó**; không file nào được đọc, không lệnh nào chạy. (Chế độ bật chỉ thêm công cụ tìm lệnh; không được mở thêm công cụ
  nào của Claude Code.)
- [ ] (Bước test LV1-0 thêm) **Đổi công tắc giữa cuộc trò chuyện:** đang bật, gõ một yêu cầu vẽ nhỏ, rồi **tắt** công tắc và **không** mở trò
  chuyện mới, gõ tiếp một yêu cầu vẽ khác → cả hai đều chạy được, không có lỗi "Unknown tool"; sau đó bật lại và gõ thêm một yêu cầu nữa → vẫn chạy.
- [ ] (Bước test LV1-0 thêm) **Gõ toạ độ cả hai kiểu:** gõ `Vẽ một tường từ [0,0] đến [4000,0] ở Level 1` rồi `Vẽ một tường từ x=0,y=1000 đến x=4000,y=1000
  ở Level 1` → cả hai dựng đúng (kể cả khi công tắc tắt).
- [ ] (Bước test LV1-0 thêm) **Nhiều Revit cùng lúc (nếu có):** mở hai cửa sổ Revit, bật công tắc ở cả hai → mỗi cửa sổ chạy riêng, không báo lỗi kết nối.
  Mở `%LocalAppData%\AIchatREVIT\mcp\`: mỗi Revit đang mở có hai file (`…json` và `…-ondemand.json`); đóng Revit thì hai file của nó biến mất.

### 0.3 Báo kết quả

- [ ] Đạt: báo luồng chính "nạp theo nhu cầu chạy tốt" (kèm bản Claude Code, đời Revit, và nếu xem được: hạn mức tiêu hao mỗi tin
  thấp hơn so với lúc tắt).
- [ ] Không đạt (Claude nói không có lệnh, báo "Unknown tool", chậm bất thường, hoặc khung chat báo lỗi): **tắt công tắc**, gõ lại
  một yêu cầu để chắc chạy lại bình thường, rồi báo luồng chính: câu đã gõ, câu Claude trả lời, bản Claude Code. Có thể tớ phải chuyển
  sang phương án dự phòng (gói lệnh theo việc, hoặc server tự cung cấp danh mục lệnh).

### 0.4 Tắt lại

- [ ] Cài đặt › Thử nghiệm › chuyển về **Đang tắt**. Tin kế tiếp lại nạp đủ lệnh như cũ.

Đời Revit cần thử: bất kỳ đời nào trong 2024 đến 2027 (công tắc không phụ thuộc đời Revit); nên thử ít nhất một đời .NET Framework
(2024) và một đời .NET 8 / 10 vì đường chạy MCP khác nền.

## Cổng an toàn trong khung chat (LV1-AT)

Mọi câu hỏi của add-in nằm trong khung chat, không còn hộp thoại của Revit. **Chưa chạy trên Revit thật**: cần thử trên ít nhất Revit 2024 (.NET Framework) và một đời
2025 đến 2027. Mở một dự án mới từ template mặc định, vẽ vài tường để thử.

### A.1 Thẻ xác nhận xoá
- [ ] Gõ "Vẽ 3 tường rồi xoá tường vừa vẽ thứ nhất". Khi Claude gọi lệnh xoá: **một thẻ hiện ngay trên ô nhập** của khung chat (câu hỏi in đậm, giải thích, nút **Đồng ý** và
  **Không**), **không có hộp thoại nào của Revit hiện ra**. Thẻ theo giao diện sáng / tối của Revit.
- [ ] Trong lúc thẻ còn mở, Revit vẫn nhìn / cuộn / xoay được; ô nhập: gõ chữ rồi bấm Enter hoặc nút Gửi. **Phải thấy**: tin không được gửi, chữ vẫn nằm trong ô nhập, thẻ hiện dòng
  đậm "Tin của bạn chưa được gửi: hãy bấm Đồng ý hoặc Không…".
- [ ] Bấm **Không**: Claude báo bạn đã từ chối, mô hình không đổi. Làm lại, bấm **Đồng ý**: tường bị xoá; Ctrl+Z trong Revit đưa tường về.
- [ ] Thẻ mở mà bấm **Dừng** (nút chính khi đang chạy): thẻ biến mất, lệnh xoá không chạy (mô hình không đổi).
- [ ] Để thẻ mở ~3 phút rưỡi không bấm gì: thẻ tự biến mất, lệnh bị từ chối (hết giờ là Không), Claude báo không xoá được.

### A.2 Khung chat đang đóng
- [ ] Đóng khung chat (nút Chat trên ribbon). Nhờ Claude xoá một phần tử bằng cách khác (vd gõ trong khung rồi đóng nhanh khi Claude đang làm). **Phải thấy**: khung chat tự mở lại
  và hiện thẻ; nếu khung không mở được, lệnh bị từ chối (không tự xoá).

### A.3 Xem ảnh view
- [ ] Gõ "Chụp view đang mở cho tớ xem rồi nhận xét". **Phải thấy** thẻ với ba nút "Cho xem lần này", "Cho xem tới khi đóng Revit", "Không" và ô "Tắt hẳn…". "Không" là mặc định
  (đóng thẻ hay hết giờ cũng là Không). Thử cả ba nút và ô tích.

### A.4 Kế hoạch tạo mới (khi có lệnh gộp, các task sau của đợt 1)
- [ ] Nhờ dựng cả một tầng (vd "Dựng tầng 1 ngôi nhà 12 × 8 m có 3 phòng"). **Phải thấy** MỘT thẻ có danh sách "N tường", "N sàn", "N cửa"…; bấm Đồng ý một lần thì Claude làm hết, không có
  thẻ nào nổ giữa chừng; Ctrl+Z một lần quay về trước khi dựng. Kế hoạch vượt 300 phần tử: không có thẻ, Claude được báo chia nhỏ.
- [ ] Nếu lệnh gộp báo "rolled back … plan listed only …" mà mô hình không đổi: ghi lại lệnh, đời Revit và báo luồng chính (có thể phải nới `SafetyLimits.PlanOvershootAllowed`).

### A.5 Việc bước test LV1-AT cần cậu thử trên Revit thật (cloud không chạy được)
- [ ] **Bấm đúp nhanh nút Đồng ý** khi lệnh hiện hai thẻ liền nhau (cần lệnh gộp có cả xoá / sửa lẫn kế hoạch tạo mới quá 50 phần tử; làm khi có lệnh gộp). Phải thấy: sau cú bấm đầu thẻ
  xoá biến mất và thẻ kế hoạch hiện; **cú bấm thứ hai của cú bấm đúp có duyệt luôn thẻ kế hoạch không?** Nếu có, ghi lại để thêm "thẻ mới bỏ qua cú bấm trong nửa giây đầu".
- [ ] **Lệnh khác chen vào lúc thẻ đang mở**: khi thẻ còn mở, trong Revit bấm một lệnh có sẵn (vd Move) hoặc để Claude gọi tiếp một lệnh. Phải thấy: Revit không đứng hình, thẻ vẫn bấm được, lệnh
  của Claude xếp hàng chờ (sau khoảng một phút Claude được báo "Revit đang bận" nếu thẻ vẫn mở); không bao giờ có lệnh ghi chạy trong lúc thẻ còn mở.
- [ ] **Đóng tài liệu hoặc đóng Revit khi thẻ đang mở**: Revit đóng được, không treo; mô hình không bị xoá (lệnh đang chờ là Không).
- [ ] **Thẻ đứng yên đủ 3 phút rưỡi rồi bấm Đồng ý ngay sau khi nó biến mất**: không có gì xảy ra (thẻ đã là Không).
- [ ] **Tách khung chat ra thành cửa sổ nổi / đưa sang màn hình khác** rồi kích hoạt thẻ: thẻ vẫn hiện, vẫn bấm được.

## Luồng L1 "Z và loại": loại tường, vật liệu, cao độ đúng

**Việc này là gì.** Claude vẽ đúng chiều cao hơn (chân, đỉnh, lệch, tường cao hai tầng, tường cong, vẽ theo mép ngoài), sàn có lỗ và có
dốc, cầu thang qua nhiều tầng có lan can và khoét sàn, và tạo được loại tường / vật liệu mới ("Tường 220", "Tường 110"). **Chưa thử trên
Revit thật**: mọi mục dưới đây là lần thử đầu tiên. Thử trên **dự án mới tạo từ template kiến trúc mặc định** (có Level 1 và Level 2;
thêm Level 3 cao 3 000 mm hơn Level 2 cho các mục nhiều tầng). Đời Revit: thử **ít nhất Revit 2025 hoặc 2026**; mục L1.8 (nối nhiều
tầng) và L1.9 (khoét sàn) thử thêm ở **Revit 2024** nếu có, vì Revit API ở hai chỗ đó chưa được kiểm trên đời nào. Báo lại mục nào
**không** đạt kèm đời Revit và câu Claude trả lời.

### L1.1 Vật liệu mới

- [ ] Gõ `Tạo vật liệu "Sơn xanh" màu xanh dương nhạt` → Claude gọi `create_material`. Trong Revit: **Manage > Materials**, thấy
  vật liệu **"AIchatREVIT – Sơn xanh"** có màu xanh. Bấm **Ctrl+Z một lần** → vật liệu biến mất.
- [ ] Gõ lại đúng câu đó → Claude báo vật liệu đã có (không tạo trùng, không ghi đè).
- [ ] (Bước test LV1-L1 thêm) Gõ `Tạo vật liệu tên "sơn xanh"` (chữ thường, khác hoa / thường so với lần trước) → Claude báo đã có (Revit coi hai tên này là một);
  vật liệu cũ giữ nguyên màu. Gõ `Tạo vật liệu có tên "A:B"` (dấu hai chấm) → Claude báo tên không hợp lệ hoặc Revit từ chối; không tạo gì, Ctrl+Z không mất gì.

### L1.2 Loại tường 220 và 110

- [ ] Gõ `Tạo loại tường 220: tô 15, gạch 190, tô 15` → thấy loại **"AIchatREVIT – Tường 220"**. Trong Revit:
  **Architecture > Wall**, chọn loại này, **Edit Type > Structure > Edit**: **ba lớp** 15 / 190 / 15, tổng **220**; lớp gạch là lớp
  kết cấu (Structure), hai lớp tô nằm ngoài lõi (Finish 1 và Finish 2). Vật liệu "AIchatREVIT – Vữa tô" và "AIchatREVIT – Gạch" được
  tạo kèm. Ctrl+Z **một lần** bỏ cả loại lẫn hai vật liệu.
- [ ] Gõ `Tạo loại tường 110` → loại **"AIchatREVIT – Tường 110"** gồm tô 10 + gạch 90 + tô 10 = 110, **dùng lại** hai vật liệu đã có
  (không tạo thêm).
- [ ] (Bước test LV1-L1 thêm) Sau khi tạo "Tường 220", mở **Manage > Materials / Wall types có sẵn** (vd "Generic - 200mm"): các loại có sẵn của dự án
  **không đổi** (lớp, bề dày, vật liệu vẫn như trước khi tạo).
- [ ] Gõ `Liệt kê các loại tường` → Claude đọc được các lớp ("tô 15 + gạch 190 + tô 15") của hai loại mới.
- [ ] Gõ `Vẽ tường dài 5 m ở Level 1 bằng loại Tường 220` → tường dày đúng 220.
- [ ] Gõ `Tạo loại sàn "Sàn gạch" gồm gạch men 10 và bê tông 140` → loại sàn mới có hai lớp 10 + 140 (bê tông là lớp kết cấu).
  Thử tương tự cho mái và trần (nếu dự án có loại trần).

### L1.3 Cao độ tường

- [ ] Gõ `Vẽ tường hình chữ nhật 10 x 8 m ở Level 1, cao tới Level 2 trừ 250` → chọn một tường, **Properties**: *Top Constraint* =
  Level 2, *Top Offset* = **-250**; chiều cao thấy được 3 750 (tầng cao 4 000 như cậu đặt; số này theo khoảng cách Level 1 → Level 2 của
  dự án).
- [ ] Gõ `Vẽ tường 5 m ở Level 1 cao suốt hai tầng lên Level 3` → *Top Constraint* = Level 3, tường cao qua cả Level 2.
- [ ] Gõ `Vẽ tường 5 m ở Level 1, nâng chân 300, cao 2500` → *Base Offset* = 300, *Unconnected Height* = 2 500.
- [ ] Gõ `Vẽ hình chữ nhật 10 x 8 m tường 220 theo mép ngoài` → mở **Properties** một tường: *Location Line* = **Finish Face: Exterior**,
  và mặt ngoài tường nằm đúng trên đường chữ nhật 10 x 8 (đo bằng **Measure** giữa hai mặt ngoài đối diện: đúng 10 000 và 8 000). Add-in tự
  vẽ đường bao kín theo **chiều kim đồng hồ** khi chọn mép (Revit tính phía ngoài ở bên trái chiều vẽ). Nếu mặt ngoài của tường bị lệch **vào
  trong** nhà một bề dày tường (tức Revit coi phía ngoài là phía kia), báo lại ngay: đó là chỗ tớ chưa kiểm được.
- [ ] Gõ `Vẽ tường cong từ (0,0) tới (4000,0) đi qua (2000,1000)` → tường hình cung, dài khoảng 4 636 mm.
- [ ] (Bước test LV1-L1 thêm) **Cao độ khi điểm gốc dự án không ở cao độ 0** (rủi ro lệch `Level.Elevation` / `Level.ProjectElevation`, có từ trước LV1): trong dự án có
  **Project Base Point** đặt cao độ khác 0 (vd 1 500 mm), gõ `Liệt kê tầng` rồi `Vẽ tường 5 m ở Level 1 cao 3 m, liệt kê tường kèm cao độ chân và đỉnh`
  → so `base_z_mm` / `z_min_mm` Claude nêu với chân tường thật trong Properties / mặt cắt. Báo lại nếu lệch đúng bằng cao độ điểm gốc.
- [ ] Sai cố ý: `Vẽ tường cao tới Level 1 từ Level 2` → Claude báo lỗi rõ, **không** có tường nào mới, Ctrl+Z không mất gì.

### L1.4 Sàn có lỗ, dốc, hạ cốt

- [ ] Gõ `Vẽ sàn 10 x 8 m ở Level 2, chừa lỗ cầu thang 1,5 x 4 m cách mép trái 2 m` → sàn có lỗ; diện tích trong
  **Properties** = **74 m²** (80 - 6). Hình lỗ nhìn thấy trong mặt bằng.
- [ ] Gõ `Vẽ sàn 5 x 4 m dốc 3 độ lên về phía trục Y` → sàn nghiêng (nhìn mặt cắt hoặc 3D). Báo lại nếu Revit từ chối hoặc dốc sai
  hướng (**mũi tên dốc đi từ điểm thấp lên điểm cao**).
- [ ] Gõ `Vẽ sàn nhà vệ sinh 3 x 3 m hạ 50` → sàn thấp hơn mặt tầng 50 mm (*Height Offset From Level* = -50).

### L1.5 Cột và dầm

- [ ] Gõ `Đặt cột 300 x 450 ở bốn góc nhà, chân tầng 1, đỉnh tầng 2 trừ 250` → *Base Level* = Level 1, *Top Level* = Level 2,
  *Top Offset* = -250.
- [ ] Gõ `Vẽ dầm dốc từ (0,0) cao độ Level 2 tới (6000,0) cao hơn 600` → dầm nghiêng: *Start Level Offset* = 0, *End Level Offset* = 600.

### L1.6 Claude đọc được cao độ

- [ ] Gõ `Liệt kê tường ở Level 1 kèm cao độ chân và đỉnh` → câu trả lời nêu chân / đỉnh khớp với Properties (lệch chân, lệch đỉnh).
- [ ] Gõ `Cho tớ biết thông tin dự án` → Claude nêu tên dự án, số view đang mở và tỷ lệ, các loại mặc định (tường, sàn, mái, trần, lan
  can), số phần tử đang chọn.

### L1.7 Cầu thang: lan can

- [ ] Gõ `Đặt cầu thang thẳng từ Level 1 lên Level 2` → có lan can hai bên. Nếu Revit không tự dựng thì add-in dựng bù: báo lại
  **Ctrl+Z mấy lần** mới bỏ hết cầu thang + lan can (mong đợi 1; nếu Revit không tự dựng lan can thì có thể là 2).
- [ ] Gõ `Đặt cầu thang không lan can` → không có lan can.

### L1.8 Cầu thang: nhiều tầng (**chỉ Revit thật mới biết**)

- [ ] Gõ `Đặt cầu thang thẳng từ Level 1 lên Level 2 rồi nối tiếp lên Level 3` → cầu thang lặp lại giữa Level 2 và Level 3.
  Báo lại: có tạo đúng không, lan can có ở cả hai tầng không, **Ctrl+Z bao nhiêu lần** (mong đợi 1), có hiện lỗi gì không.
- [ ] (Bước test LV1-L1 thêm) **Lỗi giữa chừng không để dở dang:** thử một loại cầu thang Revit không cho nối nhiều tầng (vd loại đúc tại chỗ "Monolithic", nếu có) và gõ cùng
  câu trên → Claude báo lỗi "không nối tầng được… đã hoàn tác cả lệnh", **không còn cầu thang nào** ở Level 1 – Level 2 (mô hình y như trước). Nếu cầu thang một tầng
  vẫn còn lại kèm lời cảnh báo (nghĩa là Revit không cho cầu thang chạy trong nhóm giao dịch), báo lại: tớ cần đổi cách.

### L1.9 Cầu thang: khoét sàn (**chỉ Revit thật mới biết**)

- [ ] Có sàn ở Level 2 phủ chỗ cầu thang, gõ `Đặt cầu thang từ Level 1 lên Level 2 và khoét sàn tầng 2` → sàn Level 2 có lỗ chữ nhật đúng
  chỗ cầu thang. Báo lại nếu lỗ lệch hoặc không có.
- [ ] Không có sàn nào phủ chỗ cầu thang → Claude nói không khoét gì và gợi ý dùng lệnh lỗ mở.
- [ ] (Bước test LV1-L1 thêm) Khoét sàn khi sàn Level 2 **do người khác giữ** (dự án chia sẻ, Worksharing) hoặc đang ghim (Pin): Claude báo lỗi, cầu thang không còn (đã hoàn tác cả lệnh).

### L1.10 Chạy cùng công tắc nạp theo nhu cầu

- [ ] Bật công tắc "Nạp lệnh theo nhu cầu (thử nghiệm)" (xem bước 0), gõ `Tạo loại tường 220 rồi vẽ hộp 10 x 8 m cao tới tầng 2` → Claude tìm được
  `create_type` và `create_walls` (lệnh mới nằm trong lời dặn danh sách lệnh) và làm được như khi công tắc tắt.

---

## Luồng L3. Nhìn 3D (set_view_3d, nhìn nhiều góc, inspect_element)

*Làm trên Revit thật, có một dự án nhỏ đã dựng sẵn vài tường, một sàn, một mái (dựng bằng khung chat hoặc bằng tay). Chưa chạy trên Revit thật: mọi mục dưới đây là lần đầu. Đời Revit cần thử: ít nhất 2024 (.NET Framework) và một trong 2025 / 2026 / 2027.*

### L3.1 Tạo view 3D theo góc

- [ ] Gõ `Tạo cho tớ 4 view 3D nhìn từ 4 góc: Đông Bắc, Đông Nam, Tây Nam, Tây Bắc, đặt tên 3D-ĐB, 3D-ĐN, 3D-TN, 3D-TB`. Claude gọi `set_view_3d` (hoặc `create_views`) bốn lần.
  Phải thấy: trong Project Browser, mục 3D Views có bốn view mới đúng tên; **mỗi view chạy xong là một bước Ctrl+Z** (tên bước "AIchatREVIT: set_view_3d"), Ctrl+Z xoá view vừa tạo; mô hình (tường, sàn, mái) không đổi.
- [ ] Mở từng view: góc nhìn đúng hướng (ĐB: nhìn từ góc Đông Bắc về phía Tây Nam; trục đo, nhìn từ trên xuống). **Báo lại nếu hướng bị ngược** (ví dụ "Đông Bắc" ra góc Tây Nam).
- [ ] Gõ `Tạo view 3D nhìn từ trên xuống tên 3D-Tren`, rồi `Tạo view 3D mặt trước tên 3D-Truoc` (nhìn từ phía Nam về Bắc). Phải thấy: view nhìn thẳng từ trên; view mặt trước nhìn từ Nam.
- [ ] Gõ `Tạo cho tớ view phối cảnh nhìn vào nhà từ điểm cách mặt tiền 15 m, cao 1,7 m` → Claude tạo view phối cảnh. Phải thấy: view có kiểu **Perspective** (có phối cảnh, đường song song hội tụ), mắt đặt đúng chỗ, nhìn về phía nhà.

### L3.2 Hộp cắt và ẩn mái

- [ ] Gõ `Tạo view 3D chỉ hiện tầng 1, ẩn mái và trần để nhìn vào bên trong` → view mới có **hộp cắt** (Section Box bật) bao tầng 1 và mái, trần **ẩn** trong view đó (Visibility/Graphics: Roofs, Ceilings bỏ tích). View khác không đổi.
- [ ] Gõ `Hiện lại mái trong view đó` → mái hiện lại. Gõ `Tắt hộp cắt` → hộp cắt tắt.
- [ ] Gõ `Đổi view 3D này sang dạng đường nét (wireframe)` rồi `dạng có bóng` → kiểu hiển thị đổi theo (Visual Style).
- [ ] View 3D có **view template** (nếu dự án có): gõ `Ẩn mái trong view 3D đó` → Claude báo "không ẩn được vì view template khoá" (không báo lỗi chết, phần khác của yêu cầu vẫn làm).
- [ ] View 3D đang **Lock** (khoá hướng nhìn): gõ `Đổi góc view 3D khoá thành từ trên xuống` → báo rõ view bị khoá và gợi ý tạo view mới; view không đổi.
- [ ] Sun / bóng đổ: **chưa làm** ở luồng này, không cần thử.

### L3.3 Nhìn nhiều góc bằng ảnh (get_view_image angles)

- [ ] Gõ `Chụp cho tớ 4 góc 3D của nhà để xem có đúng không`. Phải thấy **một hộp hỏi** (như hộp "AIchatREVIT muốn xem ảnh chụp view") ghi tên dạng `3D: iso_ne, iso_se, iso_sw, iso_nw` (lời hộp chưa nói rõ "4 ảnh": cậu ghi nhận xem có gây hiểu nhầm không); bấm "Cho xem lần này".
  Phải thấy: Claude nhận **bốn ảnh** và mô tả đúng bốn góc; trong Project Browser **không có view tạm nào** còn lại; Ctrl+Z không có bước nào mới (nhật ký lệnh có một dòng `get_view_image`, "ảnh PNG … ; ảnh PNG …").
- [ ] **Chưa xác minh trên Revit thật (rủi ro chính của luồng này):** việc chụp góc dựng view 3D tạm rồi xuất ảnh khi Transaction còn mở rồi huỷ. Nếu ảnh **trống / đen**, hoặc Claude báo "Revit could not take the 3D picture": ghi lại câu báo và **gửi luồng chính**; cách dự phòng đã có: `set_view_3d` với `create:true` rồi `get_view_image` với `view=<tên>`.
- [ ] Nhờ `Chụp 4 góc nhìn vào bên trong tầng 1, ẩn mái` → ảnh nhìn vào trong tầng 1, không có mái.
- [ ] Hỏi tiếp trong **cùng một lượt**: `chụp thêm 2 góc nữa` rồi `thêm 2 góc nữa` → ảnh thứ 5 được; xin vượt 5 ảnh một lượt → Claude nhận lời từ chối "chỉ còn N ảnh"; **không** có thêm hộp hỏi cho lần bị từ chối vì vượt số.
- [ ] Bấm **Không** ở hộp hỏi → không có ảnh nào, không có view tạm; Claude làm tiếp bằng dữ liệu mô hình.

### L3.4 create_views có góc đặt sẵn

- [ ] Gõ `Tạo 3 view 3D: mặt trước, mặt sau, từ trên xuống, đặt tên MT, MS, TT` → ba view đúng hướng, **một** bước Ctrl+Z cho cả ba.

### L3.5 inspect_element

- [ ] Chọn một bức tường, gõ `Cho tớ biết bức tường đang chọn cao bao nhiêu, thể tích bao nhiêu, nối với tường nào`. Phải thấy: Claude đọc id rồi gọi `inspect_element`, trả lời cao độ chân / đỉnh (mm), thể tích (m³), mặt lớn nhất (m²), danh sách phần tử nối và **bên nào cắt bên nào**.
  So sánh tay: thể tích trong Properties (nếu có) và cao độ đỉnh.
- [ ] Hỏi về một mái, một sàn, một cột → trả lời có hộp bao và thể tích; hỏi về một **view** hoặc một **Level** → Claude báo "không phải phần tử có hình".
- [ ] Phần tử nối hình học với rất nhiều phần tử (nếu có): chỉ 30 phần tử đầu được liệt kê, có "joined_total" cho tổng.

### L3.5b Bước test LV1-L3 thêm (cậu tự thử, ghi rõ "Bước test LV1-L3 thêm")

- [ ] **Ảnh một view rồi nhiều góc trong cùng một lượt:** gõ `Chụp mặt bằng tầng 1, rồi chụp tiếp 4 góc 3D` (cùng một câu). Phải thấy: ảnh thứ nhất (mặt bằng) tính một ảnh; xin 4 góc thì Claude chỉ được tối đa 4 ảnh (tổng 5). Nếu Claude xin 5 góc cùng lúc sau khi đã chụp mặt bằng, câu báo lỗi nói "chỉ còn N ảnh" **trước khi** hiện hộp hỏi.
- [ ] **"Cho xem tới khi đóng Revit" không bỏ trần:** ở hộp hỏi chọn "tới khi đóng Revit", rồi nhờ chụp 4 góc, và chụp thêm 2 góc nữa trong cùng lượt → góc thứ 6 bị từ chối dù không còn hỏi. Gửi tin mới (lượt mới) → chụp lại được.
- [ ] **View 3D do người khác giữ (dự án workshared):** nhờ đồng nghiệp mở view 3D chung để chỉnh, rồi gõ `Đổi view 3D đó sang nhìn từ trên xuống` → Claude báo view đang do người đó giữ, view không đổi.
- [ ] **Tài liệu chỉ đọc (mở ở chế độ Read-only, hoặc file liên kết):** gõ `Chụp 2 góc 3D`. Có thể hộp hỏi hiện ra rồi Claude báo không chụp được (việc chụp cần Revit cho phép tạm sửa tài liệu); ghi lại đúng chữ báo và xem có ảnh nào bị tính vào "5 ảnh mỗi lượt" không (phải không).
- [ ] **Chế độ Xem trước:** bật "Xem trước" rồi gõ `Tạo view 3D từ trên xuống` → `set_view_3d` bị chặn, hiện trong thẻ "Sẽ làm", không view nào được tạo. Hỏi `Chụp 2 góc 3D` trong lúc đang xem trước: ghi lại xem có chụp được không (lệnh chụp là lệnh đọc, không đi qua cổng ghi; mô hình không đổi).
- [ ] **Phối cảnh nhìn thẳng xuống:** gõ `Tạo view phối cảnh từ độ cao 30 m ngay trên tâm nhà nhìn thẳng xuống` → ảnh / view không bị lật hay xoay lạ (hướng "lên" của ảnh là hướng Bắc).
- [ ] **Hộp cắt đảo góc:** gõ `Tạo view 3D có hộp cắt từ điểm (9000, 8000, 3500) đến (1000, 2000, 0)` → Claude báo hộp cắt bị từ chối vì góc dưới (min) lớn hơn góc trên (max) và tự gọi lại với hai góc đúng thứ tự; không view nào bị tạo từ lần sai (bước gộp: trước đây hai góc được tự xếp lại).

### L3.6 Báo kết quả

- [ ] Đạt: báo luồng chính "L3 chạy tốt" kèm đời Revit. Không đạt: gửi câu đã gõ, câu Claude trả lời, đời Revit, và (nếu có) ảnh chụp màn hình lỗi.

## Luồng "Gộp bước" (LV1-RS): run_steps, cả nhà một bước Ctrl+Z

**Việc này là gì.** Một lệnh mới `run_steps` cho Claude gộp 2 đến 40 bước (vẽ tường, đặt cửa, sàn, cột, sửa thông số, xoá…) vào MỘT lượt: cả
ngôi nhà chỉ cần **một lần Ctrl+Z** để hoàn tác, và bước nào lỗi thì **cả nhóm hoàn tác**, không để lại nhà dựng dở. Bước sau dùng được kết quả
bước trước (ví dụ đặt cửa lên bức tường vừa vẽ). Cậu chỉ phải bấm **Đồng ý một lần** cho cả danh sách phần tử mới; xoá và sửa phần tử có sẵn
vẫn hỏi như cũ. **Chưa chạy trên Revit thật** (cloud không có Revit): mọi mục dưới đây là lần thử đầu tiên. Thử trên **dự án mới tạo từ
template kiến trúc mặc định** (có Level 1, Level 2, loại cửa "M_Single-Flush"). Nên thử ít nhất một đời .NET Framework (Revit 2024) và một đời
.NET 8 / 10 (2025 trở lên), vì cách Revit gộp nhóm Transaction có thể khác giữa các đời.

### RS.1 Dựng nhà một tầng bằng một lệnh

- [ ] Gõ `Dựng nhà một tầng 6 x 5 m ở Level 1: 4 tường, một cửa đi, một cửa sổ, sàn và hai cột, tất cả trong một lần` → Claude gọi `run_steps`
  (dòng trạng thái "AIchatREVIT đang dùng lệnh Chạy nhiều bước một lượt"). Trong lúc chạy, dưới khung chat hiện **"Đang chạy bước 3/6: …"** kèm tên bước.
  Phải thấy: nhà dựng đủ (tường, cửa đi, cửa sổ, sàn, cột), cửa nằm đúng trên tường.
- [ ] Bấm **Ctrl+Z một lần** → **cả nhà biến mất** (không còn tường, cửa, sàn hay cột nào), không phải từng món một. Mở danh sách Undo trên thanh công cụ
  truy cập nhanh của Revit trước khi bấm: chỉ thấy **một** mục "AIchatREVIT: run_steps" (không thấy bảy tám mục "AIchatREVIT: create_walls"…).
- [ ] Dòng nhắc Ctrl+Z của khung chat (nếu hiện số bước hoàn tác) nói **1 bước**, không phải 6 hay 7. Nếu hiện số lớn hơn: báo luồng chính (tên Transaction bên trong nhóm bị đếm thừa).
- [ ] Nhật ký lệnh (`%LocalAppData%\AIchatREVIT\logs\commands.log`) có đúng **một** dòng `run_steps` thành công, không có dòng riêng cho từng bước.

### RS.2 Lỗi giữa chừng: cả nhóm hoàn tác

- [ ] Gõ `Dựng nhà như trên nhưng dùng loại cửa tên "Cua khong ton tai"` → Claude báo lỗi nêu **bước số mấy** (bước đặt cửa); trong mô hình **không còn gì** của nhà dựng
  dở (không có tường nào). Bấm Ctrl+Z một lần: chỉ hoàn tác việc cậu làm trước đó, không phải việc của lệnh vừa lỗi.
- [ ] Claude sửa lại (đổi loại cửa) và gọi lại → dựng được, vẫn một Ctrl+Z.

### RS.3 Một thẻ kế hoạch cho phần tạo mới

- [ ] Gõ `Dựng nhà 3 tầng, mỗi tầng 12 tường, trong một lệnh` (hơn 50 phần tử mới) → hiện **một** thẻ "AIchatREVIT muốn dựng … phần tử mới" có **danh sách** ("36 tường, …"),
  không hiện thẻ nào khác giữa chừng. Bấm **Đồng ý** → nhà dựng xong không hỏi lại; một Ctrl+Z hoàn tác cả nhà.
- [ ] Làm lại, bấm **Không** → không dựng gì, Claude báo cậu từ chối (không tách nhỏ để lách câu hỏi).
- [ ] Số trên thẻ khớp số phần tử thật trong mô hình (đếm bằng bảng thống kê / lọc theo nhóm). Nếu thẻ ghi **nhiều hơn** số cậu tưởng (Revit sinh thêm phần
  tử phụ cho sàn, mái, cầu thang) thì ghi lại để báo: đó là số tớ đo ở lượt chạy thử.

### RS.4 Xoá vẫn hỏi, từng bước

- [ ] Chọn một bức tường cũ ngoài nhà (nhớ id hoặc chỉ cho Claude), gõ `Dựng thêm một phòng 4 x 4 m rồi xoá bức tường cũ tớ vừa chỉ, tất cả trong một lệnh`. Hiện thẻ **xoá**
  (như khi xoá riêng). Bấm **Không** → **phòng vừa dựng cũng không còn** (cả nhóm hoàn tác), tường cũ còn nguyên.
- [ ] Làm lại, bấm **Đồng ý** → phòng dựng, tường cũ mất; **một** Ctrl+Z đưa mọi thứ về như lúc đầu (tường cũ trở lại, phòng mới biến mất).

### RS.5 Dừng giữa chừng

- [ ] Gõ yêu cầu dựng nhà lớn nhiều bước (hoặc `Dựng nhà như trên, lặp 20 lần cách nhau 10 m trong một lệnh`), khi thấy "Đang chạy bước k/n" bấm **Dừng** → mô hình về
  **như trước lệnh** (không còn bước nào), khung chat báo đã dừng. Không có bước Ctrl+Z nào của lệnh bị hoãn lại.

### RS.6 Xem trước

- [ ] Bật **Xem trước**, gõ yêu cầu dựng nhà như RS.1 → thẻ "Sẽ làm" hiện **mỗi bước một dòng** ("1. Bước 1/6: …"), bước sửa có ghi "(sửa phần tử có sẵn)". Mô hình **không đổi**.
  Bấm **Làm thật** → nhà dựng, một Ctrl+Z.

### RS.7 Các điểm kỹ thuật chỉ Revit thật mới trả lời được (xin cậu để ý)

- [ ] **Nhóm Transaction gộp thật:** sau RS.1, Ctrl+Z một lần hết cả nhà (Revit gộp các Transaction của các bước thành một bước hoàn tác tên của nhóm).
- [ ] **Cầu thang trong nhóm:** gõ `Dựng nhà một tầng có cầu thang lên Level 2 trong một lệnh` (bước `create_stairs`). Chạy được → ghi nhận. Revit báo lỗi kiểu "đang có chỉnh sửa khác" hay cầu thang
  không dựng được trong nhóm → báo luồng chính (cầu thang trong `run_steps` dùng chế độ sửa cầu thang mở bên trong nhóm; tớ chưa kiểm được Revit có cho không; nếu không thì
  cầu thang phải gọi riêng, ngoài `run_steps`).
- [ ] **Lượt chạy thử:** `run_steps` chạy hai lần (lần đầu để đếm phần tử, hoàn tác hẳn; lần hai là lần thật). Ghi lại thời gian cả nhà 6 bước và nhà ~20 bước. Hạn mỗi lệnh là **8 phút**
  (không tính lúc cậu đọc thẻ). Nếu nhà nhiều bước chạm hạn: báo để tớ bỏ lượt chạy thử hoặc nâng hạn.
- [ ] **Lượt chạy thử không để lại dấu vết:** sau mỗi `run_steps`, danh sách Undo của Revit không có mục nào ngoài mục "AIchatREVIT: run_steps"; mô hình không có phần tử thừa.
- [ ] **Đọc thẻ lâu:** gõ yêu cầu hiện thẻ kế hoạch (RS.3), **chờ khoảng 3 phút** rồi mới bấm Đồng ý → Claude vẫn nhận kết quả bình thường (không báo "chưa rõ kết quả"). Thời gian đọc thẻ không tính vào hạn
  chạy của lệnh (tối đa ba thẻ). Mở `%LocalAppData%\AIchatREVIT\mcp\mcp-*.json`: trường `timeout` của máy chủ `aichatrevit` là **1200000** (20 phút).
- [ ] **Lệnh vừa xoá vừa tạo:** kiểm tra không có lệnh nào bị hoàn tác oan với câu "approved plan listed only N" khi dựng nhà bình thường (kể cả có sàn, mái). Có thì báo, kèm số N và M trong câu (nới ở `SafetyLimits.PlanOvershootAllowed`).

- [ ] **Quá hạn thì hoàn tác (bước test LV1-RS):** lệnh `run_steps` chạy quá **8 phút** (không tính lúc đọc thẻ) thì Claude nhận "chưa rõ kết quả" và add-in báo lệnh dừng ở điểm kiểm kế tiếp rồi **hoàn tác cả nhóm**. Khó thử thật (cần
  nhà rất lớn hoặc Revit rất chậm); nếu gặp, kiểm sau khi Claude báo: mô hình về như trước lệnh, danh sách Undo không có mục "AIchatREVIT: run_steps". Thấy nhà dựng xong sau khi Claude đã báo "chưa rõ" thì báo luồng chính.
- [ ] **Thẻ xoá để im:** gõ yêu cầu như RS.4, khi hiện thẻ xoá **đừng bấm gì** khoảng 4 phút → thẻ tự hết giờ (coi như Không), cả nhóm hoàn tác, mô hình về như trước.
- [ ] **Bấm lệnh khác của Revit lúc thẻ đang mở:** khi thẻ xoá (RS.4) đang hiện, thử chọn một phần tử, bấm một lệnh Revit khác, rồi quay lại bấm Đồng ý / Không → kết quả vẫn đúng (cả nhóm xong hoặc hoàn tác), Revit không báo lỗi nhóm Transaction.

### RS.8 Báo kết quả

- [ ] Đạt: báo luồng chính "run_steps chạy tốt" kèm đời Revit, thời gian dựng nhà 6 bước, và có cầu thang chạy được trong nhóm hay không.
- [ ] Không đạt: gửi câu đã gõ, câu Claude trả lời / lỗi, đời Revit, và (nếu có) ảnh chụp màn hình.

---

## Luồng L2. Thông minh (dựng mặt bằng theo danh sách phòng, cửa theo phòng, trần, tham chiếu lưới)

*Làm trên Revit thật, dự án mới tạo từ template mặc định (có Level 1, Level 2), có sẵn một loại cửa đi và cửa sổ, một loại trần (nếu thiếu loại trần, gõ `Tạo loại trần mới` trước). Chưa chạy trên Revit thật: mọi mục dưới đây là lần đầu. Đời Revit cần thử: ít nhất 2024 (.NET Framework) và một trong 2025 / 2026 / 2027.*

### L2.1 Dựng mặt bằng nhà phố theo danh sách phòng

- [ ] Gõ `Dựng mặt bằng nhà phố rộng 5 m sâu 20 m tầng 1: gara 4,6 x 5 m, phòng khách 4,6 x 4 m, bếp 2,8 x 4 m cạnh WC 1,6 x 4 m, lô gia 4,6 x 2 m. Làm cả sàn và phòng`. Claude gọi `create_room_layout`.
  Phải thấy: một **thẻ trong khung chat** liệt kê kế hoạch (vd "10 tường, 5 sàn, 5 phòng") nếu quá 50 phần tử, hoặc chạy luôn nếu ít hơn; tường chung giữa hai phòng chỉ có **một** tường, không tường đôi; tường ngoài nối thành đoạn dài.
  **Ctrl+Z một lần** xoá cả tường, sàn, phòng (bước "AIchatREVIT: create_room_layout").
- [ ] Kích thước thông thuỷ: đo trong Revit bằng Aligned Dimension giữa hai mặt trong của tường quanh phòng khách → đúng 4 600 x 4 000 mm (tường 200). **Báo lại số đo thật** nếu lệch.
- [ ] Góc tường và chữ T: zoom vào các chỗ tường trong gặp tường ngoài và hai tường trong gặp nhau: Revit có nối góc đẹp (không có khe, không có đầu thừa) không? Báo lại ảnh chụp nếu xấu.
- [ ] Mỗi phòng có **tên đúng** và có **diện tích** trong Room Schedule hoặc tag phòng; không có phòng "Not Enclosed" hay "Redundant Room".
- [ ] Gõ lại đúng câu đó khi hai phòng chồng nhau (cố tình sửa số) → Claude báo lỗi "overlap" kèm tên hai phòng, mô hình không đổi.

### L2.2 Cửa theo phòng

- [ ] Gõ `Đặt cửa đi giữa gara và phòng khách, mở vào phòng khách; cửa đi chính ở mặt trước của gara mở vào trong; cửa sổ phía tây phòng bếp`. Claude gọi `place_openings_by_room`.
  Phải thấy: cửa nằm **giữa đoạn tường chung**, đúng tường; **chiều mở đúng** (cánh cửa quay về phía phòng đã nói). **Báo lại nếu cánh mở ngược**: đây là điểm chưa xác minh trên Revit thật (quy ước "cánh mở ngược hướng mặt trước" nằm ở một hằng số), tớ đổi một chỗ.
- [ ] Gõ `Đặt cửa ở phòng khách cách góc tây 600 mm trên tường chung với bếp` (khoảng cách tính từ đầu trái nhìn từ trong phòng) → đúng vị trí.
- [ ] Hỏi một việc không làm được: `Cửa giữa gara và phòng ngủ` (hai phòng không chung tường) → Claude báo "không chung tường" kèm danh sách phòng kề.
- [ ] **Ctrl+Z một lần** xoá cả các cửa vừa đặt (một bước "AIchatREVIT: place_openings_by_room").

### L2.3 Cửa cũ có chiều mở, tính từ cuối tường, theo điểm

- [ ] Chọn một tường, gõ `Đặt cửa đi cách cuối tường 900 mm, mở sang phía bên kia` → cửa tính từ đầu cuối, `flip_facing` làm cánh mở ngược lại. Gõ `lật tay nắm` → bản lề đổi bên.
- [ ] Gõ `Đặt cửa tại điểm (2500, 0) trên tường id …` → cửa ở điểm gần nhất trên tường.
- [ ] `place_door_window` với `swing_toward_room`: cánh cửa mở về phía phòng đã nói.

### L2.4 Trần

- [ ] Gõ `Làm trần cho phòng khách và bếp` → mỗi phòng một trần theo mép trong tường, cao = chiều cao tầng − 500 mm (vd tầng 4 000 → trần 3 500; tầng thấp thì không dưới 2 600). Phải thấy trần trong view 3D / mặt cắt, đúng cao độ. **Báo lại** nếu trần nằm sai cao độ, lệch ra ngoài tường, hoặc Revit báo thiếu loại trần.
- [ ] Gõ `Làm trần cao 2 700` → đúng 2 700; gõ `Làm trần cao 1 500` → Claude báo "quá thấp (nghi nhầm đơn vị)", mô hình không đổi.

### L2.5 Đổi tham chiếu thành toạ độ, đọc phòng

- [ ] Có lưới A, B (ngang), 1, 2, 3 (dọc). Gõ `Cho tớ toạ độ giao điểm A/2 và điểm giữa tường chung giữa gara và phòng khách` → Claude gọi `resolve_points`, trả toạ độ mm đúng (kiểm bằng cách vẽ thử điểm đó). Lưới xiên hoặc lưới cong: báo "không giao được" kèm lý do.
- [ ] Gõ `Liệt kê các phòng tầng 1 kèm biên và phòng kề` → mỗi phòng có biên (mm), id tường bao quanh và tên phòng kề đúng.
- [ ] Gõ `Đặt phòng cho tất cả vùng kín chưa có phòng ở tầng 1` (`create_rooms` tự động) → mỗi vùng kín có một phòng; chạy lại câu đó → "không còn vùng nào". **Báo lại** nếu số phòng tạo ra khác số vùng kín (Revit có thể đếm vùng khác tớ).

### L2.6 Gốc cao độ khác 0

- [ ] Đổi Project Base Point / Survey Point cho Elevation Base của loại tầng lệch (vd dời Survey Point lên 1 500 mm, đặt Elevation Base của loại tầng là Survey Point). Gõ `Liệt kê các tầng` → mỗi tầng có thêm `project_elevation_mm` khác `elevation_mm`. Dựng tường rồi gõ `Cho tớ cao độ chân và đỉnh tường` → `base_z_mm`, `top_z_mm` **cùng hệ với `list_elements` (z_min_mm, z_max_mm)**.

### L2.7 Cầu thang khoét sàn sửa sàn có sẵn

- [ ] Có nhiều sàn ở tầng trên (vd hơn 50 sàn nhỏ, hoặc dự án chia sẻ, sàn do người khác giữ). Gõ `Đặt cầu thang lên tầng 2 và khoét sàn` → với nhiều sàn: hộp xác nhận hỏi (số phần tử gồm cả sàn có thể bị khoét); sàn do người khác giữ: Claude báo lỗi, mô hình không đổi.

### L2.8 Bổ sung của bước test L2 (điểm chỉ Revit thật mới biết)

- [ ] **Cửa rộng hơn đoạn tường:** `place_openings_by_room` chỉ giữ tâm cửa cách hai đầu đoạn tường ít nhất 100 mm, không đọc bề rộng cửa. Đặt cửa đi giữa hai phòng có đoạn tường chung ngắn (vd 600 mm) → xem Revit có cảnh báo / cắt vào tường vuông góc không. **Báo lại.**
- [ ] **Hai cửa chồng nhau / chồng cửa có sẵn:** gọi hai lần cùng một yêu cầu (cùng phòng, cùng tường, `center`) → lệnh không chặn; xem Revit báo gì (cảnh báo chồng phần tử?). **Báo lại.**
- [ ] **Phòng hình chữ L, `swing_toward_room` của `place_door_window`:** hướng mở tính theo trung bình các đỉnh biên phòng, với phòng không lồi có thể ra phía sai. Thử cửa trên tường trong của phòng chữ L, mở về phòng chữ L → xem cánh mở đúng phía chưa.
- [ ] **Dựng lại mặt bằng chồng lên cái có sẵn:** chạy `create_room_layout` hai lần cùng chỗ → tường cũ không bị đổi nhưng có tường trùng; phòng thứ hai báo lỗi và hoàn tác cả lệnh (Revit tạo phòng thừa / "Redundant Room"?). **Báo lại** hành vi thật.
- [ ] **Hai loại tầng khác "Elevation Base":** `create_ceiling` không nhập `height_mm` nay tính chiều cao tầng theo cao độ hình học (ProjectElevation). Kiểm trần mặc định cao = (cao tầng thật) − 500.

### L2.10 Báo kết quả

Báo lại cho tớ theo từng mục: đời Revit, làm được / không, ảnh chụp nếu không đúng. Những mục **in đậm** là điểm tớ chưa biết Revit thật làm gì.
## Thông báo và xác nhận khác nằm trong khung chat (LV1-TB)

Chủ dự án (11/12/2026): "tất cả các thông báo từ add-in phải thực hiện trong khung chat, không hiển thị ra ngoài". **Chưa chạy trên Revit thật**; thử ít nhất Revit 2024 và
một đời 2025 đến 2027, với một dự án đang mở.

### B.1 Thẻ thông báo (nút ribbon)
- [ ] Tạm đổi tên thư mục `Documents\AIchatREVIT` thành một **lối tắt** (hoặc cho `Documents` nằm trên ổ mạng) để thư mục xuất bị coi là không an toàn, rồi bấm nút **Thư mục xuất**.
  **Phải thấy**: MỘT thẻ một nút **Đóng** ngay trong khung chat (tiêu đề "Thư mục xuất"), không có hộp thoại của Revit. Khung chat đang đóng thì tự mở ra.
- [ ] Thẻ còn mở: gõ chữ rồi Enter. **Phải thấy**: tin không gửi, ô nhập giữ chữ, thẻ nhắc "bấm một nút ở thẻ phía trên trước". Bấm **Đóng**: thẻ biến mất, gửi được.
- [ ] Bấm **Giới thiệu** trên ribbon (cả khi khung chat đang đóng): khung chat mở ra ở **Cài đặt > Kiểm tra hệ thống**, khối "Thông tin phiên bản" có số phiên bản add-in, đời Revit build / đang chạy, .NET, hệ điều hành, thư mục add-in, quản lý thiết bị; bấm **Chép thông tin** rồi dán thử vào Notepad. Không có cửa sổ riêng nào hiện ra (cửa sổ Giới thiệu đã bỏ ở bước gộp).
- [ ] Đóng hết dự án (không còn tài liệu mở) rồi bấm **Chat**: vẫn là hộp thoại của Revit giải thích cần mở dự án (khung chat chưa mở được nên không có thẻ).

### B.2 Thẻ xác nhận của skill, đăng xuất, lịch sử
- [ ] Mục **Skill vẽ**: bấm xoá một skill `You`. **Phải thấy** một thẻ hai nút (Xoá / Huỷ, Huỷ là nút mặc định) trong khung chat, không có cửa sổ nào khác. Bấm Huỷ: skill còn; làm lại, bấm Xoá: skill mất.
- [ ] Khôi phục bản trước, ghi đè khi xuất, **Đăng xuất** trong Cài đặt, xoá lịch sử: đều ra thẻ trong khung chat.
- [ ] Báo lỗi của Skill vẽ (vd thêm file lỗi, xuất xong): ra thẻ một nút **Đóng**, không có hộp nhỏ nào.
- [ ] Đang có một thẻ (vd thẻ xoá lệnh của Claude) mà bấm xoá skill: thẻ cũ hiện dòng nhắc, việc xoá skill chưa làm; hộp mở / lưu file và cửa sổ sửa skill cũng không mở lúc đó.
- [ ] Hộp **mở / lưu file** (thêm skill từ file, xuất skill, đính kèm bảng, xuất gói báo lỗi) vẫn là hộp của Windows (được giữ ngoài khung chat); cửa sổ **soạn skill** vẫn là cửa sổ riêng.

### B.3 Bấm đúp
- [ ] Mỗi thẻ vừa hiện ra bỏ qua cú bấm trong nửa giây đầu: bấm đúp thật nhanh **Đồng ý** ở thẻ xoá skill hay thẻ của Claude: chỉ thẻ đầu được trả lời, thẻ kế tiếp (nếu có) vẫn đợi.
  Thẻ nút nào cũng vậy; bấm chậm hơn nửa giây thì nhận bình thường. Ghi lại nếu nửa giây quá ngắn / quá dài so với cảm giác.
- [ ] Việc thử bấm đúp ở A.5 (thẻ kế hoạch liền sau thẻ xoá) làm được khi có lệnh gộp.

### B.4 Bổ sung của bước test LV1-TB (việc chỉ Revit thật kiểm được)
- [ ] **Mở Revit, mở một dự án, KHÔNG mở khung chat lần nào**, tạo tình huống lỗi của nút **Thư mục xuất** (như B.1) rồi bấm. Khung chat chưa dựng thì thẻ không hiện được và Revit hiện hộp thoại
  dự phòng; khung chat tự mở và hiện thẻ thì cũng đạt. Ghi lại thấy cái nào (cả hai đều chấp nhận được, chỉ cần biết).
- [ ] **Bấm xoá một skill `You` rồi để thẻ đó mở**, trong lúc đó nhờ Claude vẽ một thứ cần xác nhận (hoặc bấm một lệnh có sẵn của Revit). Phải thấy: giao diện không đứng hình, thẻ xoá skill vẫn
  bấm được; thẻ của Claude (nếu có) hiện SAU khi cậu trả lời thẻ xoá skill, không chen ngang. Bấm Huỷ ở thẻ xoá skill: skill còn.
- [ ] **Đóng khung chat (nút X của bảng) khi thẻ xoá skill / đăng xuất đang mở**, rồi mở lại: không có gì bị xoá, vẫn đăng nhập; không có thẻ cũ còn sót.
- [ ] **Để thẻ xoá skill đứng yên hơn 3 phút rưỡi** rồi nhìn: thẻ tự biến mất, skill còn; bấm nút của thẻ đã biến mất (nếu còn thấy) không làm gì.
- [ ] **Bấm Enter / Esc khi thẻ xác nhận đang mở**: không được xoá / đăng xuất. Các nút của thẻ không gắn phím Enter / Esc (đọc XAML), nên phím chỉ có tác dụng khi nút đang được chọn bằng Tab; ghi lại nếu Enter lúc vừa hiện thẻ lại bấm được nút "Đồng ý" (nhất là sau khi cậu vừa gõ Enter gửi tin).
- [ ] **Nhiều thông báo liền nhau** (vd thêm hai file skill lỗi liên tiếp): hiện lần lượt từng thẻ, không mất thẻ nào, không che thẻ xác nhận đang chờ.

---

## Nút Hoàn tác trong khung chat (LV1-HT)

**Chưa chạy trên Revit thật** (cloud không có Revit). Tính năng này gửi lệnh Undo / Redo giả cho Revit nên **mặc định TẮT**; cậu thử xong thấy ổn thì bật hẳn. Đời Revit cần thử:
2024 (net48) và một trong 2025, 2026, 2027.

Chuẩn bị: file mới từ mẫu mặc định, có hai tầng. Một lượt chat Claude có thể ghi nhiều bước Ctrl+Z, nên nhìn nút **Undo** của Revit (mũi tên quay lại trên thanh công cụ nhanh, bấm mũi tên nhỏ bên cạnh để xem danh sách
các bước, tên bước bắt đầu bằng "AIchatREVIT:").

### HT.0 Công tắc (bật / tắt)
- [ ] Mở khung chat, bấm **Cài đặt**, kéo xuống mục **Thử nghiệm**: có dòng **Nút Hoàn tác tự động (thử nghiệm)**, đang **Tắt**. Bấm để **Bật** (đổi ngay, không cần đóng Revit); bấm lại để Tắt. Đóng và mở lại Revit: vẫn nhớ lựa chọn.
- [ ] Công tắc **Tắt** (mặc định): nhờ Claude "vẽ 4 tường quanh một phòng 5x4 m". Xong lượt, ngay trên ô nhập hiện nút **Hoàn tác**. Bấm: **chỉ** hiện một dòng hướng dẫn "Hoàn tác tự động đang tắt… bấm Ctrl+Z trong Revit N lần". Không có gì đổi trong Revit; không có thẻ nào hiện. Ghi N, so với số bước "AIchatREVIT: …" trong danh sách Undo của Revit (phải bằng nhau).

### HT.1 Hoàn tác một lượt (bật công tắc)
- [ ] Bật công tắc. Gõ "vẽ 4 tường quanh một phòng 5x4 m". Nhìn Undo của Revit: ghi lại **mấy mục "AIchatREVIT: …"** (để so với sổ). Xong lượt, nút **Hoàn tác** hiện ngay trên ô nhập, **bấm được**.
- [ ] Bấm **Hoàn tác**. Phải thấy: thanh "Đang hoàn tác 1/N…", bốn tường **biến mất**, rồi **một thẻ ngay trong khung chat** ("Đã đưa mô hình về trước việc vừa rồi (N bước). Giữ trạng thái này?") có hai nút **Đồng ý** và **Hủy hoàn tác**. Danh sách Undo của Revit không còn mục "AIchatREVIT" của việc đó.
- [ ] Bấm **Hủy hoàn tác**. Phải thấy: bốn tường **quay lại đúng chỗ**; bấm vào một tường, xem **Element ID** (Properties > Edit Type > hoặc dùng Manage > Inquire > Select by ID): **cùng số** với trước khi hoàn tác (ghi lại số trước và sau). Nút **Hoàn tác bật lại**.
- [ ] Bấm **Hoàn tác** lần nữa, rồi **Đồng ý**. Phải thấy: tường vẫn mất; nút **Hoàn tác tắt** (chữ đổi thành "Đã hoàn tác"); có một tin "Đã hoàn tác việc vừa rồi…" trong khung chat.
- [ ] Gõ tin tiếp theo ("vẽ lại tường cao 3 m"). Claude trả lời bình thường và **không** dùng mã tường cũ (hỏi lại Claude "tường nào vừa bị hoàn tác" cũng được: nó phải biết mô hình đã hoàn tác và đọc lại mô hình). Tin của cậu hiện đúng câu cậu gõ (không có chữ lạ).

### HT.2 Việc nhiều bước và lệnh gộp
- [ ] Gõ việc khiến Claude gọi vài lệnh (tường, sàn, cửa). Ghi số mục "AIchatREVIT" trong Undo của Revit là N. Bấm **Hoàn tác**: mọi thứ biến mất, thanh tiến độ chạy đúng N bước (hoặc ít hơn nếu Claude dùng lệnh gộp `run_steps`: khi đó **một** bước).
- [ ] Việc có **cầu thang** (`create_stairs`) và việc gộp (`run_steps`): bấm Hoàn tác, mọi thứ biến mất. Ghi số mục Undo của Revit cho mỗi việc (câu hỏi kỹ thuật: gộp thành mấy bước thật?). Hủy hoàn tác: cầu thang trở lại đủ.

### HT.3 Khách đã tự sửa Revit sau việc của Claude
- [ ] Sau một việc của Claude, **tự kéo một đầu tường** trong Revit. Phải thấy: nút **Hoàn tác tắt**, kèm dòng lý do "Sau việc này bạn đã tự sửa mô hình (1 bước)…" và **ô tích "Lùi cả phần tôi tự sửa sau đó"**. Ctrl+Z của Revit vẫn hoàn tác đúng việc của cậu.
- [ ] **Không tích** ô: bấm nút Hoàn tác (đang tắt) không làm gì; việc của cậu và của Claude còn nguyên.
- [ ] **Tích** ô: nút bật. Bấm **Hoàn tác**: lùi cả việc cậu sửa lẫn việc của Claude (số bước = Claude + 1). Thẻ hiện, **Hủy hoàn tác** trả lại cả hai (đúng như trước khi bấm).
- [ ] Ghi chú: **chưa làm** cách "xoá bù" riêng việc Claude khi cậu đã sửa (xem "Quyết định tự chọn" trong bàn giao). Muốn có thì báo.

### HT.4 Cậu sửa trong lúc thẻ đang mở
- [ ] Hoàn tác (thẻ hiện), rồi **tự vẽ một đoạn tường** trong Revit (không bấm gì ở thẻ). Phải thấy: thẻ đổi thành "Bạn vừa sửa mô hình nên không trả lại kết quả cũ được" chỉ còn nút **Đồng ý**. (Revit bỏ kết quả cũ khi có thay đổi mới.)
- [ ] Hoàn tác (thẻ hiện), gõ một tin trong khung chat và bấm Gửi: tin **không** được gửi, ô nhập giữ nguyên, thẻ hiện dòng "Tin của bạn chưa được gửi…". Bấm một nút ở thẻ rồi gửi lại được.
- [ ] Hoàn tác (thẻ hiện), bấm **Cuộc trò chuyện mới**: thẻ biến mất và việc được **trả lại** (như bấm Hủy hoàn tác). Ghi lại nếu thấy khác.

### HT.5 Khi nút phải tắt hoặc ẩn
- [ ] Lượt đang chạy: nút **ẩn**. Lượt hỏi đáp (không ghi gì) hay Xem trước: nút **ẩn** (không có gì để hoàn tác).
- [ ] Mở **hai file**. Sau một việc ở file A, chuyển sang file B: nút **tắt** kèm "Bạn đang xem file khác…". Quay về A: bật lại. (Không được hoàn tác nhầm vào file B.)
- [ ] Bấm **Dừng** giữa một việc dài rồi **Hoàn tác**: phần đã làm xong biến mất, phần đang làm dở không để lại gì.
- [ ] **Đóng rồi mở lại file**: nút không còn (ngăn xếp hoàn tác của Revit đã mất). **Đồng bộ với file trung tâm** (nếu có file làm việc nhóm): nhìn nút Hoàn tác, ghi tắt hay còn, và Ctrl+Z của Revit còn hay mất mục.
- [ ] Mở một hộp thoại của Revit (vd Properties của một phần tử đang sửa) rồi bấm Hoàn tác: phải ra "Revit đang bận… thoát chế độ đó rồi bấm lại", mô hình không đổi.

### HT.6 Hàng rào
- [ ] Rất khó cố tình gây ra, ghi lại nếu gặp: nếu một lúc nào đó nút Hoàn tác lùi nhầm việc **của cậu**, add-in phải tự **làm lại ngay** bước đó và báo "bước kế tiếp không phải việc của add-in…". Kiểm bằng cách: sau một việc của Claude, dùng Ctrl+Z của Revit lùi hết việc đó rồi vẽ tay một đường (sổ lệch), bấm Hoàn tác: phải không mất đường của cậu.

### HT.7 Năm điều chỉ Revit thật mới trả lời được (xin cậu để ý và ghi lại)
1. `PostCommand(Undo)` gửi từ add-in có **chạy đúng một bước mỗi lần** không (HT.1: số bước thanh tiến độ = số mục "AIchatREVIT" ở Undo)?
2. Một lệnh gộp (`run_steps`, cầu thang nhiều tầng, khoét sàn) thành **mấy mục** trên ngăn xếp (HT.2)?
3. Có **sự kiện thừa** khi Revit gộp nhóm (khiến số bước add-in đếm lệch)? Triệu chứng: nút báo "chỉ hoàn tác được k/N bước" dù không ai chen vào.
4. **Đồng bộ trung tâm / tải lại bản mới nhất** có xoá ngăn xếp Undo của Revit không (HT.5)?
5. **Redo** có trả lại đúng mã phần tử (HT.1, bước Hủy hoàn tác)? Và ngăn xếp Undo là **chung** hay **riêng** từng file khi mở hai file?

Bổ sung của bước test (xin cậu tự thử thêm, chỉ Revit thật trả lời được):
- [ ] **Công tắc TẮT thật sự không gửi gì**: tắt công tắc, nhờ Claude vẽ vài bước, bấm Hoàn tác: chỉ hiện dòng "bấm Ctrl+Z N lần" (N đúng số bước), mô hình không đổi, Revit không tự lùi. (Lưu ý: add-in vẫn nghe sự kiện "tài liệu vừa đổi" để đếm N, chỉ đọc tên bước; không gửi lệnh nào.)
- [ ] **Khách tự Ctrl+Z tay một phần rồi bấm nút**: Claude vẽ 3 bước, cậu bấm Ctrl+Z trong Revit 1 lần, bấm Hoàn tác: chỉ lùi 2 bước còn lại, KHÔNG lùi thêm việc cậu làm trước đó.
- [ ] **Hủy hoàn tác khi thẻ mở rồi Revit bỏ ngăn Redo**: bấm Hoàn tác, KHÔNG bấm gì ở thẻ, vẽ tay một đường trong Revit: thẻ phải còn mỗi nút "Đồng ý" (không thể trả lại). Thử thêm: đóng thẻ bằng Dừng / Cuộc trò chuyện mới khi chưa vẽ tay: phải coi là Hủy hoàn tác (Redo trả lại đủ) và Revit phải còn trả lại được; nếu Revit đã bỏ ngăn Redo (ví dụ vừa đồng bộ) mà vẫn Redo thì ghi lại.
- [ ] **Hai file**: mở hai file, Claude vẽ ở file A, chuyển sang file B, bấm Hoàn tác: nút phải tắt (hoặc báo "đã đổi sang file khác"), file A không bị đụng.
- [ ] **Nút tên Transaction lạ**: một add-in khác (nếu có) ghi vào mô hình sau việc của Claude: nút coi là "phần cậu tự làm", không lùi nếu cậu không tích ô.

Nếu có điều nào không đạt (nhất là 1 hoặc 5): **tắt công tắc** (HT.0) và báo lại, nút sẽ chỉ còn là hướng dẫn Ctrl+Z.

### HT.8 Báo kết quả
Ghi cho mỗi mục: đời Revit, đạt / không đạt, và các số ghi ở HT.1, HT.2, HT.7.

## Bước gộp (LV1-GOP): các việc nối giữa các luồng

Làm sau khi phần của từng luồng ở trên đã đạt. Đời Revit: ghi trong từng mục.

### G.1 Hỏi xem ảnh nhiều góc nêu số ảnh (đời 2024 và 2026)
- [ ] Dựng một căn nhà nhỏ (L2 hoặc RS), gõ `Chụp cho tớ 4 góc nhìn 3D của căn nhà`. **Phải thấy**: thẻ hỏi trong khung chat có câu "AIchatREVIT muốn xem **4 ảnh** chụp view …" và **không còn dòng chữ nhỏ** bên dưới (chỉ có câu hỏi, ô "Tắt hẳn" và ba nút; chủ dự án bỏ dòng đó 15/12/2026); bấm Không thì không ảnh nào được gửi.
- [ ] Gõ `Cho tớ xem ảnh mặt bằng tầng 1` (một view): thẻ hỏi vẫn là câu cũ "AIchatREVIT muốn xem ảnh chụp view …" (không nói "1 ảnh").
- [ ] Mở một dự án **chỉ đọc** (hoặc đặt file ở nơi Revit mở chỉ đọc), gõ `Chụp 4 góc nhìn 3D`. **Phải thấy**: Claude báo ngay rằng tài liệu chỉ đọc nên không chụp nhiều góc được, **không có thẻ hỏi nào hiện ra trước**; chụp ảnh một view vẫn hỏi và chạy bình thường.

### G.2 Hộp cắt hai góc đảo
- [ ] Đã ghi ở L3.5b (mục "Hộp cắt đảo góc"): hộp cắt có góc min lớn hơn max thì bị từ chối, không view nào được tạo từ lần sai.

### G.3 Esc và Enter trên thẻ (đời 2024 và một đời 2025 đến 2027)
- [ ] Làm hiện một thẻ hai nút (vd bảo Claude `Xoá hết cột`). Bấm **Esc** (con trỏ ở đâu trong khung chat cũng được): thẻ đóng như bấm **Không**, không xoá gì.
- [ ] Làm hiện thẻ lần nữa; con trỏ ở ô nhập, bấm **Enter**: không gì được đồng ý (tin không gửi, thẻ nhắc hoàn thành trước). Dùng Tab dời tiêu điểm tới nút **Đồng ý** rồi bấm **Enter**: không có tác dụng; bấm chuột (hoặc Space) mới đồng ý.
- [ ] Thẻ thông báo một nút (vd nút **Thư mục xuất** khi thư mục bị coi là không an toàn): **Esc** đóng thẻ. Thẻ **Hoàn tác** (mục HT): **Esc** coi như **Hủy hoàn tác** (trả lại như cũ).

### G.4 Thẻ hỏi của Claude chen lên trước thẻ thông báo
- [ ] Làm hiện một thẻ thông báo (nút **Thư mục xuất** như B.1), **không bấm Đóng**; rồi gõ yêu cầu để Claude xoá một phần tử. **Phải thấy**: thẻ hỏi xoá hiện **ngay**, thẻ thông báo hiện lại sau khi trả lời thẻ hỏi (không phải chờ 3 phút rồi lệnh bị từ chối).

### G.5 Đăng xuất và xoá lịch sử vẫn hỏi (đời bất kỳ)
- [ ] Cài đặt › Đăng xuất: vẫn hiện thẻ hỏi; Xoá lịch sử (menu Lịch sử): vẫn hiện thẻ hỏi. (Phần "không có nơi hỏi thì không làm" chỉ là rào kỹ thuật, kiểm bằng test; khách thường không gặp.)

### G.6 Nút Giới thiệu mở Cài đặt (đã có ở B.1; thêm)
- [ ] Đóng khung chat, bấm **Giới thiệu** trên ribbon: khung chat tự mở và cuộn tới **Kiểm tra hệ thống** với khối **Thông tin phiên bản**; **Chép thông tin** chép được. Chưa mở dự án nào (Revit không hiện bảng): hiện thông tin bằng hộp dự phòng của Revit, không có cửa sổ riêng.

### G.7 Câu báo "đã hoàn tác" không mất khi lượt bị chặn (đời 2024 và 2026, cần bật công tắc Hoàn tác)
- [ ] Bật công tắc Hoàn tác (Cài đặt › Thử nghiệm). Cho Claude vẽ vài thứ, bấm **Hoàn tác** rồi **Đồng ý**. Làm máy bị khoá (cho Sheet đặt trạng thái khoá, hoặc đặt giờ hết hạn đã qua) rồi gõ tin: bị chặn như thường. Mở khoá, gõ tin kế: Claude vẫn **biết đã hoàn tác** (không dùng lại mã phần tử cũ).

### G.8 Cao độ lệch gốc (chỉ khi có dự án phù hợp; đời bất kỳ)
- [ ] Dự án có hai loại tầng khác "Elevation Base" (một đo từ Project Base Point, một từ Survey Point). Gõ `Cho biết các tầng` rồi `Vẽ tường ở tầng 1 lên tới tầng 2`: chiều cao tường bằng **khoảng cách thật** giữa hai tầng (xem hộp bao của tường), không bằng hiệu hai số "Elevation"; `list_levels` báo thêm `project_elevation_mm` khi hai số khác nhau; cầu thang nối hai tầng đó và lỗ mở xuyên tầng cho kết quả đúng thứ tự tầng.

### G.9 `run_steps` và lệnh thông minh
- [ ] Gõ `Dựng nhà 2 phòng 4 x 5 m và 3 x 5 m, có cửa giữa hai phòng, rồi đặt trần cho cả hai phòng`. **Phải thấy**: Claude gom việc (thường là một lệnh `create_room_layout`, hoặc một lệnh `run_steps` gồm dựng phòng, cửa, trần); toàn bộ một bước **Ctrl+Z**.
- [ ] Gõ `Dựng nhà như trên nhưng làm bằng nhiều bước nhỏ` (cố ý): nếu Claude dùng `run_steps` thì lệnh vẫn chạy được với bước `create_room_layout`, `place_openings_by_room`, `create_ceiling`; một thẻ kế hoạch cho cả nhóm.

### G.10 Bài tổng đợt 1: nhà phố 5 × 20 m, 3 tầng (bước test gộp LV1; đời 2024 và 2026, công tắc Hoàn tác và công tắc nạp theo nhu cầu để mặc định TẮT lúc đầu)
Dự án mới từ template mặc định. Gõ từng câu, đợi Claude xong rồi mới gõ câu sau.
- [ ] `Dựng nhà phố rộng 5 m sâu 20 m, 3 tầng, mỗi tầng cao 3,3 m, tường ngoài 220, tường trong 110, có cầu thang lên cả 3 tầng, cửa chính ở tầng 1 và cửa sổ mỗi tầng`.
  **Phải thấy**: một thẻ kế hoạch tạo mới nêu số phần tử theo loại (nếu quá 50); xong thì **Ctrl+Z** lùi từng bước (tối đa 3 đến 5 bước cho cả nhà nếu Claude dùng `run_steps`, không phải hàng chục bước).
- [ ] **Chiều cao đúng:** chọn một tường tầng 2 rồi xem Properties: chân tường ở cao độ tầng 2, đỉnh ở tầng 3 (chiều cao khoảng 3 300 mm). Cầu thang đi qua đủ 3 tầng và có lan can.
- [ ] `Chụp 4 góc nhìn 3D của căn nhà` → thẻ hỏi nêu **4 ảnh**; bấm Đồng ý thì Claude mô tả đúng nhà vừa dựng.
- [ ] **Esc / Enter (xem G.3):** trong lúc thẻ hỏi đang hiện, bấm **Esc** = Không; **Enter** không bao giờ là Đồng ý.
- [ ] **Nút Giới thiệu trên ribbon:** mở **Cài đặt › Kiểm tra hệ thống** có khối Thông tin phiên bản (G.6); không còn cửa sổ Giới thiệu riêng.
- [ ] Bật **Hoàn tác** (Cài đặt › Thử nghiệm), bấm Hoàn tác lượt dựng nhà → mô hình về như trước; gõ tin kế: Claude biết đã hoàn tác (G.7).
- [ ] Bật **nạp lệnh theo nhu cầu**, mở trò chuyện mới, lặp lại một yêu cầu vẽ nhỏ (Bước 0.2).

### G.11 Bổ sung của bước test gộp LV1 (cậu tự thử, ghi rõ "Bước test gộp LV1")
- [ ] **Câu lỗi thứ tự tầng:** dự án có hai loại tầng khác gốc đo (như G.8); bảo Claude dựng cầu thang từ tầng cao xuống tầng thấp hơn **về hình học**. Câu báo lỗi ghi hai con số theo **cao độ thật** (cùng số với `base_z_mm` / `project_elevation_mm`), không phải hai số "Elevation" mâu thuẫn nhau.
- [ ] **Bấm Dừng ngay sau khi gửi tin** (trong một tích tắc, lúc có việc hoàn tác chờ báo): tin kế tiếp vẫn nhắc Claude là đã hoàn tác. (Khó làm được bằng tay: nếu không thấy được thì bỏ qua, phần này kiểm bằng đọc mã.)

### G.12 Màn hình lần chạy đầu bản 3 (bước test LV1-SAU; cần máy đã cài bản cũ và đã bấm đồng ý ở bản cũ)
*Chưa chạy trên Revit thật.*
- [ ] Máy từng đồng ý màn hình lần đầu ở bản cũ (file `%LocalAppData%\AIchatREVIT\settings\first-run.json` ghi `version` 2). Cài bản mới, mở khung chat. **Phải thấy:** màn hình "Chào mừng bạn đến với AIchatREVIT" hiện lại, câu cuối nói **"khung chat hiện thẻ hỏi lại"** (không còn chữ "Revit hiện hộp hỏi lại"). Chưa bấm đồng ý thì chưa gửi được tin.
- [ ] Bấm đồng ý, đóng Revit, mở lại: **không** hiện lại màn hình. Mở file `first-run.json`: bước `du-lieu-va-an-toan` ghi `version` 3. Lịch sử trò chuyện, skill, nhật ký vẫn còn.
