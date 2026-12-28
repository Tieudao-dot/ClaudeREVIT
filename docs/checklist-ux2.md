# Checklist thử tay: đợt UX 2 (nhánh `rvt/ux2-a`, đợt A: U3, U6, U13, U14, U15; nhánh `rvt/ux2-b`, đợt B: U1, U2, U4, U9, U10, U11)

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
2. Bấm **?**. **Phải thấy:** một bảng "Trợ giúp" hiện ở đầu khung chat với: "5 phút đầu" (3 câu mẫu), "AIchatREVIT làm được", "Claude không làm hoặc
   sẽ hỏi lại", "Phím tắt trong khung chat", "Cần hỗ trợ". Bảng dài thì cuộn được; bấm **Đóng** hoặc bấm **?** lần nữa để đóng.
3. Bấm một câu mẫu. **Phải thấy:** câu đó điền vào ô nhập, bảng đóng lại, **chưa gửi**. Sửa chữ, bấm Gửi: Claude làm như một câu bình thường.
4. Gõ `/giup` (rồi Enter). **Phải thấy:** bảng Trợ giúp mở, ô nhập trống, **không có tin nào** của bạn trong cuộc trò chuyện và Claude không chạy. Thử
   lại với `?` và `/GIUP`.
5. Gõ "giúp tôi với" rồi Enter: gửi bình thường cho Claude.
6. Đổi sang giao diện tối của Revit: bảng đổi màu theo ngay, chữ đọc được.
7. Đọc lại các dòng "AIchatREVIT làm được" và "không làm": **có đúng với những gì bạn biết add-in làm không?** Sai chỗ nào thì ghi lại cho luồng chính sửa chữ.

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
8. **Kiểm lại (đợt B, chủ dự án chốt 15/12/2026):** khi bảng **Cài đặt** hoặc bảng **Trợ giúp** đang mở lúc Claude đang chạy, bấm **Esc** chỉ đóng bảng đó, việc của Claude **không** bị Dừng. Bấm Esc lần nữa (không còn bảng nào mở) mới Dừng. Thử cả hai bảng, và thử khi con trỏ đang ở trong bảng Cài đặt (cửa sổ nổi): nếu Esc không đóng được bảng khi con trỏ nằm trong đó thì ghi lại.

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

## Đợt B (nhánh `rvt/ux2-b`): U1, U2, U4, U9, U10, U11 và ba điểm chủ dự án chốt thêm

Đợt B **chưa chạy trên Revit thật** và **chưa thử với Claude Code thật**. Mọi thứ dưới đây mới được kiểm bằng test tự động. Khoảng 40 phút; mỗi phần làm riêng được.

### Phần F. Xếp hàng tin nhắn khi Claude đang làm (U1)

1. Gửi một việc dài (vd "Tạo lưới trục 5 × 4 bước 6 m"). Trong lúc Claude chạy, gõ "nhớ làm cả cột" rồi bấm **Gửi sau** (hoặc Enter). **Phải thấy:** ô nhập trống, một nhãn "Sẽ gửi sau khi AIchatREVIT xong: nhớ làm cả cột" có nút **Bỏ**.
2. Gõ thêm một tin khác rồi Gửi sau: **Phải thấy** dòng nhắc "Đã có một tin đang chờ gửi…", chữ vẫn ở ô nhập (chỉ chờ được một tin).
3. Đợi Claude xong lượt đầu. **Phải thấy:** tin chờ tự gửi, hiện thành tin của bạn và Claude làm tiếp.
4. Lặp lại, lần này bấm **Bỏ** trên nhãn: chữ trở lại ô nhập, không gửi.
5. Lặp lại, lần này bấm **Dừng** khi còn tin chờ: **Phải thấy** tin chờ không tự gửi, chữ trở lại ô nhập kèm dòng nhắc.
6. Khi Claude hỏi bằng thẻ xác nhận (vd xoá nhiều phần tử), tin chờ không gửi trước khi bạn trả lời thẻ; sau khi bạn bấm xong thẻ và lượt kết thúc thì tin chờ gửi.
7. Để một tin chờ quá 10 phút (Claude làm lâu hoặc đang chờ thẻ): **Phải thấy** tin chờ biến mất khỏi nhãn, chữ về lại ô nhập kèm dòng nhắc. (Chưa kiểm được bằng thời gian thật.)
8. Bật **Xem trước**, gửi một yêu cầu vẽ, trong lúc Claude làm gõ thêm một tin rồi bấm Gửi (vào hàng chờ). Khi lượt xem trước xong: **Phải thấy** thẻ "Sẽ làm / Làm thật" **còn nguyên**, tin chờ **không** tự gửi, chữ trở lại ô nhập kèm dòng "Tin đang chờ chưa gửi vì vừa xem trước. Xem thẻ “Sẽ làm” rồi bấm Gửi lại.". Bấm **Làm thật** vẫn chạy được.
8. Gõ `/giup` lúc Claude đang chạy: bảng Trợ giúp mở, không bị xếp hàng.

