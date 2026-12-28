# Bàn giao bước test LV1-L3 "Nhìn 3D"

Nhánh `rvt/lv1-l3-nhin-3d-test`, tách từ `385fa33` (tip `rvt/lv1-l3-nhin-3d`; mã `2a76e31`, test và tài liệu `766c95d`). Soạn 11/12/2026 bởi agent test (chưa viết hay test phần nào của luồng này).
**Chưa chạy trên Revit thật, chưa thử Claude Code thật** (cloud không có Revit, cấm `claude -p`).

## Kết luận một dòng

**ĐẠT.** Không có lỗi nặng hay vừa. Tìm 1 lỗi nhẹ (số không hữu hạn lọt qua hàm tính máy ảnh phối cảnh; không tới được từ lệnh nhưng đã chặn) và 2 lỗ hổng test (đã thêm test). CI xanh ngay lần đầu, không phải chạy lại job.

## Build và test

| Việc | Kết quả |
| --- | --- |
| Build add-in bốn đời (`-p:RevitVersion=2024` … `2027`), trước và sau khi sửa | 0 cảnh báo, 0 lỗi mỗi đời |
| `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0, cloud) | **3 357 / 3 357** (3 330 cũ + 27 mới) |
| `-p:AllTestFrameworks=true` (biên dịch net48, net8.0, net10.0) | 0 lỗi |

### CI (commit `a5bc56b`, run `48720796620`)
Thành công ngay lượt đầu (không dùng lượt sửa theo CI, không chạy lại job): `Total tests: 3357 / Passed: 3357` ở cả ba nền (net48, net8.0, net10.0);
Node `# pass 146`, `# fail 0`; `RESULT: all checks passed.` (kiểm gói và thử cài); `== UI snapshot exit=0 images=68`. Bộ cài chưa ký (không có chứng thư, như mọi lượt).
Các commit sau chỉ sửa tài liệu (file này, checklist), CI bỏ qua.

## Đã kiểm gì

