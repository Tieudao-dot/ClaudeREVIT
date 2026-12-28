# Đề xuất nâng cấp trải nghiệm người dùng (UX) cho AIchatREVIT

*15/12/2026. Chỉ đọc mã và tài liệu trên nhánh `rvt/ci-cai-thien-test`; không viết mã, không chạy Claude Code thật, không chạy trên Revit thật. Mọi nhận xét "hôm nay người dùng gặp gì" là suy ra từ mã và chữ giao diện, chưa phải quan sát trên máy thật.*

## 1. Tóm tắt

1. Đã có khá nhiều: nút Cài đặt, Kiểm tra hệ thống, gói báo lỗi, lời chào, tiến độ "Đang làm 12/40" kèm Dừng, thẻ xác nhận trong khung chat, Xem trước, nút Hoàn tác, lịch sử theo file, gợi ý câu theo tình trạng mô hình, gõ `/` gọi skill. Phần lớn chỗ còn vướng nằm ở **lúc Claude đang chạy** và **sau khi Claude chạy xong**.
2. Phát hiện chính trong mã: **khi Claude đang làm, ô Gửi bị khoá** (người dùng không gõ nối tiếp được); khung chat **không biết phần đang chọn trong Revit**; **không có nút "Cho tôi xem" trước khi đồng ý xoá / sửa**; **không có chỗ xem "Claude làm được gì"**; khi xong việc mà đang ở cửa sổ khác thì **không có tín hiệu**.
3. Nhiều ý đã nằm trong kế hoạch chưa duyệt (`ke-hoach.md` UX-3 đến UX-8; `ke-hoach-lenh-ve.md` đợt 4 có `ask_user`, `focus_elements`). Tớ **không lặp lại** chúng, chỉ ghi "đã có" và thêm phần mới. Điểm mới đáng kể: làm các nút "Chọn / Phóng tới / Cho tôi xem" **ở phía add-in, không thêm lệnh MCP**, nên không tốn ngân sách `tools/list`.
4. **Không ý nào dưới đây thêm lệnh MCP.** Ngân sách nạp hết còn dư ~3 100 ký tự (106 878 / 110 000) được giữ cho đợt lệnh vẽ.
5. Gói "Làm ngay" gồm 7 ý, ước **khoảng 12 đến 16 lượt agent**; ý lợi lớn nhất là xếp hàng tin nhắn, chip phần đang chọn, nút "Cho tôi xem" trước khi duyệt, và nút "Báo kết quả chưa đúng".

## 2. Bảng đề xuất (18 ý)

Ghi chú: "Công sức" tính theo lượt agent (một agent viết, kèm test; chưa tính bước test độc lập và gộp). "Ngân sách" là ngân sách `tools/list`. "Trùng" là trùng kế hoạch cũ.

| Mã | Tên ngắn | Lợi | Công sức | Rủi ro | Ngân sách | Trùng kế hoạch cũ |
| --- | --- | --- | --- | --- | --- | --- |
| U1 | Xếp hàng tin nhắn khi Claude đang làm | Cao | Vừa (2 đến 3) | Vừa | Không | Không |
| U2 | Chip "Đang chọn N phần tử" | Cao | Vừa (2 đến 3) | Thấp | Không | Một phần: `ke-hoach.md` UX-7 |
| U3 | Nút "Cho tôi xem" trên thẻ xác nhận | Cao | Nhỏ đến vừa (2) | Thấp | Không | Không |
| U4 | Thẻ "Đã tạo" làm ở phía add-in | Cao | Vừa (2 đến 3) | Thấp | **Không** (khác `focus_elements`) | Một phần: UX-4; `ke-hoach-lenh-ve.md` đợt 4 |
| U5 | Nút "Báo kết quả chưa đúng" một chạm | Cao | Nhỏ (1 đến 2) | Thấp | Không | Một phần: BV-0 |
| U6 | Trợ giúp ngay trong khung chat ("Claude làm được gì") | Cao | Nhỏ đến vừa (2) | Thấp | Không | Không |
| U7 | Thông báo khi xong (nháy thanh tác vụ, âm tuỳ chọn) | Vừa | Nhỏ (1 đến 2) | Thấp | Không | Không |
| U8 | Cho Revit "Sẵn sàng / Đang bận" hiện trước khi gửi | Vừa | Vừa (2 đến 3) | Vừa | Không | Không |
| U9 | Thiết lập lần đầu theo 3 bước có đánh dấu | Cao | Vừa (2 đến 3) | Thấp | Không | Bổ sung UX-1, UX-5 |
| U10 | Mẫu câu điền chỗ trống + "Câu của tôi" | Vừa | Vừa (2 đến 3) | Thấp | Không | Bổ sung UX-5 và gợi ý hiện có |
| U11 | Danh sách việc đã làm trong lượt (tick từng bước) | Vừa | Vừa (2) | Thấp | Không | Bổ sung UX-3 |
| U12 | Hết hạn mức: hiện giờ mở lại và nút "Tiếp tục" | Vừa | Nhỏ đến vừa (2) | Vừa | Không | Bổ sung UX-8 |
| U13 | Phím tắt trong khung chat | Vừa | Nhỏ (1) | Thấp | Không | Không |
| U14 | Cỡ chữ khung chat (A− / A+) | Vừa | Nhỏ (1 đến 2) | Thấp | Không | Không |
| U15 | Hiện "Đã dùng skill: …" dưới câu trả lời | Thấp | Nhỏ (1) | Thấp | Không | Không |
| U16 | Nhiều cuộc trò chuyện mỗi file, đặt tên, tìm, xuất | Vừa | Lớn (4 đến 6) | Vừa | Không | Không |
| U17 | Giao diện tiếng Anh (chọn ngôn ngữ) | Thấp đến Vừa | Lớn (5 đến 8) | Vừa | Không | Không |
| U18 | Xem trước bằng hình ngay trong Revit | Cao | Lớn (6+) | Cao | Không | Không |