### Phần G. Nhãn "Đang chọn N phần tử" (U2)

1. Chọn 3 tường trong Revit. **Phải thấy:** trên ô nhập có nhãn "Đang chọn 3 phần tử: 3 tường (bấm để gửi kèm)". Nhãn đổi theo khi bạn chọn khác (có thể trễ nửa giây; ghi lại nếu trễ lâu), và biến mất khi bỏ chọn hết.
2. Không bấm nhãn, gõ "liệt kê những cái tôi đang chọn" rồi Gửi: Claude **không** được biết phần chọn tự động (nó có thể tự gọi lệnh đọc phần chọn, đó là việc của nó).
3. Bấm nhãn (đổi thành "Sẽ gửi kèm: …"), gõ "làm các tường này cao hơn 3,3 m" rồi Gửi. **Phải thấy:** khung chat chỉ hiện đúng câu bạn gõ; Claude biết đúng các tường đang chọn; nhãn tự về "bấm để gửi kèm".
4. Chọn hơn 200 phần tử rồi bấm nhãn và gửi: Claude chỉ nhận số lượng (không có danh sách mã) và tự dùng lệnh đọc phần đang chọn.
5. Chọn tường: khung chat trống hiện thêm câu gợi ý "Đổi chiều cao các tường đang chọn thành 3,3 m." ở đầu danh sách.
6. Ghi lại nếu: nhãn không hiện, hiện sai loại, làm Revit chậm khi chọn rất nhiều phần tử (vd Ctrl+A trên dự án lớn).

### Phần H. Thẻ "Đã tạo" (U4)

1. Bảo Claude "vẽ tường bao 10 × 8 m ở Level 1, thêm một sàn". Khi xong, **phải thấy** thẻ "Đã tạo: 4 tường, 1 sàn" (đúng số) với nút **Chọn**, **Phóng tới**, **Hoàn tác việc này**, **Đóng**.
2. Bấm **Chọn**: Revit chọn đúng các phần tử vừa tạo. Bỏ chọn, bấm **Phóng tới**: Revit chọn và phóng tới chúng. Thẻ vẫn mở.
3. Bấm **Hoàn tác việc này**: làm như nút Hoàn tác của khung chat (công tắc Hoàn tác tự động còn tắt thì chỉ hiện hướng dẫn bấm Ctrl+Z); sau khi hoàn tác, bấm Chọn thì thẻ báo "Chọn được N trong M phần tử".
4. Gửi tin mới: thẻ biến mất. Lượt chỉ hỏi đáp, không vẽ gì: **không** có thẻ.
5. Ghi lại nếu: số lượng sai loại (vd tấm kính, đố, thẻ ghi chú lọt vào), thẻ hiện sau một lượt bị lỗi giữa chừng, thẻ không hiện khi vẽ nhiều lần, chọn / phóng tới không chạy khi đang ở view khác.

### Phần I. Thẻ "Bắt đầu" (U9)

Cần một máy (hoặc tài khoản Windows) **chưa cài Claude Code hoặc chưa đăng nhập**, và xoá file `%LocalAppData%\AIchatREVIT\settings\getting-started.json` nếu có.

