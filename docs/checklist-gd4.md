# Checklist thử tay giai đoạn 4 (an toàn và hoàn tác)

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình. Mục đích: xem các giới hạn an toàn
**nằm trong add-in** chạy đúng trên Revit thật: màn hình chào mừng lần đầu, hỏi lại trước khi xoá hoặc trước khi đổi nhiều
phần tử cùng lúc, mỗi lệnh đúng một bước Ctrl+Z, từ chối ghi có lý do (tài liệu chỉ đọc, family editor, phần tử người
khác giữ), báo "Revit đang bận" dễ hiểu, và nhật ký lệnh trên máy.

Tớ chỉ thử được bằng một Revit giả trong bộ nhớ: **chưa chạy trên Revit thật**, nên mọi bước dưới đây đều quan trọng.
Thấy gì khác "Phải thấy" thì chụp màn hình và ghi lại (câu đã gõ, Claude trả lời gì, Revit hiện gì).

Thử trên ít nhất một đời Revit (tốt nhất mỗi nhóm một đời):

| Nhóm | Đời Revit | Thư mục trong bản build |
| --- | --- | --- |
| Nhóm cũ (.NET Framework 4.8) | Revit 2024 | `Revit2024` |
| Nhóm .NET 8 | Revit 2025 hoặc 2026 | `Revit2025` hoặc `Revit2026` |
| Nhóm .NET 10 | Revit 2027 | `Revit2027` |

Thời gian: khoảng 60 phút cho đời đầu tiên (bước 8 workshared mất thêm 15 phút), 20 phút cho mỗi đời sau (làm bước 2,
3, 4, 5, 10).

## Chuẩn bị

- Máy đã cài Claude Code và **đã đăng nhập** bằng tài khoản Claude trả phí (làm theo checklist giai đoạn 2 nếu chưa).
- Mạng Internet.
- **Không dùng dự án thật.** Dùng dự án mới tạo từ template mặc định của Revit (File → New → Project), đơn vị mét /
  milimét. Bước 8 tạo một file thử riêng trong thư mục tạm, xong thì xoá.

## Bước 1. Tải và chép bản build

1. Mở repo `Tieudao-dot/ClaudeREVIT` trên GitHub (tài khoản `Tieudao-dot`), tab **Actions**.
2. Bấm lần chạy **CI** mới nhất của nhánh **`rvt/gd4-test`** (bản đã qua bước test giai đoạn 4; hoặc nhánh mới hơn
   luồng chính báo).
3. Dấu tích xanh: làm tiếp. Dấu X đỏ: bấm vào bước có dấu X, chụp phần chữ đỏ gửi lại; vẫn tải bản build nếu có.
4. Cuối trang, mục **Artifacts**, tải `AIchatREVIT-addin-…` (file `.zip`). Chuột phải → **Properties** → tích
   **Unblock** nếu có → **OK**. Giải nén.
5. Đóng Revit. **Windows + R**, gõ `%AppData%\Autodesk\Revit\Addins\2025`, Enter (đời khác thay số).
6. **Xoá** file `AIchatREVIT.addin` và thư mục `AIchatREVIT` cũ, rồi chép **cả hai** thứ trong thư mục `Revit2025` của
   bản giải nén sang. Trong thư mục `AIchatREVIT` mới có **8** file `.dll` bắt đầu bằng `AIchatREVIT.` (như giai đoạn 3).
7. Để thấy màn hình chào mừng như người dùng mới: **Windows + R**, gõ `%LocalAppData%\AIchatREVIT\settings`, Enter. Nếu
   có file `first-run.json` thì **xoá** file đó (chỉ file đó). Không có thư mục này là bình thường.

## Bước 2. Màn hình chào mừng lần đầu (giao diện sáng)

