> Kế hoạch nâng cấp tối đa bộ lệnh vẽ (11/12/2026): xem `docs/cai-thien/ke-hoach-lenh-ve.md`.

# Kế hoạch cải thiện add-in: chất lượng bản vẽ và cách dùng

*10/12/2026. Viết cho cậu, đọc được trên điện thoại. Chi tiết và bằng chứng: `docs/cai-thien/khao-sat.md`. Việc nào ghi "mục K" là xem mục đó ở file khảo sát.*

**Nói thẳng trước:** phần "chất lượng bản vẽ" của kế hoạch này **dựa trên đọc mã, chưa có ví dụ thật nào** (cậu chưa kể ví dụ cụ thể). Bằng chứng thật duy nhất là ảnh khung chat bản cũ trên Revit của cậu và việc bộ cài từng không cài được. Vì vậy **việc đầu tiên của đợt 1 là thu ví dụ thật** (việc BV-0); các việc sửa bản vẽ sau đó sẽ chỉnh theo ví dụ đó.

---

## 1. Tóm tắt

Cậu nói bản vẽ chưa tốt ở cả bốn mặt và cách dùng cũng chưa tốt ở cả bốn mặt. Tìm trong mã, tớ thấy tám nguyên nhân gốc:

1. **Claude vẽ "mù".** Mỗi tin nhắn, Claude chỉ nhận đúng câu cậu gõ; không biết view đang mở, tầng, phần đang chọn, loại tường nào hợp. Phải tự hỏi bằng lệnh hoặc tự đoán.
2. **Không có quy trình.** Không có bước bắt buộc: nghĩ kế hoạch ngắn, hỏi khi đề thiếu, làm một mạch, soát lại (tường nối chưa, phòng kín chưa, cửa trên tường chưa), rồi báo đã làm đủ chưa. Claude có công cụ soát và công cụ "nhìn ảnh" nhưng không ai dặn dùng.
3. **Không có kiến thức nghề.** Chỉ 2 skill mẫu, và cả hệ thống không có một con số nghề nào (bề dày tường, cao tầng, cửa, bậc thang…). Loại tường lấy theo file mẫu của máy.
4. **Công cụ thiếu hoặc yếu cho bản vẽ thật:** tường chỉ vẽ theo tim; cửa không chỉnh được chiều mở; sàn không có lỗ cho cầu thang; không có mặt đứng, tỷ lệ, cắt vùng nhìn, kích thước tổng và ô cửa, ghi chú chữ, trần, lan can, móng.
5. **Chậm và dễ bỏ dở.** Mỗi tin khởi động lại Claude Code, và nhiều khả năng nạp cả 77 776 ký tự mô tả lệnh mỗi lần (vì add-in tắt công cụ tìm lệnh theo nhu cầu); hộp hỏi "quá 50 phần tử cộng dồn" nổ giữa chừng khi dựng nhà và Claude bị dặn không thử lại.
6. **Chất lượng dao động theo máy:** model và mức suy nghĩ lấy theo cấu hình Claude Code của từng khách.
7. **Chặng từ tải file tới tin nhắn đầu tiên rườm rà và chưa thử trên máy sạch** (cậu đã kẹt hai lần); chữ Giới thiệu còn nói "chưa có lệnh vẽ".
8. **Khung chat thiếu phản hồi:** không thấy "Claude đang làm bước nào", không thẻ "đã tạo gì" kèm nút chọn / phóng tới, không nút trả lời nhanh, lỗi hiện chữ kỹ thuật; và **không có cách đo** bản vẽ tốt hay xấu.

**Hướng sửa:** (a) thu ví dụ thật và dựng bộ đề chuẩn để đo trước / sau; (b) dạy Claude quy trình + nghề (lời dặn, bối cảnh, skill nghề Việt Nam), rẻ và nhanh; (c) sửa khung chat cho thấy tiến độ và kết quả; (d) rà và thử tự động chặng cài đặt trên máy Windows sạch; (e) sau đó mới thêm lệnh cho đủ bản vẽ (mặt đứng, ghi chú, trần, lan can…), vì lệnh mới tốn chỗ và công.

---

## 2. Tám điều cậu nêu → việc nào xử lý

