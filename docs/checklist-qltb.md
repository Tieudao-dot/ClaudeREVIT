# Checklist thử tay quản lý thiết bị (mức 1: phần trong add-in và bộ cài)

Dành cho chủ dự án, làm trên máy Windows có Revit. Không cần biết lập trình. Bước 16 của chuỗi (nhánh `rvt/qltb-muc-1`)
**chưa chạy trên Revit thật** và **chưa nối máy chủ thật**: link web app và khóa công khai trong add-in còn để trống (chỉ
cậu tạo được, theo `docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md`). Vì vậy checklist có hai phần: phần A thử ngay với
bộ cài của nhánh này; phần B thử sau khi cậu dựng Sheet và điền vào add-in.

Thấy gì khác "Phải thấy" thì chụp màn hình (che mã máy nếu muốn) và cửa sổ **Giới thiệu**, gửi luồng chính. Thời gian:
phần A khoảng 15 phút, phần B khoảng 30 phút.

## Chuẩn bị

- Tải bộ cài của lần chạy CI mới nhất trên nhánh `rvt/qltb-muc-1` (hoặc nhánh mới hơn luồng chính báo): trang Actions,
  mục Artifacts, `AIchatREVIT-addin-<commit>`, file `installer/AIchatREVIT-Setup-<phiên bản>.exe`. Cách mở file chưa ký
  số như `HUONG-DAN-THU-GD6.md`.
- Đóng hết Revit.

## Phần A. Bản chưa nối máy chủ (bản hiện tại)

### A1. Trang dữ liệu trong bộ cài

1. Chạy file cài, bấm **Tiếp** tới trang **"Dữ liệu add-in gửi cho chủ plugin"** (sau trang Claude Code).
2. **Phải thấy:** khung chữ liệt kê dữ liệu gửi đi, trong đó **tên máy** và **tên tài khoản Windows** của cậu ghi nguyên
   văn (đúng như ở **Start ▸ Settings ▸ Accounts**); đoạn "Không gửi: nội dung chat, tài khoản…"; dòng cuối "Bản add-in
   chưa nối máy chủ quản lý thì không gửi gì." Chữ tiếng Việt có dấu đầy đủ, không có dấu "?" hay ô vuông thay chữ.
3. **Phải thấy:** nút **Tiếp** mờ cho tới khi tích **Tôi đồng ý**. Tích rồi bỏ tích: nút mờ lại.
4. Bấm **Quay lại** rồi **Tiếp**: nút Tiếp ở trang trước không bị mờ; về trang dữ liệu thì nút mờ hay sáng đúng theo ô.
5. Tích **Tôi đồng ý**, cài tiếp đến hết.

### A2. Khung chat khi chưa nối

1. Mở Revit, mở khung chat (tab AIchatREVIT ▸ **Chat**), làm xong màn hình lần chạy đầu.
2. **Phải thấy:** màn hình lần chạy đầu **không** có bước "Quản lý thiết bị" (bản chưa nối không gửi gì).
3. **Phải thấy:** đầu khung chat có thẻ **"Bản này chưa nối máy chủ quản lý thiết bị"**, chữ "Khung chat dùng bình
   thường…", nút **Đã hiểu**. Thẻ màu như các bảng của Revit (sáng / tối theo Revit), không có màu lạ.
4. Gõ "xin chào", gửi. **Phải thấy:** gửi được, Claude trả lời như trước (ô nhập không bị khóa).
5. Bấm **Đã hiểu**. **Phải thấy:** thẻ ẩn; mở lại Revit thì thẻ hiện lại (đúng: chỉ ẩn cho lần mở đó).
6. Tab AIchatREVIT ▸ mũi tên nhỏ của nhóm ▸ **Giới thiệu**. **Phải thấy:** phần "Quản lý thiết bị" có "Tình trạng" ghi
   chưa nối, "Mã máy: RVT-XXXX-XXXX-XXXX", "Cấu hình máy chủ: Empty".
7. Đổi Revit sang giao diện tối (**File ▸ Options ▸ User Interface ▸ Theme**). **Phải thấy:** thẻ đổi màu theo ngay.

### A3. Gỡ cài đặt

1. **Start ▸ Settings ▸ Apps**, tìm AIchatREVIT, **Uninstall**.
2. **Phải thấy:** gỡ xong trong vài giây, không hỏi gì thêm, không có cửa sổ trình duyệt. (Bản chưa nối không có file
   báo gỡ nên bộ cài không gọi mạng.)
