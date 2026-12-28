# Bàn giao: bước gộp G2 của đợt nâng cấp 1 (lượt 2: N4, N5, N6)

Nhánh `rvt/nc-gop-2`, tách từ `7a0b5e5` (cuối khép K1, `rvt/nc-khep-1`). Agent làm bước này là agent mới, chưa viết N4, N5,
N6. Máy làm việc: Linux trên cloud, .NET SDK 10.0.405 theo `global.json` (mục "Môi trường máy cloud" của
`docs/ban-giao/chuoi-cloud.md`); không có Windows, không có Revit, không chạy Claude Code thật.

Việc: mục 3.3 bước 2, mục 3.4, đoạn "Gộp G2" cuối phần lượt 2, mục 5 của `docs/nang-cap/ke-hoach.md`, làm theo cách của G1
(`docs/ban-giao/nc-gop-1.md`): gộp ba nhánh đợt, gỡ chỗ chồng, đo lại `tools/list`, build bốn đời, chạy toàn bộ test, đọc CI,
cập nhật các file dùng chung chỉ bước gộp được sửa.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Gộp `origin/rvt/quy-tac-lam-viec` (`a1f86d1`) | `43fa2f9` | Chỉ `CLAUDE.md`, không chồng |
| Gộp N4 `origin/rvt/nc4-kich-thuoc-tag` (`9d9fa84`) | `230abcf` | Không chồng |
| Gộp N5 `origin/rvt/nc5-kiem-loi` (`08bdf8e`) | `224615a` | `ToolGroups.cs` git tự gộp (dòng N4, N5 ở hai chỗ giữ riêng) |
| Gộp N6 `origin/rvt/nc6-anh-cad` (`40460a2`) | `ef592e3` | `ToolGroups.cs` git tự gộp; ngay sau gộp: bốn đời build 0 cảnh báo, 0 lỗi; test 1556/1556 (net10.0) |
| Test chỗ giao nhau, file dùng chung, bàn giao | `ac8e9a8` | 1564/1564 (net10.0); `-p:AllTestFrameworks=true` 0 cảnh báo, 0 lỗi |
| Sửa lối xoá dự phòng của `ViewImageTools.DeleteFolder` (không xoá xuyên lối tắt) | `80a8628` (**commit mã cuối**) | 1564/1564 (net10.0); bốn đời build lại 0 cảnh báo; `-p:AllTestFrameworks=true` 0 cảnh báo, 0 lỗi |
| Ghi kết quả CI (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã |

Bị ngắt giữa chừng thì: `git log` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Đã kiểm thế nào" rồi làm tiếp từ mốc
chưa có dấu xong.

### CI

Run `48412949895` trên `80a8628` (commit mã cuối): **xanh**, ba nền 1564/1564. Chi tiết ở mục "Kết quả CI" cuối file.

## Đã gộp

| Nhánh | Tip | Lệnh mới | Nhóm (`src/AIchatREVIT.Tools.Core/Groups/`) |
| --- | --- | --- | --- |
| N4 `rvt/nc4-kich-thuoc-tag` | `9d9fa84` | `create_dimensions`, `tag_elements` (ghi, không phá) | `nc4-annotation` |
| N5 `rvt/nc5-kiem-loi` | `08bdf8e` | `check_model` (đọc) | `nc5-check` |
| N6 `rvt/nc6-anh-cad` | `40460a2` | `get_view_image`, `read_cad_lines` (đọc) | `nc6-view-image`, `nc6-cad` |

Sau gộp: **33 lệnh Revit** (10 đọc, 23 ghi) cùng 2 lệnh đọc skill (`list_skills`, `read_skill`), tổng **35 lệnh MCP**. Thứ
tự trong `tools/list`: 16 lệnh cũ, nhóm lượt 1 (N1, N2, N3), rồi `create_dimensions`, `tag_elements`, `check_model`,
`get_view_image`, `read_cad_lines`, rồi hai lệnh skill.

## Chỗ chồng

- `src/AIchatREVIT.Tools.Core/ToolGroups.cs`: dòng của mỗi đợt nằm dưới chỗ giữ `// nc4:`, `// nc5:`, `// nc6:` riêng, nên
  git tự gộp, không có xung đột phải gỡ tay. Đã đọc lại file sau gộp: `AnnotationTools.Group`, `CheckTools.Group`,
  `ViewImageTools.Group`, `CadTools.Group` đúng chỗ, giữ cả ba đợt; chú thích chỗ giữ của N7…N10 còn nguyên.
- `tests/AIchatREVIT.Tests/Tools/SafetyBypassTests.cs`: chỉ N6 sửa (N4, N5 không thêm chỗ xoá nào). Danh sách chỗ xoá được
  phép sau gộp có **đúng 3 dòng mới** của N6 (`Directory.Delete(folder, true);` và `File.Delete(file);` trong
  `ViewImageTools.cs`, `File.Delete(SettingsFile);` trong `IImageConsent.cs`), không nới thêm.
- `CLAUDE.md`: N5 và nhánh quy tắc thêm cùng một đoạn (điểm "bộ cài thử gửi vào thread bộ cài"); git nhận là một, không
  chồng.
- `docs/nang-cap/ke-hoach.md`: không đợt nào sửa.
- Chỉ N6 sửa `McpTools.cs`, `ToolService.cs`, `CommandLog.cs`, `McpHost.cs`, `SafetyServices.cs`, `NghiemThuRig.cs`,
  `Gop/SafetyAndSkillsTests.cs` (lý do ở `nc6.md`, mục "Sửa ngoài file của đợt"); N4, N5 không chạm các file đó. Không có
  file nào khác bị hai đợt cùng sửa.
- Không phải sửa mã trong file của đợt nào để build / test xanh.

## Độ dài `tools/list`

| Đo | Ký tự | Trần `MaxToolListChars` |
| --- | --- | --- |
| Danh mục lệnh Revit (`ToolCatalog`, 33 lệnh; cách đo của `ToolListSnapshotTests`) | 58 952 | 80 000 |
| Mảng `tools` thật qua MCP HTTP (33 + 2 lệnh skill; test `NcGop2Tests`) | **60 584** | 80 000 |
| Riêng 5 lệnh lượt 2 trong mảng trên (tính cả dấu phẩy) | 8 649 | — |

Sau G1 là 51 916; lượt 2 thêm 8 668 (N4 khoảng 4 460, N5 khoảng 1 270, N6 khoảng 2 920, đúng như bàn giao từng đợt). Còn
khoảng 19 400 ký tự. Lượt 3 (N7, N8, N9) dự kiến không thêm lệnh; N10 (xem trước) có thể thêm, bước gộp G3 đo lại.
`ToolListSnapshotTests` (16 lệnh cũ giống từng ký tự, trần 80 000), `McpImageResultTests` (phần N6 dưới 4 000) và
`NcGop1Tests` (chỉ so phần đầu danh sách) vẫn xanh, không phải sửa.

## Test chỗ giao nhau

Cơ chế gom tự động của N0 chạy trên cả ba đợt cùng lúc, tất cả xanh, không phải sửa: `WriteToolSamples` có mẫu cho 23 lệnh
ghi (`SafetyBypassTests`), `Gd4AttackTests` chạy mẫu của mọi đợt trên cùng một Revit giả (toạ độ mẫu N4 riêng), `SchemaSamples`
gom mẫu N4, N5, N6, `StaticRulesTests` đếm `context.Write(` = 23, `McpRebuildWithSkillsTests` đủ 33 + 2 lệnh.

Test mới `tests/AIchatREVIT.Tests/Gop/NcGop2Tests.cs` (5 test):

- `Catalog_IsLot1ThenN4N5N6_InTheOrderOfTheirPlaceholders_WithoutDuplicateNames`: bốn nhóm lượt 2 đứng ngay sau 10 nhóm cũ,
  5 lệnh đúng thứ tự sau 28 lệnh cũ, tên lệnh và tên tiếng Việt không trùng, lượt 2 có 2 lệnh ghi (N4) không phá, 3 lệnh
  đọc; tới hết lượt 2 là 10 đọc, 23 ghi. Chỉ so tới hết lượt 2 để G3 không phải sửa.
- `TurnTotal_AddsN4WritesAcrossTheTurn_N6ReadsDoNotCount_DeclinedLeavesTheModelUnchanged`: một lượt chat 46 đường kích
  thước (không hỏi), rồi `read_cad_lines` và `get_view_image` (không cộng vào tổng, cổng an toàn không hỏi; hộp hỏi ảnh là
  hộp riêng), rồi `tag_elements` 5 tag: 51 > 50 nên bị hỏi, hộp hỏi ghi 46 phần tử trước đó; bấm Không thì không có tag nào.
  Lượt mới (khung chat báo cả cổng lẫn bộ đếm ảnh): bộ đếm ảnh về 0, tag chạy không hỏi.
- `CheckModel_AfterTagsDimensionsPicturesAndCadWalls_ReportsNoNewProblems`: `check_model` trước và sau khi gắn tag cửa,
  cửa sổ, phòng ở **cả mặt bằng sàn và mặt bằng trần "Level 1"** (hai tag cùng chỗ, cùng tầng, cùng loại tag), ghi hai dãy
  kích thước trục trùng hệt nhau và một dãy kích thước tường, chụp ảnh view, đọc CAD: từng loại lỗi và số phần tử đã xét
  giống hệt, `duplicates` và `wall_gaps` = 0. Rồi dựng 4 tường theo nét CAD (kịch bản nghiệm thu N6) và kiểm lại: thêm 4
  tường đã xét, không thêm lỗi. Trên Revit thật, `Nc5ListPlaced` chỉ lấy tường và `FamilyInstance` nhóm mô hình, nên tag,
  kích thước, `ImportInstance` của CAD không vào phần "trùng"; Revit giả làm giống vậy (`InListElements = false`).
- `McpToolsList_HasTheOldToolsAndEveryLot2ToolOnce_AndStaysUnderTheLengthCeiling`: `tools/list` qua MCP HTTP thật (có hai
  lệnh skill) đúng danh sách, không trùng tên, mỗi lệnh lượt 2 đúng một lần, ba lệnh đọc có `readOnlyHint` còn hai lệnh ghi
  thì không, dưới trần; in số đo ra log test.
- `ViewImageTempCleanup_NeverDeletesThroughALink`: (1) trong `tmp\` có thư mục "sót lại" `view-…` thực ra là lối tắt trỏ ra
  thư mục ngoài: `get_view_image` dọn đồ sót mà file ngoài vẫn còn; (2) trong thư mục chụp có lối tắt và một file đang bị
  giữ (Windows: `Directory.Delete` lỗi nên lối xoá dự phòng từng file cũng chạy): `ViewImageTools.DeleteFolder` không xoá
  file ngoài. Windows dùng junction (`mklink /J`, tài khoản thường tạo được, bắt buộc tạo được), Linux / Mac dùng symlink.

## File dùng chung đã sửa

- `README.md`: đoạn "Đợt nâng cấp 1, lượt 2" (5 lệnh, 33 + 2 lệnh, độ dài `tools/list`, link bàn giao và checklist); khối
  "Cấu trúc" (lõi 33 lệnh); mục "Build và test" thêm một gạch về lượt 2; mục "Thử trên Revit" thêm checklist N4…N6.
- `docs/tong-quan.md`: dòng cập nhật, sơ đồ các phần (33 lệnh, 10 đọc, 23 ghi), một dòng bảng tiến độ.
- `build.ps1`: chép thêm `docs/checklist-nc4.md` … `-nc6.md` thành `out/HUONG-DAN-THU-NC4.md` … `-NC6.md` (chỉ ra `out/`, không
  vào bộ cài). Kiểm cú pháp bằng PowerShell 7 (Parser, 0 lỗi).
- `tests/AIchatREVIT.Tests/BuildLayoutTests.cs`: thêm 3 dòng `InlineData` cho ba checklist mới.
- `docs/viet-skill-ve.md`: thêm `read_cad_lines`, `get_view_image` (đọc, nói rõ add-in luôn hỏi trước khi gửi ảnh),
  `create_dimensions`, `tag_elements` (bản vẽ) và mục "kiểm lỗi" `check_model` (theo ghi chú của `nc5.md`).
- `CLAUDE.md`: khối "Cấu trúc thư mục" (lõi 33 lệnh, nhóm ở `Groups/`; `Gop/` gồm cả gộp G1, G2 — G1 chưa sửa khối này,
  còn ghi 16 lệnh), mục "Build và test" một gạch cho lượt 2. Bàn giao của N4, N5, N6 không có câu đề xuất riêng cho
  `CLAUDE.md`; câu viết theo mẫu gạch lượt 1 của G1.

Ngoài `ViewImageTools.cs` (lỗi ở mục dưới), không đụng `src/` (kể cả khung chat `src/AIchatREVIT.Chat*`), `src/AIchatREVIT.Device/` (nhánh này chưa có),
`server/` (nhánh này chưa có), `installer/`, CI, `docs/ban-giao/chuoi-cloud.md`, `docs/nang-cap/ke-hoach.md`.

## Lỗi tìm và sửa

- Sau gộp bốn đời build 0 cảnh báo, 1556/1556 test xanh ngay; không có xung đột nào phải sửa.
- **Lỗi trong file của N6, đã sửa: `src/AIchatREVIT.Tools.Core/Groups/ViewImageTools.cs`, hàm `DeleteFolder`.** Lối xoá dự
  phòng (chạy khi `Directory.Delete(folder, true)` ném lỗi) gọi `Directory.GetFiles(folder, "*", AllDirectories)` rồi xoá
  từng file. Nếu `folder` (thư mục `view-*` sót trong `tmp\`) hay một thư mục con là lối tắt, lối này liệt kê và **xoá file ở
  đích của lối tắt** (thư mục ngoài thư mục của add-in). Thử bằng cách ép `Directory.Delete` lỗi: test lối tắt mới đỏ ("dọn
  thư mục tạm đã xoá file xuyên lối tắt"). Đường chính (`Directory.Delete` chỉ gỡ lối tắt trên net48 và .NET 8 / 10) không
  bị, nên khó gặp, nhưng là đường xoá file của người dùng. Sửa: lối dự phòng tự duyệt từng tầng, bỏ qua mọi thư mục là lối
  tắt (thuộc tính `ReparsePoint`), không thêm lời gọi xoá mới (danh sách của `SafetyBypassTests` giữ đúng 3 dòng N6). Ép lỗi
  lại sau khi sửa: file ngoài còn nguyên.
- Khối "Cấu trúc thư mục" của `CLAUDE.md` còn ghi "16 lệnh" từ trước đợt nâng cấp: sửa thành 33 (file dùng chung).

## Hàm trùng giữa các đợt (việc cho K2, không gom ở G2)

Build và test không hỏng nên bước gộp không gom; ghi để bước khép K2 xét:

- Đọc phòng: `IRevitBackend.Nc1ListRooms()` (N1) và `Nc5ListRooms(levelId)` (N5, cố ý viết riêng theo kế hoạch).
- Đọc tường: `Nc4DescribeWalls(ids)` (N4: tim, bề dày, mặt bên) và `Nc5ListWalls(levelId)` (N5: đường định vị, nối đầu,
  bề dày); cùng đọc `Wall.Width` / `LocationCurve` ở `RevitBackend.Nc4.cs`, `RevitBackend.Nc5.cs`.
- Đọc trục: `GetGridNames()` (lệnh cũ) và `Nc4ListGrids()` (N4, có toạ độ).
- Đọc phần tử đặt: `Nc5ListPlaced` (N5) gần với truy vấn của `list_elements` (`RevitElementQuery.cs`).
- Chọn view theo tên / id / loại: `AnnotationTools.ResolvePlanView` (N4) và `ViewImageTools.FindView` (N6) viết riêng, cùng
  dựa trên `GetNc3Views()` của N3 (không đợt nào đổi hợp đồng `list_views`). Lời báo trùng tên giống nhau; có thể gom thành
  một hàm chung trong `ViewTools`.

## Con số chờ chủ dự án duyệt

Bước gộp không thêm con số nào khách gặp. Gom tham chiếu:

| Đợt | Bảng | Số dòng | Ở đâu trong mã |
| --- | --- | --- | --- |
| N4 | `docs/ban-giao/nc4.md`, mục "Con số chờ chủ dự án duyệt" | 6 (số kế hoạch 18–21; mới `MaxDimensionReferences` 50, `DimensionParallelToleranceDeg` 0,1°) | `src/AIchatREVIT.Tools.Core/ToolLimits.Nc4.cs` |
| N5 | `docs/ban-giao/nc5.md`, cùng mục | 3 (số kế hoạch 22–24: khe tường 100 mm, trùng 1 mm, 100 dòng mỗi loại) | `ToolLimits.Nc5.cs` |
| N6 | `docs/ban-giao/nc6.md`, cùng mục | 7 theo kế hoạch (25–31) + 4 mới (`ViewImageMinPx` 256, `ViewImageMaxBytes` 3 750 000, `MaxCadCurvesRead` 100 000, "30 ngày" trong lời hộp hỏi) | `ToolLimits.Nc6.cs`; "30 ngày" ở `ImageConsentTexts` (`IImageConsent.cs`) |

Số 45 (`MaxToolListChars` 80 000, số trong test) giữ nguyên; sau G2 dùng 60 584.

## Lời văn chờ duyệt

Chỉ N6 có: lời hộp hỏi xem ảnh view (dòng chính, nội dung, ba nút, ô tích "Tắt hẳn") ở `docs/ban-giao/nc6.md`, mục "Lời văn
chờ duyệt" (một chỗ để đổi: `ImageConsentTexts` trong `src/AIchatREVIT.Tools.Core/IImageConsent.cs`). Câu báo ở lần chạy đầu
về ảnh gửi tới Anthropic để N7 thêm (`FirstRunTexts`, tăng `PrivacyVersion`).

## Quyết định tự chọn

Của các đợt (tham chiếu, không lặp lại): N4 10 điểm (`nc4.md`; đáng chú ý: chỉ view mặt bằng, chưa ghi kích thước trong mặt
cắt; kiểm số Revit đo so với hình học rồi rollback; tên tham số `grids` / `wall_ids` / `only_untagged` khác kế hoạch), N5 12
điểm (`nc5.md`; đáng chú ý: cách đo khe tới mặt tường, `close_at`, lỗi API khi đọc nối thì coi như đã nối), N6 10 điểm
(`nc6.md`; đáng chú ý: "Không" không được nhớ, công tắc tắt hẳn là file `settings\view-images.json`, đếm ảnh theo lượt bằng
lớp bọc trong add-in, `kind` / `view_id` / `cad_id` thêm ngoài kế hoạch).

Của bước gộp:

1. **Ngưỡng cộng dồn dùng lệnh ghi N4 xen lệnh đọc N6** (giao việc nêu "lệnh ghi của N4 và N6"; N6 không có lệnh ghi): test
   kiểm lệnh đọc N6 không cộng vào tổng và không làm cổng hỏi, còn hai lệnh ghi N4 cộng dồn.
2. **So `check_model` trước / sau** thay vì đòi 0 lỗi: mô hình mẫu N4 cố ý có cửa tầng 2 không trên tường; điều cần kiểm là
   tag, kích thước, ảnh, CAD không thêm lỗi nào.
3. **Test lối tắt gọi thẳng `ViewImageTools.DeleteFolder`** (hàm công khai dùng trong `finally`) cho trường hợp lối tắt nằm
   trong thư mục chụp, vì Revit giả của N6 chỉ ghi PNG; không sửa `FakeRevit.Nc6.cs` của đợt.
4. **Không có test Node của máy chủ trên nhánh này**: làn nâng cấp tách từ K1, chưa có `server/` (phần máy chủ quản lý
   thiết bị ở làn khác); không chạy, không thêm.
5. **Không sửa dòng "Trạng thái" đầu `README.md`** (như G1): chỉ thêm đoạn của lượt 2.

## Ghi chú cho ba agent test N4, N5, N6

- Mỗi agent tách nhánh `rvt/nc<N>-test` từ commit cuối của `rvt/nc-gop-2`; sửa lỗi trong file của đợt mình, lỗi ở file đợt
  khác hay file gộp thì ghi bàn giao.
- `NcGop2Tests` là chỗ giao nhau chung: đổi thứ tự lệnh, tên tiếng Việt, số lệnh đọc / ghi, `readOnlyHint`, hay để tag /
  kích thước lọt vào `Nc5ListPlaced` thì test này đỏ; sửa cho đúng ý rồi ghi lại. `NcGop1Tests` chỉ so phần lượt 1.
- Test N4: thử thêm kịch bản ngưỡng cộng dồn với `tag_elements` theo nhóm trên mô hình lớn (quá 50 tag trong một lệnh, quá
  50 khi cộng lệnh trước); ghi chú riêng ở `nc4.md` mục "Ghi chú cho bước gộp G2 và test".
- Test N5: phần tử N4 tạo (tag, kích thước) và CAD của N6 đã được kiểm không bị báo trùng ở Revit giả; trên Revit thật nên
  đọc lại điều kiện `FamilyInstance` + `CategoryType.Model` trong `RevitBackend.Nc5.cs` (tag cửa là `IndependentTag`, tag
  phòng là `RoomTag`, không phải `FamilyInstance`). Ghi chú riêng ở `nc5.md`.
- Test N6: dọn ảnh tạm đã có test lối tắt (thư mục sót là lối tắt, lối tắt trong thư mục chụp kèm file bị giữ) và G2 đã
  sửa lối xoá dự phòng của `DeleteFolder` (mục "Lỗi tìm và sửa"); nên rà lại chỗ sửa này. Còn nên thử: thư mục `tmp\` chính là lối tắt, file công tắc `view-images.json` là lối tắt (`File.Delete` xoá lối tắt, không xoá
  đích), tên view có ký tự lạ. Ghi chú riêng ở `nc6.md`.
- CI: N5 từng bị huỷ lượt đầu vì net48 treo ở `SkillHardeningTests` (có từ trước, đạt khi chạy lại). Xem mục "Kết quả CI"
  bên dưới cho lần chạy của G2.

## Đã kiểm thế nào

```
export DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 -p:EnableWindowsTargeting=true   # rồi 2025, 2026, 2027
dotnet test tests/AIchatREVIT.Tests -c Release                                                      # net10.0
dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true                           # biên dịch net48, net8.0, net10.0
```

- Bốn đời Revit: 0 cảnh báo, 0 lỗi, sau gộp N6 và lại sau khi sửa `ViewImageTools.cs`.
- Test net10.0: 1564/1564 (1422 sau K1 + 35 N4 + 47 N5 + 52 N6 = 1556 ngay sau gộp; thêm 5 `NcGop2Tests` và 3 `InlineData`
  của `BuildLayoutTests`).
- `-p:AllTestFrameworks=true`: 0 cảnh báo, 0 lỗi.
- `build.ps1`: kiểm cú pháp bằng PowerShell 7 (Parser, 0 lỗi); chạy thật chỉ trên CI Windows.
- Test Node của máy chủ: không có trên nhánh này (xem "Quyết định tự chọn" 4).

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (máy cloud Linux, không có Revit): 5 lệnh mới chỉ biên dịch bốn đời và chạy trên Revit giả.
  Checklist cho chủ dự án: `docs/checklist-nc4.md`, `-nc5.md`, `-nc6.md` (bản build: `HUONG-DAN-THU-NC4.md` … `-NC6.md`).
- Chưa chạy với Claude Code thật: Claude có nhận khối ảnh MCP không, ảnh tốn bao nhiêu token, Claude có chọn đúng lệnh mới
  theo mô tả không (máy cloud không chạy `claude -p`).
- net48 và net8.0 chỉ chạy thật trên CI Windows; test lối tắt bằng junction chỉ chạy trên Windows.

## Thời gian

Khoảng 1 giờ (chưa tính chờ CI). Tốn nhất: đọc bàn giao ba đợt và kế hoạch, chạy bộ test đầy đủ. Không thấy số token chính
xác.

## Kết quả CI

- Run `48412272470` trên `ac8e9a8`: **bị huỷ** bởi luật `concurrency` của CI (`cancel-in-progress`) vì `80a8628` được đẩy
  ngay sau; không phải lỗi, không tính lượt sửa.
- Run `48412949895` trên `80a8628` (**commit mã cuối**): **xanh** ngay lần đầu, không dùng lượt sửa theo CI (0/3). Job
  "Build và test (Windows)" chạy 21:47–21:55 UTC (khoảng 8 phút). Đọc log:
  - 7 lần build (bốn đời Revit và các bước khác) đều 0 cảnh báo, 0 lỗi;
  - test net48 1564/1564, net8.0 1564/1564, net10.0 1564/1564; 5 test `NcGop2Tests` đạt ở cả ba nền, kể cả
    `ViewImageTempCleanup_NeverDeletesThroughALink` (trên Windows dùng junction thật);
  - thử mở cổng 127.0.0.1 bằng tài khoản thường: net48, net8.0, net10.0 exit code 0;
  - thử cài, cài đè, gỡ, cài lại, nâng cấp từ bản cũ, tài khoản thường: `RESULT: all checks passed.` (dòng "exit code 1"
    duy nhất là bước gỡ khi Revit đang chạy bị từ chối, đúng kỳ vọng);
  - thử tạo PDF của Skill vẽ: net48, net8.0-windows, net10.0-windows exit 0;
  - chụp ảnh giao diện: `UI snapshot exit=0 images=32`.
- Lần này **không gặp** lỗi treo net48 ở `SkillHardeningTests` / `Gd4AttackTests`.
- Commit cuối của nhánh chỉ sửa bàn giao này (`docs/**`, CI bỏ qua).
