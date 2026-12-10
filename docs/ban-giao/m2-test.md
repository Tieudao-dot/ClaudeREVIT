# Bàn giao: bước test M2 (xuất bản: PDF, DWG, IFC, Excel; nút "Thư mục xuất")

Nhánh `rvt/m2-test`, tách từ `af107c1` (commit cuối của `rvt/m-gop-a`, GA); gộp `origin/rvt/quy-tac-lam-viec`: "Already up to
date". Agent làm bước này là agent mới, chưa viết phần nào của M2. Máy làm việc: Linux trên cloud, .NET SDK 10.0.405 theo
`global.json`, Node 22; không có Windows, không có Revit, không chạy Claude Code thật. **Chưa xuất thật trên Revit.**

Việc: test độc lập đợt M2 theo mục M2 ("Điều kiện xong") và quy ước chung mục 4 của `docs/nang-cap-2/ke-hoach.md`, mục "Ghi
chú cho test M1 / M2 / M3" của `docs/ban-giao/m-gop-a.md`.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Nhận việc, chạy lại test gốc trên `af107c1` | `af107c1` | 2408/2408 (net10.0) |
| Rà mã, thử phá, cấy lỗi, sửa lỗi, test mới, checklist, bàn giao | `5ba214f` (commit mã cuối) | 2467/2467 (net10.0); bốn đời 0 cảnh báo; Node 139/139 |
| CI của `5ba214f` | run `48471179931` | **xanh** lượt đầu |
| Bàn giao kết quả CI (chỉ tài liệu) | commit cuối của nhánh | không đổi mã |

### CI

Run `48471179931` trên commit mã `5ba214f` (**commit mã cuối**), job "Build và test (Windows)" (`148895495902`, khoảng 9 phút):
**xanh** (success), lượt đầu, không có lượt sửa theo CI, không chạy lại.

- Build bốn đời Revit và các bước build khác: `0 Warning(s)`, `0 Error(s)`.
- Test: net48, net8.0, net10.0 mỗi nền `Total tests: 2467`, `Passed: 2467` (gồm test lối tắt mới chạy trên Windows).
- Máy chủ quản lý thiết bị: Node `# pass 139`, `# fail 0`.
- Thử bộ cài: `RESULT: all checks passed.`
- PDF probe net48, net8.0-windows, net10.0-windows: exit 0.
- Ảnh giao diện: `UI snapshot exit=0 images=48`.
- SIGNTEST đủ bốn bước (không secret: 41 file không ký; ký thử bằng chứng thư tự tạo 41 file, mật khẩu không vào log; ca biên;
  dọn chứng thư); `NOT SIGNED (chua ky)` vì chưa có chứng thư.
- Không gặp các lỗi chập chờn đã biết (treo net48 ở `SkillHardeningTests` / `Gd4AttackTests`,
  `StopWithIdleConnectionsOpen_IsQuick`).

## Đã kiểm

### Rà mã so với "Điều kiện xong" và quy ước chung