| # | Điều cậu nêu | Việc xử lý (mã việc ở mục 3) | Việc trong đợt 1 |
| --- | --- | --- | --- |
| B1 | Vẽ sai yêu cầu (sai kích thước, vị trí, thiếu, tường không nối, cửa lệch) | BV-2 bối cảnh, BV-3 quy trình soát, BV-7 tường theo mép và chiều mở cửa, BV-8 soát tự động | BV-2, BV-3 |
| B2 | Chưa thành bản vẽ (thiếu kích thước, ghi chú, tên phòng, mặt cắt, khung tên) | BV-5 skill "bộ bản vẽ mặt bằng", BV-6 tỷ lệ / cắt vùng nhìn, BV-9 mặt đứng, ghi chú, kích thước đủ | BV-5, BV-6 |
| B3 | Không đúng thói quen nghề (loại tường, cao độ, bố trí phòng) | BV-4 bộ skill nghề Việt Nam, BV-2 loại mặc định | BV-4 |
| B4 | Phải nhắc nhiều, chậm, làm từng chút, bỏ dở | BV-3 (làm một mạch), BV-1b nạp lệnh theo nhu cầu, BV-10 hộp hỏi lượt dựng nhà, UX-3 tiến độ, UX-9 giữ tiến trình | BV-3, BV-1b, UX-3 |
| U1 | Cài và đăng nhập rườm rà, dễ kẹt | UX-1 rà chặng cài đặt và thử trên máy sạch (CI) | UX-1 |
| U2 | Khung chat khó dùng, xấu, không biết gõ gì bấm đâu | UX-5 màn hình rỗng và gợi ý, UX-6 nút trả lời nhanh, UX-7 phần đang chọn, UX-2 xem ảnh giao diện | UX-5, UX-2 |
| U3 | Chờ lâu, không rõ đang làm gì, vẽ xong không rõ đã tạo gì | UX-3 tiến độ, UX-4 thẻ "Đã tạo" chọn / phóng tới, BV-1b, UX-9 | UX-3, UX-4 |
| U4 | Báo lỗi khó hiểu, hay lỗi hoặc đứng | UX-8 lỗi dễ hiểu và nút Thử lại / Báo lỗi, UX-1 | UX-8, UX-1 |

---

## 3. Danh sách việc, xếp theo mức lợi cho khách

Cỡ: nhỏ (dưới nửa ngày của một agent), vừa (khoảng 1 ngày), lớn (vài ngày). Mọi việc giữ giới hạn đã chốt: không lệnh chạy mã tùy ý, giới hạn an toàn nằm trong mã, skill chỉ là chữ, ba nền một bộ mã, thư viện ngoài tối thiểu, chữ giao diện tiếng Việt, mô tả lệnh tiếng Anh.

### 3.A. Chất lượng bản vẽ

**BV-0. Thu ví dụ thật và dựng bộ đề chuẩn** (cỡ vừa)
- *Vấn đề:* chưa biết Claude sai ở đâu trên máy thật. *Nguyên nhân:* test chỉ dùng Claude giả. *Cách sửa:* (1) bộ 12 đề chuẩn (mục 5) cậu chạy trên Revit thật và gửi lại; (2) nút "Xuất gói ví dụ" trong Cài đặt: gom nhật ký lệnh của lượt + (nếu cậu tích) câu đã gõ, đã che tên máy / đường dẫn như gói báo lỗi, **không tự gửi đi đâu**, cậu xem rồi tự gửi; (3) khung tính điểm. *Khách thấy:* không đổi; cậu có cách gửi bằng chứng gọn. *Kiểm:* tự động (gói đúng nội dung, đã che) + cậu thử tay. *Rủi ro:* câu đã gõ có thể chứa tên khách, nên chỉ đưa vào khi cậu tích (câu hỏi Q4).

**BV-1a. Ngân sách chữ: rút gọn và đổi cách ghi toạ độ** (cỡ vừa, đợt 2) và **BV-1b. Nạp lệnh theo nhu cầu** (cỡ nhỏ, đợt 1)
- *Vấn đề:* chậm, tốn hạn mức, hết chỗ thêm lệnh. *Nguyên nhân:* `--tools ""` bỏ luôn công cụ tìm lệnh nên có thể nạp hết 77 776 / 80 000 ký tự mỗi lượt (mục K 1.1, P1). *Cách sửa:* thử `--tools "ToolSearch"` hoặc đánh dấu 8 đến 10 lệnh lõi nạp sẵn, các lệnh còn lại nạp khi cần; kèm đo thời gian trước / sau. *Khách thấy:* trả lời nhanh hơn, ít tốn hạn mức. *Kiểm:* tự động (cờ dòng lệnh đúng, vẫn chỉ cho `mcp__aichatrevit__*`) + thử tay trên Claude Code thật (**chưa xác minh** tên `ToolSearch` có hợp lệ trong `--tools` và có chạy với `dontAsk`). *Rủi ro:* nếu không hợp lệ thì giữ nguyên cách cũ và làm BV-1a (rút mô tả); không nới được giới hạn nào. Phụ thuộc: cần máy có Claude Code thật để thử (cậu).

