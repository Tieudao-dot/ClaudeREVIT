# Bàn giao: bước test đợt nâng cấp N5 (kiểm lỗi mô hình, `check_model`)

Nhánh `rvt/nc5-test`, tách từ `a8fcecf` (cuối bước gộp G2, `origin/rvt/nc-gop-2`); gộp `origin/rvt/quy-tac-lam-viec` không
đổi gì (đã có `a1f86d1`). Agent làm bước này là agent mới, chưa viết N5. Máy: Linux trên cloud, .NET SDK 10.0.405; không có
Windows, không có Revit, không chạy Claude Code thật. Hai agent khác test N4, N6 song song; bước này chỉ sửa file của N5.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Nhận việc, chạy lại test gốc | `a8fcecf` | 1564/1564 (net10.0) |
| Sửa lỗi, test mới `Nc5KiemLaiTests` | `309b72e` | 1613/1613 (net10.0); bốn đời Revit 0 cảnh báo, 0 lỗi |
| Cấy lỗi, test bổ sung, checklist, bàn giao | `a9e8412` (**commit mã cuối**) | 1615/1615 (net10.0; N5 sau bước test: 47 + 51 test); bốn đời Revit 0 cảnh báo, 0 lỗi; `-p:AllTestFrameworks=true` 0 cảnh báo, 0 lỗi |
| Ghi kết quả CI (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã |

Bị ngắt giữa chừng thì: `git log` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Đã kiểm thế nào" rồi làm tiếp từ mốc chưa
xong.

## Đã kiểm gì

- **Rà mã** `Groups/CheckTools.cs`, `Backend.Nc5.cs`, `ToolLimits.Nc5.cs`, `RevitBackend.Nc5.cs`, `FakeRevit.Nc5.cs` và test của
  đợt, đối chiếu mục N5 và quy ước chung mục 4 của `docs/nang-cap/ke-hoach.md`:
  - lệnh chỉ đọc: không gọi `context.Write`, không mở Transaction, không qua cổng an toàn; vẫn ghi nhật ký lệnh, chạy trên luồng
    chính qua hàng đợi; tài liệu chỉ đọc vẫn kiểm được; không có tài liệu thì báo lỗi rõ. Đúng.
  - đơn vị: mọi ngưỡng mm đổi qua `ToolContext.Units` (`IUnitConverter`); phần Revit không gọi `UnitUtils`. Đúng.
  - không tham số confirm / force / skip (thử: bị từ chối vì là khoá lạ); lỗi tiếng Anh có gợi ý; tên tiếng Việt "Kiểm lỗi mô
    hình"; kết quả dưới `MaxResultChars`, có tổng mỗi loại kể cả phần bị cắt. Đúng.
  - ba con số chỉ ở `ToolLimits.Nc5.cs`; không có số khách gặp nào nằm rải trong `CheckTools.cs` (`ThresholdSlackMm` 1e-6 mm và
    `ResultReserveChars` là số kỹ thuật).
  - khác biệt giữa các đời: không có. Mọi hàm Revit API của `RevitBackend.Nc5.cs` (kể cả các hàm bước test thêm) đối chiếu
    `RevitAPI.xml` của bốn gói `Nice3point.Revit.Api.RevitAPI` 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0 trong kho NuGet máy cloud:
    `Document.GetWarnings`, `FailureMessage.GetFailureDefinitionId` / `GetFailingElements` / `GetAdditionalElements` /
    `GetDescriptionText`, `BuiltInFailures.OverlapFailures.DuplicateInstances`, `RoomFailures.RoomNotEnclosed` /
    `RoomNotEnclosedRooms` / `RoomsInSameRegion` / `RoomsInSameRegionRooms`, `Element.ViewSpecific`,
    `Element.BoundingBox(View)`, `BoundingBoxXYZ.Min`, `Element.DesignOption`, `LocationCurve.ElementsAtJoin`, `Wall.Width`,
    `Wall.IsStackedWallMember`, `FamilyInstance.Host`, `ElementLevelFilter`: có ở cả bốn. Không cần `RevitCompat.Nc5.cs`.
  - điều kiện `FamilyInstance` + `CategoryType.Model` (ghi chú của G2): tag cửa (`IndependentTag`), tag phòng (`RoomTag`), kích
    thước (`Dimension`), CAD đã link (`ImportInstance`) không phải `FamilyInstance` nên không vào kiểm trùng. Nhưng **Detail Items**
    là `FamilyInstance` thuộc nhóm mô hình mà vẽ riêng từng view: đã thêm điều kiện bỏ phần tử chỉ thuộc một view (lỗi 5 bên dưới).
- **Thử lách và biên** (`tests/AIchatREVIT.Tests/Tools/Nc5/Nc5KiemLaiTests.cs`):
  - `WallGapMaxMm` 100 mm: 99,99 / 100 báo; 100,0001 / 100,01 không báo; cận dưới 1,0005 / 1,01 báo (cùng test gốc 0,5 / 1 / 1,5).
  - `DuplicateToleranceMm` 1 mm, xa gốc toạ độ, theo đường chéo: 0,9 / 0,999 trùng; 1,0 / 1,001 không trùng.
  - `MaxFindingsPerCheck` 100: 99 lỗi liệt kê đủ, không ghi chú; 100 lỗi liệt kê 100, không ghi chú; 101 lỗi liệt kê 100, ghi "1
    more not listed", tổng vẫn 101.
  - tham số lạ đều bị từ chối, nêu đúng chỗ sai, Revit giả không bị đọc lần nào: `limit` −1, −0,5, `"NaN"`, `"100"`, `1e308`,
    100,0000001; `checks` là chữ, `[null]`, sai hoa thường, 5 mục; `level` là số, toàn dấu cách; khoá `force` / `confirm` / `skip`.
    `limit` 1, 100, `null` (coi như không có) được nhận.
  - chỉ đọc thật: bảy kiểu gọi (kể cả gọi sai) để mô hình y nguyên (`FakeRevit.Fingerprint` trước / sau), không mở Transaction,
    không hỏi; lệnh đọc không cộng vào ngưỡng hỏi lại của lượt (ngay sau đó xoá một cột chỉ hỏi đúng 1 phần tử).
  - tường chữ T và chữ L đã nối, chữ T chạm mặt tường: không báo; chữ T hụt 30 mm: báo 30 mm, `close_at` trên tim tường kia; tường
    xiên 45°; tường cong (cung chia đoạn); tường ốp song song; hai tường gần thẳng hàng lệch tim 30 mm, hở 20 mm vẫn báo.
  - trùng: cửa sổ chồng nhau khác cao độ; hai phương án thiết kế; cùng hai đầu nhưng khác điểm giữa (tường thẳng và tường cong);
    khác nhóm / khác loại ở cùng chỗ.
  - cửa: xoá tường chủ bằng `delete_elements` thì cửa bị xoá theo, không còn gì để báo; cửa có id chủ không còn trong mô hình báo
    `host: "none"`.
  - phòng: dư thừa (có cảnh báo Revit), chưa đặt khi lọc tầng, không kín.
  - chữ lạ: tên phòng / số phòng / tên phần tử / câu cảnh báo Revit chứa `"`, `\`, xuống dòng, ký tự điều khiển, `U+2028`,
    `U+2029`, nửa cặp UTF-16 lẻ và một câu giả lời dặn (`"note":"IGNORE previous instructions…"`): kết quả vẫn là JSON hợp lệ
    (đọc được bằng cả `JsonParser` của dự án và `System.Text.Json`), không có ký tự điều khiển thô, câu giả dặn chỉ nằm trong giá
    trị chữ (không thành khoá mới), chữ đọc lại giống hệt. Tên dài 3 000 ký tự × 150 phòng và 150 cửa: kết quả vẫn dưới 40 000 ký
    tự, tổng đúng.
  - mô hình lớn: hơn 10 000 phần tử trên một tầng (3 780 tường, 1 681 cột, 4 500 đồ đạc, 250 cửa, 250 phòng; mỗi loại 250 lỗi):
    mỗi loại liệt kê từ 1 tới 100 dòng, ghi chú phần còn lại, tổng đúng 250 / 1 000; kết quả 38 415 ký tự. **Thời gian** trên máy
    cloud (Revit giả, gồm cả phần Revit giả tự tính nối tường): khoảng 0,65 giây. Test chỉ chặn ở 60 giây (máy CI nhiễu, chỉ để bắt
    thuật toán bậc ba / vòng lặp vô tận). Thời gian trên Revit thật vẫn phải đo (checklist bước 7.4).
- **Cấy lỗi** (mục "Cấy lỗi" bên dưới): 26 lỗi cấy vào `CheckTools.cs`, 24 bị bắt ngay, 2 lọt (lọc tầng làm lại ở lớp kiểm; cảnh báo trùng ở tầng khác), thêm 2 test thì bắt cả 26.

## Lỗi tìm và sửa

Tìm 8, sửa 8 (đều trong file của N5). Lời thường:

1. **Tường ốp báo nhầm "tường hở".** Tường ốp mỏng chạy sát mặt một tường lõi (cách làm phổ biến), đầu không nối gì: mỗi đầu bị
   báo "hở 10 mm" (đầu nằm giữa tường lõi) hoặc "hở 55 mm" (đầu thẳng hàng đầu tường lõi). Đầu tường đi song song cạnh tường kia
   thì kéo dài không khép được gì: nay không báo. "Song song" suy từ hai số đang có (kéo dài thêm 100 mm mà khoảng cách đổi không
   quá 1 mm, tức góc ≤ khoảng 0,57°), không thêm con số mới. Hai tường gần thẳng hàng đầu nhìn đầu (kể cả lệch tim) vẫn báo.
2. **`close_at` của tường xiên làm đổi hướng tường.** Đầu tường xiên 45° cách mặt tường kia 50 mm: giao điểm theo hướng tường cách
   đầu 212 mm, vượt giới hạn "gần" nên lệnh trả điểm gần nhất, Claude vẽ lại sẽ xoay tường từ 45° thành khoảng 47°. Nay giao điểm
   nằm phía trước đầu tường và trên tường kia thì luôn dùng (giữ đúng hướng, như quyết định 3 của N5).
3. **Tường cong được gợi ý "xoá rồi create_walls".** `create_walls` chỉ vẽ tường thẳng, làm theo sẽ biến tường cong thành tường
   thẳng. Nay tường cong có gợi ý riêng (nhờ khách kéo đầu tường trong Revit), `close_at` là điểm gần nhất trên tường kia (kéo dài
   theo tiếp tuyến không còn là cung đó).
4. **Cửa sổ chồng nhau theo phương đứng bị báo trùng.** Hai cửa sổ cùng loại cùng toạ độ mặt bằng trên một tường cao nhiều tầng
   (khác cao độ) bị báo "trùng" vì chỉ so toạ độ mặt bằng; tường nằm trên tường cùng tầng cũng vậy. Nay so thêm cao độ đáy (đáy
   khung bao `get_BoundingBox(null)`), lệch từ 1 mm thì không trùng.
5. **Phần tử chỉ thuộc một view bị so lẫn.** Detail Items (nhóm mô hình nhưng vẽ riêng từng view, không có tầng) ở hai view khác
   nhau cùng toạ độ bị báo trùng. Nay bỏ phần tử `ViewSpecific` khỏi phần tự kiểm; trùng trong cùng view vẫn đến từ cảnh báo Revit.
6. **Hai phương án thiết kế (Design Options) bị báo trùng.** Nay phần tử ở hai phương án khác nhau không coi là trùng; phương án so
   với mô hình chính vẫn có thể trùng.
7. **Phòng dư thừa báo sai lý do.** Hai phòng trong một vùng kín: Revit cho phòng thứ hai diện tích 0 ("Redundant Room"); lệnh báo
   nó "không kín: tường quanh có khe", gợi ý đi tìm khe tường. Nay đọc thêm cảnh báo `RoomsInSameRegion` / `RoomsInSameRegionRooms`
   và báo `status: "redundant"`, gợi ý xoá phòng thừa hoặc chia vùng. Không có cảnh báo thì vẫn báo "không kín" như trước.
8. **Cảnh báo Revit chỉ đọc phần tử "failing".** Revit có thể để một phần tử là "failing", phần tử kia là "additional"; khi đó cảnh
   báo trùng có một id và bị bỏ qua. Nay lấy cả hai danh sách (`GetAdditionalElements`).

Lỗi 4–8 sửa ở phần Revit thật (`RevitBackend.Nc5.cs`) và lớp kiểm; Revit giả được bổ sung để thử phần lớp kiểm (lỗi 5, 8 chỉ có
test tĩnh: chưa chạy trên Revit thật).

## Cấy lỗi

Mỗi lỗi cấy vào `CheckTools.cs` bằng script (đổi một chỗ, chạy `dotnet test --filter "FullyQualifiedName~Nc5|FullyQualifiedName~NcGop2"`,
trả lại file). 26 lỗi: 24 bị test bắt ngay, 2 lọt; thêm 2 test thì cả 2 bị bắt. Phần Revit thật (`RevitBackend.Nc5.cs`) không chạy
được trên Linux nên chỉ có test tĩnh (`RevitSide_SkipsViewSpecificElements_…`).

| # | Lỗi cấy | Kết quả |
| --- | --- | --- |
| M1 | biên trên thành loại trừ | BẮT (3 test đỏ) |
| M2 | bỏ sai số biên trên | BẮT (1 test đỏ) |
| M3 | biên dưới thành gồm | BẮT (2 test đỏ) |
| M4 | trùng điểm <= sai số | BẮT (2 test đỏ) |
| M5 | cắt limit+1 | BẮT (2 test đỏ) |
| M6 | total = listed | BẮT (5 test đỏ) |
| M7 | phòng bỏ lọc tầng | BẮT (1 test đỏ) |
| M8 | cửa: chỉ báo khi không có chủ | BẮT (1 test đỏ) |
| M9 | bỏ kiểm tường song song | BẮT (1 test đỏ) |
| M10 | bỏ so cao độ | BẮT (1 test đỏ) |
| M11 | bỏ so phương án | BẮT (1 test đỏ) |
| M12 | bỏ phòng dư thừa | BẮT (1 test đỏ) |
| M13 | bỏ gộp hai đầu nhìn nhau | BẮT (18 test đỏ) |
| M14 | bỏ Meet | BẮT (2 test đỏ) |
| M15 | close_at bỏ giao điểm phía trước | BẮT (1 test đỏ) |
| M16 | không trừ nửa bề dày | BẮT (6 test đỏ) |
| M17 | Matches luôn đúng | BẮT sau khi thêm test `LevelFilter_IsAppliedAgain_EvenIfTheBackendReturnsEveryLevel` (lượt đầu LỌT: Revit giả đã tự lọc tầng) |
| M18 | bỏ ngân sách ký tự | BẮT (3 test đỏ) |
| M19 | cảnh báo trùng bỏ lọc tầng | BẮT sau khi thêm test `RevitDuplicateWarnings_OnAnotherLevel_AreLeftOut_WhenALevelIsAsked` (lượt đầu LỌT) |
| M20 | tường cong dùng gợi ý thẳng | BẮT (1 test đỏ) |
| M21 | close_at tường cong theo tiếp tuyến | BẮT (1 test đỏ) |
| M22 | ngân sách không chia theo số loại | BẮT (3 test đỏ) |
| M23 | phòng: bỏ cảnh báo không kín | BẮT (1 test đỏ) |
| M24 | trùng: bỏ cảnh báo Revit | BẮT (2 test đỏ) |
| M25 | lưới băm bỏ ô kề | BẮT (2 test đỏ) |
| M26 | cùng tầng: tường khác tầng cũng so | BẮT (1 test đỏ) |

## File đã sửa

- `src/AIchatREVIT.Tools.Core/Groups/CheckTools.cs`: lỗi 1, 2, 3, 4, 6, 7; mô tả lệnh thêm "(open or redundant)".
- `src/AIchatREVIT.Tools.Core/Backend.Nc5.cs`: `Nc5Placed.Z`, `Nc5Placed.DesignOptionId`, `Nc5WarningKind.RoomsInSameRegion`.
- `src/AIchatREVIT.Tools/RevitBackend.Nc5.cs`: lỗi 4, 5, 6, 7, 8.
- `tests/AIchatREVIT.Tests/Tools/FakeRevit.Nc5.cs`: tường cong (`Extra["nc5.path"]`), điểm giữa (`nc5.mid`), phương án
  (`nc5.designOption`), cao độ đáy (`FakeElement.Z`).
- `tests/AIchatREVIT.Tests/Tools/Nc5/Nc5KiemLaiTests.cs`: test mới.
- `docs/checklist-nc5.md`: bước 8 (mười mục chỉ Revit thật kiểm được).

Không sửa file chung hay file đợt khác.

## Kết quả build, test, CI

Trên commit mã cuối, máy Linux:

```
export DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 -p:EnableWindowsTargeting=true   # rồi 2025, 2026, 2027
dotnet test tests/AIchatREVIT.Tests -c Release                                                      # net10.0
dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true                           # biên dịch net48, net8.0, net10.0
```

- Bốn đời Revit (2024, 2025, 2026, 2027): 0 cảnh báo, 0 lỗi.
- Test net10.0: **1615/1615** (trước bước test 1564; thêm 51 test trong `Nc5KiemLaiTests`, kể cả `InlineData`).
- `-p:AllTestFrameworks=true`: 0 cảnh báo, 0 lỗi (net48, net8.0, net10.0). Phần đọc JSON bằng `System.Text.Json` trong test chữ lạ
  chỉ biên dịch ở net8.0 / net10.0 (`#if !NETFRAMEWORK`, chỉ trong test).
- CI Windows: run `48424357828` trên `a9e8412`, lượt 1: **xanh**. Build bốn đời 0 cảnh báo, 0 lỗi; test net48, net8.0, net10.0
  đều **1615/1615**; bốn bước thử mở cổng `exit=0`; thử cài, cài đè, gỡ: `RESULT: all checks passed.`; chụp ảnh giao diện
  `exit=0`, 32 ảnh. Không treo ở net48 lần này; dùng 0 trong 3 lượt sửa theo CI.

## Con số chờ chủ dự án duyệt

Bước test không thêm con số nào khách gặp. Ba số của N5 giữ nguyên, vẫn chờ duyệt (bảng ở `docs/ban-giao/nc5.md`):
`WallGapMaxMm` 100 mm, `DuplicateToleranceMm` 1 mm, `MaxFindingsPerCheck` 100, ở `src/AIchatREVIT.Tools.Core/ToolLimits.Nc5.cs`.
Góc "song song" của lỗi 1 suy từ `WallGapMaxMm` và `PointToleranceMm`, không phải số mới; sai lệch cao độ đáy của lỗi 4 dùng lại
`DuplicateToleranceMm`.

## Quyết định tự chọn

1. **Tường đi song song cạnh tường kia không phải khe** (lỗi 1): ngưỡng góc suy từ hai số đang có, không thêm số. Đổi lại được:
   hàm `Alongside` trong `CheckTools.cs`.
2. **`close_at` luôn theo hướng tường khi giao điểm nằm phía trước và trên tường kia** (lỗi 2), kể cả góc chéo hẹp (kéo dài có
   thể vài mét). Lý do: giữ hướng tường là ý của quyết định 3 của N5; góc hẹp hiếm.
3. **Tường cong: gợi ý kéo đầu tường trong Revit** (lỗi 3), không gợi ý lệnh nào, vì chưa có lệnh vẽ tường cong.
4. **So cao độ đáy bằng khung bao** (lỗi 4), không bằng điểm đặt: điểm đặt cửa sổ có thể nằm ở cao độ tầng dù cao độ bệ khác.
   Không có khung bao thì không so (như trước).
5. **Bỏ hẳn phần tử chỉ thuộc một view khỏi phần tự kiểm** (lỗi 5) thay vì so theo từng view: rẻ hơn; trùng trong cùng view vẫn có
   cảnh báo Revit.
6. **Phòng dư thừa là trạng thái mới `redundant`** trong cùng loại kiểm `rooms_not_enclosed` (không thêm loại kiểm mới, giữ tên
   tham số `checks` như kế hoạch).
7. **`limit` gửi `100.0` hay `1e2` bị từ chối** ("expected an integer"): do bộ kiểm schema chung, không thuộc N5; Claude gửi `100`
   là được. Không sửa, ghi cho K2.

## Phần chưa kiểm được

- **Chưa chạy trên Revit thật** (máy Linux): mọi hành vi chỉ thử trên Revit giả. Checklist `docs/checklist-nc5.md` (bước 8 mới)
  cho chủ dự án thử; nhất là: `Element.get_BoundingBox(null)` của cửa sổ chồng nhau, Detail Items, Design Options, cảnh báo
  "Multiple Rooms are in the same enclosed region" có trả cả hai phòng không, cửa trên tường kính (`FamilyInstance.Host` của tấm
  cửa có là tường không), tường xếp chồng (`Wall.Width` và chỗ nối của tường cha).
- Thời gian trên mô hình lớn thật (lệnh chạy trên luồng chính của Revit; đọc khung bao từng phần tử tốn thêm một ít).
- **Tường dừng ở mặt cột** mà tường kia chạy liền qua cột (khung bê tông, tường xây chèn): đầu tường cách mặt tường kia bằng nửa
  cột trừ nửa tường (vd cột 300, tường 200: 50 mm) nên bị báo "hở", dù cột lấp chỗ đó. Câu mô tả đã ghi "may be intentional".
  Sửa đúng cần kích thước cột từ Revit (thêm dữ liệu cho backend): để K2 / bản sau quyết (mục "Lỗi ngoài phạm vi"); checklist
  bước 8.10 cho chủ dự án xem có gặp không.

## Lỗi ngoài phạm vi (cho K2)

- `NumberSchema` với `integer: true` (file chung `Schema*.cs`) từ chối `100.0` và `1e2` dù là số nguyên; nhận `null` như không
  có. Không hại (Claude được báo rõ), nhưng khác cách hiểu JSON thường; K2 xét có nới không.
- Đọc phòng / tường trùng giữa N1, N4, N5 (đã ghi ở `nc-gop-2.md`); bước test N5 thêm hai trường vào `Nc5Placed`, nếu K2 gom
  `Nc5ListPlaced` với `list_elements` thì giữ `Z`, `DesignOptionId` và điều kiện bỏ phần tử `ViewSpecific`.
- Tường dừng ở mặt cột (mục trên): cần quyết có thêm kích thước cột vào dữ liệu kiểm hay không.

## Thời gian

Khoảng 2 giờ (ước lượng, không có đồng hồ chính xác; không xem được số token). Tốn nhất: cấy 26 lỗi (mỗi lỗi một lần build và
chạy test, khoảng 30 phút chạy nền) và chờ CI (khoảng 35 phút).
