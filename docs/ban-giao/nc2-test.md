# Bàn giao: test đợt nâng cấp N2 (dầm, mái, cầu thang)

Nhánh `rvt/nc2-test`, tách từ `origin/rvt/nc-gop-1` tip `cb2fdcd` (gộp `origin/rvt/quy-tac-lam-viec`: không đổi gì, đã có
`290e327`). Agent test là agent mới, chưa viết phần nào của N2. Chạy cùng lúc với hai agent test N1, N3 trên nhánh riêng:
bước này chỉ sửa file của N2. Máy: Linux trên cloud, .NET SDK 10.0.405; không có Windows, Revit, WPF; không chạy Claude
Code thật.

Việc: test độc lập ba lệnh `create_beams`, `create_roof`, `create_stairs` và bước hoàn tác cầu thang
(`RevitTransactions.RunStairsScope`) theo mục N2, quy ước chung mục 4 và mục 5, 6 của `docs/nang-cap/ke-hoach.md`.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Nhận việc, chạy lại test gốc trên `cb2fdcd` | `cb2fdcd` | 1274/1274 (net10.0) |
| Rà mã, đối chiếu API, thử lách, cấy lỗi 31 kiểu (lượt 1: 7 kiểu lọt), thêm test | — | Lượt 2: cả 31 kiểu đều bị bắt |
| Test mới, checklist, bàn giao; build bốn đời, toàn bộ test | `475467d` (**commit mã cuối**) | 1316/1316 (net10.0); bốn đời 0 cảnh báo, 0 lỗi; `AllTestFrameworks` 0 cảnh báo, 0 lỗi |

### CI

- Lần 1, run `48345682187` trên `475467d` (**commit mã cuối**), job "Build và test (Windows)" 16:10–16:17 UTC: **xanh**.
  Đọc log: build bốn đời Revit 0 cảnh báo, 0 lỗi; test net48 1316/1316, net8.0 1316/1316, net10.0 1316/1316; thử mở cổng
  127.0.0.1 ba nền exit code 0; thử cài, cài đè, gỡ, cài lại: `RESULT: all checks passed.`; chụp ảnh giao diện exit=0, 32 ảnh.
- Không gặp lỗi treo net48 ở nhóm test Skill vẽ / `Gd4AttackTests` (run `48326421684` cũ). Không cần lượt sửa theo CI (0/3).
- Commit cuối của nhánh chỉ sửa bàn giao (`docs/**`), CI bỏ qua.

## Đã kiểm

### Rà mã đối chiếu "Điều kiện xong" và quy ước chung