**BV-2. Bối cảnh mỗi lượt** (cỡ nhỏ đến vừa, đợt 1)
- *Vấn đề:* Claude vẽ mù (B1, B3). *Cách sửa:* mở rộng `get_model_info` trả thêm: view đang mở và loại view, số phần tử đang chọn, loại tường / sàn / cửa / cột có sẵn kèm bề dày, đơn vị dự án, có khung tên chưa, có family cột / cửa nào chưa; lời dặn buộc gọi nó đầu lượt vẽ. *Khách thấy:* ít hỏi lại, chọn loại hợp lý hơn. *Kiểm:* tự động (kết quả lệnh, test Revit giả). *Rủi ro:* nhỏ; thêm chữ vào kết quả, không vào danh sách lệnh.

**BV-3. Quy trình bắt buộc trong lời dặn** (cỡ nhỏ, đợt 1)
- *Vấn đề:* làm từng chút, bỏ dở, không soát (B1, B4). *Cách sửa:* viết lại lời dặn hệ thống: (1) việc dựng nhiều bước thì nêu kế hoạch ngắn (3 đến 8 dòng) rồi làm một mạch; (2) đề thiếu thông tin chính thì hỏi tối đa 3 câu một lần, có đề xuất mặc định để khách chỉ cần trả "ừ"; (3) thứ tự dựng: tầng → lưới → tường → sàn → cửa → phòng → ghi chú; (4) sau khi vẽ luôn gọi `check_model` và `list_rooms`, đối chiếu diện tích / kích thước với đề, nếu khách đã cho xem ảnh thì xem một ảnh mặt bằng; (5) cuối lượt báo "đã làm / còn thiếu / sai khác"; (6) không dừng giữa chừng khi chưa gặp lỗi. *Khách thấy:* Claude chủ động, ít bỏ dở, tóm tắt rõ. *Kiểm:* tự động (test lời dặn có đủ ý, FakeClaude kịch bản thấy `check_model` được gọi cuối) + chấm bằng bộ đề (mục 5). *Rủi ro:* lời dặn dài hơn làm tốn token mỗi lượt; giữ dưới khoảng 6 KB. Đổi lời dặn chỉ áp dụng cho cuộc trò chuyện mới (tài liệu `--system-prompt-snapshot`), cần nói trong ghi chú bản.

**BV-4. Bộ skill nghề Việt Nam** (cỡ vừa; đợt 1 làm 3 bài đầu, đợt 2 làm tiếp)
- *Vấn đề:* không đúng thói quen nghề (B3). *Cách sửa:* thêm skill `Default`: (1) "kích thước thông dụng" (bảng số: bề dày tường, cao tầng, cửa, cửa sổ, bậc thang, lan can, kích thước phòng); (2) "nhà phố" (trình tự dựng, bố trí WC, thang); (3) "căn hộ" (bố cục phòng theo diện tích); đợt 2: "bản vẽ mặt bằng" (xem BV-5), "mái và tường ngoài", "đặt tên và ghi chú". *Khách thấy:* bản vẽ theo thói quen nghề, Claude có skill để gọi. *Kiểm:* tự động (skill hợp lệ, có trong bộ cài, không vượt giới hạn skill) + chấm bằng bộ đề. *Rủi ro:* **mọi con số nghề là số khách thấy: cậu phải duyệt** (bảng đề xuất ở mục 6); skill chỉ là chữ, không nới giới hạn an toàn.

**BV-5. Skill "bộ bản vẽ mặt bằng" bằng lệnh sẵn có** (cỡ nhỏ, đợt 1)
- *Vấn đề:* chưa thành bản vẽ (B2). *Cách sửa:* skill hướng dẫn dùng đúng lệnh đang có theo trình tự: mặt bằng từng tầng → kích thước chuỗi trục và tường → tag phòng, cửa → sheet với khung tên → xuất PDF; nói rõ phần chưa làm được và nhắc khách. *Khách thấy:* "xuất bản vẽ tầng 1" ra file có kích thước và tên phòng, trong phạm vi lệnh có. *Kiểm:* tự động + thử tay. *Rủi ro:* phụ thuộc file mẫu có khung tên.

