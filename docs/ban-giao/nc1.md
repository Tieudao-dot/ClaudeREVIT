# Bàn giao: đợt nâng cấp N1, xoay, lật đối xứng, lỗ mở, phòng kèm diện tích

Nhánh `rvt/nc1-xoay-phong-lo-mo`, tách từ `617d620` (cuối test N0), đã gộp `origin/rvt/quy-tac-lam-viec` (commit gộp
`c2b0b7c`). Agent làm bước này là agent mới. Máy làm việc: Linux trên cloud, .NET SDK 10.0.405 theo `global.json`; không có
Windows, không có Revit, không chạy Claude Code thật.

Việc: làm mục N1 của `docs/nang-cap/ke-hoach.md` theo `docs/nang-cap/cho-cam.md`: 5 lệnh MCP mới, chỉ thêm file của đợt và
ba dòng đăng ký nhóm dưới `// nc1:` trong `ToolGroups.cs`. Điểm chốt mục 7 theo đề xuất: mirror mặc định giữ bản gốc (Đ5);
tạo phòng ở vùng hở thì từ chối cả lệnh (Đ7).

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Nhận việc, chạy lại test gốc | `c2b0b7c` | 1148/1148 (net10.0) |
| Mã N1, test, checklist, bàn giao | `201a72a` | 1186/1186 (net10.0, thêm 38 test); bốn đời Revit build 0 cảnh báo, 0 lỗi; `-p:AllTestFrameworks=true` biên dịch đủ ba nền, 0 cảnh báo; CI xanh run `48323795770` |
| Ghi kết quả CI vào bàn giao (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã |

### CI

- Lần 1, run `48323795770` trên `201a72a` (**commit mã cuối**): **xanh** ngay lần đầu, không có lượt sửa theo CI (0/3).
  Đọc log job "Build và test (Windows)": build bốn đời Revit 0 cảnh báo, 0 lỗi; test net48 1186/1186, net8.0 1186/1186,
  net10.0 1186/1186; thử mở cổng 127.0.0.1 ba nền exit code 0; thử cài, cài đè, gỡ, cài lại: `RESULT: all checks
  passed.` (dòng "exit code 1" ở bước 5b là gỡ cài đặt bị từ chối khi Revit đang chạy, đúng kỳ vọng); chụp ảnh giao diện
  exit=0, 32 ảnh.
- Commit cuối của nhánh là commit ghi kết quả CI, chỉ sửa tài liệu (CI bỏ qua `docs/**`).

## Đã làm

### Lệnh mới (5)

| Lệnh | Tên tiếng Việt | Loại | Nhóm (file) |
| --- | --- | --- | --- |
| `rotate_elements` | Xoay phần tử | ghi | `nc1-transform` (`src/AIchatREVIT.Tools.Core/Groups/TransformTools.cs`) |
| `mirror_elements` | Lật đối xứng phần tử | ghi | `nc1-transform` |
| `create_rooms` | Tạo phòng | ghi | `nc1-room` (`Groups/RoomTools.cs`) |
| `list_rooms` | Liệt kê phòng | đọc | `nc1-room` |
| `create_openings` | Tạo lỗ mở | ghi | `nc1-opening` (`Groups/OpeningTools.cs`) |

- **`rotate_elements`**: `element_ids` (≤ 500), `angle_deg` (−360…360, dương = ngược chiều kim đồng hồ nhìn từ trên; 0 / 360
  bị từ chối vì không đổi gì), `center` `{x_mm, y_mm}` tuỳ chọn; không có thì xoay quanh tâm khung bao chung trên mặt bằng
  (`Nc1PlanBounds`), kết quả ghi `center_source`. Từ chối: id lặp, id không có, loại (type), tầng, phần tử bị ghim. Đếm và
  kiểm workshared cả phần tử phụ thuộc (cửa trên tường, `DescribeElements(withDependents: true)` như lệnh xoá). Trả vị trí
  mới (mm) từng phần tử, góc, tâm. Revit thật: `ElementTransformUtils.RotateElements` quanh trục đứng qua tâm.
- **`mirror_elements`**: `element_ids`, trục `axis` `{start, end}` (mm) **hoặc** `axis_grid` (tên trục lưới; trục cong bị từ
  chối; tên sai thì liệt kê tên có), `keep_original` (mặc định `true`, Đ5). Giữ bản gốc: đếm số bản sao (kể cả phụ thuộc),
  `ElementIds` rỗng, phần tử bị ghim vẫn chép được; không giữ: đếm phần tử bị lật, `ElementIds` = các phần tử đó, phần tử bị
  ghim bị từ chối. Kiểm trước khi ghi: phần tử chỉ thuộc một khung nhìn lẫn với phần tử mô hình, `CanMirrorElements`
  (`Nc1MirrorProblem`). Trả id bản sao và vị trí sau khi lật. Revit thật: `MirrorElements(doc, ids, Plane, mirrorCopies)`,
  lỗi `Autodesk.Revit.Exceptions.ArgumentException` đổi thành lỗi có lời giải thích.
- **`create_openings`**: `openings` (≤ 100), mỗi mục một `kind`: `shaft` (`base_level`, `top_level`, `boundary`), `floor`
  (`host_id` sàn / mái / trần, `boundary`), `wall` (`wall_id`, `offset_mm` từ đầu tường tới **tâm** lỗ, `width_mm`,
  `height_mm`, `sill_mm` mặc định 0). Khoá không dùng cho `kind` đó thì báo lỗi. Đường bao kiểm bằng `PlanGeometry`
  (tự cắt, diện tích tối thiểu); cạnh nhỏ nhất 50 mm; lỗ tường phải nằm trong chiều dài và chiều cao tường; tường cong,
  tường xếp chồng (stacked) bị từ chối. Đếm số lỗ; `ElementIds` = phần tử chủ bị cắt (không trùng). Trả id, diện tích
  đường bao m², chu vi, hoặc bề rộng / cao thực của lỗ tường. Revit thật: ba dạng `Document.Create.NewOpening`.
- **`create_rooms`**: `level`, `rooms` (≤ 200) mỗi mục `point`, `name`, `number` tuỳ chọn (không có thì Revit tự đánh số).
  Trước khi hỏi / ghi: số phòng trùng trong lệnh hoặc trùng phòng đã có, hai điểm trùng nhau, điểm nằm trong phòng đã có
  (`Nc1RoomAt`) → từ chối. Trong Transaction: `NewRoom(Level, UV)`; phòng nào diện tích 0 / không có vị trí (vùng hở) hoặc
  rơi vào vùng đã có phòng (hai điểm cùng một vùng) → ném lỗi, rollback **cả lệnh** (Đ7), báo `rooms[i].point`. Trả id, tên,
  số, diện tích m² (Revit tính), chu vi mm, tổng diện tích.
- **`list_rooms`**: đọc, `level` tuỳ chọn, `limit` / `offset` (dùng lại `DefaultListElements` / `MaxListElements` của
  `list_elements`). Giữ lệnh này vì `list_elements` (bước 15) không có nhóm phòng.

### Mã

- `src/AIchatREVIT.Tools.Core/ToolLimits.Nc1.cs`: mọi số của đợt (bảng dưới).
- `src/AIchatREVIT.Tools.Core/Backend.Nc1.cs`: thêm vào `IRevitBackend` (`Nc1ListRooms`, `Nc1RoomAt`, `Nc1PlanBounds`,
  `Nc1FindGrid`, `Nc1MirrorProblem`, `Nc1DescribeHost`) và `IRevitWriter` (`Nc1Rotate`, `Nc1Mirror`, `Nc1CreateOpening`,
  `Nc1CreateRoom`), kèm các lớp dữ liệu `Nc1*`.
- `src/AIchatREVIT.Tools.Core/Groups/TransformTools.cs`, `RoomTools.cs`, `OpeningTools.cs`: ba nhóm lệnh.
- `src/AIchatREVIT.Tools/RevitBackend.Nc1.cs`, `RevitWriter.Nc1.cs`: phần gọi Revit API. Mọi hàm Revit API dùng ở đây đã đối
  chiếu `RevitAPI.xml` của bốn gói Nice3point 2024.0.0 / 2025.0.2 / 2026.0.4 / 2027.0.0: có đủ ở cả bốn đời, không cần
  `RevitCompat.Nc1.cs`, không có `#if`.
- `src/AIchatREVIT.Tools.Core/ToolGroups.cs`: ba dòng `TransformTools.Group,` `RoomTools.Group,` `OpeningTools.Group,` dưới
  `// nc1:` (file chung duy nhất bị sửa).

### Test (`tests/AIchatREVIT.Tests/`)

- `Tools/FakeRevit.Nc1.cs`: Revit giả cho 5 lệnh. Phòng giả đo theo **tim tường** (đồ thị phẳng dựng từ tường cùng tầng,
  tách ở giao điểm và chữ T, tìm mặt kín nhỏ nhất chứa điểm). Cờ thử trong `FakeElement.Extra`: `nc1.curved`,
  `nc1.stacked`, `nc1.viewSpecific`, `nc1.cannotMirror`, `nc1.unplaced`. Sửa trong đợt: khung bao của phần tử đặt theo điểm
  (cột, cửa) chỉ lấy điểm đặt.
- `Tools/WriteToolSamples.Nc1.cs` (mẫu cho 4 lệnh ghi, `rotate_elements` khai ở `CountsExistingElements`),
  `Tools/SchemaSamples.Nc1.cs` (mẫu đủ khoá cho 5 lệnh; đúng mẫu ở mục 2 của `cho-cam.md`, không có trong danh sách file của
  kế hoạch mục 9 nhưng `cho-cam.md` đòi).
- `Tools/Nc1/Nc1TransformTests.cs` (14), `Nc1RoomTests.cs` (9), `Nc1OpeningTests.cs` (6), `Nc1CatalogTests.cs` (5: đăng
  ký và thứ tự, cờ đọc / ghi, tên tiếng Việt, trần lấy từ `ToolLimits`, thử lách giới hạn, cộng dồn trong một lượt, chạy
  qua HTTP thật trên 127.0.0.1).
- `NghiemThu/Nc1Tests.cs` (4 kịch bản của kế hoạch qua đủ đường khung chat → Claude giả → MCP HTTP → cổng an toàn thật →
  Revit giả): "xoay cột ở C3 góc 45 độ", "lật đối xứng 3 phòng tầng 1 qua trục 3, giữ bản gốc", "mở lỗ thang máy 2 × 2 m
  xuyên từ Level 1 tới Level 3", "tạo phòng cho mọi vùng kín ở Level 1 rồi báo diện tích" (lần đầu có một điểm hở: cả lệnh
  bị từ chối, gọi lại không có điểm đó thì đạt).

