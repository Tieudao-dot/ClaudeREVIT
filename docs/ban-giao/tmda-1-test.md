# Bàn giao test độc lập TM1 (thư mục dự án)

Nhánh `rvt/tmda-1-loi-test`, tách từ `rvt/tmda-1-loi` @ `a36e9ed`.

## Đã sửa

| Lỗi | Khách gặp gì |
| --- | --- |
| Word lồng hàng vạn tầng gây tràn ngăn xếp (cả đường nhập skill đã có từ trước) | Revit tắt ngang. Nay báo file hỏng (trần 256 tầng XML, số kỹ thuật) |
| Word / Excel giải nén quá 20 MB báo "hỏng" | Nay báo "quá lớn" |
| Thư mục con bị xoá giữa lúc liệt kê bị coi là thư mục OneDrive | Nay ghi "không mở được" |
| "Lấy lại bản trước" đè được danh sách do bản add-in mới hơn ghi | Nay không cho lấy lại |
| Tên file chứa nửa cặp surrogate (NTFS cho phép) làm chuẩn hoá chữ ném lỗi | Danh sách không còn hỏng vì một tên lạ |

Test mới: `tests/AIchatREVIT.Tests/Projects/ProjectAdversarialTests.cs`. `build.ps1` thêm một dòng chép checklist mới
(test `BuildScript_CopiesEveryChecklist…` bắt buộc).

## Đối chiếu

- Các chốt mục 9 đến 13 và con số mục 6, 11 mà TM1 phải làm: có trong mã, đúng số. Số của TM2 đến TM4 mới khai báo.
- Hồi quy: so bản `69168e8` với bản này trên 6 000 bộ mẫu sinh ngẫu nhiên (hạt giống 0 đến 5999; Excel đính kèm, Word
  nhập skill, CSV qua `Read` / `Parse` / `TryParsePasted`): kết quả giống hệt.

## Cấy lỗi

37 chỗ (lối tắt, mọi ngưỡng, dấu vân tay, chống ghi đè, ghi bù, chặn đồng bộ, kho hỏng, hạn chờ, DTD, độ sâu XML).
Lượt đầu 4 chỗ không đỏ: đúng 5 MB, tên quy tắc NFD, hạn chờ, kiểm lối tắt sau khi mở. Đã thêm test cho ba chỗ đầu.
Chỗ cuối không có điểm chen giữa hai lần kiểm nên chưa test được.

## Còn lại, chờ quyết

1. **Thư mục nằm bên trong một lối tắt** vẫn được nhận (chỉ kiểm chính thư mục được chọn). Lối tắt đó trỏ vào OneDrive
   thì có thể lọt chặn. Phương án: (a) từ chối mọi lối tắt ở thư mục cha; (b) lần ra đường dẫn thật rồi mới xét đồng bộ
   (đề xuất); (c) để nguyên.
2. **Hạn 60 giây chỉ tính lúc lấy byte từ đĩa, không tính lúc phân tích.** File cố ý: `.xlsx` 42 KB mất 43 giây;
   `.csv` 5 MB toàn dấu tổ hợp chạy quá 5 phút (nút đính kèm bảng đang có dùng chung đoạn làm sạch ô). Phương án:
   (a) tính cả phân tích vào 60 giây, và giới hạn chuỗi dấu tổ hợp (đề xuất); (b) chỉ cho bấm Dừng ở TM3; (c) để nguyên.
3. **Ổ mạng treo:** kiểm quy tắc chờ 60 giây cho từng file (10 file là 10 phút); lúc lưu giữ khoá kho nên Revit thứ hai
   báo "bận" sau 10 giây. Đề xuất: gặp file đầu không mở được thì thôi các file sau.
4. **Một bản quy tắc trong add-in mất hoặc hỏng** làm `Check` và `EffectiveRules` lỗi cả dự án. Đề xuất: bỏ riêng file
   đó và báo tên.

Nhỏ, cho các việc sau: `WindowsSyncRoots` gộp hai nguồn registry trong một `try` (nguồn đầu lỗi thì bỏ luôn nguồn
chính; nên tách); file tạm `~$…` của Word hiện trong danh sách và đọc ra "hỏng"; chưa chặn chọn cả ổ đĩa làm thư mục.

## Test chập chờn (đọc mã, không sửa)

Cả bốn nằm trong file TM1 không đụng, lỗi do cách viết test:

- `SettingsTests.OpeningTheSettings…`: danh sách model lấy bằng `Task.Run` với bản giả trả ngay, nên có thể xong trước
  dòng `Assert.True(ModelsLoading)`.
- `DispatcherTests.StillRunning…`: chờ luồng nền bắt đầu trong 5 giây; máy bận thì quá.
- `DeviceServiceTests.UnreadableFileForAMoment…`: `Task.Delay(120)` thức muộn quá hạn khoá 3 giây thì dòng mới không
  được ghi.
- `McpServerTests.SlowClient…`: chờ máy chủ đóng kết nối trong 10 giây thật.

Ba cái sau phụ thuộc tải máy; test TM1 có thêm việc nặng (60 000 đầu vào CSV) nên có thể làm tần suất nhỉnh lên, chưa
đo.

## Chưa kiểm được

Mọi thứ cần Windows (xem `docs/checklist-tmda-1.md`): net48 chỉ biên dịch; junction, UNC, registry, OneDrive thật,
đường dẫn dài, `File.Replace` trên exFAT / ổ mạng, ổ có Data Deduplication; tên surrogate lẻ chỉ test ở mức hàm.

# Lượt hai: phần viết ở lượt bốn

Agent khác, chưa viết phần này. Nhánh `rvt/tmda-1-loi-test`, xuất phát `883d50a`.

## Đã sửa