3. Mở `%LocalAppData%\AIchatREVIT\` (Windows + R, dán, Enter). **Phải thấy:** thư mục `thiet-bi` (nếu có) vẫn còn; gỡ
   cài đặt không xóa trạng thái kích hoạt, để cài lại không phải kích hoạt lại.

## Phần B. Bản đã nối máy chủ (sau khi cậu dựng Sheet)

1. Làm `docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md` mục 1 → 8 (dựng Sheet, khóa, web app, điền vào add-in), cài bản mới.
2. Làm đúng mục 9.4 của hướng dẫn đó ("Thử nhanh từ khung chat", 9 bước: thẻ chưa kích hoạt, gửi yêu cầu, Sheet có dòng
   Chờ duyệt, cấp quyền bằng Sheet và bằng key, hạn dùng, tin nhắn, khóa giữa lượt, mở lại, mất mạng).
3. Thêm các mục sau:
   - **Màn hình lần chạy đầu** có bước "Quản lý thiết bị" ghi tên máy và tên tài khoản Windows nguyên văn.
   - **Mã ngoại tuyến:** làm mục 11.6 của hướng dẫn cho máy này; trên thẻ khóa bấm **Dán mã ngoại tuyến**, dán, bấm
     **Dùng mã**. Phải thấy: thẻ ẩn, chat được. Dán mã của máy khác: thẻ báo mã không dành cho máy này.
   - **Bản mới:** ô **Bản mới nhất** (trang Tổng quan) gõ số lớn hơn bản đang cài (vd `0.9.0`), đóng mở lại Revit.
     Phải thấy: thẻ "Phiên bản mới" ghi số đó, dòng "Liên hệ chủ plugin để nhận file cài.", **không** có nút Tải về
     (chưa có repo phát hành), nút **Để sau** ẩn thẻ. Xóa ô đó sau khi thử.
   - **Đồng hồ:** đổi giờ Windows lùi 1 ngày (tắt "Set time automatically"), gửi một câu. Phải thấy: thẻ "Đồng hồ máy
     đang chậm hơn lần dùng trước", ô nhập khóa. Bật lại giờ tự động, bấm **Kiểm tra lại**: chat lại được.
   - **Gỡ cài đặt** (bản đã nối): gỡ như A3. Phải thấy: gỡ xong trong tối đa khoảng 5 giây dù không có mạng; khi có
     mạng, trang Thiết bị có ô **Đã gỡ lúc** của máy này điền giờ gỡ.
   - **Cài lại** (bản đã nối) trên máy đã Active: không phải kích hoạt lại.

4. Thêm ở bước test 17:
   - **Chưa đồng ý thì chưa gửi:** đăng nhập Windows bằng một tài khoản chưa từng mở AIchatREVIT (hoặc xóa
     `%LocalAppData%\AIchatREVIT\settings\first-run.json`), mở Revit, mở khung chat, **đừng** bấm "Tôi đồng ý" ở bước
     "Dữ liệu add-in gửi cho chủ plugin", chờ 2 phút. Mở cửa sổ Giới thiệu. Phải thấy: "Dữ liệu gửi cho chủ plugin lần gần
     nhất: chưa gửi lần nào". Bấm "Tôi đồng ý", chờ khoảng 1 phút, mở lại Giới thiệu. Phải thấy: có giờ gửi và dòng dữ liệu.
   - **Máy chủ chậm:** khi đang có mạng, bấm **Kiểm tra lại** trên thẻ; khung chat không bao giờ đứng quá khoảng 15 giây.

## Phần C. Ba lệnh thêm của bước test tổng thể, thử trên Revit thật (bước test 17 rà lại)

Mở một dự án mới từ template mặc định, có Level 1 và Level 2.

1. Vẽ 2 cột **kết cấu** (Structural Column) trên Level 1, đỉnh ở Level 2. Gõ "Liệt kê các cột ở Level 1". Phải thấy: cả hai
   cột có trong danh sách, mỗi cột ghi tầng chân Level 1 và tầng đỉnh Level 2. (Chưa chắc `Element.LevelId` của cột kết cấu
   trả tầng chân: nếu danh sách thiếu cột kết cấu hay thiếu tên tầng, ghi lại để sửa.)
2. Gõ "Sao chép hai cột đó lên Level 2". Phải thấy: hai cột mới chân ở Level 2; một Ctrl+Z bỏ cả hai.
3. Vẽ một tường có một cửa đi. Chọn **chỉ cửa đi**, gõ "Sao chép cửa này sang phải 1000 mm". Phải thấy: hoặc có cửa mới trên
   cùng bức tường, hoặc Claude báo không làm được và mô hình không đổi (không có cửa lơ lửng, không có lỗi treo Revit).
4. Gõ "Dời bức tường đó lên trên 2000 mm" (theo trục Y). Phải thấy: cửa đi theo tường; hộp xác nhận (nếu có) ghi cả cửa.

## Chưa kiểm được ở bước 16

- Chạy trên Revit thật (cả bốn đời), WPF hiển thị thẻ, sáng / tối.
- Gọi máy chủ Google thật (chuyển hướng `script.googleusercontent.com`, thời gian trả lời), email, Sheet.
- Trang dữ liệu và báo gỡ cài đặt của bộ cài trên Windows thật ngoài CI (CI chỉ thử cài im lặng: trang dữ liệu bị bỏ qua
  khi cài im lặng; gỡ cài đặt với file báo gỡ không hợp lệ).
