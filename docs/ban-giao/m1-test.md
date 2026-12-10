# Bàn giao: bước test M1 (đợt nâng cấp 2, lượt A: sửa hàng loạt, tự đánh số)

Nhánh `rvt/m1-test`, tách từ `af107c1` (commit cuối của `rvt/m-gop-a`, GA); `origin/rvt/quy-tac-lam-viec` đã có sẵn trong nhánh
("Already up to date", không có commit gộp). Agent làm bước này là agent mới, chưa viết phần nào của M1. Máy làm việc: Linux
trên cloud, .NET SDK 10.0.405 theo `global.json`, Node 22; không có Windows, không có Revit, không chạy Claude Code thật.

Việc: test độc lập bốn lệnh của M1 (`find_elements`, `change_types`, `set_parameters_by_filter`, `renumber_elements`): rà mã so
với mục M1 của `docs/nang-cap-2/ke-hoach.md` và quy ước chung mục 4, thử phá, cấy lỗi, bổ sung test, sửa lỗi trong file của
M1.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Nhận việc, chạy test gốc trên `af107c1` | `af107c1` | 2408/2408 (net10.0) |
| Rà mã, thử phá, cấy lỗi, sửa 3 lỗi, 32 test mới, checklist | `d549c8b` (commit mã cuối) | 2440/2440 (net10.0); bốn đời 0 cảnh báo; Node 139/139 |
| Bàn giao kết quả CI (chỉ tài liệu) | commit cuối của nhánh | không đổi mã |

Bị ngắt giữa chừng thì: `git log` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Build và test".

## Đã kiểm (rà mã)

| Điểm | Kết quả |
| --- | --- |
| Đơn vị | Bộ lọc đổi số Revit sang mm / độ / m² / m³ qua `IUnitConverter` (`ElementFilter.InUserUnits`); lệnh đổi thông số dùng chung `ParameterConversion` của `set_parameter`; dung sai hàng đổi bằng `context.Units.Mm`. Không lớp nào của M1 gọi `UnitUtils` (`StaticRulesTests` xanh) |
| Đường ghi | Ba lệnh ghi gọi `ToolContext.Write` đúng một lần (`renumber_elements` không gọi khi không có số nào đổi). Kiểm workshared → cổng an toàn → một `Transaction` `AIchatREVIT: <lệnh>` (Revit giả: `Committed` một dòng, `UndoSteps` 1). M1 không mở Transaction bên trong nên không dùng `ToolNames.InnerTransactionName`. Lỗi giữa chừng (`FailAtWrite`) thì rollback, mô hình như trước |
| Tham số cấm | Không có tham số confirm / force / skip… (`SafetyBypassTests` xanh) |
| Xem trước (N10) | `PreviewGateTests` gom mẫu ghi bằng reflection: ba lệnh ghi của M1 bị chặn trước khi hỏi, trước Transaction; `find_elements` (đọc) vẫn chạy (`MGopATests`) |
| Tài liệu chỉ đọc, family editor, không có tài liệu | `ToolService` từ chối trước khi chạy (test chung `ToolBehaviorTests.DocumentProblems_StopEveryWriteTool` có mẫu M1) |
| Workshared | `ElementIds` của cổng: phần tử thật sự đổi, thêm tường chủ (đổi thông số, đổi loại cửa) và phần tử phụ thuộc (đổi loại tường). Phần tử trong tập nhưng không đổi (đã đúng loại, giữ số) không bị kiểm |
| Đếm phần tử cho cổng | `change_types`: chỉ phần tử đổi loại; `renumber_elements`: chỉ phần tử đổi số; `set_parameters_by_filter`: mọi phần tử trong tập (xem Quyết định tự chọn 3). Không bao giờ nhỏ hơn số thật (`Nc0KiemLaiTests.EveryWriteTool_DeclaresAtLeastTheElementsItChanges_…` xanh) |
| Lỗi có gợi ý | Loại sai liệt kê loại hợp lệ (≤ 30); tên thông số sai liệt kê tên có (phần tử và loại); id sai / lặp / là loại / tầng, trục; phần tử trong group; số trùng kèm id giữ số; cửa thiếu `mode` thì bảo hỏi khách |
| Chữ | Mô tả lệnh, lỗi cho Claude tiếng Anh; tên lệnh và câu trong hộp hỏi tiếng Việt; chữ Claude đưa vào hộp hỏi qua `BulkText.ForQuestion` rồi `OneLineText.Flatten` của K2 (một dòng, cắt 60 ký tự) |
| Con số | Mọi số khách gặp ở `ToolLimits.M1.cs` (2 000 / 5 / 10 / 1 000, 1 000 mm, 30 ký tự, M1-a…c); schema lấy trần từ đó (`M1CatalogTests`) |
| `tools/list` | Bước này không sửa mô tả hay schema của lệnh nào: phần của M1 giữ 4 742 / 4 800 ký tự (đo bằng `M0StaticTests.ToolListBudget_…`), tổng sau GA 70 977 / 80 000 không đổi |
| Revit API | Đối chiếu `RevitAPI.xml` của bốn gói `Nice3point.Revit.Api.RevitAPI` (2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0) ngày 10/12/2026: `Element.ChangeTypeId(Document, ICollection<ElementId>, ElementId)`, `Element.IsValidType(Document, ICollection<ElementId>, ElementId)`, `Element.GetValidTypes(Document, ICollection<ElementId>)`, `FamilyInstance.ToRoom` / `FromRoom`, `SpatialElement.Number`, `Element.GroupId`, `WallType.Kind`, `Parameter.HasValue`, `ElementType.FamilyName`, `ElementId` `!=`, `BuiltInParameter.ALL_MODEL_MARK`, `STAIRS_BASE_LEVEL_PARAM`, `INSTANCE_REFERENCE_LEVEL_PARAM`, `FAMILY_BASE_LEVEL_PARAM`: có đúng một mục ở cả bốn đời, cùng chữ ký. `BuiltInCategory.OST_StairsRailing` không có mục trong XML (giá trị enum không được ghi tài liệu) nhưng biên dịch được cả bốn đời. Tài liệu ghi `ChangeTypeId` ném `InvalidOperationException` khi phần tử thuộc family đã nạp hoặc group không đang sửa (mã bắt đúng loại này), `GetValidTypes` trả rỗng khi có phần tử không gán được loại (phòng), `ToRoom` theo giai đoạn cuối của dự án (đúng như mô tả lệnh) |

