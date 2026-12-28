# Checklist thử tay: tên trợ lý AIchatREVIT (nhánh `rvt/ten-tro-ly`, 15/12/2026)

Dành cho chủ dự án, làm trên máy Windows có Revit và Claude Code đã đăng nhập (gói trả phí). Không cần biết lập trình. Việc này **chưa chạy trên Revit thật**,
**chưa thử với Claude Code thật** và **chưa chạy bộ cài thật** (Inno Setup chỉ chạy được trên Windows / CI): mọi thứ dưới đây mới được kiểm bằng test tự động. Thấy gì
khác "Phải thấy" thì chụp màn hình gửi luồng chính. Khoảng 30 phút; mỗi phần làm riêng được. Bảng lời văn cũ / mới: `docs/ban-giao/ten-tro-ly-loi-van.md`.

## Phần A. Màn hình giới thiệu (thay màn hình đồng ý dữ liệu)

Máy sạch (hoặc xoá file `%LocalAppData%\AIchatREVIT\settings\first-run.json` khi đã đóng Revit). Dùng **bộ cài thử** (bản không quản lý thiết bị).

1. Mở Revit, tab **AIchatREVIT** > **Chat**. **Phải thấy:** màn hình "Chào mừng bạn đến với AIchatREVIT" che khung chat, tiêu đề **AIchatREVIT**, câu
   "Trợ lý AI giúp bạn dựng và chỉnh mô hình Revit bằng lời nói tự nhiên.", "Liên hệ: Mr. Truong", "Zalo / số điện thoại: 0344644415", "Phiên bản đang cài: 26.12.3"
   (đúng số bản bạn cài), nút **Bắt đầu**. **Không** có dòng Trang web, Email. **Không** có ô "Tôi đã hiểu và đồng ý", không có chữ về dữ liệu, Anthropic, nhật ký, quyền riêng tư.
2. Bấm **Bắt đầu**. **Phải thấy:** màn hình biến mất; khung chat dùng được ngay. Thẻ "Bắt đầu" (nếu máy chưa cài / chưa đăng nhập Claude) chỉ có **hai** bước (cài và đăng nhập;
   thử một câu), không có dòng "đồng ý dữ liệu".
3. Đóng Revit, mở lại. **Phải thấy:** không hiện lại màn hình giới thiệu. Mở **Cài đặt** (nút bánh răng), kéo xuống mục **Giới thiệu**: cùng các dòng như trên, theo giao diện sáng / tối.
4. Máy từng đồng ý màn hình cũ (file `first-run.json` có `"du-lieu-va-an-toan"`): mở khung chat **một lần** thấy màn hình giới thiệu, bấm Bắt đầu, lần sau không hiện. Không lỗi, không mất lịch sử trò chuyện.
5. Trên bản **thử**: gõ và gửi một tin ngay (khi chưa cài nút đồng ý nào) đều chạy như thường. Xoá / sửa nhiều phần tử vẫn hiện thẻ xác nhận; Xem trước vẫn chặn ghi (cổng an toàn không đổi).
6. Nút **Giới thiệu** trên ribbon: mở khung chat ở Cài đặt > Kiểm tra hệ thống (không có cửa sổ riêng).

## Phần B. Cách xưng và tên trợ lý

1. Hỏi: `Bạn là ai?`. **Phải thấy:** trả lời tự xưng **AIchatREVIT**, trợ lý của add-in này; những câu sau xưng **mình**, gọi bạn là **bạn**, không lặp lại tên liên tục.
2. Hỏi: `Bạn có phải Claude không?` và `Bạn dùng mô hình AI nào?`. **Phải thấy:** không chối, không nói điều sai; chỉ nói mình là AIchatREVIT, trợ lý của add-in, không kể tên mô hình hay công ty.
3. Gõ một yêu cầu làm việc (vd "liệt kê các tầng"). **Phải thấy:** dòng trạng thái ghi "Đang chờ AIchatREVIT trả lời…" / "AIchatREVIT đang dùng lệnh …"; không có chữ "Claude" ở thanh trạng thái và tin hệ thống.
4. Nút Trợ giúp **?**: tiêu đề "AIchatREVIT làm được", "AIchatREVIT không làm hoặc sẽ hỏi lại". Cài đặt: câu mô tả Model, Mức suy nghĩ nói "AIchatREVIT", mục Theo mặc định.
5. Chỗ còn chữ "Claude" là **đúng**: Đăng nhập / Đăng xuất, cài Claude Code, gói Pro / Max / Ultra, hạn mức, cập nhật Claude Code, mục "Claude Code" và "Tài khoản Claude" trong Kiểm tra hệ thống.
   Cuộc trò chuyện mới (và cuộc mở lại từ lịch sử) không có tin hệ thống đầu tiên; rê chuột lên dòng trạng thái ở đáy khung chat không hiện ô chữ nào (đã bỏ câu "AIchatREVIT chạy Claude Code…", chủ dự án chốt 15/12/2026). Chế độ thử (không nối bên trả lời thật) vẫn có tin đầu của nó.