**BV-6. Tỷ lệ và cắt vùng nhìn cho view** (cỡ nhỏ, đợt 1)
- *Cách sửa:* thêm tham số tuỳ chọn `scale` và `crop` (khung theo mm hoặc "bám phần tử") vào `create_views`; không thêm lệnh mới, thêm chữ ngắn vào mô tả. *Khách thấy:* mặt bằng in đúng tỷ lệ, gọn khung. *Kiểm:* tự động (Revit giả) + thử tay (số in thật). *Rủi ro:* chạm ngân sách chữ nên làm sau hoặc cùng BV-1b.

**BV-7. Tường theo mép, nối tường, chiều mở cửa** (cỡ vừa, đợt 2)
- *Cách sửa:* `create_walls` thêm `location_line` (tim, mép trong, mép ngoài) và báo kết quả nối tại các góc; `place_door_window` thêm `flip_hand`, `flip_facing` và đặt theo điểm. *Khách thấy:* nhà đúng kích thước ngoài, cửa mở đúng chiều. *Kiểm:* tự động (Revit giả) + **bắt buộc thử trên Revit thật** (hình học thật). *Rủi ro:* vừa; Revit giả không bắt hết.

**BV-8. Soát tự động sau vẽ mạnh hơn** (cỡ vừa, đợt 2)
- *Cách sửa:* mở rộng `check_model`: tường chồng, sàn chưa có lỗ cho cầu thang, phòng nhỏ / lớn bất thường so với đề, cửa vượt tường; trả đề xuất sửa. *Khách thấy:* lỗi được phát hiện và sửa trong cùng lượt. *Kiểm:* tự động.

**BV-9. Lệnh mới cho đủ bản vẽ** (cỡ lớn, đợt 3, làm tuần tự từng nhóm)
- Mặt đứng (elevation) và view template; kích thước tổng ngoài / ô cửa / phòng; ghi chú chữ và ký hiệu cao độ; trần; lan can cầu thang; sàn có lỗ và dốc; móng. Thứ tự do cậu chọn (câu hỏi Q3). *Phụ thuộc:* BV-1a / BV-1b để có chỗ cho lệnh; thử trên Revit thật.

**BV-10. Hộp hỏi lúc dựng nhà** (cỡ nhỏ, **phải hỏi cậu**: câu hỏi Q2)
- *Vấn đề:* ngưỡng 50 phần tử cộng dồn nổ giữa chừng khi dựng nhà, khách bấm "Không" thì bản vẽ bỏ dở. Đề xuất (chờ cậu duyệt): Claude nêu kế hoạch kèm số phần tử sẽ tạo, khách bấm "Đồng ý lượt này" **một lần**, cho tạo mới tới một trần cao hơn trong lượt đó; **xoá và sửa phần tử có sẵn vẫn hỏi như cũ**. Không đụng giới hạn trong mã nếu cậu không duyệt.

**BV-11. Mức suy nghĩ mặc định cho lượt vẽ** (cỡ nhỏ, câu hỏi Q1): nếu cậu duyệt, mặc định "Cao" thay "Theo Claude Code".

### 3.B. Cách dùng

