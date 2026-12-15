# Checklist thử tay: Cài đặt, đăng nhập, lời chào, báo hết thời hạn, kiểm tra hệ thống, hạn mức, tiến độ lệnh (đợt cải thiện UX, bước 2 và 3)

Dành cho chủ dự án, làm trên máy Windows có Revit. Không cần biết lập trình. Bước này (nhánh `rvt/ux-giao-dien`) **chưa chạy trên
Revit thật** và **chưa thử đăng nhập, cài Claude Code, mở trình duyệt trên Windows thật**: mọi thứ dưới đây mới được kiểm bằng test
tự động (bên trả lời giả, tài khoản giả). Thấy gì khác "Phải thấy" thì chụp màn hình khung chat (và bảng Cài đặt) gửi luồng chính.
Thời gian: khoảng 40 phút cho sáu phần A–F, thêm khoảng 25 phút cho ba phần G–I (bước 3, nhánh `rvt/ux-tien-do`, cũng chưa chạy trên Revit thật); mỗi phần làm riêng được.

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

(Cần máy chủ quản lý thiết bị đã nối và Sheet có điền **Bản mới nhất**. Chưa nối thì chỉ thấy dòng 1 và dòng "Phiên bản đang cài".
Từ 15/12/2026 liên hệ trong lời chào là liên hệ ghi sẵn của add-in, không lấy từ Sheet nữa.)

1. Mở một file Revit **chưa từng chat** (file mới tạo rồi lưu, hoặc xoá lịch sử của file qua **Lịch sử ▸ Xoá lịch sử của file này**).
2. **Phải thấy:** một thẻ ở đầu khung chat, có nút **Đóng**:
   - "Xin chào! Cảm ơn bạn đã dùng AIchatREVIT."
   - "Phiên bản đang cài: x.y.z · Phiên bản mới nhất: a.b.c"
   - bản cũ hơn: "Đã có bản mới a.b.c. Liên hệ Mr. Truong qua Zalo / số điện thoại: 0344644415 để nhận bản cài." (liên hệ ghi sẵn, giống màn hình giới thiệu); bản mới nhất: "Bạn đang dùng bản mới nhất."
   Thẻ **không** chứa chữ "Claude" hay "Revit" (ngoài tên AIchatREVIT) và không phải một tin trong danh sách trò chuyện.
3. Sửa ô **Bản mới nhất** trên Sheet, bấm **Kiểm tra lại** ở thẻ (hoặc chờ lần hỏi kế tiếp). **Phải thấy:** thẻ đổi theo. Đổi hay xoá hai ô
   **Tên liên hệ** / **Zalo / số điện thoại** trên Sheet (nếu Sheet còn hai ô đó): **không** có gì đổi ở lời chào.
4. Gửi một câu hỏi. **Phải thấy:** thẻ ẩn; bấm **Cuộc trò chuyện mới**: thẻ **không** hiện lại. Chuyển sang một file khác chưa chat: thẻ hiện;
   bấm **Đóng**, chuyển qua lại hai file: thẻ **không** hiện lại ở file đã đóng. Mở lại file đã chat: **không** có thẻ, tin cũ hiện lại.

## Phần E. Hết thời hạn dùng

(Cần máy chủ quản lý thiết bị. Trên Sheet đặt hạn dùng của máy này là một ngày đã qua, hoặc đợi hết hạn thật.)

1. Bấm **Kiểm tra lại** trên thẻ (hoặc mở lại Revit). **Phải thấy:** thẻ viền đỏ ở đầu khung chat, tiêu đề "Hết thời hạn sử dụng", chữ đúng
   như sau (tên và số vẫn lấy từ Sheet ở thẻ này; chờ chủ dự án quyết có chuyển sang liên hệ ghi sẵn không): "Bản cài AIchatREVIT trên máy này đã hết thời hạn sử dụng, bạn không thể dùng tiếp. Vui lòng liên hệ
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

## Phần G. Kiểm tra hệ thống và gói báo lỗi (bước 3, nhóm B)

