# Bàn giao: đợt LV1, luồng L1 "Z và loại" (loại / vật liệu mới và bộ tham số Z cho lệnh dựng khối)

Nhánh `rvt/lv1-l1-z-loai`, tách từ `origin/rvt/lv1-0-nen-test` (`96c2406`), gộp `origin/rvt/quy-tac-lam-viec`. Soạn 11/12/2026.
**Chưa chạy trên Revit thật, chưa chạy Claude Code thật** (cloud cấm `claude -p`, không có Revit): mọi phần gọi Revit API (`Tools/Revit*.Lv1L1.cs`, `RevitWriter.cs`,
`RevitWriter.Nc2.cs`, `RevitTransactions.cs`) chỉ biên dịch được trên cả bốn đời; hành vi thật chờ chủ dự án thử theo phần L1 của `docs/checklist-lv1.md`.

## Đã làm

### 1. Lỗi nhẹ để lại từ bước test LV1-0
`McpClientConfigFile.Write`: ghi file cấu hình thứ hai (`…-ondemand.json`, chỉ cho công tắc thử nghiệm) thất bại thì trước đây ném lỗi, `McpHost.Start` báo
MCP không chạy cả khi công tắc TẮT. Nay lỗi ghi file thứ hai bị bắt, mảnh dở được dọn, `OnDemandPath = null` (backend đã tự rơi về "nạp hết" kèm một dòng báo),
file thứ nhất vẫn dùng; lỗi ghi file thứ nhất vẫn ném (file thiết yếu). Có hàm `internal` nhận hàm ghi file để test dựng lỗi (`Lv1L1McpConfigTests`, ba loại lỗi: IO,
quyền, bất kỳ). Hai điểm nhẹ còn lại của bản test LV1-0 (dòng báo bản Claude Code cũ chỉ hiện một lần mỗi phiên; ý lẫn "bảng cấy lỗi") là chủ ý / không phải lỗi: không sửa.

### 2. Lệnh mới (nhóm `lv1-l1-type`, `Groups/TypeMaterialTools.cs`)
- **`create_material`**: tên (tự thêm tiền tố `AIchatREVIT – `), `color_rgb` [r, g, b], `transparency_percent` 0–100, `surface_pattern`, `cut_pattern` (tên mẫu tô có sẵn trong dự án;
  sai tên thì lỗi kèm danh sách mẫu). Tên đã có thì lỗi (không ghi đè, không trùng). `Material.Create`, `Color`, `Transparency`, `*ForegroundPatternId`.
- **`create_type`**: `kind` wall / floor / roof / ceiling, `name` (cũng có tiền tố), `based_on` (mặc định: loại mặc định của dự án), và hoặc `layers` (vật liệu, bề dày mm, chức
  năng tuỳ chọn; ngoài vào trong) hoặc `preset` `wall_220` (tô 15 + gạch 190 + tô 15) / `wall_110` (tô 10 + gạch 90 + tô 10). Không khai chức năng: lớp dày nhất là kết cấu, lớp
  trước là finish1, lớp sau là finish2; khai thì khai đủ mọi lớp và có ít nhất một lớp kết cấu. Mẫu tường tự tạo hai vật liệu "AIchatREVIT – Vữa tô" và "AIchatREVIT – Gạch" nếu chưa
  có (có rồi thì dùng lại), cùng MỘT bước Ctrl+Z. Chỉ nhân bản tường cơ bản (tường kính / ghép báo lỗi). Revit: `ElementType.Duplicate`, `CompoundStructure.CreateSimpleCompoundStructure`,
  `SetNumberOfShellLayers` (lớp trước / sau lớp kết cấu nằm ngoài lõi), `HostObjAttributes.SetCompoundStructure`.
- Ba giá trị mới của `TypeKind` ở cuối enum (**`Ceiling`, `Railing`, `Material`**) và của `list_types.kind` (`ceiling`, `railing`, `material`); `list_types` trả thêm `layers` (vật liệu,
  bề dày mm, chức năng) cho tường / sàn / mái / trần, `color` và `transparency_percent` cho vật liệu. Loại mặc định cho trần và lan can lấy từ `ElementTypeGroup.CeilingType` /
  `StairsRailingType`.