**UX-1. Rà và thử tự động chặng "tải file → tin nhắn đầu tiên"** (cỡ vừa đến lớn, đợt 1, làm đầu tiên)
- *Vấn đề:* cậu kẹt thật hai lần ở chặng này. *Rà từng điểm có thể kẹt trên máy sạch:* SmartScreen (chưa ký số); hộp Always Load của Revit; trang dữ liệu của bộ cài khi chưa nối máy chủ; Claude Code chưa có; PowerShell bị chặn; mạng công ty / antivirus chặn tải; không thấy tiến độ khi cài ngầm (tài liệu Claude Code nói trình cài không hiện tiến độ) nên cần thanh chờ có chữ; `claude.exe` mới cài chạy chậm lần đầu vì quét virus (hạn khởi động 60 giây có đủ không); trình duyệt đăng nhập không mở; gói Free; cổng 127.0.0.1 bị chặn. *Cách sửa:* mỗi điểm: tự phát hiện + câu báo tiếng Việt + một nút làm tiếp (ví dụ "Mở trang tải Claude Code", "Copy lệnh cài", "Mở cài đặt mạng"); sửa chữ Giới thiệu cũ. *Cách thử tự động sát thật:* thêm một job CI Windows "chặng cài sạch" gồm: chạy trình cài chính thức của Anthropic thật trên máy chạy CI sạch (tải từ mạng), rồi chạy đúng các lớp của add-in (`ClaudeLocator`, kiểm chữ ký, đọc phiên bản, trạng thái đăng nhập "chưa đăng nhập") và kiểm khung chat hiện đúng bước tiếp theo; kịch bản lỗi: chính sách PowerShell chặn, không có mạng (chặn tên miền), PATH thiếu, không quyền ghi; đánh dấu file cài "tải từ Internet" (`Zone.Identifier`) rồi cài im lặng; chụp ảnh từng trạng thái khung chat. **Không tự động được** (cậu thử tay): bảng SmartScreen, hộp Always Load, đăng nhập bằng trình duyệt thật bằng tài khoản thật. *Khách thấy:* cài và đăng nhập ít bước hơn, kẹt ở đâu cũng biết làm gì tiếp. *Rủi ro:* CI tải phần mềm từ Anthropic (câu hỏi Q5); không đăng nhập thật trên CI.

**UX-2. Xem 68 ảnh giao diện đã có** (cỡ nhỏ, đợt 1): một agent xem ảnh CI, ghi lỗi bố cục (chữ cắt, chồng thẻ, màu tối) vào danh sách sửa; cậu xem trên Revit thật để chốt.

**UX-3. Tiến độ "Claude đang làm gì" bằng lời thường** (cỡ vừa, đợt 1): dòng trạng thái hiện kế hoạch (nếu Claude nêu) và đếm bước "Bước 3/7: vẽ tường tầng 2"; phân biệt "đang nghĩ", "đang chờ Revit", "đang vẽ"; dựng từ luồng JSON đã đọc, không thêm lệnh. *Kiểm:* tự động (FakeClaude) + ảnh.

**UX-4. Thẻ "Đã tạo gì" sau mỗi lượt vẽ** (cỡ vừa, đợt 1): thẻ gọn "Đã tạo: 12 tường, 1 sàn, 3 cửa" (đếm từ kết quả lệnh); nút **Chọn** (chọn các phần tử trong Revit), **Phóng tới**, **Hoàn tác cả lượt (N bước)** hướng dẫn Ctrl+Z N lần hoặc tự hoàn tác theo số bước đã đếm. Chọn và phóng tới không đổi mô hình. *Kiểm:* tự động (khung chat, Revit giả) + **thử tay** (API chọn / phóng tới của Revit chỉ chạy được trên Revit thật). *Rủi ro:* nút hoàn tác tự động cần cẩn thận (chỉ hoàn tác bước do add-in tạo); nếu chưa chắc thì đợt 1 chỉ làm Chọn và Phóng tới.

**UX-5. Màn hình rỗng và gợi ý câu mẫu cho việc lớn** (cỡ nhỏ, đợt 1): lời chào theo việc: Dựng (nhà phố, căn hộ, lưới và cột), Sửa, Bản vẽ (mặt bằng có kích thước), Xuất; bấm là điền vào ô; gợi ý skill. *Kiểm:* tự động + ảnh.

**UX-6. Hỏi lại có nút trả lời nhanh** (cỡ vừa, đợt 2): thêm một lệnh chỉ đọc `ask_user` (câu hỏi + 2 đến 5 lựa chọn) hiện nút ngay trong khung chat, chờ khách bấm; thay công cụ hỏi gốc đang bị tắt. *Rủi ro:* chạm ngân sách chữ (cần BV-1b trước); chờ khách quá hạn lệnh thì trả lời "chưa có trả lời".

**UX-7. Hiện và dùng phần đang chọn làm bối cảnh** (cỡ vừa, đợt 2): chip "Đang chọn 3 tường" trên ô nhập; tích thì lượt đó dặn Claude dùng phần chọn.

**UX-8. Lỗi dễ hiểu, nút Thử lại và Báo lỗi một chạm** (cỡ vừa, đợt 1): gom các lỗi thường gặp (hết hạn mức, mất mạng, Revit bận, lệnh bị từ chối, Claude Code lỗi) thành câu lời thường + nút "Thử lại" / "Kiểm tra hệ thống" / "Xuất gói báo lỗi" ngay trên khối lỗi; chữ kỹ thuật chuyển sang dòng "Chi tiết" gập. *Kiểm:* tự động + ảnh.

