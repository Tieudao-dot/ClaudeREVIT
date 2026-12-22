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
