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
| `FolderAccess.cs`, `TextDecoding.cs` | Kiểm đường dẫn (cho UNC), hạn chờ, ghi nguyên tử, giải mã chữ |

Sửa mã cũ: `XlsxTableReader` tách phần mở file để thêm đường đọc hết (mọi trang, dòng, cột); `DelimitedTableReader.Guess`
thành `internal`. Nút đính kèm bảng giữ nguyên hành vi (test cũ đạt, thêm một test đối chiếu).

## Cách TM2 đến TM4 dùng

- `new ProjectStore(ProjectLocations.ForCurrentUser(), hạnChờ)`, `new ProjectRuleStore(store)`.
- `ProjectScanner.Scan(project.Folder, reader.PdfAvailable, hạnChờ, token)` rồi `reader.Read(listing, số, hạnChờ, token)`.
  Chỉ truyền số thứ tự của trợ lý vào; TM3 giữ `ProjectListing` và không nhận lại danh sách cũ (`Id`).
- Mọi hàm chạm đĩa gọi trên luồng nền.
- `Save` nhận `expectedHash` (mã từ `Read`); `Check` / `Resolve` cho thẻ hai bản lệch; `EffectiveRules` cho TM3.
- `Folder` khác `InSync` nghĩa là bản trong add-in đã lưu, bản trong thư mục chưa.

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

## Lời văn mới

Không có: lõi chỉ trả mã. Đầu ra đọc file chỉ thêm ký hiệu (`## tên trang`, `số dòng:`, `|`). Câu chữ làm ở TM4.

## Điểm chờ chủ dự án

| # | Điểm | Đang làm | Phương án |
| --- | --- | --- | --- |
| 1 | OneDrive và ổ đồng bộ đám mây đánh dấu file giống lối tắt | Bỏ qua mọi mục như vậy; thư mục dự án kiểu đó có thể bị từ chối (chưa thử trên Windows) | a) chỉ chặn symlink và junction thật, cho OneDrive (đề xuất); b) giữ nguyên |
| 2 | Hạn chờ liệt kê / đọc / ghi thư mục (chưa có số duyệt) | Lõi nhận tham số, chưa đặt số | đề xuất 60 giây mỗi việc; hoặc 30 giây |
| 3 | Font cũ TCVN3 / VNI trong Word, Excel, TXT, CSV | Không nhận ra, chữ sai vẫn đưa ra | a) dùng bộ nhận của TM2 cho mọi loại (đề xuất); b) chỉ PDF |
| 4 | Thư mục còn bản cũ vì lần trước mất mạng | Báo riêng (`Stale`), lần lưu sau tự ghi; `Check` không ghi | a) tự cập nhật khi kiểm; b) hỏi như khi bị sửa |
| 5 | Kế hoạch không có xoá file quy tắc, mà quá 10 thì "gộp bớt" | Chưa có xoá | a) TM4 thêm nút xoá có hỏi (đề xuất); b) không |
| 6 | Trùng tên dự án, hai dự án chung một thư mục | Cho phép cả hai | a) chặn; b) giữ |
| 7 | Gỡ dự án rồi tạo lại trên thư mục đã có file quy tắc | Không tự nhập file cũ; bản trong add-in của dự án đã gỡ vẫn giữ | a) hỏi nhập file sẵn có; b) giữ |
| 8 | Khách chọn đúng một lối tắt / junction làm thư mục dự án | Từ chối | a) cho phép, dùng đích thật; b) giữ |
| 9 | Trang tính ẩn trong Excel | Vẫn đọc, có cờ `HiddenSheet` | a) bỏ qua; b) giữ |
| 10 | File danh sách dự án hỏng | Chỉ báo, không ghi đè; bản `.bak` khôi phục tay | a) nút "lấy lại bản trước"; b) giữ |
| 11 | Đầu trang, chân trang, chú thích trong Word | Không đọc, ghi "một phần" | a) đọc thêm; b) giữ |

Lưu ý cho TM3 / TM4: đổi tên hoặc "Save As" file Revit thì mất gắn (theo đường dẫn), khách phải gắn lại.

## Cách test

`dotnet test tests/AIchatREVIT.Tests` (nhóm mới: `--filter FullyQualifiedName~Tests.Projects`). Trên Linux, net10.0:
4278/4278 đạt (40 test mới). Một lần chạy trước đó `SettingsTests.OpeningTheSettings_AsksClaudeCodeForTheModelList_OncePerLogin`
(không liên quan TM1) trượt một lần, các lần sau đạt: test chập chờn. Test biên dịch được cho net48 / net8.0 / net10.0;
add-in build đủ 2024 đến 2027, 0 cảnh báo. Thử thêm hai tiến trình thật cùng tạo dự án: không mất mục nào.

## Chưa kiểm được

- Windows thật: junction, UNC, ổ mạng rớt / treo, file chỉ đọc, file đang bị Word / Excel giữ, OneDrive, chạy trên net48.
- Lối tắt đổi qua đổi lại đúng giữa hai lần kiểm khi mở file (chỉ kiểm trước và sau khi mở, chưa so đường dẫn thật của
  file đã mở); hard link trỏ ra ngoài không phát hiện được.
- File CSV cố ý dị dạng (rất nhiều dấu ngoặc kép giữa ô) có thể tách rất chậm ở bộ đọc bảng có sẵn.
- Excel và Word thật do người dùng tạo (test dùng file tối giản tự dựng).