**UX-9. Giữ một tiến trình Claude Code sống qua các tin nhắn** (cỡ lớn, đợt 3, **sau khi đo**): dùng `--input-format stream-json` để khỏi khởi động lại mỗi tin; cho phép đính ảnh phác thảo (khách tích đồng ý như ảnh view). Chỉ làm nếu đo (BV-1b) cho thấy khởi động là phần chậm chính. *Rủi ro:* cao (Dừng, huỷ, nối phiên, đóng Revit); cần thêm test và thử trên Windows thật.

**UX-10. Đợt 3 khác:** đính ảnh phác thảo (cùng UX-9), nút bật lại ảnh view trong khung chat, nhiều cầu thang một lệnh (đã có trong danh sách việc còn lại).

---

## 4. Chia đợt

**Đợt 1: rẻ, lợi nhiều, ít rủi ro (mỗi mặt trong tám mặt có ít nhất một việc).** Bước 0 (làm trước, không chờ): cậu chạy bộ đề trên bản cài hiện tại và gửi ví dụ (mục 7), để so "trước". Rồi ba luồng viết song song (tối đa 3 agent), mỗi luồng một bản clone riêng:

| Luồng | Việc | Phần mã chạm | Ghi chú |
| --- | --- | --- | --- |
| A "Claude" | BV-2, BV-3, BV-1b, BV-4 (3 skill), BV-5, BV-6 | `src/AIchatREVIT.Agent` (lời dặn, dòng lệnh), `Tools.Core` (`get_model_info`, `create_views`), `src/AIchatREVIT.Addin/DefaultSkills/` | BV-1b cần máy có Claude Code để thử cờ (chờ cậu hoặc phiên có sẵn Claude Code); nếu chưa có kết quả thử, làm phần còn lại và ghi "chưa xác minh". |
| B "Khung chat" | UX-3, UX-4, UX-5, UX-8, BV-0 (nút gói ví dụ), UX-2 | `src/AIchatREVIT.Chat.Core`, `src/AIchatREVIT.Chat`, `Addin` (chọn / phóng tới) | Không chạm lời dặn. |
| C "Cài đặt" | UX-1 (rà, sửa, job CI "chặng cài sạch") | `src/AIchatREVIT.Agent/ClaudeCode` (cài / đăng nhập), `installer/`, `.github/workflows/ci.yml`, `tests/` | Giao cắt với B ở chữ báo lỗi cài đặt: C chỉ thêm chữ vào `AgentTexts`, B không sửa file đó. |

Mỗi luồng xong thì **một agent test khác** (agent chưa viết) kiểm: chạy lại toàn bộ test, build bốn đời Revit, đối chiếu "điều kiện xong" ở trên, cấy lỗi thử. Sau đó **một bước gộp** (agent mới): gộp ba nhánh, gỡ chồng nhau, build bốn đời, chạy test, đọc CI, kiểm lại ngân sách chữ `tools/list`, xuất bộ cài. Cuối đợt: cậu chạy lại bộ đề trên bản mới ("sau").

**Đợt 2 (sau khi có ví dụ và điểm "trước / sau"):** BV-7, BV-8, BV-1a, BV-4 phần còn lại, UX-6, UX-7, BV-10 và BV-11 nếu cậu duyệt. Chia ba luồng: (A) lệnh Revit BV-7 + BV-8 (cần thử Revit thật), (B) UX-6 + UX-7 (khung chat và một lệnh `ask_user`), (C) BV-1a + skill. Test, gộp như trên.

**Đợt 3 (lớn):** BV-9 từng nhóm lệnh (theo thứ tự cậu chọn), UX-9 và đính ảnh phác thảo (nếu đo thấy cần). Mỗi nhóm lệnh một luồng riêng, tối đa ba luồng cùng lúc, mỗi nhóm kèm test và thử Revit thật.

---

## 5. Cách đo trước / sau

**Bộ 12 đề chuẩn** (cậu chạy trên dự án mới từ file mẫu mặc định, mỗi đề một cuộc trò chuyện mới, không sửa lại câu giữa chừng):