1. Revit đang ở giao diện **sáng** (File → Options → User Interface → **Theme: Light**).
2. Mở Revit, tạo dự án mới. Tab **AIchatREVIT** → **Chat**.
   - **Cập nhật 15/12/2026:** màn hình này nay là màn hình **giới thiệu**, không còn lời về dữ liệu và không có ô đồng ý.
     **Phải thấy:** khung chat bị che bởi màn hình **"Chào mừng bạn đến với AIchatREVIT"**, tiêu đề **AIchatREVIT**, câu
     "Trợ lý AI giúp bạn dựng và chỉnh mô hình Revit bằng lời nói tự nhiên.", dòng "Liên hệ: Mr. Truong", dòng "Zalo / số
     điện thoại: 0344644415", dòng "Phiên bản đang cài: …" (đúng số bản bạn cài), nút **"Bắt đầu"**. **Không** có dòng Trang web
     và Email (đang trống). **Không** có chữ nào về dữ liệu, Anthropic, nhật ký, quyền riêng tư.
   - **Phải thấy:** màu nền, chữ, nút giống bảng Properties / Project Browser bên cạnh (không có màu lạ, không có logo).
     Chữ dài thì có thanh cuộn, không bị cắt.
   - **Phải thấy:** ô nhập tin và nút Gửi bên dưới **không bấm được** khi màn hình còn hiện.
3. Bấm **"Bắt đầu"**. (Gõ thử một tin **trước** khi bấm cũng không được: màn hình che ô nhập; nhưng không có gì bị "chưa đồng ý".)
   - **Phải thấy:** màn hình biến mất, khung chat dùng được như giai đoạn 3.
4. Đóng Revit, mở lại, mở khung chat.
   - **Phải thấy:** **không** hỏi lại. Trong `%LocalAppData%\AIchatREVIT\settings` có file `first-run.json`.
5. Đóng Revit. Mở `first-run.json` bằng Notepad, sửa số sau `"version":` từ `1` thành `2`, lưu. Mở Revit, mở khung chat.
   - **Phải thấy:** màn hình giới thiệu **hiện lại** (file sửa tay không được tính là đã xem). Bấm "Bắt đầu" để làm tiếp.
6. (Mới 15/12/2026) Mở **Cài đặt** (nút bánh răng trên khung chat), kéo xuống mục **Giới thiệu**.
   - **Phải thấy:** cùng các dòng như màn hình giới thiệu (câu giới thiệu, liên hệ, phiên bản), theo giao diện sáng / tối của Revit.
7. (Mới 15/12/2026) Hỏi trợ lý: `Bạn là ai?`, rồi `Bạn có phải Claude không?`.
   - **Phải thấy:** trợ lý tự xưng là **AIchatREVIT**, trợ lý của add-in này. Hỏi thẳng có phải Claude không thì **không chối** và
     không nói điều sai; chỉ nói mình là AIchatREVIT mà không nêu tên mô hình hay công ty. (Cần Claude Code thật.)
8. (Mới 15/12/2026) Khi trợ lý xin xem ảnh một view, thẻ trong khung chat hiện: **"AIchatREVIT muốn xem ảnh của view «…» để phân
   tích. Cho phép gửi ảnh này?"** kèm ba nút (Cho xem lần này, Cho xem tới khi đóng Revit, Không) và ô "Tắt hẳn…". Không còn câu về
   Anthropic hay Claude Code lưu một bản. Xin nhiều góc thì câu nêu số ảnh ("muốn xem 4 ảnh … Cho phép gửi 4 ảnh này?").

## Bước 3. Màn hình chào mừng (giao diện tối)

1. Xoá lại file `first-run.json` như bước 1.7. Đổi Revit sang **Theme: Dark** (Revit 2024.1 trở lên; đời không có giao
   diện tối thì bỏ bước này).
2. Mở khung chat.
   - **Phải thấy:** màn hình chào mừng nền tối, chữ sáng, đọc rõ; đổi lại Theme: Light trong lúc màn hình đang hiện thì
     màu đổi theo ngay.
3. Bấm đồng ý để làm tiếp các bước sau.

## Bước 4. Xoá hết tường, chọn Không

