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
