# Bàn giao vẽ shop A3: đọc DWG, DXF trong thư mục dự án

Nhánh `rvt/ve-shop-a3`, tách từ `rvt/ve-shop` @ `70734d6`. **Chưa chạy trên Windows, Revit hay Claude Code thật; chưa đối
chiếu với AutoCAD hay DWG thật của chủ dự án.**

## Thử thư viện ACadSharp (24/12/2026)

- NuGet `ACadSharp` 3.8.67, MIT, có `lib/net48`, `net8.0`, `net9.0`, `net10.0`, `netstandard2.0/2.1`.
- Phụ thuộc gián tiếp: net48 kéo `System.Memory` 4.6.3, `System.Buffers` 4.6.1, `System.Numerics.Vectors` 4.6.1,
  `System.Runtime.CompilerServices.Unsafe` 6.1.2 (MIT, .NET Foundation; cùng nhóm gói PdfPig đã kéo, khác bản nên để thư mục
  riêng `cad\`). net10.0 không kéo gói nào. `CSUtilities` (MIT, cùng tác giả) biên dịch sẵn trong `ACadSharp.dll`.
- Đọc được DWG R14, 2000, 2004, 2007, 2010, 2013, 2018 và DXF (thử với file mẫu công khai trong repo của ACadSharp, chỉ dùng
  cục bộ, không commit). DWG đời R11/R12 (AC1009) không đọc được (báo "đời quá cũ"), DXF đời đó đọc được. Số đo kích thước
  đọc từ DWG khớp nhóm mã 42 của bản DXF cùng mẫu.
- Bộ GHI của thư viện (chỉ test dùng): không ghi được DWG R13; DWG R14 nó ghi ra thì chính nó không đọc lại được; trước 2007
  làm mất dấu tiếng Việt. Không ảnh hưởng add-in (chỉ đọc).
- `IsAngular` của thư viện đúng cả với đường kính, toạ độ: mã không dùng cờ này.

## Đã làm

| Chỗ | Việc |
| --- | --- |
| `src/AIchatREVIT.CadReader/` | Exe net48 (đóng gói) và net10.0 (test). stdin: byte file; stdout: JSON (định dạng ở đầu `Program.cs`). Không tham số, không mở file, không mạng. Không bung block (mỗi định nghĩa đi một lần) |
| `Chat.Core/Projects/CadLimits.cs` | Mọi con số; biên dịch kèm cả vào chương trình phụ |
| `Chat.Core/Projects/CadHelperReader.cs`, `CadHelperOutput.cs` | Chạy chương trình phụ; dựng bản tóm tắt, làm sạch chữ, giữ lại chữ font cũ |
| `Chat.Core/Projects/PdfHelperReader.cs` | Phần chạy tiến trình tách thành `Exchange` dùng chung; hành vi PDF không đổi |
| `ProjectScanner`, `ProjectDocumentReader`, `ProjectToolProvider`, `DocumentContent` | Loại `Cad` (.dwg, .dxf), lý do và ghi chú mới. Không thêm lệnh, không đổi mô tả lệnh (`tools/list` không đổi) |
| `AIchatREVIT.Addin.csproj`, `installer/giay-phep-cad/`, `installer/check-package.ps1` | Chép vào `AIchatREVIT\cad\` kèm giấy phép; cho phép thêm đúng một `.exe` |

Bản tóm tắt gồm: đơn vị, layer (màu, nét, độ dày, bật / tắt / đóng băng / không in, số đối tượng), kiểu chữ (font), kiểu kích
thước, chữ hay gặp theo layer (kể cả chữ trong block, mtext, multileader, ô bảng), thống kê kích thước (số đo thật và chữ ghi
đè), block, block có thuộc tính (khung tên) kèm giá trị, trang in (giấy, tỷ lệ in, tỷ lệ khung nhìn), tên file xref / ảnh /
PDF lót, số đối tượng riêng không đọc được. Chia phần 20 000 ký tự qua con trỏ của `read_project_files`.

## Điều kiện xong (kế hoạch, "Coi là xong khi")

| Điều kiện | Trạng thái |
| --- | --- |
| Layer, chữ, kích thước, tên block, khung tên khớp bản đối chiếu; sai lệch liệt kê đủ | Khớp trên mẫu tự tạo (đời R14–2018, DXF viết tay) và mẫu công khai. **Chưa** đối chiếu bản lấy từ AutoCAD trên DWG của chủ dự án |
| File hỏng, quá lớn, font cũ có câu báo rõ, không tắt Revit | Đạt trong test (chương trình phụ riêng; treo, sập, rác, cắt cụt, giả đuôi, 0 byte) |
| Chạy bốn đời Revit; ngày sửa file gốc không đổi | Build bốn đời đạt, chương trình phụ net48 có trong `out/Revit<đời>`; ngày sửa và byte không đổi (test). **Chưa** chạy bản net48 trên Windows |

## Sai lệch và giới hạn đã biết

- Khung tên vẽ bằng nét rời: chỉ có chữ (ở layout tương ứng).
- Chữ trong block chỉ tính một lần cho mỗi định nghĩa, không nhân theo số lần chèn; số đối tượng theo layer cũng vậy.
- Đối tượng riêng Civil 3D / MEP: chỉ đếm theo tên lớp; hình proxy bên trong không đọc.
- Font cũ: nhận theo tên font (`.Vn…`, `vn*.ttf/.shx`, `VNI…`, `vtimes…`, `\f` trong mtext) khi chữ có ký tự ngoài ASCII,
  cộng bộ nhận dùng chung. Đoạn rất ngắn với tên font lạ có thể lọt; `.shx` font cũ tên khác không nhận theo tên.
  DWG đời cũ mã trang 1258 kèm chữ TCVN3: chưa thử.
- DXF viết tay thiếu mã (handle) thì thư viện không gắn được đối tượng vào block; DXF của phần mềm CAD luôn có mã.
- Tỷ lệ khung nhìn là "đơn vị mô hình / đơn vị giấy"; bản vẽ đơn vị khác mm phải tự quy đổi (bản tóm tắt ghi đơn vị).
- DXF chữ thiếu dòng `EOF` cuối: đọc phần còn lại, báo "chỉ đọc được một phần" (sửa ở lượt test độc lập, xem
  `ve-shop-a3-test.md`). Cắt trước khi có đối tượng nào thì báo hỏng. DXF nhị phân bị cắt và DWG bị cắt: báo hỏng.

## Cách A4 (.rvt / .rfa) và A9 (ghi chú PDF) cắm vào

1. Loại mới: thêm vào `ProjectFileKind`, `ProjectScanner.KindOf`, `MaxBytes`, và lý do "chưa có bộ đọc" trong `Walk`
   (đang là các tham số `pdfAvailable`, `cadAvailable`).
2. Đọc: thêm một nhánh ở `ProjectDocumentReader.Extract`, trả `DocumentContent.FromText(...)`; ghi chú thì thêm cờ
   `ReadNotes` (cờ "một phần" thêm vào `Missing`) và câu ở `ProjectToolProvider.Notes` / `Describe`.
3. A4 cần đường dẫn cho Revit mở: `ProjectDocumentReader` chỉ đưa byte (đã qua các bước chống lối tắt). Đừng mở thẳng đường
   dẫn trong thư mục khách: ghi byte đó ra file tạm riêng của add-in rồi cho Revit mở bản tạm, đóng không lưu, xoá bản tạm.
4. A9: PDF đã có chương trình phụ; thêm dòng mới vào giao thức `AICHATPDF` và `PdfHelperOutput`.

## Cách test

`dotnet build tests/AIchatREVIT.Tests -c Release` rồi `dotnet test … --filter FullyQualifiedName~ProjectCadTests`.

Test cũ đổi có lý do: `ProjectScanReadTests` (`.dwg` không còn là loại không hỗ trợ: nay "chưa có bộ đọc" khi thiếu chương
trình phụ; thêm `e.zip` giữ kiểm "không hỗ trợ"), `ProjectPackageTests` (danh sách `.exe` được phép có thêm bộ đọc DWG).

## Quyết định tự chọn

1. Không thêm lệnh: DWG đọc bằng `read_project_files` sẵn có (giữ thẻ hỏi, giới hạn file, trần `tools/list`).
2. Chữ font cũ giữ lại theo từng đoạn, không bỏ cả file (layer, kích thước vẫn dùng được). Khi gộp mọi chữ lại mà bộ nhận
   dùng chung nghi thì giữ lại hết chữ tự do.
3. Ý rút từ DWG ghi kèm "kiểm lại số liệu với bản gốc" như PDF.
4. File tham chiếu chỉ báo tên, không tự nối sang file trong thư mục.
5. DWG trước R13 báo đời quá cũ.
6. Thư mục và giấy phép riêng `cad\`, `installer/giay-phep-cad/`.

## Con số / câu chữ chờ chủ dự án duyệt

| Số | Ở đâu (`CadLimits.cs`) | Người dùng thấy gì | Vì sao |
| --- | --- | --- | --- |
| 30 MB | `MaxBytes` | File DWG / DXF lớn hơn báo "quá lớn" | DWG shop thường vài MB; DXF 30 MB đọc khoảng 4 giây |
| 60 giây | `ReadTimeout` | Quá thì báo lâu quá | Bằng hạn PDF |
| 200 layer, 40 kiểu, 80 block, 60 layout, 8 khung nhìn mỗi layout | `MaxLayers`… | Bản tóm tắt ghi "còn N không liệt kê" (khung nhìn: chỉ ghi tổng số) | Bản tóm tắt vừa vài phần |
| 300 đoạn chữ, 30 mỗi layer, 160 ký tự mỗi đoạn | `MaxTexts`… | Chỉ thấy chữ hay gặp, có tổng số | Không đổ hết chữ |
| 8 block khung tên, 3 lần chèn, 40 thuộc tính | `MaxTitleBlocks`… | | |
| 20 số đo hay gặp, 60 chỗ ghi đè, 40 file tham chiếu | | | |

Chữ người dùng tiếng Việt mới: không có (thẻ hỏi và danh sách dùng chữ sẵn có). Tiêu đề trong bản tóm tắt là tiếng Việt, trợ
lý đọc (`CadHelperOutput.cs`).

## Chưa kiểm được

AutoCAD và DWG thật của chủ dự án (nhất là font cũ, khung tên, Civil 3D); bản net48 chạy trên Windows; Job Object, trần bộ
nhớ 1 GB với file lớn; bộ cài có thư mục `cad\`; `check-package.ps1` (máy này không có PowerShell); Claude Code thật.

## Tiến độ

Mã, test, build bốn đời xong. Chờ CI (chạy sau, theo lời dặn 24/12).
