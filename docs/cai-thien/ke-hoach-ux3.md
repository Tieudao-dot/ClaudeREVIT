# Kế hoạch cải thiện UX / UI khung chat — đợt 3

Ngày 22/12/2026. Soạn trên bản 26.12.3. Đây là bản để cậu duyệt; chưa ý nào được làm.

**Bổ sung theo lời cậu (22/12/2026):** "bổ sung thêm cho tớ ý làm gọn thanh phía trên khung chat và phía dưới phần suggest làm gọn lại chỉ để trong 1 dòng thôi". Tớ hiểu là cả hai chỗ đều gọn về một dòng: thanh nút phía trên (ý 8, đưa lên Gói 1) và phần gợi ý phía dưới (ý 16, mới).

**Lưu ý trước khi đọc:** không ai ở đây xem được khung chat trên Revit thật. Các nhận xét dựa trên đọc mã giao diện. Chỗ nào ghi "suy đoán" là cần cậu nhìn trên Revit mới chắc.

## Đã có từ hai đợt trước (không làm lại)

- **Đợt 1:** Cài đặt, đăng nhập, kiểm tra hệ thống, tiến độ "Đang làm N/M" kèm Dừng, lời chào.
- **Đợt 2:** bảng Trợ giúp, phím tắt, cỡ chữ, "Gửi sau", nhãn "Đang chọn N phần tử", thẻ "Đã tạo", thẻ "Bắt đầu", mẫu câu, "Việc đã làm", "Tiếp tục việc dở", nhiều cuộc trò chuyện mỗi file.
- **Đang chờ, không tính vào đợt này:** nút "Gửi ngay"; báo "Revit đang bận" trước khi gửi.
- **Cậu đã bác, không đề xuất lại:** xem trước bằng hình trong Revit, giao diện tiếng Anh, nút báo, báo khi xong.

## Những chỗ khách còn gặp khó

| # | Khách gặp gì | Mức chắc |
| --- | --- | --- |
| 1 | Hỏi "liệt kê các tầng kèm cao độ", câu trả lời dạng bảng hiện thành chữ thô có dấu gạch đứng, khó đọc | Chắc về mã, suy đoán về mức xấu |
| 2 | Mở Trợ giúp, danh sách cuộc trò chuyện và vài thẻ cùng lúc thì phần tin nhắn bị ép còn vài dòng | Chắc về mã, suy đoán về mức độ |
| 3 | Thanh nút phía trên có 6 nút chữ, khung hẹp thì xuống 2–3 hàng | Chắc |
| 4 | Câu mẫu nằm ở 4 nơi khác nhau, khách mới không biết chỗ nào là chính | Chắc về mã |
| 5 | Nút Chép chỉ hiện khi rê chuột; không bôi đen được một đoạn; khối mã không có nút chép riêng | Chắc |
| 6 | Việc chạy lâu không có đồng hồ, khách dễ tưởng treo | Chắc về mã |
| 7 | Cuộn lên đọc thì không biết bên dưới có chữ mới | Chắc |
| 8 | Nhãn người trả lời ghi "Trợ lý", trong khi file xuất và chỗ khác ghi "AIchatREVIT" | Chắc |
| 9 | Thẻ cần khách quyết (xác nhận xoá) trông giống thẻ chỉ để biết | Suy đoán |
| 10 | Tin không ghi giờ; không tìm được chữ trong cuộc trò chuyện đang mở | Chắc |
| 11 | Phần lớn giao diện đợt 2 chưa có ảnh chụp để cậu soát | Chắc |

## Đề xuất: 16 ý, chia 3 gói

### Gói 1 — đáng làm nhất, ít rủi ro (9 ý)

