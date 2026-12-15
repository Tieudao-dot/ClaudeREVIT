# Checklist thử tay: đợt UX 2 (nhánh `rvt/ux2-a`, đợt A: U3, U6, U13, U14, U15)

Dành cho chủ dự án, làm trên máy Windows có Revit. Không cần biết lập trình. Đợt A **chưa chạy trên Revit thật** và **chưa thử với Claude Code
thật**: mọi thứ dưới đây mới được kiểm bằng test tự động (bên trả lời giả, Revit giả). Thấy gì khác "Phải thấy" thì chụp màn hình khung chat
gửi luồng chính. Thời gian: khoảng 25 phút; mỗi phần làm riêng được. (Các đợt B, C của đợt UX 2 thêm phần của mình vào file này khi làm.)

## Chuẩn bị

- Tải bộ cài của lần chạy CI mới nhất trên nhánh mà luồng chính báo; cách mở file chưa ký số như `HUONG-DAN-THU-GD6.md`.
- Mở Revit, mở một dự án có vài tường, mở khung chat (tab AIchatREVIT, nút **Chat**), đã đăng nhập Claude.

## Phần A. Nút "Cho tôi xem" trên thẻ xác nhận (U3)

1. Chọn trước trong Revit 3 tường bất kỳ. Gõ: "Xoá các phần tử đang chọn". Claude gọi lệnh xoá nên khung chat hiện **thẻ xác nhận**.
2. **Phải thấy:** thẻ có nút **Cho tôi xem** (bên trái, trên dòng nhắc), cùng hai nút Đồng ý / Không.
3. Trong Revit bỏ chọn hết (bấm chỗ trống), rồi bấm **Cho tôi xem** trên thẻ. **Phải thấy:** Revit chọn lại đúng 3 tường và phóng tới chúng;
   dưới nút hiện dòng "Đã chọn 3 phần tử trong Revit."; **thẻ vẫn mở** (chưa xoá gì), nút Đồng ý / Không vẫn bấm được.
4. Bấm **Không**. **Phải thấy:** tường còn nguyên, Claude báo bạn đã từ chối.
5. Lặp lại, lần này bấm Cho tôi xem rồi **Đồng ý**: 3 tường bị xoá, bấm Ctrl+Z trong Revit thì quay lại.
6. Chọn nhiều hơn 500 phần tử (vd Ctrl+A trên dự án lớn), bảo Claude "xoá các phần tử đang chọn": **Phải thấy** thẻ báo "Đã chọn 500 phần tử
   (trong N phần tử, chỉ chọn 500 phần tử đầu)" và Revit không đơ.
7. **Thẻ không có phần tử có sẵn** (vd Claude vẽ tường mới trong lượt "dựng cả nhà", thẻ kế hoạch): **Phải thấy** thẻ **không** có nút Cho tôi xem.
8. Thẻ đang mở: kéo khung chat hẹp hết cỡ; nút xuống dòng, không che chữ. Dùng Tab + Enter/Space trên nút Cho tôi xem: chạy như bấm chuột.
9. Không xác minh được (ghi lại nếu khác): phóng tới phần tử ở view không thấy phần tử đó (Revit có thể đổi sang view khác hay không); khi đó
   lựa chọn vẫn phải còn.

## Phần B. Trợ giúp trong khung chat (U6)

1. **Phải thấy:** thanh trên cùng khung chat có nút **?** (cạnh Cuộc trò chuyện mới). Di chuột vào: gợi ý nói cũng mở được bằng /giup.
2. Bấm **?**. **Phải thấy:** một bảng "Trợ giúp" hiện ở đầu khung chat với: "5 phút đầu" (3 câu mẫu), "Claude làm được", "Claude không làm hoặc
   sẽ hỏi lại", "Phím tắt trong khung chat", "Cần hỗ trợ". Bảng dài thì cuộn được; bấm **Đóng** hoặc bấm **?** lần nữa để đóng.
3. Bấm một câu mẫu. **Phải thấy:** câu đó điền vào ô nhập, bảng đóng lại, **chưa gửi**. Sửa chữ, bấm Gửi: Claude làm như một câu bình thường.
4. Gõ `/giup` (rồi Enter). **Phải thấy:** bảng Trợ giúp mở, ô nhập trống, **không có tin nào** của bạn trong cuộc trò chuyện và Claude không chạy. Thử
   lại với `?` và `/GIUP`.
