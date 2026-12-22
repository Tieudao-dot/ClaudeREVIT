# Bàn giao TM2: chương trình đọc PDF, nhận font cũ, hai việc nối TM1

Nhánh `rvt/tmda-2-pdf`, tách từ `72014fc`. Chưa có lệnh cho trợ lý (TM3) hay giao diện (TM4): khách chưa bấm được gì để
đọc PDF. Bộ cài thêm chương trình phụ. Chưa chạy trên Windows hay Revit thật.

## Mã

| Chỗ | Việc |
| --- | --- |
| `src/AIchatREVIT.PdfReader/` | Exe net48 (đóng gói) và net10.0 (test); nơi duy nhất tham chiếu PdfPig `[0.1.16]`. stdin: byte PDF; stdout: định dạng ghi ở đầu `Program.cs`; không tham số |
| `Chat.Core/Projects/PdfHelperReader.cs` | `IPdfTextReader`: tìm `pdf\AIchatREVIT.PdfReader.exe` cạnh add-in, chạy qua `SystemProcessLauncher`, hạn 60 giây, huỷ được |
| `Chat.Core/Projects/PdfHelperOutput.cs` | Đọc đầu ra (không tin cậy) |
| `Chat.Core/Projects/LegacyFontDetector.cs`, `LegacyFontNames.cs` | Nhận TCVN3, VNI, chữ rác; dò tên font trong Word / Excel |
| `Agent/Processes/` | `ProcessStartSpec.MemoryLimitBytes`, Job Object có trần bộ nhớ |
| `Skills/Docx/DocxReader.cs` | Nhập skill từ Word cũng giới hạn 30 dấu |
| `ProjectRuleStore.cs` | `RuleSyncStatus.AddinHash`; `Resolve` nhận cả `seenAddinHash` |
| `installer/giay-phep/`, `AIchatREVIT.Addin.csproj` | Chép chương trình phụ và giấy phép vào `AIchatREVIT\pdf\` |

`build.ps1`, `installer/AIchatREVIT.iss`, CI: không đổi cách chạy (`build.ps1` chỉ thêm dòng chép checklist).

## Cách TM3, TM4 dùng

- `ProjectDocumentReader.ForAddin()` (PDF nếu có chương trình phụ, bộ nhận font luôn bật); `PdfAvailable` đưa vào
  `ProjectScanner.Scan`.
- `DocumentContent` của PDF: chữ chia theo trang với tiêu đề `## Trang n`; `PageCount`, `ImageOnlyPages`, `FailedPages`,
  `EmptyPages`, `LastPage`; ghi chú `CheckOriginal` (luôn có), `ImageOnlyPages`, `FailedPages`, `CutShort`. PDF toàn ảnh:
  `Unreadable(NoText)` kèm `ImageOnlyPages`. Mật khẩu `Protected`, hỏng `Damaged`, sập / trả rác `ReaderFailed`, quá hạn
  `TimedOut`, thiếu `.exe` `PdfNotAvailable`.
- Trang trống (không chữ, không ảnh) không làm kết quả thành "một phần"; bản vẽ PDF mà chữ đã thành nét cũng rơi vào đây.
- Thẻ hai bản lệch: gọi `Resolve(..., card.FolderHash, card.AddinHash)`; `RuleChanged` thì `Check` lại và hiện thẻ mới.

## An toàn tiến trình

- Không cửa sổ (`CreateNoWindow`), `SetErrorMode` tắt hộp báo sập.
- Job Object "tắt khi đóng": Revit đóng hay sập thì tắt theo; trần 1 GB bộ nhớ. Không vào được Job thì chương trình phụ tự
  tắt sau 75 giây.
- Cài đè: bộ cài vốn đòi đóng Revit nên chương trình phụ đã tắt; trường hợp hiếm nó còn sót (tối đa 75 giây) thì Inno Setup
  báo file đang dùng, bấm thử lại.

## Bộ nhận font cũ

