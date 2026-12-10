# Checklist thử tay: Cài đặt, đăng nhập, lời chào, báo hết thời hạn (đợt cải thiện UX, bước 2)

Dành cho chủ dự án, làm trên máy Windows có Revit. Không cần biết lập trình. Bước này (nhánh `rvt/ux-giao-dien`) **chưa chạy trên
Revit thật** và **chưa thử đăng nhập, cài Claude Code, mở trình duyệt trên Windows thật**: mọi thứ dưới đây mới được kiểm bằng test
tự động (bên trả lời giả, tài khoản giả). Thấy gì khác "Phải thấy" thì chụp màn hình khung chat (và bảng Cài đặt) gửi luồng chính.
Thời gian: khoảng 40 phút cho cả sáu phần; mỗi phần làm riêng được.

## Chuẩn bị

- Tải bộ cài của lần chạy CI mới nhất trên nhánh `rvt/ux-giao-dien` (hoặc nhánh mới hơn luồng chính báo): trang Actions, mục
  Artifacts, `AIchatREVIT-addin-<commit>`, file `installer/AIchatREVIT-Setup-<phiên bản>.exe`. Cách mở file chưa ký số như
  `HUONG-DAN-THU-GD6.md`. Ảnh giao diện (không phải Revit thật) ở artifact `AIchatREVIT-ui-<commit>`, các ảnh `13-cai-dat`,
  `14-loi-chao`, `15-goi-free`, `03-chua-dang-nhap`.
- Đóng hết Revit. Cần: một tài khoản Claude gói **Pro hoặc Max** và một tài khoản gói **Free** (nếu có).
- Phần C, D, E cần máy chủ quản lý thiết bị đã nối (xem `HUONG-DAN-THU-QLTB.md`); không nối thì bỏ qua các phần đó.

## Phần A. Máy chưa có Claude Code (hoặc đổi tên tạm thư mục claude để giả)

1. Mở Revit, mở khung chat (tab AIchatREVIT ▸ **Chat**). Làm xong màn hình lần chạy đầu.
2. **Phải thấy:** đầu khung chat **không** còn ba nút Đăng nhập / Đăng xuất / Kiểm lại. Thay vào đó, một dòng nhắc
   "Chưa cài Claude Code trên máy. Bấm Đăng nhập: AIchatREVIT sẽ cài giúp…" kèm một nút **Đăng nhập**. Thanh trên cùng có
   **Skill vẽ**, **Cài đặt**, **Lịch sử**, **Cuộc trò chuyện mới**; thu hẹp khung hết cỡ thì các nút xuống dòng, không bị che.