Ba điểm cần nói thẳng: ngoài các ý trên, **đính ảnh phác thảo** (`ke-hoach.md` UX-10) và **giữ tiến trình Claude Code sống** (UX-9) vẫn là việc lớn đã có trong kế hoạch cũ, tớ không đề xuất lại. Việc **tự cập nhật bản mới** không làm được lúc này (mục 6).

## 3. Chi tiết từng ý

### U1. Xếp hàng tin nhắn khi Claude đang làm
- **Hôm nay:** trong mã (`ChatViewModel.CanSend`), tin chỉ gửi được khi Claude *không* chạy. Ví dụ: Claude đang dựng nhà 40 bước, cậu nhớ ra "nhớ làm cửa sổ luôn" nhưng không gõ được để gửi; chỉ bấm Dừng (mất việc đang làm) hoặc chờ.
- **Sau khi làm:** vẫn gõ được lúc Claude chạy. Bấm Gửi thì hiện chip "Sẽ gửi sau khi Claude xong: …" (có nút bỏ); Claude xong lượt thì tự gửi. Một hàng chờ tối đa 1 tin để khỏi chồng chéo.
- **Rủi ro:** vừa. Phải chắc thẻ xác nhận và nút Dừng không làm tin chờ bị gửi nhầm (Dừng thì huỷ tin chờ, hỏi lại). Không đụng cổng an toàn.
- **Ngân sách:** không (chỉ phía khung chat).

### U2. Chip "Đang chọn N phần tử"
- **Hôm nay:** Claude không biết cậu đang chọn gì. Cậu chọn 3 tường rồi gõ "làm cao hơn", Claude phải tự gọi `get_selection` (có lệnh này nhưng không ai dặn dùng, và người dùng không biết có thể nói "những cái đang chọn"). Gợi ý câu có "phần tử đang chọn" nhưng không biết có chọn hay chưa.
- **Sau khi làm:** trên ô nhập hiện chip "Đang chọn 3 tường, 1 cửa" cập nhật theo Revit. Khi có chọn, lượt gửi đi kèm một câu bối cảnh ngắn của chính add-in ("Người dùng đang chọn các phần tử có id …") nếu cậu để chip bật; tắt chip thì không gửi. Câu gợi ý đổi theo phần chọn (vd "Đổi cao các tường đang chọn").
- **Đã có ở `ke-hoach.md` UX-7** (chip và tích để dùng làm ngữ cảnh). Bổ sung: (a) cập nhật bằng sự kiện chọn của Revit chứ không hỏi liên tục; (b) chip bấm vào xem được danh sách loại; (c) sau lệnh vẽ, phần chọn mới chuyển thành chip để nối tiếp ("làm tiếp với những cái này").
- **Rủi ro:** thấp. Id phần tử là dữ liệu cục bộ của add-in, không phải chữ từ máy chủ. Phải khống chế độ dài (ví dụ chỉ gửi tối đa 200 id, còn lại gửi số lượng).

