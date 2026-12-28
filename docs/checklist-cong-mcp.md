# Thử tay (Revit 2024): đóng Revit khi Notepad sửa skill còn mở

Chưa chạy trên Revit thật. Việc mới: đóng Revit thì "cổng" nội bộ của add-in (chỗ trợ lý gửi lệnh, chỉ trong máy) phải
đóng theo, kể cả khi chương trình do add-in mở ra vẫn còn chạy. Thử trên **Revit 2024 trước**: lỗi cũ chỉ có ở đời này.

Cần một máy mà file `.md` **chưa gắn ứng dụng mặc định** thì mới chắc tái hiện được đường lỗi cũ. Máy đã gắn thì vẫn thử
được, nhưng đạt chưa nói lên nhiều; ghi lại là máy loại nào.

| # | Làm gì | Phải thấy |
|---|---|---|
| 1 | Mở Revit 2024, mở khung chat | Chat được bình thường |
| 2 | Dán `%LocalAppData%\AIchatREVIT\mcp\` vào thanh địa chỉ Explorer, mở file `mcp-….json` mới nhất, ghi số cổng trong `http://127.0.0.1:<cổng>/mcp`. **Không gửi file này cho ai** (trong đó có mã đăng nhập của phiên) | Có một số cổng |
| 3 | Mở Command Prompt, gõ `netstat -ano \| findstr :<cổng>` | Có dòng `LISTENING` |
| 4 | Trong mục Skill vẽ, chọn "Mở bằng: Markdown", bấm Mở một skill. **Để nguyên Notepad** | Notepad hiện skill |
| 5 | Đóng Revit, chờ `Revit.exe` biến mất trong Task Manager | Revit đóng hẳn, Notepad vẫn còn |
| 6 | Gõ lại lệnh ở bước 3 | **Không còn dòng `LISTENING`** (dòng `TIME_WAIT` còn một lúc là bình thường) |
| 7 | Mở `%LocalAppData%\AIchatREVIT\logs\commands.log` | Không có dòng `mcp_server` |

Nếu bước 6 còn dòng `LISTENING` hoặc bước 7 có dòng `mcp_server`: gửi lại dòng đó.
