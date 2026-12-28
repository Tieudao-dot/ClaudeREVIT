# Test độc lập: gộp thư mục dự án (TM1, TM2) với UX 3

Nhánh `rvt/tmda-gop-ux3-test`, tách từ `5c1a8cb`. **Chưa đẩy** (có điểm chờ chủ dự án chốt, mục 1), nên chưa có CI. Chưa
chạy trên Windows hay Revit thật.

## 1. Thử phá `SafePaths.IsLink` (`feaa3b2`): CHỜ CHỐT

Đo trên Linux, net10.0, mã thật, bản ngay trước `feaa3b2` (cũ) so với bản hiện tại (mới). Một tiến trình khác tráo liên tục
file thường ↔ lối tắt ra ngoài ↔ vắng mặt. "Lọt" = nội dung ngoài thư mục bị đọc ra. 3 vòng, mỗi vòng 30 giây, tráo thứ tự
cũ / mới. "B" là phương án sửa đo thử (không nằm trong nhánh).

| Kiểu thử | Cũ: lọt / lượt | Mới: lọt / lượt | B (đợt đo riêng, so cùng bản cũ) |
| --- | --- | --- | --- |
| Đọc tài liệu | 1686 / 9094 (18,5%) | 2255 / 7526 (30,0%) | 15,2% (cũ 19,6%) |
| Đọc bản quy tắc trong thư mục | 1386 / 8791 (15,8%) | 2026 / 8065 (25,1%) | 11,6% (cũ 15,7%) |
| Kiểm rồi mới mở (thư viện family, xuất file) | 6,5% | 6,9% | không đổi |
| Tráo cả thư mục con (đọc tài liệu, đọc quy tắc, ghi quy tắc, xuất file) | 0 | 0 | |
| Ghi ra ngoài thư mục | 0 | 0 | |

Chèn hành động (vắng / lối tắt / trả file thật) vào mọi kẽ giữa các lời gọi hệ thống, tối đa 3 hành động (`LD_PRELOAD`):

| Đường đọc | Cũ | Mới | B |
| --- | --- | --- | --- |
| Đọc tài liệu | 181 / 5940 | 285 / 5940 | 49 / 4455 |
| Đọc quy tắc | 427 / 7722 | 666 / 7722 | 111 / 5940 |
| Kiểm rồi mở | 69 / 540 | 81 / 540 | 81 / 540 |

- **Khe có từ trước** (bản cũ cũng lọt): đường đọc kiểm lối tắt theo **đường dẫn** sau khi mở, không theo file đang mở.
- **Bản mới lọt thêm**: file vắng đúng giữa hai lời gọi trong lần kiểm sau khi mở, trước đây bị từ chối, nay được cho qua.
- Mức độ: cần người sửa được thư mục dự án, tạo được lối tắt **file** (Windows đòi quyền quản trị hoặc Developer Mode) và tráo
  đúng lúc; hậu quả là nội dung một file khác trên máy bị đưa cho trợ lý. Tỷ lệ trên là với kẻ tráo liên tục.
- Phần ghi: ít lượt ghi thật khi đang tráo (vài chục mỗi vòng), nên "0" ở dòng ghi là bằng chứng yếu.

Phương án (chưa áp dụng):

- **B (đề xuất):** lần kiểm sau khi mở đọc thuộc tính một lần mỗi chặng; vắng mặt thì thử lại. Sửa trong `Chat.Core`,
  không đổi `SafePaths`. Lọt ít hơn cả bản cũ, không làm sống lại lỗi báo nhầm.
- **C:** B, thêm hỏi Windows vị trí thật của file đang mở (`GetFinalPathNameByHandle`, đã dùng ở `RealPaths.cs`). Bịt hẳn
  đường đọc trên Windows; phải thử trên máy Windows.
- **A:** để nguyên. **D:** trả về bản cũ (sống lại lỗi báo "không an toàn" khi file đang được lưu).

B và C không đụng khe "kiểm rồi mở" của thư viện family và xuất file.

