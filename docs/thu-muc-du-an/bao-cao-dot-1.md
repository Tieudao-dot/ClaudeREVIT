# Thư mục dự án, đợt 1: báo cáo sáng 23/12/2026

**Đợt 1 đã làm xong cả bốn phần và qua test độc lập trên máy cloud. Chưa chạy trên Revit thật, nên chưa thể coi là hoàn thành
cho tới khi cậu thử tay.** Chưa gộp vào `main`, chưa phát hành.

Nhánh cuối: `rvt/tmda-4-giao-dien-test` @ `28ca98d`, gồm cả giao diện UX 3. Số phiên bản vẫn là 26.12.3; đây chưa phải bản phát.

## 1. Cậu làm được gì

1. Bấm **nút hình thư mục** trên thanh trên cùng của khung chat để mở bảng "Dự án". Ở đó cậu tạo dự án (đặt tên, chọn một
   thư mục trên máy) và gắn các file Revit vào dự án.
2. Gõ "kiểm tra thư mục dự án": AIchatREVIT liệt kê các file trong thư mục, ghi rõ loại nào đọc được.
3. Gõ "đọc file 1 và 3" hoặc "kiểm tra toàn bộ nội dung": khung chat hiện thẻ ghi tên các file sắp đọc. Cậu bấm **Đọc** thì mới
   đọc. Cuối lượt có bảng: file nào đọc hết, file nào đọc một phần, file nào không đọc được và lý do.
4. Trợ lý rút các ý và hiện thẻ có ô tick. Cậu tick, sửa chữ nếu cần, rồi bấm **Thêm vào quy tắc**.
5. Quy tắc lưu hai bản: một trong dữ liệu của add-in, một trong thư mục con `AIchatREVIT` của thư mục dự án.
6. Khi vẽ trong file thuộc dự án, trợ lý phải đọc quy tắc trước rồi mới được vẽ. Có công tắc tắt tạm.
7. Có người sửa file quy tắc trong thư mục thì khung chat cho xem hai bản để cậu chọn.

Đọc được: Word, Excel, CSV, TXT, Markdown, PDF có chữ. Chưa đọc được (để đợt 2): bản vẽ CAD, PDF scan và ảnh, file Revit khác.

## 2. An toàn

- Trợ lý không đưa được đường dẫn; nó chỉ chọn file theo số trong danh sách. Add-in không đọc gì ngoài thư mục dự án.
- Trong thư mục dự án, add-in chỉ ghi vào thư mục con `AIchatREVIT`; không sửa, không xoá file nào của cậu.
- Trợ lý không tự thêm quy tắc, tự gắn dự án hay tự đồng ý được. Quy tắc không nới được thẻ hỏi trước khi xoá.
- Nội dung file cậu cho đọc sẽ được gửi đi để phân tích, giống tin nhắn cậu gõ. Thẻ hỏi nói rõ điều này.

## 3. Đã kiểm và chưa kiểm

| Việc | Kết quả |
| --- | --- |
| Bộ test trên Windows, ba nền | 4922/4922, 4922/4922 và 4923/4923 bài đạt (CI 51184650840, lần chạy đầy đủ) |
| Build Revit 2024, 2025, 2026, 2027 | Đạt |
| Bộ cài | CI cài, cài đè, gỡ, cài lại thật trên Windows: đạt. File tải về (nén) khoảng 3,7 MB, trước khoảng 2,5 MB |
| Ảnh giao diện sáng, tối, khung hẹp | Bản đầu xem được, hiện đúng. Bản cuối chỉ đọc nhật ký: không chữ nào bị cắt ở ba cảnh mới |
| Tráo thư mục bằng lối tắt trong lúc đang đọc | Hàng trăm lần tráo trên Windows, không lọt lần nào |
| Lỗi do agent test tìm được | Phần đọc file 3 lỗi, phần giao diện 15 lỗi; đã sửa hết |

