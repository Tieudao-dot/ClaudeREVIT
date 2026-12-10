# Bàn giao: đợt nâng cấp 2, bước test M3 (cầu thang xoắn, cầu thang theo nét)

Nhánh `rvt/m3-test`, tách từ `af107c1` (commit cuối của `rvt/m-gop-a`, GA). Đã gộp `origin/rvt/quy-tac-lam-viec`: "Already up
to date". Agent làm bước này là agent mới, chưa viết phần nào của M3. Máy: Linux trên cloud, .NET SDK 10.0.405 theo
`global.json`; không có Windows, không có Revit, không chạy Claude Code thật.

Việc: test độc lập hai lệnh `create_spiral_stairs`, `create_sketched_stairs` theo brief test lượt A: rà mã đối chiếu "Điều kiện
xong" của M3 và quy ước chung (mục 4 của `docs/nang-cap-2/ke-hoach.md`), thử phá, cấy lỗi, sửa lỗi trong file của M3.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Sửa chiếu nghỉ dự phòng, thang xoắn tầng quá gần, test thử phá | `332e6d1` | M3 51/51 |
| Test chia bậc vế ngắn (sau cấy lỗi), checklist, bàn giao | `af11d68` (commit mã cuối) | 2428/2428; bốn đời 0 cảnh báo; CI xanh |
| Bàn giao kết quả CI (chỉ tài liệu) | commit cuối của nhánh | không đổi mã |

## Đã kiểm

- **Đơn vị:** mm đổi qua `context.Units.Mm` / `DrawTools.ToInternal`, góc qua `ToInternal(…, Quantity.Angle)`; `RevitWriter.M3.cs`
  không gọi `UnitUtils`, không tự nhân hệ số. Hình học nét (`PlanCurve`, `SketchedRunGeometry`) tính trên mm rồi đổi đồng dạng.
- **Đường ghi:** mỗi lệnh gọi `context.Write` đúng một lần, khai 1 phần tử, `WriteScope.StairsEdit`; Revit thật vào
  `RevitTransactions.StartNewStairs` một lần rồi `EditStairs` một lần (Transaction bên trong tên `ToolNames.InnerTransactionName`
  sau N10), cả cầu thang là một bước Ctrl+Z `AIchatREVIT: <lệnh>`; lỗi ở đâu thì `RunStairsScope` huỷ cả scope. Không có
  `TransactionGroup`, Transaction riêng, lời gọi `Delete`. `RevitTransactions.cs` không bị M3 sửa.
- **Xem trước, tài liệu lỗi, ngưỡng lượt, workshared:** `PreviewGateTests`, `ToolBehaviorTests`, `Nc0KiemLaiTests`,
  `SafetyBypassTests`, `MGopATests` chạy cả hai mẫu `WriteToolSamples.M3` (đều xanh). Lệnh chỉ tạo phần tử mới nên không có
  phần tử workshared phải kiểm. Không có tham số confirm / force / skip.
- **Tên hàm Revit API, cả bốn đời:** đối chiếu `RevitAPI.xml` của gói `Nice3point.Revit.Api.RevitAPI` 2024.0.0, 2025.0.2,
  2026.0.4, 2027.0.0 (10/12/2026): `StairsRun.CreateSpiralRun`, `SetLocationPathForSpiralRun`, `CreateSketchedRun`,
  `StairsLanding.CreateAutomaticLanding`, `CreateSketchedLanding`, `Stairs.DesiredRisersNumber` / `ActualRisersNumber` /
  `ActualTreadDepth` / `ActualRiserHeight` / `Height`, `StairsType.MaxRiserHeight` / `MinTreadDepth`, `StairsRun.BaseElevation` /
  `TopElevation` / `ActualRunWidth` / `ActualRisersNumber`, `StairsRunJustification.Center`, `StairsEditScope.Start(ElementId,
  ElementId)`, `Arc.Create(XYZ,XYZ,XYZ)`, `Line.CreateBound`, `CurveLoop.Append`, `Element.ChangeTypeId`, `Document.Regenerate`:
  có đủ, cùng chữ ký ở bốn đời. Ghi chú tài liệu khớp mã: Z tâm thang xoắn là cao độ chân (toạ độ mô hình); cao độ chân vế
  theo nét và chiếu nghỉ tương đối so với chân cầu thang, Revit tự làm tròn theo chiều cao bậc; `includedAngle` phải dương.