## Lỗi tìm được và đã sửa (3 lỗi, đều trong file của M1)

| # | Lỗi (lời thường) | Sửa | Test bắt |
| --- | --- | --- | --- |
| 1 | Tìm phần tử theo điều kiện "lớn hơn / nhỏ hơn" mà Claude đưa giá trị là chữ `"NaN"` hay `"Infinity"`: máy hiểu đó là một "số", và so với "NaN" thì **mọi** phần tử đều "lớn hơn". Kết quả: "tìm cửa có Mark lớn hơn NaN" trả hết cửa, Claude có thể đem cả tập đi sửa. Mark có chữ "Infinity" / "NaN" cũng bị coi là số | `ElementFilter.TryNumber` chỉ nhận số hữu hạn; giá trị như vậy bị từ chối với câu "needs a number", Mark như vậy là chữ (không khớp lớn hơn / nhỏ hơn) | `M1KiemLaiTests.Find_ANumberThatIsNotFinite_…`, `Find_AMarkThatReadsLikeInfinity_IsNotANumber` |
| 2 | Tiền tố / hậu tố đánh số nhận ký tự định dạng vô hình: ký tự đảo chiều chữ U+202E làm Mark "D01" hiện trên bản vẽ thành "10D", khoảng trắng không rộng U+200B làm hai số trông giống nhau mà khác nhau (kiểm trùng Đ7 không thấy). Hộp hỏi đã an toàn nhờ `OneLineText` của K2, nhưng số ghi vào mô hình thì không | `BulkText` dùng chung luật `OneLineText.IsHidden` (ký tự điều khiển, xuống dòng Unicode, ký tự định dạng vô hình); `renumber_elements` từ chối tiền tố / hậu tố có các ký tự đó, câu lỗi nêu rõ. Ký tự lạ mà nhìn thấy được (dấu tiếng Việt, ngoặc, gạch chéo, nháy kép, chấm giữa) vẫn nhận | `Renumber_APrefixOrSuffixWithHiddenCharacters_IsRefused` (6 ca), `Renumber_UnusualButVisiblePrefix_IsKeptAsIs_…` |
| 3 | Đánh số cửa theo phòng có thể cho **hai cửa cùng một số mới**: phòng "1" có 27 cửa (1A … 1Z, rồi 1AA) và phòng "1A" có một cửa (1AA). Kiểm trùng Đ7 chỉ so với phần tử ngoài tập, nên lệnh vẫn ghi hai Mark trùng nhau | `Numbering.Repeated` kiểm số mới lặp trong chính tập (so như Đ7: không phân biệt hoa thường, bỏ khoảng trắng hai đầu); lặp thì từ chối cả lệnh, nêu số và id, gợi ý dùng `sequence` hoặc hỏi khách đánh lại số phòng. Phòng khác nhau chỉ ở hoa / thường ("a1", "A1") vẫn ra số khác nhau | `Renumber_ByRoom_NewNumbersThatCollideInsideTheSet_AreRefused`, `…RoomNumbersThatDifferOnlyInCase_DoNotCollide` |