Trước khi xanh, CI đỏ ba lần, mỗi lần một bài test khác nhau và đều ngoài phần này. Tớ sửa hai bài ở cách chạy test, bài còn lại
dùng bản sửa của luồng chính; không bài nào bị bỏ hay đổi điều kiểm. Riêng lần "chờ quá 10 giây", tớ sửa theo nguyên nhân hợp
lý nhất, chưa tái hiện được, nên có thể còn gặp lại.

**Chưa kiểm, cần cậu thử tay:** chạy trên Revit thật, với Claude Code thật, hộp chọn thư mục, ổ mạng thật, "Lưu thành" của Revit.
Danh sách bấm gì, phải thấy gì: `docs/checklist-tmda-1.md` đến `docs/checklist-tmda-4.md`.

## 4. Tớ tự quyết trong đêm, chờ cậu xem lại

Các điểm đáng xem nhất:

| Điểm | Tớ đã chọn | Đổi lại được không |
| --- | --- | --- |
| Vị trí nút thư mục | Trên thanh trên cùng, ngay trước "Cài đặt". Khung hẹp nút vẫn ở đó, không gom vào "Thêm ▾" | Được, nhưng phải sửa hai bài test đang khoá danh sách nút |
| Khoảng cách các nút trên thanh | Thu từ 6 còn 2 điểm ảnh, để chữ "Cuộc mới" không bị cắt ở khung hẹp nhất | Được |
| Quy tắc tới trợ lý thế nào | Mỗi tin chỉ kèm danh sách tên quy tắc; trợ lý phải đọc bản mới nhất rồi mới được vẽ | Được |
| Số file mỗi tin | 20 file, hoặc 100 khi kiểm tra toàn bộ, tính cộng dồn cả tin | Được |
| Bấm "Không đọc" | Cả lượt đó không hỏi đọc lại nữa | Được |
| Ô tick trên thẻ ý | Mặc định trống, cậu tự tick | Được |
| Thẻ "hai bản lệch", bấm "Để sau" | Phiên Revit đó không hỏi lại, trừ khi mở bảng Dự án hoặc file đổi tiếp | Được |
| Xoá quy tắc, gỡ dự án | Hỏi lại ngay trong bảng | Được |
| Bấm Dừng khi có thẻ hỏi đang xếp hàng | Thẻ đó tính là "Không" | Nên giữ, vì an toàn hơn |
| Bộ test | Mở sẵn 40 luồng nền khi chạy test, chỉ trong phần test | Được, xoá một file |

Con số mới chờ duyệt: tối đa **10** thẻ ý chờ cùng lúc. Danh sách đầy đủ và toàn bộ câu chữ chờ duyệt: `docs/ban-giao/tmda-3.md`,
`tmda-3-test.md`, `tmda-4.md`, `tmda-4-test.md`.

## 5. Còn hở, đã biết

- Bỏ gắn một file giữa chuỗi "Lưu thành" thì lần lưu sau vẫn có thể hỏi gắn theo dự án của file đầu. Chỉ là câu hỏi, không tự gắn.
- Khung chat hẹp 240 điểm ảnh với cỡ chữ từ 115 % trở lên vẫn cắt chữ "Cuộc mới".
- Đổi sang file thuộc dự án khi một lượt đang chạy: lệnh vẽ của lượt đó bị trả lại, tin sau thì bình thường.
- Liên kết cứng (hard link) đặt trong thư mục dự án vẫn đọc được như file thường.
- Vài kiểu chữ font cũ hiếm trong tài liệu chưa nhận ra.
- Thư viện đọc PDF có hai lỗ hổng đã công bố, bản ổn định chưa có bản vá. Việc đọc PDF chạy tách riêng, giới hạn 60 giây và 1 GB.
- Chương trình phụ đọc PDF chưa ký số, giống bộ cài hiện nay.

## 6. Việc tiếp theo

1. Cậu thử tay trên Revit thật.
2. Cậu duyệt câu chữ, con số và các điểm ở mục 4.
3. Luồng chính gộp nhánh này với thẻ cửa sổ riêng và lịch sử chat.
4. Đợt 2 (CAD, PDF scan, ảnh, file Revit khác) chỉ bắt đầu khi cậu dặn.