- **Mô tả lệnh tiếng Anh, chữ khách thấy tiếng Việt; con số ở `ToolLimits.M3.cs`.** Không thêm con số khách gặp mới.
- **`tools/list`:** không đổi mô tả hay schema; phần M3 vẫn 2 394 / 2 400 (`M0StaticTests` xanh).

## Lỗi tìm được và đã sửa

1. **Chiếu nghỉ dự phòng lấn lên bậc của vế dưới** (khi Revit không tự dựng được chiếu nghỉ, add-in vẽ chiếu nghỉ theo đa giác
   tự tính). Đa giác cũ là "đường bậc ở chỗ nối đẩy thêm một bề rộng" cho mọi kiểu nối: đúng với chữ L vuông và chữ U, nhưng
   - góc nối nghiêng (ví dụ vế sau đi chéo 45° hay 60°): một góc của đa giác thụt vào trong thân vế dưới (ví dụ điểm (0; 2222)
     nằm trên mấy bậc cuối của vế dưới có đỉnh ở 2450);
   - chiếu nghỉ thẳng ngắn hơn bề rộng (vế sau đi tiếp về phía trước, cách 800 mm): đa giác dài 1 400 mm thay vì 800, lấn
     100–300 mm vào cả hai vế;
   - chiếu nghỉ thẳng lệch ngang: lấn vào vế dưới.

   Sửa (`src/AIchatREVIT.Tools.Core/Stairs/SketchedRunGeometry.cs`, hàm `Landing`): đa giác tính theo kiểu nối — chiếu nghỉ góc
   lấy chỗ gặp nhau của hai biên cùng phía kéo dài (vẫn ra đúng ô vuông bề rộng × bề rộng ở góc 90°); vế sau quay ngược lại
   (chữ U) giữ cách đẩy một bề rộng như cũ; vế sau đi tiếp về phía trước chỉ lấy phần giữa hai đường bậc. Sau đó kiểm: đa giác
   lấn vào thân vế (co vào 1 mm, chạm mép thì được) hay không có diện tích thì **không có chiếu nghỉ dự phòng** (danh sách rỗng).
   Khi đó, nếu Revit cũng không tự dựng được chiếu nghỉ, lệnh báo lỗi `SketchedRunGeometry.NoLanding` ("Revit could not build
   the landing between runs[i] and runs[i+1] by itself…", gợi ý nối chữ L, chữ U hay thẳng) và huỷ cả cầu thang, thay vì dựng
   chiếu nghỉ đè lên bậc. Phần Revit thật (`RevitWriter.M3.cs`, `M3Landing`) và Revit giả (`FakeRevit.M3.cs`) cùng dùng lỗi này.
   Chữ L vuông, chữ U, thang cong giữ nguyên kết quả cũ.
2. **Thang xoắn giữa hai tầng quá gần** (loại thang chỉ đặt 1 bậc): góc quay tính ra 0, Revit thật sẽ ném lỗi "includedAngle must
   be positive" (lệnh báo "Revit could not create the spiral run … angle 0°", khó hiểu), còn Revit giả lại dựng được một cầu
   thang 0° (giả và thật lệch nhau). Sửa: `SpiralRunGeometry.TooFewRisers` — dưới 2 bậc thì từ chối trước `CreateSpiralRun`, nói
   rõ số bậc, khoảng cách hai tầng và cách sửa; dùng ở cả `RevitWriter.M3.cs` và `FakeRevit.M3.cs`. (Thang theo nét đã có lỗi
   tương ứng "too few for N runs".)

Cả hai lỗi chỉ ảnh hưởng hình học / thông báo, không ảnh hưởng an toàn: trước khi sửa, mô hình vẫn không đổi khi Revit từ chối.

## Test thêm (`tests/AIchatREVIT.Tests/Tools/M3/M3KiemLaiTests.cs`)

- `FallbackLanding_NeverOverlapsTheRuns_AndJoinsBothRisers` (11 kiểu nối: L phải, L trái, góc 45°, 60°, thẳng qua góc chung,
  U sát mép, U cách 1300, chiếu nghỉ thẳng ngắn / dài hơn bề rộng / lệch ngang, U chéo): rải dày điểm trong đa giác, không điểm
  nào lọt vào thân vế; đa giác phủ hai đầu đường bậc ở chỗ nối, ngược chiều kim đồng hồ. Trước khi sửa: đỏ ở 45°, 60°, lệch ngang.
- `FallbackLanding_OfAnLAndAU_KeepsItsShape`: L vuông vẫn là ô vuông 1100 × 1100, U vẫn 2400 × 1100, chiếu nghỉ thẳng đúng 800 mm.
- `NoSafeFallbackLanding_AndNoAutomaticLanding_IsRefused_LeavingNothing`: chữ U lệch cao (không có đa giác an toàn): Revit tự dựng
  được thì vẫn làm; không tự dựng được thì lỗi có lý do, mô hình như cũ, scope bị huỷ.
- `SpiralStairs_BetweenLevelsTooClose_AreRefusedWithAReason`: tầng cách 150 mm, cả hai lệnh từ chối, không bước hoàn tác.
- `HugeNumbers_LongText_AndControlCharacters_AreRefusedBeforeTheGate`: `1e400`, số âm, 0, kiểu sai, chuỗi 200 000 ký tự, ký tự
  điều khiển / đổi chiều chữ trong tên tầng, `runs` rỗng, vế rỗng, một điểm, điểm trùng, `arc_through` ở cuối, khoá lạ, 5 vế,
  51 điểm: đều bị từ chối trước cổng, lỗi không lặp lại chuỗi dài, không hỏi, không Transaction.
- `ACornerMissedByAFewMillimetres_IsRefused_NotBuiltAsOverlappingRuns`: vế sau bắt đầu lệch 3 mm khỏi điểm cuối vế trước (không
  thành chiếu nghỉ góc): bị từ chối vì hai vế chồng nhau.
- `FourRunsOfFiftyPoints_WithArcs_AreLaidOut`: 4 vế × 50 điểm có cung: hình học chạy xong (hoặc từ chối có lý do), không treo.
- `TwoStairsInOneTurn_AreTwoUndoSteps`: thang xoắn rồi thang theo nét trong một lượt: hai bước Ctrl+Z, hai lần Ctrl+Z về như cũ.
- `AShortRunBesideAVeryLongOne_StillGetsTwoRisers`: vế 600 mm cạnh vế 30 m vẫn được 2 bậc, tổng đúng.
- `RevitWriterM3_PassesDirectionAndElevations_AndRefusesMissingShapes` (kiểm tĩnh phần Revit thật): chiều quay và góc đầu truyền
  đúng cho cả `CreateSpiralRun` và lần chỉnh góc; tầng quá gần bị từ chối trước `CreateSpiralRun`; đa giác rỗng thì báo lỗi trước
  khi dựng; chiếu nghỉ dựng ở `lower.TopElevation`.

## Cấy lỗi

30 lỗi cấy vào mã M3, mỗi lỗi chạy nhóm test M3 cùng các test chung có mẫu M3 (`PreviewGate`, `Nc0KiemLai`, `SafetyBypass`,
`MGopA`), rồi trả mã về. Kết quả cuối: **30/30 bị bắt.**

| # | Lỗi cấy | Test bắt |
| --- | --- | --- |
| 1 | Góc cuối thang xoắn đảo chiều | `M3SpiralTests` (2), `M3GeometryTests` |
| 2 | Góc xoắn tính theo số bậc thay vì số mặt bậc | `M3SpiralTests` (3), `M3GeometryTests` |
| 3 | Bỏ giới hạn góc đầu ±360° | `M3SpiralTests.BadArguments…` |
| 4 | Nới kiểm bán kính so với bề rộng | `M3SpiralTests.BadArguments…` |
| 5 | Bỏ giới hạn toạ độ | `M3SpiralTests.BadArguments…` |
| 6 | Bỏ bề rộng tối thiểu | `M3SpiralTests`, `M3KiemLaiTests` |
| 7 | Bỏ kiểm tầng trên cao hơn tầng dưới | `M3SpiralTests`, `M3SketchedTests` |
| 8 | Không cắt vế ở chiếu nghỉ góc | 7 test (`M3GeometryTests`, `M3SketchedTests`, `M3KiemLaiTests`, nghiệm thu) |
| 9 | Bỏ giới hạn khoảng cách chiếu nghỉ | `M3GeometryTests`, `M3SketchedTests` |
| 10 | Bỏ kiểm thân vế chồng nhau | `M3GeometryTests`, `M3SketchedTests`, `M3KiemLaiTests` |
| 11 | Bỏ kiểm gấp khúc trong vế | `M3GeometryTests`, `M3SketchedTests` |
| 12 | Bỏ kiểm cung quá gắt | `M3GeometryTests`, `M3SketchedTests` |
| 13 | Bỏ kiểm vế ngắn hơn hai mặt bậc | `M3GeometryTests`, `M3SketchedTests` |
| 14 | Cho vế 0 mặt bậc khi chia bậc | **lúc đầu không test nào bắt**; thêm `AShortRunBesideAVeryLongOne_StillGetsTwoRisers`, nay bắt |
| 15 | Đường bậc chia sai khoảng | 11 test |
| 16 | Biên lệch sai phía | 5 test |
| 17 | Bỏ kiểm chiếu nghỉ dự phòng lấn thân vế | `M3KiemLaiTests` (U chéo) |
| 18 | Bỏ điểm góc ở chiếu nghỉ góc | `M3GeometryTests`, `M3KiemLaiTests` |
| 19 | Bỏ kiểm đường tự cắt | `M3GeometryTests` |
| 20 | Phần Revit thật: đảo chiều quay | `M3KiemLaiTests.RevitWriterM3_…` (mới; trước đó không test nào bắt) |
| 21 | Phần Revit thật: bỏ `Regenerate` sau đổi loại thang | `M3StaticTests` |
| 22 | Phần Revit thật: cao độ chân vế tuyệt đối | `M3StaticTests` |
| 23 | Phần Revit thật: bỏ kiểm số bậc thang xoắn | `M3StaticTests` |
| 24 | Phần Revit thật: bỏ kiểm tầng quá gần | `M3KiemLaiTests.RevitWriterM3_…` |
| 25 | Phần Revit thật: chiếu nghỉ ở chân vế dưới | `M3KiemLaiTests.RevitWriterM3_…` (mới; trước đó không test nào bắt) |
| 26 | Phần Revit thật: bỏ kiểm đa giác rỗng | `M3KiemLaiTests.RevitWriterM3_…` |
| 27 | Khai 0 phần tử cho cổng | `M3StaticTests`, `Nc0KiemLaiTests` và 3 test khác |
| 28 | Scope thường thay `StairsEdit` | `M3StaticTests` (2), nghiệm thu |
| 29 | Sai bán kính tối thiểu gợi ý | `M3GeometryTests`, `M3SpiralTests` |
| 30 | Chiều quay mặc định đảo | `M3SpiralTests`, nghiệm thu `M3Tests` |

## File đã sửa (đều thuộc M3)

- `src/AIchatREVIT.Tools.Core/Stairs/SketchedRunGeometry.cs` (chiếu nghỉ dự phòng, `NoLanding`, `Shortened`).
- `src/AIchatREVIT.Tools.Core/Stairs/SpiralRunGeometry.cs` (`TooFewRisers`).
- `src/AIchatREVIT.Tools/RevitWriter.M3.cs` (kiểm dưới 2 bậc; đa giác rỗng thì báo lỗi).
- `tests/AIchatREVIT.Tests/Tools/FakeRevit.M3.cs` (Revit giả làm giống hai chỗ trên).
- `tests/AIchatREVIT.Tests/Tools/M3/M3KiemLaiTests.cs` (mới).
- `docs/checklist-m3.md` (bước 6b), `docs/ban-giao/m3-test.md` (mới).

## Kết quả kiểm trên máy cloud

- Build add-in bốn đời (`-p:RevitVersion=2024`, `2025`, `2026`, `2027`, `-p:EnableWindowsTargeting=true`): 0 cảnh báo, 0 lỗi.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): **2428/2428** (trước bước này 2408/2408 trên `af107c1`; thêm 20).
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true`: ba nền biên dịch, 0 cảnh báo, 0 lỗi.
- Máy chủ quản lý thiết bị: `node --test "server/apps-script/test/*.test.js"`: `# pass 139`, `# fail 0`.

