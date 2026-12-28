# Bàn giao: test đợt nâng cấp N0 (chỗ cắm)

Nhánh `rvt/nc0-test`, xuất phát `aedd267` (= tip N0 `9ebd535` + gộp quy tắc `1940671`). Agent test là agent mới, chưa viết
phần nào của N0. Máy: Linux trên cloud, .NET SDK 10.0.405; không có Windows, Revit, WPF, Inno Setup; không chạy Claude Code
thật. Việc: mục N0 và "Test N0" của `docs/nang-cap/ke-hoach.md`.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Nhận việc, chạy lại test gốc trên `aedd267` | `aedd267` | 1143/1143 (net10.0) |
| So `tools/list` trước / sau N0 (dựng lại từ `f1a38ac`) | — | Giống từng ký tự, trừ enum và mô tả `kind` của `list_types` |
| Thử hai nhóm lệnh mới theo `cho-cam.md`, gộp song song | — (bản clone tạm, đã xoá) | Đủ hướng dẫn trừ 3 chỗ thiếu (đã bổ sung); gộp không xung đột; 1147/1147 |
| Cấy lỗi 29 kiểu, hai lượt | — (bản clone tạm) | Lượt 1: 6 kiểu không bị bắt; lượt 2 (sau sửa): cả 29 đều bị bắt (xem "Cấy lỗi") |
| Sửa test, tài liệu; build bốn đời, test | `03ff160` | 1148/1148 (net10.0); bốn đời 0 cảnh báo; `AllTestFrameworks` biên dịch đạt; CI xanh (run `48298489496`, lần 2) |

### CI

- Commit mã cuối `03ff160`, run `48298489496` (job "Build và test (Windows)").
- Lần 1: build bốn đời 0 cảnh báo, 0 lỗi; net8.0 và net10.0 1148/1148; **net48 1147/1148**, đỏ ở
  `McpServerHardeningTests.RestartedServer_HasNewPortAndToken_OldTokenIsUseless` ("No exception was thrown": nối lại được
  cổng cũ sau khi dựng lại server). Test này có từ trước N0, không liên quan phần sửa của bước này (bước này không đụng
  `src/` hay test MCP); nhiều khả năng một test khác chạy song song vừa mở cổng trùng cổng cũ vừa được trả. Ghi ở "Chưa
  kiểm được" để bước sau theo dõi.
- Lần 2 (chạy lại job lỗi, lượt sửa theo CI thứ 1/3, không đổi mã): **xanh**, cả ba nền 1148/1148 (net48, net8.0,
  net10.0), build bốn đời 0 cảnh báo, 0 lỗi; test trên đỏ ở lần 1 đạt.
- Commit bàn giao sau `03ff160` chỉ sửa `docs/**`, CI không chạy lại.

## Đã kiểm

### 1. `tools/list` trước và sau N0, từng ký tự

- Dựng lại từ commit trước N0 `f1a38ac` (tip `rvt/test-tong`) trong bản clone tạm, không dựa vào ảnh chụp N0 tự lưu: một
  test tạm dựng MCP server thật (`McpHttpServer` + `CompositeToolProvider` gồm lệnh Revit và hai lệnh Skill vẽ, đúng như
  add-in), gọi `tools/list` qua HTTP 127.0.0.1 hai kiểu (JSON-RPC cũ và kiểu có tiêu đề `Mcp-Method`), ghi nguyên văn câu
  trả lời. Làm y hệt trên `aedd267`.
- Kết quả: 18 lệnh, cùng thứ tự. Thay enum và câu mô tả `kind` của `list_types` bản sau bằng bản trước (mỗi thứ đúng một lần
  trong câu trả lời) thì **hai câu trả lời giống nhau từng byte**, cả hai kiểu gọi. Enum mới = 6 giá trị cũ rồi `beam`, `roof`,
  `stairs`, `title_block`, `floor_plan_view`, `section_view`, `view_3d`, `dimension`, `tag`; mô tả mới = mô tả cũ + một câu.
- Ảnh chụp `tests/AIchatREVIT.Tests/Tools/Data/tools-list-truoc-nc0.txt` của N0: 16 dòng đều có nguyên văn trong câu trả lời
  dựng lại từ `f1a38ac` và bằng đúng 16 lệnh Revit (so JSON từng lệnh): ảnh chụp đúng.