1. **Luật ảnh view không bị nới.** Hỏi MỘT lần cho cả lệnh `angles` (hộp ghi `3D: top, front, …`); tối đa 5 ảnh mỗi lượt, tính cộng dồn qua nhiều lời gọi, **kể cả trộn ảnh một view và nhiều góc** (test mới: 3 ảnh một view rồi xin 3 góc bị báo lỗi "chỉ còn 2 ảnh" trước khi hỏi); câu trả lời "tới khi đóng Revit" bỏ hỏi nhưng không bỏ trần 5; "Không" / không hỏi được / công tắc tắt thì không ảnh nào, không mở Transaction; hỏng ở góc đầu thì không đếm ảnh nào; hỏng ở góc giữa thì giữ ảnh đã chụp, ghi `stopped`; ảnh không vào nhật ký (test cũ). Không có tham số nào bỏ được câu hỏi hay cổng (test quét mọi tên tham số của bốn lệnh).
2. **View 3D tạm luôn huỷ.** Revit giả: sau lỗi giữa chừng, mô hình (`Fingerprint`), danh sách view, số bước Ctrl+Z và thư mục tạm đều như trước; mọi Transaction chụp mang phạm vi `ExportTemporaryTransaction`. Lớp Revit thật: đọc mã `RevitTransactions.RunTransaction(temporary: true)` (rollback cả khi thành công, cả khi lỗi) và thêm **test tĩnh** (xem "Lỗ hổng test") để việc chụp góc chỉ đi qua phạm vi đó, `RevitWriter.Lv1L3.cs` không có `Delete`, `new Transaction`, `Commit`, `UnitUtils`, `#if`.
3. **`set_view_3d`** đi qua `ToolContext.Write` và cổng an toàn (mẫu trong `WriteToolSamples`, `PreviewGateTests` chạy mọi mẫu nên Xem trước chặn nó), một phần tử, view do người khác giữ bị từ chối kèm tên người giữ, view khoá bị từ chối, view template ghi `skipped` chứ không lỗi, ẩn cả 14 nhóm rồi hiện lại không làm mất phần tử nào, tên view có xuống dòng không phá hộp hỏi.
4. **Test cũ bị sửa** (xem bảng riêng bên dưới): không cái nào bị làm yếu.
5. **Con số khách gặp** chỉ ở `ToolLimits.Lv1L3.cs` (`TheNumbers_AreAllInToolLimits` đỏ khi đổi 4 → 5 góc); khớp bảng "Con số chờ chủ dự án duyệt" của `lv1-l3.md`. Không đổi con số nào. Đơn vị mm đi qua `context.Units` (`Mm`); chỉ `RevitUnitConverter` gọi `UnitUtils` (test tĩnh).
6. **Hình học máy ảnh ở biên** (test mới): mắt trùng đích, mắt cách đích 99,9 mm (từ chối) và đúng 100 mm (cho), nhìn thẳng xuống / lên và gần thẳng đứng (nghiêng 1e-12 … 100: hướng lên luôn đơn vị và vuông góc), hộp suy biến (một điểm, 1e-9, 1e9), NaN / vô cực / 1e308 (xem lỗi nhẹ), toạ độ vượt giới hạn, `1e999`, chuỗi, `null`, mảng sai độ dài; hộp cắt đảo góc (tự xếp lại), phẳng, hai tầng cùng cao độ, lề âm / quá lớn, 0 / âm / 201 id, hai khoá lạ; `hide` rỗng, 15 phần tử, nhóm lạ, trùng (gộp); `angles` rỗng, 5 góc, góc lạ, trùng (gộp), `max_size_px` ngoài khoảng; `inspect_element` thiếu id, 0, âm, 1,5, chuỗi, `null`, `1e999`, thừa khoá, mảng, id lạ, id của Level / view, phần tử không có hình (không hộp bao), danh sách nối / cắt / vật liệu quá trần (kèm tổng), kết quả luôn JSON hợp lệ dưới `MaxResultChars`.
7. **Trần chữ** (đo lại bằng `Lv10NenTests.ThreeBudgets_…`): nạp hết (công tắc tắt) **84 083 ≤ 110 000**; công tắc bật: tổng 78 041, nạp sẵn **12 166 ≤ 24 000** (9 lệnh lõi, không đổi so với trước L3); lời dặn **1 341 ≤ 4 096**; mọi mô tả lệnh ≤ 4 096. Cả hai lệnh mới có trong `OnDemandTools.Instructions` (test mới và `Instructions_NameEveryTool_AndNoGhostTool`). Công tắc TẮT: chỉ thêm hai lệnh và các tham số mới của `get_view_image`, `create_views`; `tools/list` qua HTTP thật có Bearer đã được kiểm ở kịch bản nghiệm thu của luồng (`Scenario_BuildAHouse_…OverRealHttp`) và ở `Lv10NenTestTests`.
8. **Khác biệt giữa các đời**: không có `#if` ở file L3 (test tĩnh mới); build bốn đời 0 cảnh báo; chữ ký API Revit đã được thread triển khai đối chiếu `RevitAPI.xml`, tớ không có Revit để kiểm lại ngoài việc biên dịch bốn đời.

## Soát từng test cũ bị sửa (`git diff 96c2406..385fa33 -- <file>`)

