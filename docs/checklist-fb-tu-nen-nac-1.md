# Thử tay (Revit 2024): xem độ dài cuộc trò chuyện (tự nén, nấc 1)

Bản này **chỉ đo**, chưa tự nén thêm gì. Cần Revit 2024 và Claude Code thật. Dùng dự án mẫu, không dùng dự án thật.
Chưa thử trên Revit thật và Claude Code thật.

## Xem số ở đâu

Bấm **Cài đặt** > **Kiểm tra hệ thống**. Trong khung chữ thông tin phiên bản, dòng cuối:
"Độ dài cuộc trò chuyện: N token (cửa sổ M), đo lúc …". Muốn đọc số mới thì đóng Cài đặt rồi mở lại (hoặc bấm **Chép**).

## Thử

| Bước | Làm | Phải thấy |
| --- | --- | --- |
| 1 | Mở Revit, mở khung chat, chưa gửi gì, xem dòng trên | "chưa đo" |
| 2 | Hỏi một câu ngắn, xem lại | Có số N. M thường là 200.000 hoặc 1.000.000 |
| 3 | Nhờ vẽ 5 tường, rồi hỏi thêm một câu; xem sau mỗi tin | N tăng dần; lượt vẽ nhiều lệnh không làm N nhảy gấp nhiều lần |
| 4 | Bấm **Cuộc mới**, xem | "chưa đo" |
| 5 | Gửi một tin, xem | N nhỏ lại (gần bằng bước 2) |
| 6 | Đóng Revit, mở lại đúng file, xem trước khi chat | "chưa đo"; chat một tin thì N gần bằng trước khi đóng |
| 7 | Mở file thứ hai (đang bật "Lưu lịch sử"), xem | "chưa đo" hoặc số của file đó, không phải số của file đầu. Tắt "Lưu lịch sử" thì cuộc trò chuyện giữ nguyên khi đổi file, nên số cũng giữ |

## Ba điều chưa chắc (quyết định cách làm nấc 2)

### A. Claude Code có in số token không (xem được ngay trên bản này)

Sau bước 2 mà vẫn "chưa đo" dù trợ lý đã trả lời bình thường: Claude Code không in số như tài liệu. Gửi lại: phiên bản
Claude Code (dòng trong Kiểm tra hệ thống) và các dòng cuối của `%LOCALAPPDATA%\AIchatREVIT\logs\context.log` (file chỉ
có giờ và số; `tokens=?` nghĩa là không đọc được, `window=?` là không có cửa sổ).

### B. `--settings` của add-in có đè được `DISABLE_COMPACT` trong cài đặt của bạn không

Bản này **không** có nút riêng để thấy điều đó; phải ép cuộc trò chuyện tới mức nén.

**Phần này tạm sửa file cài đặt Claude Code của bạn** (add-in không sửa file đó). Chỉ làm khi bạn muốn thử, trên máy
thử; không muốn thì bỏ qua cả phần B. Đóng Revit và mọi cửa sổ Claude Code trước khi sửa.

1. Mở thư mục `%USERPROFILE%\.claude`. Có `settings.json` thì chép thành bản sao `settings.json.truoc-khi-thu`, rồi thêm
   `"DISABLE_COMPACT": "1"` vào khối `"env"` (đã có khối `env` thì thêm vào trong đó, không tạo khối thứ hai). Chưa có
   `settings.json` thì tạo mới với nội dung `{"env": {"DISABLE_COMPACT": "1"}}`.
2. Đặt biến môi trường `CLAUDE_CODE_AUTO_COMPACT_WINDOW=100000` rồi mới mở Revit.
3. Chat và nhờ đọc mô hình cho tới khi N gần 100.000.
4. Nếu thấy "đang tóm tắt phần trò chuyện cũ" và sau đó N giảm mạnh: add-in đè được. Nếu N vượt 100.000 mà không thấy
   gì, hoặc báo cuộc trò chuyện quá dài: không đè được.
5. Đóng Revit, trả lại như cũ: chép bản `settings.json.truoc-khi-thu` đè lên `settings.json` (trước đó chưa có file thì
   xoá file vừa tạo), gỡ biến `CLAUDE_CODE_AUTO_COMPACT_WINDOW`.

Gửi lại: thấy trường hợp nào, N lớn nhất và N sau đó, phiên bản Claude Code.

### C. Nối lại phiên có lệnh mà không nạp kết nối Revit có chạy không

**Không** kiểm được từ khung chat ở bản này. Bạn tự chạy một lệnh trên máy mình (tốn một ít hạn mức):

1. Trong khung chat, nhờ trợ lý đọc hoặc vẽ gì đó (để cuộc trò chuyện có lệnh), rồi đóng Revit.
2. Mở **Command Prompt** (cmd), không dùng PowerShell (PowerShell 5.1 của Windows bỏ mất tham số rỗng `""`, làm lệnh
   hiểu sai), rồi chạy:

```
cd /d "%LOCALAPPDATA%\AIchatREVIT\claude-work"
claude -p --continue --fork-session --tools "" --strict-mcp-config "Tóm tắt cuộc trò chuyện này trong 5 dòng."
```

3. Đúng: in bản tóm tắt nhắc đúng việc vừa làm. Sai: báo lỗi, hoặc nói không biết gì về việc đó.

Gửi lại: đúng hay sai, dòng báo lỗi nếu có (xoá tên thư mục người dùng), phiên bản `claude --version`. **Không** gửi
bản tóm tắt nếu nó có tên dự án thật, và không gửi file cài đặt hay mã đăng nhập.

## Dòng "ước tính … USD" (phải là tiền của riêng lượt)

Chưa thử trên Claude Code thật. Không chắc là tiền của riêng lượt thì dòng chỉ còn "xong sau …".

| Bước | Làm | Phải thấy |
| --- | --- | --- |
| U1 | Bấm **Cuộc mới**, gửi ba câu hỏi ngắn giống nhau, lần lượt; sau mỗi câu nhìn dòng trạng thái | Cả ba lượt có số USD, **xấp xỉ nhau** (lượt 1 có thể cao hơn). Số tăng kiểu cộng dồn (lượt 3 khoảng gấp ba) là **sai** |
| U2 | Gửi một câu rồi bấm **Dừng**; gửi tiếp hai câu | Câu ngay sau khi Dừng **không** có số; câu sau đó có lại |
| U3 | Đóng Revit, mở lại đúng file, gửi hai câu | Câu đầu **không** có số; câu thứ hai có |
| U4 | Đính kèm một ảnh vào câu giữa cuộc | Câu có ảnh **không** có số; câu kế cũng không; câu sau nữa có |

Gửi lại: số USD lượt 1, 2, 3 và phiên bản Claude Code. Không lượt nào hiện số thì ghi "không hiện". (Cách đăng nhập bằng
gói thuê bao mà Claude Code không báo tiền thì cũng không hiện.)