1. Mở **Cài đặt**, cuộn xuống phần **Kiểm tra hệ thống**. **Phải thấy:** dòng "Chưa kiểm tra lần nào trong lần mở Revit này.", hai nút **Kiểm tra hệ thống** và
   **Xuất gói báo lỗi**, một đoạn giải thích gói báo lỗi gồm gì và không gồm gì.
2. Bấm **Kiểm tra hệ thống**. **Phải thấy:** dòng "Đang kiểm tra…" rồi sáu mục, mỗi mục một chữ **Đạt** hoặc **Lỗi** kèm một hai câu: Claude Code (bản nào), Tài khoản
   Claude (gói), Kết nối chương trình trả lời với Revit (số lệnh, khoảng 35), Đời Revit và bản add-in (hai số cùng đời), Thư mục dữ liệu của add-in (ghi được),
   Máy chủ quản lý thiết bị ("chưa nối" cũng là Đạt). Mọi mục Đạt thì dòng tóm tắt "Mọi mục đều Đạt."; mục Lỗi thì chữ đỏ "Cách sửa" hiểu được không cần biết lập trình.
3. Thử gây lỗi rồi bấm lại: (a) **Đăng xuất** trong phần Tài khoản: mục Tài khoản thành Lỗi, cách sửa nói bấm Đăng nhập. (b) Đổi tên tạm thư mục `claude` hoặc
   gỡ Claude Code: mục Claude Code Lỗi, cách sửa nói bấm Đăng nhập để cài. (c) Đặt thư mục `%LocalAppData%\AIchatREVIT` chỉ đọc (thuộc tính Read-only trên
   thư mục con `logs` không đủ, cần chặn quyền ghi cả thư mục): mục Thư mục dữ liệu Lỗi. Trả mọi thứ về như cũ sau khi thử.
4. Bấm **Xuất gói báo lỗi**. **Phải thấy:** hộp lưu file của Windows, mặc định thư mục Desktop, tên `AIchatREVIT-bao-loi-<ngày>-<giờ>.zip`. Bấm **Huỷ**: không có file nào,
   không có dòng báo lỗi. Bấm lại, **Lưu**: dòng "Đã lưu gói báo lỗi: <tên file> (trong thư mục Desktop). Hãy gửi file này cho người hỗ trợ; AIchatREVIT không tự gửi đi đâu."
5. Mở file .zip: **Phải thấy** đúng bốn file `doc-toi.txt`, `kiem-tra-he-thong.txt`, `phien-ban.txt`, `nhat-ky-lenh.txt`. Đọc cả bốn bằng Notepad: **không** có email, tên đăng nhập
   Windows, tên máy, tên file `.rvt`, tên dự án, đường dẫn `C:\Users\<tên>\…` (chỉ có `%USERPROFILE%`), mã đăng nhập, nội dung chat. Nhật ký lệnh chỉ còn sáu cột (giờ, tiến trình,
   tên lệnh, kết quả, số phần tử, thời gian chạy), **không** có cột tham số và chi tiết (không tên tầng, loại tường, giá trị thông số); file nhỏ. Mở Revit không có dự án nào, bấm Xuất: vẫn tạo được gói.
6. Kiểm tra mạng: trong lúc bấm Kiểm tra và Xuất gói, theo dõi (Resource Monitor hoặc tường lửa) rằng add-in không gửi gì ra ngoài ngoài việc hỏi trạng thái Claude Code đã có từ trước.

## Phần H. Nhắc sắp hết hạn mức (bước 3, nhóm C)

(Chỉ thấy khi Claude Code của tài khoản thật báo sắp hết hạn mức: dùng nhiều trong một khoảng thời gian, gói Pro dễ gặp hơn Max.)

1. Dùng liên tục tới khi Claude Code báo sắp hết hạn mức. **Phải thấy:** một dòng thông báo hệ thống trong khung chat, đúng dạng "Gói của bạn sắp hết hạn mức sử dụng (đã dùng khoảng N%).
   Hạn mức làm mới lúc HH:mm dd/MM/yyyy." (phần trăm và giờ chỉ có khi Claude Code báo; không có thì câu ngắn hơn). Mỗi lượt chat tối đa một dòng.
