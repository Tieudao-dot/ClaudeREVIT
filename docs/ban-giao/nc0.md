# Bàn giao: đợt nâng cấp N0, chuẩn bị chỗ cắm

Nhánh `rvt/nc0-cho-cam`, tách từ `f1a38ac` (đầu nhánh chuỗi sau bước 15), đã gộp `origin/rvt/nang-cap-ke-hoach`
(`7354b41`, commit gộp `346ad3e`). Agent làm bước này là agent mới. Máy làm việc: Linux trên cloud, .NET SDK theo
`global.json`; không có Windows, không có Revit, không chạy Claude Code thật.

Việc: làm đúng mục 3.4, 3.5 và phần N0 của `docs/nang-cap/ke-hoach.md`; không đổi hành vi lệnh nào; viết
`docs/nang-cap/cho-cam.md` để agent N1, N2, N3 làm theo.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Nhận việc, gộp kế hoạch nâng cấp, chạy lại test gốc | `346ad3e` | 1112/1112 (net10.0); lưu ảnh chụp `tools/list` trước N0 |
| Mã N0, test mới, tài liệu | `be5b8d3` | 1143/1143 (net10.0); bốn đời Revit build 0 cảnh báo; `-p:AllTestFrameworks=true` biên dịch đủ ba nền, 0 cảnh báo |
| Sửa test ảnh chụp theo CI (net48) | `2a0db12` | CI xanh, run `48292046228`: ba nền 1143/1143 |
| Bàn giao (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã |

### CI

- Lần 1, run `48291128346` trên `be5b8d3`: **đỏ**, một test trên net48
  (`ToolListSnapshotTests.ToolsList_IsTheSameAsBeforeNc0_ExceptTheNewListTypesKinds`); net8.0, net10.0 1143/1143. Lý do:
  ảnh chụp lấy trên net10.0, mà net48 in số mũ lớn với nhiều chữ số hơn cho cùng giá trị (`4.611686018427388E+18` so với
  `4.6116860184273879E+18`, trần id của schema, có từ trước N0: `JsonValue.From(double)` dùng `"R"`). Sửa test: đọc lại số
  dạng mũ rồi in bằng nền đang chạy trước khi so; mọi ký tự khác vẫn so nguyên văn. Không đổi mã add-in.
- Lần 2, run `48292046228` trên `2a0db12` (**commit mã cuối**): **xanh**. Đọc log: build bốn đời Revit 0 cảnh báo, 0 lỗi;
  test net48 1143/1143, net8.0 1143/1143, net10.0 1143/1143; thử mở cổng 127.0.0.1 ba nền exit code 0; thử cài, cài đè,
  gỡ, cài lại: `RESULT: all checks passed.`; chụp ảnh giao diện exit=0, 32 ảnh.
- Một lượt sửa theo CI (giới hạn 3). Commit cuối của nhánh là commit bàn giao, chỉ sửa tài liệu (CI bỏ qua).

## Đã làm

### Mã (`src/`)

- **Nhóm lệnh** (`Tools.Core`):
  - `IToolGroup.cs` mới: `IToolGroup` (tên nhóm, danh sách `ToolEntry`), `ToolEntry` (tên lệnh, tên tiếng Việt, hàm dựng
    `ToolSpec`), `ToolGroup`.
  - `Groups/CoreTools.cs` mới: nhóm `core` gồm 16 lệnh có từ trước, đúng thứ tự và tên tiếng Việt cũ.
  - `ToolGroups.cs` mới: chỗ đăng ký duy nhất; nhóm `core` rồi 10 chỗ giữ `// nc1:` … `// nc10:`, mỗi chỗ một dòng chú
    thích, cách nhau một dòng trống.
  - `ToolNames.All` và `ToolNames.DisplayNames` tính từ `ToolGroups.All` (`DisplayNames` vẫn có `list_skills`,
    `read_skill`). Hằng tên 16 lệnh giữ nguyên.
  - `ToolCatalog.CreateAll()` = `Create(ToolGroups.All)`; `Create(groups)` báo lỗi nếu tên lệnh trùng, hàm dựng trả
    `null` hoặc lệnh mang tên khác tên đăng ký; tên tiếng Việt lấy từ `ToolEntry` (`ToolSpec.WithTitle`).
- **`partial`:** `ToolLimits`, `ToolDefaults` (`static partial`), `IRevitBackend`, `IRevitWriter` (`partial interface`),
  `RevitBackend`, `RevitWriter`, `RevitCompat` (`partial class`). Mỗi lớp có chú thích đầu nói cách chia file. `SafetyLimits`
  giữ nguyên (đợt nâng cấp không thêm ngưỡng an toàn).
- **`TypeKind` mới** (`Backend.cs`): `Beam`, `Roof`, `Stairs`, `TitleBlock`, `FloorPlanView`, `SectionView`, `View3D`,
  `Dimension`, `Tag`, thêm sau các giá trị cũ. `list_types` nhận `kind` mới `beam`, `roof`, `stairs`, `title_block`,
  `floor_plan_view`, `section_view`, `view_3d`, `dimension`, `tag` (`ReadTools.KindNames` là nguồn duy nhất cho enum schema
  và `ParseKind`); câu mô tả tham số `kind` giữ nguyên câu cũ và nối thêm một câu cho các giá trị mới.
  `ToolContext.KindName` có tên tiếng Anh cho từng loại mới (dùng trong lỗi).
- **Đọc Revit thật** (`RevitBackend.cs`): dầm = `FamilySymbol` loại `OST_StructuralFraming`; khung tên = `OST_TitleBlocks`;
  mái = `RoofType`; cầu thang = `Architecture.StairsType`; ba loại khung nhìn = `ViewFamilyType` theo `ViewFamily.FloorPlan`,
  `Section`, `ThreeDimensional`; kích thước = `DimensionType` có `StyleType == DimensionStyleType.Linear`; tag = loại phần
  tử của `OST_DoorTags`, `OST_WindowTags`, `OST_RoomTags`, `OST_WallTags`, `OST_ColumnTags`, `OST_StructuralColumnTags`,
  `OST_StructuralFramingTags` (`ElementMulticategoryFilter`). Loại mặc định của dự án: `ElementTypeGroup.RoofType`,
  `StairsType`, `ViewTypeFloorPlan`, `ViewTypeSection`, `ViewType3D`, `LinearDimensionType`; dầm, khung tên, tag không có
  mặc định. Mọi tên API đã đối chiếu có trong `RevitAPI.xml` (và tên `BuiltInCategory` trong DLL) của gói
  `Nice3point.Revit.Api.*` cả bốn đời; không cần `#if`.
- **`WriteIntent.Scope`** (`Safety.cs`, `Backend.cs`): enum `WriteScope { Normal, StairsEdit }`; tham số tuỳ chọn cuối của
  hàm dựng `WriteIntent`, mặc định `Normal`, giá trị lạ thì ném lỗi; thuộc tính chỉ đọc; bản sao gửi hộp xác nhận
  (`WithEarlierInTurn`) giữ nguyên scope. `IRevitBackend.RunWrite(toolName, scope, work)`; `ToolContext.Write` truyền
  `intent.Scope`. `RevitTransactions.Run` rẽ nhánh: `Normal` → Transaction như cũ (thân hàm cũ đổi tên `RunTransaction`,
  không sửa); `StairsEdit` → `RunStairsScope`, hiện ném `ToolErrors.StairsScopeNotSupported` ("chưa hỗ trợ cầu thang, không
  đổi gì"), không chạy việc ghi. N2 điền hàm này.
- **Lời dặn Claude** (`ClaudeWorkspace.cs`, `RevitRules`): bỏ danh sách lệnh viết cứng và câu "không tạo được view, sheet,
  kích thước, phòng, mái, cầu thang"; thay bằng: chỉ lệnh `mcp__aichatrevit__` đọc / đổi mô hình, tên và mô tả lệnh nói lệnh
  làm gì, không chạy mã / mở file / nạp family, lệnh nào không có thì nói thẳng và chỉ cách làm tay; không có lệnh nào thì
  báo kết nối Revit chưa sẵn sàng. Các nguyên tắc khác giữ nguyên. Đổi lời dặn chỉ có hiệu lực ở cuộc trò chuyện mới.
- Chú thích "13 lệnh / 16 lệnh" ở `ToolsModule.cs`, hai `.csproj`, `CompositeToolProvider.cs` thêm ý "từ N0 lệnh đăng ký
  theo nhóm ở `ToolGroups.cs`" (chỉ chú thích).

### Test (`tests/AIchatREVIT.Tests/`)

- `Tools/FakeRevit.cs` thành `partial`; `FakeElement` thêm `Extra` (thuộc tính riêng của đợt, có trong `Fingerprint()` khi
  khác rỗng, chép theo khi chụp / hoàn tác) và `InListElements`; `RunWrite` nhận scope, kiểm giá trị, ghi `CommittedScopes`.
- `Tools/FakeRevit.Kho.cs` mới: kho phần tử chung (`NewId`, `AddElement`, `ElementsOf`, `AddType`, `TypeOf`, `LevelOf`) và
  loại giả cho mọi `TypeKind` mới (id từ 90001).
- `Tools/WriteToolSamples.cs` mới (chuyển từ `SafetyPolicyTests.cs`): gom mọi hàm `[WriteToolSampleSet]` bằng reflection
  (bộ `Core` trước), báo lỗi nếu hai bộ cùng có mẫu một lệnh hoặc hàm sai dạng; lọc theo danh mục. Thuộc tính
  `CountsExistingElements` khai lệnh mà số phần tử khai cho cổng không phải số phần tử mới tạo (thay danh sách viết cứng
  trong `Gd4AttackTests`).
- `Tools/SchemaSamples.cs` mới: mẫu schema của 16 lệnh (chuyển từ `SchemaTests`), gom `[SchemaSampleSet]` cùng cách.
- `Tools/Data/tools-list-truoc-nc0.txt`: ảnh chụp `tools/list` trước N0 (16 dòng, mỗi dòng một lệnh đúng như gửi Claude).
- `Tools/Nc0/`:
  - `DemoMarkerTools.cs`, `FakeRevit.Nc0Demo.cs`: nhóm lệnh thử chỉ có trong test (không vào `src/`, không vào danh mục
    thật), viết đúng theo `cho-cam.md`.
  - `Nc0ChoCamTests.cs`: nhóm thử chỉ cần một dòng đăng ký là hiện trong `tools/list` qua HTTP thật với tên tiếng Việt,
    cờ đọc / ghi đúng, gọi được qua HTTP, một Transaction, Ctrl+Z; qua cổng an toàn (51 điểm thì hỏi, Không thì mô hình
    không đổi; lệnh đọc không chạm cổng); mẫu ghi và mẫu schema được gom; lệnh ghi thiếu mẫu làm phép so của
    `SafetyBypassTests` lệch đúng lệnh đó; mẫu nào cũng thuộc lệnh thật hoặc lệnh thử; số thuộc tính mẫu trong mã bằng số hàm
    reflection tìm được; danh mục từ chối tên trùng / tên sai; `ToolNames` tính từ nhóm; `ToolGroups.cs` có đủ 10 chỗ giữ
    đúng thứ tự, mỗi chỗ có dòng trống phía trước, giữa hai chỗ chỉ có dòng `Xxx.Group,`.
  - `ToolListSnapshotTests.cs`: `tools/list` giống ảnh chụp từng ký tự, trừ `list_types` (chỉ khác enum `kind` và câu mô tả
    `kind` nối thêm); enum = 6 giá trị cũ rồi 9 giá trị mới; tổng `tools/list` dưới `MaxToolListChars` = 80 000.
  - `TypeKindTests.cs`: mỗi `TypeKind` đúng một tên `kind`, tên lỗi riêng; `list_types` đọc từng loại mới (giả); `tag` nhiều
    nhóm và lọc tên; loại cũ không thấy loại mới; `FindType` dùng mặc định cho mái, cầu thang, khung nhìn, kích thước, báo
    lỗi đúng tên loại; `RevitBackend.GetTypes` có nhánh cho mọi loại (kiểm mã).
  - `WriteScopeTests.cs`: mặc định `Normal`, giá trị lạ bị từ chối, không đặt lại được; lệnh `StairsEdit` qua cổng, một bước
    hoàn tác, câu hỏi mang đúng scope và phần cộng dồn của lượt; lỗi giữa chừng thì rollback; mã Revit thật rẽ đúng nhánh và
    `RunStairsScope` chưa chạy việc ghi nào.

### Tài liệu

- `docs/nang-cap/cho-cam.md` mới (cách thêm một nhóm lệnh, ví dụ đủ file, ràng buộc của test chung).
- `docs/checklist-nc0.md` mới.
- `docs/nang-cap/ke-hoach.md` mục 2.2: ghi tên thật ba lệnh của bước 15.
- `CLAUDE.md`: một gạch đầu dòng cuối mục "Build và test".

### Tên thật ba lệnh của bước 15

Đọc trên `rvt/test-tong` tại `0b2deef` (`ToolNames.cs`): `list_elements`, `move_elements`, `copy_elements`, **đúng như kế
hoạch giả định**. Mục 2.2, 6, 8 của kế hoạch không phải sửa; mục 2.2 thêm một câu ghi điều này.

## Đã kiểm thế nào

- `dotnet test tests/AIchatREVIT.Tests -c Release`: 1143/1143 trên net10.0 (trước N0: 1112/1112; thêm 31 test, không bỏ,
  không tắt test nào).
- `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024`, `2025`, `2026`, `2027`: 0 cảnh báo, 0 lỗi.
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true`: biên dịch net48, net8.0, net10.0, 0 cảnh báo.
- `tools/list` của 16 lệnh cũ giống ảnh chụp trước N0 từng ký tự, trừ `kind` của `list_types` (test `ToolListSnapshotTests`).
- **Làm thử đúng `cho-cam.md` trong một bản sao tạm** (ngoài repo): chép nguyên các khối mã trong tài liệu thành
  `ToolLimits.Nc1.cs`, `Backend.Nc1.cs`, `Groups/TransformTools.cs`, `RevitWriter.Nc1.cs`, `FakeRevit.Nc1.cs`,
  `WriteToolSamples.Nc1.cs`, `SchemaSamples.Nc1.cs` và một dòng ở `ToolGroups.cs`: add-in Revit 2024 build 0 cảnh báo, toàn
  bộ test 1143/1143 (lệnh mới tự được các test chung chạy). Lần thử đầu, ba test chung bắt lỗi của chính ví dụ (tự đổi độ
  sang radian, object lồng không có mô tả, test "đếm đúng số phần tử tạo ra" không biết lệnh xoay chỉ sửa phần tử đã có):
  đã sửa ví dụ và thêm `CountsExistingElements` để lệnh sửa của đợt sau không phải sửa `Gd4AttackTests`.
- **Thử gộp git chỗ giữ** trong một repo tạm: ba nhánh thêm dòng dưới `// nc1`, `// nc2`, `// nc3` của `ToolGroups.cs`, gộp
  nối tiếp không xung đột.

### Kỳ vọng test cũ đã đổi (mọi chỗ)

| Test | Trước | Sau | Lý do |
| --- | --- | --- | --- |
| `SchemaTests.Catalog_HasExactlyThe16Tools_InOrder` → `Catalog_HasEveryRegisteredTool_InOrder_WithNameTitleSchemaAndSample` | đúng 16 lệnh | số lệnh = tổng lệnh các nhóm đã đăng ký; 16 lệnh cũ đứng đầu đúng thứ tự; tên không trùng; tên tiếng Việt và schema object cho mọi lệnh | đếm theo danh mục |
| `SchemaTests.ClaudeRules_ListExactlyTheRealTools` → `ClaudeRules_MentionOnlyRealTools_AndHaveNoHardCodedToolList` | lời dặn nhắc đủ mọi tên lệnh | lời dặn không còn danh sách lệnh cứng, có câu "lệnh nào không có thì nói thẳng", "you cannot run code"; tên lệnh nào được nhắc vẫn phải có thật | kế hoạch mục 3.4: bỏ danh sách lệnh cứng (không thuộc hai loại test được phép đổi, xem "Quyết định tự chọn") |
| `SchemaTests.ReadAndWriteFlags_AreCorrect` | cờ đọc / ghi theo danh sách cho mọi lệnh | như cũ cho 16 lệnh cũ; lệnh của đợt sau tự kiểm trong test riêng | danh mục mở |
| `SchemaTests.ValidSamples` | bảng viết trong file | gom từ `[SchemaSampleSet]` (cùng 16 mẫu) | gom theo thuộc tính |
| `Gop/McpRebuildWithSkillsTests` | 18 = 16 + 2 | số lệnh danh mục + 2 | đếm theo danh mục |
| `StaticRulesTests` (UnitUtils, đổi đơn vị) | đúng file `RevitUnitConverter.cs` | file `RevitUnitConverter*.cs` (vẫn phải có file gốc) | test tĩnh đổi tên file |
| `StaticRulesTests` (cao độ trong toạ độ) | `RevitWriter.cs` | mọi file `RevitWriter*.cs`, `RevitBackend*.cs` | test tĩnh đổi tên file (chặt hơn) |
| `StaticRulesTests` (đếm `context.Write(`) | đúng 11 | bằng số lệnh ghi của danh mục (và ≥ 11) | đếm theo danh mục |
| `StaticRulesTests` (hai chỗ đọc `RevitBackend.cs` / `RevitWriter.cs`) | `EndsWith("RevitBackend.cs")` | đúng đường dẫn file gốc | `.Single` không lẫn file `.Nc<N>.cs` |
| `SafetyBypassTests` (workshared) | đúng `RevitCompat.cs` | file `RevitCompat*.cs` (vẫn phải có file gốc) | test tĩnh đổi tên file |
| `AdversarialToolTests.ToolCore_HasNoCustomerNumbersOutsideToolLimits` | quét thư mục gốc `Tools.Core`, bỏ `ToolLimits.cs` | quét cả thư mục con (`Groups/`), bỏ mọi `ToolLimits*.cs` | test tĩnh đổi tên file (chặt hơn: có thư mục con) |
| `ToolBehaviorTests.DocumentProblems_StopEveryWriteTool` | danh sách viết cứng bốn lệnh bỏ qua khi không có tài liệu | bỏ qua lệnh có lỗi tham số trước khi chạm Revit, kiểm bốn lệnh cũ đúng như trước | danh mục mở |
| `Gd4AttackTests.EveryCreateTool_CountsExactlyTheElementsItCreates` | danh sách viết cứng bốn lệnh bỏ qua | lấy từ `[WriteToolSampleSet(CountsExistingElements = …)]`, bộ `Core` khai đúng bốn lệnh đó | danh mục mở |
| `ToolHarness` | không | nhận danh mục tuỳ chọn (cho nhóm lệnh thử) | hạ tầng test |

Test mới chặn kẽ hở do miễn trừ "file `X*.cs`": `StaticRulesTests.PartialClassFiles_DeclareOnlyTheirOwnClass` (file phụ chỉ
khai đúng lớp đó, partial, không có `RevitTransactions.X.cs`), `StaticRulesTests.VersionDifferences_IfDirectives_OnlyInRevitCompat`,
`AdversarialToolTests.ToolLimitFiles_DeclareOnlyNumberClasses`.

## Con số chờ chủ dự án duyệt

N0 không thêm số khách gặp. Số mới chỉ ở test (khách không thấy):

| Số | Ở đâu | Vì sao |
| --- | --- | --- |
| 80 000 ký tự | `ToolListSnapshotTests.MaxToolListChars` (số 45 ở mục 6 kế hoạch) | Trần độ dài `tools/list`; hiện khoảng 25 000 |
| 200 điểm | `DemoMarkerTools.MaxMarkers` | Trần của lệnh thử trong test |
| 90001 | `FakeRevit.Kho.cs` | Id đầu cho loại giả mới, tách khỏi id loại cũ |

## Quyết định tự chọn

- **Thứ tự `TypeKind`:** giá trị mới thêm sau `Family` (số cũ không đổi), tên `kind` dạng `snake_case` (`title_block`,
  `floor_plan_view`, `view_3d`) như các tham số khác.
- **Câu mô tả `kind` của `list_types`:** giữ nguyên câu cũ, nối thêm một câu cho giá trị mới, để mọi chữ cũ Claude thấy
  không đổi.
- **Tag:** gom tag cửa đi, cửa sổ, phòng, tường, cột (kiến trúc và kết cấu), dầm vào một `kind` (`tag`), mỗi dòng có tên
  nhóm (`category`) để phân biệt, đúng mục 3.5. Không có loại tag mặc định.
- **Dầm, khung tên:** không có loại mặc định (Revit không có `ElementTypeGroup` cho hai loại này); `FindType` không tên thì
  báo lỗi kèm danh sách, như cột.
- **`WriteScope` mặc định `Normal`** là tham số tuỳ chọn cuối của hàm dựng `WriteIntent`: mọi lệnh cũ không đổi một dòng.
  `RunStairsScope` ném "chưa hỗ trợ" thay vì chạy tạm bằng Transaction: không ai vô tình vẽ cầu thang bằng Transaction thường
  (Revit đòi `StairsEditScope`).
- **Test lời dặn Claude:** kỳ vọng cũ "lời dặn nhắc đủ mọi tên lệnh" đổi thành "không còn danh sách cứng", vì kế hoạch (mục
  3.4, 8) bỏ danh sách đó. Đây là kỳ vọng đổi ngoài hai loại được phép (đếm lệnh, tên file tĩnh); làm theo kế hoạch đã duyệt.
- **`ReadAndWriteFlags`, `DocumentProblems`, `EveryCreateTool_Counts…`:** đổi từ danh sách viết cứng sang dựa trên danh mục
  / khai báo cạnh mẫu, giữ nguyên kết quả cho 16 lệnh cũ (có assert), để đợt sau không phải sửa file test chung.
- **Mẫu schema** cũng gom bằng thuộc tính (`[SchemaSampleSet]`), không chỉ mẫu ghi: nếu không, đợt nào cũng phải sửa
  `SchemaTests.cs`.
- **Nhóm lệnh thử** đặt số và thao tác giả trong test (không sửa được `src/`), có ghi chú khác lệnh thật ở hai chỗ đó.
- **`FakeElement.Extra` vào `Fingerprint()` chỉ khi khác rỗng**, để dấu vân tay của mô hình cũ không đổi một ký tự.

## Chưa kiểm được

- **Chưa chạy trên Revit thật.** Phần đọc Revit thật của các `kind` mới (`RevitBackend.GetTypes` / `GetDefaultTypeId` cho
  dầm, mái, cầu thang, khung tên, ba loại khung nhìn, kích thước, tag) chỉ được biên dịch bốn đời và kiểm bằng đọc mã;
  chưa thử trên mô hình Revit nào. Checklist: `docs/checklist-nc0.md` bước 3.
- Hành vi 16 lệnh cũ trên Revit thật: N0 không đổi đường chạy (chỉ thêm tham số scope = `Normal` đi tới Transaction cũ),
  nhưng chưa chạy lại trên Revit: `docs/checklist-nc0.md` bước 2.
- Lời dặn Claude mới chưa thử với Claude Code thật (máy cloud không chạy `claude -p`).
- `RunStairsScope` chỉ là chỗ giữ; `StairsEditScope` do N2 làm và kiểm.

## Ghi chú cho test N0 và cho N1, N2, N3

- **Test N0** (`rvt/nc0-test`): so `tools/list` (đã có `ToolListSnapshotTests`; có thể tự chụp lại từ `f1a38ac` để chắc ảnh
  chụp đúng); thử thêm một nhóm lệnh thứ hai theo `cho-cam.md` trong bản clone tạm (cách tớ đã thử ở trên: chép nguyên các
  khối mã của mục 3 và 6). Nên rà thêm: mọi test dùng `WriteToolSamples.Create` chạy lần lượt mọi mẫu trên một mô hình,
  nên mẫu của đợt sau phải chạy được sau mẫu `Core`.
- **N1, N2, N3:** đọc `docs/nang-cap/cho-cam.md` trước. Chỉ tạo file mới; file chung duy nhất là một dòng mỗi nhóm dưới
  `// nc<N>:` của `ToolGroups.cs` (N2 thêm `RevitTransactions.cs` và một kiểm tra `StairsEditScope` trong `StaticRulesTests.cs`).
  Thêm phương thức vào `IRevitBackend` / `IRevitWriter` (`Backend.Nc<N>.cs`) thì phải cài ở cả lớp Revit thật và
  `FakeRevit.Nc<N>.cs`; đặt tên phương thức riêng để ba đợt song song không trùng.
- Tham số không được chứa chữ nghe như tắt việc hỏi (`skip`, `force`, `confirm`, `yes`…): N4 "bỏ qua phần tử đã có tag" đặt
  `only_untagged`.
- Lệnh sửa phần tử đã có (xoay, mirror tại chỗ, sửa mái…) khai tên lệnh ở `CountsExistingElements` của bộ mẫu.
- N2 cầu thang: `new WriteIntent(…, scope: WriteScope.StairsEdit)`; điền `RunStairsScope` (một `StairsEditScope` tên
  `ToolNames.TransactionName(toolName)`, rồi Transaction bên trong theo đúng quy tắc `IFailuresPreprocessor` như
  `RunTransaction`); test `WriteScopeTests.RealRevit_RoutesTheScope_…` tự bỏ phần "chưa hỗ trợ" khi hàm có chữ
  `StairsEditScope`. Chú ý test `OneTransactionPlace_NamedByToolNames` đòi đúng một `new Transaction(` trong file: N2 cần dùng
  lại cùng chỗ đó hoặc sửa test đó kèm lý do.
- Dữ liệu giả cho `list_types` mới đã có trong `FakeRevit.Kho.cs`; cần thêm thì gọi `revit.AddType(...)` trong test của đợt.

## Thời gian

Khoảng 1,5–2 giờ (ước lượng, không thấy số token chính xác). Tốn nhất: đọc kế hoạch và mã ba lớp lệnh, viết lại các test
dùng danh sách viết cứng, chạy bộ test và build bốn đời nhiều lượt.