| File | Sửa | Nhận xét |
| --- | --- | --- |
| `Gop/Dot2Tests.cs` | `36` → `36 + Lv1Registry.Writes` | Vẫn đòi mọi lệnh ghi có mẫu và đếm đúng 36 lệnh ghi của hai đợt cũ (lệnh ghi thừa ở nhóm cũ làm số đếm lệch; tớ không cấy riêng trường hợp này, đọc mã). Lệnh thừa trong nhóm `lv1-…` không bắt được bằng số đếm này (số đếm tự gồm nó); nhóm đó được giữ bởi `TheL3Group_HasExactlyItsTwoTools` (mới) và các test mẫu / lược đồ (lệnh thừa phải có mẫu và lược đồ) |
| `Gop/MGopATests.cs`, `MGopBTests.cs` | cộng `Lv1Registry.Count` vào số lệnh; bỏ nhóm `lv1-…` khỏi phép "nằm cuối"; đổi `registered` sau phép so thứ tự đầy đủ | Phép so thứ tự đầy đủ `registered.Concat(skill) == names` giữ nguyên **trước** khi đổi biến, nên thứ tự toàn bộ vẫn được kiểm; hai nhóm của đợt 2 vẫn phải nằm cuối phần trước LV1 |
| `Gop/MtTests.cs`, `NghiemThu/NcTongTests.cs` | `50`, `12`, `36` cộng phần LV1 | Cùng ý như trên; `Reads` + `Writes` = `Count` |
| `Gop/NcGop4Tests.cs` | `dot2` gồm cả nhóm `lv1-…`; `35` giữ nguyên | Vẫn khẳng định đúng 35 lệnh của hai làn đợt 1 |
| `Tools/M0/M0StaticTests.cs` | thêm `RevitBackend.Lv1L3.cs` vào danh sách được dùng `ExportTemporaryTransaction` | Mở rộng danh sách cho phép đúng một file; **lỗ hổng:** danh sách chỉ cho phép dùng, không ép file đó phải dùng đúng phạm vi: đã thêm test tĩnh ép (cấy "WriteScope.Normal" trước đó không bị bắt) |
| `Tools/Nc0/Nc0ChoCamTests.cs`, `Nc0KiemLaiTests.cs` | nhận chỗ giữ `// lv1-<luồng>:` | Mười lăm chỗ giữ cũ vẫn phải đúng thứ tự và đúng số lượng (`slots.Take(15)`); chỗ giữ sau đó bắt buộc bắt đầu `lv1-`; chỗ giữ và nhóm của mỗi lệnh vẫn phải khớp tên nhóm |
| `Tools/Nc6/Nc6ViewImageTests.cs`, `SchemaSamples.Nc6.cs` | danh sách tham số `get_view_image` có `angles`, `level`, `hide` | Vẫn so đúng từng tên tham số theo thứ tự |
| `Tools/ToolBehaviorTests.cs` | mẫu `inspect_element` ở tài liệu chỉ đọc phải trả lỗi "does not exist" thay vì thành công | Chỉ nới cho đúng lệnh đó, kèm kiểm văn bản lỗi; các lệnh đọc khác vẫn phải thành công |

Cấy thử: thêm lệnh (trùng tên) vào nhóm L3, bỏ từng lệnh khỏi nhóm L3, `Lv1Registry.Count` cộng sai: đều làm test đỏ (bảng cấy lỗi, các dòng 20, 21, 25, 26). Chưa cấy riêng "thêm lệnh khác tên vào nhóm cũ".

## Bảng cấy lỗi (chạy trong bản sao của repo, bộ test lọc 480 test gồm tĩnh, an toàn, ảnh, nạp theo nhu cầu, đếm lệnh)