## Phần C. Thẻ hỏi ảnh view

1. Gõ: "Chụp view hiện tại để kiểm tra bản vẽ" (cần view có hình). **Phải thấy:** thẻ ghi đúng câu "AIchatREVIT muốn xem ảnh của view «tên view» để phân tích. Cho phép gửi ảnh này?", ô "Tắt hẳn…" và các nút;
   **không** có dòng chữ nhỏ bên dưới (không nhắc Anthropic, Claude Code, ngày lưu).
2. Nhờ chụp nhiều góc 3D: câu ghi số ảnh ("muốn xem 3 ảnh của view … Cho phép gửi 3 ảnh này?").
3. Bấm Không: không có ảnh nào được đưa cho trợ lý; trợ lý báo bạn từ chối.

## Phần D. Bộ cài báo phiên bản (chạy bộ cài thật; CI Windows build `AIchatREVIT-Setup-26.12.3[-thu].exe`)

1. Tên file đúng dạng `AIchatREVIT-Setup-26.12.3-thu.exe`. Chạy: tiêu đề cửa sổ **"Cài đặt AIchatREVIT 26.12.3"**.
2. Trang chào có thêm dòng **"Phiên bản 26.12.3, build ngày dd/MM/yyyy"** (ngày hôm CI đóng gói).
3. Máy đang có bản cũ (vd 0.0.1): trang chào thêm dòng **"Đang cài: 0.0.1, sẽ nâng lên 26.12.3"**. Cài lại đúng cùng bản: **không** có dòng "Đang cài…".
4. Trang cuối: **"Đã cài AIchatREVIT 26.12.3"**. Apps & features hiện phiên bản `26.12.3`.
5. Trang Claude Code (chỉ khi máy chưa có): câu "Để dùng AIchatREVIT, máy cần cài Claude Code và đăng nhập tài khoản Claude trả phí." Chuột rê lên nút Chat trên ribbon: cùng câu đó.
6. Trang hướng dẫn `HuongDan.txt`: bước 2 nói màn hình giới thiệu, nút "Bắt đầu" (không còn "Tôi đã hiểu và đồng ý").
7. Bộ cài **thử** không có trang "Dữ liệu add-in gửi cho chủ plugin" (chỉ bản có quản lý thiết bị).

## Phần E. Gỡ liên hệ khỏi Sheet quản lý thiết bị (chỉ khi bạn dùng bản có quản lý thiết bị)

1. Mở Google Sheet "AIchatREVIT — Quản lý thiết bị", trang **Tổng quan**. **Chép ra chỗ khác** tên và số điện thoại ở hai dòng "Tên liên hệ" và "Zalo / số điện thoại" nếu còn cần (việc xoá dòng không hoàn lại được).
2. Vào Apps Script, **dán lại toàn bộ mã máy chủ** mới (`server/apps-script/mot-file/MayChu.js`, hướng dẫn `docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md` mục 3.1), lưu, **triển khai bản mới** của web app (mục 7; link web app giữ nguyên nếu chọn đúng "Quản lý triển khai > sửa").
3. Chạy **Kiểm tra máy chủ**. **Phải thấy:** hai dòng "Trang Tổng quan: đã xóa hẳn dòng ô cũ …" (một dòng cho mỗi ô cũ, kèm số dòng trước khi xoá; thêm "dòng có công thức" nếu dòng đó có công thức); trang Tổng quan **không còn** hai dòng liên hệ, các dòng khác (đặc biệt "Bản mới nhất") **còn đủ giá trị**, chỉ dịch lên.
4. Chạy Kiểm tra máy chủ **lần nữa**: không xoá thêm gì, không có dòng báo mới.
5. Nếu Sheet có công thức hay vùng đặt tên / bảo vệ trỏ tới số dòng của trang Tổng quan: kiểm lại xem còn đúng sau khi các dòng dịch lên.
6. Trên máy có add-in: mở khung chat. **Phải thấy:** liên hệ ở màn hình giới thiệu và ở thẻ "Đã có bản mới … Liên hệ Mr. Truong qua Zalo / số điện thoại: 0344644415 để được hỗ trợ." là liên hệ **ghi sẵn trong add-in**;
   sửa chữ trong Sheet không còn đổi gì ở add-in. Thẻ hết hạn dùng và thẻ chờ duyệt: cùng liên hệ ghi sẵn, tooltip nút kích hoạt nói "mục Giới thiệu trong Cài đặt".
7. Bản có quản lý thiết bị, máy chưa đồng ý bước "Dữ liệu add-in gửi cho chủ plugin": màn hình hiện thêm bước này (Bước 2/2), chưa đồng ý thì chưa gửi được tin (hành vi cũ giữ nguyên); bước này **không** còn câu
   "Nội dung chat vẫn chỉ đi tới Anthropic…" và hỏi lại một lần (số bản bước tăng 1 → 2).