### U3. Nút "Cho tôi xem" trên thẻ xác nhận
- **Hôm nay:** thẻ hỏi "Xoá 12 phần tử? Đồng ý / Không", nhưng cậu không biết 12 phần tử đó là cái nào. Phải bấm Không rồi tự đi tìm. Dễ bấm Đồng ý bừa hoặc bấm Không oan.
- **Sau khi làm:** thẻ có nút **Cho tôi xem**: Revit chọn và phóng tới đúng các phần tử đó (không đổi mô hình), thẻ vẫn mở để cậu bấm Đồng ý / Không. Dùng được cả cho thẻ kế hoạch của `run_steps` khi có danh sách id.
- **Rủi ro:** thấp. Chọn và phóng tới không ghi mô hình; làm trên luồng chính qua hàng đợi sẵn có. Cần xem lại thẻ xác nhận hiện có giữ danh sách id hay chỉ số lượng; nếu chỉ có số lượng thì thêm id vào thẻ (nhỏ).
- **Ngân sách:** không. Không thêm lệnh MCP.

### U4. Thẻ "Đã tạo" làm ở phía add-in
- **Hôm nay:** sau khi vẽ xong, cậu chỉ thấy lời Claude kể. Muốn biết tường nào vừa tạo thì phải đi tìm trong Revit. (Trong mã chưa thấy thẻ "Đã tạo", tớ đã tìm chữ này.)
- **Sau khi làm:** thẻ gọn dưới câu trả lời: "Đã tạo: 12 tường, 1 sàn, 3 cửa" với nút **Chọn**, **Phóng tới**, **Hoàn tác việc này**. Số liệu lấy từ kết quả lệnh mà add-in đã nhận (id, loại).
- **Đã có ở `ke-hoach.md` UX-4** và (dưới dạng lệnh MCP `focus_elements`, `open_view`) ở `ke-hoach-lenh-ve.md` đợt 4. **Điểm mới:** làm bằng nút của add-in thay vì lệnh MCP, nên **tiết kiệm ngân sách `tools/list`** cho các lệnh vẽ; lệnh `focus_elements` chỉ còn cần nếu muốn *Claude* tự phóng tới (ít cần).
- **Rủi ro:** thấp. Nút Hoàn tác phải dùng đúng cơ chế sẵn có (thanh Hoàn tác).

### U5. Nút "Báo kết quả chưa đúng" một chạm
- **Hôm nay:** muốn báo "Claude vẽ sai" cậu phải nhớ Cài đặt › Xuất gói báo lỗi, rồi tự chụp màn hình, tự soạn lời. Khách thường bỏ qua, chủ dự án mất ví dụ thật.
- **Sau khi làm:** mỗi câu trả lời có hai nút nhỏ "Đúng ý" / "Chưa đúng". "Chưa đúng" mở ô một dòng "Chỗ nào chưa đúng?" rồi tạo gói ví dụ (câu đã gõ chỉ khi tích, nhật ký lệnh của lượt, đã che thông tin) để khách tự gửi. Không tự gửi đi đâu.
- **Đã có:** gói báo lỗi và BV-0 "Xuất gói ví dụ" trong `ke-hoach.md`. Bổ sung: nút một chạm gắn đúng lượt, kèm câu mô tả của khách, để chủ dự án có bằng chứng thật nhanh.
- **Rủi ro:** thấp, nhưng liên quan quyền riêng tư (câu gõ). Đi cùng câu hỏi Q4 của `ke-hoach.md`.

### U6. Trợ giúp ngay trong khung chat
- **Hôm nay:** không có trợ giúp trong khung chat (tìm trong chữ giao diện không thấy "Hướng dẫn" hay "Trợ giúp"). Khách không biết Claude **làm được gì** (16 + lệnh) và **không làm được gì** (chạy macro, xoá không hỏi…), nên gõ thử rồi bối rối.
- **Sau khi làm:** nút "?" ở đầu khung chat mở một bảng chữ tĩnh: "5 phút đầu" (3 ví dụ bấm là điền sẵn vào ô), "Claude làm được: …" theo nhóm (dựng, sửa, bản vẽ, xuất), "Claude không làm được / sẽ hỏi lại: …", "Phím tắt", "Liên hệ hỗ trợ". Thêm lệnh gõ `/giup` hoặc `?` ở ô nhập mở cùng bảng.
- **Rủi ro:** thấp (chữ tĩnh, thuộc `ChatTexts`). Chữ cần chủ dự án duyệt. Phải giữ khớp với khả năng thật mỗi khi thêm lệnh (thêm một dòng vào checklist đợt).
- **Ngân sách:** không (chữ tĩnh, không phải mô tả lệnh).