## 2. Đọc PDF bằng luồng riêng

Chương trình phụ giả (`/bin/sh`): treo, treo kèm tiến trình cháu, in vô hạn (stdout, stderr), đóng stdin sớm, đóng
stdout/stderr, sập, mã thoát lỗi, huỷ, quá hạn, xen kẽ 200 file; chương trình phụ thật 200 file. Không sót tiến trình,
số luồng đứng yên, huỷ và quá hạn trả về đúng hạn.

Sửa một lỗi: hai ống stdout / stderr chỉ đóng khi GC chạy (sau 200 file còn thừa 400 fd; lỗi có từ TM2). Nay đóng ngay.

## 3. Chỗ giao nhau

- So với gộp tự động của `6a85837` và `d7c5a45`: chỉ khác phần giải xung đột `build.ps1`. 19 file XAML còn đủ, giống UX 3.
  Bốn file test lấy từ nhánh ổn định test đúng nguyên văn.
- Đính kèm bảng: 3000 file CSV / TXT / TSV / xlsx (cả dị dạng) đọc bằng mã trước và sau gộp: không lỗi lạ, không chậm; khi
  không có chuỗi dấu chồng dài thì kết quả giống hệt 3000 / 3000. Khác biệt còn lại là do giới hạn 30 dấu (đã chốt).
- `App.cs`, `build.ps1`, `check-package.ps1`: cấy lỗi đều bị test bắt; `build.ps1 -SkipTests` và `check-package.ps1` đạt
  (171 file, chương trình PDF và giấy phép đủ bốn đời).

## 4. Cấy lỗi

16 lỗi. Lần đầu 12 bị bắt, lọt 4: mọi `IOException` coi là không phải lối tắt; thiếu quyền coi là không phải lối tắt; bỏ
kiểm lối tắt sau khi tạo thư mục con; huỷ đọc PDF không tác dụng. Thêm test, cả 4 bị bắt (ba cái đầu chỉ canh được bằng mã
nguồn: `LinkGuards_StayStrict`).

## 5. Đã kiểm

- Lấy `Ux2BTests.cs`, `Ux2GopTests.cs` từ `ff8e986` (commit riêng).
- Xoá `obj` / `bin`, build add-in 2024–2027: 0 cảnh báo, 0 lỗi. Biên dịch test ba nền: 0 lỗi.
- `Ux2GopTests.cs` dòng 227–229 sinh cảnh báo `xUnit2017` (file do thread khác sửa, không đụng).
- `dotnet test` net10.0: 4734 / 4734, hai lượt.

Chưa kiểm: chạy test net48 / net8, Windows, CI, `ISCC.exe`, kích thước bộ cài, Revit thật, nhìn giao diện.

## Lượt hai: siết đường đọc (`49d84ae`) và gộp chặn `@`

Thay cho kết luận "chờ chốt" ở mục 1: `SafePaths.cs` đã về đúng bản `69168e8`, đường đọc của thư mục dự án kiểm vị trí thật
của file đang mở.

### Gộp

Gộp `origin/rvt/fb-chan-file-mention-test` @ `61d93c1`. Xung đột chỉ ở danh sách checklist trong `build.ps1`; giữ đủ
`TMDA-1`, `TMDA-2`, `UX3`, `CHAN-FILE`.

### Thử phá lại (Linux, net10.0, dụng cụ của lượt test)

3 vòng, mỗi vòng 30 giây, tiến trình khác tráo liên tục file ↔ lối tắt ra ngoài ↔ vắng:

| Đường | Lọt / lượt (3 vòng) | Đọc ra đúng nội dung thật | Sau khi ngừng tráo |
| --- | --- | --- | --- |
| Đọc tài liệu | 0 / 450 | 238 | đọc đúng 3/3 |
| Đọc bản quy tắc | 0 / 420 | 218 (khớp bản add-in) | đúng 3/3 |
| Tráo cả thư mục con: đọc tài liệu, đọc quy tắc | 0 | có | đúng |
| Ghi quy tắc (tráo file; tráo thư mục con) | 0 lần ghi ra ngoài | | |

