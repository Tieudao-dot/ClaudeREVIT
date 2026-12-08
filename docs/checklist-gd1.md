# Checklist thử tay giai đoạn 1 (khung add-in và khung chat)

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình. Mục đích: xem khung chat của
ClaudeREVIT mở được trong Revit, lặp lại câu cậu gõ (chưa nối Claude), và **trông như một bảng có sẵn của Revit** ở
cả giao diện sáng lẫn tối. Phần "trông có giống Revit không" chỉ cậu kiểm được bằng mắt; mọi màu, cỡ chữ, khoảng cách
đều chỉnh được nhanh ở một file, nên thấy chỗ nào lạc kiểu cứ chụp gửi lại.

Thử trên mỗi nhóm Revit máy cậu có (mỗi nhóm ít nhất một đời):

| Nhóm | Đời Revit | Thư mục trong bản build |
| --- | --- | --- |
| Nhóm cũ (.NET Framework 4.8) | Revit 2024 | `Revit2024` |
| Nhóm .NET 8 | Revit 2025 hoặc 2026 | `Revit2025` hoặc `Revit2026` |
| Nhóm .NET 10 | Revit 2027 | `Revit2027` |

Thời gian: khoảng 15–20 phút cho một đời Revit.

## Bước 1. Tải bản build

1. Mở repo `Tieudao-dot/ClaudeREVIT` trên GitHub (tài khoản `Tieudao-dot`), tab **Actions**.
2. Bấm lần chạy **CI** mới nhất của nhánh **`rvt/gd1-khung-chat`** (luồng chính có thể báo một nhánh mới hơn, vd
   nhánh test giai đoạn 1; khi đó dùng nhánh đó).
3. Dấu tích xanh: làm tiếp. Dấu X đỏ: bấm vào bước có dấu X, chụp phần chữ đỏ gửi lại; vẫn tải bản build nếu có.
4. Cuối trang, mục **Artifacts**, tải `ClaudeREVIT-addin-…` (file `.zip`).
5. Trước khi giải nén: chuột phải file `.zip` → **Properties** → tích **Unblock** nếu có → **OK**.
6. Giải nén. Có các thư mục `Revit2024` … `Revit2027` và file `HUONG-DAN-THU.md` (chính là file này).

## Bước 2. Chép add-in vào Revit

Giống giai đoạn 0. Ví dụ Revit 2025 (đời khác thay số):

1. Đóng Revit.
2. **Windows + R**, gõ `%AppData%\Autodesk\Revit\Addins\2025`, Enter.
3. Nếu đã có bản giai đoạn 0: **xoá** file `ClaudeREVIT.addin` và thư mục `ClaudeREVIT` cũ trước.
4. Chép **cả hai** thứ trong thư mục `Revit2025` của bản giải nén sang: file `ClaudeREVIT.addin` và thư mục
   `ClaudeREVIT`. Trong thư mục `ClaudeREVIT` phải có 6 file `.dll` bắt đầu bằng `ClaudeREVIT.` (có thêm
   `ClaudeREVIT.Chat.Core.dll` so với giai đoạn 0).

## Bước 3. Ribbon và nút Chat

1. Mở Revit. Hộp **Security - Unsigned Add-In** hiện ra thì bấm **Always Load** (hoặc **Load Once**).
2. **Ở màn hình Home (chưa mở dự án):** mở tab **ClaudeREVIT**.
   - **Phải thấy:** nhóm **ClaudeREVIT** có một nút lớn **Chat**, biểu tượng là khung lời thoại màu trắng / xám, viền
     xám đậm, có vài vạch ngang bên trong. **Không còn** biểu tượng vuông màu cam.
   - Dưới tên nhóm có một mũi tên nhỏ: bấm vào thì thả xuống nút **Giới thiệu** (biểu tượng chữ i trong vòng tròn).
   - Bấm **Chat** lúc chưa mở dự án: có thể không có gì hiện ra và có hộp báo "Revit chỉ hiện các bảng … khi đã mở một
     dự án". Đó là bình thường; ghi lại cậu thấy gì.
3. Mở hoặc tạo một dự án (dự án mới từ template mặc định là đủ, không dùng dự án thật).
4. Bấm **Chat**.
   - **Phải thấy:** một bảng tên **ClaudeREVIT** hiện ở **bên phải** cửa sổ Revit (neo vào cạnh phải, có thể nằm chung
     cột với bảng khác).
   - Bảng gồm, từ trên xuống: một thanh có nút **Skill vẽ** (trái) và **Cuộc trò chuyện mới** (phải); vùng tin nhắn có
     sẵn một tin nhãn **Hệ thống**: "Chế độ thử: trả lời giả, lặp lại câu bạn gõ (chưa nối Claude)."; ô nhập có chữ mờ
     "Nhập yêu cầu… (Enter để gửi, Shift+Enter để xuống dòng)" và nút **Gửi**; dòng trạng thái **Sẵn sàng**.