## CI

- Lần 1, run `48470878089` trên `af11d68` (**commit mã cuối**): **xanh**. Đọc log (job "Build và test (Windows)"): build 0 cảnh
  báo, 0 lỗi (7 lần build); test net48, net8.0, net10.0 mỗi nền `Total tests: 2428`, `Passed: 2428`; thử cài, cài đè, gỡ, cài
  lại: `RESULT: all checks passed.`; chụp ảnh giao diện `UI snapshot exit=0 images=48`; máy chủ `# pass 139`, `# fail 0`; ký số
  thử: `SIGNTEST` không secret thì bỏ qua sạch (41 file), ký bằng chứng thư tự ký 41 file, mật khẩu không vào log.
- Không có lượt sửa theo CI (giới hạn 3). Không gặp treo net48 hay test đo thời gian đỏ. Commit cuối của nhánh là commit bàn
  giao này, chỉ sửa tài liệu (CI bỏ qua).

## Con số chờ chủ dự án duyệt

Không có số mới. Các số của M3 (22–26, M3-a, M3-b, M3-c) giữ như bàn giao `docs/ban-giao/m3.md`. Số kỹ thuật mới (khách không
gặp): chỗ gặp hai biên ở chiếu nghỉ góc chỉ tính khi cách đầu vế không quá 2 lần bề rộng; đa giác dự phòng phải có diện tích ít
nhất bề rộng × 1 mm; thân vế co 1 mm (`PointToleranceMm` có sẵn) khi kiểm lấn.

