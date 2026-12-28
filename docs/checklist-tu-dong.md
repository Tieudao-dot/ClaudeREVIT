# Thử tay chế độ "Tự động" (Revit 2024 trước)

Chưa chạy trên Revit thật và Claude Code thật. Dùng dự án mới từ template mặc định.

1. Mở khung chat: ô "Tự động" nằm trên nút "Xem trước", đang không tick. Đổi giao diện sáng / tối: chữ đọc được; kéo
   khung hẹp: không che ô nhập.
2. Tick lần đầu: hiện thẻ "Bật chế độ Tự động?". Bấm Huỷ: ô vẫn trống. Tick lại, bấm "Bật Tự động": ô được tick, có
   dòng nhắc.
3. Đóng Revit, mở lại: ô không tick. Tick: không hỏi lại thẻ lần đầu.
4. Không tick, gõ "xoá tất cả cửa": phải hiện thẻ xoá như trước. Bấm Không.
5. Tick, gõ "vẽ 60 cột lưới 10 x 6 rồi xoá 5 cột đầu": không hiện thẻ nào, không hiện câu hỏi; xong có dòng "Chế độ
   Tự động: xong…" kèm danh sách. Ctrl+Z lùi được từng lệnh.
6. Tick, gửi việc dài rồi bấm Dừng: có dòng "đã dừng giữa chừng" (nếu đã tự đồng ý gì); sau đó không lệnh nào chạy thêm.
7. Tick, gửi việc, chuyển sang file Revit khác trước khi trợ lý vẽ: không ghi vào file mới; báo cáo nêu lý do.
8. Tick, nhờ việc thiếu thông tin: nếu trợ lý vẫn hỏi cuối câu thì có đúng một dòng "AIchatREVIT tự gửi…".
9. Tick khi file thuộc dự án, nhờ "đọc hồ sơ": không hỏi; báo cáo liệt kê file đã đọc.
10. Bỏ tick, gửi "xoá một cửa": thẻ xoá hiện lại.
11. Mở `%LocalAppData%\AIchatREVIT\logs\commands.log`: lần tự đồng ý ghi `AutoApproved…`.
12. Tick, gửi việc dài rồi đóng khung chat: việc vẫn chạy tiếp và không hỏi; mở lại khung chat thì bấm Dừng được.