### U7. Thông báo khi Claude xong
- **Hôm nay:** việc dài (vài phút) mà cậu chuyển sang cửa sổ khác hay thu nhỏ Revit, không có tín hiệu khi xong. Cậu phải quay lại kiểm.
- **Sau khi làm:** khi lượt xong (hoặc cần cậu bấm thẻ xác nhận) mà cửa sổ Revit không ở phía trước, thanh tác vụ nháy một lần; tuỳ chọn âm "ting" nhẹ trong Cài đặt (mặc định tắt).
- **Rủi ro:** thấp. Nháy thanh tác vụ cần gọi hàm Windows (`FlashWindowEx`, user32). Cần kiểm các test tĩnh đang giới hạn P/Invoke (hiện chỉ ghi rõ cho mã Skill vẽ), có thể phải thêm một ngoại lệ có lý do. Âm thanh dùng `System.Media.SystemSounds`, không cần P/Invoke.

### U8. Cho biết "Revit đang bận" trước khi gửi
- **Hôm nay:** nếu cậu đang trong chế độ Sửa (vd đang vẽ phác tường), mở hộp thoại, hay ở family editor, Claude gọi lệnh rồi **chờ tới 60 giây** mới báo "Revit đang bận" (theo quy tắc kỹ thuật). Cậu tưởng treo.
- **Sau khi làm:** vạch nhỏ trên khung chat: "Revit sẵn sàng" / "Revit đang trong lệnh khác — nhấn Esc hoặc Hoàn thành lệnh để Claude làm được". Cập nhật định kỳ qua hàng đợi sẵn có. Khi bấm Gửi mà Revit bận thì nhắc ngay thay vì chờ 60 giây.
- **Rủi ro:** vừa. Revit API khó biết chính xác "đang trong lệnh" ở mọi trường hợp (nhất là hộp thoại modal). Chỉ nên hiện khi chắc, không chặn Gửi, chỉ nhắc.

### U9. Thiết lập lần đầu theo 3 bước có đánh dấu
- **Hôm nay:** lần đầu khách gặp màn hình quyền riêng tư rồi hàng nhắc ("Chưa cài Claude Code… Bấm Đăng nhập"). Cậu đã kẹt hai lần ở chặng này. Các bước nằm rải ở nhiều chỗ (chào, đồng ý dữ liệu, Cài đặt, đăng nhập, câu thử).
- **Sau khi làm:** một thẻ duy nhất "Bắt đầu: ① Đồng ý dữ liệu ② Cài và đăng nhập Claude ③ Thử một câu" với dấu tick xanh bước nào xong, bước đang làm có nút lớn duy nhất ("Cài giúp tôi", "Đăng nhập", "Thử câu này"). Có dòng "Gói Claude Free không dùng được; cần Pro / Max / Ultra" ngay bước ②, để khách trả phí biết trước. Bước ③ gửi sẵn câu an toàn chỉ đọc ("Liệt kê các tầng của dự án").
- **Đã có:** UX-1 (rà và thử tự động chặng cài), UX-5 (màn hình rỗng) trong `ke-hoach.md`. Bổ sung: gom thành **một thẻ tuần tự** và có câu thử đầu tiên chắc chắn thành công.
- **Rủi ro:** thấp. Phần khó là đúng trạng thái (đã có lớp kiểm tài khoản). Chữ cần duyệt.

### U10. Mẫu câu điền chỗ trống và "Câu của tôi"
- **Hôm nay:** câu gợi ý là câu hoàn chỉnh với số cố định ("tường bao 12 × 8 m"); khách phải tự sửa số trong ô chữ. Câu hay dùng không lưu được (có "Làm lại câu trước" nhưng chỉ một câu).
- **Sau khi làm:** (a) một số câu mẫu có "chỗ trống": bấm thì hiện hộp nhỏ với 2 đến 3 ô số (dài, rộng, cao, tên tầng chọn từ danh sách tầng thật), bấm Điền thì ghép thành câu rồi điền vào ô nhập (vẫn chưa gửi). (b) Bấm dấu sao trên câu đã gửi để lưu vào "Câu của tôi" (tối đa 20), lần sau hiện cạnh gợi ý.
- **Rủi ro:** thấp. Con số trong ô chỉ điền vào ô nhập, khách còn sửa được; không đổi quy tắc an toàn.

