# Bàn giao: đợt nâng cấp N3, view, sheet, bảng thống kê

Nhánh `rvt/nc3-view-sheet-schedule`, tách từ `a7769ae` (cuối test N0 `617d620` + bản quy tắc mới nhất). Agent làm bước này là
agent mới. Máy làm việc: Linux trên cloud, .NET SDK 10.0.405 theo `global.json`; không có Windows, không có Revit, không chạy
Claude Code thật.

Việc: làm đủ mục N3 của `docs/nang-cap/ke-hoach.md` theo `docs/nang-cap/cho-cam.md`: bốn lệnh `list_views`, `create_views`,
`create_sheets`, `create_schedule`; test; checklist `docs/checklist-nc3.md`.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Nhận việc, đọc kế hoạch, chỗ cắm, bàn giao N0; chạy lại test gốc | `a7769ae` | 1148/1148 (net10.0) |
| Mã N3, test, checklist, bàn giao | `d25a078` | 1196/1196 (net10.0); bốn đời Revit build 0 cảnh báo, 0 lỗi; `-p:AllTestFrameworks=true` biên dịch đủ ba nền, 0 cảnh báo; CI xanh |
| Mặt cắt tự kiểm hướng nhìn (Quyết định tự chọn 10) | `3d5c2df` (**commit mã cuối**) | 1196/1196; bốn đời 0 cảnh báo; CI xanh (lần chạy lại) |
| Ghi kết quả CI (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã |

Bị ngắt giữa chừng thì: `git log` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Đã kiểm thế nào" rồi làm tiếp từ mốc
chưa có dấu xong.

### CI

- Lần 1, run `48324912421` trên `d25a078`: **xanh**. Đọc log: build bốn đời Revit 0 cảnh báo, 0 lỗi; test net48, net8.0,
  net10.0 đều 1196/1196; thử mở cổng 127.0.0.1 ba nền exit 0; thử cài, cài đè, gỡ, cài lại: `RESULT: all checks passed.`;
  chụp ảnh giao diện exit 0, 32 ảnh.
- Lần 2, run `48326421684` trên `3d5c2df`: lượt đầu **bị huỷ** vì quá 40 phút của job: net8.0, net10.0 đã xong 1196/1196,
  bản net48 treo ở nhóm test Skill vẽ và `Gd4AttackTests` (có từ trước, không đụng mã N3; các test đó xanh ở lần 1 và ở
  lượt chạy lại). Chạy lại job một lần (`rerun-failed-jobs`, tính là một lượt sửa theo CI): **xanh**, build bốn đời 0 cảnh
  báo, ba nền 1196/1196, thử cổng exit 0, thử cài `RESULT: all checks passed.`, 32 ảnh giao diện.
- Dùng 1 trong 3 lượt sửa theo CI (lượt chạy lại). Bước test nên để ý: net48 có lúc treo ở test Skill vẽ (không thuộc N3).

## Đã làm

### Lệnh (`src/AIchatREVIT.Tools.Core/`)

- `Groups/ViewTools.cs`: nhóm `nc3-view`, hai lệnh.
  - `list_views` (đọc, "Xem danh sách view"): tham số `kind` (floor_plan, ceiling_plan, structural_plan, area_plan,
    elevation, section, detail, 3d, drafting, legend, sheet, schedule, other), `name_contains` (tên view hoặc số sheet,
    không phân biệt hoa thường), `limit` (mặc định `DefaultListViews`, tối đa `MaxListViews`), `offset`. Kết quả cắt theo
    `MaxResultChars`, còn view chưa liệt kê thì có `note` chỉ `offset` kế tiếp. Không kể view mẫu (template), view nội bộ của
    Revit, bảng sửa đổi trong khung tên, bảng keynote nội bộ.
  - `create_views` (ghi, "Tạo view"): `views` (1 … `MaxViews`), mỗi mục `kind` = `floor_plan` (`level` bắt buộc), `section`
    (`start`, `end` mm bắt buộc; `depth_mm`; `bottom_level`; `top_level` hoặc `height_mm`), `3d` (`level` tuỳ chọn: hộp cắt
    quanh tầng đó); `name`, `view_type` cho mọi loại. Khoá của loại khác bị từ chối (vd `start` cho `floor_plan`). Đếm phần tử
    = số view. Một Transaction `AIchatREVIT: create_views`.
- `Groups/SheetTools.cs`: nhóm `nc3-sheet`, `create_sheets` (ghi, "Tạo sheet"): `sheets` (1 … `MaxSheets`), mỗi mục
  `number`, `name`, `title_block` (tuỳ chọn), `view_ids` (0 … `MaxViewsPerSheet` id view). Đếm phần tử = số sheet + số khung
  view (viewport). `WriteIntent.ElementIds` = id các view đặt lên sheet (kiểm view workshared người khác giữ).
- `Groups/ScheduleTools.cs`: nhóm `nc3-schedule`, `create_schedule` (ghi, "Lập bảng thống kê"): `category` (walls, doors,
  windows, rooms, floors, ceilings, roofs, columns, structural_columns, beams, stairs, furniture, generic_models), `fields`
  (1 … `MaxScheduleFields` tên cột như Revit hiện trong Schedule Properties), `name`, `sort_by` (một trong `fields`: sắp và
  gom), `itemize` (mặc định true). Đếm phần tử = 1. Trả id, tên, các cột đã thêm (đúng chữ Revit), `element_count`, `rows`
  (khi itemize).
- `Backend.Nc3.cs`: `IRevitBackend.GetNc3Views()`; năm thao tác ghi của `IRevitWriter`; kiểu dữ liệu `Nc3ViewKind`,
  `Nc3ScheduleCategory`, `Nc3ViewInfo`, `Nc3SheetRef`, `Nc3Height`, yêu cầu / kết quả của từng thao tác; `Nc3Errors` (câu lỗi
  "cột không có" và "Revit không cho đặt view" dùng chung cho Revit thật và Revit giả); `Nc3SheetLayout.Arrange` (xếp khung
  view thành hàng, hàm thuần).
- `ToolLimits.Nc3.cs`: mọi con số của đợt (bảng dưới).
- `ToolGroups.cs`: ba dòng `ViewTools.Group`, `SheetTools.Group`, `ScheduleTools.Group` ngay dưới `// nc3:`.

### Phần Revit thật (`src/AIchatREVIT.Tools/`)

- `RevitBackend.Nc3.cs`: đọc mọi `View` (bỏ `IsTemplate`; `ViewType` ProjectBrowser, SystemBrowser, Internal, Undefined;
  `ViewSchedule` có `IsTitleblockRevisionSchedule` hoặc `IsInternalKeynoteSchedule`). Sheet chứa view lấy từ mọi `Viewport`
  (`ViewId`, `SheetId`) và `ScheduleSheetInstance` (`ScheduleId`, `OwnerViewId`, bỏ bảng sửa đổi của khung tên). Tầng =
  `View.GenLevel`; tỉ lệ = `View.Scale` (bỏ với sheet, bảng thống kê); view đang mở = `Document.ActiveView`.
- `RevitWriter.Nc3.cs`:
  - mặt bằng: `ViewPlan.Create(doc, viewFamilyTypeId, levelId)`;
  - mặt cắt: `ViewSection.CreateSection(doc, typeId, BoundingBoxXYZ)`. Hộp: gốc ở giữa đường cắt, `BasisX` dọc đường
    start → end, `BasisY` = trục Z, `BasisZ = BasisX × Z` (hướng về người xem); `Min = (-dài/2, cao độ đáy, -depth)`,
    `Max = (dài/2, cao độ đỉnh, 0)`. Revit nhìn theo `-BasisZ`, tức sang **trái** của đường start → end (mô tả lệnh và kết
    quả `looking_toward` nói rõ). Tài liệu `CreateSection` không nói rõ hộp nhìn theo +Z hay -Z (câu "left handed"), nên sau
    khi tạo đọc lại `View.ViewDirection` ("hướng về người xem"): ngược với `BasisX × Z` thì xoá view vừa tạo bằng
    `RevitWriter.Delete` (cùng Transaction, khách không thấy) và dựng lại với hộp lật (X ngược đường cắt, khối ở Z từ 0 tới
    depth: cùng khối không gian); vẫn ngược thì lỗi, rollback. Cao độ = `Level.ProjectElevation` + độ lệch. Kích thước trả về
    đọc lại từ `CropBox` và `VIEWER_BOUND_OFFSET_FAR`;
  - 3D: `View3D.CreateIsometric`; có `level` thì `SetSectionBox` + `IsSectionBoxActive = true`, mặt bằng của hộp = hộp bao
    các phần tử mô hình (tường, sàn, mái, cột, dầm, cầu thang, cửa, trần, mô hình chung, đồ đạc) nới `SectionMarginMm`;
  - sheet: `ViewSheet.Create(doc, titleBlockTypeId hoặc InvalidElementId)`, đặt `SheetNumber`, `Name`;
    `Viewport.CanAddViewToSheet` từng view (không được thì lỗi và rollback cả lệnh), `Viewport.Create`, rồi xếp: vùng xếp =
    hộp bao khung tên trên sheet (`get_BoundingBox(sheet)`) trừ lề `SheetMarginMm`, không có khung tên thì khổ mặc định
    `SheetWidthMm` × `SheetHeightMm`; kích thước khung view = `GetBoxOutline` (không kể nhãn tên view);
  - bảng thống kê: `ViewSchedule.IsValidCategoryForSchedule`, `CreateSchedule(doc, categoryId)`, so tên cột với
    `SchedulableField.GetName(doc)` (không phân biệt hoa thường; không có thì lỗi liệt kê tên thật, rollback),
    `ScheduleDefinition.AddField`, `AddSortGroupField(new ScheduleSortGroupField(field.FieldId))`, `IsItemized`; số phần tử
    = `FilteredElementCollector(doc, scheduleId).GetElementCount()`;
  - tên view / sheet Revit từ chối thì lỗi tiếng Anh có gợi ý (không để lỗi lạ).
- `RevitCompat.Nc3.cs`: `ViewportCenter`, `SetViewportCenter`, `ViewportSize` (gọi `GetBoxCenter`, `SetBoxCenter`,
  `GetBoxOutline`). **Khác biệt giữa các đời:** `Viewport.ViewportPositioning` có ở 2024–2026, không còn trong RevitAPI.xml
  2027; `ViewPosition` / `ViewAnchor` chỉ có từ 2026. N3 không dùng các thuộc tính đó nên hiện **không cần `#if`**; vị trí
  khung view chỉ đi qua ba hàm này, đời sau đổi thì sửa một chỗ. Test tĩnh `Nc3SafetyAndHttpTests.RevitSide_…` chặn dùng
  `ViewportPositioning` / `ViewPosition` / `ViewAnchor` ở mọi file phần Revit và chặn gọi thẳng `SetBoxCenter` /
  `GetBoxOutline` trong `RevitWriter.Nc3.cs`.
- Mọi tên API trên đã đối chiếu có trong `RevitAPI.xml` của gói Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0 (cùng chữ
  ký); `ViewSheet.SheetCollectionId` (2025+) không dùng.

### Test (`tests/AIchatREVIT.Tests/`)

- `Tools/FakeRevit.Nc3.cs`: view, sheet, bảng thống kê, khung view là phần tử kho chung (không hiện trong `list_elements`),
  thuộc tính ở `Extra` khoá `nc3.*`. Khung view: `HostId` = sheet, `TypeId` = view (xoá sheet hay view thì khung view mất
  theo). Hàm dựng mô hình cho test: `Nc3AddView`, `Nc3AddSheet`, `Nc3AddSchedule`, `Nc3PlaceOnSheet`, `Nc3SeedTemplateViews`
  (mặt bằng sàn, mặt bằng trần của hai tầng, bốn mặt đứng; view mở là mặt bằng Level 1). Cột bảng thống kê giả:
  `Nc3SchedulableFields`. `Extra["nc3.empty"]` giả view trống (Revit từ chối đặt), `Extra["nc3.paper"]` giả cỡ khung view.
  Revit giả **mặc định không có view nào** (không sửa hàm dựng chung của `FakeRevit`), test cần thì gọi `Nc3SeedTemplateViews`.
- `Tools/WriteToolSamples.Nc3.cs` (bộ mẫu ghi tự dựng view drafting nó đặt lên sheet), `Tools/SchemaSamples.Nc3.cs`.
- `Tools/Nc3/Nc3ViewToolsTests.cs` (20), `Nc3SheetScheduleTests.cs` (16), `Nc3SafetyAndHttpTests.cs` (11): đọc không đụng
  mô hình / cổng; lọc, trang, trần kết quả; một Transaction, Ctrl+Z bỏ cả lệnh; rollback khi Revit lỗi giữa chừng (`FailAtWrite`,
  view trống, cột không có); mm đổi qua bộ đổi đơn vị; tên trùng, khoá sai loại, số sheet trùng, view đã trên sheet, sheet /
  bảng thống kê / id lạ đặt lên sheet; khung tên (một, nhiều, không có); xếp khung view trong khổ, không chồng, báo tràn;
  ngưỡng 50 (7 sheet × 8 view → hỏi, từ chối thì không đổi gì; cộng dồn nhiều lần `create_views` trong một lượt); chữ tiếng
  Việt cổng nhận; view workshared người khác giữ; khoá lạ kiểu `confirmed` / `force` / `skip_confirmation` bị từ chối; không
  có tham số kiểu confirm / force / skip; tài liệu chỉ đọc, không có tài liệu; HTTP thật 127.0.0.1; phần N3 của `tools/list`
  dưới 12 000 ký tự; quy tắc tĩnh phần Revit.
- `NghiemThu/Nc3Tests.cs`: bốn kịch bản của kế hoạch nối tiếp trên một mô hình, qua khung chat → Claude giả → MCP HTTP →
  cổng an toàn thật → Revit giả: "tạo mặt bằng cho mọi tầng chưa có" (chỉ tạo Level 3), "cắt một mặt cắt dọc qua trục 2"
  (đọc lưới trục, cắt theo x = 6000, phủ ba tầng), "tạo sheet A101 đặt mặt bằng tầng 1", "lập bảng thống kê cửa gồm loại,
  rộng, cao, số lượng" (lần đầu Claude giả dùng tên tiếng Việt, lỗi liệt kê tên thật, lần hai đúng; 3 cửa); cuối cùng Ctrl+Z
  hai bước.
- Các test chung đã có tự chạy bốn lệnh mới (mẫu ghi, mẫu schema, cổng từ chối / hỏi đúng một lần, đếm đúng phần tử tạo ra,
  tài liệu chỉ đọc, đọc không chạm cổng, quy tắc tĩnh `StaticRulesTests`, số khách gặp chỉ ở `ToolLimits`).

### `list_views` cho đợt sau (N4, N6): hợp đồng giữ ổn định

Kết quả: `{"kind": "<kind hoặc all>", "total": n, "offset": n, "returned": n, "views": [...], "note"?: "..."}`. Mỗi view:

| Khoá | Có khi | Ý nghĩa |
| --- | --- | --- |
| `id` | luôn | Id phần tử view (số nguyên), dùng cho `create_sheets.view_ids` và lệnh đợt sau |
| `name` | luôn | Tên view như Project Browser (sheet: tên sheet) |
| `kind` | luôn | Một trong `ViewTools.KindNames`: floor_plan, ceiling_plan, structural_plan, area_plan, elevation, section, detail, 3d, drafting, legend, sheet, schedule, other |
| `number`, `views_on_sheet` | sheet | Số sheet; số view và bảng thống kê đang đặt trên sheet |
| `level` | view gắn tầng (mặt bằng) | Tên tầng (`GenLevel`) |
| `scale` | mọi loại trừ sheet, bảng thống kê | Mẫu số tỉ lệ (100 = 1:100) |
| `on_sheets` | view đang nằm trên sheet | Mảng `{id, number, name}` của sheet |
| `active` | view đang mở | `true` (không có khoá = không mở) |

Sắp xếp: theo thứ tự `kind` ở bảng trên, rồi số sheet, rồi tên (không phân biệt hoa thường), rồi id. Mặt bằng sàn và mặt bằng
trần có thể cùng tên ("Level 1"): đợt sau chọn view theo tên thì lọc thêm `kind`. Dùng trong mã: `ViewTools.ViewJson`,
`ViewTools.KindName`, `ViewTools.ParseKind`, `IRevitBackend.GetNc3Views()` (đọc thẳng, không qua JSON). Đổi tên khoá là
đổi hợp đồng: báo luồng chính trước.

## Đã kiểm thế nào

```
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024   # rồi 2025, 2026, 2027: 0 cảnh báo, 0 lỗi
dotnet test tests/AIchatREVIT.Tests -c Release                       # 1196/1196 (net10.0): 1148 cũ + 48 mới
dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true   # net48, net8.0, net10.0: 0 cảnh báo
```

- Không sửa, không tắt test cũ nào; 1148 test cũ vẫn xanh sau khi bốn lệnh vào danh mục.
- Độ dài `tools/list` đo 09/12/2026: cả danh mục 33 023 ký tự (trần 80 000), bốn lệnh N3 chiếm 7 831.
- Test net48, net8.0 chỉ chạy được trên CI Windows (mục CI).

## Con số chờ chủ dự án duyệt

Mọi số ở `src/AIchatREVIT.Tools.Core/ToolLimits.Nc3.cs`.

| Số | Giá trị | Ở đâu, khách thấy gì | Vì sao đề xuất |
| --- | --- | --- | --- |
| `MaxViews` | 20 | Số view tối đa một lần `create_views` | Cột "Đề xuất" mục 6 kế hoạch |
| `SectionDepthMm` | 5000 | Chiều sâu nhìn mặc định của mặt cắt | Cột "Đề xuất" |
| `SectionMarginMm` | 1000 | Mặt cắt không nói tầng: từ dưới tầng thấp nhất 1 m tới trên tầng cao nhất 1 m; lề mặt bằng của hộp cắt 3D | Cột "Đề xuất" (dùng chung cho hộp cắt 3D: Quyết định tự chọn 4) |
| `MaxSheets` | 20 | Số sheet tối đa một lần | Cột "Đề xuất" |
| `MaxViewsPerSheet` | 8 | Số view tối đa đặt lên một sheet một lần | Cột "Đề xuất" |
| `MaxScheduleFields` | 30 | Số cột tối đa của bảng thống kê | Cột "Đề xuất" |
| `DefaultListViews` | 100 | `list_views` không nói `limit` thì trả tối đa 100 view | **Số mới N3** (kế hoạch không ghi): dự án vừa có vài chục tới vài trăm view; như `list_elements` |
| `MaxListViews` | 200 | `limit` lớn nhất của `list_views` | **Số mới N3**: giữ kết quả dưới `MaxResultChars` |
| `MaxSectionDepthMm` | 100 000 | `depth_mm` lớn nhất (100 m) | **Số mới N3**: chặn số vô lý, đủ cho công trình lớn |
| `SheetMarginMm` | 20 | Lề trong khung tên khi xếp view | **Số mới N3**: lề vẽ thường gặp của khổ A |
| `SheetViewGapMm` | 10 | Khoảng hở giữa hai view trên sheet | **Số mới N3** |
| `SheetWidthMm` × `SheetHeightMm` | 841 × 594 | Khổ xếp view khi sheet không có khung tên | **Số mới N3**: khổ A1, như khung tên mặc định của template hệ mét |
| (dùng lại) `WallHeightMm` | 3000 | View 3D của tầng cao nhất (không có tầng trên): hộp cắt cao 3 m | Số đã duyệt ở giai đoạn 3, dùng lại thay cho một số mới |

Không phải hỏi (số kỹ thuật, khách không thấy): `Nc3Errors.MaxListChars` = 6000 (độ dài danh sách tên cột trong câu lỗi),
`ViewTools.ResultReserveChars` = 2000 (chỗ chừa cho phần đầu / cuối kết quả `list_views`), số trong test.

## Quyết định tự chọn

1. **`create_sheets` nhận `view_ids` (id) thay cho tên view** như bảng kế hoạch ghi ("`views` … tên view"): tên view không
   duy nhất (mặt bằng sàn và mặt bằng trần cùng tên "Level 1"). Claude lấy id từ `list_views` hoặc `create_views`. Đổi lại
   được: thêm khoá tên sau.
2. **Tên view chỉ cấm trùng trong cùng loại** (mặt bằng với mặt bằng, mặt cắt với mặt cắt…), như Revit cho phép. Revit từ
   chối tên thì lỗi có gợi ý, rollback.
3. **Khung tên không nói:** dự án có đúng một loại thì dùng loại đó; không có loại nào thì sheet không khung tên (kết quả
   `title_block` = null); nhiều loại thì báo lỗi liệt kê để Claude chọn (không đoán).
4. **View 3D theo tầng:** hộp cắt từ cao độ tầng đó tới tầng ngay trên; tầng cao nhất thì cao `WallHeightMm`; mặt bằng hộp =
   hộp bao phần tử mô hình nới `SectionMarginMm`; mô hình chưa có gì thì không bật hộp cắt và kết quả nói rõ.
5. **Mặt cắt:** nhìn sang trái của đường start → end (quy ước ghi trong mô tả lệnh, kết quả có `looking_toward`); lề
   `SectionMarginMm` chỉ dùng khi không nói tầng đáy / đỉnh.
6. **Bảng thống kê không đặt lên sheet** (kế hoạch không yêu cầu): `create_sheets` từ chối id bảng thống kê và gợi ý kéo thả.
   Chú giải (legend) được đặt lên nhiều sheet; view khác chỉ một sheet (như Revit).
7. **Mặt bằng cho tầng đã có mặt bằng:** vẫn tạo (người dùng có thể muốn mặt bằng thứ hai), kết quả ghi chú tên mặt bằng có
   sẵn để Claude nói lại.
8. **Xếp view lên sheet:** xếp hàng từ trái sang phải, từ trên xuống trong vùng khung tên trừ lề; view to hơn khổ vẫn đặt và
   kết quả báo `views_fit = false` kèm `note` (không tự đổi tỉ lệ view). Vùng khung tên là hộp bao cả khung tên, kể cả cột
   thông tin: với khung tên có cột thông tin bên phải, view có thể chạm cột đó (checklist bước 4 nhờ cậu xem).
9. **Số dòng bảng thống kê:** `element_count` = số phần tử bảng liệt kê (`FilteredElementCollector(doc, scheduleId)`);
   `rows` chỉ có khi mỗi phần tử một dòng.
10. **Mặt cắt tự kiểm hướng nhìn trên Revit thật** (rủi ro "mặt cắt hướng ngược" của kế hoạch): dựng, đọc lại
    `ViewDirection`, ngược thì xoá đúng view vừa tạo trong cùng Transaction và dựng lại với hộp lật. Đây là chỗ duy nhất
    ngoài `delete_elements` gọi `RevitWriter.Delete`, chỉ với id view lệnh vừa tạo; không đổi số phần tử khai cho cổng.
    Bỏ được khi chủ dự án xác nhận quy ước trên Revit thật.
11. **Revit giả mặc định không có view** (không sửa hàm dựng chung của `FakeRevit`); `create_levels` với
    `create_plan_views` trong Revit giả vẫn không tạo phần tử view (giữ nguyên hành vi giả của giai đoạn 3).

## Sửa ngoài file của đợt

Không có. Ngoài file riêng của đợt chỉ thêm ba dòng dưới `// nc3:` trong `src/AIchatREVIT.Tools.Core/ToolGroups.cs`.

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (máy cloud Linux, không có Revit): hướng nhìn mặt cắt, hộp cắt 3D, vị trí khung view trên
  sheet và vùng khung tên, tên cột bảng thống kê khi Revit dùng ngôn ngữ khác tiếng Anh, `CanAddViewToSheet` với view trống,
  tốc độ `list_views` trên dự án nhiều view. Checklist: `docs/checklist-nc3.md`.
- Revit giả chỉ mô phỏng: cỡ khung view trên giấy là số cố định theo loại view (không tính từ tỉ lệ và vùng crop), bảng
  thống kê giả có danh sách cột rút gọn.

## Ghi chú cho bước gộp G1 và test

- Chỗ chồng với N1, N2: chỉ `ToolGroups.cs` (ba dòng của N3 dưới `// nc3:`). `TypeKind.TitleBlock`, `FloorPlanView`,
  `SectionView`, `View3D` của N0 được dùng, không đổi.
- Bộ mẫu ghi `WriteToolSamples.Nc3` tự dựng view drafting "Nc3 Sample Detail" và dùng số sheet `N3-901`, tên view mẫu
  "Nc3 Sample Plan": tránh trùng với bộ mẫu của N1, N2 khi chạy chung một Revit giả.
- Bước gộp cập nhật `README.md`, `docs/tong-quan.md`, danh sách checklist trong `build.ps1` (thêm `checklist-nc3.md`), và
  kiểm tổng `tools/list` dưới 80 000 (N3 chiếm 7 831).
- Test N3 nên thử thêm trên Revit thật hoặc nhờ chủ dự án theo checklist; điểm đáng ngờ nhất: hướng nhìn mặt cắt và vùng
  xếp view khi khung tên có cột thông tin.

## Thời gian

Khoảng 1,5 giờ (gồm một lần ngắt phiên giữa chừng). Tốn nhiều nhất: đối chiếu tên API trong `RevitAPI.xml` bốn đời và viết
Revit giả kèm test. Không thấy số token chính xác.