### Tài liệu

- `docs/checklist-nc1.md`: thử tay trên Revit thật.
- File này.

## Đã kiểm thế nào

- `dotnet test tests/AIchatREVIT.Tests -c Release`: **1186/1186** trên net10.0 (1148 test cũ không đổi kỳ vọng + 38 test
  mới). Các test chung của N0 tự nhận lệnh mới: schema và mô tả tiếng Anh, mẫu ghi chạy lần lượt trên một mô hình, mỗi lệnh
  ghi đúng một Transaction tên `AIchatREVIT: <lệnh>`, đếm phần tử tạo ra = số khai báo, lệnh sửa phần tử có kiểm workshared,
  lệnh đọc không chạm cổng, không có tham số kiểu confirm / force / skip, số trong schema lấy từ `ToolLimits`.
- `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024` / `2025` / `2026` / `2027`: 0 lỗi, 0 cảnh báo.
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true`: 0 lỗi, 0 cảnh báo (net48, net8.0, net10.0).
- `git diff --stat` so với `c2b0b7c`: ngoài file mới của đợt chỉ có `ToolGroups.cs` (+3 dòng).
- CI Windows: run `48323795770` trên `201a72a` xanh, ba nền 1186/1186 (chi tiết ở mục "Tiến độ").

## Con số chờ chủ dự án duyệt

Mọi số ở `src/AIchatREVIT.Tools.Core/ToolLimits.Nc1.cs`, dùng cột "Đề xuất" của mục 6 kế hoạch:

| # kế hoạch | Số | Tên trong mã | Khách sẽ thấy | Vì sao |
| --- | --- | --- | --- | --- |
| 1 | 500 | `ToolLimits.MaxTransformIds` | Một lần xoay / lật tối đa 500 phần tử; hơn thì Claude chia nhỏ | Bằng trần lệnh xoá |
| 2 | Tâm khung bao chung | `ToolDefaults.RotateAboutSelectionCenter` = true | Không nói tâm thì xoay quanh tâm cụm phần tử; kết quả ghi rõ tâm | Giống thao tác tay |
| 3 | 100 | `ToolLimits.MaxCutOpenings` | Tối đa 100 lỗ mở mỗi lần | Lỗ mở ít hơn cửa nhiều |
| 4 | 50 mm | `ToolLimits.MinOpeningSizeMm` | Lỗ có cạnh dưới 50 mm bị từ chối | Chặn nhập nhầm đơn vị |
| 5 | 200 | `ToolLimits.MaxRooms` | Tối đa 200 phòng mỗi lần | Một tầng nhà lớn |
| 44 | Giữ bản gốc | `ToolDefaults.MirrorKeepOriginal` = true | Lật không nói gì thì tạo bản đối xứng, giữ bản cũ | Giống ô "Copy" tích sẵn của Revit; Đ5 |

Dùng lại số có sẵn (không thêm số mới): góc ±360° (`ToolLimits.MaxRotationDeg`), `MinSegmentMm` cho trục lật ngắn nhất,
`MaxFloorPoints` / `MinFloorAreaMm2` cho đường bao lỗ, `DefaultListElements` / `MaxListElements` cho `list_rooms`, ngưỡng hỏi
lại 50 phần tử và cộng dồn trong lượt của giai đoạn 4.

Số kỹ thuật khách không thấy: điểm dò phòng cao 300 mm trên cao độ tầng (`RevitBackend.Nc1.cs`,
`Nc1RoomProbeHeightMm`): `GetRoomAtPoint` cần một điểm 3D nằm trong khối phòng; số trong test.

## Quyết định tự chọn

- **`offset_mm` của lỗ tường đo tới tâm lỗ** (không phải mép), giống cách `place_openings` đặt cửa; mô tả lệnh ghi rõ.
- **Giữ `list_rooms`**: `list_elements` của bước 15 không có nhóm phòng nên không trả diện tích phòng.
- **`list_rooms` dùng lại trần `list_elements`** (mặc định / tối đa số dòng) thay vì thêm số mới.
- **Lật giữ bản gốc cho phép phần tử bị ghim** (bản gốc không đổi; bản sao không ghim); lật tại chỗ thì từ chối phần tử bị
  ghim. Xoay luôn từ chối phần tử bị ghim (Revit cũng không xoay).
- **Kiểm trước cổng an toàn**: điểm đã nằm trong phòng, số phòng trùng, hai điểm trùng nhau → từ chối trước khi hỏi khách,
  để khách không phải bấm "Có" cho một lệnh chắc chắn thất bại. Vùng hở chỉ biết được sau `NewRoom` (Revit tự tính) nên kiểm
  trong Transaction và rollback cả lệnh.
- **Lỗ tường: chỉ tường thẳng, không xếp chồng** (kế hoạch đề xuất từ chối tường cong; tường stacked `NewOpening` không nhận).
- **Lỗ sàn nhận sàn, mái, trần** (`NewOpening(Element, CurveArray, bool)` nhận cả ba); phần tử khác thì gợi ý `kind=wall`
  hoặc `shaft`.
- **Tên hàm có tiền tố `Nc1`** trong `IRevitBackend` / `IRevitWriter` để không trùng N2, N3 chạy cùng lúc.
- **`GetRoomAtPoint(XYZ)`** dò theo phase cuối của dự án; `NewRoom(Level, UV)` tạo phòng ở phase mặc định của Revit. Dự án
  một phase (template mặc định) không khác; nhiều phase thì chưa kiểm (ghi ở "Chưa kiểm được").
- **Phòng giả đo theo tim tường** (Revit thật đo theo mặt trong tường mặc định): test chỉ kiểm cách lệnh chuyển số Revit
  đưa ra, không kiểm cách Revit đo; kết quả lệnh ghi "Areas and perimeters are as computed by Revit".

## Sửa ngoài file của đợt

- `src/AIchatREVIT.Tools.Core/ToolGroups.cs`: ba dòng đăng ký dưới `// nc1:` (được phép theo kế hoạch). Không sửa file chung
  nào khác.

