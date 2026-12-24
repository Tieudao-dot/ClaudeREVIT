# Thử tay: xoá lịch sử trò chuyện (đợt 1)

Dùng dự án thử, không dùng dự án thật của khách. Thư mục lịch sử: `%LocalAppData%\AIchatREVIT\history\`.

## A. Đang tắt lưu

1. Mở một file đã lưu, chat "cau bi mat", bấm **Cuộc mới**, chat "cau giu lai".
2. Menu Lịch sử > **Tắt lưu lịch sử**. Mở danh sách cuộc trò chuyện, xoá cuộc "cau bi mat".
3. Phải thấy: dòng biến mất. Mở file `.json` bằng Notepad: không còn "cau bi mat", còn "cau giu lai".
4. Đóng Revit, mở lại, bật lưu: cuộc đã xoá không hiện lại.

## B. Hai cửa sổ Revit

1. Mở cùng một file (đã có vài cuộc) ở hai cửa sổ Revit.
2. Cửa sổ 1: **Xoá lịch sử của file này**. Đóng cửa sổ 2 (không gõ gì). Mở lại: lịch sử cũ không quay về.
3. Làm lại, nhưng ở cửa sổ 2 gõ "go sau khi xoa": các tin cũ biến mất khỏi khung chat, chỉ còn tin mới; trợ lý không nhớ
   chuyện cũ.
4. Làm lại với **Xoá toàn bộ**, và thêm một câu ở cửa sổ 1 sau khi xoá rồi mới đóng cửa sổ 2.

## C. File đang bị giữ

1. Mở file `.json` bằng chương trình khoá file (hoặc để Word mở), bấm từng nút xoá.
2. Phải thấy câu "Mình chưa xoá được…" (hoặc "chưa xoá hết" với Xoá toàn bộ); khung chat và file vẫn còn nguyên.

## D. Lệnh dọn trên máy thật

1. Ghi lại `claude --version`. Chat vài câu, rồi xem `%USERPROFILE%\.claude\projects\` có thư mục tên kết thúc
   `AIchatREVIT-claude-work`. Ghi lại các thư mục khác đang có.
2. Bấm **Xoá toàn bộ lịch sử**. Phải thấy "Đã xoá toàn bộ lịch sử trò chuyện trên máy này."; khung chat không đứng.
3. Kiểm: thư mục `…claude-work` đã mất; **mọi thư mục khác còn nguyên**.
4. Bấm lại lần nữa: vẫn báo đã xoá toàn bộ (không phải "một bản ghi vẫn còn").
5. Chat tiếp: trả lời bình thường, không lỗi nối phiên.
6. Máy có Claude Code cũ hơn 2.1.353: phải thấy câu "…Bạn cập nhật Claude Code rồi xoá lại nhé."
7. Chat một câu, bấm Xoá toàn bộ. Nếu hiện "…một bản ghi trên
   máy vẫn còn. Bạn thử lại sau nhé." mà bấm lại vẫn vậy, ghi lại: đó là dấu hiệu lệnh dọn không tìm đúng thư mục.
8. Đóng Revit, mở lại, chưa chat, bấm Xoá toàn bộ, rồi xem `%USERPROFILE%\.claude\projects\`: thư mục `…claude-work` phải
   không còn.
9. Nếu có máy công ty mà hồ sơ người dùng (`%LocalAppData%`) bị chuyển hướng sang ổ khác: làm lại bước 1 đến 4. Phải thấy
   như máy thường, không bị báo "một bản ghi vẫn còn".

## E. Đang hoàn tác

Trong lúc nút Hoàn tác đang lùi từng bước: ba nút xoá mờ.

## F. Lưu thành tên khác sau khi xoá ở cửa sổ kia

1. Mở cùng một file ở hai cửa sổ Revit, chat vài câu. Cửa sổ 1: **Xoá toàn bộ**.
2. Cửa sổ 2: Lưu thành tên khác. Phải thấy: các tin cũ biến mất, file mới không có chúng.

# Thử tay: không mất cuộc trò chuyện (đợt 2)

## G. Đủ 20 cuộc

1. Ở một file thử, tạo đủ 20 cuộc (chat một câu, bấm **Cuộc mới**, lặp lại).
2. Bấm **Cuộc mới**: chưa cuộc nào biến mất, chưa có báo. Đóng danh sách rồi gửi tin đầu tiên. Phải thấy: đúng một cuộc cũ
   nhất biến khỏi danh sách, và dòng "Danh sách đã đầy nên mình bỏ cuộc trò chuyện cũ nhất để nhường chỗ cho cuộc mới." nằm
   ngay sau tin của bạn, câu trả lời vẫn liền mạch bên dưới. Tin thứ hai không bỏ thêm.
   Bấm **Cuộc mới**, mở lại một cuộc cũ rồi chat tiếp ở đó: không cuộc nào biến mất.
3. Mở lại một cuộc cũ, đổi tên, chat thêm, đóng rồi mở lại Revit: số cuộc không giảm.

## H. Lưu đè lên file đã đủ 20 cuộc

1. File A có vài cuộc, file B có 20 cuộc. Ở A: **Lưu thành** đè lên B.
2. Phải thấy: danh sách có đủ cuộc của cả hai (hơn 20). Chat thêm, đóng mở lại: vẫn đủ.

## I. Chép file khác đè lên

1. Đóng Revit. Chép một file dự án khác đè lên file có lịch sử (cùng tên, cùng chỗ).
2. Mở file đó: lịch sử cũ không hiện. Đóng ngay, không gõ gì: file `.json` trong thư mục lịch sử còn nguyên.
3. Mở lại, chat một câu: lịch sử bắt đầu lại từ câu đó.

## J. Thẻ "Cuộc mới" lúc đang trả lời

1. Mở hai file. Ở file A gửi một yêu cầu dài, chuyển sang file B, bấm **Cuộc mới** và để thẻ hỏi mở tới khi trả lời xong
   (khung chat đổi sang B). Bấm đồng ý.
2. Phải thấy: cuộc đang hiện của B còn nguyên.

## K. Cài lùi về bản cũ

Chỉ thử trên file thử. Trước khi cài lùi, chép thư mục `%LocalAppData%\AIchatREVIT\history\` ra chỗ khác.

1. Có một file với hơn 20 cuộc (làm theo mục H).
2. Cài 26.12.3, mở file đó: danh sách còn 20 cuộc, không có câu báo (đúng như đã biết).
3. Trả thư mục đã chép, cài 26.12.4, mở file: còn đủ; chat một câu: còn 20, không có câu báo (đúng như đã biết).

# Thử tay: lỗi F5 (file mới từ mẫu, mở lại thì khung chat trống)

Nhật ký: `%LocalAppData%\AIchatREVIT\logs\history.log` (mở bằng Notepad). Không có tên file hay chữ trò chuyện trong đó.

## L. Phép thử chính

1. Ghi lại giờ. Tạo file mới từ mẫu, **chưa lưu**, chat một câu.
2. Lưu lần đầu, chat thêm một câu, đóng hẳn Revit.
3. Mở lại Revit, mở file đó. Phải thấy: hai câu cũ hiện lại.
4. Dù đạt hay không, gửi `history.log` (và các file `history-*.log` nếu có). Nếu khung chat trống: **đừng xoá lịch sử**, gửi
   nhật ký trước. Cách đọc ở `docs/ban-giao/lich-su-f5.md`.

## M. Thoát Revit mà chưa lưu

1. File mới, chat một câu, bấm đóng Revit; ở hộp hỏi lưu chọn lưu. Mở lại: câu đó phải hiện.
2. Bấm đóng Revit rồi **Cancel** ở hộp hỏi, chat tiếp, đóng file, mở lại: cả hai câu hiện.

## N. File liên kết

1. Đang ở file có lịch sử, mở thêm một file có link Revit hay chèn link. Khung chat không đổi sang file link.

## O. Bản giữ

1. Đóng Revit, chép một file dự án khác đè lên file có lịch sử. Mở: khung chat trống. Chat một câu.
2. Trong `%LocalAppData%\AIchatREVIT\history\` phải có một file `….json.hong` còn câu cũ.
3. **Xoá lịch sử của file này**: cả `.json` và `.json.hong` của nó biến mất.

## Q. Xoá một cuộc chỉ gỡ cuộc đó khỏi bản giữ

Thử trên Revit 2024 trước (cả mục Q và R).

1. Ở một file thử, chat "cuoc mot", bấm **Cuộc mới**, chat "cuoc hai", bấm **Cuộc mới**. Đóng Revit.
2. Trong thư mục lịch sử, chép `….json` thành `….json.hong` (cùng tên, thêm `.hong`). Ghi lại "Date modified" của file `.hong`.
3. Mở lại file, xoá cuộc "cuoc mot" trong danh sách.
4. Mở file `.hong` bằng Notepad: không còn "cuoc mot", còn "cuoc hai"; "Date modified" không đổi.
5. Làm lại nhưng ở bước 2 gõ `abc` vào file `.hong` thay cho bản chép: xoá một cuộc thì file `.hong` biến mất.

## R. File hỏng chỉ báo một lần

1. Làm mục P tới bước 3 (thấy câu báo hỏng), đừng chat. Đóng Revit.
2. Mở lại file: **không** thấy câu báo nữa. Đóng, mở lại lần nữa: vẫn không.
3. Đóng Revit, sửa file `….json` hỏng thành nội dung khác (`abcd`), mở lại: câu báo hiện lại một lần.

## P. File hỏng không đè bản giữ

1. Làm xong mục O tới bước 2 (đang có `….json.hong` còn câu cũ). Ghi lại "Date modified" của file `.hong`.
2. Đóng Revit, mở file `….json` cạnh nó bằng Notepad, xoá hết rồi gõ `abc`, lưu.
3. Mở lại file dự án. Phải thấy câu "…Trên máy bạn vẫn còn một bản cũ hơn."; file `.hong` còn nguyên câu cũ và giờ sửa.
4. Chat một câu, đóng mở lại: câu đó hiện.
5. **Xoá lịch sử của file này**: cả `.json` và `.hong` biến mất.