| Mục | Kết quả |
| --- | --- |
| 3 lệnh có mặt, nhóm `m2-export` dưới `// m2:`, tên `export_…`, `writes: true`, không phá huỷ | Đạt |
| Mẫu ghi đủ (`WriteToolSamples.M2.cs`), lệnh xuất khai 0 phần tử (`WriteIntent.ForExport`) | Đạt |
| Đi đường lệnh ghi: `context.Write` một lần → cổng an toàn → `RunExport` (ngoài Transaction) / Transaction tạm luôn huỷ (IFC); không bước Ctrl+Z | Đạt (Revit giả; `RevitTransactions` đọc mã) |
| Tài liệu chỉ đọc / family editor / không có tài liệu: bị từ chối trước khi chạy | Đạt (test chung `DocumentProblems_StopEveryWriteTool` chạy cả 3 mẫu) |
| Xem trước (`PreviewGate`) chặn cả 3 lệnh, không hỏi, không file | Đạt (`PreviewGateTests`, `MGopATests`) |
| Không tham số confirm / force / skip…, không tham số đường dẫn (`name` chỉ là tên gợi ý) | Đạt (`M0StaticTests`, `SafetyBypassTests`) |
| Thư mục `Documents\AIchatREVIT\Xuat\<dự án>\<ngày_giờ>`, `SafePaths`, không qua lối tắt, Documents trên ổ mạng bị từ chối | Đạt; thêm test lối tắt **bên trong** thư mục của lần xuất (lỗi 5 dưới) |
| Tên file lạ / quá dài / trùng: làm sạch, cắt dưới 259 ký tự, không ghi đè | Đạt; thêm 18 tên độc × 5 cách gọi (3 lệnh) |
| Excel: dựng trong bộ nhớ rồi `FileMode.CreateNew`, ô chữ `inlineStr`, không công thức | Đạt; một lỗi ô số (lỗi 2 dưới) |
| IFC luôn hỏi; quá 20 mục thì hỏi; tối đa 10 lệnh xuất mỗi lượt | Đạt; một lỗi đếm song song (lỗi 1 dưới) |
| Nhật ký lệnh không ghi nội dung file | Đạt (`MGopATests.NhatKyLenh_…`) |
| Kết quả có cảnh báo Revit theo trần của K2 (`DrawTools.AddWarnings`, GA tách), không câu hoàn tác | Đạt (`NcKhep2Tests.EveryWriteTool_WithThousandsOfLongRevitWarnings_…` chạy cả 3 lệnh xuất; đã rà `ExportResult`) |
| Mô tả lệnh tiếng Anh, chữ hộp hỏi tiếng Việt một dòng | Đạt |
| Con số ở `ToolLimits.M2.cs` (số 15–21) | Đạt, đúng cột "Đề xuất" |
| Nút "Thư mục xuất": chỉ mở `Documents\AIchatREVIT\Xuat` qua `SystemProcessLauncher`, không tự mở file | Đạt; thêm test tĩnh (không gom Explorer vào nhóm tiến trình) |
| `tools/list` | Không đổi (không sửa mô tả hay schema): M2 vẫn 3 129 / 3 600, tổng 70 977 / 80 000 như GA |

### Đối chiếu Revit API (RevitAPI.xml của gói Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0, đọc 10/12/2026)

Có ở cả bốn đời: `Document.Export` ba dạng (PDF `IList<ElementId>` + `PDFExportOptions`; DWG `string, ICollection<ElementId>,
DWGExportOptions`; IFC `string, string, IFCExportOptions`), `PDFExportOptions.Combine` / `FileName` / `StopOnError` /
`PaperFormat`, `ExportPaperFormat.Default`, `DWGExportOptions.GetPredefinedOptions` (trả null khi không có tên, mã đã xử lý),
`DWGExportOptions.MergedViews`, `ExportDWGSettings.ListNames`, `IFCExportOptions.FileVersion` / `FilterViewId`,
`IFCVersion.IFC2x3CV2` / `IFC4RV` / `IFC4DTV`, `View.CanBePrinted`, `ViewSchedule.GetTableData`,
`IsTitleblockRevisionSchedule`, `IsInternalKeynoteSchedule`, `TableData.GetSectionData`, `TableSectionData.FirstRowNumber` /
`FirstColumnNumber`, `TableView.GetCellText`, `ScheduleDefinition.ShowHeaders`, `OptionalFunctionalityNotAvailableException`,
`FileAccessException`. `PDFExportOptions.SetExportInBackground` chỉ từ 2025 (đúng chỗ duy nhất có `#if`: `RevitCompat.M2.cs`).
Ghi chú: `MergedViews` khai trên `DWGExportOptions` (không phải `ACADExportOptions` như kế hoạch viết), mã dùng đúng.

## Lỗi tìm được (đều đã sửa)

