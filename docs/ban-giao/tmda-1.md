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
| `src/AIchatREVIT.Chat/Projects/WindowsSyncRoots.cs` | Đọc danh sách đồng bộ trong registry; `App.OnStartup` cắm vào `CloudFolders.SystemSyncRoots` |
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

## Lời văn

Chủ dự án đã duyệt 22/12/2026 các chữ lõi chèn vào nội dung đọc được (`ProjectTexts.cs`): `<tên trang> (trang ẩn)`,
"Đầu trang", "Chân trang", "Chú thích cuối trang", "Chú thích cuối tài liệu". Không còn chữ chờ duyệt; mã lỗi chưa có câu
chữ (TM4).

## 7 điểm chốt lượt ba (mục 13 của kế hoạch)

| # | Lõi làm |
| --- | --- |
| 1 | `DelimitedTableReader.Records` giữ cờ "ô mới toàn khoảng trắng" thay vì xét lại cả ô. Kết quả so với bộ tách cũ (chép trong `CsvSplitterTests`) trên 60 000 đầu vào ngẫu nhiên, hạt giống 20261222: giống hệt. Dùng chung với nút đính kèm bảng |
| 2 | `ProjectLimits.FileTimeout` = 60 giây, mặc định của đọc file và `ProjectStore` |
| 3 | Cho phép lồng cha / con (đã có test) |
| 4 | `WindowsSyncRoots` (xem dưới), cắm qua `CloudFolders.SystemSyncRoots` (test cắm qua `CloudFolders(syncRoots:)`); thư mục con là gốc đồng bộ thì bỏ qua khi quét |
| 5 | `Check` ghi bù khi chưa từng ghi được và thư mục chưa có file đó (`Updated`) |
| 6 | Giữ: báo `Changed`, không ghi đè |
| 7 | Đã duyệt |

Đã ghi được mà nay file trong thư mục mất: `Check` chỉ báo `Missing`, không tự ghi. Lần khách lưu quy tắc đó, hoặc chọn
"lấy bản add-in" (`Resolve`), thì file được ghi lại.

### Nguồn cho danh sách thư mục đồng bộ (tra ngày 22/12/2026)

- Microsoft, "Integrate a Cloud Storage Provider", bản nguồn
  <https://raw.githubusercontent.com/MicrosoftDocs/win32/docs/desktop-src/shell/integrate-cloud-storage.md> (ghi ngày
  31/05/2018): khoá `HKLM\Software\Microsoft\Windows\CurrentVersion\Explorer\SyncRootManager\<id>\UserSyncRoots`, giá trị
  tên là SID = đường dẫn trên đĩa. Danh sách này nằm ở HKLM, chia theo người dùng bằng SID; add-in chỉ lấy SID của người
  đang chạy. Nó gồm mọi nhà cung cấp đăng ký với Windows (cả Dropbox… nếu có), đều bị từ chối.
- `HKCU\Software\SyncEngines\Providers\OneDrive\*` giá trị `MountPoint`: **Microsoft không ghi tài liệu**; nguồn cộng đồng
  (<https://github.com/xlwings/xlwings/issues/1829>, chỉ thấy qua kết quả tìm kiếm). Chưa chắc.
- Cờ đọc registry: tài liệu `RegGetValueW`
  (<https://raw.githubusercontent.com/MicrosoftDocs/sdk-api/docs/sdk-api-src/content/winreg/nf-winreg-reggetvaluew.md>).
- Không mở được learn.microsoft.com từ phiên cloud. **Chưa thử trên Windows**: cần thử với một thư viện SharePoint / Teams
  thật.
- Đọc bằng `Microsoft.Win32.Registry` có sẵn trong project WPF (netstandard2.0 của lõi không có, và test tĩnh chỉ cho gọi
  một số DLL hệ thống), không thêm gói NuGet. Đọc lỗi: trả phần đã đọc. Bộ đọc này chỉ được biên dịch, chưa có test chạy
  nó.

## Cách test

`dotnet test tests/AIchatREVIT.Tests` (nhóm của TM1: `--filter FullyQualifiedName~Tests.Projects`, 73 test đạt). Test biên
dịch được cho net48 / net8.0 / net10.0; add-in build đủ 2024 đến 2027, 0 cảnh báo.

Test chập chờn `SettingsTests.OpeningTheSettings_AsksClaudeCodeForTheModelList_OncePerLogin` (không liên quan TM1): đối
chiếu 28 lượt chạy đủ bộ mỗi bên (`33bf18a` và nhánh này, chạy xen kẽ): trượt 0/28 và 0/28; chạy riêng lớp test dưới tải
CPU 25 lượt mỗi bên: 0 và 0. Ngoài các lượt đối chiếu, trên nhánh này đã thấy trượt 2 lần (lượt chạy tay ngay sau khi
build), chưa tái hiện được ở `33bf18a`. Trong đối chiếu còn hai test chập chờn khác, mỗi cái 1 lần:
`DispatcherTests.StillRunningAfterFinishTimeout_ReportsUnknownOutcome` (nhánh này),
`McpServerTests.SlowClient_IsDisconnected_AfterReceiveTimeout` (`33bf18a`).

Vài test TM1 đổi theo điểm đã chốt: mỗi dự án một thư mục riêng; `Check` tự cập nhật bản cũ; đầu trang Word được đọc thay
vì ghi "một phần".

Lượt ba: test "huỷ khi CSV rất chậm" của TM1 được thay bằng test huỷ trên bộ tách (file đó nay đọc nhanh).

## Chưa kiểm được

- Windows thật: junction, UNC, ổ mạng rớt / treo, file chỉ đọc, file đang bị Word / Excel giữ, OneDrive thật (biến môi trường, thuộc tính, mã reparse, lời gọi `FindFirstFileW`), đọc registry và SID, chạy trên net48.
- Lối tắt đổi qua đổi lại đúng giữa hai lần kiểm khi mở file (chỉ kiểm trước và sau khi mở, chưa so đường dẫn thật của
  file đã mở); hard link trỏ ra ngoài không phát hiện được.
- Excel và Word thật do người dùng tạo (test dùng file tối giản tự dựng).
- Cùng một ổ mạng gõ bằng ổ đĩa ánh xạ và bằng đường UNC được coi là hai thư mục.