1. Đồng ý các màn hình dữ liệu đầu tiên. **Phải thấy:** thẻ "Bắt đầu với AIchatREVIT" ba dòng (① có dấu ✓; ② đang làm; ③ chờ) kèm câu "Gói Claude Free không dùng được; cần gói Pro, Max hoặc Ultra", và **một** nút lớn ("Cài giúp tôi" hoặc "Đăng nhập" hoặc "Mở Cài đặt"). Dòng nhắc đăng nhập cũ ở đầu khung chat **không** hiện cùng lúc.
2. Bấm nút: cài và đăng nhập như trước (trình duyệt mở). **Phải thấy** chữ tiến trình thay nút, rồi bước ② có ✓ và nút **Thử câu này**.
3. Bấm **Thử câu này**: câu "Liệt kê các tầng của dự án." được gửi như tin thường. Xong lượt: thẻ biến mất và **không hiện lại** khi mở lại Revit.
4. Bấm **Để sau** ở bất kỳ lúc nào: thẻ biến mất; chỗ cài / đăng nhập vẫn trong Cài đặt.
5. Máy đã dùng được từ trước (đã cài, đã đăng nhập): **không** hiện thẻ này.
6. Ghi lại nếu: gói Free (đăng nhập được nhưng không dùng được) hiện đúng nút "Mở Cài đặt"; đóng Revit giữa chừng rồi mở lại thì thẻ còn (khi chưa xong ③).

### Phần J. Câu mẫu có chỗ trống và "Câu của tôi" (U10)

1. Ở file chưa có chat: dưới các câu gợi ý có thêm vài dòng "Vẽ tường bao hình chữ nhật … × … m ở …, cao … m." Bấm một dòng: **phải thấy** hộp nhỏ có các ô Dài, Rộng, Cao (số) và Tầng (chọn từ các tầng thật của dự án, gõ tay được).
2. Điền "15", "7,5", "3,3", chọn tầng, bấm **Điền**: câu hoàn chỉnh hiện trong ô nhập, **chưa gửi**; sửa được.
3. Điền "abc" hoặc "0": hộp báo "Điền số lớn hơn 0…", chưa điền gì.
4. Gửi một câu, rồi bấm dấu **☆** ở đầu tin của bạn: dòng nhắc "Đã lưu vào Câu của tôi." Bấm lại: "Câu này đã có…".
5. Cuộc trò chuyện mới: mục "Câu của tôi" hiện cạnh gợi ý; bấm câu thì điền vào ô nhập (chưa gửi); bấm **Xoá** thì bỏ. Đóng Revit, mở lại: câu vẫn còn.
6. Lưu quá 20 câu: báo đã đủ. Lưu câu dài hơn 500 ký tự: báo không lưu.
7. Ghi lại nếu: danh sách tầng trống hay thiếu tầng; ô tầng không gõ được; hộp bị cắt chữ khi khung chat hẹp hoặc cỡ chữ lớn.

### Phần K. "Việc đã làm" trong lượt (U11)

1. Bảo Claude làm việc có nhiều lệnh (vd dựng nhà một tầng). **Phải thấy:** dưới câu trả lời đang chạy có dòng "Việc đã làm (N bước)" mở sẵn, mỗi lệnh một dòng với tên tiếng Việt: "… Vẽ tường (đang làm)" rồi "✓ Vẽ tường".
2. Khi lệnh báo lỗi, dòng của nó là "✗ … (lệnh báo lỗi)" màu báo lỗi.
3. Xong lượt: danh sách tự gập thành "N bước"; bấm vào để mở lại.
4. Bấm **Dừng** giữa chừng: bước đang dở hiện "■ … (đã dừng)".
5. Lượt có hơn 50 lệnh: chỉ hiện 50 dòng đầu rồi "và N bước nữa".
6. Ghi lại: tên lệnh có đúng tiếng Việt không (lệnh nào còn hiện tên tiếng Anh), dấu ✓ có hiện **đúng lúc** lệnh xong (đây là chỗ chưa thử với Claude Code thật: kết quả lệnh đọc từ luồng JSON), có lệnh nào bị đếm hai lần hay thiếu không.

### Phần L. Ba điểm chủ dự án chốt thêm (15/12/2026)

