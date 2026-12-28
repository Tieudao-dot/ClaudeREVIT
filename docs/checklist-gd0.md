# Checklist thử tay giai đoạn 0 (nền móng)

> Cập nhật 11/12/2026 (bước gộp đợt LV1): cửa sổ **Giới thiệu** đã bỏ. Nút **Giới thiệu** trên ribbon nay mở khung chat ở **Cài đặt > Kiểm tra hệ thống**, khối "Thông tin phiên bản" có đủ các dòng cũ và nút **Chép thông tin**. Chỗ nào bên dưới nói "cửa sổ Giới thiệu" thì đọc là khối đó.

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình. Mục đích: xem add-in rỗng của
AIchatREVIT có nạp được vào Revit không, trên mỗi nhóm Revit:

| Nhóm | Đời Revit | Thư mục trong bản build |
| --- | --- | --- |
| Nhóm cũ (.NET Framework 4.8) | Revit 2024 | `Revit2024` |
| Nhóm .NET 8 | Revit 2025 hoặc 2026 | `Revit2025` hoặc `Revit2026` |
| Nhóm .NET 10 | Revit 2027 | `Revit2027` |

Máy cậu cài đời nào thì thử đời đó; mỗi nhóm thử ít nhất một đời nếu có.

Ghi chú 09/12/2026: dự án đã đổi tên thành AIchatREVIT; checklist này viết theo tên mới. Bản build của các nhánh giai
đoạn 0 (`rvt/gd0-nen-mong`, `rvt/gd0-test`) làm trước khi đổi tên nên file, thư mục và tab ở đó còn mang tên cũ. Nay
nên thử theo [`checklist-gd1.md`](checklist-gd1.md) (gồm cả việc nạp add-in), và gỡ bản tên cũ theo Bước 0 ở đó trước.

## Bước 1. Xem kết quả CI và tải bản build

1. Mở trang repo `Tieudao-dot/ClaudeREVIT` trên GitHub (đăng nhập bằng tài khoản `Tieudao-dot`), bấm tab **Actions**.
2. Bấm vào lần chạy **CI** mới nhất của nhánh `rvt/gd0-test` (bản đã qua bước test giai đoạn 0; luồng chính có thể
   báo một nhánh mới hơn thì dùng nhánh đó). Lần chạy cũ hơn của nhánh `rvt/gd0-nen-mong` là bản trước khi sửa, không
   dùng để thử.
3. Nhìn biểu tượng cạnh tên lần chạy:
   - dấu tích xanh: build và test đạt, làm tiếp bước 4;
   - dấu X đỏ: bấm vào bước có dấu X, chụp màn hình phần chữ đỏ, gửi lại cho luồng chính. Vẫn tải bản build nếu có.
   - Bước "Thử mở cổng 127.0.0.1 bằng tài khoản thường" có thể hiện dấu cảnh báo màu cam mà cả lần chạy vẫn xanh: bước
     đó được phép hỏng, kết quả của nó nằm trong file ở bước 4 (mục "Gửi kết quả").
4. Kéo xuống cuối trang, mục **Artifacts**, bấm `AIchatREVIT-addin-…` để tải về một file `.zip`. Bản build được
   giữ 14 ngày. Quá hạn thì mở lại đúng lần chạy đó, bấm nút **Re-run jobs** → **Re-run all jobs** ở góc trên bên
   phải; chạy xong sẽ có bản build mới để tải (luồng chính và các thread không tự bấm được nút này).
5. **Trước khi giải nén:** bấm chuột phải vào file `.zip` → **Properties** → nếu có ô **Unblock** ở dưới cùng thì
   tích vào → **OK**. Bỏ bước này thì Windows có thể chặn file dll và Revit 2024 báo lỗi không nạp được.
6. Giải nén. Bên trong có các thư mục `Revit2024`, `Revit2025`, `Revit2026`, `Revit2027` và thư mục `_kiem-tra`
   (có thể có thêm file `HUONG-DAN-THU.md`, chính là file này).

## Bước 2. Chép add-in vào Revit (làm cho từng đời muốn thử)

Ví dụ cho Revit 2025; đời khác thì thay `2025` bằng số của đời đó.

1. Đóng Revit nếu đang mở.
2. Bấm phím **Windows + R**, gõ `%AppData%\Autodesk\Revit\Addins\2025` rồi Enter. Nếu Windows báo không có thư mục:
   mở `%AppData%\Autodesk\Revit\Addins`, tạo thư mục mới tên `2025`, rồi mở nó.
3. Mở thư mục `Revit2025` trong bản đã giải nén. Chép **cả hai** thứ trong đó sang thư mục vừa mở:
   - file `AIchatREVIT.addin`
   - thư mục `AIchatREVIT`