- **Đơn vị:** mm, độ, m² đều qua `IUnitConverter` trong `Tools.Core` (`context.Units.Mm`, `ToInternal(…, Quantity.Angle)`,
  `FromInternal(…, Quantity.Area)`); phần Revit (`RevitWriter.Nc2.cs`) không tự đổi đơn vị. Tỉ số dốc của mái là
  `tan(góc nội bộ)` — phép toán, đúng tài liệu `FootPrintRoof.SlopeAngle` ("0.5 is one unit of rise for each 2 units of
  run … 26.57 degrees").
- **Đường ghi:** cả ba lệnh gọi `context.Write` đúng một lần; cổng an toàn hỏi trước; dầm và mái là một `Transaction`
  `AIchatREVIT: <lệnh>`; cầu thang là một `StairsEditScope` cùng tên (tài liệu Revit API: mọi Transaction bên trong gộp
  thành **một** dòng Undo mang tên scope). Lỗi ở bất kỳ bước nào: Transaction bên trong rollback, `RunStairsScope` gọi
  `scope.Cancel()`; phiên cầu thang luôn được dọn trong `finally`. Không có Transaction thứ hai ngoài quy tắc: Transaction
  bên trong mở bằng đúng `RunTransaction` có sẵn (test tĩnh vẫn đếm một `new Transaction(`), không có `TransactionGroup`.
  `scope.IsPermitted` sai (đang có Transaction mở, chế độ sửa khác, tài liệu chỉ đọc) thì báo trước khi ghi.
- **Danh sách có trần:** `segments` 1..200 (`MaxBeams`), `boundary` 3..200 điểm, `edge_slopes_deg` 3..200. `create_stairs`
  nhận **một** cầu thang mỗi lần gọi (kế hoạch ghi danh sách ≤ 10): giữ theo "Quyết định tự chọn" số 1 của N2 (xem dưới).
- **Đếm phần tử cho cổng:** dầm = số dầm, mái = 1, cầu thang = 1 (`Gd4AttackTests.EveryCreateTool_CountsExactlyTheElementsItCreates`
  so số khai với số phần tử thêm vào). Ngưỡng cộng dồn theo lượt: đã thử dầm + mái, dầm + nhiều cầu thang (test mới).
- **Không tham số confirm / force / skip** (`SafetyBypassTests` đạt). Lỗi tiếng Anh có gợi ý (test mới kiểm không có chữ
  có dấu trong 26 câu lỗi); tên lệnh khách thấy tiếng Việt ("Vẽ dầm", "Vẽ mái", "Vẽ cầu thang"), câu hỏi xác nhận tiếng
  Việt ("Vẽ 1 mái dốc.", "Vẽ 1 cầu thang từ Level 1 lên Level 2.").
- **Trả giá trị thực:** chiều dài dầm, độ lệch hai đầu đọc lại từ Revit; độ dốc từng cạnh đọc lại (`get_SlopeAngle`), Base
  Offset, bề dày mái; số bậc, chiều cao bậc, mặt bậc, bề rộng vế, đầu / cuối vế, số lan can (đọc **sau** khi bước hoàn tác
  đã đóng).
- **Khác biệt giữa các đời:** không có `RevitCompat.Nc2.cs`. Đối chiếu `RevitAPI.xml` của `Nice3point.Revit.Api.RevitAPI`
  2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0 trong kho NuGet máy cloud: `StairsEditScope` (ctor, `Start(ElementId, ElementId)`),
  `EditScope.IsPermitted / IsActive / Commit(IFailuresPreprocessor) / Cancel`, `StairsRun.CreateStraightRun`,
  `SetLocationPathForStraightRun`, `ActualRunWidth`, `Stairs.DesiredRisersNumber / ActualRisersNumber / ActualTreadDepth /
  ActualRiserHeight / Height / GetAssociatedRailings`, `FootPrintRoof.SlopeAngle / DefinesSlope`, `NewFootPrintRoof`,
  `BuiltInParameter.STRUCTURAL_BEAM_END0_ELEVATION`, `ROOF_LEVEL_OFFSET_PARAM` có đủ ở cả bốn đời. Đúng là không cần gom
  vào `RevitCompat`.
- **Lan can:** add-in không tạo lan can (không có `Railing.Create` trong mã), chỉ đếm lan can Revit tự tạo và nhắc cách
  thêm khi 0. Revit có tự tạo hay không chỉ kiểm được trên Revit thật: checklist bước 5 mục 2 (đã thêm: ghi tên loại lan
  can, một hay hai bên).

### Thử lách giới hạn (`tests/AIchatREVIT.Tests/Tools/Nc2/Nc2AttackTests.cs`)

- 26 lời gọi sai / quá biên, mỗi cái kiểm: lỗi nêu đúng tham số, tiếng Anh, mô hình không đổi, không Transaction nào mở,
  cổng không bị hỏi, không có bước hoàn tác:
  - dầm: danh sách rỗng, toạ độ −2·10⁹ mm, `z_offset_mm` 10⁷, tầng không có, loại của cột đưa vào `beam_type`, đoạn thiếu
    `end`;
  - mái: dốc −5°, 75,01°, một cạnh 76° hay −1° trong `edge_slopes_deg`, đua −600 và 3000,5 mm, 201 điểm, ba điểm thẳng
    hàng, mũi nhọn quay ngược (cạnh chồng nhau), mảnh 0,5 mm, loại dầm đưa vào `roof_type`;
  - cầu thang: rộng 599,9 / 3000,1 / −1200 mm, hướng 361°, điểm cuối 2·10⁹ mm, tầng trên không có, loại mái đưa vào
    `stairs_type`, thiếu `start`, `direction_deg` là chữ.
- Đúng biên thì nhận: dốc 75°, đua 3000 mm, rộng 600 và 3000 mm, hướng ±360°, đúng 200 dầm (hỏi một lần, một bước Ctrl+Z).
- Ngưỡng cộng dồn trong một lượt: 49 dầm + 1 mái = 50 không hỏi, mái thứ hai bị hỏi (`EarlierInTurn` = 50), từ chối thì
  không đổi gì; 48 dầm + 2 cầu thang không hỏi, cầu thang thứ ba bị hỏi.
- Lỗi giữa chừng **sau khi** Revit giả đã dựng cầu thang và 2 lan can (như Revit thật báo lỗi khi đóng chế độ sửa cầu
  thang): không còn cầu thang, không còn lan can, không có bước hoàn tác, không đọc lan can (cờ mới
  `FakeRevit.Nc2FailAfterStairsBuilt`).
- `base_offset_mm` đi qua bộ đổi đơn vị và trả lại mm; điểm đóng lặp lại ở cuối đường bao bị bỏ, số độ dốc tính theo cạnh
  thật; `edge_slopes_deg` toàn 0 ra mái bằng.
- Đường bao đua mái (6 đa giác: hai chiều, có điểm thẳng hàng, lõm chữ U, tứ giác lệch với đua 3000, tam giác góc nhọn
  16,7°): mỗi cạnh mới song song cạnh khách, nằm phía ngoài, cách đúng `overhang_mm` (sai số 10⁻⁶ mm), diện tích lớn hơn.
- Mỗi cạnh mang đúng độ dốc của mình khi đường bao theo chiều kim đồng hồ (ngũ giác không đối xứng, độ dốc 10, 20, 0, 40,
  50; so cạnh Revit với cạnh khách theo toạ độ).
- Tài liệu chỉ đọc, family editor, không có tài liệu: các test chung chạy mẫu của mọi lệnh ghi (`ToolBehaviorTests`,
  `Gd4AttackTests`, `SafetyPolicyTests`) đều có mẫu N2 và đạt. Phần tử người khác giữ: ba lệnh chỉ tạo phần tử mới, không
  sửa phần tử có sẵn, nên không có id để kiểm (giống các lệnh vẽ cũ).

### Cấy lỗi

31 kiểu lỗi cấy vào `Groups/BeamTools.cs`, `RoofTools.cs`, `StairsTools.cs`, `ToolLimits.Nc2.cs`, `RevitTransactions.cs`,
`RevitWriter.Nc2.cs`; mỗi kiểu chạy các test N2, nghiệm thu N2, test tĩnh, an toàn, gộp (script trong thư mục tạm, không
commit). Lượt 1 (test gốc): **7 kiểu lọt**:

| Kiểu lỗi cấy | Vì sao lọt | Test mới bắt |
| --- | --- | --- |
| Đường bao theo chiều kim đồng hồ: không đổi chỉ số cạnh, độ dốc gán nhầm cạnh | Test cũ dùng độ dốc xen kẽ [0, 25, 0, 25] đối xứng: gán nhầm vẫn ra đúng | `EveryEdgeKeepsItsOwnSlope_WhateverTheDirectionOfTheOutline` |
| Điểm thẳng hàng trên đường bao không được dời khi đua mái (mép đua lõm vào ở điểm đó) | Không test nào có điểm thẳng hàng kèm đua | `OverhangOutline_KeepsEveryEdgeParallel_…` |
| `MaxBeams` đổi 200 → 500 | Test cũ dùng `MaxBeams + 1`, không ghim số | `ValuesExactlyOnTheLimits_AreAccepted` (khi đổi số thật thì sửa cùng bảng con số) |
| Bỏ kiểm "số bậc Revit ra khác số bậc cần" trong phần Revit (thang thiếu bậc vẫn báo thành công) | Phần Revit thật không chạy được khi không có Revit; chưa có kiểm tĩnh | `Nc2StaticTests.RevitWriterNc2_PassesTheRequestedValuesToRevit_…` |
| Chỉ đặt Start Level Offset, quên End Level Offset của dầm | như trên | như trên |
| Gán độ dốc hằng thay cho độ dốc yêu cầu | như trên | như trên |
| Đổi dấu Base Offset của mái | như trên | như trên |

Lượt 2 (sau khi thêm test): cả 31 kiểu đều bị bắt (danh sách đủ: dời đua vào trong, bỏ tan, đếm 0 phần tử cho cổng ở mái
và cầu thang, đếm 1 cho nhiều dầm, không đổi đơn vị `base_offset_mm` / `z_offset_mm` / `width_mm` / góc hướng, bỏ kiểm
đua tự cắt, bỏ kiểm tầng trên cao hơn, khai scope `Normal` cho cầu thang, đảo cos / sin, không đọc lan can, bỏ kiểm đoạn
ngắn, nới ba con số, bỏ huỷ scope khi lỗi, bỏ kiểm lỗi sau commit scope, bỏ `IsPermitted`, mở thêm Transaction trong
scope, sửa mô hình trước khi bắt đầu scope, gọi bắt đầu scope hai lần, cùng 7 kiểu ở bảng trên).

## Lỗi tìm / sửa

- **Lỗi mã: không tìm thấy** trong file của N2 (mã chạy đúng trên Revit giả ở mọi thử lách; phần Revit thật đọc kỹ, khớp
  tài liệu XML bốn đời).
- **Lỗ hổng test: 7** (bảng "Cấy lỗi"), đã bịt bằng test mới. Một chỗ tài liệu cho khách chưa khớp (checklist ghi "đo từ
  tim tường" trong khi mô tả lệnh gợi ý lấy mặt ngoài tường làm đường bao): sửa checklist thành "đo từ đường bao Claude
  dùng" và dặn ghi lại Claude lấy theo đường nào.

## File đã sửa (đều là file của N2)

- `tests/AIchatREVIT.Tests/Tools/Nc2/Nc2AttackTests.cs` (mới, 41 test kể cả các dòng `InlineData` / `MemberData`).
- `tests/AIchatREVIT.Tests/Tools/Nc2/Nc2StaticTests.cs`: một test tĩnh mới cho phần Revit của ba lệnh.
- `tests/AIchatREVIT.Tests/Tools/FakeRevit.Nc2.cs`: cờ `Nc2FailAfterStairsBuilt`, đếm `Nc2RailingReads` (chỉ dùng trong test).
- `docs/checklist-nc2.md`: bước 4 thêm mục 7 (mái chữ L có đua và Base Offset), sửa chỗ đo đua; bước 5 thêm mục 2b (loại
  thang khác loại mặc định: chiều cao bậc không vượt mức tối đa của loại), mục 2 ghi rõ add-in không tự tạo lan can.
- `docs/ban-giao/nc2-test.md` (file này).

Không sửa `src/`, file chung, `README.md`, `docs/tong-quan.md`, `build.ps1`, `CLAUDE.md`, `ci.yml`, `ToolGroups.cs`.

## Kết quả build / test

- `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024|2025|2026|2027 -p:EnableWindowsTargeting=true`:
  0 cảnh báo, 0 lỗi mỗi đời.
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true`: 0 cảnh báo, 0 lỗi (net48, net8.0, net10.0).
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): **1316/1316** (1274 gốc + 41 `Nc2AttackTests` + 1
  `Nc2StaticTests`). Không bỏ, không tắt test nào, không đổi kỳ vọng của test cũ.

## Con số chờ chủ dự án duyệt

Không có số mới. Số của N2 giữ nguyên như `docs/ban-giao/nc2.md` (số 6–11 của kế hoạch, ở
`src/AIchatREVIT.Tools.Core/ToolLimits.Nc2.cs`). Số trong test (toạ độ, 1e-6 mm, góc thử) là số kỹ thuật.

## Quyết định tự chọn

1. **Đồng ý giữ "một cầu thang mỗi lần gọi"** (quyết định 1 của N2), dù kế hoạch ghi danh sách ≤ 10: mỗi
   `StairsEditScope` chỉ tạo một cầu thang; gộp nhiều scope thành một bước Ctrl+Z cần `TransactionGroup`, chưa thử được
   trên Revit thật và trái quy tắc tĩnh "một chỗ mở Transaction". Ngưỡng cộng dồn vẫn tính đủ khi Claude gọi nhiều lần (đã
   thử). Đổi lại được sau khi chủ dự án thử trên Revit thật.
2. **Kiểm tĩnh phần Revit thật bằng chuỗi mã** (như các test tĩnh N2 đã có): rẻ, bắt được 4 kiểu lỗi cấy không test nào
   khác bắt được; đổi cách viết mã thì sửa test cùng lúc.
3. **Không sửa mã khi chưa có bằng chứng lỗi trên Revit thật** (xem "Chưa kiểm được": `DesiredRisersNumber` sau khi đổi loại
   thang): chỉ thêm mục checklist, không đoán sửa.

## Chưa kiểm được

- **Chưa chạy trên Revit thật.** Phần cần chủ dự án xem kỹ (checklist `docs/checklist-nc2.md`, bước 5):
  - Ctrl+Z **một lần** bỏ hết cầu thang và lan can; menu Undo chỉ một dòng `AIchatREVIT: create_stairs`;
  - lỗi giữa chừng (vế quá ngắn, Revit từ chối khi đóng chế độ sửa cầu thang) không để lại thang, vế hay lan can dở;
  - `EditScope.Commit` với bộ gom lỗi: Revit báo lỗi qua bộ gom hay ném ngoại lệ (mã xử lý cả hai);
  - **rủi ro mới thấy:** `StairsEditScope.Start` tạo cầu thang với loại **mặc định**, rồi mã đổi sang `stairs_type`.
    Tài liệu API chỉ ghi `DesiredRisersNumber` "tính theo chiều cao giữa hai tầng", không ghi có tính lại theo loại mới
    không. Nếu không tính lại, thang loại khác có thể có chiều cao bậc vượt mức tối đa của loại đó (Revit cảnh báo, mã gom
    cảnh báo về cho Claude chứ không chặn). Mục 2b mới của checklist kiểm điều này; nếu sai, cách sửa dự kiến là đặt lại
    `DesiredRisersNumber` theo chiều cao bậc tối đa của loại ngay sau `ChangeTypeId` (trong `RevitWriter.Nc2.cs`);
  - Revit có tự tạo lan can khi tạo thang bằng API không (mục 2).
- Hướng dốc mái, đua, mái bằng, đầu hồi; tỉ số dốc 30° hiện đúng 30° trong Properties; dầm đúng cao độ và offset.
- Dự án workshared thật.
- net48 và net8.0 chỉ kiểm biên dịch trên máy cloud; chạy thật trên CI.

## Lỗi ngoài phạm vi cho K1

Không tìm thấy lỗi nào ở file của đợt khác hay file chung. Ghi chú nhỏ, không phải lỗi:

- Mô tả `boundary` của `create_roof` (file N2) gợi ý "usually the outer face of the walls", còn kịch bản nghiệm thu N2 và
  checklist cũ lấy tim tường. Không sai (Claude báo lại đường bao thực), nhưng nếu chủ dự án muốn đua mái đo từ mặt ngoài
  tường như lệnh "Pick Walls" của Revit thì nên thống nhất ở bước sau, sau khi thử tay.
- Thông báo lỗi chung của `PlanGeometry` có ký tự mũi tên "→" (không phải chữ tiếng Việt, Claude đọc được); để nguyên.

## Thời gian

Khoảng 1,5 giờ (không đo được chính xác; không thấy số token). Tốn nhất: chạy cấy lỗi 31 kiểu (mỗi kiểu build lại và chạy
khoảng 210 test, máy đang chạy cùng lúc hai agent test khác) và đọc phần Revit thật của cầu thang đối chiếu tài liệu XML.
