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