### 3. Bộ tham số Z áp vào lệnh cũ (lệnh cũ chạy y như cũ; test cũ xanh, chỉ đổi những chỗ đã ghi ở mục "Test cũ đã sửa")
| Lệnh | Thêm |
| --- | --- |
| `create_walls` | `base_level` (≡ `level`, cho một trong hai), `top_offset_mm` (đỉnh = tầng đỉnh + lệch; không khai `top_level` thì lệch tính từ tầng kế trên), `height_mm` cao tự do, tường xuyên nhiều tầng (`top_level` cao hơn tầng kế), **tường cong** `segments[].arc_through`, `location_line` (center, core_center, finish_exterior, finish_interior, core_exterior, core_interior); đường bao kín có chọn mép được đảo thuận chiều kim đồng hồ để phía ngoài quay ra ngoài (`drawn_clockwise` trong kết quả); kết quả thêm `base_level`, `base_z_mm`, `top_z_mm`, `top_level`, `top_offset_mm` |
| `create_floor` | `base_level` (≡ `level`), `holes` (nhiều đường bao kín trong sàn, kiểm nằm hẳn trong, không chạm cạnh, không chồng nhau, không tự cắt), `slope` {from, to, angle_deg} (`Floor.Create` có mũi tên dốc), `offset_mm` mô tả là lệch cao hoàn thiện (âm = hạ cốt); kết quả `top_z_mm`, diện tích Revit tính đã trừ lỗ |
| `place_columns` | `base_level`, `top_offset_mm` (lệch đỉnh), kết quả `base_z_mm`, `top_z_mm` |
| `create_beams` | `base_level`, `segments[].start_offset_mm` / `end_offset_mm` (dầm dốc), kết quả `start_z_mm`, `end_z_mm` |
| `create_stairs` | `through_levels` (cầu thang nhiều tầng: `MultistoryStairs.Create` + `ConnectLevels`), `railings` (mặc định true: dựng bù nếu Revit chưa tự dựng, `Railing.Create`), `railing_type`, `cut_floor_above` (khoét chữ nhật theo hộp bao cầu thang trên sàn tầng đỉnh, `NewOpening`); số phần tử khai cho cổng = 1 + số tầng nối thêm |
| `create_openings` | sửa mô tả sai ("use place_openings" không có lệnh đó → `place_door_window`); giếng xuyên tầng đã có từ N1 |
| `get_model_info` | đủ ngữ cảnh một lần: view đang mở (id, tỷ lệ), loại mặc định (tường, sàn, mái, cầu thang, trần, lan can), số phần tử đang chọn, thông tin dự án (tên, số, địa chỉ, chủ đầu tư, trạng thái: chỉ trường có chữ, qua `OneLineText.Flatten`), có khung tên chưa, số cảnh báo; đếm thêm dầm, mái, trần, cầu thang, phòng |
| `list_elements`, `find_elements` | `z_min_mm`, `z_max_mm` (hộp bao Z), `base_offset_mm`, `top_offset_mm` (tường, cột) |

Đỉnh tường bám mái (`Wall.AddAttachment`, chỉ Revit 2026+) **chưa làm** (đợt 2 theo lời giao việc).

### 4. Cầu thang: việc sau scope (chưa thử Revit thật)
`StairsEditScope` commit xong mới làm được nối tầng, lan can bù và khoét sàn (cần Transaction thường). `RevitTransactions` thêm `BeginStairsGroup` (mở `TransactionGroup` bao ngoài scope, **chỉ
khi khách xin nối tầng hoặc khoét sàn**; kiểm lại `scope.IsPermitted` sau khi mở group, không được thì bỏ group), `AfterStairsScope` (xếp việc), `RunStairsFollowUp` (mỗi việc một
Transaction riêng, lỗi thì thành cảnh báo cho Claude, cầu thang giữ nguyên), `FinishStairsGroup` (`Assimilate`: cả lệnh một bước Ctrl+Z). Lệnh cầu thang thường (không nối tầng, không
khoét sàn) giữ cấu trúc cũ: chỉ scope; lan can bù (nếu Revit không tự dựng) là một Transaction riêng sau scope nên có thể cần Ctrl+Z hai lần: kết quả có `railings_added` kèm ghi chú.
**Cập nhật bước test LV1-L1 (`lv1-l1-test.md`, lỗi 2):** hai việc khách xin rõ (nối tầng, khoét sàn) mà lỗi khi đã có nhóm thì huỷ cả lệnh (không còn cầu thang); chỉ lan can bù vẫn là cảnh báo.
Chưa biết Revit thật có cho `StairsEditScope` chạy trong `TransactionGroup` hay không; nếu không, `BeginStairsGroup` bỏ group và nối tầng / khoét sàn thành bước hoàn tác riêng.

