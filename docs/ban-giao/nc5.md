# Bàn giao: đợt nâng cấp N5, kiểm lỗi mô hình

Nhánh `rvt/nc5-kiem-loi`, tách từ `7a0b5e5` (cuối bước khép lượt 1, `origin/rvt/nc-khep-1`), đã gộp bản quy tắc mới nhất
`a1f86d1` (`origin/rvt/quy-tac-lam-viec`, commit gộp `4902a3a`). Agent làm bước này là agent mới. Máy làm việc: Linux trên
cloud, .NET SDK theo `global.json`; không có Windows, không có Revit, không chạy Claude Code thật.

Việc: làm đủ mục N5 của `docs/nang-cap/ke-hoach.md` theo `docs/nang-cap/cho-cam.md`: lệnh chỉ đọc `check_model` (tường hở,
phần tử trùng, cửa không trên tường, phòng không kín / chưa đặt; chỉ báo, không sửa); test; checklist `docs/checklist-nc5.md`.
N4 và N6 làm song song ở nhánh khác; N5 chỉ sửa file của mình và đúng một dòng dưới `// nc5:` trong `ToolGroups.cs`.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Nhận việc, gộp quy tắc, chạy lại test gốc | `4902a3a` | 1422/1422 (net10.0) |
| Mã N5, test, checklist, bàn giao | `f1fbf48` (**commit mã cuối**) | 1469/1469 (net10.0); bốn đời Revit build 0 cảnh báo, 0 lỗi; `-p:AllTestFrameworks=true` biên dịch đủ ba nền, 0 cảnh báo; CI xanh (lần chạy lại) |
| Ghi kết quả CI (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã |

Bị ngắt giữa chừng thì: `git log` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Đã kiểm thế nào" rồi làm tiếp từ mốc
chưa có dấu xong.

### CI

- Run `48400890267` trên `f1fbf48`, lượt 1: **bị huỷ** vì quá 40 phút của job. Đọc log: build bốn đời Revit 0 cảnh báo,
  0 lỗi; net8.0 xong 1469/1469; bản net48 treo ở nhóm `Skills.SkillHardeningTests` (lớp test duy nhất chưa xong; có từ
  trước, không đụng mã N5; đã ghi ở bàn giao N3).
- Chạy lại job một lần (`rerun-failed-jobs`, tính là một lượt sửa theo CI), lượt 2: **xanh**. Build bốn đời 0 cảnh báo,
  0 lỗi; test net48, net8.0, net10.0 đều **1469/1469**; thử mở cổng 127.0.0.1 ba nền exit 0; thử cài, cài đè, gỡ, cài lại:
  `RESULT: all checks passed.`; chụp ảnh giao diện exit 0, 32 ảnh.
- Dùng 1 trong 3 lượt sửa theo CI (lượt chạy lại). Bước gộp và test nên để ý: net48 có lúc treo ở test Skill vẽ (không
  thuộc N5).

## Đã làm

### Lệnh (`src/AIchatREVIT.Tools.Core/`)

- `Groups/CheckTools.cs`: nhóm `nc5-check`, một lệnh `check_model` (đọc, tên tiếng Việt "Kiểm lỗi mô hình"), xếp sau
  `create_schedule`. Không mở Transaction, không gọi `context.Write`, không qua cổng an toàn (giống mọi lệnh đọc); vẫn vào
  nhật ký lệnh và chạy trên luồng chính qua hàng đợi. Tài liệu chỉ đọc (read-only) vẫn kiểm được; không có tài liệu mở thì
  trả lỗi rõ.
  - Tham số: `checks` (mảng, mặc định cả bốn: `wall_gaps`, `duplicates`, `doors_without_wall`, `rooms_not_enclosed`; trùng
    tên thì gộp), `level` (tên tầng, tuỳ chọn; tầng không có thì lỗi kèm danh sách tầng), `limit` (số dòng tối đa mỗi loại,
    1 … `MaxFindingsPerCheck`, mặc định `MaxFindingsPerCheck`).
  - Kết quả: `level`, `checks`, `total_findings`, `checked` (đã xét bao nhiêu tường / phần tử / cửa / phòng), mỗi loại một
    mục `{ total, listed, findings[], note? }` (`total` gồm cả phần bị cắt; `note` nói còn bao nhiêu dòng chưa liệt kê và
    cách thu hẹp), `units`, `note`. Không có lỗi: `total_findings: 0` và câu "No problems found by these checks.
    Read-only: nothing was changed."
  - Mỗi dòng lỗi: `element_ids`, `level`, vị trí mm, `description`, `fix` (gợi ý lệnh: `delete_elements`, `create_walls`,
    `place_door_window`). Các dòng xếp theo tầng (cao độ), rồi theo id.
- `Backend.Nc5.cs`: năm hàm đọc riêng của N5 trên `IRevitBackend` (`Nc5ListWalls`, `Nc5ListPlaced`,
  `Nc5ListDoorsAndWindows`, `Nc5ListRooms`, `Nc5GetWarnings`) và kiểu dữ liệu (`Nc5Wall`, `Nc5Placed`, `Nc5DoorWindow`,
  `Nc5Room`, `Nc5Warning`, `Nc5WarningKind`). Phòng đọc bằng hàm riêng, không dùng chung hàm của N1 (theo kế hoạch).
- `ToolLimits.Nc5.cs`: ba con số của đợt (bảng dưới).
- `ToolGroups.cs`: một dòng `CheckTools.Group,` ngay dưới `// nc5:`.

### Cách kiểm từng loại

- **Tường hở (`wall_gaps`):** chỉ xét đầu tường **không nối** với tường nào (Revit: `LocationCurve.ElementsAtJoin` rỗng,
  bỏ chính nó), so với tường khác **cùng tầng**. Khe tới tường kia = khoảng cách tới đường định vị của nó, trừ nửa bề dày
  khi điểm gần nhất nằm giữa đoạn (đầu tường chạm mặt bên); điểm gần nhất là đầu mút tường kia thì lấy nguyên khoảng cách.
  Báo khi khe lớn hơn `PointToleranceMm` (1 mm) và **không quá** `WallGapMaxMm` (đúng 100 mm thì báo, 100,1 mm thì không).
  Hai tường có đường định vị đã gặp nhau (cắt nhau, hoặc đầu tường nằm trên đường tường kia) thì không báo. Hai đầu hở
  quay vào nhau chỉ báo một lần. Dòng lỗi có `gap_mm`, `location` (đầu hở) và `close_at` (điểm nên kéo đầu tường tới: giao
  của đường tường kéo dài với đường tường kia; song song thì lấy điểm gần nhất). Câu mô tả ghi "May be intentional
  (doorway, passage)"; gợi ý sửa: vẽ lại tường với đầu đó ở `close_at` (xoá rồi `create_walls`; cửa trên tường bị xoá theo).
- **Phần tử trùng (`duplicates`):** gộp hai nguồn. (1) Tự kiểm: cùng nhóm (category), cùng loại (type), cùng tầng, vị trí
  cách nhau dưới `DuplicateToleranceMm` (phần tử điểm: điểm đặt; phần tử đường như tường, dầm: hai đầu khớp theo cả hai
  chiều và điểm giữa khớp). Dùng lưới băm ô bằng sai số nên mô hình lớn không so từng cặp. (2) Cảnh báo của Revit
  `OverlapFailures.DuplicateInstances`. Hai nguồn nối nhóm bằng union-find; `source` = `same_place`, `revit_warning` hoặc
  `both`. Gợi ý: xoá các id khác, giữ id nhỏ nhất.
- **Cửa không trên tường (`doors_without_wall`):** cửa đi / cửa sổ có `FamilyInstance.Host` rỗng (`host: "none"`) hoặc chủ
  không phải tường (`host: "Roofs 123"`). Cửa sổ thêm "May be intentional (skylight on a roof)."
- **Phòng không kín / chưa đặt (`rooms_not_enclosed`):** `status: "not_enclosed"` khi có vị trí mà diện tích 0, hoặc có cảnh
  báo `RoomFailures.RoomNotEnclosed`; `status: "not_placed"` khi phòng không có vị trí (đã xoá khỏi mặt bằng, còn trong
  dự án).

### Phần Revit thật (`src/AIchatREVIT.Tools/RevitBackend.Nc5.cs`)

- Lọc theo tầng bằng `ElementLevelFilter` khi có `level` (giảm việc trên luồng chính ở mô hình lớn).
- Tường: bỏ tường thành phần của tường xếp chồng (`IsStackedWallMember`); tường cong chia đoạn bằng `Tessellate`; nối ở hai
  đầu bằng `ElementsAtJoin(0/1)` (bỏ id của chính nó; lỗi API thì coi như đã nối để không báo nhầm).
- Phần tử đặt: tường và FamilyInstance thuộc nhóm mô hình; điểm đặt hoặc hai đầu đường định vị, điểm giữa `Evaluate(0.5)`.
- Cửa: `OST_Doors`, `OST_Windows`, `FamilyInstance.Host`. Phòng: `OST_Rooms`. Cảnh báo: `Document.GetWarnings` lọc hai mã.
- Mọi hàm dùng có ở cả bốn đời (đối chiếu XML của bốn gói Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0), nên không cần
  `RevitCompat.Nc5.cs` và không có `#if`. Đổi đơn vị chỉ qua `RevitUnitConverter`.

### Test (`tests/AIchatREVIT.Tests/`)

- `Tools/FakeRevit.Nc5.cs`: Revit giả cho năm hàm đọc (nối đầu tường: đầu nằm trong 1 mm của tường khác cùng tầng, trừ khi
  phần tử đặt `nc5.joinDisallowed`; danh sách cảnh báo `Nc5Warnings` test tự điền); hàm dựng nhanh `Nc5AddWall`,
  `Nc5AddPoint`.
- `Tools/SchemaSamples.Nc5.cs`: mẫu đủ mọi khoá cho test schema chung.
- `Tools/Nc5/Nc5CheckModelTests.cs`: danh mục (chỉ đọc, tên Việt, thứ tự); mô hình sạch ra 0 lỗi; chỉ đọc thật (dấu vân tay
  mô hình không đổi, không commit, không hỏi, có nhật ký); mô hình có đủ bốn loại lỗi; `checks` một phần; ngưỡng khe đúng biên
  (đầu–đầu 0,5 / 1 / 1,5 / 20 / 99,9 / 100 / 100,1 / 100,5 / 500 mm; đầu–mặt bên trừ nửa bề dày); hai đầu quay vào nhau báo
  một lần; tường đã nối, cắt nhau, chạm nhau không báo; khác tầng không báo; khe ở góc báo đúng tường ngắn và `close_at` ở
  góc; đầu tường thò quá góc trong bề dày không báo; trùng (ba cột, tường ngược chiều, gộp cảnh báo Revit); cửa, cửa sổ mái;
  phòng; lọc tầng; `limit` 3 trên 7 vẫn báo tổng 7; 300 × 4 lỗi vẫn dưới `MaxResultChars`; tham số sai; nhóm không có lệnh ghi.
- `Tools/Nc5/Nc5HttpAndRulesTests.cs`: qua HTTP thật (tools/list có `readOnlyHint` và tiêu đề; gọi lệnh thấy khe 20 mm; tên
  loại sai báo lỗi); phần N5 trong tools/list dưới 2500 ký tự; quét `RevitBackend.Nc5.cs` (không Transaction, Delete,
  `.Create`, `#if`, `UnitUtils`, không gọi hàm N1); `Backend.Nc5.cs` chỉ khai năm hàm đọc.
- `NghiemThu/Nc5Tests.cs`: "kiểm lỗi mô hình tầng 1 rồi sửa các tường hở" qua đường thật (khung chat, Claude giả, MCP HTTP,
  cổng an toàn): bốn tường có hai khe 20 và 60 mm, kiểm thấy đủ, sửa bằng `delete_elements` (hỏi một lần) và `create_walls`
  theo `close_at`, kiểm lại ra 0 lỗi; và "nhà vẽ đúng không báo nhầm" (tường, cột, phòng, cửa vẽ bằng các lệnh thật, kiểm ra 0).
- Thử đột biến bằng tay (đổi mã rồi chạy lại, đã trả lại): đổi ngưỡng biên, bỏ trừ nửa bề dày, bỏ kiểm cắt nhau, bỏ cảnh báo
  phòng: test đều đỏ.

### Độ dài `tools/list`

- Phần N5 (`check_model`): **1267 ký tự** (đo `ToDefinition().ToJson()`; trong mảng tính thêm dấu phẩy là 1268).
- Cả `tools/list` qua MCP (kể cả hai lệnh Skill vẽ): **53 202 / 80 000** (sau lượt 1 là 51 916, N5 thêm 1 286). Danh mục lệnh
  Revit riêng: 51 570.

## Đã kiểm thế nào

Trên commit mã cuối, máy Linux:

- `DOTNET_CLI_TELEMETRY_OPTOUT=1 dotnet test tests/AIchatREVIT.Tests -c Release`: **1469/1469** (net10.0; trước N5 là 1422,
  N5 thêm 47).
- `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=<đời>` cho 2024, 2025, 2026, 2027: 0 cảnh báo, 0 lỗi.
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true`: 0 cảnh báo, 0 lỗi (net48, net8.0, net10.0).
- `git diff --stat 4902a3a`: chỉ file N5 mới và một dòng trong `ToolGroups.cs`.
- CI Windows: run `48400890267` lượt 2 xanh trên `f1fbf48` (mục "CI").

## Con số chờ chủ dự án duyệt

Mọi số ở `src/AIchatREVIT.Tools.Core/ToolLimits.Nc5.cs`.

| Số | Giá trị | Ở đâu, khách thấy gì | Vì sao đề xuất |
| --- | --- | --- | --- |
| `WallGapMaxMm` (số 22) | 100 mm | Đầu tường hở cách tường khác từ trên 1 mm tới 100 mm (tính cả 100) thì báo "tường hở"; xa hơn coi là cố ý, không báo | Cột "Đề xuất" mục 6 kế hoạch |
| `DuplicateToleranceMm` (số 23) | 1 mm | Hai phần tử cùng loại, cùng tầng, cách nhau dưới 1 mm thì báo trùng | Cột "Đề xuất" (bằng sai số điểm đang dùng) |
| `MaxFindingsPerCheck` (số 24) | 100 | Mỗi loại lỗi liệt kê tối đa 100 dòng (mặc định và trần của `limit`); vẫn báo tổng | Cột "Đề xuất" |

Cận dưới của tường hở dùng lại `PointToleranceMm` (1 mm, đã có từ trước, không phải số mới).

## Quyết định tự chọn

1. **Câu "có thể cố ý" viết tiếng Anh** ("May be intentional (doorway, passage)") vì mô tả và kết quả lệnh cho Claude đọc
   viết tiếng Anh (quy tắc kỹ thuật); Claude kể lại cho khách bằng tiếng Việt. Đổi lại được: một chuỗi trong `CheckTools.cs`.
2. **Cách đo khe:** tới đường định vị của tường kia, trừ nửa bề dày khi đầu tường chạm mặt bên; tới đầu mút thì giữ nguyên.
   Lý do: đầu tường vẽ đúng chạm mặt tường kia, nên khe thật là tới mặt tường, không phải tới tim.
3. **`close_at`** là giao điểm của đường tường hở kéo dài với tường kia (không phải điểm gần nhất), để Claude vẽ lại tường
   giữ đúng hướng. Kế hoạch không ghi; thêm vì nghiệm thu "rồi sửa các tường hở" cần biết kéo tới đâu.
4. **Hai đầu hở quay vào nhau** chỉ báo một dòng: giữ dòng có `close_at` nằm trên đường tường kia; cả hai hoặc không cái
   nào thì giữ id nhỏ hơn. Ở góc chữ L hở, dòng giữ lại là tường cần kéo dài tới góc.
5. **Đường định vị đã gặp nhau** (cắt nhau, hoặc một đầu nằm trên đường kia trong sai số) thì không báo, kể cả khi Revit
   không ghi là nối: đó là tường thò hoặc chạm, không phải hở.
6. **Đầu tường bị cấm nối** (Disallow Join) mà gần tường khác vẫn báo; khách tự quyết là cố ý hay không.
7. **`limit` mặc định = 100** (bằng trần), không thêm `offset`: lệnh kiểm lỗi nên báo đủ; muốn ít hơn thì lọc `level` hoặc
   `checks`. Không có `offset` để giữ mô tả gọn (ngân sách `tools/list`).
8. **Kết quả chia đều ký tự cho từng loại**: mỗi loại tối đa `(MaxResultChars − 2000) / số loại` ký tự, cắt bớt dòng nếu vượt
   và ghi `note`, để một loại nhiều lỗi không đẩy mất loại khác.
9. **Phòng chưa đặt mà không có tầng** chỉ hiện khi không lọc `level` (lọc tầng thì phòng đó không thuộc tầng nào).
10. **Cửa sổ trên mái** vẫn báo (chủ không phải tường) nhưng thêm "May be intentional (skylight on a roof)."
11. **Biên số thực:** cả hai biên khe cộng `1e-6` mm (hằng số nội bộ `ThresholdSlackMm`), để 100 mm đúng biên không bị số
    thực làm lệch.
12. **Lỗi API khi đọc nối đầu tường** thì coi như đã nối (không báo), vì báo nhầm tệ hơn bỏ sót một chỗ.

## Sửa ngoài file của đợt

Không có. Chỉ một dòng `CheckTools.Group,` dưới `// nc5:` trong `src/AIchatREVIT.Tools.Core/ToolGroups.cs` (chỗ giữ của đợt).

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (máy Linux, không có Revit): mọi hành vi chỉ thử trên Revit giả. Checklist
  `docs/checklist-nc5.md` cho chủ dự án thử.
- Thời gian chạy trên mô hình lớn (lệnh chạy trên luồng chính của Revit): phải đo trên Revit thật; nếu chậm, lọc theo tầng.
- `LocationCurve.ElementsAtJoin` có trả cả chính tường đó không: mã đã bỏ id của chính nó cho chắc, chưa xác nhận trên Revit.
- Cách Revit đặt cảnh báo `DuplicateInstances` và `RoomNotEnclosed` (id phần tử nào được kèm) chỉ đối chiếu theo tài liệu API.
- Trong Revit, xoá tường chủ thì cửa bị xoá theo, nên "cửa không trên tường" khó tạo bằng cách xoá tường; checklist dùng cách
  khác (họ cửa không cần chủ, cửa sổ trên mái).
- CI Windows đã xanh (lượt chạy lại); lượt đầu bị huỷ vì test Skill vẽ net48 treo, không thuộc N5.

## Ghi chú cho bước gộp G2 và test

- `README.md` (bảng lệnh), `docs/tong-quan.md`, `build.ps1` (chép `checklist-nc5.md` cùng các checklist khác) và
  `docs/viet-skill-ve.md` (nhắc lệnh `check_model` cho người viết skill) chưa sửa vì brief cấm; bước gộp làm.
- Bước khép K2 có thể gom hàm đọc phòng của N5 (`Nc5ListRooms`) với hàm của N1.
- `tools/list` sau N5: 53 202 / 80 000; N4 và N6 cộng thêm phần của họ, bước gộp đo lại (`NcGop1Tests`,
  `ToolListSnapshotTests`).
- Bước test nên thử thêm: tường cong hở, tường xếp chồng, mô hình có nhiều tầng cùng tên gần giống, phần tử trùng thuộc nhóm
  khác loại (không được báo).

## Thời gian

Khoảng 3–4 giờ (ước lượng, không có đồng hồ chính xác; không xem được số token). Tốn nhất: thiết kế và sửa cách đo khe tường
(góc, tường thò, hai đầu quay vào nhau) và các test biên.
