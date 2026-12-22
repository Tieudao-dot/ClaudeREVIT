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
