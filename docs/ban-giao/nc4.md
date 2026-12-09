# Bàn giao: đợt nâng cấp N4, kích thước và tag

Nhánh `rvt/nc4-kich-thuoc-tag`, tách từ `7a0b5e5` (cuối khép K1, nhánh `rvt/nc-khep-1`; gộp `origin/rvt/quy-tac-lam-viec`:
đã có sẵn, không có gì mới). Agent làm bước này là agent mới. Máy làm việc: Linux trên cloud, .NET SDK 10.0.405 theo
`global.json`; không có Windows, không có Revit, không chạy Claude Code thật.

Việc: làm đủ mục N4 của `docs/nang-cap/ke-hoach.md` theo `docs/nang-cap/cho-cam.md`: hai lệnh `create_dimensions`,
`tag_elements`; test; checklist `docs/checklist-nc4.md`. Agent N6 chạy song song trên nhánh khác (sửa `McpTools.cs`,
`ToolService.cs`); N4 không đụng hai file đó.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Nhận việc, đọc kế hoạch, chỗ cắm, bàn giao N3, K1; chạy lại test gốc | `7a0b5e5` | 1422/1422 (net10.0) |
| Mã N4, test, checklist, bàn giao | `510a4b5` (**commit mã cuối**) | 1457/1457 (net10.0); bốn đời Revit build 0 cảnh báo, 0 lỗi; `-p:AllTestFrameworks=true` biên dịch đủ ba nền, 0 cảnh báo |
| Ghi kết quả CI (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã |

Bị ngắt giữa chừng thì: `git log` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Đã kiểm thế nào" rồi làm tiếp từ mốc
chưa có dấu xong.

### CI

- Lần 1, run `48399627344` trên `510a4b5`: **xanh** (job "Build và test (Windows)" success). Đọc log: build bốn đời Revit 0
  cảnh báo, 0 lỗi; test net48, net8.0, net10.0 đều 1457/1457; thử mở cổng 127.0.0.1 ba nền exit 0; thử cài, cài đè, gỡ, cài
  lại: `RESULT: all checks passed.` (dòng `exit code 1` duy nhất là bước 5b "gỡ khi Revit đang chạy: bị từ chối", đúng ý);
  bước chụp ảnh giao diện chạy xong.
- Dùng 0 trong 3 lượt sửa theo CI.

## Đã làm

### Lệnh (`src/AIchatREVIT.Tools.Core/`)

- `Groups/AnnotationTools.cs`: nhóm `nc4-annotation`, hai lệnh ghi, không phá (`destructive` = false).
  - `create_dimensions` ("Ghi kích thước"): `view` (tên) hoặc `view_id` (không nêu thì view đang mở), `dimension_type`
    (tuỳ chọn; mặc định loại kích thước mặc định của dự án), `dimensions` (1 … `MaxDimensions`). Mỗi mục là một đường kích
    thước nối tiếp, có **đúng một** trong hai:
    - `grids`: tên các trục song song (2 … `MaxDimensionReferences`); `side` = `end` (mặc định, gần đầu cuối của trục) hoặc
      `start`; `offset_mm` (mặc định `GridDimensionOffsetMm`, đo từ đầu trục vào trong);
    - `wall_ids`: id các tường thẳng song song (2 … `MaxDimensionReferences`); `measure` = `centers` (mặc định, tim tường)
      hoặc `faces` (hai mặt của mỗi tường: ra bề dày và thông thủy);
    - `through` (điểm mm, tuỳ chọn): đường kích thước đi qua điểm này (thay `side` / `offset_mm`; với tường mặc định đi qua
      giữa đoạn chung của các tường).
    Lớp lệnh tự tính vị trí từng tham chiếu và các khoảng mong đợi từ hình học, rồi so với số Revit đo; khác (quá
    `PointToleranceMm`) là Revit lấy nhầm tham chiếu: lỗi, **cả lệnh rollback**, không để lại kích thước sai. Trả mỗi đường:
    `id`, `grids` hoặc `wall_ids` + `measure`, `segments_mm` (số Revit đo), `total_mm`, `revit_text` (chữ Revit ghi),
    `line` (đầu, cuối, mm); kèm `view`, `dimension_type`, `created`, cảnh báo, câu hoàn tác. Đếm phần tử = số đường kích thước.
  - `tag_elements` ("Gắn tag"): `view` / `view_id` như trên; **đúng một** trong `element_ids` (1 … `MaxTags`) hoặc
    `categories` (doors, windows, rooms, walls, columns (gồm cột kiến trúc và cột kết cấu), beams: mọi phần tử loại đó thấy
    trong view); `tag_type` (tuỳ chọn, phải hợp mọi nhóm được chọn; mặc định: tag mặc định của từng nhóm, không có thì tag
    đầu tiên đã nạp); `only_untagged` (mặc định true: bỏ phần tử đã có tag **trong view đó**); `leader` (mặc định
    `TagLeader`). Tag đặt ở tâm phần tử (điểm định vị, giữa đường định vị hoặc tâm hộp bao). Trả `tags` (`id`, `element_id`,
    `category`, `text` Revit hiện, `at` mm), `already_tagged`, `tag_types`, `leader`, `created`; danh sách cắt ở nửa
    `MaxResultChars` kèm `note` (mọi tag vẫn được tạo). Không còn gì để tag thì trả `created: 0` kèm `note`, không mở
    Transaction. Đếm phần tử = số tag tạo.
  - Chọn view (dùng chung): hợp đồng `list_views` của N3 (`IRevitBackend.GetNc3Views`, `ViewTools.KindName`), không sửa. Tên
    trùng giữa mặt bằng sàn và mặt bằng trần ("Level 1") thì lấy mặt bằng sàn; vẫn mơ hồ thì lỗi liệt kê id + loại, đòi
    `view_id`. Chỉ nhận view mặt bằng (sàn, trần, kết cấu, diện tích); 3D, mặt cắt, mặt đứng, sheet… bị từ chối kèm gợi ý.
  - Hộp xác nhận (tiếng Việt): "Ghi N đường kích thước ở view "X"." và "Gắn tag cho N phần tử ở view "X": a cửa đi, b phòng."
    `WriteIntent.ElementIds` để trống: lệnh chỉ tạo phần tử mới, không sửa phần tử có sẵn (như các lệnh vẽ).
- `Backend.Nc4.cs`: `IRevitBackend.Nc4ListGrids`, `Nc4DescribeWalls`, `Nc4TaggablesInView`, `Nc4TagTypes`;
  `IRevitWriter.Nc4CreateDimension`, `Nc4CreateTag`; kiểu dữ liệu `Nc4Grid`, `Nc4Wall` (tim, bề dày, `Problem`),
  `Nc4ReferenceKind`, `Nc4DimensionReference`, `Nc4DimensionRequest`, `Nc4CreatedDimension`, `Nc4TagTarget`, `Nc4Taggable`,
  `Nc4TagType`, `Nc4TagRequest`, `Nc4CreatedTag`.
- `ToolLimits.Nc4.cs`: mọi con số của đợt (bảng dưới).
- `ToolGroups.cs`: một dòng `AnnotationTools.Group,` ngay dưới `// nc4:`.

### Phần Revit thật (`src/AIchatREVIT.Tools/`)

- `RevitBackend.Nc4.cs` (chỉ đọc):
  - trục: `Grid.Curve`, `IsCurved`;
  - tường: tim và bề dày lấy từ **hai mặt bên phẳng** (`RevitCompat.Nc4WallSideFaces`: `HostObjectUtils.GetSideFaces`
    mặt ngoài, mặt trong, `GetGeometryObjectFromReference` → `PlanarFace`), không lấy từ đường định vị (đường định vị có thể
    là mặt hoàn thiện). Tường kính (`WallKind.Curtain`), tường xếp chồng (`Stacked`), tường không có đúng hai mặt phẳng song
    song (nhiều lớp bị nối, nghiêng, sửa biên dạng) thì ghi `Problem`: lệnh từ chối, gợi ý ghi tay;
  - phần tử trong view: `FilteredElementCollector(doc, viewId)` theo từng nhóm (cửa đi, cửa sổ, phòng có diện tích, tường,
    cột, cột kết cấu, dầm); phần tử đã có tag trong view: `IndependentTag.GetTaggedLocalElementIds()` và
    `RoomTag.TaggedLocalRoomId`;
  - loại tag: `ElementType` của từng nhóm tag, mặc định theo `Document.GetDefaultFamilyTypeId(new ElementId(nhóm tag))`.
- `RevitWriter.Nc4.cs`:
  - kích thước: `Document.Create.NewDimension(View, Line, ReferenceArray[, DimensionType])`; tham chiếu trục
    `new Reference(grid)`; mặt tường: tham chiếu của mặt bên có vị trí khớp; tim tường: đường hình học có tham chiếu
    (`Options { ComputeReferences, IncludeNonVisibleObjects, View }`) nằm đúng vị trí tim; không tìm thấy thì lỗi (gợi ý
    `measure=faces`), không thay bằng tham chiếu gần đúng. Cao độ đường kích thước = `view.GenLevel.ProjectElevation`. Đọc số
    đo từ `Dimension.Segments` (nhiều khoảng) hoặc `Dimension.Value` / `ValueString` (một khoảng) sau `Regenerate`;
  - tag phòng: `Document.Create.NewRoomTag(new LinkElementId(roomId), UV, viewId)`, đổi loại bằng `ChangeTypeId`,
    `HasLeader`; tag khác: `RevitCompat.Nc4CreateIndependentTag` (`new Reference(element)`); chữ trả về: `TagText`, vị trí:
    `TagHeadPosition`.
- `RevitCompat.Nc4.cs`: `Nc4CreateIndependentTag` (nơi duy nhất gọi `IndependentTag.Create`, bản `(Document, ElementId
  tagTypeId, ElementId viewId, Reference, bool addLeader, TagOrientation, XYZ)`, `TagOrientation.Horizontal`), `Nc4WallSideFaces`.
  **Khác biệt giữa các đời:** bản `(…, Reference, XYZ, double)` chỉ có trong RevitAPI.xml 2024 (không còn từ 2025; kế hoạch
  ghi "không còn ở 2027", thực ra mất từ 2025); bản có `TagOrientation` có ở cả bốn đời. Không cần `#if`.
- Mọi tên API trên đã đối chiếu có trong `RevitAPI.xml` của gói Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0 (cùng chữ
  ký). `LeaderStartCondition`, `TagByExample` (2027) không dùng.

### Test (`tests/AIchatREVIT.Tests/`)

- `Tools/FakeRevit.Nc4.cs`: kích thước và tag là phần tử kho chung (không hiện trong `list_elements`), liên kết ở `Extra`
  khoá `nc4.*` (không dùng `HostId`, để không đổi cách dời, chép, kiểm workshared của lệnh cũ). Phần tử thấy trong view: cùng
  tầng với view, không có cờ `nc4.hidden`. Tường giả: `Start` / `End` là tim, bề dày theo loại tường cùng tên; cờ
  `nc4.noFaces` (Revit không cho mặt bên), `nc4.measureOff` (Revit đo lệch 10 mm), `nc4.curved`. Hàm dựng: `Nc4AddGrid`,
  `Nc4AddTag`; đọc: `Nc4Tags`, `Nc4Dimensions`; `Nc4DefaultTags` giả loại tag mặc định. Không thêm loại tag mới vào hàm dựng
  chung (test cần tag tường, cột thì tự `AddType`).
- `Tools/WriteToolSamples.Nc4.cs` (bộ mẫu ghi tự dựng mặt bằng "Nc4 Sample Plan", trục N4-A, N4-B, một tường và một cửa),
  `Tools/SchemaSamples.Nc4.cs`.
- `Tools/Nc4/Nc4Model.cs` (mô hình mẫu: trục 1–5, A–E, tường bao + tường giữa, 3 cửa, 1 cửa sổ, 2 phòng ở tầng 1, 1 cửa ở tầng
  2, view của template), `Nc4DimensionTests.cs` (16), `Nc4TagTests.cs` (9), `Nc4SafetyAndHttpTests.cs` (8): trục 1–5 và A–E
  một bước hoàn tác, số đo mm, vị trí đường; `side`, `offset_mm`, `through`; view đang mở, tên trùng sàn / trần, `view_id`;
  tim tường, mặt tường; trục / tường không song song (kể cả lệch dưới / trên dung sai); tường cong, khác tầng, bị ẩn, không
  phải tường; tường kính, tường không có mặt; Revit đo khác → rollback cả lệnh, mô hình không đổi; hai tham chiếu trùng chỗ;
  trục không có; view 3D, mặt cắt, mặt đứng, view không có, không có view mở, hai view cùng tên; tham số sai / thiếu / thừa;
  loại kích thước; tag cửa + phòng, chữ Revit hiện, Ctrl+Z; `only_untagged` (tag ở view khác không tính), `leader`; nhóm
  không có phần tử; `element_ids` khác tầng / không có / không tag được; `tag_type` không hợp, nhóm chưa nạp tag, tag mặc
  định; cột gồm hai nhóm; ngưỡng 50 hỏi lại, từ chối thì không đổi gì, cộng dồn hai lần trong một lượt; quá `MaxTags`; kết
  quả lớn vẫn là JSON hợp lệ dưới trần; khoá lạ kiểu `confirmed` / `force` / `skip_confirmation` bị từ chối, không có tham
  số kiểu confirm / force / skip; chữ tiếng Việt cổng nhận, đếm đúng phần tử mới; không có tài liệu, tài liệu chỉ đọc; Revit
  lỗi giữa chừng → rollback mọi tag; HTTP thật 127.0.0.1; phần N4 của `tools/list` dưới 8 000 ký tự; quy tắc tĩnh
  (`IndependentTag.Create` chỉ ở `RevitCompat.Nc4.cs`, đúng bản `TagOrientation`; `NewDimension` / `NewRoomTag` chỉ ở
  `RevitWriter.Nc4.cs`; không `.Elevation`, không tự viết hệ số đổi đơn vị).
- `NghiemThu/Nc4Tests.cs` (2): qua khung chat → Claude giả → MCP HTTP → cổng an toàn thật → Revit giả, nối tiếp trên một mô
  hình dựng bằng lệnh thật (`create_grids`, `create_walls`, `place_door_window`, `create_rooms`): "ghi kích thước trục A–E và
  1–5 ở mặt bằng tầng 1" (đọc lưới trục, `list_views`, hai dãy 4500 × 4 và 6000 × 4, một Transaction, không hỏi), thêm kích
  thước tim ba tường, "tag mọi cửa và mọi phòng ở mặt bằng tầng 1" (3 cửa + 2 phòng, chữ tag phòng), hỏi lại không gắn trùng,
  Ctrl+Z bỏ lệnh tag mà kích thước còn. Kịch bản thứ hai: tường Revit đo khác → lỗi "rolled back", mô hình không đổi.
- Các test chung đã có tự chạy hai lệnh mới (mẫu ghi, mẫu schema, cổng từ chối / hỏi đúng một lần, đếm đúng phần tử tạo ra,
  tài liệu chỉ đọc, workshared, quy tắc tĩnh `StaticRulesTests`, số khách gặp chỉ ở `ToolLimits`, `tools/list` dưới trần).

### Độ dài `tools/list`

Hai lệnh N4: **4 459 ký tự** (định nghĩa JSON, đo 09/12/2026; test giữ dưới 8 000). Tổng định nghĩa mọi lệnh sau N4:
54 761 ký tự; qua MCP (cách đo của `NcGop1Tests`, sau lượt 1 là 51 916) ước khoảng 56 400 / 80 000. Bước gộp G2 đo lại cùng N5,
N6.

## Đã kiểm thế nào

Trên máy Linux (cloud), sau lần sửa cuối:

- `DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=<đời>` với 2024,
  2025, 2026, 2027: 0 cảnh báo, 0 lỗi mỗi đời.
- `dotnet test tests/AIchatREVIT.Tests -c Release`: **1457/1457** (net10.0; 1422 test cũ không đổi + 35 test N4).
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true`: biên dịch đủ net48, net8.0, net10.0, 0 cảnh báo.
- CI Windows: run `48399627344` trên `510a4b5`, xanh (mục "CI" ở trên).

## Con số chờ chủ dự án duyệt

Mọi số ở `src/AIchatREVIT.Tools.Core/ToolLimits.Nc4.cs`.

| # | Số | Tên trong mã | Khách thấy gì | Vì sao |
| --- | --- | --- | --- | --- |
| 18 (kế hoạch) | 50 | `ToolLimits.MaxDimensions` | Tối đa 50 đường kích thước mỗi lần | Đủ một mặt bằng |
| 19 (kế hoạch) | 800 mm | `ToolDefaults.GridDimensionOffsetMm` | Kích thước trục đặt cách đầu trục 800 mm, phía trong | Nằm ngoài nhà, trong phần trục dư 1 500 mm lệnh vẽ trục đang để |
| 20 (kế hoạch) | 500 | `ToolLimits.MaxTags` | Tối đa 500 tag mỗi lần (quá 50 vẫn hỏi) | Bằng trần đặt family |
| 21 (kế hoạch) | Không đường dẫn | `ToolDefaults.TagLeader` | Tag không có leader nếu không nói | Bản vẽ gọn |
| Mới | 50 | `ToolLimits.MaxDimensionReferences` | Một đường kích thước nối tối đa 50 trục / tường | Lưới trục công trình lớn vẫn dưới số này; giữ kết quả gọn |
| Mới | 0,1° | `ToolLimits.DimensionParallelToleranceDeg` | Trục / tường lệch nhau hơn 0,1° thì không ghi chung một dãy | Lệch hơn thì Revit đo khoảng xiên, số sai; trục vẽ tay thường lệch dưới mức này |

Số kỹ thuật khách không thấy: so số đo Revit với hình học trong `PointToleranceMm` (1 mm, có sẵn); danh sách tag trong kết quả
cắt ở nửa `MaxResultChars`; Revit giả đo lệch 10 mm (`FakeRevit.Nc4MeasureOffMm`, chỉ trong test).

## Quyết định tự chọn

1. **Chỉ view mặt bằng** (sàn, trần, kết cấu, diện tích). Kế hoạch ghi `create_dimensions` cho "mặt bằng / mặt cắt"; tớ chưa
   làm mặt cắt vì đặt đường kích thước trong mặt cắt (mặt phẳng view, hướng nhìn, tham chiếu theo phương đứng) không kiểm được
   khi không có Revit; mặt cắt bị từ chối kèm gợi ý ghi tay (tab Annotate). Rẻ, an toàn, mở thêm sau được.
2. **Tên tham số khác kế hoạch:** `grids` / `wall_ids` thay `grid_chain` / `between_walls` (ngắn, tự nói nghĩa, kiểu như
   `element_ids` của lệnh cũ); `categories` (mảng) thay `category` để gắn cửa và phòng trong một lần (đúng kịch bản nghiệm
   thu); `only_untagged` thay `skip_tagged` vì chữ `skip` bị cấm trong tên tham số (`cho-cam.md`, `SafetyBypassTests`).
3. **Kiểm số đo sau khi tạo:** lớp lệnh tính trước các khoảng từ hình học, so với số Revit đo; khác là rollback cả lệnh. Đây
   là cách thực hiện lời dặn "không lấy được tham chiếu thì báo lỗi rõ, không vẽ kích thước sai" ngay cả khi Revit trả một
   tham chiếu nhưng là tham chiếu khác (tường nối, nhiều lớp).
4. **Tim tường lấy từ hai mặt bên**, không từ đường định vị; tham chiếu tim là đường hình học không hiện của tường. Chỗ này
   chưa chắc Revit cho (xem "Chưa kiểm được"); không có thì lỗi gợi ý `measure=faces`.
5. **Trục / tường phải song song trong 0,1°** (số mới, chờ duyệt). Đường kích thước chạy suốt từ tham chiếu đầu tới tham chiếu
   cuối, vị trí: trục thì gần đầu trục (`side`, `offset_mm`), tường thì giữa đoạn chung; `through` cho Claude tự đặt.
6. **`columns` gồm cột kiến trúc và cột kết cấu** (Claude không phải phân biệt); tag dầm là `beams` (Structural Framing).
7. **Tag đặt ở tâm phần tử, chữ ngang**, không tự dời tránh chồng. Tag phòng dùng `NewRoomTag` (điểm UV), không dùng
   `IndependentTag`.
8. **`WriteIntent.ElementIds` để trống:** kích thước và tag là phần tử mới, không sửa phần tử được đo / gắn tag (Revit cũng
   không đòi mượn phần tử đó khi workshared), nên không kiểm người khác giữ.
9. **`tag_type` chỉ một loại cho mọi nhóm được chọn**; chọn nhiều nhóm mà một loại không hợp thì lỗi, gợi ý bỏ `tag_type`
   hoặc tách lệnh. Không có tag mặc định thì dùng tag đầu tiên đã nạp; nhóm chưa nạp tag thì lỗi chỉ cách nạp.
10. **Gọi lại khi mọi phần tử đã có tag:** trả `created: 0` kèm ghi chú, không mở Transaction (không tạo bước hoàn tác rỗng).

## Sửa ngoài file của đợt

Không có. Ngoài file của N4, chỉ thêm một dòng `AnnotationTools.Group,` dưới `// nc4:` trong `ToolGroups.cs`.

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (không có Windows / Revit trên máy làm việc). Mọi hành vi chỉ thử trên Revit giả; checklist
  `docs/checklist-nc4.md` cho chủ dự án.
- **Tham chiếu tim tường**: không chắc `get_Geometry` (kèm `IncludeNonVisibleObjects`) của tường có đường tim mang tham chiếu
  dùng được cho `NewDimension` ở mọi loại tường; nếu không có, lệnh báo lỗi gợi ý đo mặt tường (không vẽ sai). Checklist bước
  3 mục 2 ghi lại kết quả.
- Mặt bên của tường nhiều lớp / bị nối: `GetSideFaces` có thể trả mặt bị cắt nhỏ hay nghiêng; mã gom mặt đồng phẳng và đòi
  đúng hai mặt phẳng song song, không được thì từ chối. Chưa thử trên Revit thật.
- Chữ `TagText` của tag mới tạo (cần `Regenerate`, đã gọi) và vị trí `TagHeadPosition`; tag phòng `HasLeader` khi đổi loại.
- Trên CI chỉ build và chạy test với Revit giả; không có bước nào gọi Revit API thật.

## Ghi chú cho bước gộp G2 và test

- File của N4 không chồng với N5, N6, trừ dòng `// nc4:` trong `ToolGroups.cs`. N4 không sửa `McpTools.cs`, `ToolService.cs`.
- `tools/list`: N4 thêm 4 459 ký tự; G2 đo lại tổng qua MCP (`NcGop1Tests`) cùng N5, N6.
- Hai lệnh dùng hợp đồng `list_views` của N3 (`GetNc3Views`, `ViewTools.KindName`), không đổi. Revit giả mặc định không có
  view: test N4 gọi `Nc3SeedTemplateViews` (hoặc `Nc4Model.Build`).
- Bộ mẫu ghi N4 tự dựng mặt bằng, trục, tường, cửa riêng (tên "Nc4 Sample Plan", "N4-A", "N4-B"); không dựa vào phần tử của bộ
  khác.
- Bước test N4 nên xem: chữ lỗi khi Revit đo khác (`Verify` trong `AnnotationTools.cs`), chọn view theo tên, giới hạn kết quả
  tag lớn, và đối chiếu lại tên API Revit trong `RevitWriter.Nc4.cs`, `RevitBackend.Nc4.cs`.

## Thời gian

Khoảng 2,5 giờ (đọc kế hoạch, chỗ cắm và mã cũ khoảng 1 giờ; viết mã khoảng 45 phút; test và tài liệu khoảng 45 phút), chưa
kể chờ CI. Phần tốn nhất: đọc chỗ cắm và mã N3 để theo đúng khuôn. Không thấy số token chính xác.