## Quyết định tự chọn

1. **Không có đa giác an toàn thì không vẽ chiếu nghỉ dự phòng**, chỉ dựa vào Revit tự dựng; Revit cũng không dựng được thì báo lỗi
   và huỷ cả cầu thang. Rẻ, an toàn (không bao giờ đè chiếu nghỉ lên bậc), đổi lại được (thêm kiểu đa giác mới vào `Landing`).
   Không từ chối sớm ở bước kiểm hình học, vì Revit thật có thể tự dựng được chiếu nghỉ cho các kiểu nối đó.
2. **Chiếu nghỉ thẳng (vế sau đi tiếp về phía trước) chỉ lấy phần giữa hai đường bậc**, không đẩy thêm một bề rộng như chữ U.
3. **Thang xoắn dưới 2 bậc bị từ chối trong phần ghi** (sau khi Revit cho biết số bậc của loại thang), không ở bước kiểm tham
   số, vì số bậc chỉ biết sau khi đổi loại thang.

## Lỗi ngoài phạm vi (cho KA)

Không tìm thấy lỗi ở file chung hay file của đợt khác. Ghi chú thiết kế (không phải lỗi trên Revit thật):

- Hình học nét tính góc thật bằng radian (`Math.Atan2`), còn giới hạn góc (3°, 90°) đổi qua `IUnitConverter`. Trên Revit thật góc
  nội bộ là radian nên khớp; Revit giả có hệ số góc lạ (`FakeUnits.Angle` 0,02) nên ngưỡng trong test qua Revit giả lệch nhẹ
  (3° thành khoảng 3,4°). Giống cách N2 dùng góc nội bộ như radian; không đổi.