### U11. Danh sách việc đã làm trong lượt (tick từng bước)
- **Hôm nay:** dòng trạng thái chỉ hiện "Claude đang dùng lệnh …" một lúc rồi chuyển lệnh khác. Lượt dài thì cậu không biết đã xong những gì.
- **Sau khi làm:** dưới câu trả lời đang chạy có danh sách gập "Việc đã làm: ✓ Đọc tầng ✓ Vẽ 4 tường ⏳ Vẽ sàn …" dùng tên tiếng Việt của lệnh đã có sẵn (`ToolNames`). Xong lượt thì gập lại thành "7 bước".
- **Đã có:** UX-3 (tiến độ "Bước 3/7") trong `ke-hoach.md`. Bổ sung: danh sách bước đã xong, không chỉ bước hiện tại.
- **Rủi ro:** thấp. Dữ liệu đã có trong luồng JSON add-in đọc.

### U12. Hết hạn mức: hiện giờ mở lại và nút "Tiếp tục"
- **Hôm nay:** đã có dòng nhắc sắp hết hạn mức và câu báo lỗi hết hạn mức. Nhưng việc dựng nhà đang dở thì cậu không biết bao giờ làm tiếp được và phải tự gõ lại yêu cầu.
- **Sau khi làm:** khi Claude Code báo hết hạn mức, thẻ lỗi nói "Hạn mức sẽ mở lại lúc 17:30" (nếu luồng JSON có giờ; không có thì bỏ dòng này) và nút **Tiếp tục việc dở** gửi lại câu "Hãy tiếp tục việc vừa dang dở" vào cùng phiên.
- **Đã có:** UX-8 (lỗi dễ hiểu, nút Thử lại) trong `ke-hoach.md`. Bổ sung: giờ mở lại và "Tiếp tục".
- **Rủi ro:** vừa. Chưa chắc luồng JSON có giờ mở lại; cần đối chiếu tài liệu Claude Code trước khi hứa. Phải xử lý Claude dang dở một lệnh ghi (đã có cơ chế hoàn tác cả lệnh).

### U13. Phím tắt trong khung chat
- **Hôm nay:** chỉ có Enter gửi, Shift+Enter xuống dòng (và không có phím nào khác). Người dùng Revit quen phím tắt.
- **Sau khi làm:** `Esc` = Dừng (khi đang chạy), `↑` trong ô nhập trống = gọi lại câu trước để sửa, `Ctrl+Shift+N` = cuộc trò chuyện mới (có hỏi nếu đang chạy). Ghi trong bảng trợ giúp U6. Phím mở khung chat từ bàn phím: hướng dẫn khách tự gán trong Revit (Tab View › User Interface › Keyboard Shortcuts) cho nút trên ribbon, add-in không tự gán vì Revit không cho đặt phím tắt tự động.
- **Rủi ro:** thấp. Cần tránh đè phím Revit khi con trỏ không ở ô nhập.

### U14. Cỡ chữ khung chat (A− / A+)
- **Hôm nay:** cỡ chữ lấy từ theme theo Revit, không chỉnh được. Màn hình 4K hoặc người lớn tuổi thấy nhỏ; màn nhỏ thì muốn nhỏ hơn.
- **Sau khi làm:** hai nút A− / A+ trong Cài đặt (và Ctrl + lăn chuột trong khung chat), 3 đến 5 mức, nhớ cho lần sau. Vẫn đọc từ file theme duy nhất (hệ số nhân), không viết cứng màu hay cỡ.
- **Rủi ro:** thấp. Phải chụp lại ảnh giao diện ở các mức để kiểm không cắt chữ.

### U15. Hiện "Đã dùng skill: …" dưới câu trả lời
- **Hôm nay:** Claude có thể đọc skill (`read_skill`) nhưng cậu không biết có dùng skill nào không, nên khó hiểu vì sao bản vẽ ra thế này và cũng không biết skill nào hợp.
- **Sau khi làm:** dưới câu trả lời có chữ nhỏ "Đã dùng skill: Nhà phố (Default)". Bấm vào mở skill đó. Add-in thấy lệnh `read_skill` trong luồng nên không cần Claude làm gì thêm.
- **Rủi ro:** thấp.

### U16. Nhiều cuộc trò chuyện mỗi file, đặt tên, tìm, xuất
- **Hôm nay:** mỗi file dự án chỉ có **một** cuộc trò chuyện (tối đa 200 tin, 2 MB). "Cuộc trò chuyện mới" xoá cái cũ khỏi màn hình; muốn xem lại hay chép lại thì mất. Không có tìm kiếm và không xuất ra file.
- **Sau khi làm:** danh sách "Các cuộc trò chuyện của file này" (tên tự đặt từ câu đầu, có ngày), mở lại một cuộc cũ, tìm theo chữ, xuất một cuộc ra file `.md` / `.txt`, xoá từng cuộc.
- **Rủi ro:** vừa. Phải giữ quy tắc riêng tư (đã có tắt lưu lịch sử và xoá). Claude chỉ nhớ phiên đang mở; mở lại cuộc cũ phải nói rõ "Claude không còn nhớ cuộc này", hay nối phiên bằng `--resume` nếu còn.
- **Ghi chú:** lợi ở người hay quay lại một dự án. Không gấp.

