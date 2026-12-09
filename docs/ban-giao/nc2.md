# Bàn giao: đợt nâng cấp N2, dầm, mái, cầu thang

Nhánh `rvt/nc2-dam-mai-cau-thang`, tách từ `09281b9` (cuối test N0 đã gộp `origin/rvt/quy-tac-lam-viec`). Lượt 1, chạy
song song với N1 và N3. Agent làm bước này là agent mới. Máy làm việc: Linux trên cloud, .NET SDK 10.0.405; không có
Windows, không có Revit, không chạy Claude Code thật.

Việc: làm đúng phần N2 của `docs/nang-cap/ke-hoach.md` theo cách cắm ở `docs/nang-cap/cho-cam.md`: ba lệnh ghi
`create_beams`, `create_roof`, `create_stairs`; điền `RevitTransactions.RunStairsScope` cho `WriteScope.StairsEdit`.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Nhận việc, chạy lại test gốc | `09281b9` | 1148/1148 (net10.0) |
| Mã N2, test, nghiệm thu | `51d617e` | 1181/1181 (net10.0); bốn đời Revit build 0 cảnh báo, 0 lỗi; `-p:AllTestFrameworks=true` biên dịch đủ ba nền, 0 cảnh báo |
| Bàn giao, checklist (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã; CI bỏ qua lần đẩy chỉ sửa `docs/**` |

### CI

- Lần 1, run `48323256360` trên `51d617e` (**commit mã cuối**): **xanh**. Đọc log: build bốn đời Revit 0 cảnh báo, 0 lỗi;
  test net48 1181/1181, net8.0 1181/1181, net10.0 1181/1181; thử mở cổng 127.0.0.1 ba nền exit code 0; thử cài, cài đè,
  gỡ, cài lại: `RESULT: all checks passed.`; chụp ảnh giao diện exit=0, 32 ảnh.
- Không cần lượt sửa theo CI (0/3). Commit cuối của nhánh là commit bàn giao, chỉ sửa tài liệu (CI bỏ qua).

## Đã làm

### Lệnh mới (`src/AIchatREVIT.Tools.Core/Groups/`)

- **`create_beams`** (`BeamTools.cs`, nhóm `nc2-beam`, "Vẽ dầm"): `level`, `beam_type` (tuỳ chọn), `segments` 1..`MaxBeams`
  `{start, end}` mm, `z_offset_mm`. Đoạn ngắn hơn `MinSegmentMm` bị từ chối. Dự án chưa có loại dầm nào thì báo cách nạp
  (Insert → Load Family → Structural → Framing). Cổng an toàn đếm số dầm. Trả id, đầu, cuối, chiều dài, Start / End Level
  Offset đọc lại từ Revit, cao độ tầng, loại dầm thực.
- **`create_roof`** (`RoofTools.cs`, nhóm `nc2-roof`, "Vẽ mái"): `level`, `roof_type`, `boundary` 3..`MaxFloorPoints`
  điểm, `slope_deg` (một độ dốc cho mọi cạnh) **hoặc** `edge_slopes_deg` (từng cạnh; 0 = cạnh không dốc), `overhang_mm`,
  `base_offset_mm`. Đường bao kiểm như sàn (tự cắt, trùng điểm, quá ít điểm), chữ lỗi ghi "roof". Độ → tỉ số dốc bằng
  `Math.Tan(Units.ToInternal(deg, Angle))` (đổi góc qua `IUnitConverter`, rồi phép toán tan). Không nói độ dốc thì mái
  bằng, kết quả ghi `flat: true` và `slope_source: "no slope given: flat roof"`. Đua mái làm bằng cách dời từng cạnh ra
  ngoài (xem "Quyết định tự chọn"); đua làm đường bao tự cắt (khe chữ U hẹp) thì từ chối, gợi ý đua nhỏ hơn. Đường bao
  gửi Revit luôn ngược chiều kim đồng hồ; `edge_slopes_deg` vẫn theo đúng cạnh khách nhập (`RoofTools.RequestEdge`). Trả
  từng cạnh (đầu, cuối, có dốc không, độ, tỉ số đọc lại), diện tích đường bao m², bề dày mái.
- **`create_stairs`** (`StairsTools.cs`, nhóm `nc2-stairs`, "Vẽ cầu thang"): **một** cầu thang thẳng một vế mỗi lần gọi.
  `base_level`, `top_level`, `start` mm, `direction_deg` **hoặc** `end` mm, `width_mm` (600..3000), `stairs_type`. Tầng
  trên không cao hơn tầng dưới thì từ chối trước khi tới cổng, gợi ý đổi chỗ. Số bậc do Revit tính theo loại thang
  (`DesiredRisersNumber`); hướng `direction_deg`: chiều dài vế = (số bậc − 1) × mặt bậc. Có `end`: vế đúng chỗ khách
  chọn, thiếu / thừa bậc thì báo lỗi kèm chiều dài cần, không để thang dở. `WriteIntent.Scope = StairsEdit`, cổng an toàn
  đếm 1 phần tử. Sau khi đóng bước hoàn tác đọc số lan can Revit tự tạo (`CountStairsRailings`); 0 thì nhắc cách thêm.
  Trả số bậc, chiều cao bậc, mặt bậc, bề rộng, chiều cao, đầu / cuối vế, chiều dài vế và nguồn của nó, số lan can.

Đăng ký: ba dòng dưới `// nc2:` trong `ToolGroups.cs`. MCP nay có 16 + 2 + 3 lệnh (cộng lệnh của N1, N3 sau gộp).

### Cầu thang và bước hoàn tác (`src/AIchatREVIT.Tools/RevitTransactions.cs`)

`RunStairsScope` (thay chỗ ném "chưa hỗ trợ" của N0):

1. Mở `new StairsEditScope(document, ToolNames.TransactionName(toolName))` (tên `AIchatREVIT: create_stairs`) khi chưa có
   Transaction nào mở (`ToolContext.Write` gọi tới đây sau cổng an toàn và kiểm workshared, trước mọi Transaction).
   `IsPermitted` sai (đang trong chế độ sửa khác) thì báo `ToolErrors.EditModeActive`.
2. Giữ phiên cầu thang trong biến `[ThreadStatic]` của chính lớp này; `RevitWriter.CreateStraightStairs` gọi
   `RevitTransactions.StartNewStairs` (gọi `scope.Start(base, top)`) rồi `RevitTransactions.EditStairs` (chạy phần sửa
   trong **một** Transaction bên trong, qua đúng hàm `RunTransaction` đang có). Ngoài file này không chỗ nào mở
   Transaction hay EditScope.
3. Xong việc: `scope.Commit(failures)` với `IFailuresPreprocessor` như mọi lệnh. `EditScope.Commit` trả `void` (không
   phải `TransactionStatus`), nên thành công được xác định bằng: bộ tiền xử lý lỗi không ghi lỗi nào **và** phần tử cầu
   thang còn hợp lệ trong tài liệu. Sai thì báo "Revit rejected the stairs…".
4. Lỗi ở bất kỳ bước nào: `scope.Cancel()` (huỷ cả scope, mọi Transaction bên trong mất), lỗi về cho Claude; `finally`
   xoá phiên.

Theo tài liệu XML của Revit API, mọi Transaction trong scope được gộp thành **một** bước hoàn tác mang tên scope. Lan can
Revit tự tạo (nếu loại thang có) nằm trong cùng bước đó. **Chưa kiểm trên Revit thật.**

### Phần Revit khác

- `RevitWriter.Nc2.cs`: `CreateBeam` (`NewFamilyInstance(Curve, FamilySymbol, Level, StructuralType.Beam)`, đặt
  `STRUCTURAL_BEAM_END0/END1_ELEVATION`), `CreateFootPrintRoof` (`NewFootPrintRoof`, ghép `ModelCurve` với cạnh theo toạ
  độ, `set_DefinesSlope` / `set_SlopeAngle`, `ROOF_LEVEL_OFFSET_PARAM`), `CreateStraightStairs` (`StairsRun.CreateStraightRun`
  căn giữa, `ActualRunWidth`, chỉnh lại một lần bằng `SetLocationPathForStraightRun` nếu Revit ra số bậc khác).
- `RevitBackend.Nc2.cs`: `CountStairsRailings` (đọc `Stairs.GetAssociatedRailings()`).
- Không cần `RevitCompat.Nc2.cs`: đối chiếu `RevitAPI.xml` của Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0, mọi tên
  dùng tới có đủ ở bốn đời, cùng chữ ký.

### Test

- `tests/AIchatREVIT.Tests/Tools/Nc2/`: `Nc2BeamTests` (5), `Nc2RoofTests` (9), `Nc2StairsTests` (8), `Nc2StaticTests`
  (5). Revit giả: `FakeRevit.Nc2.cs` (luật bậc thang theo loại, lan can tự tạo tuỳ chọn). Mẫu: `WriteToolSamples.Nc2.cs`,
  `SchemaSamples.Nc2.cs`.
- `tests/AIchatREVIT.Tests/NghiemThu/Nc2Tests.cs` (4): ba kịch bản của kế hoạch qua đường thật (khung chat → Claude giả →
  MCP HTTP → cổng an toàn → Revit giả) và một cầu thang lỗi giữa chừng.
- `StaticRulesTests.StairsEditScope_OnlyInRevitTransactions_OpenedOnceInRunStairsScope` (một kiểm tra mới).

## Đã kiểm thế nào

- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): **1181/1181** (1148 cũ + 33 mới), không bỏ, không tắt test
  nào, không đổi kỳ vọng của test cũ.
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true`: biên dịch net48, net8.0, net10.0, 0 cảnh
  báo.
- `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024|2025|2026|2027`: 0 cảnh báo, 0 lỗi mỗi đời.
- Nội dung test:
  - **Dầm:** một bước hoàn tác, Ctrl+Z trả mô hình như cũ; lỗi ở dầm thứ hai thì rollback hết; 51 dầm thì hỏi, từ chối
    thì không đổi gì; 201 dầm, dầm quá ngắn, loại không có bị từ chối kèm gợi ý; không nói loại thì dùng loại mặc định.
  - **Mái:** độ ↔ tỉ số (qua bộ đổi đơn vị giả có hệ số góc lạ, nên phép tính không tự nhân π/180); mái bằng khi không
    nói dốc hoặc dốc 0; đường bao theo chiều kim đồng hồ vẫn gán dốc đúng cạnh khách nhập; đua mái 600 cho chữ nhật
    10 × 8 m ra 11,2 × 9,2 m; khe chữ U rộng 1000: đua 600 bị từ chối, 400 được; đường bao tự cắt, dốc 80°, đua 3600 mm,
    vừa `slope_deg` vừa `edge_slopes_deg`, số độ dốc không khớp số cạnh bị từ chối; lỗi giữa chừng rollback.
  - **Cầu thang:** một bước hoàn tác `StairsEdit` tên `AIchatREVIT: create_stairs`, Ctrl+Z trả mô hình như cũ (kể cả lan
    can giả); 22 bậc cho 4000 mm với loại 190/250; loại khác ra số bậc khác; `end` thiếu bậc bị báo lỗi, không còn gì;
    tầng trên thấp hơn bị từ chối trước cổng; bề rộng ngoài 600..3000, thiếu / thừa hướng bị từ chối; lỗi giữa chừng
    không còn gì; sau 50 dầm trong cùng lượt, cầu thang bị hỏi (cộng dồn 51) và vẫn khai `StairsEdit`.
  - **Tĩnh:** chỉ `StairsTools` khai `StairsEdit`; `RunStairsScope` mở scope trước, huỷ khi lỗi, xoá phiên trong
    `finally`, không tự mở Transaction; `CreateStraightStairs` không sửa gì trước `StartNewStairs`; chỉ
    `RevitWriter.Nc2.cs` gọi `StartNewStairs` / `EditStairs`; `EditScope` chỉ có trong `RevitTransactions.cs`, đúng một
    chỗ `new StairsEditScope(`; vẫn đúng một `new Transaction(`, không có `TransactionGroup`.
  - **HTTP:** `tools/list` có ba lệnh mới đúng thứ tự, mô tả tiếng Anh, schema; gọi được qua MCP 127.0.0.1 có Bearer.
  - **Nghiệm thu:** "đặt dầm 300×600 nối các đầu cột trục A" (đọc trục, cột rồi vẽ 4 dầm 6000 mm, một Ctrl+Z); "lợp mái
    dốc 30° có đua 600 mm theo tường bao tầng 2" (đọc tường Level 2 rồi lợp, đường bao −600..10600); "đặt thang thẳng
    rộng 1200 từ Level 1 lên Level 2 tại (2000, 3000) hướng lên trên" (22 bậc, 2 lan can, một Ctrl+Z bỏ hết).

## Con số chờ chủ dự án duyệt

Dùng cột "Đề xuất" của mục 6 kế hoạch nâng cấp; mọi số ở `src/AIchatREVIT.Tools.Core/ToolLimits.Nc2.cs`.

| # | Số | Ở đâu | Khách thấy gì |
| --- | --- | --- | --- |
| 6 | 200 | `ToolLimits.MaxBeams` | Tối đa 200 dầm mỗi lần; hơn thì Claude chia nhỏ |
| 7 | 0° / 0 mm | `ToolDefaults.RoofSlopeDeg`, `RoofOverhangMm` | Không nói thì mái bằng, không đua; kết quả ghi rõ |
| 8 | 75° | `ToolLimits.MaxRoofSlopeDeg` | Dốc hơn 75° bị từ chối |
| 9 | 3 000 mm | `ToolLimits.MaxRoofOverhangMm` | Đua mái quá 3 m bị từ chối |
| 10 | (không dùng) | — | Kế hoạch đề xuất `MaxStairs` = 10; bản này mỗi lần gọi một cầu thang (xem "Quyết định tự chọn") |
| 11 | 600 / 3 000 mm | `ToolLimits.MinStairsWidthMm`, `MaxStairsWidthMm` | Bề rộng thang ngoài khoảng này bị từ chối |

Số kỹ thuật không phải hỏi: dung sai ghép cạnh mái với `ModelCurve` dùng `ToolLimits.PointToleranceMm` đang có; luật bậc
thang của Revit giả (190 / 250 mm) chỉ có trong test.

## Quyết định tự chọn

1. **Một cầu thang mỗi lần gọi** (kế hoạch ghi danh sách `stairs` ≤ 10). Nhiều cầu thang trong một bước hoàn tác cần
   `TransactionGroup` bọc nhiều `StairsEditScope`: chưa thử được trên Revit thật và trái quy tắc tĩnh "một chỗ mở
   Transaction". Mỗi cầu thang một bước Ctrl+Z vẫn giữ quy tắc "mỗi lệnh ghi một bước". Claude gọi lại cho thang thứ hai
   (mô tả lệnh ghi rõ). Đổi lại được: thêm danh sách sau khi thử `TransactionGroup` trên Revit thật.
2. **Đua mái bằng cách dời đường bao ra ngoài**, không dùng `FootPrintRoof.Overhang`: tài liệu API ghi `Overhang` chỉ có
   tác dụng với mái vẽ bằng "Pick Walls", còn lệnh này vẽ theo đường bao. Hệ quả: mép đua nằm ở cao độ Level +
   `base_offset_mm`, mái dốc lên từ mép đua (không phải từ tim tường). Kết quả trả đường bao thực.
3. **Tỉ số dốc bằng tan** trong `Tools.Core`; góc đi qua `IUnitConverter` trước (không tự nhân π/180).
4. **`EditScope.Commit` trả `void`**: thành công xác định bằng bộ tiền xử lý lỗi không ghi lỗi và cầu thang còn hợp lệ.
5. **`end` có số bậc khác loại thang thì báo lỗi**, không tự kéo dài vế, vì khách đã chỉ định điểm cuối. Với
   `direction_deg` thì add-in tự tính chiều dài và chỉnh lại một lần nếu Revit ra số bậc khác.
6. **Add-in không tự tạo lan can**: chỉ báo số lan can Revit tự tạo theo loại thang; 0 thì nhắc cách thêm. Tạo lan can
   (`Railing.Create`) để đợt sau nếu chủ dự án muốn.
7. **`beam_type` không nói**: dùng loại mặc định của dự án nếu có (giống cột); dự án không có loại dầm nào thì báo cách
   nạp family, không tự nạp.
8. Phiên cầu thang giữ trong biến `[ThreadStatic]` của `RevitTransactions` để mọi chỗ mở Transaction / scope vẫn ở một
   file; lệnh chạy trên luồng chính của Revit nên mỗi lúc chỉ một phiên.

## Sửa ngoài file của đợt

Đều nằm trong phần giao việc cho phép:

- `src/AIchatREVIT.Tools.Core/ToolGroups.cs`: ba dòng `BeamTools.Group,`, `RoofTools.Group,`, `StairsTools.Group,` ngay
  dưới `// nc2:`.
- `src/AIchatREVIT.Tools/RevitTransactions.cs`: điền `RunStairsScope`, thêm `StartNewStairs`, `EditStairs`, phiên cầu
  thang; sửa chú thích lớp. Phần Transaction thường không đổi.
- `tests/AIchatREVIT.Tests/Tools/StaticRulesTests.cs`: một `[Fact]` mới về `StairsEditScope`.

Không sửa `README.md`, `docs/tong-quan.md`, `build.ps1`, `CLAUDE.md`, `ci.yml`, khung chat, bộ cài.

## Chưa kiểm được

- **Chưa chạy trên Revit thật.** Mọi phần gọi Revit API của ba lệnh chỉ được biên dịch cho bốn đời và đối chiếu tên trong
  `RevitAPI.xml`. Cần chủ dự án thử theo `docs/checklist-nc2.md`, nhất là:
  - Ctrl+Z **một lần** bỏ hết cầu thang, kể cả lan can, menu Undo chỉ một dòng `AIchatREVIT: create_stairs`;
  - cầu thang lỗi giữa chừng (vế quá ngắn, Revit từ chối) không để lại vế, thang hay lan can dở;
  - `EditScope.Commit` với bộ tiền xử lý lỗi: Revit có báo lỗi qua bộ đó hay ném ngoại lệ;
  - số bậc Revit tính khớp chiều dài vế add-in tính (`(số bậc − 1) × mặt bậc`) với các loại thang có sẵn;
  - hướng dốc mái (dốc ra ngoài), đua mái, mái bằng, cạnh đầu hồi; tỉ số dốc 30° hiện đúng 30° trong Properties;
  - dầm nằm đúng cao độ Level 2 và offset; loại dầm nạp từ family.
- Chưa thử trên dự án workshared thật với phần tử do người khác giữ.
- CI Windows xanh (run `48323256360`), nhưng CI không có Revit: chỉ build và chạy test trên Revit giả.

## Ghi chú cho bước gộp G1 và test

- Chỗ chồng dự kiến: chỉ `ToolGroups.cs` (ba dòng dưới `// nc2:`). `RevitTransactions.cs` chỉ N2 sửa ở lượt 1.
- G1 cập nhật file dùng chung mà N2 không được sửa: `README.md` (danh sách lệnh, "16 lệnh" ở dòng 9–10, 53, 72–73),
  `docs/tong-quan.md` (dòng 22–23), `docs/viet-skill-ve.md` (danh sách lệnh vẽ, dòng 58), danh sách checklist mà
  `build.ps1` chép (thêm `docs/checklist-nc2.md` nếu G1 chép checklist nâng cấp), và kiểm tổng độ dài `tools/list` dưới
  `MaxToolListChars`.
- Test N2 nên xem thêm: `RoofTools.Outline` với đường bao lõm nhiều khe; cầu thang khi `top_level` có `base_offset`
  (chưa có tham số này); lỗi Revit trả về khi loại thang không cho bề rộng đã chọn.
- `FakeRevit.Nc2.cs` mô phỏng `StairsEdit` như một bước hoàn tác (đã có từ N0) và luật bậc thang đơn giản (làm tròn lên
  theo bậc cao tối đa); Revit thật có thể khác ở loại thang có chiếu nghỉ hay tỉ lệ bậc.

## Thời gian

Khoảng 3–4 giờ làm việc (không đo được chính xác; không thấy số token). Tốn nhất: đối chiếu API `StairsEditScope`,
`FootPrintRoof` trong `RevitAPI.xml` bốn đời, viết phần đua mái và ánh xạ cạnh, và test cầu thang trên Revit giả.