### 5. Trần chữ (ba trần của LV1-0 giữ nguyên, không nới)
| Số đo (50 → 52 lệnh, net10.0) | Trước (LV1-0) | Sau (L1) | Trần |
| --- | --- | --- | --- |
| Nạp hết (công tắc TẮT): tổng `tools/list` | 77 825 | **87 449** (+9 624) | 110 000 |
| Công tắc BẬT: tổng | 71 787 | **80 151** (+8 364) | 180 000 |
| Công tắc BẬT: phần nạp sẵn (9 lệnh lõi, chưa có `run_steps`) | 12 166 | **14 876** (+2 710) | 24 000 |
| Lời dặn server (bật) | 1 297 | 1 398 | 4 096 |
Phần L1 thêm khoảng 9 600 ký tự (ước 12 000). Hai lệnh mới và các tham số Z mới; phần nạp sẵn tăng 2 710 vì năm lệnh lõi (get_model_info, list_types, list_elements, create_walls, create_floor) dài hơn.
Còn dư ở chế độ nạp hết: 22 551 ký tự cho các luồng L2, L3, L4 và đợt sau.

## Thay đổi file dùng chung (để bước gộp gỡ nếu chồng)
- `ToolGroups.cs`: một chỗ giữ `// lv1-l1:` và dòng `TypeMaterialTools.Group,` ở cuối danh sách (ngay sau `// m5:`; chỗ giữ này chưa có trong nhánh gốc nên L1 tự đặt).
- `Backend.cs` (`TypeKind` +3 giá trị ở cuối; `TypeInfo.Layers` / `ColorHex` / `TransparencyPercent`; `WallRequest`, `FloorRequest`, `CreatedFloor`, `ElementSummary.Z` thêm trường),
  `Backend.Nc2.cs` (`BeamRequest`, `StairsRequest`, `CreatedStairs` thêm trường), `Backend.M1.cs` (`M1Element.Z`), `ToolContext.cs` (`KindName`), `ReadTools.cs` (`KindNames`, `get_model_info`, `list_types`),
  `DrawTools.cs` (thành `partial`; `create_walls`, `create_floor`, `ResolveExtent`), `PlaceTools.cs`, `Groups/BeamTools.cs`, `Groups/StairsTools.cs`, `ElementTools.cs`, `Groups/BulkTools.cs`, `OnDemandTools.cs`
  (`Instructions` thêm `create_type`, `create_material`), `Tools/RevitBackend.cs`, `RevitWriter.cs`, `RevitWriter.Nc2.cs`, `RevitTransactions.cs`, `RevitElementQuery.cs`, `RevitBackend.M1.cs`.
- Test: `FakeRevit.cs`, `FakeRevit.Nc2.cs`, `FakeRevit.M1.cs` (hành vi giả mới); **luồng L2 / L3 chắc chắn cũng thêm lệnh nên các con số đếm lệnh trong test của hai đợt trước sẽ đụng nhau**: L1 đã đưa vào
  `Tools/Lv1/LvCounts.cs` (`LvCounts.Tools / Writes / Reads` = số lệnh của mọi nhóm tên "lv<số>-…") và đổi các test đếm cho cộng số đó thay vì viết cứng, nên gộp ba luồng không phải sửa lại từng con số.

