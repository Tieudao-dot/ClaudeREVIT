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

- [ ] Gõ `Chụp cho tớ 4 góc 3D của nhà để xem có đúng không`. Phải thấy **một hộp hỏi** (như hộp "Claude muốn xem ảnh chụp view") ghi tên dạng `3D: iso_ne, iso_se, iso_sw, iso_nw` (lời hộp chưa nói rõ "4 ảnh": cậu ghi nhận xem có gây hiểu nhầm không); bấm "Cho xem lần này".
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
- [ ] **Hộp cắt đảo góc:** gõ `Tạo view 3D có hộp cắt từ điểm (9000, 8000, 3500) đến (1000, 2000, 0)` → vẫn ra hộp cắt đúng (hai góc được tự xếp lại).

### L3.6 Báo kết quả

- [ ] Đạt: báo luồng chính "L3 chạy tốt" kèm đời Revit. Không đạt: gửi câu đã gõ, câu Claude trả lời, đời Revit, và (nếu có) ảnh chụp màn hình lỗi.