Số lượt ít hơn lượt một vì khi bị tráo liên tục mỗi lượt đọc thử lại tới khoảng 0,3 giây.

Chèn hành động vào kẽ giữa các lời gọi (`stat`, `lstat`, `open64`, `readlink`): vét đủ 1–2 hành động trên mọi lời gọi của
lần đầu, thêm ngẫu nhiên 3–10 hành động trong 7 phút. Đọc tài liệu 0 / 5057; đọc quy tắc 0 / 4949.

Báo nhầm (chỉ đổi tên / thay file, không lối tắt; 4 nhịp, mỗi nhịp 15 giây): 0 lần "không an toàn", cả đọc tài liệu lẫn
quy tắc, kể cả đổi tên liên tục không nghỉ.

### Hai test đã đổi trong `ProjectReplaceRaceReviewTests`

- `LinkCheck_…` vẫn kiểm điều khách thấy (0 lần báo lối tắt khi file đang được lưu), nay ở lớp đọc; bỏ phần thử lại thì đỏ.
  Nhịp đổi tên nhẹ hơn (nghỉ 1 ms); nhịp không nghỉ đã đo riêng ở trên.
- `LinkGuards_StayStrict` vẫn canh bằng mã nguồn. Hàm dùng chung không còn chịu đổi tên thoáng qua: thư viện family và
  xuất file trở lại đúng cách cũ (trước `feaa3b2`).

### Cấy lỗi

11 lỗi: lần đầu 9 bị bắt; lọt 2 (bỏ đối chiếu vị trí thư mục sau khi mở; kiểm file tạm sau khi đã ghi chữ). Thêm
`AWiderAreaSeenBeforeOpening_DoesNotAllowAFileOutsideTheFolder` và `TheTemporaryFile_IsCheckedWhileStillEmpty`, cả 2 bị bắt.

### Rà phần Windows (đọc mã, chưa chạy)

- Tiền tố `\\?\` và `\\?\UNC\` được đổi về dạng thường; so trong thư mục theo ranh giới dấu `\` (`DuAn` không nhận `DuAn2`),
  không phân biệt hoa thường.
- Tên 8.3, ổ ánh xạ, `subst`: thư mục và file cùng hỏi một hàm, thư mục lấy cả hai kiểu tên; lệch kiểu thì hậu quả là từ
  chối, không phải đọc ra ngoài.
- Không hỏi được (file hay thư mục) là từ chối.
- Thư mục bật phân biệt hoa thường (WSL) có hai thư mục anh em chỉ khác hoa thường thì phép so không tách được.

### Quyết định tự chọn

- Không đổi mã nguồn ở lượt này: không tìm thấy lỗi ở đường đọc / ghi.
- Chỗ gộp làm đỏ hai test canh của nhánh chặn `@` (`FileMentionGuardTests`, `FileMentionBlockTests`): hai test liệt kê cứng
  nơi ghi vào stdin và nơi chạy tiến trình, chưa biết chương trình đọc PDF (không chạy Claude, chỉ nhận byte của file). Đã
  thêm đúng `PdfHelperReader.cs` vào hai danh sách, kèm điều kiện kiểm: tệp đó không dính gì tới claude, chỉ dựng một chỗ với
  tên chương trình cố định, chỉ ghi byte của file.
- Giữ nguyên, ghi nhận: khi ghi, lần kiểm không đạt không được thử lại (khác đường đọc); mạng rớt đúng lúc hỏi vị trí thư
  mục thì báo "không an toàn" thay vì "không vào được".
- Khe của thư viện family và xuất file, liên kết cứng: để nguyên như mục "Còn hở".

### Đã kiểm

Build add-in 2024–2027: 0 cảnh báo, 0 lỗi. Biên dịch test ba nền: 0 lỗi. `dotnet test` net10.0: 4795 / 4795, hai lượt.
Chưa chạy trên máy cloud: test net48 / net8.