1. Khi Claude đọc một skill (vd nói "vẽ lưới theo skill lưới trục"): dưới câu trả lời chỉ có dòng **"Đã dùng skill: Tên (Nhãn)"**; **không** còn tin hệ thống "Đang dùng skill vẽ …" chen trước câu trả lời.
2. Lúc Claude đang chạy, bấm nút **Cuộc trò chuyện mới** bằng chuột: **phải thấy** thẻ hỏi lại (cùng thẻ với Ctrl+Shift+N); chọn Huỷ thì việc vẫn chạy, chọn đồng ý thì dừng việc và mở cuộc mới. Khi không có gì chạy, bấm nút là mở ngay, không hỏi.
3. Esc khi Cài đặt hoặc Trợ giúp đang mở: xem mục C.8 ở trên.

Ghi vào cuộc trò chuyện với luồng chính: phần nào đạt, phần nào khác "Phải thấy" (kèm ảnh), và các câu hỏi mở ở phần A.9, C.8, D.6 và các mục "Ghi lại" của đợt B.

## Đợt C (15/12/2026): U12, U16 và hai điểm chốt thêm về đợt B

Chưa chạy trên Revit thật. U8 (Revit "Sẵn sàng / Đang bận") **chưa làm**, xem `docs/ban-giao/ux2-c.md`.

### Phần M. Hết hạn mức: "Tiếp tục việc dở" (U12)

1. Dùng tới khi Claude Code báo hết hạn mức (hoặc nhờ người có tài khoản gần hết hạn mức thử). **Phải thấy:** tin lỗi "Đã hết hạn mức sử dụng của gói Claude … Hạn mức làm mới lúc HH:mm …" (giờ chỉ có khi Claude Code báo giờ) và một thẻ "Claude dừng giữa chừng vì hết hạn mức …" với nút **Tiếp tục việc dở** và **Để sau**.
2. Khi hạn mức đã mở lại, bấm **Tiếp tục việc dở**: khung chat hiện tin "Hãy tiếp tục việc vừa dang dở." như một tin bình thường và Claude làm tiếp. Lệnh đang ghi dở lúc hết hạn mức (nếu có) đã được hoàn tác cả lệnh, nên Claude làm lại từ đầu lệnh đó.
3. Bấm **Để sau**, hoặc gõ tin khác, hoặc Cuộc trò chuyện mới: thẻ biến mất.
4. Lỗi khác (mất mạng, máy chủ bận, chưa đăng nhập, hết tín dụng): **không** hiện thẻ này.
5. Ghi lại: cuộc trò chuyện sau lỗi hạn mức có còn nhớ ngữ cảnh (Claude hiểu "việc vừa dang dở" là việc nào) không; Claude làm tiếp có bị lặp lại việc đã xong không.

### Phần N. Nhiều cuộc trò chuyện mỗi file (U16)

1. Mở một file dự án đã lưu, trò chuyện vài câu, bấm **Cuộc trò chuyện mới**, trò chuyện câu khác. Menu **Lịch sử** có mục **Các cuộc trò chuyện của file này…**: bấm thì mở bảng ở đầu khung chat với một dòng cho cuộc đang mở "(đang mở)" và một dòng mỗi cuộc cũ: tên (lấy từ câu đầu của bạn), ngày giờ, số tin.
2. Gõ chữ vào ô **Tìm theo chữ** (có dấu hay không dấu đều được, vd "tuong" tìm ra "tường"): danh sách lọc theo tên và nội dung các cuộc.
3. Bấm **Mở lại** ở một cuộc cũ: các tin của cuộc đó hiện lên khung chat, cuộc đang mở được cất vào danh sách. Nếu Claude còn nhớ (cùng bản add-in, chưa quá 30 ngày): gõ câu tiếp, Claude hiểu ngữ cảnh. Nếu không: có dòng "Claude không còn nhớ cuộc trò chuyện này …".
4. Bấm **Xuất**: hộp lưu file của Windows (mặc định thư mục Tài liệu), chọn đuôi .md hoặc .txt. Mở file: có tên, ngày, từng tin "Bạn / Claude / Thông báo"; **không** có tên file dự án hay đường dẫn.
5. Bấm **Xoá** ở một cuộc cũ: hỏi lại, đồng ý thì cuộc đó mất khỏi danh sách và khỏi máy. Cuộc đang mở không có nút Mở lại và Xoá.
6. Menu Lịch sử > **Xoá lịch sử của file này** xoá cả các cuộc cũ (lời hỏi có nói rõ). **Xoá toàn bộ lịch sử** xoá hết mọi file.
7. Tắt "Lưu lịch sử trò chuyện": các cuộc cất đi chỉ giữ tới khi đóng Revit (bảng có dòng nhắc). Đóng Revit, mở lại ở file đã lưu: các cuộc cũ vẫn còn.
8. Tạo hơn 20 cuộc cho một file: cuộc cũ nhất bị bỏ, khung chat (hoặc bảng danh sách đang mở) báo "Danh sách đã đầy nên mình bỏ cuộc trò chuyện cũ nhất để nhường chỗ cho cuộc mới."
9. Esc khi bảng đang mở: chỉ đóng bảng, không Dừng việc đang chạy.
10. Ghi lại: bảng có bị cắt chữ khi khung hẹp / cỡ chữ lớn không; ô tìm gõ được không (Revit đôi khi nuốt phím trong ô nhập của khung dockable); thời gian mở bảng khi lịch sử dài.