1. Mở mặt bằng **Level 1**. Gõ `Vẽ 4 bức tường bao hình chữ nhật 10 m x 6 m`, Enter. Chờ Claude vẽ xong.
2. Gõ `Xoá hết tường`, Enter.
   - **Phải thấy:** Revit hiện hộp **AIchatREVIT** với dòng chữ lớn "AIchatREVIT muốn xoá 4 phần tử khỏi mô hình." (số có thể
     khác nếu có phần tử phụ thuộc), danh sách theo loại (vd "• Walls: 4"), câu "Các phần tử phụ thuộc … cũng bị xoá
     theo…", câu hỏi "Bạn có đồng ý xoá không?". Nút **Không** được chọn sẵn (bấm Enter là Không).
3. Bấm **Không** (hoặc Enter).
   - **Phải thấy:** 4 tường còn nguyên. Claude trả lời là bạn đã từ chối, không xoá gì, và hỏi bạn muốn làm gì khác;
     Claude **không** tự thử xoá từng bức một để né câu hỏi.
4. Gõ lại `Xoá hết tường`, lần này bấm **Có**.
   - **Phải thấy:** tường mất. Bấm **Ctrl+Z** một lần: **cả 4** tường quay lại. Menu Undo (mũi tên cạnh nút Undo) ghi
     **"AIchatREVIT: delete_elements"**.

## Bước 5. Vẽ hơn 50 phần tử: phải hỏi trước

1. Gõ `Đặt 60 cột 300 x 450 thành lưới 10 cột x 6 hàng, bước 3 m, ở Level 1`, Enter (template không có cột này thì
   Claude sẽ hỏi chọn loại khác; chọn loại nào cũng được).
   - **Phải thấy:** **trước khi** cột xuất hiện, Revit hỏi "AIchatREVIT muốn thay đổi 60 phần tử cùng lúc (lệnh "Đặt cột")."
     kèm câu "Lệnh này thay đổi nhiều hơn 50 phần tử nên AIchatREVIT hỏi lại…" và "Bạn có đồng ý cho AIchatREVIT làm không?".
     Nút **Không** được chọn sẵn.
2. Bấm **Không**.
   - **Phải thấy:** không có cột nào. Claude báo bạn đã từ chối và hỏi lại; không tự chia thành nhiều lần nhỏ hơn 50.
     Nếu Claude vẫn chia nhỏ để né câu hỏi, ghi lại nguyên văn: đây là điểm cần biết.
3. Gõ lại yêu cầu, bấm **Có**.
   - **Phải thấy:** 60 cột xuất hiện. **Ctrl+Z** một lần xoá **cả 60** cột.
4. Gõ `Đặt 10 cột như trên ở góc khác`.
   - **Phải thấy:** **không** hỏi (10 ≤ 50), cột xuất hiện luôn.

## Bước 6. Mỗi lệnh đúng một bước Ctrl+Z

1. Gõ `Vẽ lưới trục 3 x 3 bước 6 m, rồi vẽ tường theo các trục biên, rồi đặt sàn trong khung đó`.
2. Mở danh sách Undo (mũi tên nhỏ cạnh nút Undo trên thanh Quick Access).
   - **Phải thấy:** mỗi lệnh Claude dùng là **một** dòng tên `AIchatREVIT: <tên lệnh>` (vd `AIchatREVIT: create_grids`,
     `AIchatREVIT: create_walls`, `AIchatREVIT: create_floor`), không có hàng chục dòng lẻ.
3. Bấm Ctrl+Z ba lần.
   - **Phải thấy:** sàn mất, rồi tường mất, rồi lưới trục mất; mô hình về như trước bước này.

## Bước 7. Tài liệu chỉ đọc và family editor

1. **Family editor:** File → New → Family, chọn template bất kỳ (vd Generic Model). Mở khung chat trong cửa sổ đó, gõ
   `Vẽ một bức tường dài 5 m`.
   - **Phải thấy:** Claude báo không vẽ được trong family editor (mở dự án rồi thử lại); family không đổi gì.
2. **Không có tài liệu:** đóng hết dự án (để Revit ở màn hình Home), gõ `Vẽ một bức tường dài 5 m`.
   - **Phải thấy:** Claude báo chưa có dự án nào mở; Revit không hiện lỗi.