| Ý | Khách thấy gì khác | Công sức |
| --- | --- | --- |
| 1. Bảng hiện thành bảng thật | Câu trả lời dạng bảng có đường kẻ, cột thẳng, cuộn ngang khi hẹp | Vừa |
| 2. Nút Chép luôn thấy, thêm "Chép mã" | Nút Chép hiện mờ sẵn ở mỗi câu trả lời; mỗi khối mã có nút riêng; bấm xong báo "Đã chép" | Nhỏ |
| 3. Thẻ không ép mất chỗ tin nhắn | Mở một bảng thì bảng đang mở tự đóng; vùng thẻ phía trên có giới hạn chiều cao, vượt thì cuộn | Vừa |
| 4. Nút "↓ Có tin mới" | Đang cuộn lên đọc mà có chữ mới thì hiện nút, bấm là xuống cuối | Nhỏ |
| 5. Đồng hồ "đang làm" | Dòng trạng thái thêm thời gian đã chạy, ví dụ "… · 0:42" | Nhỏ |
| 6. Thống nhất nhãn người trả lời | Nhãn tin trả lời ghi một tên duy nhất, khớp file xuất | Nhỏ |
| 7. Thêm ảnh chụp giao diện | Cậu có ảnh của các màn hình đợt 2 và đợt này, cả ở khung hẹp nhất, để soát trước khi cài | Vừa |
| 8. Thanh nút phía trên gọn một dòng *(cậu dặn)* | Hiện 6 nút chữ, khung hẹp thì xuống 2–3 hàng. Sau: còn 3 nút luôn thấy và một nút "Thêm ▾" chứa các nút ít dùng; luôn nằm trên một dòng | Vừa |
| 16. Phần gợi ý phía dưới gọn một dòng *(cậu dặn, ý mới)* | Các câu gợi ý phía trên ô nhập chỉ chiếm đúng một dòng. Câu không vừa thì ẩn sau nút "+N" hoặc cuộn ngang, không xuống dòng | Nhỏ đến vừa |

### Gói 2 — đáng làm tiếp (4 ý)

| Ý | Khách thấy gì khác | Công sức |
| --- | --- | --- |
| 9. Màn hình trống có khối "Bắt đầu nhanh" | Cuộc trò chuyện trống hiện một khối gom câu gợi ý, mẫu câu và trợ giúp; bỏ chỗ trùng | Vừa |
| 10. Thẻ "cần bạn quyết" nổi hơn | Thẻ phải bấm ngay có viền đậm hơn và dòng "Cần bạn quyết" | Nhỏ đến vừa |
| 11. Giờ trên từng tin | Chữ nhỏ "14:32" cạnh tên người nói | Nhỏ đến vừa |
| 12. Tin dài của khách gập lại | Tin dán bảng dài chỉ hiện phần đầu, có "Xem thêm" | Nhỏ đến vừa |

Ý 10 chạm hình thức thẻ xác nhận của cổng an toàn (không đổi hành vi), nên phải làm theo quy trình đầy đủ, có test độc lập. Ý 12 mức chắc thấp, có thể bỏ sau khi kiểm thêm.

### Gói 3 — lớn hoặc cần cân nhắc (3 ý)

| Ý | Khách thấy gì khác | Công sức | Ghi chú |
| --- | --- | --- | --- |
| 13. Câu trả lời dài hiện mượt hơn | Bớt giật khi chữ đang về | Vừa đến lớn | Chỉ nên làm nếu cậu thấy giật trên Revit thật |
| 14. Mã phần tử bấm được | Bấm vào số phần tử trong câu trả lời để chọn và phóng tới trong Revit | Lớn | Trước đây đã chặn chữ bấm được vì an toàn; đụng Revit nên theo quy trình đầy đủ |
| 15. Tìm trong cuộc trò chuyện đang mở | Ctrl+F, tô sáng chỗ khớp | Vừa đến lớn | |

## Tớ đề xuất

Làm **Gói 1 trước**: 9 ý, phần lớn nhỏ đến vừa, chỉ sửa giao diện nên đi quy trình gọn, một lượt CI. Ý 7 (ảnh chụp) làm cùng để cậu soát được bằng mắt. Gói 2 làm sau khi cậu thử Gói 1; Gói 3 để sau.

