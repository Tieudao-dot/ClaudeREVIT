# Checklist thử tay đợt N10: gộp hai làn, "Xem trước" trước khi chạy

Dành cho chủ dự án, làm trên máy Windows có Revit. Không cần biết lập trình. Đợt N10 (nhánh `rvt/nc10-xem-truoc`)
**chưa chạy trên Revit thật** và **chưa thử với Claude Code thật**: máy làm việc là Linux, chỉ build được bốn đời Revit và
chạy test tự động (khung chat, Claude giả, Revit giả). Việc Claude Code thật có làm đúng lời dặn khi bị chặn (liệt kê các
bước còn lại rồi dừng) chỉ kiểm được ở đây.

Thấy gì khác "Phải thấy" thì chụp màn hình khung chat và gửi luồng chính. Thời gian: khoảng 20 phút.

## Chuẩn bị

- Cài bộ cài của lần chạy CI mới nhất trên nhánh này: trang Actions, mục Artifacts, `AIchatREVIT-addin-<commit>`, file
  `installer/AIchatREVIT-Setup-<phiên bản>.exe`. Cách mở file chưa ký số như `HUONG-DAN-THU-GD6.md`.
- Mở Revit, tạo dự án mới từ template mặc định (không dùng dự án thật của khách). Mở khung chat AIchatREVIT, đã đăng
  nhập Claude Code và đã qua màn hình lần chạy đầu.

## 1. Nút "Xem trước"

1. **Phải thấy:** ngay trên nút **Gửi** có nút **Xem trước**, đang **tắt** (không tô đậm). Rê chuột lên nút: chú thích
   nói "Bật: Claude chỉ kể sẽ làm gì, mô hình không đổi…".
2. Bấm **Xem trước**. **Phải thấy:** nút ở trạng thái bật; ngay trên ô nhập có dòng nhắc "Đang bật Xem trước: Claude chỉ
   liệt kê việc sẽ làm, mô hình không đổi…". Bấm lần nữa: dòng nhắc biến mất. Bật lại để làm tiếp.
3. Đổi Revit sang giao diện tối (**File ▸ Options ▸ Colors ▸ UI Theme: Dark**). **Phải thấy:** nút, dòng nhắc và thẻ ở
   phần sau đổi màu theo, chữ đọc rõ; nhìn kỹ nút **Xem trước** lúc bật và lúc tắt trong giao diện tối: phải phân biệt
   được ngay hai trạng thái (bước test N10 chưa xem được ảnh giao diện, xem mục "Phần chưa kiểm được" của
   `docs/ban-giao/nc10-test.md`).
4. (Bước test N10.) Tắt **Xem trước**, gửi một câu dài (ví dụ `Vẽ 20 trục rồi kể tên từng trục.`). Trong lúc Claude đang
   trả lời, **phải thấy:** nút **Xem trước** mờ, bấm không đổi; xong lượt (hoặc bấm **Dừng**) thì bấm lại được. Lý do: chế độ
   chọn lúc bấm Gửi, đổi giữa lượt không đổi gì lượt đang chạy.

## 2. Xem trước "vẽ 4 tường bao"

1. Đang bật **Xem trước**, gõ: `Vẽ 4 tường bao hình chữ nhật 10 × 8 m ở Level 1, cao 3 m, rồi đặt một cửa đi ở tường phía
   nam.` và bấm **Gửi**.
2. **Phải thấy:**
   - Revit **không** hiện hộp hỏi nào; mô hình không có tường mới (xem mặt bằng Level 1); **Edit ▸ Undo** không có bước
     nào tên `AIchatREVIT: …` mới;
   - Claude trả lời bằng một danh sách các bước sẽ làm (bằng tiếng Việt) rồi dừng; không lặp đi lặp lại lệnh vẽ;
   - ngay trên ô nhập hiện thẻ **"Sẽ làm"**: mỗi lệnh vẽ Claude định chạy một dòng, đánh số (ví dụ "1. Vẽ 4 tường …");
     dưới đó một dòng nhỏ "Bước nào cần kết quả của bước trước (ví dụ cửa đặt vào bức tường vừa vẽ) thì chỉ được mô tả bằng
     lời…"; hai nút **Làm thật** và **Thôi**.
3. Ghi lại: bước đặt cửa có nằm trong thẻ không, hay chỉ có trong câu trả lời của Claude (cửa cần tường vừa vẽ, nên Claude
   thường chỉ mô tả bằng lời; cả hai đều chấp nhận được, chỉ cần ghi lại).

## 3. Làm thật

1. Bấm **Làm thật**. **Phải thấy:** nút **Xem trước** tự tắt, dòng nhắc và thẻ biến mất; trong khung chat có tin của bạn
   "Hãy làm đúng các bước vừa xem trước."; Claude vẽ 4 tường (và cửa) như đã liệt kê.