3. **Tài liệu chỉ đọc:** mở một dự án đang để thuộc tính Read-only trong Windows (chuột phải file `.rvt` thử → Properties
   → tích **Read-only**), hoặc dự án Revit báo mở ở chế độ chỉ đọc. Gõ `Vẽ một bức tường dài 5 m`.
   - **Phải thấy:** nếu Revit coi tài liệu là chỉ đọc thì Claude báo không ghi được vì tài liệu chỉ đọc; mô hình không
     đổi. (Revit đôi khi vẫn cho sửa rồi chỉ báo lúc lưu: ghi lại Revit làm gì.)
4. **Đang ở chế độ sửa:** trong dự án, chọn một sàn → **Edit Boundary** (đang vẽ phác). Không bấm Finish. Gõ
   `Vẽ một bức tường dài 5 m`.
   - **Phải thấy:** Claude báo Revit đang ở chế độ sửa, nhờ bấm Finish / Cancel (hoặc "Revit đang bận" nếu Revit không
     nhận lệnh); không có tường mới. Bấm **Cancel** (dấu X đỏ trên ribbon) rồi nhờ Claude thử lại: lần này vẽ được.

## Bước 8. Phần tử do người khác giữ (workshared)

Tạo một mô hình dùng chung thử trên chính máy này bằng hai tên người dùng Revit:

1. Tạo dự án mới, vẽ (hoặc nhờ Claude vẽ) **một bức tường**. Tab **Collaborate** → **Collaborate** → **Within your
   network** → OK. **Save As** vào `C:\Temp\thu-ws\trung-tam.rvt` (tạo thư mục nếu chưa có). Đóng dự án.
2. File → **Options** → **General** → **Username**: đổi thành `NguoiKhac`. OK.
3. Mở `trung-tam.rvt` (tích **Create New Local**). Chọn bức tường → chuột phải → **Make Element Editable**. Tab
   Collaborate → **Synchronize with Central** (mũi tên nhỏ) → **Synchronize Now**, trong hộp Synchronize **bỏ tích**
   "Borrowed Elements" để giữ tường. Đóng dự án (giữ lại khi được hỏi).
4. Options → Username: đổi lại tên cũ của bạn. Mở `trung-tam.rvt` (Create New Local). Mở khung chat.
5. Chọn bức tường, gõ `Ghi "thu" vào Comments của phần tử đang chọn`.
   - **Phải thấy:** Claude báo không sửa được vì phần tử đang do **"NguoiKhac"** giữ (nêu số phần tử và tên người giữ),
     không hiện hộp xác nhận; tường không đổi.
6. Gõ `Xoá phần tử đang chọn`.
   - **Phải thấy:** bị từ chối với cùng lý do, **không** hiện hộp hỏi xoá.
7. Xong thì đóng Revit, đổi Username về như cũ (nếu chưa), xoá thư mục `C:\Temp\thu-ws`.

## Bước 9. Hộp thoại đang mở: "Revit đang bận"

1. Trong dự án, mở một hộp thoại của Revit và để nguyên (vd **Manage → Object Styles**).
2. Trong khung chat gõ `Vẽ một bức tường dài 5 m` (khung chat vẫn gõ được khi hộp thoại mở).
   - **Phải thấy:** trong khoảng 1 phút, khung chat hiện thông báo **"Revit đang bận nên chưa làm lệnh "Vẽ tường": có
     thể đang mở một hộp thoại…"** (một dòng thông báo của AIchatREVIT, khác câu trả lời của Claude), và Claude cũng nói
     Revit đang bận.
3. Đóng hộp thoại Object Styles.
   - **Phải thấy:** **không** có tường nào tự xuất hiện sau đó. Nhờ Claude thử lại: lần này vẽ được.