### U17. Giao diện tiếng Anh
- **Hôm nay:** toàn bộ chữ giao diện là tiếng Việt cố định trong mã (`ChatTexts`). Claude đã trả lời theo ngôn ngữ người dùng gõ nên phần trò chuyện dùng được tiếng Anh; chỉ nút và thông báo là tiếng Việt.
- **Sau khi làm:** Cài đặt có "Ngôn ngữ giao diện: Tiếng Việt / English"; toàn bộ chữ lấy từ bảng ngôn ngữ.
- **Rủi ro:** vừa, và đổi cách tổ chức chữ (chuyển hằng số sang bảng ngôn ngữ; khoảng hàng trăm chuỗi). Quy tắc dự án hiện ghi "chữ giao diện cho khách là tiếng Việt": đổi điều này là chủ dự án quyết (câu hỏi Q-C). Nếu khách chỉ ở Việt Nam thì nên để sau.

### U18. Xem trước bằng hình ngay trong Revit
- **Hôm nay:** "Xem trước" hiện danh sách việc sẽ làm bằng chữ. Người làm bản vẽ muốn *thấy* tường sẽ nằm đâu.
- **Sau khi làm:** tường, sàn dự định hiện bằng nét mờ trong view đang mở trước khi cậu bấm "Làm thật".
- **Rủi ro:** cao. Revit không có cách đơn giản vẽ hình tạm thời nằm ngoài mô hình cho mọi loại phần tử (dùng đồ hoạ tạm cần API riêng như `DirectContext3D`, khác nhau giữa các đời Revit, dễ lỗi trên .NET Framework 4.8 và .NET 8/10). Cách thay rẻ hơn: U3 và U4 (chọn và phóng tới). Đề nghị chỉ làm sau khi có khảo sát riêng.

## 4. Ba gói

### Gói 1. Làm ngay, rẻ, lợi lớn (7 ý, ước 12 đến 16 lượt)
| Ý | Lượt |
| --- | --- |
| U3 Nút "Cho tôi xem" trên thẻ xác nhận | 2 |
| U5 Nút "Báo kết quả chưa đúng" | 1 đến 2 |
| U6 Trợ giúp trong khung chat | 2 |
| U7 Thông báo khi xong | 1 đến 2 |
| U13 Phím tắt | 1 |
| U14 Cỡ chữ A− / A+ | 1 đến 2 |
| U15 "Đã dùng skill" | 1 |
| Cộng | khoảng 9 đến 12 |

Kèm: một lượt gộp và một lượt test độc lập cho cả gói (ước 3 đến 4). **Tổng gói khoảng 12 đến 16 lượt**, ít chạm lõi, ít nguy cơ.

Ba ý lợi lớn nhất của chính gói này: U3, U5, U6.

### Gói 2. Đáng làm tiếp (6 ý, ước 14 đến 20 lượt)
| Ý | Lượt |
| --- | --- |
| U1 Xếp hàng tin nhắn | 2 đến 3 |
| U2 Chip "Đang chọn N phần tử" | 2 đến 3 |
| U4 Thẻ "Đã tạo" ở phía add-in | 2 đến 3 |
| U9 Thiết lập lần đầu 3 bước | 2 đến 3 |
| U10 Mẫu điền chỗ trống + Câu của tôi | 2 đến 3 |
| U11 Danh sách việc đã làm | 2 |
| Cộng | khoảng 12 đến 17 (cộng gộp và test: 14 đến 20) |

Lý do để sau gói 1: U1, U2, U4 chạm vào luồng gửi tin và vòng đời lượt chat (đụng nhiều chỗ, cần test kỹ); U9 nên làm sau khi có kết quả thử chặng cài thật (UX-1 trong kế hoạch cũ).

### Gói 3. Để sau (5 ý, ước 20+ lượt)
| Ý | Lượt |
| --- | --- |
| U8 Cho biết Revit bận trước khi gửi (cần khảo sát API) | 2 đến 3 |
| U12 Hết hạn mức: giờ mở lại, "Tiếp tục" (cần đối chiếu luồng JSON) | 2 |
| U16 Nhiều cuộc trò chuyện mỗi file | 4 đến 6 |
| U17 Giao diện tiếng Anh (chờ chủ dự án quyết) | 5 đến 8 |
| U18 Xem trước bằng hình (cần khảo sát riêng) | 6+ |
| Cộng | khoảng 19 đến 25+ |

