# Test độc lập: bỏ đường dẫn máy build khỏi file giao cho khách (cf833e9)

**Kết luận: ĐẠT phần làm được trên máy cloud.** Bản sửa trong `Directory.Build.props` đúng, không đổi. Bài canh `BuildPathTests` có hai chỗ yếu, đã sửa.
Chưa chạy trên Windows.

Đã kiểm: build bốn đời từ sạch; quét 227 file trong `out/` bằng script riêng (utf-8, utf-16); đọc bằng System.Reflection.Metadata 52 file `.pdb` (2 620 tên
file mã đều dưới `/_/`, đường dẫn `.pdb` trong 52 `.dll` / `.exe` cũng vậy); BAML, `.deps.json`, `.config`, `.addin` không mang đường dẫn; clone ở thư mục
có dấu cách, dấu phẩy, dấu bằng, ngoặc, tiếng Việt build Revit 2024 và bài canh đạt; mã commit còn trong số phiên bản (kể cả hai chương trình phụ).
`errors.log` chỉ lấy tên file, tên hàm, IL offset nên không đổi. Thư viện bên thứ ba (PdfPig, ACadSharp…) mang đường dẫn máy build của nhà phát hành
chúng (`D:\a\…`), không phải của mình.

| Lỗi trong bài canh | Trạng thái |
| --- | --- |
| Clone vào thư mục tên `src` thì đỏ oan (đã tái hiện): mẹo "tên thư mục gốc kèm byte độ dài" trùng đoạn đường dẫn hợp lệ trong `.pdb` | Sửa: đọc bảng tên file mã của `.pdb` (tự phân tích, không thêm thư viện, chạy cả net48), mọi tên phải bắt đầu bằng `/_/` |
| So đường dẫn phân biệt hoa thường: trình biên dịch cũng vậy (`d:\…` không được đổi khi gốc ghi `D:\…`), nên trên Windows có thể xanh oan | Sửa: so không phân biệt hoa thường |

Thêm: quét cả `.json`, `.config`, `.addin` của AIchatREVIT; một bài trên net8 / net10 đối chiếu bộ đọc tự viết với bộ đọc của .NET.

Cấy lỗi (không có `out/`, như job chỉ test): bỏ `PathMap` 4 bài đỏ; bỏ `EnableSourceLink=false` 2; đổi gốc chung 2; chỉ đổi `src/` 1; đổi thư mục cha 2.

Số: net10.0 6308/6308; build 2024–2027 0 lỗi 0 cảnh báo; test biên dịch net48, net8.0, net10.0 0 lỗi.

**Còn lại (không sửa, ngoài phạm vi):** ở lần chạy CI đủ, job `build` không chạy test và job test không có `out/`, nên bài canh không quét file đóng gói
(add-in, khung chat WPF, chương trình phụ); chỉ lần chạy thường (có `out/Revit2024`) mới quét. `PathMap` đặt một chỗ cho mọi project nên rủi ro thấp; muốn
canh cả bản đủ thì thêm bước quét vào `build.ps1` / `installer/check-package.ps1`.

**Chưa kiểm được:** build và bài canh trên Windows / net48 thật (đường dẫn `D:\a\…`: mới gọi thử hàm đổi tiền tố của trình biên dịch trên Linux), Inno Setup, Revit thật.

## Soát bước quét đường dẫn máy build trong `check-package.ps1` (cb41349)

**Kết luận: ĐẠT trên máy cloud sau ba sửa nhỏ. Chưa chạy trên Windows, chưa chạy bằng Windows PowerShell 5.1.**

| Tìm được | Đã sửa |
| --- | --- |
| Bỏ `EnableSourceLink=false` mà kiểm bằng script ở thư mục khác thì gói vẫn qua: bảng Source Link trong `.pdb` còn thư mục máy build | Đọc khoá của bảng đó trong `.pdb` của mình, phải dưới `/_/` |
| Dòng từ chối chỉ ghi tên file, mà `AIchatREVIT.Json.dll` / `.pdb` nằm ở hai, ba chỗ trong một đời | Ghi đường dẫn trong thư mục đời |
| `[string]::Join` nhận `List[string]`: nghi Windows PowerShell 5.1 có thể chọn nạp chồng khác (suy đoán, không chạy được) | Đưa `.ToArray()`; thêm: đuôi `.PDB` viết hoa cũng được xét |

Bài test gộp mọi ca vào hai gói (hai lần chạy PowerShell thay cho 13, khoảng 6,6 giây trước khi gộp), mỗi ca bẩn phải bị từ chối đúng lý do; thêm ca `cad/`, `pdf/`.

Đã kiểm: build bốn đời sạch, gói `out/` thật 227 file đạt; bỏ `PathMap` (build ở thư mục khác): 104 dòng từ chối, đủ `.dll` / `.exe` / `.pdb` của mình; bỏ
`EnableSourceLink=false`: 52 `.pdb` bị từ chối; bộ đọc tên file trong script ra đúng như bộ đọc của .NET trên 52 `.pdb` (2 620 tên); thư mục mã nguồn có
tiếng Việt, ngoặc vuông, nháy, `$`, `&`; cấy 9 lỗi vào script đều đỏ. Script chạy khoảng 2,3 giây (trước 0,6 giây). net10.0 6310/6310; test biên dịch ba
nền 0 lỗi.

**Còn lại (không sửa):** mã nguồn ở gốc ổ Linux trùng đoạn đường dẫn hợp lệ (vd `/src`, `/tests`) thì đỏ oan (bài canh `BuildPathTests` cũng vậy; không
xảy ra với đường dẫn Windows có ổ đĩa); `.pdb` nhúng trong `.dll` (`DebugType=embedded`, dự án không dùng) thì tên file mã bị nén, không đọc được.
