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
- Cùng một ổ mạng gõ bằng ổ đĩa ánh xạ và bằng đường UNC: lượt bốn so theo vị trí thật nên phải bị coi là một thư mục; chưa thử trên Windows.

## Lượt bốn: 6 điểm chốt ở mục 14 của kế hoạch

| # | Lõi làm |
| --- | --- |
| 1 | `RealPaths` (Windows: `CreateFileW` + `GetFinalPathNameByHandleW`, kernel32; ngoài Windows chỉ để test). `CloudFolders.Locate` xét đồng bộ trên vị trí thật, cả khi tạo, liệt kê, đọc file, đọc / ghi / nhập quy tắc; gốc đồng bộ đi qua lối tắt cũng được lần ra. Thư mục chọn chính là lối tắt vẫn `FolderIsLink`. Không lần ra được: `ProjectError.FolderUnresolved`, `ScanStatus.Unresolved`, `ReadReason.CannotOpen`, `RuleFolderState.Unavailable`. Trùng thư mục so thêm theo vị trí thật (đường lưu vẫn là đường khách chọn) |
| 2 | Một hạn 60 giây cho cả mở, đọc byte và đọc hiểu; quá hạn thì huỷ qua token trong bộ đọc Word, Excel, CSV (`CancellableReadStream`). `CombiningMarks.MaxPerLetter` = 30 |
| 3 | `Check` dừng ở file đầu quá hạn hoặc khi không thấy thư mục dự án, các quy tắc còn lại `Unavailable`. Khoá kho chỉ giữ lúc đọc / ghi dữ liệu add-in; việc trong thư mục khách dùng khoá riêng `folder-<mã dự án>.lock` |
| 4 | `RuleFolderState.AddinDamaged` (tên ở `Rule.Name`); `EffectiveRules` trả `EffectiveRuleSet` có `Damaged`. `Resolve(..., RuleSide.Folder, ...)` lấy lại từ thư mục; file hỏng không đè bản `.bak` |
| 5 | File tên bắt đầu `~$` không liệt kê, không đếm |
| 6 | `ProjectError.FolderIsDriveRoot` cho `X:\` (cả ổ ánh xạ) và `/`. Nguyên ổ chung `\\máy\chia-sẻ` cũng từ chối (mục 14 số 7, thêm ở lượt test hai) |

Thêm: `WindowsSyncRoots` đọc hai nguồn trong hai khối bắt lỗi riêng.

### Giới hạn 30 dấu trên một chữ

30 là mức của "Stream-Safe Text Format" trong Unicode UAX #15 (không mở được unicode.org từ phiên cloud; lượt test hai đối chiếu con số qua chú thích trích UAX15-D4 trong mã nguồn thư viện `unicode-rs/unicode-normalization`); tiếng
Việt tách rời tối đa 2 dấu. Dấu từ thứ 31 của một dãy **bị bỏ**, không báo; phần còn lại của file giữ nguyên. Áp ở:
ô bảng (cả nút đính kèm và chữ dán), tên file / tên trang / tên dự án, nội dung Word của thư mục dự án. Không áp ở file
`.txt` / `.md` (không chuẩn hoá; bộ nhận font của TM2 nhận token huỷ) và đường nhập skill từ Word.

### Khoá và hai phiên Revit

Lưu: ghi bản add-in dưới khoá kho rồi nhả; sau đó, dưới khoá thư mục, ghi **bản đang lưu lúc ghi** vào thư mục, nên bản
cũ không đè bản mới. "Lấy bản trong thư mục" mà phiên khác vừa lưu thì báo `RuleChanged`. Khoá thư mục do luồng làm việc
đĩa giữ tới khi việc đĩa xong thật.

### Đổi kèm theo

- Sửa thêm các đường chậm / sập gặp khi làm hạn chờ, kết quả không đổi: nối đoạn chữ Word (bình phương), tra mức đánh số
  (bình phương), chuỗi kiểu `basedOn` hàng vạn tầng làm tràn ngăn xếp (cả đường nhập skill), kiểm định dạng ngày của
  Excel (bình phương).
- Bảng Word viết ra quá 20 triệu ký tự (chỉ file cố ý): `TooLarge`.
- Test TM1 và test cũ: không sửa, không xoá cái nào.
- So kết quả với `69168e8` (8 000 bộ sinh ngẫu nhiên: nhập skill từ Word, Excel đính kèm, CSV, chữ dán): 32 000 kết
  quả giống hệt. So phần đọc đầu trang của Word với `c4fa4a5`: giống hệt.
- Test mới: `ProjectRound4Tests.cs`. Toàn bộ `dotnet test` net10.0: 4358 đạt; trong 22 lượt chạy đủ có 1 lượt trượt
  `TextBatcherTests.TimerFlushes_WithoutMoreInput` (test hẹn giờ, lượt này không đụng).

### Sau mục 14

Các điểm chờ quyết của lượt bốn đã chốt ở mục 14 số 7 đến 10 của kế hoạch. Còn lại xem `tmda-1-test.md`, phần lượt hai.

### Chưa kiểm được (lượt bốn)

`CreateFileW` / `GetFinalPathNameByHandleW` chưa chạy lần nào (cloud là Linux): junction, ổ ánh xạ, `subst`, UNC, đường
dài, net48. Lối tắt trong test là symlink Linux.


## Sửa theo CI: giới hạn 30 dấu trên net48 (22/12/2026)

CI Windows ở `4725d93`: net48 4388/4389 (đỏ `ProjectRound4Tests.EveryReorderableCharacter_CountsAsAMark`, 98 ký tự),
net8 4388/4389 (test chập chờn khác `LvGopChatTests.ClearHistory_WithoutAPromptSurface_DeletesNothing`), net10 4389/4389.

- Nguyên nhân: `CharUnicodeInfo` của .NET Framework là Unicode 8.0 (ghi trong tài liệu `System.Char`, repo
  `dotnet/dotnet-api-docs`), còn chuẩn hoá trên máy CI biết dấu tới Unicode 11. Theo `UnicodeData.txt` và
  `DerivedAge.txt`, dấu có lớp tổ hợp khác 0, chưa phải dấu ở 8.0, tuổi 9.0 đến 11.0 là đúng 98 ký tự, 20 mã đầu trùng
  log CI.
- Sửa: `CombiningMarkTable.cs` giữ bảng dấu Mn / Mc / Me của Unicode 16.0 (sinh từ .NET 10.0.16). Một ký tự là dấu khi
  có trong bảng, hoặc nền nói là dấu (dấu thêm sau 16.0). Riêng U+1CF2, U+1CF3 (dấu ở 8.0, chữ cái từ 12.0) không hỏi
  nền, để ba nền giống nhau. Ký tự dưới U+0300 không tra bảng.
- Test: `CombiningMarkTableTests.cs`. Máy cloud: net10 4392/4392; add-in 2024 đến 2027 0 cảnh báo; test biên dịch cho
  net48 / net8.0 / net10.0. Chưa chạy test trên net48 (chờ CI).
- Khác nền còn lại (chưa sửa): ký tự định dạng thêm sau Unicode 8.0 (vd U+08E2, U+13430) không bị bỏ khỏi ô trên net48;
  `SkillNames` (mã cũ) đổi dấu mới thành `-` thay vì bỏ.

## Sửa: đọc quy tắc đúng lúc file đang được thay

CI xanh lần trước (run 51020117941) nhưng còn lỗi này. Lộ ở run 51038353360 (net48,
`TakingTheFolderCopy_DoesNotOverwriteASaveMadeMeanwhile`).

- Nguyên nhân: `ReplaceFileW` (dưới `File.Replace`) gồm nhiều bước đổi tên (tài liệu Microsoft, `nf-winbase-replacefilew`),
  không có cam kết nguyên tử; `ReadAddin` hỏi `Exists` một lần ngoài vòng thử lại nên báo `RuleDamaged`.
- Sửa: `ReadAddin` và `ReadFolder` mở thẳng file, vắng mặt / bị giữ / từ chối truy cập thì thử lại khoảng 300 ms; mất thật
  vẫn báo như cũ. `WriteAtomic` thử lại cả `UnauthorizedAccessException`. `projects.json` đã thử lại sẵn; các chỗ đọc
  `.bak` nằm dưới khoá kho, không đổi.
- Test: `ProjectReplaceRaceTests` (giả lập trên Linux; hành vi thật của Windows chờ CI).

## Kiểm sau sửa (cả hai mục)

Xoá `obj` / `bin` / `out`, build add-in 2024–2027: 0 cảnh báo, 0 lỗi. Biên dịch test ba nền: 0 lỗi. `dotnet test` net10.0:
4496/4496. Chưa chạy CI, chưa chạy trên Windows.