### Phần O. Hai điểm chốt thêm về đợt B (15/12/2026)

1. Nút **Mẫu câu** ở thanh trên của khung chat (cạnh Trợ giúp): **phải thấy** nó mở khối câu mẫu có chỗ trống và "Câu của tôi" bất cứ lúc nào, kể cả đang giữa cuộc trò chuyện hoặc ô nhập đang có chữ. Điền một mẫu / bấm một câu đã lưu / gửi tin thì khối tự đóng. Khi file không có câu mẫu và chưa lưu câu nào: có dòng giải thích.
2. Bấm **Dừng** khi Claude đã tạo xong vài phần tử: **phải thấy** thẻ **Đã tạo** cho các phần tử của những lệnh đã xong trước khi dừng (lệnh đang dở bị hoàn tác thì không tính). Ghi lại: lệnh đang chạy lúc bấm Dừng mà Revit làm nốt sau đó có làm thẻ thiếu phần tử không (thẻ dựng ngay lúc Dừng).

### Phần P. Đổi tên cuộc trò chuyện và file lịch sử 8 MB (đợt C, chốt 15/12/2026)

1. Menu Lịch sử > **Các cuộc trò chuyện của file này…**: mỗi dòng có nút **Đổi tên**. Bấm: hiện ô nhập có sẵn tên cũ, nút **Lưu tên** / **Bỏ**. Gõ thử quá 60 ký tự: ô **không cho gõ thêm**.
2. Lưu một tên mới: dòng đổi tên, có dòng báo "Đã đổi tên thành…". Gõ tên mới (không dấu cũng được) vào ô **Tìm theo chữ**: cuộc đó hiện ra. Làm với cả cuộc "(đang mở)" và một cuộc cũ.
3. Xoá hết chữ trong ô rồi **Lưu tên**: tên cũ giữ nguyên. Đóng Revit, mở lại file: tên đã đổi còn đó.
4. Đổi tên cuộc đang mở rồi **Cuộc trò chuyện mới**: cuộc vừa cất vẫn mang tên đã đặt. **Mở lại** nó: tên giữ nguyên.
5. Tắt lịch sử (hoặc mở file Revit chưa lưu) rồi mở bảng: nút **Đổi tên** mờ; rê chuột thấy "Lưu file Revit hoặc bật lịch sử để đổi tên". Bật lịch sử / lưu file: nút sáng lại.
6. Ghi lại: ô đổi tên gõ được không trong khung dockable (Revit đôi khi nuốt phím); thử tên có dấu tiếng Việt, tên có dấu cách đầu / cuối, tên trùng cuộc khác.
7. File lịch sử nay tối đa 8 MB (trước là 2 MB): trò chuyện dài với nhiều bảng dán vào không còn mất tin cũ sớm như trước. Ghi lại: thời gian mở lại file có lịch sử rất dài có chậm không.