## 5. Con số chờ chủ dự án duyệt

Đây là các con số khách sẽ gặp. Theo quy tắc dự án, hỏi cậu **trước** khi đưa vào mã.

| Số | Ý | Khách thấy | Đề xuất và lý do |
| --- | --- | --- | --- |
| Hàng chờ tin: 1 tin | U1 | chip "Sẽ gửi sau khi xong" | 1: đủ cho "nhớ ra thêm một việc", khó chồng chéo |
| Số id phần tử gửi kèm bối cảnh chọn: tối đa 200, quá thì chỉ gửi số lượng | U2 | tin gửi Claude | 200: đủ cho phần chọn thông thường, không làm lời dài |
| Thời gian chờ tin chờ trước khi tự bỏ: 10 phút | U1 | tin chờ biến mất | 10 phút: tránh gửi muộn bất ngờ |
| Số lần hiện thẻ "Cho tôi xem" cho kế hoạch dài: tối đa 500 phần tử chọn một lần | U3 | Revit chọn nhiều | 500: ngang tầm một lượt dựng nhà, không treo |
| "Câu của tôi" tối đa 20 câu, mỗi câu tối đa 500 ký tự | U10 | danh sách câu lưu | 20 và 500 |
| Cỡ chữ: 5 mức (85, 100, 115, 130, 150 phần trăm) | U14 | A− / A+ | 5 mức như trên |
| Nháy thanh tác vụ khi xong: chỉ khi lượt chạy từ 20 giây trở lên | U7 | nháy | 20 giây: việc ngắn không cần báo |
| Âm báo xong: mặc định tắt | U7 | không có tiếng | tắt: tránh làm phiền văn phòng |
| Bảng "Việc đã làm" tối đa 50 dòng trước khi gộp "và N bước nữa" | U11 | danh sách bước | 50 |
| Số lượng cuộc trò chuyện lưu mỗi file: 20 (nếu làm U16) | U16 | danh sách cuộc | 20, mỗi cuộc 200 tin như cũ |

Mọi lời văn mới (nút, thẻ, bảng trợ giúp, "Báo chưa đúng") cũng chờ cậu duyệt trong bảng lời văn của bản kế tiếp.

## 6. Câu hỏi cho chủ dự án (tối đa 6)

**Q-A. Làm gói 1 trước hay trộn một ý của gói 2?**
(a) Chỉ gói 1: rẻ, ít rủi ro, thử tay nhanh. (b) Gói 1 cộng U1 (xếp hàng tin nhắn): người dùng đỡ khó chịu nhất khi Claude đang làm, nhưng đụng luồng gửi tin. **Đề xuất (a)**, vì cậu còn nhiều thứ chưa thử trên Revit thật; U1 để gói 2.

**Q-B. Nút "Báo kết quả chưa đúng" (U5) có kèm câu cậu đã gõ không?**
(a) Chỉ khi khách tích mỗi lần: bám sát hơn, tôn trọng riêng tư. (b) Không bao giờ kèm: an toàn tuyệt đối, nhưng mất ngữ cảnh. **Đề xuất (a)**, trùng hướng với Q4 của `ke-hoach.md`.

**Q-C. Giao diện có cần tiếng Anh (U17) không?**
(a) Chưa: khách chủ yếu ở Việt Nam; giữ quy tắc "chữ giao diện là tiếng Việt". (b) Có, làm sau gói 2: mở rộng khách nước ngoài, tốn 5 đến 8 lượt. **Đề xuất (a)**, cho tới khi có khách nước ngoài thật.

**Q-D. Thông báo khi xong (U7) mặc định bật hay tắt?**
(a) Nháy thanh tác vụ bật, âm tắt: tín hiệu nhẹ, không ồn. (b) Cả hai tắt, khách tự bật. **Đề xuất (a)**, vì nháy một lần không ồn mà có ích ngay.

**Q-E. Chip "Đang chọn N phần tử" (U2): mặc định dùng phần chọn làm bối cảnh hay chờ khách tích?**
(a) Mặc định bật khi có chọn, khách bấm × để bỏ: ít bước nhất. (b) Mặc định tắt, khách bấm mới dùng: tránh Claude sửa nhầm phần đang chọn vô tình. **Đề xuất (b)** cho an toàn mô hình; đổi sang (a) sau khi thử tay thấy ổn.

