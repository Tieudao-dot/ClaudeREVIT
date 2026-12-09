# Bàn giao: test đợt nâng cấp N1 (xoay, lật đối xứng, lỗ mở, phòng)

Nhánh `rvt/nc1-test`, tách từ `cb2fdcd` (cuối bước gộp G1, `rvt/nc-gop-1`); gộp `origin/rvt/quy-tac-lam-viec` không đổi gì
(đã có sẵn). Agent làm bước này là agent mới, chưa viết N1. Máy làm việc: Linux trên cloud, .NET SDK 10.0.405 theo
`global.json`; không có Windows, không có Revit, không chạy Claude Code thật. Hai agent khác test N2, N3 cùng lúc trên nhánh
riêng; bước này chỉ sửa file của N1.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Nhận việc, chạy lại test gốc | `cb2fdcd` | 1274/1274 (net10.0) |
| Rà mã, thử lách, sửa 3 lỗi, thêm test, cấy 16 lỗi, checklist, bàn giao | `8c450a9` (**commit mã cuối**) | 1287/1287 (net10.0, thêm 13 test); bốn đời Revit build 0 cảnh báo, 0 lỗi; `-p:AllTestFrameworks=true` 0 cảnh báo, 0 lỗi |
| Ghi kết quả CI (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã |

Bị ngắt giữa chừng thì: `git log` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Build và test" rồi làm tiếp từ mốc dở.

### CI

- Lần 1, run `48344782831` trên `8c450a9` (**commit mã cuối**): **xanh** ngay lần đầu, 0/3 lượt sửa theo CI. Đọc log job
  "Build và test (Windows)": build bốn đời Revit 0 cảnh báo, 0 lỗi; test net48, net8.0, net10.0 đều **1287/1287**; thử cài,
  cài đè, gỡ, cài lại `RESULT: all checks passed.`; chụp ảnh giao diện exit=0, 32 ảnh. Không gặp treo ở net48.
- Commit cuối của nhánh là commit ghi kết quả CI, chỉ sửa tài liệu (CI bỏ qua `docs/**`).

## Đã kiểm

### 1. Rà mã đối chiếu kế hoạch (mục N1, quy ước chung mục 4)

| Điểm | Kết quả |
| --- | --- |
| 5 lệnh có trong `tools/list`, đúng cờ đọc / ghi, tên tiếng Việt | Đạt (`Nc1CatalogTests`, `NcGop1Tests`) |
| Đơn vị qua `IUnitConverter`: mm, độ, m² | Đạt. Góc đổi bằng `Quantity.Angle`; diện tích phòng và lỗ mở bằng `Quantity.Area` (bản thật `UnitTypeId.SquareMeters`); không nhân chia hệ số tay. Không có `UnitUtils` trong file N1 |
| Lệnh ghi đi `ToolContext.Write` → workshared → cổng → một Transaction `AIchatREVIT: <lệnh>`; lỗi thì rollback | Đạt, trừ ba chỗ sửa ở mục "Lỗi" |
| Nhận danh sách có trần (`ToolLimits.Nc1.cs`) | Đạt: 500 / 100 / 200 phần tử; trần lấy từ `ToolLimits` |
| Số phần tử khai cho cổng | Xoay, lật tại chỗ: phần tử chọn + phần tử đi theo (cửa trên tường). Lật giữ bản gốc: số bản sao kể cả phần tử đi theo. Lỗ mở: số lỗ. Phòng: số phòng. Đúng bảng kế hoạch; bản giả kiểm "khai bằng số tạo ra" (`Gd4AttackTests`) |
| Không có tham số confirm / force / skip | Đạt (`SafetyBypassTests` gom mẫu N1) |
| Lỗi tiếng Anh có gợi ý; chữ khách thấy tiếng Việt | Đạt (tên lệnh, câu trong hộp xác nhận tiếng Việt) |
| Trả về giá trị thực | Đạt: vị trí sau khi xoay / lật, id bản sao, diện tích / chu vi phòng do Revit tính, kích thước lỗ tường Revit đọc lại. Diện tích đường bao lỗ sàn / shaft tính từ đường bao đã gửi (Revit không có ô diện tích cho lỗ) |
| Khác biệt giữa các đời | Không có; không cần `RevitCompat.Nc1.cs`, không `#if` |
| Tên hàm Revit API | Đối chiếu `RevitAPI.xml` của bốn gói Nice3point (2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0): `ElementTransformUtils.RotateElements` / `MirrorElements` / `CanMirrorElements`, `Plane.CreateByNormalAndOrigin`, ba dạng `NewOpening`, `NewRoom(Level, UV)`, `Document.GetRoomAtPoint`, `SpatialElement.Area` / `Perimeter` / `Number`, `Grid.IsCurved` / `Curve`, `Wall.IsStackedWall`, `Opening.IsRectBoundary` / `BoundaryRect` / `Host`, `FamilyInstance.Host`, `HostObject`, `Element.ViewSpecific` / `Pinned` / `GetDependentElements`, `Level.ProjectElevation`, các `BuiltInParameter` dùng tới: **có đủ ở cả bốn đời** |

Đọc thêm trong tài liệu Revit API (XML): `MirrorElements(…, mirrorCopies=false)` "trả danh sách rỗng"; `NewRoom(Level, UV)`
"regenerate tài liệu kể cả ở chế độ regenerate tay" (nên đọc `Area` ngay sau đó là đúng); `GetRoomAtPoint` chỉ dò phòng ở
phase cuối của dự án (đã ghi ở "Chưa kiểm được" của `nc1.md`).

### 2. Thử lách giới hạn

Trên Revit giả, cổng an toàn thật (`Nc1KiemLaiTests.cs` và các test có sẵn của N1):

- tham số biên: góc −361°, "NaN" (chữ), ±360°, danh sách rỗng, toạ độ 1e30, `keep_original` sai kiểu, bề rộng âm, chiều cao
  1e300, `sill_mm` âm, `offset_mm` âm, lỗ vượt chiều dài tường, lỗ 2 × 2 mm, shaft cùng tầng chân / đỉnh, tên phòng có ký tự
  điều khiển, tầng không có, `limit` 0, `offset` âm: **đều bị từ chối, mô hình không đổi, không hỏi khách**;
- id không có, id là loại / tầng / cột (sai loại cho lỗ sàn, lỗ tường): từ chối, gợi ý lệnh đúng;
- danh sách quá trần, khoá thừa: từ chối (test có sẵn `LimitsCannotBeBypassed…`);
- phần tử người khác giữ: tường được xoay, **cửa trên tường** được xoay theo, **tường chủ** của cửa được chọn riêng — xem lỗi 1;
- nhiều lệnh dưới ngưỡng trong một lượt: 30 bản lật rồi 21 shaft = 51 > 50 thì lệnh thứ hai bị hỏi, hộp hỏi ghi 30 phần tử
  trước đó, bấm Không thì mô hình không đổi (thêm cho mirror và lỗ mở; xoay và phòng đã có test);
- tài liệu chỉ đọc, family editor, đang trong lệnh khác: đi chung đường `RevitTransactions` / `ToolContext.Write`, các test
  chung (`SafetyBypassTests`, `Gd4AttackTests`) chạy cả bốn mẫu ghi của N1; trên Revit thật chưa thử được;
- `list_rooms` với `offset` quá tổng: trả 0 dòng, không có câu "trang sau".

## Lỗi tìm được và cách sửa (lời thường)

| # | Lỗi | Ảnh hưởng | Sửa |
| --- | --- | --- | --- |
| 1 | Chọn **riêng một cửa** (không chọn tường) rồi xoay hoặc lật: lệnh chỉ hỏi quyền sửa cái cửa, **không hỏi quyền sửa tường chủ**. Revit thật đổi cả lỗ cắt trên tường đó; lật giữ bản gốc thì đặt cửa bản sao lên chính tường đó. Lật giữ bản gốc trước đây không kiểm workshared gì cả | File làm việc nhóm: tường người khác đang giữ thì Revit từ chối lúc ghi (sau khi có thể đã hỏi khách), thay vì báo trước rõ ràng như mọi lệnh khác | Thêm `IRevitBackend.Nc1HostsOf` (tường / sàn / mái / trần chủ của phần tử gắn chủ; tầng của phần tử đặt theo tầng không tính). Xoay và lật tại chỗ kiểm phần tử bị đổi + phần tử đi theo + tường chủ; lật giữ bản gốc kiểm tường chủ. Tường chủ không cộng vào số phần tử trong hộp hỏi (xem "Quyết định tự chọn") |
| 2 | Lật **không giữ bản gốc**: lớp Revit bỏ qua danh sách phần tử mới Revit trả về. Nếu Revit lại tạo bản sao (tài liệu nói không, nhưng kế hoạch nêu rủi ro), lệnh vẫn báo "đã lật", để lại bản sao ngoài ý mà cổng không đếm | Có thể sinh phần tử khách không xin, không qua hộp hỏi | `RevitWriter.Nc1Mirror` trả đúng danh sách Revit báo cho cả hai chế độ, và tự rollback nếu phần tử gốc mất (Revit thay bằng phần tử mới). Lớp lệnh (`TransformTools`) thấy danh sách khác rỗng ở chế độ lật tại chỗ thì ném lỗi trong Transaction: **rollback cả lệnh**, báo Claude gọi lại với `keep_original=true` nếu muốn bản sao |
| 3 | Điểm Đ7 (phòng ở vùng hở thì từ chối cả lệnh) chỉ nằm ở lớp Revit (`RevitWriter.Nc1.cs`) và bản giả, lớp lệnh không tự giữ: lớp Revit sót thì phòng diện tích 0 lọt qua mà test không bắt | Rủi ro thấp nhưng không có test nào giữ quy tắc này ở lớp chạy được không cần Revit | `RoomTools`: phòng Revit trả về có diện tích 0 thì ném lỗi trong Transaction, rollback cả lệnh, báo điểm hở. Revit giả thêm chế độ `Nc1SilentOpenRooms` (tạo phòng diện tích 0 không báo lỗi, như Revit thật có thể làm) để thử |

Ngoài ba lỗi trên không tìm thấy lỗi nào khác trong mã N1.

## Test thêm

`tests/AIchatREVIT.Tests/Tools/Nc1/Nc1KiemLaiTests.cs` (13 test):

- `Rotate_WallWhoseDoorIsOwnedByAnotherUser_IsRefusedBeforeAskingOrWriting`;
- `DoorAlone_WhoseHostWallIsOwnedByAnotherUser_IsRefused_BecauseRevitChangesTheWallToo` (3 trường hợp: xoay, lật tại chỗ, lật
  giữ bản gốc) — lỗi 1;
- `Rotate_AColumn_DoesNotAskForItsLevel_OnlyForHostObjects` (tầng do người khác giữ không chặn xoay cột);
- `MirrorInPlace_WhenRevitCopiesInstead_RollsBackTheWholeCommand_ModelUnchanged` — lỗi 2;
  `MirrorInPlace_KeepsTheSameIds_AndCreatesNothing` (lật tại chỗ tường có cửa: số phần tử không đổi, cửa vẫn trên tường cũ,
  khai 2 phần tử);
- `CreateRooms_RevitSilentlyMakesAnOpenRoom_TheCommandStillRollsBackEverything` — lỗi 3;
- `CustomerFacingNumbers_MatchTheApprovalTable` (giữ 6 số của bảng duyệt: đổi số phải có chủ ý);
- `MirrorCopies_AndOpenings_SplitIntoSmallCalls_AreCountedTogether_InOneTurn`;
- `WallOpening_WithoutSill_StartsAtTheWallBase`, `BoundaryValues_AreRefused_ModelUnchanged`,
  `ListRooms_OffsetPastTheEnd_ReturnsNoRows_AndNoNextPageNote`.

Revit giả (`FakeRevit.Nc1.cs`): thêm `Nc1HostsOf`, cờ `nc1.mirrorCopiesAnyway`, chế độ `Nc1SilentOpenRooms`.

## Cấy lỗi

Mỗi lỗi cấy riêng vào mã N1, chạy nhóm test N1 + `Gd4AttackTests` + `SafetyBypassTests` + `SafetyPolicyTests` + `NcGop1Tests`
(141 test), rồi trả lại mã. Kịch bản: `nc1t-mutate.py` trong thư mục nháp của phiên (không commit).

| # | Lỗi cấy | Bắt được? | Test bắt |
| --- | --- | --- | --- |
| M1 | Không đếm phần tử đi theo (cửa) | Có | 2 test có sẵn + 2 test mới |
| M2 | Lật tại chỗ không kiểm workshared | Có | `Mirror_AboutAGridByName…ChecksOwnership` + test mới |
| M3 | Bỏ kiểm bản sao ngoài ý khi lật tại chỗ | Có | **chỉ test mới** |
| M4 | Bỏ tường chủ khỏi kiểm workshared | Có | **chỉ test mới** |
| M5 | Diện tích phòng đổi như chiều dài (sai m²) | Có | 5 test (kể cả nghiệm thu) |
| M6 | Bỏ kiểm "điểm đã có phòng" trước khi hỏi | Có | `CreateRooms_PointInAnExistingRoom…` |
| M7 | Lỗ mở không kiểm workshared phần tử chủ | Có | 2 test có sẵn |
| M8 | Bỏ kiểm lỗ vượt chiều dài tường | Có | test có sẵn + test mới |
| M9 | Đảo chiều góc xoay | Có | 4 test (kể cả nghiệm thu) |
| M10 | Lỗ mở khai số phần tử chủ thay cho số lỗ | Có | 5 test (kể cả `Gd4AttackTests`, `NcGop1Tests`) |
| M11 | Phòng diện tích 0 không rollback ở lớp lệnh | Có | **chỉ test mới** |
| M12 | Phòng diện tích 0 coi là "kín" | Có | `ListRooms_Reports…` |
| M13 | Nới trần số phòng 200 → 2 000 | Có | `ListLimits_ComeFromToolLimits` + test mới |
| M14 | Lật giữ bản gốc không đếm phần tử đi theo | Có | `Mirror_WallWithADoor…` |
| M15 | Bỏ kiểm phần tử bị ghim khi xoay | Có | `Rotate_RefusesPinned…` |
| M16 | Tâm xoay mặc định lấy góc khung bao | Có | `Rotate_WithoutCenter…` |

16/16 bị bắt; M3, M4, M11 chỉ test mới bắt (chính là ba lỗi đã sửa). Chưa cấy được vào phần gọi Revit API thật
(`RevitWriter.Nc1.cs`, `RevitBackend.Nc1.cs`, ví dụ pháp tuyến mặt phẳng lật sai) vì không có Revit: phần này chỉ kiểm bằng
đọc mã và checklist.

## Build và test

- `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024` / `2025` / `2026` / `2027` (`-p:EnableWindowsTargeting=true`):
  0 lỗi, 0 cảnh báo.
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true`: 0 lỗi, 0 cảnh báo (net48, net8.0, net10.0).
- `dotnet test tests/AIchatREVIT.Tests -c Release`: **1287/1287** (net10.0; 1274 cũ không đổi kỳ vọng + 13 mới).

## Con số chờ chủ dự án duyệt

Không có số mới. Sáu số của N1 giữ nguyên như `docs/ban-giao/nc1.md` (500 / tâm khung bao / 100 / 50 mm / 200 / giữ bản gốc);
test `CustomerFacingNumbers_MatchTheApprovalTable` giữ chúng khớp bảng.

## Quyết định tự chọn

1. **Tường chủ chỉ kiểm workshared, không cộng vào số phần tử trong hộp hỏi.** Khách chọn một cửa thì hộp hỏi vẫn ghi "1 phần
   tử", giống cách lệnh xoá và lệnh dời đang đếm; tường bị đổi ở mức lỗ cắt, không phải "một phần tử nữa bị xoay". Đổi lại
   được bằng cách cộng `Nc1HostsOf` vào số đếm.
2. **Chỉ tính tường / sàn / mái / trần là phần tử chủ** (Revit `HostObject`). `FamilyInstance.Host` của cột, đồ đạc đặt theo
   tầng là chính tầng; tầng thường do nhóm "Shared Levels and Grids" giữ, kiểm tầng sẽ chặn oan.
3. **Lật giữ bản gốc vẫn không đối chiếu số bản sao Revit báo với số đã khai.** Revit có thể trả thêm phần tử nội bộ (vd nét
   phác của sàn) và làm hỏng lệnh oan; `copy_elements` có sẵn cũng làm vậy. Thay vào đó checklist N1 bước 7 mục 3, 4 nhờ chủ
   dự án so số thật trên Revit; nếu Revit tạo nhiều hơn số khai thì thêm kiểm tra này.
4. **Lật tại chỗ mà Revit báo phần tử mới thì rollback**, không "chấp nhận và báo id mới": khách không xin bản sao, cổng chưa
   đếm chúng.

## Sửa ngoài file của đợt

Không có. File đã sửa (đều của N1): `src/AIchatREVIT.Tools.Core/Backend.Nc1.cs`, `Groups/TransformTools.cs`,
`Groups/RoomTools.cs`, `src/AIchatREVIT.Tools/RevitBackend.Nc1.cs`, `RevitWriter.Nc1.cs`,
`tests/AIchatREVIT.Tests/Tools/FakeRevit.Nc1.cs`, `tests/AIchatREVIT.Tests/Tools/Nc1/Nc1KiemLaiTests.cs` (mới),
`docs/checklist-nc1.md`, file này.

## Lỗi ngoài phạm vi (cho bước khép K1)

- **`move_elements`, `copy_elements`, `delete_elements` (file chung `src/AIchatREVIT.Tools.Core/ElementTools.cs`) có cùng lỗ
  hổng như lỗi 1:** chọn riêng một cửa rồi dời / xoá thì chỉ kiểm workshared cái cửa, không kiểm tường chủ mà Revit sẽ sửa lỗ
  cắt. Không sửa vì là file chung; cách sửa gợi ý: dùng `IRevitBackend.Nc1HostsOf` (đã có sau bước này) hoặc chuyển hàm đó
  thành hàm chung khi khép lượt.
- Không thấy lỗi nào ở file của N2, N3 khi chạy chung.

## Chưa kiểm được

- **Chưa chạy trên Revit thật.** Ba chỗ sửa ở lớp Revit (`Nc1HostsOf`, kiểm phần tử gốc còn sau khi lật tại chỗ) chỉ biên
  dịch bốn đời và đọc mã. Checklist `docs/checklist-nc1.md` thêm **bước 7** (6 mục): lật / xoay một cửa riêng, số bản sao
  khi lật giữ bản gốc, workshared tường chủ và shaft cắt sàn người khác giữ (cần file trung tâm, tuỳ chọn).
- **Shaft xuyên tầng không kiểm workshared các sàn bị cắt** (không biết trước sàn nào bị cắt mà không dựng hình học). Chưa biết
  Revit có đòi quyền sửa các sàn đó không: checklist bước 7 mục 6.
- Các điểm "chưa kiểm được" của `nc1.md` (mirror cửa đi theo, `NewRoom` vùng hở, lỗ tường có base offset, phòng nhiều phase,
  diện tích so với Properties) vẫn còn.

## Thời gian

Khoảng 1,5 giờ; phần tốn nhất là chạy 16 lượt cấy lỗi (mỗi lượt build lại và chạy 141 test). Không thấy số token chính xác.