Ba chỗ sửa không đổi mô tả hay schema của lệnh nào (chỉ câu lỗi trả về khi chạy), nên `tools/list` giữ nguyên 4 742 / 4 800.

## Test mới

`tests/AIchatREVIT.Tests/Tools/M1/M1KiemLaiTests.cs` (32 test, kể cả từng ca của `Theory`), ngoài ba lỗi trên:

| Nhóm | Kiểm |
| --- | --- |
| Đ7, đổi chéo | Số trùng của phòng **chưa đặt** ngoài tập vẫn bị từ chối; xoay vòng ba số D2 → D1, D3 → D2, D1 → D3 trong tập được, một bước hoàn tác, Ctrl+Z về như cũ |
| Workshared | Cửa người khác giữ nhưng giữ nguyên số (đánh số) / đã đúng loại (đổi loại) không chặn các phần tử còn lại; đổi bậu cửa sổ mà **tường chủ** người khác giữ thì không đổi gì, không hỏi; đổi loại tường mà **cửa trên tường** người khác giữ thì không đổi gì, cửa không tính vào số trong hộp hỏi |
| Group | Đổi thông số và đánh số với một phần tử trong group: từ chối cả lệnh, nêu id, không hỏi |
| Kiểm trước khi ghi | Phần tử **cuối** thiếu thông số thì phần tử đầu cũng không bị sửa; thông số chỉ đọc ở phần tử thứ 42 / 60 bị chặn ở bước kiểm (không hỏi, không mở rồi huỷ Transaction) |
| Bộ lọc | Phần tử không có thông số không khớp điều kiện nào, kể cả `not_equals`, `is_empty` |
| Giá trị lạ | Chiều dài `"NaN"`, `"900mm"`, `1e400`, `true` bị từ chối, mô hình không đổi; số âm đi đúng như `set_parameter` (dùng chung `ParameterConversion`) |
| Cộng dồn trong lượt | 30 cửa sổ đổi thông số rồi 30 cửa đánh số: lần hai hỏi, Không thì số không đổi; `find_elements` gọi nhiều lần không cộng; lượt mới đếm lại |
| Biên schema | Danh sách rỗng, quá 10 thông số, quá 1 000 phần tử đánh số, quá 5 điều kiện, `start` âm / lẻ, `step` 0, `digits` 10, tiền tố rỗng / dài 31, nhóm `level`, `op` lạ: bị từ chối trước khi chạm Revit |
| Id | Id không có, id lặp, id của loại: ba lệnh ghi đều từ chối, không ghi |

## Cấy lỗi

Cấy 32 lỗi vào mã M1 (mỗi lần một lỗi, chạy nhóm test M1 cùng `MGopATests`, `PreviewGateTests`, `Nc0KiemLaiTests`,
`SafetyBypassTests`, `ToolBehaviorTests`, rồi trả mã về như cũ). Script ở bản clone tạm, không commit.

