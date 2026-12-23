# Thử tay: cuộc trò chuyện dài tự nén (feedback F6)

Cần Revit và Claude Code thật. Làm trên dự án mẫu, không dùng dự án thật.

1. Chat thật dài trong một cuộc (nhiều lượt đọc và vẽ). Tới lúc nén: dòng trạng thái ghi "AIchatREVIT đang tóm tắt phần trò
   chuyện cũ…", sau đó có đúng một dòng "Cuộc trò chuyện đã dài nên mình vừa tóm tắt phần cũ…", câu trả lời vẫn ra.
2. Sau đó hỏi lại việc đang làm: trợ lý còn nhớ ý chính; không thấy bản tóm tắt tiếng Anh nào trong khung chat.
3. Bảo vẽ nhiều phần tử sau khi nén: thẻ xác nhận vẫn hiện như trước; trợ lý vẫn xưng "mình".
4. Nếu vẫn thấy "Cuộc trò chuyện này đã dài quá mức…": ghi lại phiên bản Claude Code (Cài đặt > Kiểm tra hệ thống), bấm
   "Cuộc mới", gửi lại được.

Muốn thử nhanh hơn (không bắt buộc): đặt biến môi trường `CLAUDE_CODE_AUTO_COMPACT_WINDOW=100000` trước khi mở Revit, rồi gỡ
sau khi thử.

## Máy đã tắt tự nén (23/12)

Chưa thử trên Claude Code thật (lần chạy của người viết trên máy build phạm quy tắc, không tính). Ba cách tắt, thử **từng cách
một**, trong `%USERPROFILE%\.claude\settings.json` (ghi lại nội dung cũ để trả về). Nên đặt thêm biến ở trên cho nhanh.

5. Thêm `"autoCompactEnabled": false`. Chat dài như bước 1 → phải thấy khung chat vẫn tự nén. Mở lại file: nội dung không bị add-in
   đổi.
6. Bỏ dòng ở bước 5, thêm `"env": {"DISABLE_AUTO_COMPACT": "1"}` → phải thấy vẫn tự nén.
7. Bỏ dòng ở bước 6, thêm `"env": {"DISABLE_COMPACT": "1"}` → dự kiến khung chat **không** nén (giới hạn đã biết). Ghi lại kết quả
   thật. Trả file cài đặt về như cũ sau khi thử.