## Điểm cần cậu chốt trước khi làm

Tớ sẽ hỏi bằng nút bấm khi cậu chọn gói. Với Gói 1 có 6 câu:

1. Bảng quá dài thì cắt ở bao nhiêu hàng? (đề xuất 30 hàng, 8 cột; phần còn lại lấy bằng nút Chép)
2. Mở bảng này thì tự đóng bảng kia? (đề xuất có)
3. Đồng hồ hiện từ giây thứ mấy? (đề xuất giây thứ 10)
4. Nhãn tin trả lời là "AIchatREVIT" hay giữ "Trợ lý"? (đề xuất "AIchatREVIT")
5. Thanh nút phía trên: 3 nút nào luôn thấy? (đề xuất Cuộc trò chuyện mới, Cài đặt, "?"; còn Skill vẽ, Lịch sử, Mẫu câu vào "Thêm ▾")
6. Phần gợi ý một dòng: câu không vừa thì xem bằng cách nào? (đề xuất nút "+N" mở danh sách đầy đủ; cách khác là cuộn ngang)

Lưu ý cho câu 4: ngày 15/12 cậu đã chốt dòng trạng thái và bảng Trợ giúp giữ tên AIchatREVIT. Ý 6 không đổi các chỗ đó, chỉ sửa riêng nhãn người trả lời.

## Con số chờ cậu duyệt (đều là số đề xuất)

| Con số | Dùng ở | Lý do đề xuất |
| --- | --- | --- |
| 30 hàng, 8 cột | Bảng trong câu trả lời | Đủ cho danh sách tầng, tường nhỏ; bảng lớn xem ở Excel |
| 2 giây | Chữ "Đã chép" | Đủ nhìn, không vướng |
| 40 % chiều cao khung chat | Giới hạn vùng thẻ phía trên | Chừa 60 % cho tin nhắn |
| Giây thứ 10 | Bắt đầu hiện đồng hồ | Lượt ngắn không có chữ thừa |
| 3 nút | Thanh nút gọn (ý 8) | Vừa một hàng ở khung hẹp nhất; chưa đo thật |
| 5 câu | Khối "Bắt đầu nhanh" (Gói 2) | Giữ số đang dùng |
| 12 dòng | Gập tin dài (Gói 2) | Khoảng nửa màn hình khung chat |
| 10 lần mỗi giây | Nhịp hiện chữ (Gói 3) | Đủ mượt |
| 500 phần tử | Mã bấm được (Gói 3) | Dùng lại số cậu đã duyệt cho "Cho tôi xem" |
| 200 chỗ khớp | Tìm trong cuộc trò chuyện (Gói 3) | Tránh chậm |

Mọi câu chữ mới (tên nút, dòng báo) cũng sẽ gửi cậu duyệt trong bảng lời văn.

## Chưa kiểm được

- Hình dạng thật của khung chat ở khung hẹp, màn hình phóng to 150 %.
- Phần gợi ý phía dưới hiện đang chiếm mấy dòng trên Revit thật: tớ chưa xem được, thread sẽ đọc mã kỹ trước khi làm ý 16.
- Trợ lý trả lời bằng bảng thường xuyên tới mức nào.
- Câu trả lời dài có giật thật không.
- Có nhánh nào khác đã sửa khung chat sau bản 26.12.3 hay chưa (tớ biết là chưa có việc nào như vậy được giao).

## Ý đã cân nhắc và loại

- Tách khung chat thành cửa sổ nổi riêng: Revit đã cho kéo bảng; tốn công.
- Liên kết web bấm được: đã chặn có chủ ý vì an toàn.
- Màu hoặc hoạ tiết riêng cho tin trả lời, hoạt ảnh, âm thanh: trái yêu cầu "trông như bảng của Revit".
- Thay chữ trên nút bằng biểu tượng: chữ tiếng Việt rõ hơn.
- Bỏ dấu sao lưu câu: chưa có lý do.