- Kết quả chỉ nhắc `tread_note` khi mặt bậc ngắn hơn chuẩn; đường đi quá dài cho ra mặt bậc rất sâu (ví dụ 30 m cho 22 bậc) mà
  không có lời nhắc. Thêm nhắc cần một con số mới (ngưỡng), nên chưa làm; ghi để chủ dự án quyết.

## Chưa kiểm được

- **Chưa chạy trên Revit thật, chưa chạy trên Windows** (ngoài CI). Phần `RevitWriter.M3.cs` chỉ kiểm tĩnh và biên dịch bốn đời.
  Các điểm cần thử tay ở `docs/checklist-m3.md` (bước 6b mới: góc 45°, chiếu nghỉ thẳng 800 mm, chữ U lệch cao, tầng quá gần),
  cùng các điểm bàn giao M3 đã nêu (một đường bậc là một bậc hay không, chiếu nghỉ tự dựng với vế theo nét, menu Undo một hay
  hai dòng).
- Revit thật có chấp nhận đa giác chiếu nghỉ dự phòng mới (ví dụ hình 5–6 cạnh ở góc nghiêng) hay không.
- net48 và net8.0 chỉ chạy thật trên CI.

## Thời gian

Khoảng 2 giờ 30 phút. Tốn nhất: tìm và sửa cách dựng chiếu nghỉ dự phòng (hình học nhiều kiểu nối) và chạy 30 lần cấy lỗi
(mỗi lần khoảng 1 phút build và test). CI chạy khoảng 11 phút. Không xem được số token chính xác.