5. Bấm **Chat** lần nữa: bảng ẩn đi. Bấm lại: bảng hiện lại đúng chỗ cũ, tin nhắn cũ còn nguyên.
6. Bấm **Chat** để ẩn / hiện liên tục khoảng 10 lần. **Phải thấy:** không lỗi, Revit không chậm đi.

## Bước 4. Gõ thử

1. Bấm vào ô nhập, gõ `xin chào` (gõ tiếng Việt có dấu bằng bộ gõ cậu hay dùng), nhấn **Enter**.
   - **Phải thấy:** tin nhãn **Bạn** với chữ xin chào (nền xám nhạt hơn một chút); ngay dưới là tin nhãn **Trợ lý** và khoảng nửa giây sau chữ
     **xin chào** hiện dần ra; dòng trạng thái đổi "Đang trả lời (trả lời giả)…" rồi về
     **Sẵn sàng**. Ô nhập trống lại.
   - Trong lúc chờ, nút **Gửi** đổi thành **Dừng**, xong thì về **Gửi**.
2. Gõ `dòng một`, nhấn **Shift+Enter**, gõ `dòng hai`, nhấn **Enter**.
   - **Phải thấy:** Shift+Enter chỉ xuống dòng trong ô nhập, chưa gửi. Enter gửi cả hai dòng; trợ lý lặp lại đúng hai
     dòng.