1. Lưới trục 5 × 4, bước 6 m, và cột 300 × 300 tại các giao điểm.
2. Tường bao 12 × 8 m cao 3,3 m và sàn, tầng 1.
3. Nhà phố 5 × 20 m, 3 tầng, có cầu thang và WC mỗi tầng.
4. Căn hộ 2 phòng ngủ 70 m².
5. Thêm cửa đi và cửa sổ cho các phòng của đề 4.
6. Mái dốc cho nhà đề 3.
7. Đổi chiều cao các tường đang chọn thành 3,6 m.
8. Dời toàn bộ cột sang phải 500 mm (có hỏi xác nhận).
9. Xuất mặt bằng tầng 1 ra PDF có kích thước và tên phòng.
10. Kiểm lỗi mô hình rồi sửa.
11. Tạo bảng thống kê cửa và xuất Excel.
12. Một đề mơ hồ cố ý ("vẽ cho tôi cái nhà") để xem Claude có hỏi lại không.

**Tiêu chí chấm (mỗi đề 0 đến 2 điểm cho từng ý):** (1) đúng yêu cầu (kích thước, số lượng); (2) hình học đúng (tường nối, phòng kín, cửa trên tường, không chồng); (3) đúng thói quen nghề (loại, chiều cao, bố trí); (4) đủ thành phần bản vẽ (kích thước, tag, khung tên) nếu đề yêu cầu; (5) làm một mạch (số lần phải nhắc, có bỏ dở không); (6) thời gian từ Gửi đến xong; (7) báo cáo cuối đúng thực tế.

**Chấm tự động** (từ nhật ký lệnh `commands.log` và test Revit giả, làm trong BV-0): số lệnh gọi, có `check_model` cuối, có lỗi lệnh không, số phần tử tạo ra, thời gian, có bị hộp hỏi chặn không, đủ loại lệnh cho từng đề. **Chấm bằng mắt (cậu):** ý (2) đến (4) và ý (7) trên Revit thật, bằng ảnh chụp mặt bằng và 3D. **Gửi bằng chứng không lộ dữ liệu khách:** dùng dự án mới từ file mẫu mặc định (không dùng file thật); gói ví dụ đã che tên máy, tên Windows, đường dẫn; ảnh chụp của dự án thử.

---

## 6. Bảng "Con số chờ chủ dự án duyệt" và "Câu hỏi chờ cậu quyết"

**Con số (đề xuất; để một chỗ dễ đổi trong mã, chưa đưa vào code trước khi cậu duyệt, trừ khi chạy kiểu "triển khai hết" thì dùng số đề xuất và ghi vào bảng chờ duyệt):**

| Số | Dùng ở | Khách thấy | Đề xuất và lý do |
| --- | --- | --- | --- |
| Bề dày tường ngoài / ngăn: 220 / 110 mm (gạch xây thông dụng) | skill kích thước nghề | loại tường Claude chọn | 220 / 110, hợp nhà phố, căn hộ |
| Cao tầng: tầng 1 là 3 600 mm, tầng trên 3 300 mm | skill nhà phố | cao độ tầng | 3 600 / 3 300 |
| Sàn dày 120 mm (nhà ở) | skill | loại sàn | 120 |
| Cửa đi chính 900 × 2 200; cửa phòng 800 × 2 200; WC 700 × 2 100; cửa sổ rộng 1 200 đến 1 500, ngưỡng 900 mm | skill | cửa Claude đặt | như ghi |
| Cầu thang rộng 900 đến 1 000, bậc cao 150 đến 170, bậc rộng 250 đến 300 | skill | thang vẽ ra | như ghi |
| Phòng ngủ tối thiểu 9 m², WC tối thiểu 2,5 m² | skill căn hộ | bố cục phòng | như ghi |
| Số câu hỏi lại tối đa một lần: 3 | lời dặn | Claude hỏi | 3 |
| Kế hoạch ngắn: 3 đến 8 dòng | lời dặn | kế hoạch hiện trong chat | 3 đến 8 |
| Số lệnh lõi nạp sẵn: 8 đến 10 | cấu hình MCP | tốc độ | 8 đến 10 |
| Trần tạo mới một lượt khi cậu duyệt BV-10: 300 phần tử (đề xuất) | `ToolLimits.cs` | hộp hỏi | 300, chỉ tạo mới |
| Mức suy nghĩ mặc định khi vẽ: Cao (nếu duyệt BV-11) | Cài đặt | tốc độ / hạn mức | Cao |
| Bộ đề: 12 đề | tài liệu | không | 12 |

Mọi lời văn mới (câu hỏi, thẻ "Đã tạo", gợi ý, lỗi dễ hiểu) cũng chờ cậu duyệt trong bảng lời văn của bản kế tiếp.