| # | Lỗi cấy | Kết quả | Test bắt |
| --- | --- | --- | --- |
| 1 | Bỏ `CountImage()` ở lệnh `angles` (không cộng dồn ảnh) | bắt (7) | `FourAngles_…`, `TooManyAnglesForTheRest…`, `SingleViewPictures_AndAngles_…` |
| 2 | Trần ảnh mỗi lượt 5 → 6 | bắt (4) | `TheNumbers_AreAllInToolLimits`, `UntilRevitCloses_…` |
| 3 | Không dọn thư mục ảnh tạm | bắt (6) | `AFailureInTheMiddle_…`, `ExportError_…DeleteTheTempFolder…` |
| 4 | Chụp góc dùng Transaction thường (giữ view tạm) | **không bắt lúc đầu** (Revit giả không phân biệt); đã thêm test tĩnh, nay bắt (1) | `TheRealRevitLayer_TakesAngleShotsOnlyInside…` (mới) |
| 5 | `set_view_3d` bỏ qua `ToolContext.Write` | bắt (9) | `EveryWriteTool_AsksTheGateExactlyOnce…`, `…InPreview…`, `GateThatAlwaysRefuses…` |
| 6 | Việc ẩn nhóm gọi `Delete` | bắt (2) | `SafetyBypassTests.EveryDeleteInTheRevitLayer…` |
| 7 | `angles` cho 5 góc | bắt (3) | `AnglesRules_AreChecked`, `TheNumbers_…` |
| 8 | Sửa view có sẵn không lọc loại 3D | bắt (1) | `ExistingView_ByNameOrId_…WrongKindIsRefused` |
| 9 | Toạ độ Z không đổi từ mm | bắt (5) | `Perspective_…`, `SectionBox_ByCorners_…` |
| 10 | Mắt trùng đích không báo lỗi | bắt (1) | `EyeAndTarget_GiveTheDirection_AndRefuseTheSamePoint` |
| 11 | Bỏ hỏi khi chỉ xin một góc | bắt (5) | `CannotAsk_AndTurnedOff_…`, `ThisTime_AsksAgain…` |
| 12 | Bỏ kiểm "còn bao nhiêu ảnh" trước khi hỏi | bắt (2) | `TooManyAnglesFor…`, `SingleViewPictures_AndAngles_…` |
| 13 | Hướng lên không đổi sang Y khi nhìn thẳng | bắt (5) | `EveryAngle_…`, `LookingAlmostStraight…` |
| 14 | Bỏ cắt danh sách nối ở lớp lệnh `inspect_element` | **không bắt, mã tương đương:** cả Revit thật lẫn giả đã tự cắt ở 30 (lớp lệnh cắt lần hai); hành vi giống hệt | không cần |
| 15 | Góc trùng không gộp | bắt (1) | `AnglesRules_AreChecked` |
| 16 | Lỗi giữa chừng không giữ ảnh đã chụp | bắt (2) | `AFailureAfterSomePictures_…` |
| 17 | `create_views` bỏ đặt góc | bắt (1) | `CreateViews_ThreeD_WithAnAngle_…` |
| 18 | Bỏ `inspect_element` khỏi lời dặn nạp theo nhu cầu | bắt (2) | `Instructions_NameEveryTool_AndNoGhostTool` |
| 19 | Hộp cắt bỏ kiểm phẳng | bắt (3) | `SectionBox_Mistakes_…`, `…ZeroVolume…` |
| 20 | `Lv1Registry.Count` cộng sai | bắt (4) | bốn test `ToolsList_…` |
| 21 | Thêm một lệnh (trùng tên) vào nhóm L3 | bắt (336: tên lệnh trùng làm hỏng khởi tạo, nên chỉ chứng minh "đỏ", không chứng minh test nào) | gần như mọi test |
| 22 | Bỏ chặn số không hữu hạn ở máy ảnh phối cảnh | bắt (4) | `EyeAndTarget_WithNonFiniteOrOverflowingNumbers_…` (mới) |
| 25 | Bỏ `inspect_element` khỏi nhóm L3 | bắt (14) | `Docs_StateTheRealNumberOfRevitCommands`, `EveryGatheredSample_…` |
| 26 | Bỏ `set_view_3d` khỏi nhóm L3 | bắt (39) | rất nhiều |
| 27 | Bỏ trần vật liệu của `inspect_element` | bắt (2) | `Inspect_EveryListIsCutAtItsLimit_…` (mới) |
| 28 | Bỏ trần danh sách cắt / bị cắt | bắt (1) | `Inspect_EveryListIsCutAtItsLimit_…` (mới) |

**Tổng cấy 25** (không tính lần 21 chỉ chứng minh "đỏ" và một lần kiểm chứng không đổi gì): **bắt 24**, 1 tương đương (14); 1 lỗi (4) không bắt lúc đầu và đã thêm test cho bắt. Cấy chạy trong bản sao thư mục, thư mục làm việc chính chỉ chứa mã gốc và test của tớ.

## Lỗi tìm thấy