## Chưa kiểm được

- **Chưa chạy trên Revit thật.** Phần gọi Revit API (`RevitBackend.Nc1.cs`, `RevitWriter.Nc1.cs`) chỉ biên dịch bốn đời
  và đọc mã. Checklist: `docs/checklist-nc1.md`. Chỗ cần xem nhất:
  - mirror tường có cửa: cửa có đi theo vách bản sao không; số bản sao Revit tạo có khớp số đã đếm (cửa phụ thuộc) không;
  - `NewRoom` ở vùng hở: Revit có tạo phòng diện tích 0 (bị bắt, rollback) hay ném lỗi (cũng rollback) — cả hai đều ra
    "mô hình không đổi", chỉ lời báo khác;
  - lỗ tường: điểm hai góc tính từ đường định vị tường cộng base offset; tường có base offset hoặc định vị không ở tim tường
    cần xem lỗ có đúng chỗ;
  - phòng ở dự án nhiều phase;
  - diện tích Claude báo so với ô Area trong Properties.
- Lời dặn Claude với 5 lệnh mới chưa thử với Claude Code thật (máy cloud không chạy `claude -p`).
- Tổng độ dài `tools/list` sau khi gộp N1, N2, N3: để bước gộp G1 đo (test `ToolListSnapshotTests` của N0 vẫn xanh).