## Test cũ đã sửa (có lý do, không bỏ test nào)
| Test | Vì sao |
| --- | --- |
| `ToolListSnapshotTests` (3 test) | 16 lệnh cũ phải "giống từng ký tự": nay 5 lệnh trong số đó nâng cấp có chủ ý (`UpgradedByLv1`: get_model_info, list_elements, create_walls, create_floor, place_columns) nên đòi **tương thích ngược** (tham số cũ còn đủ, cùng kiểu, không tham số nào mới thành bắt buộc, cờ giữ nguyên); `list_types` thêm ba `kind` |
| `TypeKindTests`, `M0TypeKindTests` | `"ceiling"` nay là `kind` hợp lệ; ba giá trị mới nằm cuối `TypeKind` |
| `Nc0ChoCamTests`, `Nc0KiemLaiTests` | chỗ giữ trong `ToolGroups.cs` thêm kiểu `// lv<đợt>-<luồng>:` (sau `// m5:`), tên nhóm bắt đầu `lv1-l1-` |
| `StaticRulesTests.OneTransactionPlace…` | ngoài một `Transaction` còn đúng một `TransactionGroup` (`BeginStairsGroup`), mang tên bước Ctrl+Z của lệnh |
| `Nc2StaticTests` (3 test) | cấu trúc `RunStairsScope` thêm việc sau scope và nhóm giao dịch (thứ tự được kiểm: sau commit, trước `Assimilate`; mọi lỗi huỷ cả group); `CreateBeam` đặt riêng từng đầu |
| `Nc2StairsTests` | mặc định `railings` là true và dự án giả có loại lan can mặc định nên lan can được dựng bù (`railings_added`); cách cũ (không dựng) vẫn có bằng `railings:false` (mẫu `WriteToolSamples.Nc2` dùng cách này vì lan can bù không phải phần tử "tạo ra" của lệnh) |
| `MGopATests`, `MGopBTests`, `MtTests`, `NcTongTests`, `NcGop4Tests`, `Dot2Tests`, `TtbTests`-docs | số lệnh cộng `LvCounts`; thứ tự "lượt B nằm cuối" tính trừ nhóm `lv…`; số lệnh trong `docs/tong-quan.md`, `CLAUDE.md`, `README.md` đổi 48 → 50 (12 đọc, 38 ghi / xuất) |

## Test và build
- Build add-in bốn đời (`-p:RevitVersion=2024` … `2027`): 0 lỗi, 0 cảnh báo. `-p:AllTestFrameworks=true` (biên dịch net48, net8.0, net10.0): 0 lỗi, 6 cảnh báo xUnit có từ trước (file test mới không thêm).
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0, cloud): **3 357 / 3 357** (nền LV1-0 là 3 267; thêm 90). Test mới: `Lv1L1Tests.cs` (vật liệu, loại, Z tường / sàn / cột / dầm / cầu thang,
  `get_model_info`, `list_types`, thuộc tính ngẫu nhiên của hình học: 400 cung và 2 000 điểm trong đa giác), `Lv1L1NghiemThuTests.cs` (nhà một tầng, nhà hai tầng, lỗi, ngưỡng 50, qua khung chat +
  Claude giả + MCP HTTP thật + cổng an toàn + nhật ký + hoàn tác), `Lv1L1McpConfigTests.cs`, `Lv1L1StaticTests.cs` (kiểm tĩnh phần Revit thật), cộng `LvCounts.cs` (hàm phụ).
- **CI** (lần chạy `48717143028` trên commit mã `bc084f7`; các commit sau chỉ sửa tài liệu nên CI bỏ qua):
  - lần 1: net8.0 và net10.0 đạt **3 357 / 3 357**; net48 hỏng đúng một test `Device.DeviceServiceTests.TwoRevitSessions_ShareOneStateFile` (Expected 40, Actual 39: đua trạng thái giữa hai phiên, thuộc phần quản lý
    thiết bị không đụng tới ở luồng này), nên chạy lại job hỏng (`rerun-failed-jobs`, một lượt);
  - lần 2 (attempt 2): **thành công**, `Total tests: 3357 / Passed: 3357` ở cả ba nền (net48, net8.0, net10.0); Node `# pass 146`, `# fail 0`; `RESULT: all checks passed.` (kiểm gói và thử cài); `UI snapshot exit=0 images=68`.
  - run `48715901905` (commit `47feba8`, lần đẩy đầu) hỏng ở hai test MCP HTTP chập chờn đã biết (`McpServerRecoveryTests.ClientThatNeverReadsTheReply_LosesItsConnectionAfterTheSendTimeout`, `McpServerHardeningTests.IdleConnections_AreCut_AndTheServerRecovers`,
    mỗi test ở một nền); không chạy lại vì đã đẩy commit mới ngay sau đó và lần chạy mới đạt như trên.