| Mức | Điều | Xử lý |
| --- | --- | --- |
| Nhẹ | `View3DAngles.FromEyeAndTarget` không từ chối NaN, vô cực hay số tràn (hiệu hai toạ độ cực lớn): trả máy ảnh toàn NaN. Lệnh `set_view_3d` không tới được đây vì lược đồ giới hạn toạ độ ±`MaxCoordinateMm` và JSON không có NaN, nhưng hàm công cộng vẫn sai | Sửa (thêm kiểm hữu hạn, ném `ToolException`); test `EyeAndTarget_WithNonFiniteOrOverflowingNumbers_…` |
| Nhẹ (lỗ hổng test) | Không test nào ép việc chụp góc ở lớp Revit thật dùng Transaction tạm luôn huỷ (Revit giả không phân biệt phạm vi); đổi sang Transaction thường vẫn xanh | Thêm test tĩnh `TheRealRevitLayer_TakesAngleShotsOnlyInside…` |
| Nhẹ (lỗ hổng test) | Không test nào chứng minh trần danh sách cắt / vật liệu của `inspect_element` và việc trộn ảnh một view với nhiều góc | Thêm test (xem trên) |
| Nhẹ (còn lại, không sửa) | Hộp hỏi ảnh chỉ nói `3D: iso_ne, top, …`, chưa nói số ảnh; ghi từ thread triển khai (LV1-AT đang đổi cách hỏi) | Bước gộp nên cho thẻ nêu số ảnh |
| Nhẹ (còn lại, không sửa) | `get_view_image angles` trên tài liệu chỉ đọc: hộp hỏi hiện ra trước, rồi việc chụp mới báo lỗi (cần Transaction tạm); không ảnh nào bị tính. Chưa kiểm được trên Revit thật (checklist L3.5b) | Ghi nhận |
| Nhẹ (ghi chú) | Lệnh `angles` là lệnh đọc nên không đi qua cổng "Xem trước" (chụp trong Transaction tạm luôn huỷ, mô hình không đổi); cùng cách với `get_view_image` cũ | Ghi nhận; checklist L3.5b có mục xem lại |
| Nhẹ (ghi chú) | Hộp cắt có hai góc đảo (min > max) được tự xếp lại thay vì từ chối | Chủ ý; thêm test khoá hành vi |

Không có lỗi nặng hay vừa. Không đổi con số khách gặp, không đổi hành vi nào ngoài lỗi nhẹ đầu tiên.

## Phần chưa kiểm được

- **Chưa chạy trên Revit thật, chưa thử Claude Code thật.** Rủi ro lớn nhất vẫn như thread triển khai ghi: `Document.ExportImage` khi Transaction tạm còn mở và view 3D vừa dựng chưa commit (ảnh có thể trống hoặc Revit từ chối; lỗi được bắt và báo kèm đường dự phòng `set_view_3d create:true` rồi `get_view_image view=…`).
- Hướng camera thật (`iso_*`, `front`…) và hướng lên khi nhìn xuống; ánh xạ `ViewOrientation3D(eye, up, forward)`; `SetCategoryHidden` / `CanCategoryBeHidden` với view template, lan can, cột; `View3D.IsLocked`; thể tích và mặt của family lồng, `JoinGeometryUtils.IsCuttingElementInJoin`, hộp cắt đã xoay (hai góc gần đúng), hộp bao phần tử xiên (hộp theo trục).
- Việc view khoá và view template bị từ chối chỉ kiểm bằng Revit giả (mã Revit thật kiểm `IsLocked` ở `RevitWriter.Lv1L3.cs`, không có test chạy được ngoài Revit).
- Nhìn bằng mắt ảnh thật (độ sáng, khung hình, view có Detail Level thấp), kích thước PNG thực.
- Test chạy thật chỉ trên net10.0 ở cloud; net48 và net8.0 chạy thật ở CI Windows (đạt 3 357 mỗi nền).

## Checklist thử tay

Đã soát `docs/checklist-lv1.md` mục "Luồng L3" (L3.1 … L3.6): đủ cho việc cơ bản. Thêm mục **L3.5b "Bước test LV1-L3 thêm"** (bảy bước): trộn ảnh một view với nhiều góc trong một lượt; "tới khi đóng Revit" không bỏ trần 5 ảnh; view do người khác giữ; tài liệu chỉ đọc; chế độ Xem trước; phối cảnh nhìn thẳng xuống; hộp cắt đảo góc.

## Tệp thêm / sửa

- `src/AIchatREVIT.Tools.Core/View3DGeometry.cs` (chặn số không hữu hạn, 9 dòng).
- `tests/AIchatREVIT.Tests/Tools/Lv1/LvL3TestTests.cs` (mới, 27 test).
- `docs/checklist-lv1.md` (thêm L3.5b), `docs/ban-giao/lv1-l3-test.md` (file này).

## Thời gian
Khoảng 2 giờ 30 phút; tốn nhất: hơn 25 lần cấy lỗi (mỗi lần dựng lại và chạy 480 test) và chờ CI Windows (khoảng 17 phút). Không đo được số token chính xác.