| Kết quả | Lỗi cấy |
| --- | --- |
| Test có sẵn của M1 bắt | Đếm cả phần tử đã đúng loại; nhận thông số loại; nhận thông số trỏ phần tử; nhận thông số trùng tên; Đ7 so cả phần tử trong tập; không khai id cho workshared khi đánh số; đếm cả phần tử giữ số; kiểm trùng phân biệt hoa thường; bỏ dung sai chiều dài; bỏ lọc tầng; nhận id lặp; tiền tố nhận ký tự điều khiển; hộp hỏi không cắt chữ dài; cửa thiếu `mode` thành số chạy; bỏ lọc `selected_only`; nhận phần tử sai nhóm; đổi loại cả phần tử đã đúng loại; thứ tự hàng dưới lên; `by_room` không thêm chữ; số quá dài không chặn; phòng chưa đặt không bỏ; hộp hỏi đổi thông số không làm một dòng; Yes/No so ngược (23 lỗi) |
| Chỉ test mới của bước này bắt (trước đó lọt) | Đổi thông số **không từ chối group**; đổi thông số **không kiểm tường chủ** (workshared); đổi loại tường **không kiểm cửa trên tường**; đánh số **không từ chối group**; **bỏ kiểm thông số chỉ đọc** (test cũ chỉ thấy Revit giả ném lỗi rồi rollback); phần tử thiếu thông số **khớp `not_equals`** (6 lỗi) |
| Bắt bởi test của lỗi đã sửa | Bỏ kiểm số lặp trong tập; coi NaN là số (2 lỗi) |
| Không bắt, tương đương | Dựng mảng `ids` cả khi quá 2 000: kết quả vẫn không có `ids` (điều kiện riêng quyết định thêm `ids` hay `ids_note`), chỉ đổi cách tính độ dài, không đổi hành vi (1 lỗi) |

## Con số chờ chủ dự án duyệt

Không có số mới. Bước này không đổi số nào của `ToolLimits.M1.cs` (bảng số 7–14, M1-a…c của `docs/ban-giao/m1.md` vẫn chờ
duyệt như cũ).

## Quyết định tự chọn

| # | Quyết định | Lý do | Đổi lại |
| --- | --- | --- | --- |
| 1 | Tiền tố / hậu tố đánh số từ chối mọi ký tự định dạng vô hình (nhóm Unicode "Format", kể cả U+200D nối chữ của emoji) | Mark và số phòng hiện trên bản vẽ, bảng thống kê; ký tự vô hình làm số nhìn sai hoặc lách kiểm trùng. Tiếng Việt không cần các ký tự này. Cùng luật hộp hỏi của K2 | Cho riêng U+200D nếu khách cần emoji trong Mark |
| 2 | Số mới lặp trong tập (chỉ gặp với `by_room`) thì từ chối cả lệnh, không tự đổi chữ | Cùng tinh thần Đ7 (a): không tạo số trùng, để khách chọn cách khác | Tự nhảy sang chữ kế tiếp nếu khách muốn |
| 3 | `set_parameters_by_filter` vẫn khai cho cổng **mọi** phần tử trong tập, kể cả phần tử đã có đúng giá trị (không đổi cách của M1) | So "đã đúng giá trị" phải so số nội bộ với dung sai và chữ Revit hiển thị; so sai thì đếm thiếu (nguy hiểm hơn đếm thừa). Đếm thừa chỉ làm hộp hỏi hiện sớm hơn | Bỏ phần tử đã đúng giá trị khỏi số đếm khi có cách so chắc chắn |

## Lỗi ngoài phạm vi M1 (cho KA)

Không tìm thấy lỗi ở file chung hay file của đợt khác trong lúc test M1. Một ghi chú, không phải lỗi:

- Nhóm `family` của `find_elements` gồm mọi `FamilyInstance` thuộc nhóm mô hình trừ cửa, cửa sổ, cột, dầm, nên cũng gồm tấm
  kính (Curtain Panels) và đố kính (Mullions) của tường kính, giống nhóm `family` của `list_elements` có sẵn. Đổi loại hàng loạt
  vẫn an toàn (Revit chỉ cho loại chung của cả tập), nhưng số "family" trên mô hình có tường kính sẽ lớn. Đề xuất cho MT / bản sau:
  xem có tách tấm kính, đố kính ra khỏi `family` ở cả hai lệnh không (phải đổi cùng lúc để hai lệnh khớp nhau).

## Build và test

```
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 -p:EnableWindowsTargeting=true   # rồi 2025, 2026, 2027
dotnet test tests/AIchatREVIT.Tests -c Release                                                      # net10.0
dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true -p:EnableWindowsTargeting=true --no-incremental
dotnet build tests/AIchatREVIT.UiSnapshot -c Release -p:EnableWindowsTargeting=true
node --test "server/apps-script/test/*.test.js"
```

Trên máy cloud, commit mã cuối: bốn đời Revit `0 Warning(s)`, `0 Error(s)`; test net10.0 **2440/2440** (2408 của GA + 32 test
mới, không test nào bị bỏ, tắt hay nới); `-p:AllTestFrameworks=true` 0 cảnh báo, 0 lỗi; `UiSnapshot` build được 0 cảnh báo; Node
**139/139**.

### CI

Run `48474200109` trên commit mã `d549c8b`, job "Build và test (Windows)" (`148905641597`, khoảng 10 phút): **xanh** (success), lượt
đầu, không có lượt sửa theo CI, không chạy lại.

- Build bốn đời Revit và các bước build khác: `0 Warning(s)`, `0 Error(s)`.
- Test: net48, net8.0, net10.0 mỗi nền `Total tests: 2440`, `Passed: 2440`.
- Máy chủ quản lý thiết bị: Node `# pass 139`, `# fail 0`.
- Thử bộ cài: `RESULT: all checks passed.`
- PDF probe: net48, net8.0-windows, net10.0-windows đều exit 0.
- Ảnh giao diện: `UI snapshot exit=0 images=48`.
- SIGNTEST đủ bốn bước (không secret thì không ký 41 file; ký thử bằng chứng thư tự tạo 41 file, mật khẩu không vào log; ca biên;
  dọn chứng thư); `NOT SIGNED (chua ky)` vì chưa có chứng thư.
- Không gặp các lỗi chập chờn đã biết (treo net48 ở `SkillHardeningTests` / `Gd4AttackTests`, `StopWithIdleConnectionsOpen_IsQuick`).
- Commit cuối của nhánh chỉ sửa bàn giao này (CI bỏ qua lần đẩy chỉ sửa `docs/**`).

## Chưa kiểm được

- **Chưa chạy trên Revit thật, chưa chạy trên Windows** (ngoài CI): phần Revit của M1 (`RevitBackend.M1.cs`, `RevitWriter.M1.cs`)
  chỉ kiểm biên dịch bốn đời và đối chiếu tài liệu API. Thêm vào `docs/checklist-m1.md`: dòng 6a (đổi tấm kính thành tường thường:
  đường trả id mới của `ChangeTypeId`, chỉ thử được trên Revit thật), dòng 20 (xoay vòng Mark trong một Transaction: Revit có báo
  cảnh báo trùng Mark trung gian không), dòng 21 (cửa ra ngoài nhà lấy From Room / To Room theo giai đoạn cuối).
- Tốc độ lọc 2 000 phần tử × 5 điều kiện trên luồng chính (mỗi tên thông số duyệt `element.Parameters`): cần đo trên Revit thật
  (bước 5 của checklist).
- net48 và net8.0 chỉ chạy thật trên CI (máy cloud chỉ có runtime .NET 10).

## Thời gian

Khoảng 1 giờ 45 phút (từ khoảng 03:05 tới 04:55 UTC ngày 10/12/2026). Phần tốn nhất: chạy 32 lỗi cấy (mỗi lần build lại và chạy
nhóm test, khoảng 40 phút chạy nền) và chờ CI (10 phút). Không xem được số token chính xác.