### Bảng cấy lỗi (12 lỗi cấy vào mã của luồng, chạy bộ lọc `Lv1L1`, phục hồi sau mỗi lỗi): **12 / 12 bị bắt**
Bỏ lệch đỉnh khỏi cao độ đỉnh (2 test đỏ); không truyền lỗ của sàn (3); không đổi góc dốc qua bộ đổi đơn vị (1); bỏ tiền tố tên (3); đổi chéo bề dày gạch của mẫu 220 và 110 (3); cầu thang nhiều tầng khai 1 phần tử thay vì
1 + số tầng (2); tường luôn lệch đỉnh 0 (3); bỏ kiểm cung gần thẳng (5); bỏ kiểm lỗ nằm trong đường bao (3); cột luôn lệch đỉnh 0 (2); dầm bỏ lệch riêng đầu đầu (1); ghi file cấu hình thứ hai lỗi thì ném lỗi như cũ (3).
Phần Revit thật không chạy được nên được kiểm tĩnh trên mã (`Lv1L1StaticTests`), không cấy lỗi.

## Con số chờ chủ dự án duyệt
| Số | Dùng ở | Khách thấy | Đề xuất / lý do |
| --- | --- | --- | --- |
| Tường 220 = tô 15 + gạch 190 + tô 15; tường 110 = tô 10 + gạch 90 + tô 10 | `ToolDefaults.Wall220*`, `Wall110*` | lớp của loại tường mẫu | như kế hoạch mục 7 |
| Tiền tố tên loại và vật liệu `AIchatREVIT – ` | `ToolDefaults.CreatedNamePrefix` | tên trong Revit ("AIchatREVIT – Tường 220") | như kế hoạch; chủ dự án duyệt lời văn |
| Vật liệu mẫu: "AIchatREVIT – Vữa tô" xám nhạt (225, 222, 214), "AIchatREVIT – Gạch" đỏ nâu (178, 98, 72); màu mặc định create_material xám (160, 160, 160), độ trong 0 | `ToolDefaults.Preset*`, `MaterialColor` | màu vật liệu trong 3D | số tớ chọn (kế hoạch không nói màu) |
| Tối đa 12 lớp mỗi loại; mỗi lớp 0,5 – 2 000 mm; tên dài tối đa 120 ký tự | `ToolLimits.MaxTypeLayers`, `MinLayerThicknessMm`, `MaxLayerThicknessMm`, `MaxCreatedNameLength` | thông báo lỗi khi vượt | chặn nhập nhầm đơn vị |
| Sàn: tối đa 20 lỗ; dốc tối đa 30° | `ToolLimits.MaxFloorHoles`, `MaxFloorSlopeDeg` | thông báo lỗi khi vượt | sàn dốc thật thường dưới 15° |
| Tường cong: ba điểm lệch dây cung dưới 5 mm thì từ chối ("gần thẳng") | `ToolLimits.MinArcSagittaMm` | thông báo lỗi | Revit không dựng cung gần thẳng |
| Cầu thang nhiều tầng: nối thêm tối đa 10 tầng | `ToolLimits.MaxStairsThroughLevels` | thông báo lỗi khi vượt | |
| Lan can dựng bù mặc định bật | `ToolDefaults.StairsAutoRailing` | cầu thang luôn có lan can nếu dự án có loại lan can | tắt bằng `railings:false` |
| `DefaultBaseOffsetMm = DefaultTopOffsetMm = 0` (của LV1-0) | `ToolLimits.Lv1.cs` | | 0 |
| Ngưỡng hỏi lại 50 cộng dồn | cổng an toàn | | **giữ nguyên** (lệnh mới đều qua `ToolContext.Write`; `create_type` đếm 1 + vật liệu mới; cầu thang nhiều tầng đếm 1 + số tầng nối thêm) |