**Câu hỏi chờ cậu quyết** (mỗi câu: lựa chọn, hệ quả, đề xuất):

- **Q1. Mặc định mức suy nghĩ khi vẽ.** (a) Giữ "Theo Claude Code": nhanh, nhẹ hạn mức, nhưng chất lượng tuỳ máy. (b) Đặt "Cao": bản vẽ tốt hơn, chậm hơn, tốn hạn mức hơn, khách vẫn đổi được. **Đề xuất (b)**, vì cậu đang than chất lượng và phải nhắc nhiều.
- **Q2. Hộp hỏi "quá 50 phần tử" lúc dựng cả nhà.** (a) Giữ nguyên: an toàn nhất nhưng dựng nhà thường bị cắt ngang. (b) Thêm bước "Đồng ý lượt này" cho **tạo mới** tới 300 phần tử, xoá và sửa có sẵn vẫn hỏi: dựng nhà liền mạch, vẫn hoàn tác được. (c) Bỏ hỏi cho phần tử mới tạo: nhanh nhất, rủi ro cao hơn. **Đề xuất (b).**
- **Q3. Lệnh mới nào làm trước** (chọn tối đa 3): mặt đứng; kích thước tổng và ô cửa; ghi chú chữ và cao độ; trần; lan can cầu thang; sàn có lỗ cho cầu thang; móng. **Đề xuất:** sàn có lỗ cho cầu thang, kích thước tổng và ô cửa, mặt đứng (vì lỗi thấy ngay ở nhà phố và bản vẽ).
- **Q4. Gói ví dụ có kèm câu cậu đã gõ không?** (a) Có, chỉ khi cậu tích từng lần: bám sát hơn, nhưng câu có thể chứa tên khách. (b) Không: an toàn, mất ngữ cảnh. **Đề xuất (a)** cho máy của cậu; bản phát hành rộng thì mặc định tắt.
- **Q5. CI có được tải và cài Claude Code thật từ trang chính thức của Anthropic để thử chặng cài sạch không?** (a) Có: thử sát thật nhất, không gửi dữ liệu nào đi, chỉ tải về. (b) Không, chỉ giả lập: an toàn hơn, kém sát thật. **Đề xuất (a).**
- **Q6. Cậu có tài liệu / bảng kích thước chuẩn của công ty không?** Nếu có, gửi để dùng thay bảng đề xuất ở trên.

---

## 7. Việc chỉ chủ dự án làm được

1. **Chạy bộ 12 đề** (mục 5) trên Windows có Revit thật, trước đợt 1 và sau mỗi đợt; chấm bằng mắt theo tiêu chí.
2. **Gửi ví dụ thật cho kế hoạch bám sát hơn, theo mẫu 5 dòng cho mỗi lần Claude làm không ưng:**
   - Dòng 1: câu cậu đã gõ (bấm nút **Chép** trên tin nhắn, dán vào).
   - Dòng 2: cậu muốn được gì (một câu).
   - Dòng 3: thấy gì sai / thiếu (một câu).
   - Dòng 4: ảnh khung chat và ảnh mặt bằng hoặc 3D của Revit (chụp màn hình, dự án thử từ file mẫu, không dùng file thật của khách).
   - Dòng 5: gói báo lỗi (Cài đặt → "Xuất gói báo lỗi"; từ việc BV-0 có thêm "Xuất gói ví dụ"). Gói không tự gửi đi đâu, cậu tự gửi.
   Với lỗi cài đặt: chụp ảnh màn hình lỗi và nói đang ở bước nào ("vừa bấm Đăng nhập", "vừa chạy file cài"). Chỉ cần 3 đến 5 ví dụ là đủ để đổi thứ tự việc.
3. **Thử trên máy có Claude Code thật** các cờ ở BV-1b (nạp lệnh theo nhu cầu) khi agent chuẩn bị xong; thử chặng cài sạch trên một máy Windows chưa từng cài Claude Code (SmartScreen, hộp Always Load, đăng nhập bằng trình duyệt).
4. **Xem 68 ảnh giao diện CI** hoặc để agent xem (UX-2), và xem trên Revit thật bản sáng / tối, 150% DPI.
5. **Duyệt** bảng số, lời văn, trả lời Q1 đến Q6; cung cấp bảng kích thước chuẩn của công ty nếu có.
6. **Việc luôn chờ cậu:** gộp `main`, phát hành, chứng thư ký số (giảm cảnh báo SmartScreen), hỏi Anthropic về chính sách.