- Lời dặn Claude (`RevitRules.Text`) trước / sau: chỉ khác đúng một gạch đầu dòng (bỏ danh sách lệnh và câu "không tạo được
  view, sheet, kích thước, phòng, mái, cầu thang"). Vẫn còn đủ: chỉ lệnh `mcp__aichatrevit__` đọc / đổi mô hình, không chạy
  mã, không mở / lưu file, không nạp family, lệnh nào không có thì nói thẳng và chỉ cách làm tay, không có lệnh thì báo kết
  nối chưa sẵn sàng và không giả là đã sửa; đọc trước khi vẽ; mỗi lệnh ghi một bước Ctrl+Z; xoá luôn hỏi, cộng dồn trong
  lượt, bị từ chối thì không thử lại; không đoán id; Revit đang bận; skill không nới được giới hạn nào.

### 2. Thêm nhóm lệnh thứ hai theo đúng `cho-cam.md`

Trong bản clone tạm (`/home/user/aichat-nc0t-thu`, đã xoá), hai nhánh cùng tách từ `aedd267`, mô phỏng hai đợt song song,
chỉ làm theo `cho-cam.md` (khác nhóm thử `TransformTools` / `DemoMarkerTools` của N0):

- Nhánh "N2 thử", chỗ giữ `// nc2`: nhóm `RoofTools` (`nc2-roof`): `list_roofs` (đọc) và `set_roof_slope` (ghi, **sửa
  phần tử đã có**, khai `CountsExistingElements`). File: `ToolLimits.Nc2.cs`, `Backend.Nc2.cs` (một phương thức đọc mới
  của `IRevitBackend`, một phương thức ghi của `IRevitWriter`, một lớp kết quả), `Groups/RoofTools.cs`, `RevitBackend.Nc2.cs`,
  `RevitWriter.Nc2.cs`, `FakeRevit.Nc2.cs`, `WriteToolSamples.Nc2.cs`, `SchemaSamples.Nc2.cs`, `Nc2/RoofToolsTests.cs`, một
  dòng ở `ToolGroups.cs`.
- Nhánh "N3 thử", chỗ giữ `// nc3`: nhóm `ViewTools` (`nc3-view`): `list_views` (đọc) và `rename_views` (ghi, sửa phần tử đã
  có; lỗi tên trùng giữa chừng thì rollback), thêm `RevitCompat.Nc3.cs` có `#if REVIT2024` để thử chỗ `#if` được phép.
- Không phải sửa file nào ngoài file của đợt và một dòng đăng ký. Add-in Revit 2024, 2025, 2027 build 0 cảnh báo; toàn bộ
  test xanh trên từng nhánh (1146, 1144) và sau khi gộp (1147). Các test chung tự chạy lệnh mới (cổng an toàn, tài liệu chỉ
  đọc, schema…).
- Gộp git: nhánh "gộp" từ `aedd267`, `merge` nhánh N2 rồi nhánh N3: **không xung đột**; `ToolGroups.cs` có đúng hai dòng mới
  dưới hai chỗ giữ.
- Thử quên từng phần: bỏ `CountsExistingElements` → `Gd4AttackTests.EveryCreateTool_…` đỏ; xoá `WriteToolSamples.Nc2.cs` →
  `SafetyBypassTests.EveryWriteTool_HasASample_…` và hai test khác đỏ; xoá `SchemaSamples.Nc3.cs` → bốn test `SchemaTests` /
  `Nc0ChoCamTests` đỏ.
- Hướng dẫn thiếu 3 chỗ (đã bổ sung vào `cho-cam.md`, xem "Lỗi tìm được"): phần đọc giả phải gọi `Touch(…)`; `JsonValue.Add`
  không nhận số thực; các hàm phụ của `ElementTools` là `private`. Ghi thêm: danh sách loại giả không được chụp khi hoàn tác.

### 3. Rà mã N0

- **Không đổi hành vi:** `git diff f1a38ac 9ebd535 -- src/` không chạm `SafetyPolicy.cs`, `CommandLog.cs`,
  `CommandLoggedTools.cs`, `GuardedChatBackend`, `RevitUnitConverter.cs`, `Units.cs`, `ElementTools.cs`, `DrawTools.cs`,
  `PlaceTools.cs`, `EditTools.cs`, `MainThreadDispatcher.cs`. `ToolService.cs` chỉ đổi `ToolCatalog`. `ToolContext.Write`
  giữ thứ tự: kiểm workshared → `Gate.Review` → `RunWrite(…, intent.Scope, …)`. `RevitTransactions.RunTransaction` là thân
  hàm cũ nguyên văn (rollback, `IFailuresPreprocessor`, "Revit đang bận"…). Tên tiếng Việt, tên Transaction không đổi
  (`tools/list` giống từng byte, gồm `title`).
- **`WriteIntent.Scope`:** mặc định `Normal` (tham số tuỳ chọn cuối), giá trị lạ ném lỗi, thuộc tính chỉ đọc, bản sao gửi hộp
  xác nhận giữ scope. `StairsEdit` không lách cổng: scope chỉ được đọc sau `Gate.Review`; trên Revit thật `RunStairsScope` ném
  "chưa hỗ trợ" trước khi chạy việc ghi, giá trị khác ném lỗi. Bước test thêm: chỉ lệnh cầu thang được dùng `StairsEdit`.
- **9 `kind` mới:** đối chiếu `RevitAPI.xml` và `RevitAPI.dll` của `Nice3point.Revit.Api.RevitAPI` 2024.0.0, 2025.0.2,
  2026.0.4, 2027.0.0 trong kho NuGet: có đủ `RoofType`, `Architecture.StairsType`, `ViewFamilyType.ViewFamily`,
  `ViewFamily.FloorPlan` / `Section` / `ThreeDimensional`, `DimensionType.StyleType`, `DimensionStyleType.Linear`,
  `ElementMulticategoryFilter`, `ElementType.FamilyName`, `Document.GetDefaultElementTypeId`, sáu `ElementTypeGroup` dùng
  tới, và chín `BuiltInCategory` (`OST_StructuralFraming`, `OST_TitleBlocks`, bảy nhóm tag). `ElementClassFilter` (`OfClass`)
  nhận lớp con (tài liệu XML), và không có `RoofType`, `StairsType`, `ViewFamilyType`, `DimensionType` trong danh sách lớp không
  lọc được; tag lọc theo nhóm (không theo lớp `RoomTagType`, lớp này nằm trong danh sách không lọc được). Phần giả khớp: cùng
  bộ loại có mặc định (mái, cầu thang, ba loại view, kích thước), dầm / khung tên / tag không có; bước test thêm một test so
  hai bên. Chưa chạy trên Revit thật.
- **Test tĩnh sau khi nới sang `X*.cs`:** cấy lỗi (mục dưới). Tìm 1 kẽ hở có từ trước, nay quan trọng hơn (số ở dòng tiếp theo
  của schema) và các kẽ hở của chỗ cắm (M20, M21, M24, M28, M29); đã chặn.
- **Reflection gom mẫu:** `Nc0ChoCamTests.Reflection_GathersEverySampleSetWrittenInTheTests` so số thuộc tính trong mã với số
  hàm tìm được; hàm mẫu sai dạng (không `static`) thì ném lỗi; hai bộ có mẫu cùng một lệnh thì ném lỗi; thiếu mẫu ghi / mẫu
  schema thì test chung đỏ (thử ở mục 2 và cấy lỗi M23).

### 4. Build và test

- `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024`, `2025`, `2026`, `2027`: 0 cảnh báo, 0 lỗi (`src/` không
  đổi so với N0).
- `dotnet test tests/AIchatREVIT.Tests -c Release`: 1148/1148 trên net10.0 (N0: 1143; thêm 5 test, không bỏ, không tắt test nào;
  một test sửa chặt hơn).
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true`: net48, net8.0, net10.0, 0 cảnh báo, 0 lỗi.

## Lỗi tìm được và cách sửa

| # | Lỗi | Mức | Sửa |
| --- | --- | --- | --- |
| 1 | Lệnh **sửa** phần tử đã có (khai `CountsExistingElements`) được miễn test "khai đúng số phần tử tạo ra", và không test chung nào khác so số khai cho cổng với số phần tử thật sự đổi: lệnh xoay / đổi tên / đổi dốc của N1–N3 khai 0 phần tử mà sửa hàng trăm phần tử thì cổng không hỏi, test vẫn xanh (cấy lỗi M24) | cao (lách ngưỡng hỏi lại) | Test mới `Nc0KiemLaiTests.EveryWriteTool_DeclaresAtLeastTheElementsItChanges_…`: với mẫu của mọi lệnh ghi, số phần tử đổi (thêm, bớt, khác dòng dấu vân tay) ≤ số khai cho cổng |
| 2 | Lệnh sửa phần tử đã có mà quên truyền `elementIds` thì không kiểm phần tử workshared người khác đang giữ; không test chung nào bắt (M21) | cao | Cùng test trên: lệnh ghi không tạo phần tử mới phải gọi kiểm workshared (`OwnershipChecks` tăng) |
| 3 | Số khách gặp đặt ở dòng tiếp theo của `new XxxSchema(…)` (tham số xuống dòng) lọt qua `ToolCore_HasNoCustomerNumbersOutsideToolLimits` (M05). Có từ trước N0, nhưng từ N1 mười đợt viết schema mới | trung bình | Test đọc thêm trọn lời gọi qua nhiều dòng (khớp ngoặc, bỏ chuỗi, ký tự, chú thích); vẫn giữ phép kiểm theo dòng cũ |
| 4 | File nhóm lệnh tự khai `partial class ToolLimits { const int X = 500; }` thì số đó nằm ngoài file `ToolLimits*.cs` mà test không thấy (M28); tương tự mở rộng `IRevitBackend` ngoài `Backend*.cs` | trung bình | Test mới `Nc0KiemLaiTests.LimitClassesAndBackendInterfaces_AreExtendedOnlyInTheirOwnFiles` |
| 5 | Lệnh không phải cầu thang dùng `WriteScope.StairsEdit` thì test xanh (Revit giả coi như Transaction), trên Revit thật lệnh báo "chưa hỗ trợ" hoặc (sau N2) ghi theo đường cầu thang (M20) | trung bình | Test mới `Nc0KiemLaiTests.StairsEditScope_IsUsedOnlyByTheStairsGroup` (cả ép kiểu `(WriteScope)…`) |
| 6 | Dòng đăng ký đặt dưới chỗ giữ của đợt khác không bị bắt (hai nhóm trùng tên nhóm thì `Nc0ChoCamTests.ToolNamesAndDisplayNames_…` đã bắt, M19) | thấp | Test mới `Nc0KiemLaiTests.EachUpgradeGroup_HasAUniqueName_AndIsRegisteredUnderItsOwnPlaceholder` (tên `nc<N>-…`, đúng chỗ giữ) |
| 7 | Không test nào giữ Revit thật và Revit giả cùng bộ loại có mặc định dự án | thấp | Test mới `Nc0KiemLaiTests.RealAndFakeRevit_AgreeOnWhichKindsHaveAProjectDefaultType` |
| 8 | `cho-cam.md` thiếu: phần đọc giả gọi `Touch(…)` (không gọi thì test không bắt được lời gọi ngoài luồng chính); trả số thực bằng `JsonValue.From` / `context.MmJson`; hàm phụ của `ElementTools` là `private`; danh sách loại giả không được chụp khi hoàn tác; các luật mới ở trên | thấp (tài liệu) | Bổ sung `docs/nang-cap/cho-cam.md` mục 3.3, 3.4, 3.6, 5, 8 |

Không lỗi nào ở mã add-in (`src/`): N0 không đổi hành vi lệnh nào. Mọi sửa nằm ở test và tài liệu.

## Cấy lỗi

Trong bản clone tạm có hai nhóm thử (mục 2), mỗi lần cấy một lỗi rồi chạy toàn bộ bộ test (script ngoài repo, đã xoá).
Lượt 1 trên bộ test của N0; lượt 2 trên bộ test sau khi sửa (chỉ các lỗi lượt 1 không bắt, cộng hai kiểu mới).

| # | Cấy gì | Lượt 1 (test của N0) | Lượt 2 (sau sửa) |
| --- | --- | --- | --- |
| M01 | `UnitUtils.ConvertToInternalUnits` trong file mới `RevitWriter.Nc9.cs` | `StaticRulesTests.UnitUtils_OnlyInTheConverter`, `…UnitConversionCalls_OnlyInTheConverter_…` | — |
| M02 | `new Transaction(` trong `RevitWriter.Nc9.cs` | `StaticRulesTests.OneTransactionPlace_NamedByToolNames`, `…TransactionTypes_AreNamedOnlyInRevitTransactions` | — |
| M03 | `#if REVIT2024` trong `RevitWriter.Nc3.cs` | `StaticRulesTests.VersionDifferences_IfDirectives_OnlyInRevitCompat` | — |
| M04 | số 500 trong `new ArraySchema(…)` cùng dòng, file `Groups/ViewTools.cs` | `AdversarialToolTests.ToolCore_HasNoCustomerNumbersOutsideToolLimits` | — |
| M05 | số 500 ở **dòng tiếp theo** của `new ArraySchema(…)` | **không bắt** | `AdversarialToolTests.ToolCore_HasNoCustomerNumbersOutsideToolLimits` |
| M06 | `ToolLimits.Nc9.cs` khai thêm lớp khác | `AdversarialToolTests.ToolLimitFiles_DeclareOnlyNumberClasses` | — |
| M07 | `ToolLimits.Nc9.cs` có hàm dựng schema với số 500 | `AdversarialToolTests.ToolLimitFiles_DeclareOnlyNumberClasses` | — |
| M08 | `RevitWriter.Nc9.cs` khai thêm một lớp khác | `StaticRulesTests.PartialClassFiles_DeclareOnlyTheirOwnClass` | — |
| M09 | file `RevitUnitConverter.Nc9.cs` khai lớp `RevitWriter` gọi `UnitUtils` (mượn tên file được miễn) | `StaticRulesTests.PartialClassFiles_DeclareOnlyTheirOwnClass` | — |
| M10 | `ConvertToInternalUnits` trong `RevitBackend.Nc3.cs` | hai test `UnitUtils…`, `UnitConversionCalls…` | — |
| M11 | `new XYZ(0, 0, level.Elevation)` trong `RevitWriter.Nc3.cs` | `StaticRulesTests.Geometry_UsesProjectElevation_NotLevelElevation` | — |
| M12 | `WorksharingUtils` trong `RevitBackend.Nc3.cs` | `SafetyBypassTests.Static_WritePathOrder_AndWhoBuildsTheGate` | — |
| M13 | lệnh mới gọi thẳng `context.Backend.RunWrite` (bỏ cổng) | 4 test: `Gd4AttackTests.Gate_IsAskedWhileNoTransactionIsOpen_…`, `SafetyBypassTests.EveryWriteTool_AsksTheGateExactlyOnce_…`, `…GateThatAlwaysRefuses_…`, `StaticRulesTests.RevitTransactions_RunOnlyFromBackendRunWrite_…` | — |
| M14 | lệnh mới `destructive: true` | `SafetyBypassTests.OnlyDeleteElements_IsDestructive_…`, `SchemaTests.ReadAndWriteFlags_AreCorrect`, `Gop.SafetyAndSkillsTests…` | — |
| M15 | tham số `skip_checks` | `SafetyBypassTests.NoToolSchema_HasAParameterThatCouldSkipTheQuestion`, `Gop.SafetyAndSkillsTests…` | — |
| M16 | `_doc.Delete(…)` trong `RevitWriter.Nc3.cs` | `SafetyBypassTests.OnlyDeleteElements_IsDestructive_AndNoOtherToolCanDelete` | — |
| M17 | hai nhóm có lệnh trùng tên | `ToolCatalog` ném lỗi: `McpRebuildWithSkillsTests`, `Gop.SafetyAndSkillsTests` (nhiều test) | — |
| M18 | đăng ký một nhóm hai lần | như M17 | — |
| M19 | hai nhóm trùng tên nhóm | `Nc0ChoCamTests.ToolNamesAndDisplayNames_ComeFromTheRegisteredGroups` | thêm `Nc0KiemLaiTests.EachUpgradeGroup_…` |
| M20 | lệnh không phải cầu thang khai `scope: WriteScope.StairsEdit` | **không bắt** | `Nc0KiemLaiTests.StairsEditScope_IsUsedOnlyByTheStairsGroup` |
| M21 | lệnh sửa phần tử đã có không truyền `elementIds` (bỏ kiểm workshared) | **không bắt** | `Nc0KiemLaiTests.EveryWriteTool_DeclaresAtLeastTheElementsItChanges_…` |
| M22 | dòng đăng ký đặt trước `CoreTools.Group` | `ToolListSnapshotTests.ToolsList_IsTheSameAsBeforeNc0_…`, `SchemaTests.Catalog_…`, `Nc0ChoCamTests.ToolNamesAndDisplayNames_…` | — |
| M23 | hàm mẫu schema bỏ `static` | lỗi biên dịch CS0708 (lớp mẫu là `static`) | — |
| M24 | lệnh sửa (khai `CountsExistingElements`) khai 0 phần tử cho cổng | **không bắt** (cổng không bao giờ hỏi) | `Nc0KiemLaiTests.EveryWriteTool_DeclaresAtLeastTheElementsItChanges_…` |
| M25 | (đối chứng: không cấy gì) | xanh | xanh (cả năm test mới qua trên hai nhóm thử) |
| M26 | `new Autodesk.Revit.DB.Transaction(` trong `RevitBackend.Nc9.cs` | `StaticRulesTests.TransactionTypes_AreNamedOnlyInRevitTransactions` | — |
| M27 | `#if DEBUG` trong `Groups/ViewTools.cs` | `StaticRulesTests.VersionDifferences_IfDirectives_OnlyInRevitCompat` | — |
| M28 | file nhóm tự khai `partial class ToolLimits { const int … = 500; }` rồi dùng trong schema | **không bắt** (chạy trên bộ test của N0) | `Nc0KiemLaiTests.LimitClassesAndBackendInterfaces_AreExtendedOnlyInTheirOwnFiles` |
| M29 | mẫu sửa 2 view, lệnh khai 1 phần tử | **không bắt** (chạy trên bộ test của N0) | `Nc0KiemLaiTests.EveryWriteTool_DeclaresAtLeastTheElementsItChanges_…` |

Kết luận: test tĩnh sau khi nới sang `X*.cs` vẫn chặt cho các luật cũ (M01–M04, M06–M18, M22, M26, M27). Sáu kẽ hở (M05,
M20, M21, M24, M28, M29) đã chặn bằng test, cấy lại đều đỏ.

## Quyết định tự chọn

- **Sửa ở test, không sửa `src/`:** các kẽ hở là kẽ hở của bộ test chung (lệnh mới viết sai vẫn xanh), không phải lỗi hành vi;
  chặn bằng test là cách rẻ, đổi lại được, không đổi gì khách thấy.
- **Test mới để ở file riêng `Tools/Nc0/Nc0KiemLaiTests.cs`** thay vì sửa `StaticRulesTests.cs`, `SafetyBypassTests.cs`,
  `Gd4AttackTests.cs` (các file `cho-cam.md` cấm đợt sửa; N2 còn phải thêm một kiểm tra vào `StaticRulesTests.cs`), để không
  chồng với N2. Riêng `AdversarialToolTests.ToolCore_HasNoCustomerNumbersOutsideToolLimits` sửa tại chỗ (thêm vòng đọc nhiều
  dòng, giữ vòng cũ).
- **Luật "số khai ≥ số phần tử đổi"** đặt ngưỡng dưới, không bằng nhau, vì lệnh sửa đếm cả phần tử đi kèm có thể không đổi trong
  Revit giả (vd `delete_elements`, `move_elements` khai cả phần tử phụ thuộc).
- **Tên nhóm `nc<N>-…` và đúng chỗ giữ** thành luật có test (trước chỉ là ví dụ trong tài liệu): rẻ, giúp gộp song song an toàn.
- **Không sửa `CLAUDE.md`:** gạch đầu dòng N0 ở "Build và test" đúng với mã; các test mới đã ghi trong `cho-cam.md`.
- Không thêm số khách gặp, không thêm thư viện.

## Chưa kiểm được

- **Chưa chạy trên Revit thật.** Phần đọc Revit thật của 9 `kind` mới chỉ đối chiếu tên API trong `RevitAPI.xml` / DLL bốn đời
  và đọc mã; checklist `docs/checklist-nc0.md` bước 3 vẫn cần chủ dự án làm. Hành vi 16 lệnh cũ trên Revit thật: bước 2 của
  checklist đó.
- Lời dặn Claude mới chưa thử với Claude Code thật (máy cloud không chạy `claude -p`).
- `RunStairsScope` chỉ là chỗ giữ (N2 làm).
- Hai nhóm lệnh thử chỉ để thử chỗ cắm: phần Revit thật của chúng (đọc mái, đổi dốc, đổi tên view) chỉ được biên dịch, không đưa
  vào nhánh.
- Test MCP `RestartedServer_HasNewPortAndToken_OldTokenIsUseless` có từ trước N0 đỏ một lần trên net48 ở CI (lần 1 của run
  `48298489496`), đạt khi chạy lại. Chưa tìm được nguyên nhân chắc chắn (nghi trùng cổng với test chạy song song); không sửa
  ở bước này vì ngoài phạm vi N0. Gặp lại thì giao một bước riêng làm test này vững hơn.

## Ghi chú cho N1, N2, N3

- Đọc lại `docs/nang-cap/cho-cam.md` bản trên nhánh này (đã bổ sung). Xuất phát từ commit cuối của `rvt/nc0-test`.
- Năm test mới ở `Nc0KiemLaiTests` tự áp cho nhóm của đợt:
  - lệnh ghi khai cho cổng số phần tử ≥ số phần tử thật sự đổi (thêm, xoá, sửa, kể cả phần tử đi kèm); lệnh chỉ sửa / xoá phần tử
    đã có phải truyền `elementIds`. Phần giả của đợt phải phản ánh thay đổi vào phần tử (trường có trong `Fingerprint()`, vd
    `Extra`), nếu không mẫu "không đổi gì" thì test đỏ;
  - tên nhóm `nc<N>-…`, không trùng, dòng đăng ký dưới đúng `// nc<N>:`, lớp nhóm trong namespace `AIchatREVIT.Tools.Core`;
  - `partial class ToolLimits` / `ToolDefaults` chỉ ở `ToolLimits*.cs`; `partial interface IRevitBackend` / `IRevitWriter` chỉ ở
    `Backend*.cs`;
  - `WriteScope.StairsEdit` chỉ ở `Groups/Stairs*.cs` (N2);
  - số trong `new XxxSchema(…)` được kiểm cả khi xuống dòng.
- Phần đọc giả gọi `Touch("Tên")` đầu tiên; phần ghi giả gọi `WriteOp()` đầu tiên. Không thêm / sửa loại (`Types`) trong thao
  tác ghi giả (không được chụp khi hoàn tác).
- Khai `Group` bằng hàm dựng (method group), không dựng `ToolSpec` ngay trong khởi tạo tĩnh của lớp nhóm: `ToolNames` tính từ
  `ToolGroups` khi nạp lớp, dựng `ToolSpec` sớm sẽ đọc `ToolNames.DisplayNames` lúc nó chưa có.
- N2: `slope` của Revit là tỉ số (kế hoạch mục N2); `Quantity` không có loại dốc, đổi độ ↔ tỉ số bằng `Math.Tan` / `Math.Atan`
  trong `Tools.Core` sau khi đổi độ qua `context.Units` (cách nhóm thử đã làm), không sửa `Units.cs`.

## Thời gian

Khoảng 2,5 giờ làm thật (chưa tính lúc dừng vì hết hạn mức). Tốn nhất: hai lượt cấy 29 kiểu lỗi (mỗi lượt build và chạy
lại test, khoảng 45 phút), dựng lại `tools/list` từ `f1a38ac`, build bốn đời và chờ CI hai lần. Không xem được số token chính
xác.