## Quyết định tự chọn
1. **`level` giữ nguyên, thêm `base_level` làm tên cùng nghĩa** (cho một trong hai; khác nhau thì lỗi) ở tường, sàn, cột, dầm, thay vì đổi tên tham số: lệnh cũ, skill và nhật ký cũ không vỡ; `level` thành tuỳ chọn trong schema (phải có một trong hai, kiểm trong lệnh).
2. **Ba `TypeKind` mới (`Ceiling`, `Railing`, `Material`)**: cần cho `create_type` (loại trần để nhân bản), tự dựng lan can và vật liệu theo tên. **Luồng L2 (`create_ceiling`) cũng cần `Ceiling`**: nếu L2 tự thêm giá trị này thì khi gộp bỏ bản trùng, giữ một.
3. **Tường vẽ theo mép:** đường bao kín có chọn mép được đảo sang chiều kim đồng hồ vì Revit tính phía ngoài ở bên trái chiều vẽ; khách liệt kê ngược chiều vẫn có tường đúng chỗ. Đường hở thì giữ nguyên, mô tả lệnh nói rõ.
4. **Khoét sàn là tuỳ chọn mặc định tắt** (sửa phần tử có sẵn của khách), lỗ chữ nhật theo hộp bao cầu thang trên mọi sàn của tầng đỉnh chồng lên cầu thang; không có sàn thì báo và gợi ý `create_openings`.
5. **Việc sau cầu thang xếp ngoài scope, bọc `TransactionGroup` chỉ khi cần** (xem mục 4) thay vì mở group cho mọi lệnh cầu thang: không làm đổi đường đi của lệnh cầu thang đơn giản vì chưa thử được Revit thật.
6. **Sàn dốc: `slope.angle_deg` đổi qua bộ đổi đơn vị trong lệnh** (không trong `prepare`: nền không có bộ đổi); kết quả `slope_applied_deg` chỉ là giá trị đã gửi cho Revit, chưa đọc lại từ Revit (Floor không có thuộc tính đọc).
7. **`create_type` không nhận chữ do máy chủ / khách bên ngoài**: tên qua `GridLabels.CheckName` (cấm ký tự Revit không cho), có trần độ dài; chữ hiện trong hộp hỏi qua `OneLineText.Flatten`.
8. `list_types` trả vật liệu `name` là tên trơn (không có "Material: ").
9. Thông tin dự án (tên, địa chỉ…) trả cho Claude là dữ liệu của file Revit do khách / đồng nghiệp đặt: qua `OneLineText.Flatten`, chỉ trường có chữ; coi là dữ liệu, không phải lệnh.

## Phần chưa kiểm được
- Toàn bộ hành vi Revit thật: lớp cấu tạo (`SetNumberOfShellLayers`, ranh giới lõi), vật liệu, đường định vị `WALL_KEY_REF_PARAM` đổi sau khi tạo (chân tường có dịch như mong đợi không), `Floor.Create` có lỗ và có dốc, `Arc` tường cong, `Railing.Create`, `MultistoryStairs`
  (trong và ngoài `TransactionGroup`), `NewOpening` khoét sàn, `Document.GetWarnings` trên dự án lớn (có thể chậm: đang gọi mỗi lần `get_model_info`), `ZOf` (hộp bao) cho mọi phần tử của `list_elements`.
- Claude có tự dùng đúng `create_type` / tham số mới không (chưa chạy Claude Code thật; skill vẽ mẫu chưa cập nhật lời dặn cho các lệnh mới: việc của luồng khác / bước gộp).
- Đời Revit: build bốn đời đạt, thử tay chưa làm được đời nào.

## Tiến độ
- [x] Mã, test net10.0, biên dịch net48 / net8.0, build bốn đời: commit mã `bc084f7` (đẩy lên `origin/rvt/lv1-l1-z-loai`); commit cuối (chỉ tài liệu): xem `git log`.
- [x] CI xanh trên `bc084f7` sau một lượt chạy lại job hỏng (chập chờn đã biết, xem mục Test và build): run `48717143028` attempt 2.
- [x] Bảng cấy lỗi 12 / 12, bàn giao này, checklist phần L1 trong `docs/checklist-lv1.md`, README, CLAUDE.md, `docs/tong-quan.md`.
- [ ] Việc chỉ chủ dự án làm được: thử tay trên Revit thật (phần L1 của checklist), nhất là L1.2 (lớp cấu tạo), L1.3 (tường theo mép: chiều phía ngoài), L1.8, L1.9 (nối tầng, khoét sàn trong / ngoài `TransactionGroup`).
