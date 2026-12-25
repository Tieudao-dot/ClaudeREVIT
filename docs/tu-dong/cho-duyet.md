# Chế độ "Tự động": con số, câu chữ, điểm chốt

## Đã duyệt (chủ dự án, nút bấm ở luồng chính, 25/12/2026)

- **Phát hành lần sửa, ghi sổ trình duyệt** (Ctrl+Z không lùi được): "Giữ tự đồng ý hết".
- **Đóng khung chat giữa lượt tự động:** "Vẫn làm tiếp". Trợ lý làm tiếp và add-in vẫn tự đồng ý; muốn Dừng phải mở lại
  khung chat.
- **Ô tick:** "Luôn tắt khi mở Revit".
- **Câu chữ và ba con số** (tự gửi "làm tiếp" 1 lần mỗi tin, danh sách tự đồng ý tối đa 30 việc, tối đa 10 tên file mỗi lần
  đọc): "Duyệt". Mọi bảng dưới đây là bản đã duyệt.

## Còn mở (chủ dự án chưa trả lời)

- Lượt tự động mà khách đã đổi file sau khi gửi tin: đang từ chối ghi, không hỏi (luồng chính tự chọn).
- Đưa checklist vào `out/`: phải sửa `build.ps1`, để dành lúc ra bản thử.

## Quyết định tự chọn (luồng chính, 25/12/2026)

- Lượt tự động mà khách đã đổi file sau khi gửi tin: không hỏi, không ghi sang file khác, từ chối và báo lý do.
- Câu trả lời kết thúc bằng câu hỏi: add-in tự gửi một lần "làm tiếp".

## Con số

| Số | Giá trị | Ở đâu |
| --- | --- | --- |
| Số lần tự gửi "làm tiếp" mỗi tin | 1 | `ChatViewModel.AutoFollowUpsPerMessage` |
| Số việc hiện trong danh sách tự đồng ý | 30 | `ChatTexts.AutoReportMaxLines` |
| Số tên file hiện mỗi lần đọc | 10 | `ChatTexts.AutoReportMaxNames` |
| Ô tick khi mở Revit | tắt | `ChatViewModel.TuDong.cs` |

## Câu chữ khách thấy (`Chat.Core/ChatTexts.TuDong.cs`)

| Chỗ | Chữ (đã duyệt 25/12/2026) |
| --- | --- |
| Ô tick | Tự động |
| Rê chuột | Trợ lý tự làm đến khi xong, không hỏi lại, kể cả khi xoá. |
| Dòng nhắc khi đang bật | Đang bật Tự động: add-in tự đồng ý thay bạn, kể cả xoá, xuất, đọc file và gửi ảnh. Sai thì chỉ còn Ctrl+Z. |
| Thẻ lần đầu, tiêu đề | Bật chế độ Tự động? |
| Thẻ lần đầu, nội dung | Khi bật, trợ lý làm hết việc mà không hỏi lại. Add-in tự đồng ý thay bạn, kể cả khi xoá phần tử, sửa nhiều phần tử, xuất bản vẽ, đọc file trong thư mục dự án và gửi ảnh view. Nếu trợ lý hiểu nhầm thì chỉ còn Ctrl+Z để lấy lại; file đã xuất, lần sửa đã phát hành và sổ trình duyệt đã ghi thì Ctrl+Z không lùi được. |
| Nút | Bật Tự động / Huỷ (nút Huỷ có sẵn) |
| Dòng khi add-in tự gửi | AIchatREVIT tự gửi: câu trả lời còn hỏi lại, mình dặn trợ lý tự quyết và làm tiếp. |
| Báo cáo xong | Chế độ Tự động: xong. Mình tự chọn N điểm, bấm «Xem lại lựa chọn» để xem. / … Mình không phải tự chọn điểm nào. |
| Báo cáo dừng | Chế độ Tự động: đã dừng giữa chừng. |
| Đầu danh sách | Mình đã tự đồng ý thay bạn: |
| Dòng xoá | Xoá N phần tử. (câu tóm tắt của lệnh) |
| Dòng vượt ngưỡng | Vượt ngưỡng hỏi lại, N phần tử. (tóm tắt) |
| Dòng dữ liệu dự án | Ghi dữ liệu dự án. (tóm tắt) |
| Dòng không hoàn tác | Việc không hoàn tác được. (tóm tắt) |
| Dòng xuất | Cho xuất N mục. (tóm tắt) |
| Dòng đọc file | Cho đọc N file: tên; tên |
| Dòng ảnh | Cho gửi N ảnh của view «tên». |
| Đuôi dòng khi lệnh lỗi | (Lệnh sau đó báo lỗi, việc này có thể chưa làm.) |
| Dòng đổi file | Không ghi vào file «tên»: bạn đã đổi file sau khi gửi tin. |
| Quá 30 việc | … và N việc nữa (xem nhật ký lệnh). |

Câu trong skill mẫu "tường bao và sàn": "Lệnh xoá hỏi người dùng trước (trừ khi họ tick ô "Tự động"); skill này không
xoá gì."
