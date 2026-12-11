# Checklist thử tay đợt nâng cấp lệnh vẽ, đợt 1 (LV1)

Dành cho chủ dự án, làm trên máy Windows có cài Revit và Claude Code đã đăng nhập. Không cần biết lập trình. Các phần khác của đợt
1 (lệnh mới, 3D) sẽ thêm vào file này khi luồng tương ứng xong.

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
  đúng**, dòng trạng thái "Claude đang dùng lệnh …" vẫn hiện bằng tiếng Việt.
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

## Thông báo và xác nhận khác nằm trong khung chat (LV1-TB)

Chủ dự án (11/12/2026): "tất cả các thông báo từ add-in phải thực hiện trong khung chat, không hiển thị ra ngoài". **Chưa chạy trên Revit thật**; thử ít nhất Revit 2024 và
một đời 2025 đến 2027, với một dự án đang mở.

### B.1 Thẻ thông báo (nút ribbon)
- [ ] Tạm đổi tên thư mục `Documents\AIchatREVIT` thành một **lối tắt** (hoặc cho `Documents` nằm trên ổ mạng) để thư mục xuất bị coi là không an toàn, rồi bấm nút **Thư mục xuất**.
  **Phải thấy**: MỘT thẻ một nút **Đóng** ngay trong khung chat (tiêu đề "Thư mục xuất"), không có hộp thoại của Revit. Khung chat đang đóng thì tự mở ra.
- [ ] Thẻ còn mở: gõ chữ rồi Enter. **Phải thấy**: tin không gửi, ô nhập giữ chữ, thẻ nhắc "bấm một nút ở thẻ phía trên trước". Bấm **Đóng**: thẻ biến mất, gửi được.
- [ ] Bấm **Giới thiệu**: vẫn mở cửa sổ chẩn đoán (có nút Chép); đây là cửa sổ được giữ lại (xem bàn giao).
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