4. Kiểm lại: trong `…\Addins\2025\` phải có file `AIchatREVIT.addin` và thư mục `AIchatREVIT`; trong thư mục
   `AIchatREVIT` có file `AIchatREVIT.Addin.dll`.

Lưu ý: chép đúng thư mục theo đời. Bản `Revit2025` chép vào `Addins\2025`, bản `Revit2027` vào `Addins\2027`…

## Bước 3. Mở Revit và kiểm

1. Mở Revit. Revit có thể hiện hộp **Security - Unsigned Add-In** (add-in chưa ký số; giai đoạn 6, bộ cài, mới ký). Bấm
   **Always Load** (hoặc **Load Once**).
2. Mở hoặc tạo một dự án bất kỳ (dự án mới từ template mặc định là đủ; không cần dùng dự án thật).
3. **Phải thấy:** trên ribbon có tab **AIchatREVIT**; trong tab có nhóm **AIchatREVIT** và nút **Giới thiệu** (biểu
   tượng vuông màu cam, chữ C trắng). Nút không có biểu tượng mà vẫn có chữ thì vẫn tính là đạt, ghi lại.
4. Bấm **Giới thiệu**. **Phải thấy:** một cửa sổ tên "AIchatREVIT" có các dòng:
   - `Phiên bản add-in: 0.0.1+…`
   - `Bản build cho Revit: 2025` (đúng đời đang thử)
   - `Revit đang chạy: …`
   - `.NET: …` (Revit 2024: `.NET Framework 4.8…`; Revit 2025/2026: `.NET 8…`; Revit 2027: `.NET 10…`)
   - **không** có dòng `CẢNH BÁO`.
5. Bấm **Chép thông tin**, dán vào tin nhắn gửi luồng chính (ghi kèm đời Revit). Bấm **Đóng**.
6. Đóng Revit, mở lại một lần nữa. **Phải thấy:** không có hộp báo lỗi nào của AIchatREVIT; tab vẫn hiện.

## Bước 4. Gửi kết quả

Gửi luồng chính, mỗi đời đã thử một dòng, ví dụ:

> Revit 2025: thấy tab và nút; bấm Giới thiệu thấy cửa sổ; mở lại không lỗi. (dán phần "Chép thông tin")

Kèm thêm (nếu CI đã chạy xong): nội dung file `_kiem-tra\loopback\loopback-summary.txt` trong bản build đã giải nén.
File này trả lời câu hỏi kỹ thuật "mở cổng trên máy có cần quyền admin không"; mở bằng Notepad, chép hết, dán vào
tin nhắn. Không có file đó thì ghi "không có file loopback-summary".

## Thấy lỗi thì làm gì

- **Revit hiện hộp báo lỗi** khi mở hoặc khi bấm nút: chụp màn hình cả cửa sổ Revit kèm hộp lỗi. Nếu bấm vào hộp lỗi
  rồi nhấn **Ctrl+C** thì thường chép được chữ trong hộp; dán chữ đó kèm ảnh.
- **Hộp lỗi nói không tìm thấy `AIchatREVIT.Addin.dll`** (thường có chữ "cannot find" hoặc "could not be found"):
  thường do chép lệch thư mục. Mở `…\Addins\<đời>\`: file `AIchatREVIT.addin` và thư mục `AIchatREVIT` phải nằm ngay
  trong đó, không nằm trong một thư mục `Revit2025` chép theo. Chép lại cho đúng, mở lại Revit. Vẫn lỗi thì chụp màn
  hình hộp lỗi và thư mục gửi lại.
- **Không thấy tab AIchatREVIT, không có hộp lỗi nào:** chụp màn hình thư mục `…\Addins\<đời>\` (để thấy đã chép
  những gì) và ghi rõ đời Revit, bản cập nhật (vd 2025.4).
- **Cửa sổ Giới thiệu có dòng CẢNH BÁO:** bản build bị chép nhầm đời. Chép lại đúng thư mục theo bước 2.
- **Cửa sổ Giới thiệu không hiện, thay vào đó là hộp thoại có dòng "Không mở được cửa sổ WPF":** chụp hộp đó gửi lại;
  đây là kết quả quan trọng cho câu hỏi "giao diện WPF có chạy trong Revit đời này không".
- Không gửi file dự án `.rvt` hay dữ liệu dự án thật.

## Gỡ add-in sau khi thử

Đóng Revit, xoá file `AIchatREVIT.addin` và thư mục `AIchatREVIT` trong `%AppData%\Autodesk\Revit\Addins\<đời>\`.
Mở lại Revit: tab AIchatREVIT không còn, không báo lỗi.