5. Gõ "giúp tôi với" rồi Enter: gửi bình thường cho Claude.
6. Đổi sang giao diện tối của Revit: bảng đổi màu theo ngay, chữ đọc được.
7. Đọc lại các dòng "Claude làm được" và "không làm": **có đúng với những gì bạn biết add-in làm không?** Sai chỗ nào thì ghi lại cho luồng chính sửa chữ.

## Phần C. Phím tắt (U13)

1. Gửi một câu cho Claude làm việc lâu (vd "Tạo lưới trục 5 × 4 bước 6 m"). Trong lúc Claude đang chạy, bấm **Esc** (con trỏ đang ở khung chat).
   **Phải thấy:** việc dừng như bấm nút Dừng, khung chat báo "đã dừng".
2. Lượt xong. Bấm **Esc** khi không có gì chạy: không có gì xảy ra. Khi gợi ý skill đang mở (gõ `/`), Esc chỉ đóng gợi ý.
3. Khi có thẻ xác nhận đang mở, bấm Esc: thẻ đóng như bấm **Không** (như trước đây), việc của Claude **không** bị Dừng.
4. Ô nhập đang trống, bấm **mũi tên lên**. **Phải thấy:** câu bạn gửi trước điền lại vào ô nhập (không tự gửi). Ô nhập có chữ rồi: mũi tên lên di chuyển con
   trỏ như thường.
5. Bấm **Ctrl+Shift+N** khi không chạy gì: cuộc trò chuyện mới. Khi Claude đang chạy: **hiện thẻ hỏi** "Dừng và bắt đầu mới" hay Huỷ; chọn Huỷ thì việc vẫn chạy.
6. Mở khung chat bằng bàn phím: trong Revit vào View, User Interface, Keyboard Shortcuts, tự gán phím cho nút AIchatREVIT (add-in không tự gán).
7. Các phím chỉ chạy khi con trỏ đang ở trong khung chat: bấm Esc khi đang vẽ trong Revit thì **không** Dừng Claude.
8. Cần ghi lại nếu có: Esc trong bảng **Cài đặt** (cửa sổ nổi) có Dừng việc đang chạy không (không nên).

## Phần D. Cỡ chữ A− / A+ (U14)

1. Mở **Cài đặt**. **Phải thấy:** mục **Cỡ chữ** với nút **A−**, số phần trăm (100%), nút **A+**.
2. Bấm **A+** nhiều lần. **Phải thấy:** chữ toàn khung chat to dần qua 115%, 130%, 150%; tới 150% nút A+ tắt. Tin nhắn, ô nhập, nút, thẻ, bảng Cài đặt
   đều đổi; không chỗ nào bị cắt chữ hay chồng nhau (chụp ảnh nếu có). Bấm **A−** về 85% thì ngược lại.
3. Đưa chuột vào khung chat, giữ **Ctrl** và lăn chuột: đổi một mức mỗi nấc; **Ctrl+0** về 100%. Lăn chuột không giữ Ctrl thì cuộn tin nhắn như thường.
4. Đóng Revit, mở lại: cỡ chữ **giữ nguyên** mức bạn chọn lần trước.
5. Đổi giao diện sáng / tối của Revit khi đang ở 130%: màu đổi, cỡ chữ giữ nguyên.
6. Kéo khung chat nổi sang **màn hình thứ hai có DPI khác** (150% rồi 100%): chữ có nhoè hay cắt không (ghi lại).

## Phần E. "Đã dùng skill" dưới câu trả lời (U15)

1. Bật một skill (mục **Skill vẽ**). Gõ `/` chọn skill đó rồi mô tả việc, hoặc gửi câu để Claude tự chọn skill.
2. **Phải thấy:** khi Claude đọc skill, trong cuộc trò chuyện vẫn có dòng "Đang dùng skill vẽ …" (như trước) và **dưới câu trả lời** có dòng
   "Đã dùng skill: **Tên skill (Default)**" (nhãn Default / You / Admin theo skill).
3. Bấm tên skill. **Phải thấy:** mở hộp xem nội dung skill (chỉ xem). Skill Admin chưa xem / chưa bật thì mở hộp xem trước của skill Admin, không bật gì.
4. Lượt không dùng skill nào: **không** có dòng "Đã dùng skill". Xoá skill rồi bấm lại tên đó ở lượt cũ: không báo lỗi, không mở gì.

## Báo lại

Ghi vào cuộc trò chuyện với luồng chính: phần nào đạt, phần nào khác "Phải thấy" (kèm ảnh), và các câu hỏi mở ở phần A.9, C.8, D.6.
