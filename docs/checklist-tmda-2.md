# Checklist thử tay TM2: đọc PDF và nhận font cũ (trên Windows thật)

TM2 chưa có giao diện hay lệnh cho trợ lý: trong Revit chưa bấm được gì để đọc PDF. Các mục 1 đến 3 thử được ngay sau khi
cài bộ cài có TM2; mục 4 trở đi thử khi có TM3 / TM4. **Chưa mục nào chạy trên Windows hay Revit thật.**

## 1. Cài đặt

1. Chạy bộ cài (Revit đóng). Mở `%AppData%\Autodesk\Revit\Addins\<đời>\AIchatREVIT\pdf\`: phải thấy
   `AIchatREVIT.PdfReader.exe`, các file `.dll` và thư mục `giay-phep` có 4 file chữ.
2. Mở Revit: add-in nạp bình thường, không có hộp báo lỗi nạp DLL.
3. Ghi lại dung lượng file cài so với bản trước (ước thêm khoảng 1,1 MB); máy ít RAM cài không báo "Out of memory".
4. Gỡ cài đặt: thư mục `AIchatREVIT` của mỗi đời không còn file nào trong `pdf\`.

## 2. Chạy chương trình phụ bằng tay

Mở `cmd` trong thư mục `pdf`, gõ `AIchatREVIT.PdfReader.exe < "C:\duong-dan\ho-so.pdf" > "%TEMP%\ra.txt"`.

- Phải thấy: chạy xong không hộp thoại; `ra.txt` mở bằng Notepad (UTF-8) bắt đầu bằng `AICHATPDF 1`, chữ tiếng Việt đủ dấu,
  dòng cuối `end`.
- Thử PDF xuất từ Word, từ Revit (in ra PDF), từ AutoCAD; PDF scan (`I <số trang>`); PDF có mật khẩu mở (`status password`);
  file đổi đuôi thành `.pdf` (`status damaged`).
- Phần mềm diệt virus / SmartScreen có chặn file `.exe` chưa ký không.

## 3. Hồ sơ font cũ

Với PDF gõ bằng `.VnTime` (TCVN3) và `VNI-Times`: `ra.txt` phải có dòng `L <số trang>`. Ghi lại file nào không có.

Thử cả hồ sơ thật có kích thước viết thường (`b×t`, `m×n`), hai chữ một bên (`TH×NG`), biến `µ`, và hồ sơ font cũ gõ
Caps Lock hoặc rất ngắn: ghi lại file đúng mà bị báo "font cũ" và file font cũ mà lọt (xem "Biết trước, chưa sửa" ở bàn giao
TM2).

## 4. Sau khi có TM3 / TM4

1. Đọc một PDF thường: trợ lý trích đúng ý, ghi tên file và số trang.
2. Đọc PDF, Word, Excel font cũ: báo "font cũ", trợ lý không nhắc tới chữ rác. Ghi lại mọi trường hợp báo nhầm tài liệu
   đúng.
3. Đang đọc một PDF lớn thì đóng Revit: Task Manager không còn `AIchatREVIT.PdfReader.exe`.
4. Trong lúc đọc: không có cửa sổ đen nhấp nháy.
5. File PDF làm chương trình phụ sập: Revit không sao, file sau vẫn đọc.
6. Bản vẽ thật in ra PDF từ Revit và AutoCAD, có kích thước ghi dọc: mở `ra.txt` (mục 2), so vài con số dọc và cao độ với
   bản vẽ, ghi lại số nào bị cắt đôi.