Một tiếng là nghi khi không phải tiếng Việt hợp lệ nhưng đổi theo bảng TCVN3 / VNI thì hợp lệ. Cần đủ số tiếng, có dấu
hiệu mạnh, đủ tỉ lệ; xét theo khúc khoảng 600 ký tự và cả file; file trộn thì cả file bị báo. Ngưỡng ở đầu
`LegacyFontDetector.cs`. PDF còn dò tên font từng chữ trong chương trình phụ (đủ 3 chữ Latin-1 của font `.Vn…` / `VNI-…`
trên một trang).

Nguồn bảng mã (22/12/2026): TCVN5712-1 của glibc; `vietnamese-conversion` 2.0.0 (npm, MIT). 74 mã TCVN3 một byte khớp
nhau. Gói npm ghi VNI ỷ, ỹ không theo quy luật dấu nên thêm `yû`, `yõ`.

Đo trên mẫu tự viết (`LegacyFontTests`, 20 câu xây dựng tiếng Việt; không phải hồ sơ thật):

| Mẫu | Nhận đúng |
| --- | --- |
| TCVN3 đoạn 5 dòng | 16/16 |
| VNI đoạn 5 dòng (thường, chữ hoa) | 16/16, 16/16 |
| TCVN3 một dòng đơn (không / có khai font) | 18/20, 20/20 |
| VNI một dòng đơn (không / có khai font) | 18/20, 20/20 |
| Báo nhầm (Việt NFC / NFD / chữ hoa, Anh, Pháp, Đức, Tây Ban Nha, Bồ, Thuỵ Điển, Ý, ký hiệu, đơn vị) | 0/93 |

Giới hạn: đoạn rất ngắn có thể lọt; file trộn mà phần font cũ chỉ vài tiếng có thể lọt; bảng mã khác (VPS, VISCII, VIQR)
không nhận; mẫu do chính người viết bộ nhận tạo ra, cần thử hồ sơ thật.

## Dung lượng

`pdf\` khoảng 6,1 MB mỗi đời, chép cho bốn đời (24 MB trên đĩa nếu cài đủ). Bộ cài: ước thêm khoảng 6,9 MB với từ điển nén
8 MB (mức mặc định của Inno Setup), khoảng 1,1 MB nếu đặt `LZMADictionarySize` 64 MB. Đo bằng nén LZMA2 trên `out/`, chưa
chạy ISCC.

## Test cũ đã sửa

Không sửa test nào. `check-package.ps1` thêm danh sách `$allowedExecutables` một mục, chỉ bỏ qua luật "executable or script"
cho đúng đường `AIchatREVIT/pdf/AIchatREVIT.PdfReader.exe`; danh sách `ProcessStartInfo` không đổi (dùng lại bộ chạy sẵn
có).

## Kiểm đã chạy (cloud, Linux)

- Xoá `obj` / `bin`, build add-in 2024 đến 2027: 0 cảnh báo, 0 lỗi.
- Biên dịch test net48 / net8.0 / net10.0: 0 lỗi; cảnh báo đều ở file cũ.
- `dotnet test` net10.0 (có PowerShell cài tạm): xem số ở báo cáo.
- `check-package.ps1` trên `out/` thật: đạt; thêm `.exe` hay script ở chỗ khác thì từ chối.
- So nhập skill từ Word với `69168e8` trên 20 000 tài liệu sinh ngẫu nhiên: giống hệt.

## Chưa kiểm được

Bản net48 chưa chạy lần nào (chỉ biên dịch; phiên bản DLL tham chiếu có test đối chiếu). Job Object, trần bộ nhớ,
`SetErrorMode`, tràn ngăn xếp trên .NET Framework (hộp Windows Error Reporting), bộ cài thật, gỡ cài đặt, SmartScreen /
diệt virus với `.exe` chưa ký, PDF thật của khách, font cũ thật.

## Lời văn chờ duyệt

| Chỗ | Chữ |
| --- | --- |
| Tiêu đề trang chèn vào nội dung PDF đưa cho trợ lý | `Trang 1`, `Trang 2`… |
