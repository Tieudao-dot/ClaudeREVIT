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
