# Bàn giao TM1: lõi thư mục dự án và quy tắc dự án

Nhánh `rvt/tmda-1-loi`, tách từ `33bf18a`. Kế hoạch: `docs/thu-muc-du-an/ke-hoach.md`. Chưa có giao diện, lệnh cho trợ lý
hay bộ đọc PDF (TM2 đến TM4): khách chưa thấy gì mới, không đổi bộ cài.

## Mã

Đặt trong `src/AIchatREVIT.Chat.Core/Projects/` (không tạo project mới):

| File | Việc |
| --- | --- |
| `ProjectLimits.cs` | Mọi con số đã duyệt 22/12/2026 |
| `ProjectErrors.cs` | Mã lỗi `ProjectError`, `ProjectException` |
| `ProjectLocations.cs` | `%AppData%\AIchatREVIT\projects\` |
| `ProjectStore.cs` | Kho dự án, gắn file Revit, công tắc áp dụng quy tắc |
| `ProjectScanner.cs` | Liệt kê file (`ProjectListing`, `ProjectFile.Number`) |
| `ProjectDocumentReader.cs`, `DocumentContent.cs` | Đọc theo số thứ tự; `IPdfTextReader` là điểm cắm của TM2 |
| `ProjectRuleStore.cs` | Quy tắc hai bản |
| `CloudFolders.cs` | Nhận OneDrive / ổ đồng bộ |
| `ProjectTexts.cs` | Chữ lõi chèn vào nội dung đọc được |
| `FolderAccess.cs`, `TextDecoding.cs` | Kiểm đường dẫn (cho UNC), hạn chờ, ghi nguyên tử, giải mã chữ |

Sửa mã cũ: `XlsxTableReader` tách phần mở file để thêm đường đọc hết (mọi trang, dòng, cột); `DelimitedTableReader.Guess`
thành `internal`; `Guess` / `Records` nhận token huỷ. `DocxReader` thêm `ReadDocument` (đầu trang, chân trang, chú thích);
`Read` mà nhập skill dùng cho kết quả như cũ. Nút đính kèm bảng giữ nguyên hành vi (test cũ đạt, thêm một test đối chiếu).

## Cách TM2 đến TM4 dùng

- `new ProjectStore(ProjectLocations.ForCurrentUser(), hạnChờ)`, `new ProjectRuleStore(store)`.
- `ProjectScanner.Scan(project.Folder, reader.PdfAvailable, hạnChờ, token)` rồi `reader.Read(listing, số, hạnChờ, token)`.
  Chỉ truyền số thứ tự của trợ lý vào; TM3 giữ `ProjectListing` và không nhận lại danh sách cũ (`Id`).
- Mọi hàm chạm đĩa gọi trên luồng nền.
- `Save` nhận `expectedHash` (mã từ `Read`); `Check` / `Resolve` cho thẻ hai bản lệch; `EffectiveRules` cho TM3.
- `Folder` khác `InSync` nghĩa là bản trong add-in đã lưu, bản trong thư mục chưa.
- `Check` tự ghi lại bản cũ, đặt `Updated` (TM4 báo một dòng). `Delete` (TM4 hỏi trước). `FindImportable` / `Import` sau
  khi tạo dự án. `FolderInUse` kèm `ProjectException.ProjectId`. `CanRestorePrevious` / `RestorePrevious`.
  `BindSaveAs(file cũ, file mới)` sau khi khách đồng ý (TM4).
- TM2 cắm `IPdfTextReader` và `ISuspectTextDetector` vào `ProjectDocumentReader`.

## Lựa chọn kỹ thuật tự làm

- Đặt trong Chat.Core: dùng lại được `ProjectIdentity`, bộ đọc bảng, `DocxReader`, `SafePaths` mà không vòng phụ thuộc.
- Dữ liệu: một `projects.json` (khoá bằng `projects.lock`, ghi file tạm rồi đổi tên, giữ `.bak`); nội dung quy tắc ở
  `rules\<mã dự án>\<mã>.md`. File hỏng thì báo `StoreDamaged`, không ghi đè.
- Nhận "ai sửa file trong thư mục": lưu mã nội dung add-in ghi lần cuối. So sau khi bỏ BOM và đổi xuống dòng thành LF.
- Liệt kê: theo chiều sâu, file trước thư mục con, theo tên. 8 tầng là 8 tầng thư mục con dưới thư mục gốc.
- Chỉ bỏ thư mục `AIchatREVIT` ngay dưới gốc; thư mục trùng tên sâu hơn là của khách.
- Cùng đường dẫn file Revit nhưng mã tạo file khác: coi là file khác (như lịch sử trò chuyện).
- Số khách không thấy: phần 20 000 ký tự; trần 20 triệu ký tự chữ lấy ra từ một file Excel (chặn file cố ý làm phình, kết
  quả ghi "một phần" và tới dòng nào); chờ khoá kho 10 giây; ghi lại tối đa 200 mục bỏ qua.
- File `.txt` / `.md` / `.csv` không phải UTF-8 / UTF-16 có BOM: báo `NotUnicode`, không đoán Windows-1258.

## 12 điểm đã chốt (lượt hai)

| # | Lõi làm |
| --- | --- |
| 1 | `FolderIsCloudSynced` (và trạng thái tương ứng khi quét, đọc, ghi). Nhận qua ba biến `OneDrive*`, thuộc tính đám mây, mã reparse đám mây, cả ở thư mục cha. Mục con như vậy trong thư mục thường thì bỏ qua, danh sách ghi "chưa hết" |
| 2 | `ProjectLimits.ListTimeout` = 60 giây, mặc định của `Scan` |
| 3 | `ISuspectTextDetector`, `ReadReason.SuspectFont`; chưa có bộ nhận (TM2) |
| 4 | `Check` ghi lại khi file đúng nội dung lần cuối add-in ghi |
| 5 | `Delete`: bỏ bản add-in (cả `.bak`), giữ file trong thư mục |
| 6 | Chặn trùng thư mục (không phân biệt hoa thường, bỏ `\` cuối), cho trùng tên, cho lồng cha / con |
| 7 | `FindImportable` (xem trước), `Import` (cả lượt hoặc không gì) |
| 8 | Vẫn từ chối (`FolderIsLink`) |
| 9 | `HiddenSheets`, tiêu đề trang ghi "(trang ẩn)" |
| 10 | `.bak` là bản tốt liền trước; `RestorePrevious` để bản hỏng thành `projects.json.hong-…` |
| 11 | Đọc đầu trang, chân trang, chú thích; trùng nhau ghi một lần; nhận xét, hộp chữ, hình vẫn là "một phần" |
| 12 | `BindSaveAs`; file cũ vẫn gắn |

## Lời văn mới (chờ duyệt)

Mã lỗi chưa có câu chữ (TM4). Các chữ lõi chèn vào nội dung đọc được (`ProjectTexts.cs`):

| Chỗ | Chữ |
| --- | --- |
| Tiêu đề trang Excel ẩn | `<tên trang> (trang ẩn)` |
| Phần Word ngoài thân bài | "Đầu trang", "Chân trang", "Chú thích cuối trang", "Chú thích cuối tài liệu" |

## Điểm chờ chủ dự án

| # | Điểm | Đang làm | Phương án |
| --- | --- | --- | --- |
| 1 | Thư mục cha / con của một dự án khác | Cho phép | a) giữ; b) chặn |
| 2 | Hạn chờ **đọc file** và **ghi quy tắc** trên ổ mạng (60 giây mới duyệt cho liệt kê) | Lõi nhận tham số, chưa đặt số | đề xuất cũng 60 giây |
| 3 | CSV dị dạng tách rất chậm (số đo dưới) | Đường đọc dự án huỷ được; nút đính kèm bảng vẫn có thể treo | a) sửa bộ tách để không chậm, kết quả không đổi (đề xuất); b) đặt hạn chờ; c) giữ |
| 4 | Thư viện SharePoint / Teams đồng bộ về máy không nằm dưới biến `OneDrive*` | Chỉ nhận qua thuộc tính; file đã tải đủ có thể không mang thuộc tính | a) đọc thêm danh sách thư mục đồng bộ trong registry (đề xuất, cần thử trên Windows); b) giữ |
| 5 | Lần ghi đầu tiên hỏng (thư mục chưa từng có file) | `Check` không tự ghi (không có dấu vân tay); lần lưu sau mới ghi | a) tự ghi khi chưa từng ghi và file chưa có; b) giữ |
| 6 | Xoá quy tắc rồi tạo quy tắc mới trùng tên | File cũ trong thư mục được giữ, quy tắc mới báo "lệch" | a) giữ; b) câu hỏi riêng |

Số đo CSV (Linux, bản Release, `DelimitedTableReader.Parse`): 5 MB thường 0,3 giây; một ô không đóng toàn dấu ngoặc kép:
64 KB 0,65 giây, 256 KB 13 giây, 512 KB 83 giây, 5 MB quá 4 phút chưa xong (ước hàng giờ).

Lưu ý: đổi tên file Revit ngoài Windows thì mất gắn, khách tự gắn lại.

## Cách test

`dotnet test tests/AIchatREVIT.Tests` (nhóm của TM1: `--filter FullyQualifiedName~Tests.Projects`, 59 test đạt). Test biên
dịch được cho net48 / net8.0 / net10.0; add-in build đủ 2024 đến 2027, 0 cảnh báo.

Test chập chờn `SettingsTests.OpeningTheSettings_AsksClaudeCodeForTheModelList_OncePerLogin` (không liên quan TM1): đối
chiếu 28 lượt chạy đủ bộ mỗi bên (`33bf18a` và nhánh này, chạy xen kẽ): trượt 0/28 và 0/28; chạy riêng lớp test dưới tải
CPU 25 lượt mỗi bên: 0 và 0. Ngoài các lượt đối chiếu, trên nhánh này đã thấy trượt 2 lần (lượt chạy tay ngay sau khi
build), chưa tái hiện được ở `33bf18a`. Trong đối chiếu còn hai test chập chờn khác, mỗi cái 1 lần:
`DispatcherTests.StillRunningAfterFinishTimeout_ReportsUnknownOutcome` (nhánh này),
`McpServerTests.SlowClient_IsDisconnected_AfterReceiveTimeout` (`33bf18a`).

Vài test TM1 đổi theo điểm đã chốt: mỗi dự án một thư mục riêng; `Check` tự cập nhật bản cũ; đầu trang Word được đọc thay
vì ghi "một phần".

## Chưa kiểm được

- Windows thật: junction, UNC, ổ mạng rớt / treo, file chỉ đọc, file đang bị Word / Excel giữ, OneDrive thật (biến môi trường, thuộc tính, mã reparse, lời gọi `FindFirstFileW`), chạy trên net48.
- Lối tắt đổi qua đổi lại đúng giữa hai lần kiểm khi mở file (chỉ kiểm trước và sau khi mở, chưa so đường dẫn thật của
  file đã mở); hard link trỏ ra ngoài không phát hiện được.
- Excel và Word thật do người dùng tạo (test dùng file tối giản tự dựng).
- Cùng một ổ mạng gõ bằng ổ đĩa ánh xạ và bằng đường UNC được coi là hai thư mục.