## Ghi chú cho bước gộp G1 và test

- **Chỗ chồng duy nhất**: `ToolGroups.cs`, ba dòng dưới `// nc1:`.
- **Đọc phòng cho N4 (gắn tag phòng) và N5 (kiểm lỗi):**
  - Trong mã: `IRevitBackend.Nc1ListRooms()` trả mọi phòng (`Nc1RoomInfo`: `Id`, `Name`, `Number`, `LevelId`, `LevelName`,
    `Area` và `Perimeter` đơn vị nội bộ — 0 nếu không kín / chưa đặt, `Location` XY nội bộ hoặc null nếu chưa đặt,
    `Phase`, `IsPlaced`); `RoomTools.Status(info)` trả `"enclosed"` / `"not_enclosed"` / `"not_placed"`.
    `IRevitBackend.Nc1RoomAt(levelId, point)` trả phòng chứa điểm trên đúng tầng đó (null nếu không có). Cả hai chỉ đọc, gọi
    trên luồng chính (trong closure của lệnh).
  - Qua MCP: `list_rooms` trả `{ total, enclosed, not_enclosed, not_placed, offset, returned, rooms: [{ id, name, number,
    level, status, area_m2, perimeter_mm, location {x_mm, y_mm}, phase }], units, note? }`; sắp theo id; phân trang bằng
    `offset`. N5 tìm phòng không kín / chưa đặt bằng `status`.
  - Revit thật: `RevitBackend.Nc1Room(doc, room)` (tĩnh, internal) đổi một `Room` thành `Nc1RoomInfo`;
    `RevitBackend.Nc1FindRoomAt(doc, level, xy)` dò phòng. N4 có thể gọi thẳng hai hàm này từ file `.Nc4.cs` của mình.
  - Fake: phòng là `FakeElement` nhóm `FakeRevit.Nc1RoomCategory` (`"Rooms"`), `InListElements = false`; dựng sẵn bằng
    `revit.Nc1AddRoom(levelId, pointMm, name, number, placed)`.
- Lỗ mở giả có `InListElements = false` (không lẫn vào `list_elements`), `HostId` = phần tử chủ, nên xoá tường thì lỗ tường
  bị xoá theo, dời tường thì lỗ đi theo (test `Opening_MovesWithItsWall_AndIsDeletedWithIt`).
- Test N1 nên thử thêm: xoay / lật phần tử phụ thuộc chéo (cửa được chọn mà tường không), lỗ mở trên mái dốc, phòng ở
  tầng không có khung nhìn mặt bằng (Revit đòi tầng có plan view? `NewRoom(Level, UV)` không đòi theo tài liệu, cần thử).

## Thời gian

Khoảng 5 giờ, phần tốn nhất là Revit giả cho phòng (tìm vùng kín từ tường) và các test. Không thấy số token chính xác.