| # | Lỗi (lời thường) | Mức | Chỗ sửa | Test tái hiện |
| --- | --- | --- | --- | --- |
| 1 | **Giới hạn 10 lệnh xuất mỗi lượt lọt được** khi hai lệnh xuất đến cùng lúc: lệnh thứ 10 (IFC hay xuất lớn) đang chờ hộp hỏi thì lệnh xuất khác vẫn thấy "mới 9" và chạy; khách bấm Có thành 11 lệnh. Gốc: cổng xét ở một lần khoá, cộng ở lần khoá khác (lỗi GA nêu) | trung bình (thực tế lệnh chạy nối tiếp trên luồng chính của Revit nên khó gặp) | `SafetyPolicyGate.ReviewExport` (`src/AIchatREVIT.Tools.Core/SafetyPolicy.cs`, phần M0 chỉ dùng cho lệnh xuất): xét và **giữ chỗ** trong cùng một khoá; bấm Không hoặc hộp hỏi lỗi thì trả chỗ lại (lần bị Không vẫn không bị đếm, như M0 chốt) | `M2AttackTests.ExportLimit_ASecondExportWhileTheLastFreeOneIsAsking_CannotSlipThrough` (xuất lớn, IFC), `ExportLimit_ADeclinedExport_GivesItsPlaceBack`, `ExportLimit_ADialogThatThrows_…`, `ExportLimit_ManyExportsAtOnce_ExactlyTheLimitRuns` (40 lệnh cùng lúc → đúng 10) |
| 2 | **Ô Excel "12" kèm xuống dòng thành ô số hỏng**: mẫu nhận số dùng `$`, mà trong .NET `$` khớp cả trước dấu xuống dòng cuối, nên "12↵" ghi thành `<v>12↵</v>` (Excel báo sửa file hoặc đọc sai) | thấp | `XlsxWriter.NumberPattern` neo bằng `\z` | `IsNumber_RefusesTextAroundTheNumber_IncludingATrailingNewLine`, `CellWithANumberAndANewLine_IsWrittenAsText_WithItsNewLine`, ca "12\n" trong `Schedules_WithHostileNamesAndCells_…` |
| 3 | **In gộp PDF báo "xong" dù Revit báo lỗi một phần**: Revit trả false (có view xuất lỗi, `StopOnError = false`) mà vẫn ghi file; lệnh coi là thành công trọn vẹn, Claude không biết file có thể thiếu trang | thấp | `ExportSheetTools.ExportOne` / `ExportResult`: mục như vậy vào `incomplete` kèm `incomplete_note` (chỉ có khoá khi có mục; cả DWG, IFC) | `CombinedPdf_RevitReportsAnErrorButWritesTheFile_ClaudeIsTold` |
| 4 | **Thời gian xuất (`seconds`) gồm cả lúc khách đọc hộp hỏi** (đồng hồ chạy từ trước `context.Write`) | thấp | Ba file nhóm lệnh: đồng hồ bắt đầu trong việc của `context.Write` | `Seconds_CountOnlyTheExport_NotTheTimeTheUserSpendsOnTheQuestion` |
| 5 | **Thiếu test**: bỏ kiểm "file mới nằm trong thư mục, không qua lối tắt" (`M2Files.NewFiles`) không test nào đỏ (cấy lỗi 12) | — (mã đúng, test thiếu) | Thêm test | `AFileThatRevitWritesThroughALinkInsideTheExportFolder_StopsTheExport` (Linux: symlink; Windows: symlink hoặc junction) |

Bốn lỗi 1–4 đã kiểm bằng cách gỡ phần sửa (`git stash` mã `src/`): 9 test của `M2AttackTests` đỏ đúng chỗ; trả phần sửa: xanh.

## Test mới

`tests/AIchatREVIT.Tests/Tools/M2/M2AttackTests.cs` (59 ca theo cách đếm của xUnit), ngoài các test tái hiện ở bảng trên:

- 18 tên `name` độc (`..\..\`, `../`, đường tuyệt đối, đường mạng, `\\?\`, `CON`, `nul.txt`, `COM1`, `a:b::$DATA`, chỉ dấu chấm,
  ký tự NUL / xuống dòng, ký tự RTL, `%USERPROFILE%`, chữ toàn khổ `．．／`, dấu ngoặc / `|*?`, 200 ký tự, emoji) × 5 cách gọi
  (PDF gộp, PDF tách, DWG, IFC theo view 3D, Excel): file chỉ nằm trong thư mục của lần xuất, tên một chặng ASCII, không tên
  thiết bị, không dấu chấm trong tên gốc, đường dẫn ≤ 259; cả cây Documents giả chỉ có đúng các file lệnh đã báo.
- Tham số biên `export_sheets` (11 ca: chuỗi trắng, id không có / âm / tràn số, sheet đưa vào `views`, mảng rỗng,
  `all_sheets: false` một mình, `format` sai hoa thường / lạ, `all_sheets` kiểu chữ, `dwg_setup` rỗng): bị từ chối có gợi ý,
  không thư mục, không gọi Revit, không hỏi.
- Cùng một sheet theo số / tên / hoa thường / khoảng trắng: xuất một lần. Đúng 20 mục DWG (kèm mục trùng) chạy không hỏi; 21
  mục bị từ chối trước khi hỏi.
- Excel: tên bảng độc ("History", trùng hoa thường, `[]:*?/\`, nháy đơn, 40/41 ký tự, ký tự điều khiển), ô `=HYPERLINK(…)`,
  `@SUM`, `-1+1`, nửa cặp surrogate, ký tự điều khiển: tên trang hợp lệ, không trùng, khớp kết quả gửi Claude; không ô công thức.
  Bảng rỗng vẫn thành trang; mọi bảng không đọc được thì không có file.
- Test tĩnh lớp Revit (không có Revit trên máy build): PDF đặt `Combine = true`, `FileName`, `PaperFormat = Default`,
  `StopOnError = false`, gọi `RevitCompat.PdfInForeground`; DWG đặt `MergedViews` **sau** khi đọc thiết lập đã lưu; IFC đặt
  `FileVersion`, `FilterViewId`, không dùng `IFC4x3`; đọc bảng bỏ bảng revision / keynote, cắt theo `maxRows`, không dùng
  `ViewSchedule.Export`; không `PrintManager` / `PostCommand` / `UIDocument`. Nút "Thư mục xuất" truyền đúng
  `new[] { locations.Root }`, không `KillTreeOnClose` (gom Explorer vào nhóm tiến trình thì đóng nhóm là đóng cửa sổ), kiểm
  đường dẫn trước khi tạo thư mục.

Tổng: 2408 → 2467 test (net10.0). Không bỏ, không tắt, không nới test cũ nào.

## Cấy lỗi

33 lỗi cấy vào mã M2 (và phần M0 dùng cho lệnh xuất), mỗi lỗi chạy nhóm test M0, M2, Gop, PreviewGate, Nc0, SafetyBypass,
NcKhep2, StaticRules, Adversarial, SafetyPolicy (khoảng 490 test). Lần đầu **32/33 bị bắt**; lỗi 12 không bị bắt → thêm test
(lỗi 5 ở trên), chạy lại: **33/33 bị bắt**.

| # | Cấy lỗi | Bị bắt bởi |
| --- | --- | --- |
| 1 | Bỏ kiểm độ dài thư mục trước khi hỏi | `LongExportFolder_…` |
| 2 | Nới trần 50 / 20 mục | `TooManySheets_…`, `ExportSheets_AtTheLimit_…` (mới) |
| 3 | Không bỏ view không in được | `UnprintableViews_…` |
| 4 | Không bỏ mục trùng | 3 test |
| 5 | IFC dùng cách mở `Export` (không Transaction tạm, không luôn hỏi) | 26 test |
| 6 | Đọc bảng quá `MaxScheduleRows` | `Schedules_AllSchedules_…` |
| 7 | Không lọc ký tự XML lạ trong ô | 2 test |
| 8 | Tên trang Excel trùng | 2 test |
| 9 | Dòng tiêu đề ghi dạng số | `BoldHeaderRows_…` |
| 10 | Ô chữ ghi `t="str"` (công thức chữ) | 8 test |
| 11 | Mặc định không gộp PDF | 4 test |
| 12 | Bỏ kiểm file mới nằm trong thư mục / qua lối tắt | lần đầu không; sau: `AFileThatRevitWritesThroughALink…` (mới) |
| 13 | Không ghi mục Revit không ghi file vào `failed` | `RevitWritesNothing_…` |
| 14 | Bỏ câu "không đổi mô hình, không bước hoàn tác" | `Pdf_Combined_…` |
| 15 | Khai 1 mục cho cổng (lách ngưỡng hỏi) | 3 test |
| 16 | Không đổi dấu chấm trong tên file | 8 test |
| 17 | Tên trang Excel không làm sạch | `Schedules_ToOneWorkbook_…` |
| 18 | Nút mở Documents thay cho `…\Xuat` | `ExportFolderButton_…` (cũ và mới) |
| 19 | Bỏ `MergedViews` | `RevitLayer_SetsTheExportOptions…` (mới) |
| 20 | Bỏ `PdfInForeground` | 2 test (mới + cũ) |
| 21 | `StopOnError = true` | 2 test |
| 22 | Không bỏ bảng keynote | 2 test |
| 23 | `SetExportInBackground(true)` | 1 test |
| 24 | Lần bị Không vẫn bị đếm | 5 test |
| 25 | Excel bỏ qua `folder.FilePath` (có thể ghi đè) | `EveryRevitWrite_…GetsItsFileName…` |
| 26 | `FileMode.Create` (ghi đè) | 2 test |
| 27 | Nhận `dwg_setup` với PDF | 1 test |
| 28 | Số sheet phân biệt hoa thường | 2 test |
| 29 | Không bỏ bảng không đọc được | 2 test |
| 30 | Không tránh tên trang "History" | 2 test |
| 31 | Nhận `combine` với DWG | 1 test |
| 32 | IFC nhận view không phải 3D | 1 test |
| 33 | Không kiểm độ dài đường dẫn (thư mục quá sâu) | 1 test |

## Kết quả build và test (máy cloud)

- Add-in Revit 2024, 2025, 2026, 2027 (`-p:EnableWindowsTargeting=true`): 0 cảnh báo, 0 lỗi.
- `dotnet test tests/AIchatREVIT.Tests -c Release`: **2467/2467** (net10.0).
- `-p:AllTestFrameworks=true`: biên dịch đủ net48, net8.0, net10.0; 0 cảnh báo, 0 lỗi.
- `tests/AIchatREVIT.UiSnapshot` build: 0 cảnh báo, 0 lỗi.
- Node máy chủ (`node --test "server/apps-script/test/*.test.js"`): 139/139.

## Con số chờ chủ dự án duyệt

Không có số mới. Số 15–21 của M2 và số 1–6 của M0 giữ nguyên. Số kỹ thuật trong test (khách không thấy): hộp hỏi giả mở 2,5
giây, `seconds` phải dưới 1,5; 40 lệnh xuất cùng lúc.

## Quyết định tự chọn

| # | Quyết định | Lý do | Đổi lại |
| --- | --- | --- | --- |
| 1 | Sửa lỗi đếm lệnh xuất ngay trong `SafetyPolicyGate.ReviewExport` (file chung `SafetyPolicy.cs`), chỉ hàm của lệnh xuất | Brief cho sửa "phần M0 dùng riêng cho lệnh xuất"; `m0.md` mục 6 ghi bộ đếm này thuộc đường lệnh xuất; phần đếm phần tử của đợt 1 không đụng; không thêm trường (giữ luật `SafetyBypassTests`) | KA có thể gom cách viết với phần đếm phần tử |
| 2 | Giữ chỗ trước khi hỏi: trong lúc một hộp hỏi xuất đang mở mà đã chạm 10, lệnh xuất khác bị từ chối dù sau đó khách bấm Không | Chặt hơn, không lỏng hơn; khách gửi tin mới là xuất tiếp được | Đổi sang "xét lại sau khi hỏi" nếu thấy phiền |
| 3 | Báo "có thể thiếu trang" bằng hai khoá `incomplete`, `incomplete_note` chỉ khi có mục như vậy | Không đổi hình dạng kết quả của các ca bình thường, không đổi `tools/list` | Bỏ hai khoá nếu Revit thật không bao giờ trả false mà vẫn ghi file |
| 4 | `seconds` tính từ lúc bắt đầu việc trong `context.Write` (IFC: gồm lúc mở Transaction tạm) | Là thời gian Revit bận, đúng ý "thời gian chạy" của kế hoạch | — |
| 5 | Không sửa: `sheets` kèm `all_sheets: false` bị từ chối "not both" | Claude đọc câu lỗi và gọi lại được; giữ hàm chung `Args.NotBoth` | Sửa ở lệnh nếu thấy Claude hay gửi vậy |

## Chưa kiểm được

- **Chưa chạy trên Revit thật, chưa chạy trên Windows** (ngoài CI): mọi lệnh xuất chỉ chạy trên Revit giả; phần gọi Revit API chỉ
  kiểm biên dịch bốn đời và đọc mã (test tĩnh). Checklist thử tay `docs/checklist-m2.md` (đã cập nhật: nhánh, biểu tượng nút mới
  của GA, mục 3.6 `seconds` không gồm lúc đọc hộp hỏi, mục 3.8 in gộp lỗi một phần, mục 6.5–6.7 cột ẩn, tiêu đề nhóm cột nhiều
  tầng, ô số kèm xuống dòng).
- Chưa biết trên Revit thật: cột ẩn của bảng thống kê có nằm trong `TableSectionData` không; bảng có nhóm tiêu đề cột nhiều tầng
  (mã coi đúng một dòng tên cột); `MergedViews = true` có đúng là "không file xref rời" như kế hoạch hiểu (XML ghi "merge all views
  in one file (via XRefs)"); IFC trong tài liệu workshared; Revit.ini tắt chạy nền; thời gian xuất 50 sheet.
- net48 và net8.0 chỉ chạy thật trên CI.

## Lỗi ngoài phạm vi M2 (cho KA, không sửa)

- `ExportFolder` (M0, `TC/Files/ExportLocations.cs`): `Plan` chọn tên thư mục cho hộp hỏi, `Create` chọn lại; nếu một lần xuất khác
  tạo cùng tên trong lúc hộp hỏi mở thì file nằm ở `<ngày_giờ>_2` dù hộp hỏi ghi `<ngày_giờ>`. Kết quả gửi Claude vẫn ghi đúng thư
  mục thật. Mức thấp.
- Excel bị đầy ổ giữa lúc ghi (`FileMode.CreateNew` rồi chép từ bộ nhớ) để lại file dở trong thư mục mới của lần xuất; lớp lõi không
  được xoá file (`SafetyBypassTests.EveryDeleteInTheRevitLayer_…`). Lệnh vẫn báo lỗi. Mức thấp.

## Thời gian

Khoảng 2 giờ trên máy cloud. Phần tốn nhất: chạy 33 lần cấy lỗi (mỗi lần build và chạy khoảng 490 test, gần 1 giờ), rà mã
lệnh xuất và cổng. Không xem được số token chính xác.