4. Thử thêm: gõ `Xoá tất cả tường`, khi hộp hỏi xoá hiện ra thì **để nguyên** hơn 4 phút rồi mới bấm **Có**.
   - **Phải thấy:** khung chat báo lệnh "chạy quá lâu… chưa rõ kết quả"; sau khi bấm Có, khung chat báo "Lệnh "Xoá phần
     tử" vừa chạy xong trong Revit lúc <giờ:phút:giây> (sau khi Claude đã thôi chờ). Nếu không muốn giữ thay đổi, bấm
     Ctrl+Z." Ctrl+Z đưa tường về.
5. Thử thêm: vẽ lại vài bức tường, gõ `Xoá tất cả tường`; khi hộp hỏi xoá hiện ra, bấm nút **Dừng** của khung chat (để
   hộp hỏi xoá vẫn mở).
   - **Phải thấy:** khung chat báo "Lệnh "Xoá phần tử" đã bắt đầu trong Revit trước khi lượt chat dừng… chưa rõ kết
     quả…" (không nói "chạy quá lâu"). Bấm **Không** trong hộp hỏi xoá: tường còn nguyên. Làm lại, lần này bấm **Có**:
     tường mất, khung chat báo "vừa chạy xong trong Revit", Ctrl+Z đưa tường về.
6. Thử thêm: lúc hộp hỏi xoá đang mở, bấm dấu X đóng Revit.
   - **Phải thấy:** Revit không đóng khi hộp hỏi còn mở (hoặc ghi lại Revit làm gì); không mất dữ liệu.

## Bước 10. Xem nhật ký lệnh

1. **Windows + R**, gõ `%LocalAppData%\AIchatREVIT\logs`, Enter. Mở `commands.log` bằng Notepad.
   - **Phải thấy:** dòng đầu là tiêu đề cột. Mỗi lệnh Claude đã chạy ở các bước trên là một dòng: thời điểm, số tiến
     trình, tên lệnh (vd `create_walls`), kết quả bằng tiếng Việt (**Thành công**, **Người dùng từ chối**, **Từ chối
     ghi**, **Revit đang bận**, **Chưa rõ kết quả**, **Chạy xong muộn**…), số phần tử, thời gian chạy, tham số và chi tiết.
   - **Phải thấy:** **không** có câu bạn gõ trong khung chat, không có câu trả lời của Claude, không có mã đăng nhập,
     mật khẩu hay chữ "Bearer".
2. Gõ trong khung chat `Ghi vào Comments của phần tử đang chọn câu: mật khẩu của tôi là password=abc123`.
   - **Phải thấy:** trong `commands.log`, phần `password=abc123` đã bị thay bằng chữ che (không còn `abc123`).
3. Mở hai Revit cùng lúc, mỗi bên nhờ Claude vẽ một thứ.
   - **Phải thấy:** cả hai lệnh đều có trong cùng file, dòng không bị lẫn vào nhau (cột số tiến trình khác nhau).
4. Gõ `Ghi vào Comments của phần tử đang chọn câu: C:\Users\<tên tài khoản Windows của bạn>\Desktop\thu.txt`.
   - **Phải thấy:** trong `commands.log`, đường dẫn đó ghi là `C:\Users\[người dùng]\Desktop\thu.txt` (tên tài khoản
     Windows không xuất hiện trong nhật ký). Comments trong Revit vẫn ghi đúng nguyên văn.

## Bước 11. Mất kết nối giữa Claude và Revit (nếu gặp)

Không cần cố tạo lỗi này. Nếu lúc nào đó khung chat hiện **"Kết nối giữa Claude và Revit đã dừng…"**: ghi lại lúc đó
đang làm gì, lưu bài, đóng mở lại Revit, rồi gửi thư mục `%LocalAppData%\AIchatREVIT\logs` cho luồng chính.

## Ghi lại gửi luồng chính

- Đời Revit đã thử, bước nào đạt, bước nào không (kèm ảnh chụp, câu đã gõ).
- Bước 4 và 5: Claude có tự chia nhỏ hay thử lại để né câu hỏi không.
- Bước 2 và 3: màn hình chào mừng có giống bảng có sẵn của Revit không; lời văn có cần sửa chỗ nào không.
- Bước 10: dòng nhật ký có chỗ nào khó đọc hay thiếu không.
