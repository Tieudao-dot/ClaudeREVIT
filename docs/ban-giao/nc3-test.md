# Bàn giao: test độc lập đợt nâng cấp N3 (view, sheet, bảng thống kê)

Nhánh `rvt/nc3-test`, tách từ `origin/rvt/nc-gop-1` tại `cb2fdcd` (cuối bước gộp G1); gộp `origin/rvt/quy-tac-lam-viec`: không
đổi gì (đã có `290e327`). Agent làm bước này là agent mới, chưa viết N3. Máy làm việc: Linux trên cloud, .NET SDK 10.0.405 theo
`global.json`; không có Windows, không có Revit, không chạy Claude Code thật. Hai agent khác test N1, N2 cùng lúc trên nhánh
riêng; bước này chỉ sửa file của N3.

Việc: test độc lập bốn lệnh `list_views`, `create_views`, `create_sheets`, `create_schedule` theo mục N3 và quy ước chung mục 4
của `docs/nang-cap/ke-hoach.md`; thử lách giới hạn; cấy lỗi; sửa lỗi trong file của N3; build bốn đời, toàn bộ test, CI.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Nhận việc, chạy lại test gốc trên `cb2fdcd` | `cb2fdcd` | 1274/1274 (net10.0) |
| Test thử lách, sửa hai lỗi nhỏ, cấy lỗi, checklist, bàn giao | `e13f565` (**commit mã cuối**) | 1353/1353 (net10.0); bốn đời 0 cảnh báo; CI xanh |
| Ghi kết quả CI (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã |

Bị ngắt giữa chừng thì: `git log` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Đã kiểm thế nào" rồi làm tiếp từ mốc
chưa xong.

## Đã kiểm gì

### Rà mã theo "Điều kiện xong" và quy ước chung mục 4

- Bốn lệnh có trong danh mục, đúng nhóm `nc3-view`, `nc3-sheet`, `nc3-schedule`, tên tiếng Việt cho dòng trạng thái, `list_views`
  chỉ đọc (không mở Transaction, không qua cổng, vẫn ghi nhật ký), ba lệnh ghi không khai là lệnh xoá.
- Đơn vị: mọi số đo vào / ra đổi qua `IUnitConverter` (`context.Units.Mm`, `DrawTools.ToInternal`, `context.MmJson`); phần Revit
  không tự nhân chia hệ số; cao độ tính từ `Level.ProjectElevation` (qua `BaseZ`), không dùng `Level.Elevation`.
- Lệnh ghi đi qua `ToolContext.Write` → kiểm workshared (`create_sheets` khai id các view đặt lên sheet) → cổng an toàn → một
  Transaction `AIchatREVIT: <tên lệnh>`; lỗi giữa chừng (Revit từ chối view trống, cột không có, `FailAtWrite`) thì rollback
  cả lệnh. Số phần tử khai cho cổng đúng bằng số phần tử tạo ra (view; sheet + khung view; 1 bảng thống kê): `Gd4AttackTests`
  và test mới kiểm.
- Danh sách có trần ở `ToolLimits.Nc3.cs`; không có tham số kiểu confirm / force / skip; khoá lạ bị từ chối
  (`additionalProperties: false`).
- Lỗi tiếng Anh có gợi ý (gọi `list_views kind=…`, `list_types kind=…`, liệt kê khung tên, liệt kê tên cột thật, "Duplicate
  View"); chữ hộp xác nhận tiếng Việt; kết quả trả giá trị thực (id, tên Revit đặt, kích thước mặt cắt đọc lại từ `CropBox`,
  tâm / cỡ khung view trên giấy, cột Revit đã thêm, số phần tử bảng liệt kê).
- Khác biệt giữa các đời: chỉ ở `RevitCompat.Nc3.cs` (ba hàm vị trí khung view). Đối chiếu lại với `RevitAPI.xml` của gói
  Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0 trong kho NuGet máy cloud (09/12/2026), 36 tên: `ViewPlan.Create`,
  `ViewSection.CreateSection`, `View3D.CreateIsometric` / `SetSectionBox` / `IsSectionBoxActive`, `ViewSheet.Create`,
  `Viewport.Create` / `CanAddViewToSheet` / `SetBoxCenter` / `GetBoxCenter` / `GetBoxOutline` / `SheetId`,
  `ViewSchedule.CreateSchedule` / `IsValidCategoryForSchedule` / `IsTitleblockRevisionSchedule` / `IsInternalKeynoteSchedule`,
  `ScheduleDefinition.GetSchedulableFields` / `AddField` / `AddSortGroupField` / `IsItemized`, `SchedulableField.GetName`,
  `ScheduleSortGroupField(ScheduleFieldId)`, `ScheduleField.FieldId`, `ScheduleSheetInstance.ScheduleId` /
  `IsTitleblockRevisionSchedule`, `Element.OwnerViewId`, `View.GenLevel` / `ViewDirection` / `CropBox` / `Scale`,
  `ViewSheet.SheetNumber`, `BuiltInParameter.VIEWER_BOUND_OFFSET_FAR`, `FilteredElementCollector(doc, viewId)` /
  `GetElementCount`, `ElementMulticategoryFilter(ICollection<BuiltInCategory>)`, `ElementId(BuiltInCategory)`,
  `ElementId.op_Equality`: có đủ ở cả bốn đời. `Viewport.ViewportPositioning` không có ở 2027, `Viewport.ViewPosition` chỉ có
  từ 2026: đúng như bàn giao N3, mã N3 không dùng hai thuộc tính này (test tĩnh chặn).
- Tài liệu `ViewSection.CreateSection` (2027): "view direction của mặt cắt là `sectionBox.Transform.BasisZ`", và
  `View.ViewDirection` là "hướng về người xem". Mã N3 dựng hộp với `BasisZ = hướng đường cắt × Z` (hướng về người xem) và khối
  nhìn ở Z từ -depth tới 0, tức nhìn sang trái đường start → end như mô tả lệnh: khớp tài liệu, nhánh "dựng lại với hộp lật"
  theo đọc tài liệu sẽ không chạy; nó chỉ là lưới an toàn (vẫn cần thử trên Revit thật, checklist bước 3 mục 2–3).

### Chỗ xoá duy nhất ngoài `delete_elements` (mặt cắt tự kiểm hướng nhìn)

`RevitWriter.Nc3.cs` gọi `RevitWriter.Delete` đúng một lần, với `RevitCompat.IdValue(section.Id)`, ngay sau khi chính hàm
`CreateNc3Section` dựng mặt cắt (`Nc3NewSection` → `ViewSection.CreateSection`) và thấy hướng nhìn ngược; cùng Transaction của
lệnh, nên lỗi sau đó vẫn rollback cả lệnh. Biến `section` chỉ được gán từ `Nc3NewSection` (hai lần), hàm này không lấy phần tử có
sẵn (`GetElement`). Vì vậy lời gọi chỉ xoá được view lệnh vừa tạo (và ký hiệu mặt cắt Revit sinh kèm nó), không chạm phần tử
nào có trước; Claude không truyền được id nào vào đây. Cổng: `create_views` vẫn khai là lệnh không xoá, số phần tử khai = số view
(xoá rồi dựng lại không đổi số view còn lại), nên đường này không lách được "xoá luôn hỏi" (không có phần tử có sẵn nào bị xoá).

Trước bước này **không test nào chặn** chỗ đó (cấy lỗi M13 "xoá nhầm id khác" xanh với bộ test cũ: `SafetyBypassTests` chỉ quét
`Document.Delete`, không quét lời gọi `Delete(` của writer). Đã thêm test tĩnh
`Nc3AttackTests.SectionSelfCheck_IsTheOnlyOtherDelete_AndCanOnlyDeleteTheViewItJustCreated`: trong cả project
`src/AIchatREVIT.Tools` chỉ có hai chỗ `Delete(` (định nghĩa trong `RevitWriter.cs`, lời gọi trong `RevitWriter.Nc3.cs`), lời
gọi đúng chữ `Delete(new[] { RevitCompat.IdValue(section.Id) })` nằm đúng chỗ trong `CreateNc3Section`, `section` chỉ gán từ
`Nc3NewSection`, `Nc3NewSection` không đọc phần tử có sẵn, ba file nhóm và `Backend.Nc3.cs` không gọi `Delete`.

### Thử lách giới hạn (`tests/AIchatREVIT.Tests/Tools/Nc3/Nc3AttackTests.cs`, 79 ca)

- 58 lời gọi sai, mỗi lời gọi kiểm: lỗi có gợi ý, mô hình không đổi, không Transaction, không hỏi người dùng. Gồm `limit` 0 /
  âm / thập phân / chuỗi / `1e400`; `offset` âm / `1e300`; `name_contains` rỗng; `kind` sai chữ hoa; `views` rỗng / sai kiểu;
  loại view không tạo được (`ceiling_plan`, `sheet`); `depth_mm` 0 / âm / 100 001 / `1e400`; `height_mm` 0 / âm / `1e12`;
  `top_level` cùng `height_mm`; `level` cho mặt cắt; tầng không có; tầng đáy trên tầng đỉnh, đáy = đỉnh; đường cắt 0,5 mm;
  thiếu `end`; toạ độ `1e15`; khoá mặt cắt cho view 3D; loại view của mặt cắt cho mặt bằng; tên rỗng / ký tự cấm / quá dài /
  trùng khác hoa thường; `sheets` rỗng; `view_ids` rỗng / 0 / âm / thập phân / chuỗi / id không có; số sheet rỗng / toàn dấu
  cách / trùng khác hoa thường / thiếu; tên sheet ký tự cấm; `fields` rỗng / thiếu / `""` / `"   "` / trùng hoa thường / trùng
  sau khi cắt dấu cách / 31 cột; `category` sai; `sort_by` không thuộc `fields`; `itemize` kiểu chuỗi; tên bảng thống kê rỗng.
- `view_ids` là tường, loại khung tên, view đã nằm sheet khác (lỗi nói số sheet và gợi ý Duplicate View), bảng thống kê,
  sheet, view mẫu (không có trong `list_views`, không đặt được); cùng một view hai lần trên một sheet (kể cả chú giải); view
  thường trên hai sheet mới trong một lần gọi; chú giải trên hai sheet mới trong một lần gọi (phải được, xem lỗi 1).
- Khung tên: ba loại mà không chọn thì lỗi nói đúng `sheets[1].title_block`, liệt kê đủ ba, sắp theo chữ, mô hình không đổi.
- Ngưỡng cộng dồn một lượt (gợi ý của G1): 5 sheet × 8 khung view (45) chạy không hỏi, lần sau 1 sheet + 5 khung view (cộng
  dồn 51) thì hỏi, hộp hỏi ghi 6 phần tử, bấm Không thì mô hình không đổi, lượt mới chạy không hỏi; ba lệnh N3 khác nhau trong
  một lượt (20 view + 24 sheet / khung view + 1 bảng thống kê = 45, thêm 6 view = 51 thì hỏi); lời gọi bị từ chối không cộng
  vào tổng của lượt.
- Tài liệu chỉ đọc và family editor: ba lệnh ghi trả đúng câu lỗi, `list_views` vẫn trả lời; một view người khác giữ trong
  ba view của hai sheet: từ chối cả lệnh; sheet thứ hai lỗi thì sheet thứ nhất cũng rollback.
- Mặt cắt nhìn sang trái của start → end ở cả bốn hướng; `bottom_level` không kèm đỉnh thì từ tầng đó tới tầng cao nhất +
  1 000 mm; 20 mặt cắt một lần không hỏi, không đụng tường có sẵn, Ctrl+Z một lần về đúng mô hình trước.
- Hợp đồng `list_views` cho N4 / N6: thứ tự và tên 13 `kind`, đủ mọi giá trị enum, `ParseKind` / `KindName` hai chiều; JSON
  một view (mặt bằng có sheet và đang mở, sheet, mặt cắt) đúng từng ký tự, đúng thứ tự khoá; khoá cấp trên của kết quả; bảng
  "list_views cho đợt sau" trong `docs/ban-giao/nc3.md` có đủ các khoá. Đổi tên khoá thì test này đỏ.
- Đọc trang `list_views` theo `offset` trong `note`: 25 view, trang 7, không trùng, không sót; `offset` quá cuối thì có `note`
  (xem lỗi 2).
- 13 hằng trong `ToolLimits.Nc3.cs` đều có tên trong bảng "Con số chờ chủ dự án duyệt" của `docs/ban-giao/nc3.md` (test đọc
  file mã và bàn giao; thêm số mà quên ghi bảng thì đỏ).

## Lỗi tìm và sửa

| # | Lỗi (lời thường) | Sửa | File |
| --- | --- | --- | --- |
| 1 | Xin đặt **một chú giải lên hai sheet mới trong cùng một yêu cầu** thì bị từ chối ("view chỉ được nằm trên một sheet"), trong khi hai yêu cầu riêng thì được; Revit cho chú giải nằm trên nhiều sheet (Quyết định tự chọn 6 của N3). | Kiểm "một view trên hai sheet" chuyển sang lúc chạy, khi đã biết loại view: chú giải được, view khác vẫn bị từ chối trước khi mở Transaction. Cùng một view hai lần trên một sheet vẫn bị từ chối ngay (kể cả chú giải). Danh sách id khai cho kiểm workshared bỏ trùng. Mô tả `view_ids` thêm "(legends excepted)". | `src/AIchatREVIT.Tools.Core/Groups/SheetTools.cs` |
| 2 | `list_views` với `offset` đã qua hết danh sách trả mảng rỗng **không kèm lời nào**, Claude dễ hiểu nhầm là dự án không có view. | Thêm `note` "offset=… is past the end: there are only N matching views…". Không đổi khoá nào của hợp đồng (chỉ thêm giá trị cho khoá `note` đã có). | `src/AIchatREVIT.Tools.Core/Groups/ViewTools.cs` |
| 3 | Chỗ xoá mặt cắt tự kiểm hướng **không có test nào giữ** (xem mục trên). | Thêm test tĩnh. | `tests/…/Tools/Nc3/Nc3AttackTests.cs` |

Không tìm thấy lỗi về cổng an toàn, đơn vị, Transaction, rollback hay số phần tử khai cho cổng.

## Cấy lỗi

26 lỗi cấy vào mã N3 (mỗi lỗi một lần, chạy nhóm test N3, `NcGop1`, `SafetyBypass`, `Gd4Attack`, `SchemaTests`, `StaticRules`,
rồi trả mã về như cũ; script ở scratchpad, không commit). **Cả 26 bị bắt.** M8, M22, M23 kiểm phần sửa mới; M13 trước bước này
không bị bắt.

| # | Lỗi cấy | Bị bắt bởi |
| --- | --- | --- |
| M1 | `create_views` khai thiếu 1 view cho cổng | `EveryCreateTool_CountsExactly…`, `WriteTools_TellTheGate…`, test cộng dồn mới |
| M2 | `create_sheets` không đếm khung view | 7 test (cổng, ngưỡng 63, cộng dồn) |
| M3 | `create_sheets` không khai view cho kiểm workshared | 3 test (có một test mới) |
| M4 | Bỏ kiểm cột lặp | test cũ và mới |
| M5 | `looking_toward` ngược dấu | test cũ, nghiệm thu, test bốn hướng mới |
| M6 | Mặt cắt mặc định bắt đầu từ tầng cao nhất | test cũ, nghiệm thu |
| M7 | Cho đặt bảng thống kê lên sheet | test cũ và mới |
| M8 | Chú giải không được lên hai sheet trong một lần | test mới |
| M9 | Nhiều khung tên thì tự lấy cái đầu | test cũ và mới |
| M10 | Lọc tên không xét số sheet | test cũ |
| M11 | Xếp view quên khoảng hở | test cũ |
| M12 | View quá cao vẫn báo vừa khổ | test cũ |
| M13 | Mặt cắt xoá nhầm id khác (id loại view) | **chỉ test tĩnh mới** |
| M14 | View 3D nhận khoá của mặt cắt | test cũ và mới |
| M15 | Tên trùng xét mọi loại view | test cũ |
| M16 | `list_views` bỏ `limit` | 3 test (có hợp đồng mới) |
| M17 | Bảng thống kê không itemize vẫn có `rows` | test cũ |
| M18 | Bỏ kiểm tên bảng thống kê trùng | test cũ |
| M19 | Bỏ kiểm số sheet đã có | test cũ |
| M20 | Bỏ kiểm view đã nằm sheet khác | test cũ và mới |
| M21 | Hộp cắt 3D tầng trên cùng cao 0 | test cũ |
| M22 | `offset` quá cuối không nói | test mới |
| M23 | Cùng view hai lần trên một sheet được nhận | test mới |
| M24 | Không có khung tên thì lỗi thay vì sheet trống | test cũ |
| M25 | `list_views` không sắp theo loại | test cũ |
| M26 | Mặt cắt bỏ kiểm đỉnh trên đáy | test cũ và mới |

## Đã kiểm thế nào

```
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 -p:EnableWindowsTargeting=true   # rồi 2025, 2026, 2027
dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true
dotnet test tests/AIchatREVIT.Tests -c Release                                                      # net10.0
```

Kết quả trên máy cloud (commit mã của bước này): xem mục "Kết quả build và test" cuối file.

## Con số chờ chủ dự án duyệt

Bước này **không thêm số nào**. Kiểm lại: 13 hằng của `ToolLimits.Nc3.cs` (6 số theo kế hoạch số 12–17: `MaxViews` 20,
`SectionDepthMm` 5 000, `SectionMarginMm` 1 000, `MaxSheets` 20, `MaxViewsPerSheet` 8, `MaxScheduleFields` 30; 6 số mới của N3:
`DefaultListViews` 100, `MaxListViews` 200, `MaxSectionDepthMm` 100 000, `SheetMarginMm` 20, `SheetViewGapMm` 10, khổ không
khung tên `SheetWidthMm` × `SheetHeightMm` = 841 × 594) đều nằm trong bảng "Con số chờ chủ dự án duyệt" của
`docs/ban-giao/nc3.md`; test `EveryNumberInToolLimitsNc3_IsInTheApprovalTableOfTheHandover` giữ điều này. Số trong test mới là
số kỹ thuật (không cần duyệt).

## Quyết định tự chọn

1. **Chú giải lên nhiều sheet trong một lần gọi:** cho phép (cùng hành vi với nhiều lần gọi, theo Quyết định tự chọn 6 của N3).
   Cùng một chú giải hai lần trên **một** sheet vẫn từ chối. Đổi lại được: trả kiểm về lúc chuẩn bị như cũ.
2. **`offset` quá cuối:** không coi là lỗi (vẫn trả `total`, `returned: 0`), chỉ thêm `note`, để không đổi hợp đồng của N4 / N6.
3. **`itemize=false` mà không có `sort_by`:** giữ như N3 (Revit gộp mọi phần tử thành một dòng; mô tả lệnh đã dặn dùng cùng
   `sort_by`). Không chặn để khỏi từ chối một yêu cầu Revit cho phép; ghi lại để chủ dự án xem khi thử bước 5 của checklist.
4. **Kiểm chỗ xoá của mặt cắt bằng test tĩnh** trong file test của N3 (không sửa `SafetyBypassTests.cs`, file chung). Test quét
   cả project `src/AIchatREVIT.Tools`: đợt sau (N4…N6) thêm lời gọi `Delete(` ở phần Revit thì test này đỏ, phải được xét lại
   cùng cổng "xoá luôn hỏi".

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (máy cloud Linux, không có Revit): hướng nhìn mặt cắt (nhánh dựng lại với hộp lật có chạy hay
  không), ký hiệu mặt cắt kèm view, hộp cắt 3D, vị trí khung view trong khung tên có cột thông tin, `CanAddViewToSheet` với view
  trống, tên cột bảng thống kê khi Revit dùng ngôn ngữ khác tiếng Anh, chú giải trên hai sheet. Checklist:
  `docs/checklist-nc3.md` (thêm bước 4 mục 6 cho chú giải).
- Chưa chạy với Claude Code thật.
- net48, net8.0 chỉ chạy thật trên CI Windows.

## Lỗi ngoài phạm vi (để bước khép K1 xem)

- `SafetyBypassTests.OnlyDeleteElements_IsDestructive_AndNoOtherToolCanDelete` (file chung) chỉ quét lời gọi `Document.Delete`
  ở phần Revit, không quét lời gọi `Delete(` của `RevitWriter` từ file phụ `RevitWriter.Nc<N>.cs`. N3 đã có test riêng; K1 có thể
  đưa kiểm này vào test chung để N1, N2 và các đợt sau cũng được giữ.
- Không thấy lỗi nào khác trong file chung hay file của N1, N2 khi chạy toàn bộ test.

## Thời gian

Khoảng 2 giờ (gồm chờ CI). Tốn nhiều nhất: 26 lần cấy lỗi (mỗi lần build lại và chạy nhóm test), đối chiếu tên API bốn đời.
Không thấy số token chính xác.

## Kết quả build và test

- Bốn đời Revit (2024, 2025, 2026, 2027, `-p:EnableWindowsTargeting=true`): 0 cảnh báo, 0 lỗi.
- `-p:AllTestFrameworks=true` (net48, net8.0, net10.0): 0 cảnh báo, 0 lỗi.
- Test net10.0: **1353/1353** (1274 trên `cb2fdcd` + 79 ca của `Nc3AttackTests`); không sửa, không tắt test cũ nào.

## Kết quả CI

- Run `48345084831` trên `e13f565` (commit mã cuối): **xanh** ngay lần đầu, không dùng lượt sửa theo CI (0/3). Job "Build và
  test (Windows)" chạy 16:07–16:15 UTC (khoảng 7 phút). Đọc log:
  - build bốn đời Revit 0 cảnh báo, 0 lỗi;
  - test net48, net8.0, net10.0: `Total tests: 1353`, `Passed: 1353` ở cả ba nền;
  - thử mở cổng 127.0.0.1 bằng tài khoản thường: net48, net8.0, net10.0 exit code 0;
  - thử cài, cài đè, gỡ, cài lại, nâng cấp từ bản cũ, tài khoản thường: `RESULT: all checks passed.`;
  - chụp ảnh giao diện: `UI snapshot exit=0 images=32`.
- Lần này không gặp lỗi treo net48 ở nhóm test Skill vẽ / `Gd4AttackTests`.
- Commit cuối của nhánh chỉ sửa bàn giao này (`docs/**`, CI bỏ qua).