| Mức | Lỗi | Khách gặp gì |
| --- | --- | --- |
| Theo chốt 14.7 | Nguyên ổ chung `\\máy\chia-sẻ` còn được nhận | Nay từ chối như cả ổ đĩa (cả `\` cuối, `\\?\UNC\`); `D:`, `\\?\D:\` cũng báo cùng lý do thay vì "đường dẫn không hợp lệ" |
| Nhẹ | File `~$….md` Word tạo cạnh file quy tắc đang mở hiện trong danh sách nhập quy tắc | Nay không hiện |
| Nhẹ, chỉ nêu qua đọc mã | Bản quy tắc trong add-in bị phiên Revit khác giữ chốc lát bị báo "hỏng", không áp dụng lượt đó | Nay thử đọc lại (tối đa khoảng 300 ms) |

Test mới: `ProjectRound4AdversarialTests.cs`.

## Đối chiếu và thử phá

- 10 điểm mục 14: có trong mã; điểm 7 thêm ở lượt này.
- Hồi quy với `69168e8`: bộ sinh mẫu viết mới, 60 000 hạt giống × 6 đường (Markdown, xuất rồi nhập skill Word, Word dựng tay có
  chuỗi kiểu và đánh số, Excel đính kèm, CSV đính kèm, chữ dán) = 360 000 kết quả giống hệt (bỏ thuộc tính `Extras` mới). Mẫu
  không có dãy quá 30 dấu.
- 20 file cố ý nặng trong giới hạn dung lượng: chậm nhất khoảng 1,5 giây, không còn ăn CPU sau khi quá hạn.
- Hai "phiên" lưu, kiểm, đọc, lấy quy tắc áp dụng xen kẽ 40 giây (Linux): không lỗi, không lệch hai bản, không báo hỏng nhầm.
- P/Invoke `RealPaths`: đối chiếu tài liệu `GetFinalPathNameByHandleW` (MicrosoftDocs/sdk-api): giá trị trả về khi thiếu bộ đệm,
  cờ 0 và 8, ghi chú SMB, tiền tố `\\?\`. Không thấy lỗi qua đọc mã; chưa chạy trên Windows.

## Cấy lỗi

32 chỗ. Lượt đầu chưa đỏ và đã thêm test: thôi kiểm khi mất thư mục / treo, ghi bản mới nhất vào thư mục, không đè khi bản add-in
không mở được, hạn còn lại cho phần đọc hiểu, thư mục tên `~$…`. Vẫn không đỏ vì có lớp kiểm thứ hai (gỡ cả đôi mới hỏng): kiểm
huỷ trước khi ghi và trong `WriteAtomic` (gỡ cả hai thì đỏ); kiểm huỷ trong vòng ô Excel, trong bộ đọc Word, lúc ghép dòng CSV;
kiểm đồng bộ theo đường đã chọn trước khi liệt kê file quy tắc (`Locate` kiểm lại).

## Còn lại, chờ quyết

1. Nhập skill từ Word không có giới hạn 30 dấu: file cố ý 2 KB (200 000 dấu) mất 22 giây, tăng theo bình phương (đã có từ trước
   TM1). Đề xuất: áp cùng giới hạn.
2. Thẻ hai bản lệch (TM4): khách chọn "lấy bản trong thư mục" trong khi phiên Revit khác vừa lưu sau lúc thẻ hiện thì bản vừa
   lưu bị thay (còn ở `.bak`, chưa có nút lấy lại). `Resolve` chỉ so từ lúc bấm. Đề xuất: TM4 đưa thêm mã bản add-in khách đã xem.

## Chưa kiểm được

Mọi thứ cần Windows. Riêng net48: bảng loại ký tự của .NET Framework cũ hơn của Windows, dấu tổ hợp mới thêm vào Unicode có thể
không được đếm vào giới hạn 30 (chỉ file cố ý).

## Số liệu sau lần sửa cuối

Xoá `obj` / `bin` rồi build add-in 2024, 2025, 2026, 2027: 0 cảnh báo, 0 lỗi. Test biên dịch net48 / net8.0 / net10.0: 0 lỗi, chỉ
cảnh báo của bộ phân tích xUnit và một CS4014, không cái nào ở file của lượt này. `dotnet test` net10.0: 4389 bài; 5 lượt chạy đủ,
4 lượt đạt cả, 1 lượt trượt `DispatcherTests.StillRunningAfterFinishTimeout_ReportsUnknownOutcome` (test chập chờn đã ghi ở lượt
một, lượt này không đụng).

## Rà bản sửa giới hạn 30 dấu (`4725d93..6617869`, 22/12/2026)

Đạt, không sửa mã. Bảng khớp từng ký tự (2501) với Unicode 16.0 lấy từ gói PyPI `unicodedata2`. Chạy đúng mã C# với bảng nền
thay bằng Unicode 8.0: lệch bảng 0 ký tự, phép kiểm của `EveryReorderableCharacter_CountsAsAMark` sót 0 (chuẩn hoá là của máy
Linux, không phải Windows). Xoá `obj` / `bin`: add-in 2024 đến 2027 0 cảnh báo; test biên dịch ba nền 0 lỗi; net10 4392/4392.

Cấy 7 lỗi: 5 làm test đỏ trên net10. Bỏ ngoại lệ U+1CF2 / U+1CF3 và bỏ tra bảng trong `IsMark` không đỏ trên net10 (bảng nền
trùng bảng tự giữ), chỉ test chạy trên net48 bắt được (giả lập 8.0: lệch 2 và 540 ký tự). Mục "Riêng net48" ở trên đã được bản
sửa này xử lý cho giới hạn dấu. Tốc độ trên 2 triệu ký tự (net10, cloud): tiếng Việt 6 → 10 ms, chữ Hán 5 → 39 ms.
