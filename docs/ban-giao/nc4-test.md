# Bàn giao: bước test đợt nâng cấp N4 (kích thước, tag)

Nhánh `rvt/nc4-test`, tách từ `a8fcecf` (cuối bước gộp G2, `rvt/nc-gop-2`); gộp `origin/rvt/quy-tac-lam-viec`: đã có sẵn, không
có gì mới. Agent làm bước này là agent mới, chưa viết N4. Máy làm việc: Linux trên cloud, .NET SDK 10.0.405 theo `global.json`;
không có Windows, không có Revit, không chạy Claude Code thật. Cùng lúc có agent test N5, N6 (và N8, N9 ở làn khung chat) chạy
trên nhánh khác; bước này chỉ sửa file của N4.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Nhận việc, đọc kế hoạch, bàn giao N4, G2; chạy lại test gốc | `a8fcecf` | 1564/1564 (net10.0) |
| Rà mã, thử lách, cấy lỗi, sửa 3 lỗi, 12 test mới, checklist, bàn giao | `6db1b7e` (**commit mã cuối**) | 1576/1576 (net10.0); bốn đời Revit build 0 cảnh báo, 0 lỗi; `-p:AllTestFrameworks=true` 0 cảnh báo, 0 lỗi |
| Ghi kết quả CI (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã |

Bị ngắt giữa chừng thì: `git log` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Đã kiểm thế nào" rồi làm tiếp từ mốc chưa có
dấu xong.

### CI

- Lần 1, run `48419662858` trên `6db1b7e`: **xanh** (mục "Kết quả CI" cuối file). Dùng 0 trong 3 lượt sửa theo CI.

## Đã kiểm gì

### Rà mã theo "Điều kiện xong" của N4 và quy ước chung mục 4 của kế hoạch

| Điểm | Kết quả |
| --- | --- |
| 2 lệnh có mặt, nhóm `nc4-annotation`, tên tiếng Việt "Ghi kích thước", "Gắn tag", ghi, không phá | Đạt (`Nc4SafetyAndHttpTests`, `NcGop2Tests`) |
| Đơn vị: mm vào / ra qua `IUnitConverter` (`context.Units.Mm`, `context.MmJson`, `Args.PointJson`); góc qua `Quantity.Angle`; không hệ số tự viết | Đạt. Phần Revit chỉ dùng đơn vị nội bộ, không gọi `UnitUtils` (test tĩnh có sẵn) |
| Ghi qua `ToolContext.Write` → kiểm workshared → cổng an toàn → một `Transaction` `AIchatREVIT: <lệnh>`, lỗi thì rollback cả lệnh | Đạt. Mỗi lệnh đúng một `context.Write`; `Verify` ném lỗi bên trong `Write` nên Revit đo khác cũng rollback cả lệnh. `WriteIntent.ElementIds` để trống (quyết định 8 của N4, xem dưới) |
| Danh sách có trần (`MaxDimensions`, `MaxDimensionReferences`, `MaxTags`), schema chặn trước khi chạm Revit | Đạt; thêm test số rất lớn / âm / chuỗi / id 0, -5, 1,5 / danh sách quá trần: `Nc4Reads == 0`, không commit |
| Khai đúng số phần tử thật sự đổi cho cổng | Đạt: tag = số tag mới (phần tử đã có tag không tính), kích thước = số đường. Thêm test "63 cửa, 25 đã có tag → cổng nhận 38" |
| Không tham số confirm / force / skip | Đạt (`only_untagged` thay `skip_tagged`; test có sẵn) |
| Lỗi tiếng Anh có gợi ý; chữ khách thấy tiếng Việt | Đạt; sửa thêm gợi ý cho view template (lỗi 3 dưới đây) |
| Trả giá trị thực đã tạo | Đạt: kích thước trả số Revit đo (`segments_mm`, `revit_text`), tag trả chữ Revit hiện và vị trí đầu tag (tag phòng trả điểm đặt, xem "Chưa kiểm được") |
| Khác biệt giữa các đời chỉ ở `RevitCompat.Nc4.cs` | Đạt: chỉ `IndependentTag.Create` bản có `TagOrientation`; không `#if` |
| Tên hàm Revit API | Đối chiếu `RevitAPI.xml` của gói `Nice3point.Revit.Api.RevitAPI` 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0 trong kho NuGet máy cloud (09/12/2026): `IndependentTag.Create(Document, ElementId, ElementId, Reference, Boolean, TagOrientation, XYZ)`, `ItemFactoryBase.NewDimension(View, Line, ReferenceArray[, DimensionType])`, `Creation.Document.NewRoomTag(LinkElementId, UV, ElementId)`, `HostObjectUtils.GetSideFaces`, `IndependentTag.GetTaggedLocalElementIds`, `RoomTag.TaggedLocalRoomId`, `Dimension.Segments` / `NumberOfSegments` / `Value` / `ValueString`, `DimensionSegment.Value` / `ValueString`, `Document.GetDefaultFamilyTypeId`, `ElementId(BuiltInCategory)`, `IndependentTag.TagText` / `TagHeadPosition`, `SpatialElementTag.HasLeader` / `TagText` (RoomTag thừa kế), `Element.GetGeometryObjectFromReference`, `Reference(Element)`, `Grid.IsCurved` / `Curve`, `Options.ComputeReferences` / `IncludeNonVisibleObjects` / `View`, `Level.ProjectElevation`, `View.GenLevel`, `PlanarFace.FaceNormal`, `SpatialElement.Area`: có đủ ở cả bốn đời. Bản `IndependentTag.Create(…, Reference, XYZ, Double)` chỉ có ở 2024 (đúng như `nc4.md`), mã không dùng |

### Thử lách giới hạn (test mới ở `tests/AIchatREVIT.Tests/Tools/Nc4/Nc4TestStepTests.cs`, 12 test)

- **Ngưỡng hỏi lại cộng dồn khi gắn tag theo nhóm trên mô hình lớn** (lưu ý của G2):
  - một lượt: 23 cửa, 21 cửa sổ, 2 đường kích thước, 2 phòng (48, không hỏi); gọi lại khi mọi cửa đã có tag (0, không cộng,
    không hỏi); 5 tường làm tổng 53 → hỏi đúng một lần, hộp hỏi ghi 48 phần tử trước đó; khách bấm Có thì lệnh nhỏ tiếp theo
    trong lượt không hỏi lại;
  - `only_untagged` khai cho cổng chỉ số tag mới (38 / 63); gắn lại cả 63 cửa (`only_untagged=false`) làm tổng quá 50 → hỏi,
    bấm Không thì không có tag nào thêm, 38 tag trước còn nguyên; lượt mới về 0;
  - biên: đúng 50 trong một lượt không hỏi, cái thứ 51 hỏi (hộp ghi 50 trước đó); một lệnh đúng 50 đường kích thước không hỏi.
- **Mọi view không phải mặt bằng**, cả hai lệnh, theo `view_id`, theo tên và khi là view đang mở: 3D, mặt cắt, mặt đứng, callout
  (detail), drafting, legend, **sheet**, bảng thống kê: lỗi "View "…" is a … view, not a plan" kèm gợi ý (`list_views
  kind=floor_plan`, hoặc ghi tay ở tab Annotate với mặt cắt / mặt đứng), "Nothing was changed", không hỏi, không commit.
- **View template** (Revit thật không đưa template vào `list_views`): theo id hay tên đều lỗi, nay nói rõ template không phải view,
  gợi ý `list_views`.
- **Family editor**: cả hai lệnh bị từ chối trước khi ghi (`ToolErrors.FamilyDocument`). Tài liệu chỉ đọc, không có tài liệu: test có
  sẵn của N4.
- **Phần tử người khác giữ**: đo và gắn tag vẫn được, không kiểm quyền giữ (giữ hành vi quyết định 8 của N4; thêm bước thử tay ở
  checklist bước 6).
- **Số biên / rất lớn / sai kiểu**: `offset_mm` ±1e400, `through` 1e400, chuỗi "NaN", số dạng chuỗi, id 0 / âm / thập phân, tên rỗng,
  `view_id` âm, 51 trục một dãy, 501 `element_ids`, tên nhóm viết hoa, `leader` dạng chuỗi: mọi trường hợp "Invalid arguments" trước
  khi chạm Revit.
- **Id sai loại**: lưới trục trong `wall_ids`; tag, kích thước, lưới trục, view trong `element_ids`; tên tầng trong `grids`: lỗi rõ
  kèm gợi ý, không ghi gì.
- **Kết quả lớn**: 9 001 cửa sổ đã có tag (gọi lại không tạo gì) và cùng lúc 500 tag mới; 50 đường kích thước × 99 khoảng (đo mặt
  50 tường): kết quả là JSON hợp lệ dưới 40 000 ký tự (lỗi 1, 2 dưới đây).
- `through` của dãy tường đặt đúng đường kích thước; không có thì đi qua giữa đoạn chung (thêm sau cấy lỗi M22).

## Lỗi tìm và sửa (3 lỗi, đều đã sửa, đều trong `src/AIchatREVIT.Tools.Core/Groups/AnnotationTools.cs`)

1. **Danh sách "đã có tag" không có trần.** Gắn tag theo nhóm trên mô hình lớn mà phần lớn phần tử đã có tag, kết quả liệt kê mọi id
   bị bỏ qua: vài nghìn id làm kết quả vượt 40 000 ký tự, bị cắt giữa chừng thành JSON hỏng (Claude đọc không được, dù lệnh đã chạy
   xong). Nay chỉ liệt kê id trong một phần tư trần kết quả, kèm `already_tagged_count` (tổng) và ghi chú. Test
   `ThousandsOfAlreadyTaggedElements_StillGiveValidJsonUnderTheCap` đỏ trước khi sửa.
2. **Kết quả `create_dimensions` lớn nhất bị cắt.** 50 đường kích thước, mỗi đường đo mặt 50 tường (99 khoảng, số đo và chữ Revit),
   kết quả khoảng 100 000 ký tự, bị cắt thành JSON hỏng. Nay liệt kê đường kích thước trong nửa trần (như danh sách tag), kèm ghi chú
   "Only the first N of M dimensions are listed; all were created." Test `TheLargestDimensionCall_StillGivesValidJsonUnderTheCap` đỏ
   trước khi sửa.
3. **View template: lỗi chưa nói rõ.** Claude nêu tên / id một view template thì chỉ nhận "không có view đó". Nay lỗi nói thêm view
   template không phải view nên không ghi kích thước / gắn tag được, vẫn gợi ý `list_views`. Test
   `ViewTemplates_AreNotOfferedAsViews_AndTheErrorSaysSoWithAHint` đỏ trước khi sửa.

Kết quả gửi Claude chỉ thêm trường (`already_tagged_count`, `note`) khi danh sách bị cắt; trường cũ giữ nguyên tên và kiểu, các test
cũ (kể cả `NghiemThu/Nc4Tests.cs`, `NcGop2Tests`) không phải sửa. Schema và mô tả lệnh không đổi (độ dài `tools/list` không đổi).

## Cấy lỗi

28 lỗi cấy vào mã N4 (mỗi lỗi chạy nhóm test `Nc4|NcGop2|StaticRules|SafetyBypass`), trả lại mã gốc sau mỗi lần. 27 bị bắt ngay; 1
không bị bắt (M22) nên thêm test rồi chạy lại: bị bắt.

| # | Lỗi cấy | Bị bắt bởi |
| --- | --- | --- |
| M01 | `Verify` luôn đạt (Revit đo khác vẫn giữ) | `RevitMeasuringSomethingElse_…`, nghiệm thu tường nhiều lớp |
| M02 | Số tag khai cho cổng = 1 | 6 test (ngưỡng, cộng dồn, G2) |
| M03 | Số kích thước khai cho cổng = 1 | 4 test |
| M04 | `only_untagged` mặc định false | 7 test |
| M05 | Nhận view 3D như mặt bằng | 3 test |
| M06 | Dung sai song song ×1000 | 3 test |
| M07 | Bỏ kiểm hai tham chiếu trùng chỗ | `CoincidentReferences_…` |
| M08 | Bỏ kiểm tường thấy trong view | `WallsThatAreNotParallel_…` |
| M09 | Mặt tường lệch (bề dày thay nửa bề dày) | 4 test |
| M10 | Tên trùng ưu tiên mặt bằng trần | 3 test |
| M11 | `offset_mm` cộng ra ngoài | `GridsOneToFive_…` |
| M12 | `side` đảo | 2 test |
| M13 | Trần danh sách tag ×4 | 2 test |
| M14 | Trần danh sách "đã có tag" ×4 | `ThousandsOfAlreadyTagged…` (mới) |
| M15 | Bỏ trần `MaxTags` | `MoreThanTheTagLimit_…` |
| M16 | Id không thấy trong view vẫn nhận | 2 test |
| M17 | Tag mặc định bị bỏ qua | `TagType_MustFit…` |
| M18 | Bỏ kiểm `tag_type` hợp nhóm | `TagType_MustFit…` |
| M19 | Tag khai là lệnh phá | 7 test |
| M20 | Không lọc phần tử đã có tag | 7 test |
| M21 | `categories` không lọc nhóm | 17 test |
| M22 | `through` của dãy tường bị bỏ qua | **Không bắt** → thêm `WallDimension_Through_…` → bắt |
| M23 | Revit: `Elevation` thay `ProjectElevation` | test tĩnh `RevitSide_…` |
| M24 | Revit: tag chữ dọc | test tĩnh `RevitSide_…` |
| M25 | Revit: `NewDimension` gọi ngoài `RevitWriter.Nc4.cs` | test tĩnh `RevitSide_…` |
| M26 | Bỏ kiểm tường có vấn đề (tường kính, không có mặt) | `CurtainWall_…` |
| M27 | Trần danh sách kích thước ×4 | `TheLargestDimensionCall…` (mới) |
| M28 | Bỏ gợi ý view template | `ViewTemplates_…` (mới) |

Phần Revit thật (`RevitBackend.Nc4.cs`, `RevitWriter.Nc4.cs`, `RevitCompat.Nc4.cs`) chỉ kiểm được bằng biên dịch bốn đời và test tĩnh
(M23–M25); hành vi cần Revit thật.

## File đã sửa

- `src/AIchatREVIT.Tools.Core/Groups/AnnotationTools.cs` (lỗi 1–3).
- `tests/AIchatREVIT.Tests/Tools/Nc4/Nc4TestStepTests.cs` (mới, 12 test).
- `docs/checklist-nc4.md`: bước 3 mục 7 (sheet), mục 8 (view template); bước 5 mục 2 (nhiều nhóm dưới ngưỡng trong một lượt), mục 3
  (chỉ đếm cửa chưa có tag); bước 6 mới (làm việc nhóm, phần tử người khác giữ).
- Bàn giao này.

Không sửa file chung hay file của đợt khác.

## Đã kiểm thế nào

Trên máy Linux (cloud), sau lần sửa cuối:

- `DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=<đời>
  -p:EnableWindowsTargeting=true` với 2024, 2025, 2026, 2027: 0 cảnh báo, 0 lỗi mỗi đời.
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true`: 0 cảnh báo, 0 lỗi (net48, net8.0, net10.0).
- `dotnet test tests/AIchatREVIT.Tests -c Release`: **1576/1576** (net10.0; 1564 sau G2 + 12 test mới).
- Nhánh chưa có `server/`: không có test Node.

## Con số chờ chủ dự án duyệt

Không có số mới khách gặp. Số kỹ thuật khách không thấy (không cần duyệt): danh sách id "đã có tag" liệt kê trong một phần tư
`ToolLimits.MaxResultChars` (10 000 ký tự), danh sách đường kích thước trong một nửa (20 000 ký tự), cùng cách với danh sách tag N4 đã
có. Sáu số của N4 (`nc4.md`) vẫn chờ duyệt như cũ.

## Quyết định tự chọn

1. **Cắt danh sách thay vì đổi hình dạng kết quả:** giữ `already_tagged` và `dimensions` là mảng như cũ, chỉ thêm
   `already_tagged_count` và `note` khi bị cắt. Claude cũ, test cũ, nghiệm thu không phải đổi; dễ đổi trần sau.
2. **Không đổi hành vi với phần tử người khác giữ** (quyết định 8 của N4): đo và gắn tag không sửa phần tử được đo / gắn tag. Thêm test
   giữ hành vi này và bước thử tay trên Revit thật có làm việc nhóm; nếu Revit thật đòi mượn, sửa ở bước sau.
3. **View template:** không thêm đường đọc template vào hợp đồng `list_views` của N3 (file đợt khác); chỉ nói rõ trong lỗi.
4. **Không sửa dung sai pháp tuyến ở `RevitBackend.Nc4.cs`:** mã so thành phần vectơ đơn vị với dung sai chiều dài 1 mm đổi sang feet
   (≈ 0,0033, tương đương khoảng 0,19°). Lẫn đơn vị nhưng kết quả hợp lý (mặt bên của tường thẳng có pháp tuyến chính xác); không đổi
   khi không thử được trên Revit thật. Ghi để bước sau xem.

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (không có Windows / Revit). Mọi hành vi chỉ thử trên Revit giả; checklist `docs/checklist-nc4.md` (đã
  thêm mục) cho chủ dự án. Những điểm `nc4.md` đã nêu vẫn mở: tham chiếu tim tường, mặt tường nhiều lớp / bị nối, `TagText` và
  `TagHeadPosition` sau `Regenerate`, `HasLeader` của tag phòng khi đổi loại.
- Tag phòng trả `at` là điểm đặt yêu cầu, không đọc lại vị trí thật của tag phòng (tag khác đọc `TagHeadPosition`).
- Làm việc nhóm thật: tạo kích thước / tag trên view mà người khác đang mượn, hay đo phần tử người khác giữ (checklist bước 6).

## Lỗi ngoài phạm vi để K2 xem (không sửa, file chung)

1. `DrawTools.Result` (file chung) thêm mọi cảnh báo Revit vào kết quả không có trần; lệnh ghi có rất nhiều cảnh báo vẫn có thể bị
   `ToolService.Limit` cắt thành JSON hỏng (với lệnh ghi, `Limit` cắt chuỗi thay vì báo lỗi). Chưa thấy xảy ra với N4 trên Revit giả.
2. Cổng an toàn (`SafetyPolicyGate`, file chung) cộng số phần tử vào tổng của lượt ngay khi cho qua, trước khi lệnh chạy; lệnh sau đó
   lỗi và rollback (ví dụ kích thước Revit đo khác) vẫn được tính. Chặt hơn chứ không lỏng hơn, nên chỉ ghi lại.
3. G2 đã nêu: `AnnotationTools.ResolvePlanView` (N4) và `ViewImageTools.FindView` (N6) viết riêng việc chọn view; có thể gom vào
   `ViewTools` ở bước sau (không sửa ở đây vì đụng file đợt khác).

## Kết quả CI

Run `48419662858` trên `6db1b7e` (job "Build và test (Windows)"): **success**, đọc log bằng `gh api` ngày 09/12/2026:

- build bốn đời Revit 0 cảnh báo, 0 lỗi; `-p:AllTestFrameworks=true` 0 cảnh báo, 0 lỗi;
- test net48, net8.0, net10.0: mỗi nền `Total tests: 1576`, `Passed: 1576` (có 12 test `Nc4TestStepTests`); không treo ở
  `SkillHardeningTests` lần này;
- thử mở cổng 127.0.0.1 ba nền: exit code 0;
- thử cài, cài đè, gỡ, cài lại, nâng cấp từ bản cũ: `RESULT: all checks passed.` (các dòng `exit code 7` / `exit code 1` là các bước
  cố ý bị từ chối, đều ghi "ok");
- chụp ảnh giao diện: `UI snapshot exit=0 images=32`.

## Thời gian

Khoảng 2 giờ: đọc kế hoạch, bàn giao, mã N4 khoảng 40 phút; viết test, sửa lỗi khoảng 40 phút; chạy cấy lỗi 28 lần khoảng 35 phút (máy
dùng chung với các agent test khác nên chậm); build, test, tài liệu phần còn lại. Không thấy số token chính xác.