3. Bấm **Đăng nhập** trên dòng nhắc. **Phải thấy:** bảng **Cài đặt** mở ra, đang ở phần **Tài khoản** (trạng thái "Chưa cài Claude
   Code…"), có nút **Đăng nhập**, **Đăng xuất**, **Kiểm lại**.
4. Bấm **Đăng nhập** trong bảng. **Phải thấy:** dòng nhắc đầu khung chat đổi thành "Đang chuẩn bị (tải Claude Code từ Anthropic)…"
   (không có nút), khung chat không đơ; vài phút sau chuyển sang "Đang chờ bạn đăng nhập trên trình duyệt…" và **trình duyệt tự mở**
   trang đăng nhập Claude.
5. Đăng nhập trên trình duyệt. **Phải thấy:** trong vài giây dòng nhắc biến mất, khung chat dùng được; bảng Cài đặt ghi
   "Đã đăng nhập · gói …" (**không** có email).
6. Nếu trang đăng nhập hiện một **mã** phải dán: sau khoảng 60 giây **một cửa sổ lệnh đen** hiện ra và khung chat có thêm một dòng
   hướng dẫn dán mã vào cửa sổ đó rồi Enter. Làm theo; **Phải thấy:** đăng nhập xong thì cửa sổ lệnh tự đóng.
7. **Lỗi cài:** nếu máy chặn PowerShell hoặc không có mạng, **Phải thấy:** khung chat báo lỗi rõ, bảng Cài đặt hiện lệnh
   `irm https://claude.ai/install.ps1 | iex` và nút **Chép lệnh cài**; bấm nút, mở PowerShell, dán thử (Ctrl+V): đúng lệnh đó.

## Phần B. Tài khoản Free, Pro / Max, đăng xuất

1. Đăng nhập bằng tài khoản **Free**. **Phải thấy:** dòng nhắc "Gói tài khoản Claude này chưa dùng được: cần gói Pro, Max hoặc
   Ultra." kèm nút **Mở Cài đặt**; bảng Cài đặt ghi gói Free, một dòng đỏ báo cần gói Pro, Max hoặc Ultra và gợi ý Đăng xuất. Gõ "xin
   chào" rồi Gửi: Claude Code từ chối, khung chat báo cần gói phù hợp và **tự mở bảng Cài đặt ở phần Tài khoản**.
2. Bấm **Đăng xuất**. **Phải thấy:** hộp hỏi xác nhận (nói rõ đăng xuất cả máy); bấm Đăng xuất: một dòng báo trong khung chat, trình
   duyệt **mở trang Claude** kèm dòng hướng dẫn "bấm Đăng xuất ở trang vừa mở để đổi tài khoản". Dòng nhắc "Bạn chưa đăng nhập
   Claude" hiện lại.
3. Bấm Đăng xuất ở trang Claude trong trình duyệt (việc này add-in không làm thay), rồi Đăng nhập lại bằng tài khoản **Pro hoặc Max**.
   **Phải thấy:** bảng Cài đặt ghi "Gói tài khoản: Pro" (hoặc Max); Gửi "xin chào" nhận được câu trả lời.

## Phần C. Model và mức suy nghĩ

1. Mở **Cài đặt**. **Phải thấy:** phần **Model** có "Theo Claude Code" (đang chọn, nền đậm hơn, viền nổi) và một danh sách model, mỗi dòng
   một câu giải thích tiếng Việt; phần **Mức suy nghĩ** có Theo Claude Code, Thấp, Vừa, Cao, mỗi dòng một câu giải thích. Lúc mới mở
   có thể thấy dòng "Đang lấy danh sách model từ Claude Code…" vài giây rồi danh sách có thể đổi.
2. Chọn **Sonnet** (hoặc một model khác có trong gói) và **Vừa**; gửi "xin chào". **Phải thấy:** gửi được, bảng vẫn nhớ lựa chọn.
   Đóng hẳn Revit, mở lại, mở Cài đặt: **lựa chọn vẫn còn**. File lưu ở `%LocalAppData%\AIchatREVIT\settings\chat-preferences.json`,
   chỉ có tên model và mức suy nghĩ (kiểm bằng Notepad: không có email hay chữ nào khác).
3. Mở file đó, sửa tên model thành một tên không có thật (vd `khongco`), lưu, mở lại Revit, gửi "xin chào". **Phải thấy:** khung chat báo "Mô
   hình bạn chọn trong Cài đặt không dùng được…" và **tự mở bảng Cài đặt ở phần Model**; chọn lại **Theo Claude Code** thì gửi được.
4. Bấm lại dòng đang chọn: vẫn là đang chọn (không bỏ chọn được).

## Phần D. Lời chào ở file mới

(Cần máy chủ quản lý thiết bị đã nối và Sheet có điền **Tên liên hệ**, **Zalo / số điện thoại**, **Bản mới nhất**. Chưa nối thì
chỉ thấy dòng 1 và dòng "Phiên bản đang cài".)

1. Mở một file Revit **chưa từng chat** (file mới tạo rồi lưu, hoặc xoá lịch sử của file qua **Lịch sử ▸ Xoá lịch sử của file này**).
2. **Phải thấy:** một thẻ ở đầu khung chat, có nút **Đóng**:
   - "Xin chào! Cảm ơn bạn đã dùng AIchatREVIT."
   - "Cần hỗ trợ, liên hệ {tên} qua Zalo / số điện thoại: {số}."
   - "Phiên bản đang cài: x.y.z · Phiên bản mới nhất: a.b.c"
   - bản cũ hơn: "Đã có bản mới a.b.c. Liên hệ {tên} qua Zalo / số điện thoại: {số} để nhận bản cài."; bản mới nhất: "Bạn đang dùng bản mới nhất."
   Thẻ **không** chứa chữ "Claude" hay "Revit" (ngoài tên AIchatREVIT) và không phải một tin trong danh sách trò chuyện.
3. Sửa ô trên Sheet (đổi số, xoá ô tên), bấm **Kiểm tra lại** ở thẻ (hoặc chờ lần hỏi kế tiếp). **Phải thấy:** thẻ đổi theo; ô trống thì
   dòng liên hệ biến mất (không có số tự bịa).
4. Gửi một câu hỏi. **Phải thấy:** thẻ ẩn; bấm **Cuộc trò chuyện mới**: thẻ **không** hiện lại. Chuyển sang một file khác chưa chat: thẻ hiện;
   bấm **Đóng**, chuyển qua lại hai file: thẻ **không** hiện lại ở file đã đóng. Mở lại file đã chat: **không** có thẻ, tin cũ hiện lại.

## Phần E. Hết thời hạn dùng

(Cần máy chủ quản lý thiết bị. Trên Sheet đặt hạn dùng của máy này là một ngày đã qua, hoặc đợi hết hạn thật.)

1. Bấm **Kiểm tra lại** trên thẻ (hoặc mở lại Revit). **Phải thấy:** thẻ viền đỏ ở đầu khung chat, tiêu đề "Hết thời hạn sử dụng", chữ đúng
   như sau (tên và số lấy từ Sheet): "Bản cài AIchatREVIT trên máy này đã hết thời hạn sử dụng, bạn không thể dùng tiếp. Vui lòng liên hệ
   {tên} qua Zalo / số điện thoại: {số} để gia hạn." và dòng "Hết hạn từ …". Xoá ô liên hệ trên Sheet: câu cuối "Vui lòng liên hệ…" biến mất.
2. **Phải thấy:** ô nhập ghi lý do khóa, nút **Gửi** không bấm được. Nút **Cài đặt** vẫn mở được; trong đó **Đăng xuất** vẫn bấm được.
3. Gửi một câu dài, trong lúc Claude đang trả lời đặt hạn dùng về quá khứ rồi **Kiểm tra lại**: **Phải thấy:** lượt đang chạy vẫn xong, chỉ lượt sau bị chặn.
4. Gia hạn trên Sheet (đặt hạn mới), bấm **Kiểm tra lại**. **Phải thấy:** thẻ biến mất, Gửi dùng lại được.

## Phần F. Công tắc lịch sử, sáng / tối

1. Trong **Cài đặt ▸ Tuỳ chọn**, bấm **Lưu lịch sử trò chuyện** để tắt. **Phải thấy:** khung chat có dòng "đã tắt lưu lịch sử…"; menu **Lịch sử** ghi
   cùng trạng thái ("Bật lưu lịch sử trò chuyện" thay cho "Tắt…"). Bật lại từ menu **Lịch sử**: bảng Cài đặt đổi theo.
2. Đổi Revit sang giao diện tối (**File ▸ Options ▸ User Interface ▸ Theme**). **Phải thấy:** bảng Cài đặt, dòng nhắc, thẻ chào, thẻ hết hạn đổi màu theo ngay; không
   có màu lạ, không có khung Windows trắng; chữ rõ; các dòng chọn có viền nổi khi đang chọn.
3. Thu khung chat hẹp nhất (240 px): bảng Cài đặt vẫn đọc được (có thanh cuộn dọc), không bị cắt chữ ngang.

## Ghi lại

Việc nào không như "Phải thấy" thì ghi: phần, bước, thấy gì. Trang Claude và cách đăng nhập có thể đổi theo bản Claude Code; nếu bước 4–6 ở phần A
khác hẳn, gửi luồng chính kèm bản Claude Code (`claude --version`).