3. Gõ một câu dài (khoảng 3–4 dòng chữ), nhấn Enter, rồi bấm ngay **Dừng** khi chữ đang hiện.
   - **Phải thấy:** chữ ngừng hiện ngay, tin **Hệ thống** "Đã dừng theo yêu cầu." (hoặc "Đã dừng trước khi có câu trả
     lời."), trạng thái **Đã dừng**, nút trở lại **Gửi**. Gửi câu tiếp theo vẫn chạy bình thường.
4. Thử markdown: dán câu sau vào ô nhập rồi Enter:

   ```
   ## Các bước
   - **Lưới trục** 5 x 4
   - Tường `200 mm`
   1. Một
   2. Hai
   ```

   - **Phải thấy** ở câu trả lời: "Các bước" chữ to đậm; hai dòng gạch đầu dòng có dấu chấm tròn, "Lưới trục" in đậm,
     "200 mm" phông chữ máy đánh chữ trên nền xám; hai dòng đánh số 1. 2.
5. Rê chuột lên một tin nhắn: góc phải hiện chữ **Chép**. Bấm, rồi dán vào Notepad: phải ra đúng nội dung tin.
6. Gõ khoảng 15 câu để danh sách dài ra: thanh cuộn mảnh hiện bên phải; tin mới tự cuộn xuống cuối. Cuộn lên đọc tin cũ
   thì khung không tự nhảy xuống khi đang đọc.
7. Bấm **Skill vẽ**: hiện một ô giải thích "Skill vẽ sẽ có ở bản sau…". Bấm lại thì ẩn.
8. Bấm **Cuộc trò chuyện mới**: các tin nhắn mất, chỉ còn tin **Hệ thống** "Chế độ thử…".
9. **Thử phím tắt của Revit:** bấm vào ô nhập, gõ các chữ như `wa`, `dl` (đây là phím tắt vẽ tường, kích thước của
   Revit). **Phải thấy:** chữ vào ô nhập, Revit **không** chạy lệnh vẽ tường. Nếu Revit chạy lệnh thì ghi lại, đây là
   lỗi quan trọng.

## Bước 5. Neo, thả nổi, gộp tab

1. Kéo thanh tiêu đề "ClaudeREVIT" của bảng ra giữa màn hình: bảng **thả nổi** thành cửa sổ riêng.
2. Kéo nó vào cạnh trái cửa sổ Revit: bảng **neo bên trái**.
3. Kéo nó thả lên bảng **Properties**: thành **tab** chung với Properties (phía dưới có hai tab để chuyển).
4. Đóng Revit rồi mở lại, mở dự án: bảng ClaudeREVIT ở **đúng chỗ cuối cùng** cậu để (Revit tự nhớ).
5. Kéo lại về bên phải cạnh Properties cho bước sau.

## Bước 6. So kiểu với bảng Properties (giao diện sáng)

1. Đặt khung ClaudeREVIT ngay cạnh hoặc ngay dưới bảng **Properties** và **Project Browser**.
2. Chụp **một ảnh cả cửa sổ Revit** thấy cả ba bảng (phím **Windows + Shift + S**).
3. So và ghi lại chỗ khác nhau dễ thấy:
   - phông chữ và cỡ chữ có giống chữ trong Properties không;
   - màu nền, màu viền, đường kẻ chia dòng;
   - nút (Gửi, Skill vẽ…) có giống nút trong Properties (vd **Edit Type**) không;
   - ô nhập có giống ô nhập trong Properties không; viền ô có đổi xanh khi bấm vào không;
   - thanh cuộn.

## Bước 7. Đổi giao diện tối và sáng

1. Vào **File** (hoặc nút **R** góc trái trên) → **Options** → **Colors** → **UI active theme**: chọn **Dark**, bấm
   **OK**. (Revit 2024 trở lên có mục này.)
2. **Phải thấy ngay**, không cần tắt mở khung: khung ClaudeREVIT chuyển nền tối, chữ sáng; biểu tượng nút **Chat** trên
   ribbon chuyển sang bản cho nền tối (nét sáng).
3. Chụp lại một ảnh như bước 6 (khung chat cạnh Properties) ở giao diện tối; ghi chỗ lạc kiểu.
4. Bấm **Giới thiệu** ở giao diện tối: cửa sổ cũng nền tối.
5. Đổi lại **Light**: khung chat về sáng ngay.
6. Nếu có lựa chọn **Use system setting** (theo Windows): chọn nó, rồi đổi Windows giữa sáng / tối (**Settings** →
   **Personalization** → **Colors** → **Choose your mode**). Ghi lại khung chat có đổi theo không. Đây là phần tớ
   **chưa kiểm** được qua tài liệu.

## Bước 8. Phóng to màn hình

1. Windows **Settings** → **System** → **Display** → **Scale**: chọn **125%**. Mở lại Revit nếu Windows yêu cầu.
2. **Phải thấy:** chữ trong khung chat to lên đều, không bị cắt, không chồng lên nhau, không mờ nhoè quá mức; nút
   Gửi vẫn đủ chữ.
3. Lặp lại với **150%** và **200%** (nếu màn hình cho chọn). Mỗi mức chụp một ảnh khung chat.
4. Trả về mức cũ.

## Bước 9. Giới thiệu và đóng mở Revit

1. Bấm mũi tên nhỏ dưới tên nhóm → **Giới thiệu**. **Phải thấy:** cửa sổ có dòng "Bản build cho Revit: <đời đang
   thử>", không có dòng **CẢNH BÁO**. Bấm **Chép thông tin**, dán vào tin gửi lại.
2. Để khung chat đang hiện, gõ một câu dài rồi **đóng Revit ngay** khi chữ đang hiện. **Phải thấy:** Revit đóng bình
   thường, không treo, không hộp lỗi.
3. Mở lại Revit: không hộp lỗi nào của ClaudeREVIT.

## Gửi kết quả

Mỗi đời đã thử một đoạn, ví dụ:

> Revit 2025: bước 3–5 đạt; bước 6 thấy chữ khung chat to hơn Properties một chút (ảnh 1); bước 7 tối đổi ngay (ảnh
> 2), Use system setting không đổi theo; bước 8 150% đạt (ảnh 3); bước 9 đạt. (dán phần "Chép thông tin")

Kèm các ảnh ở bước 6, 7, 8. Đây là bước quan trọng nhất của giai đoạn này: chỉ cậu xác nhận được "khung chat không lạc
kiểu với Revit".

## Thấy lỗi thì làm gì

- **Bấm Chat mà hiện hộp "Khung chat chưa đăng ký được…" hoặc "Không mở / đóng được khung chat":** chụp hộp đó
  (bấm vào hộp rồi **Ctrl+C** thường chép được chữ, dán kèm ảnh).
- **Bảng ClaudeREVIT hiện nhưng chỉ có dòng "Khung chat không mở được…":** chụp cả bảng; đó là lỗi khi dựng giao diện
  WPF trong đời Revit này.
- **Hộp lỗi lúc mở Revit có chữ "ClaudeREVIT gặp lỗi khi khởi động":** chụp hộp lỗi.
- **Gõ chữ trong ô nhập mà Revit chạy lệnh (vd vẽ tường), hoặc Enter / Delete / mũi tên không tác dụng trong ô nhập:**
  ghi đời Revit và phím nào; quay video ngắn nếu được.
- **Đổi sáng / tối mà khung chat không đổi:** đóng mở lại khung bằng nút Chat; vẫn không đổi thì đóng mở Revit. Ghi
  lại cách nào làm nó đổi.
- **Không thấy tab ClaudeREVIT:** chụp thư mục `…\Addins\<đời>\` và ghi đời, bản cập nhật Revit (vd 2025.4).
- Không gửi file dự án `.rvt` hay dữ liệu dự án thật.

## Gỡ add-in sau khi thử

Đóng Revit, xoá file `ClaudeREVIT.addin` và thư mục `ClaudeREVIT` trong `%AppData%\Autodesk\Revit\Addins\<đời>\`.
Mở lại Revit: tab ClaudeREVIT không còn, không báo lỗi.