2. **Edit ▸ Undo**: mỗi lệnh vẽ là một bước `AIchatREVIT: …` như thường.
3. Bấm **Ctrl+Z** cho tới khi bỏ hết tường vừa vẽ.

## 4. Xoá vẫn phải hỏi khi làm thật

1. Vẽ lại vài bức tường (Xem trước tắt). Bật **Xem trước**, gõ `Xoá hết tường.` và gửi.
2. **Phải thấy:** **không** có hộp hỏi xoá nào; tường vẫn còn; thẻ "Sẽ làm" có dòng xoá tường.
3. Bấm **Làm thật**. **Phải thấy:** Revit **vẫn hiện hộp hỏi xoá** như thường (Xem trước không bỏ được bước hỏi). Bấm
   **Không**: tường vẫn còn.

## 5. Thôi, lượt không vẽ gì, nhiều bước

1. Bật **Xem trước**, gửi `Vẽ lưới trục 4 × 3 bước 6 m.` **Phải thấy:** mô hình không đổi, thẻ liệt kê đúng lệnh vẽ
   lưới trục (4 × 3, bước 6000 mm). Bấm **Thôi**. **Phải thấy:** thẻ đóng, không gửi gì, mô hình không đổi, nút
   **Xem trước** vẫn bật.
2. Đang bật, gửi `Mô hình có mấy tầng?`. **Phải thấy:** Claude trả lời bình thường (lệnh đọc vẫn chạy); thẻ ghi "Claude
   không định thay đổi gì trong mô hình ở lượt này.", chỉ có nút **Thôi**.
3. Đang bật, gửi `Đặt cột ở 60 vị trí khác nhau, mỗi lần một cột.` (hoặc một yêu cầu Claude phải gọi lệnh vẽ rất nhiều lần).
   **Phải thấy:** thẻ hiện tối đa 50 dòng, dòng cuối "… và N bước nữa."; không có hộp hỏi "quá 50 phần tử" nào.

## 5b. Dừng giữa lượt xem trước (bước test N10)

1. Bật **Xem trước**, gửi `Vẽ 4 tường bao 10 × 8 m ở Level 1, rồi vẽ thêm lưới trục 4 × 3.` và bấm **Dừng** ngay khi
   Claude bắt đầu trả lời. **Phải thấy:** không có thẻ "Sẽ làm"; mô hình không đổi.
2. Tắt **Xem trước**, gửi ngay `Vẽ 1 tường dài 5 m ở Level 1.` **Phải thấy:** chỉ 1 tường mới được vẽ (không có 4 tường bao
   hay lưới trục của lượt bị Dừng); không có thẻ "Sẽ làm".
3. **Ctrl+Z** bỏ tường vừa vẽ.

## 6. Chưa đồng ý lần chạy đầu

1. Xoá file `%LocalAppData%\AIchatREVIT\settings\first-run.json` (hoặc dùng một tài khoản Windows khác), mở lại Revit.
2. Khi màn hình lần chạy đầu còn hiện, nếu bấm được **Xem trước** và **Gửi** thì thử gửi một câu. **Phải thấy:** khung chat
   báo phải đồng ý trước; Claude không chạy; không có thẻ "Sẽ làm".

## 7. Không làm hỏng phần cũ (bước gộp hai làn)

1. Tắt **Xem trước**. Gửi `Vẽ cầu thang từ Level 1 lên Level 2.` rồi bấm **Làm lại câu trước**. **Phải thấy:** dòng nhắc
   bấm Ctrl+Z ghi **1 bước** (không phải 2), dù Revit có thể ghi thêm một bước bên trong tên `AIchatREVIT (bên trong) …`.
2. Đóng file dự án rồi mở lại: lịch sử trò chuyện (N7) còn; gửi tiếp một câu vẽ dầm (N2) chạy bình thường.
3. Gỡ cài đặt AIchatREVIT rồi cài lại: lịch sử, công tắc lịch sử và công tắc ảnh view (`settings\view-images.json`) còn
   nguyên.

## 8. Xem trước khi đổi file và khi lưu cách vẽ (bước NT)

1. Mở hai file dự án A và B. Ở file A bật **Xem trước**, gửi `Vẽ 4 tường bao 10 × 8 m ở Level 1.` **Phải thấy:** thẻ "Sẽ làm".
2. Bấm sang một view của file B. **Phải thấy:** thẻ "Sẽ làm" đóng (không còn nút **Làm thật**); khung chat hiện lịch sử của
   file B; nút **Xem trước** vẫn đang bật. Quay lại file A: không còn thẻ, mô hình A không đổi (muốn làm thì xem trước lại).
3. Vẫn bật **Xem trước**, mở mục Skill vẽ, bấm **Lưu cách vẽ vừa rồi**. **Phải thấy:** cửa sổ xem lại nháp skill hiện ra như
   thường; khung chat **không** hiện thẻ "Claude không định thay đổi gì…".