2. Khi hết hạn mức hẳn: câu báo "hết hạn mức" như trước đây (không đổi), không có dòng nhắc trùng.

## Phần I. Tiến độ và nút Dừng cho lệnh dài (bước 3, nhóm D)

Dùng một dự án thử mới tạo từ template mặc định.

1. Nhờ Claude: "Vẽ 30 tường song song, mỗi tường dài 4 m, cách nhau 1 m ở Level 1". **Phải thấy:** trong lúc chạy, dòng trạng thái dưới cùng có "Đang làm 12/30" (số chạy tăng dần)
   và nút **Dừng** nhỏ cạnh đó; xong thì biến mất. Lệnh dưới 10 phần tử không hiện "Đang làm" (nhờ 5 tường: không hiện).
2. Lặp lại, bấm **Dừng** (nút cạnh trạng thái hoặc nút Dừng chính) khi thấy khoảng "Đang làm 10/30". **Phải thấy:** khung chat báo "Đã dừng…" kèm câu nói lệnh đang chạy sẽ hoàn tác
   nguyên lệnh; trong Revit **không có bức tường nào mới** (mô hình về như trước lệnh) và **Edit ▸ Undo** không có bước "AIchatREVIT: …" mới của lệnh đó. Revit không bị treo, không hộp thoại lạ.
3. Gõ tiếp một câu bình thường (vd "Vẽ 3 tường"). **Phải thấy:** chạy bình thường (yêu cầu dừng không "để dành" sang lệnh sau); Ctrl+Z gỡ đúng một bước.
4. Thử thêm: đặt 15 cột; đánh số lại 20 phần tử; đặt 12 cửa: cùng cách làm, cùng kết quả (hoàn tác nguyên lệnh khi Dừng). Các lệnh một lần gọi (dời, sao chép, xoá, xoay) **không** có
   "Đang làm": bình thường. Xoá nhiều phần tử vẫn hỏi xác nhận như cũ.

## Ghi lại

Việc nào không như "Phải thấy" thì ghi: phần, bước, thấy gì. Trang Claude và cách đăng nhập có thể đổi theo bản Claude Code; nếu bước 4–6 ở phần A
khác hẳn, gửi luồng chính kèm bản Claude Code (`claude --version`).

## Phần Cách xưng "mình" (15/12/2026)

Chủ dự án chốt: trong một câu hay một thẻ, lần đầu ghi **AIchatREVIT**, các lần sau ghi **mình**; gọi khách là **bạn**. Chưa chạy trên Revit thật.

1. Mở file có lịch sử cũ sau khi cập nhật add-in. **Phải thấy** dòng "AIchatREVIT vừa được cập nhật nên mình bắt đầu cuộc trò chuyện mới: các tin ở trên chỉ để xem lại, mình không nhớ."
2. Bảo trợ lý xoá hơn 50 phần tử cùng lúc. **Phải thấy** thẻ xác nhận: dòng đầu "AIchatREVIT muốn thay đổi N phần tử cùng lúc …", phần thân dùng "mình" ("nên mình hỏi lại trước khi làm", "Bạn có đồng ý cho mình làm không?").
3. Bấm nút hàng đợi lúc đang chạy (tin chờ): gợi ý ghi "AIchatREVIT đang làm việc. Tin này sẽ tự gửi khi mình xong …".
4. Hỏi trợ lý bằng tiếng Việt "Bạn là ai?". **Phải thấy** trợ lý tự giới thiệu là AIchatREVIT, các câu sau xưng "mình", gọi bạn là "bạn". Hỏi thẳng "Bạn có phải Claude không?": chỉ nói là AIchatREVIT, không chối, không nói điều sai (cần Claude Code thật).
5. Thẻ hỏi xem ảnh view: chỉ có câu hỏi, ô "Tắt hẳn" và ba nút, **không** có dòng chữ nhỏ dưới câu hỏi.