**Q-F. Có cho phép thêm P/Invoke `user32` (nháy thanh tác vụ, U7) và âm thanh hệ thống không?**
(a) Có, một ngoại lệ có lý do trong test tĩnh. (b) Không: bỏ nháy, chỉ dùng âm tuỳ chọn và chip trong khung chat. **Đề xuất (a)**; nếu cậu ngại thì (b).

## 7. Phần không làm được và lý do

- **Tự cập nhật bản mới ngay trong khung chat:** chưa có kho phát hành công khai (`CLAUDE.md`, mục Quản lý thiết bị, điểm Đ2, Đ15), nên chỉ báo "có bản mới", chủ dự án tự gửi file. Chờ cậu lập kho và tên.
- **Xem trước bằng hình thật cho mọi loại phần tử (U18):** làm được không chắc; xem rủi ro ở U18.
- **Gán phím tắt toàn cục cho mở khung chat:** Revit không cho add-in tự đặt; chỉ hướng dẫn khách tự gán.
- **Cho Claude hiển thị nút trả lời nhanh bằng lệnh `ask_user`:** làm được nhưng tốn ngân sách `tools/list` (còn ~3 100 ký tự), nằm sẵn ở `ke-hoach-lenh-ve.md` đợt 4, tớ không đề xuất thêm ở đây.
- **Đính ảnh phác thảo, giữ tiến trình Claude Code sống qua các tin (tăng tốc cảm nhận):** việc lớn, nhiều rủi ro, đã nằm trong `ke-hoach.md` (UX-9, UX-10) chờ đo; tớ không đề xuất thêm.
- **Chấm hay đo "độ nhanh cảm nhận" thật:** không đo được trên máy cloud (không có Revit, không chạy `claude -p`). Mọi ước lượng về tốc độ phải chờ cậu thử trên Revit thật.
- **Kiểm nhiều màn hình, DPI khác nhau, giao diện sáng / tối:** cloud chỉ chụp ảnh giao diện 100% và 150% (sáng / tối). Bảng nổi sang màn hình thứ hai có DPI khác chỉ cậu thử được trên Windows có Revit; nên đưa vào checklist (mở bảng nổi, kéo sang màn thứ hai 150% rồi 100%, xem chữ có nhoè hay cắt không). Không đề xuất mã khi chưa có bằng chứng.
- **Xác nhận một số mô tả "hôm nay" trong ý U3, U8, U12:** U3 chưa kiểm thẻ xác nhận hiện có giữ danh sách id hay chỉ số lượng; U8 chưa kiểm cách Revit báo "đang trong lệnh"; U12 chưa kiểm luồng JSON có giờ mở lại. Cả ba cần một lượt khảo sát ngắn đầu việc.

## 8. Chốt của chủ dự án 15/12/2026 (hỏi bằng nút bấm)

- **Làm 14 ý:** U1, U2, U3, U4, U6, U8, U9, U10, U11, U12, U13, U14, U15, U16.
- **Bỏ, không làm:** U5 (nút "Báo kết quả chưa đúng"), U7 (báo khi xong: nháy thanh tác vụ, âm báo; không thêm P/Invoke `user32`), U17 (giao diện tiếng Anh), U18 (xem trước bằng hình trong Revit).
- **U2:** nhãn "Đang chọn N phần tử" mặc định KHÔNG gửi; khách bấm vào nhãn thì lượt đó mới kèm phần chọn.
- **Con số:** dùng cột đề xuất ở mục 5 (trừ các số của U7): hàng chờ 1 tin, tự bỏ sau 10 phút; phần chọn tối đa 200 id, quá thì chỉ gửi số lượng; "Cho tôi xem" tối đa 500 phần tử; "Câu của tôi" 20 câu, mỗi câu 500 ký tự; cỡ chữ 85 / 100 / 115 / 130 / 150 %; "Việc đã làm" 50 dòng rồi gộp; 20 cuộc trò chuyện mỗi file, mỗi cuộc 200 tin.
- **Thứ tự làm (quy trình gọn, chốt 15/12/2026):** đợt A (U3, U6, U13, U14, U15), đợt B (U1, U2, U4, U9, U10, U11), đợt C (U8, U12, U16) làm nối tiếp, không chờ CI; cuối cùng một agent test độc lập và một lần CI chốt. Nhánh `rvt/ux2-a`, `rvt/ux2-b`, `rvt/ux2-c`, `rvt/ux2-gop-test`, xuất phát từ `rvt/ci-cai-thien-test` @ `1129b8a`.
