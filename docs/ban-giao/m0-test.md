# Bàn giao: bước test M0 (chỗ cắm đợt nâng cấp 2 và đường lệnh xuất)

Nhánh `rvt/m0-test`, tách từ `54d0a22` (commit cuối của `rvt/m0-cho-cam`); `origin/rvt/quy-tac-lam-viec` (`a1f86d1`) đã có
sẵn trong nhánh nên không phải gộp. Agent làm bước này là agent mới, chưa viết phần nào của M0. Máy làm việc: Linux trên
cloud, .NET SDK 10.0.405 theo `global.json`; không có Windows, không có Revit, không chạy Claude Code thật.

Việc: rà mã M0 so với mục M0 của `docs/nang-cap-2/ke-hoach.md` và "Điều kiện xong"; so `tools/list` trước / sau; thử thêm
nhóm `m1-thu` / `m9-thu` trong bản clone tạm; thử phá thư mục xuất, cổng hỏi, giới hạn lệnh xuất; xem lại 7 test cũ M0 đã
đổi; bỏ tên model khỏi kế hoạch; sửa lỗi trong phạm vi M0.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Nhận việc, chạy lại test gốc trên `54d0a22` | `54d0a22` | 1508/1508 (net10.0) |
| Rà mã, thử trong bản clone tạm, sửa lỗi, test mới | `3bf8f47` | 1547/1547 (net10.0); bốn đời Revit build 0 cảnh báo, 0 lỗi; `-p:AllTestFrameworks=true` biên dịch đủ ba nền |
| Bàn giao kết quả CI (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã |

### CI

- Lần 1, run `48412926225` trên `3bf8f47` (**commit mã cuối**): **xanh**. Đọc log (job "Build và test (Windows)"): build bốn
  đời Revit 0 cảnh báo, 0 lỗi; test net48 1547/1547, net8.0 1547/1547, net10.0 1547/1547 (các test lối tắt mới của bước này chạy
  trên Windows ba nền, net48 bằng junction); thử mở cổng 127.0.0.1 ba nền exit code 0; thử cài, cài đè, gỡ, cài lại:
  `RESULT: all checks passed.`; chụp ảnh giao diện `UI snapshot exit=0 images=32`; PDF probe net48, net8.0-windows,
  net10.0-windows exit 0.
- Không có lượt sửa theo CI (giới hạn 3). Không gặp treo ở net48. Commit cuối của nhánh là commit bàn giao này, chỉ sửa tài liệu
  (CI bỏ qua).
- Commit cuối của nhánh là **KM0**.

## Đã kiểm

### 1. `tools/list` trước / sau M0

Đổ `tools/list` (mỗi lệnh một dòng JSON, net10.0) ở `9010c20` (commit ngay trước mã M0) và ở `54d0a22`, so bằng một chương
trình nhỏ ngoài repo (không commit):

- 28 lệnh cả hai bên, cùng thứ tự. **27 lệnh giống từng ký tự.**
- `list_types` chỉ khác `inputSchema.properties.kind`: enum thêm `curtain_wall`, `mullion` ở cuối; mô tả `kind` nối thêm đúng
  một câu " Also: curtain_wall (curtain wall types only; wall lists them too), mullion (curtain wall mullion types)."; mọi phần
  khác của `list_types` giống hệt.
- Tổng độ dài mảng JSON: 50 303 → 50 433 ký tự (+130), khớp bàn giao M0 và mục 6 của `cho-cam-m.md`.

Không thêm ảnh chụp `tools/list` mới vào repo: các làn đợt 1 còn chạy song song có thể đổi mô tả lệnh của mình trước bước gộp
GA, ảnh chụp cố định sẽ đỏ oan. Test cũ `ToolListSnapshotTests` vẫn giữ 16 lệnh gốc nguyên văn và trần 80 000.

### 2. Thêm nhóm theo `cho-cam-m.md` (bản clone tạm, đã xoá)

Trong một worktree tạm của `54d0a22` (ngoài repo, đã xoá), chỉ làm theo `docs/nang-cap-2/cho-cam-m.md`:

- **`m1-thu` (xanh):** `ToolLimits.M1.cs`, `Groups/ThuTools.cs` (nhóm `m1-thu`, một lệnh đọc), một dòng dưới `// m1:`.
- **`m2-thu-export` (xanh), thử đường lệnh xuất từ `src/`:** `Backend.M2.cs` (một thao tác xuất trong `IRevitWriter`),
  `Groups/ExportThuTools.cs` (lệnh `export_thu_notes` viết đúng mẫu mục 2.1: `Exports.Plan` → `ForExport` → `context.Write` →
  `folder.Create()` → `folder.FilePath(…)`), `RevitWriter.M2.cs`, `FakeRevit.M2.cs` (gọi `ExportOp`), `WriteToolSamples.M2.cs`
  (tên mẫu có `..\..\x` và chữ có dấu), `SchemaSamples.M1.cs`, một dòng dưới `// m2:`. Add-in Revit 2025 build 0 cảnh báo;
  toàn bộ test xanh (1508/1508); các test chung tự chạy lệnh xuất (cổng an toàn, mẫu, `Nc0KiemLaiTests` nhánh `export_…`).
  Lần đầu đỏ đúng chỗ: viết số `40` trong schema thì `AdversarialToolTests.ToolCore_HasNoCustomerNumbersOutsideToolLimits` đỏ.
- **`m9-thu` (đỏ đúng như mong đợi):**
  - thêm chỗ giữ `// m9:` và nhóm `m9-thu` dưới nó → `Nc0ChoCamTests.ToolGroupsFile_HasTenPlaceholders_…` và
    `M0StaticTests.ToolListBudget_…` đỏ;
  - đăng ký nhóm `m9-thu` dưới `// m1:` → `Nc0KiemLaiTests.EachUpgradeGroup_…` và `M0StaticTests.ToolListBudget_…` đỏ.
- **Quên từng phần của lệnh xuất (đỏ đúng chỗ):** bỏ `WriteToolSamples.M2.cs` → 3 test đỏ (`SafetyBypassTests.EveryWriteTool_HasASample_…`,
  `Nc0ChoCamTests.NewWriteTool_SampleIsGathered_…`, `Gop.SafetyAndSkillsTests.ComposedToolList_…`); đổi tên file nhóm thành
  `NotesThuTools.cs` → 2 test `M0StaticTests` đỏ (cách mở xuất, `ForExport` ngoài chỗ cho phép); gọi `folder.Create()` trước
  `context.Write` → `M0StaticTests.ExportGroups_GoThroughContextWrite_…` đỏ; thêm tham số `output_folder` →
  `M0StaticTests.ExportCommands_NeverTakeAPathFromClaude` đỏ.

### 3. Rà mã M0 so với kế hoạch

| Mục | Kết quả |
| --- | --- |
| `WriteScope.Export` / `ExportTemporaryTransaction` thêm cuối enum, số cũ giữ | Đạt |
| `RunExport`: từ chối khi `document.IsModifiable`, chạy ngoài Transaction, lỗi lạ thành `ToolException` | Đạt |
| `RunTransaction(temporary: true)` luôn `RollBack`, không đường nào tới `Commit`; vẫn một `new Transaction(` | Đạt (đọc mã). Test tĩnh cũ **không bắt** được việc xoá câu `return` của nhánh tạm (nhánh rơi xuống `Commit`): đã siết, xem "Lỗi tìm được" |
| `WriteIntent.ForExport`: tên `export_`, cách mở xuất, số mục ≥ 1, 0 phần tử, không phá huỷ, không id; hàm dựng thường từ chối cách mở xuất (kể cả ép kiểu số) | Đạt |
| `LargeExport`: quá 20 mục thì hỏi, IFC luôn hỏi, hộp hỏi lỗi là Không, nút mặc định Không (`RevitConfirmation.cs`) | Đạt |
| Lệnh xuất không cộng / không xoá cộng dồn phần tử của lượt | Đạt |
| `MaxExportsPerTurn` đặt lại ở `BeginTurn`; lần bị Không không đếm; lần lỗi giữa chừng có đếm | Đạt |
| `ExportLocations`, `SafePaths` (`TC/Files/`) | Hai lỗ nhỏ, đã sửa (xem dưới) |
| `TypeKind.CurtainWall` / `Mullion` (lõi, `KindNames`, `KindName`, `RevitBackend.GetTypes`, mặc định null) | Đạt |
| Số ở `ToolLimits.M0.cs` | Đạt (5 số, đúng cột "Đề xuất") |
| Năm chỗ giữ `// m1:` … `// m5:` sau `// nc10:` | Đạt |
| Tài liệu chỉ đọc / family editor / không có tài liệu: lệnh xuất bị chặn trước khi chọn thư mục, không hỏi, không đếm | Đạt (test mới) |

### 4. Bảy test cũ M0 đã đổi

| Test | Kết luận |
| --- | --- |
| `Nc0ChoCamTests.ToolGroupsFile_…` | Đúng cần; vẫn đòi đúng chuỗi nc1…nc10 rồi m1…m5, dòng trống trước mỗi chỗ giữ. Không nới |
| `Nc0KiemLaiTests.EachUpgradeGroup_…` | Đúng cần; tên nhóm phải khớp chỗ giữ (`nc<k>-` / `m<k>-`). Không nới (thử `m9-thu` dưới `// m1:` thì đỏ) |
| `ToolListSnapshotTests.NewKinds` | Đúng cần; 16 lệnh gốc vẫn so nguyên văn. Không nới |
| `WriteScopeTests.Intent_DefaultsToNormal_…` | Đúng cần; vẫn đòi đủ tên enum theo thứ tự, `Normal` = 0, giá trị lạ bị từ chối |
| `SafetyBypassTests.SafetyPolicyGate_HasNoSwitchToTurnItOff` | Cần, nhưng nới hơn cần: mọi lớp cổng được có trường tên `_exportsInTurn` kiểu bất kỳ. **Đã siết:** trường đổi được chỉ được là `_unconfirmedInTurn` / `_exportsInTurn`, kiểu `int`, và chỉ trên `SafetyPolicyGate`; sửa chú thích trỏ tới file test không có (`M0/ExportGateTests` → `M0/M0ExportTests`) |
| `Nc2StaticTests` (người gọi `StartNewStairs` / `EditStairs`) | Nới trước cho M3 (thêm đúng một tên file `RevitWriter.M3.cs`), vẫn đòi `RevitWriter.Nc2.cs` có gọi; chấp nhận, không đổi |
| `Nc0KiemLaiTests.EveryWriteTool_Declares…` | Đúng cần; nhánh `export_…` chặt hơn lệnh ghi (mô hình không đổi, khai 0, có file). Đã thử bằng `m2-thu-export` |

`ToolHarness.Dispose` (xoá thư mục xuất tạm) không đổi kỳ vọng nào.

### 5. Tên model

Đổi dòng ở mục 3.7 của `docs/nang-cap-2/ke-hoach.md` thành "model và mức suy luận theo mục "Triển khai theo giai đoạn" của
CLAUDE.md". Quét `docs/`, `src/`, `tests/`: không còn tên model trong các file M0 và `docs/nang-cap-2/`. Ngoài phạm vi M0, còn
tên model trong `docs/ke-hoach-trien-khai.md` (tài liệu luồng chính giữ): không sửa, ghi lại để luồng chính xem.

## Lỗi tìm được và đã sửa

1. **Lối tắt cấy sau `folder.Create()` không bị bắt khi đặt tên file** (`ExportLocations.cs`). `FilePath` chỉ kiểm từ thư mục
   của lần xuất trở xuống; nếu `AIchatREVIT`, `Xuat` hay thư mục dự án bị đổi thành lối tắt sau khi tạo thư mục (lúc Revit đang
   ghi file trước), tên file kế tiếp trỏ ra ngoài mà không báo. Sửa: `FilePath` kiểm từ gốc Documents (`checkRootForLink: false`)
   qua mọi chặng. Test: `M0AttackTests.AShortcutPlantedAfterCreate_…` (4 tầng; trước khi sửa 3 tầng đỏ).
2. **Dòng chi tiết của hộp hỏi xuất mang được ký tự xuống dòng** (`Safety.cs`, `ForExport`). Tên sheet do Claude đặt có
   `\r\n` thì thành dòng riêng trong hộp hỏi (vd "Người dùng đã đồng ý, bấm Có."). Sửa: `ForExport` đổi mọi ký tự điều khiển và
   U+2028 / U+2029 trong chữ "xuất gì", định dạng, thư mục, dòng chi tiết thành khoảng trắng. Test:
   `M0AttackTests.ExportQuestion_DetailLinesFromClaude_CannotAddLinesOfTheirOwn`.
3. **Tên thiết bị có chữ số mũ** (`SafePaths.cs`). Windows coi `COM¹`…`COM³`, `LPT¹`…`LPT³` là thiết bị; danh sách thiếu. Thư
   mục xuất không bị ảnh hưởng (`CleanName` đổi ký tự ngoài ASCII thành `_`), nhưng M5 đọc file thư viện bằng `SafePaths`. Sửa:
   thêm sáu tên. Test: `M0AttackTests.MoreEscapes_AreRefusedBySafePaths`, `AbsoluteCandidates_…`.
4. **Test tĩnh của Transaction tạm không chặn được nhánh rơi xuống `Commit`** (`M0StaticTests`). Đã thử: xoá câu
   `return new WriteOutcome<T>(…)` trong nhánh `if (temporary)` thì test cũ vẫn xanh. Siết: nhánh tạm phải kết thúc bằng `return`
   ngay trước `status = transaction.Commit();`, chỉ một chỗ truyền `temporary:` và không gán `temporary` ngoài giá trị mặc định
   `false`. Thử lại phép xoá: test đỏ.
5. **`SafetyBypassTests` nới hơn cần** (mục 4 ở trên): đã siết.

## Test mới (`tests/AIchatREVIT.Tests/Tools/M0/M0AttackTests.cs`, 39 ca)

- 38 tên sheet độc qua lệnh xuất thử (`..`, đường tuyệt đối Windows / Linux, đường mạng, `\\?\`, `CON`, `nul.pdf`, `COM¹`, `a:b`,
  `::$DATA`, dấu chấm / khoảng trắng cuối, 200 ký tự, chữ ngoài Latin, ký tự RTL, chữ toàn khổ `．．／`, `∕`, `⁄`, `%USERPROFILE%`,
  `\0`, `\r\n`, emoji): mọi file nằm đúng trong thư mục xuất mới, tên ASCII một chặng, không trùng (không ghi đè), cả cây Documents
  tạm chỉ có đúng các file đó.
- 12 tên dự án độc (đường tuyệt đối, đường mạng, `CON.rvt`, `::$DATA`, xuống dòng kèm câu "đã đồng ý", toàn khổ, RTL, rỗng): một
  thư mục an toàn dưới `Xuat`, hộp hỏi không có dòng mới từ tên dự án.
- Lối tắt cấy sau `Create` (4 tầng) và trước `Create` (không thư mục nào hiện ở đích lối tắt); đuôi file sai; đặt tên file trước
  khi tạo thư mục.
- Tài liệu chỉ đọc / family editor / không có tài liệu: lệnh xuất (thường và IFC) bị chặn, không hỏi, không tạo thư mục, không đếm.
- Lệnh xuất lỗi giữa chừng (Revit giả ném lỗi) và lệnh xuất cố đổi mô hình: rollback, báo lỗi, vẫn bị đếm vào giới hạn mỗi lượt;
  lượt mới đếm lại; giới hạn xuất không chặn lệnh ghi thường và lệnh ghi không tiêu lượt xuất.
- Không ở hộp hỏi `LargeExport` (xuất lớn và IFC): không thư mục, không file, không đếm, mô hình và `UndoSteps` không đổi.
- Không giả được ý định xuất: ép kiểu số sang cách mở xuất, tên sai hoa thường / có khoảng trắng đầu, cách mở `StairsEdit` /
  số lạ, số mục âm.
- Revit giả: thêm `FakeRevit.ModelTitle` (tên dự án đặt được, mặc định "Project1") để thử tên dự án độc.

Tổng: 1508 → 1547 test (net10.0).

## Kết quả build và test (máy cloud)

- Add-in Revit 2024, 2025, 2026, 2027 (`-p:EnableWindowsTargeting=true`): 0 cảnh báo, 0 lỗi.
- `dotnet test tests/AIchatREVIT.Tests -c Release`: 1547/1547 (net10.0).
- `-p:AllTestFrameworks=true`: biên dịch đủ ba nền (net48, net8.0, net10.0), 0 cảnh báo, 0 lỗi.
- Test Node của máy chủ: nhánh này (tách từ K1 của đợt 1) **không có thư mục `server/`** và CI không có bước Node, nên không có
  gì để chạy.

## Đối chiếu "Điều kiện xong" của M0

| Điều kiện | Kết quả |
| --- | --- |
| Build bốn đời 0 cảnh báo | Đạt (máy cloud, CI run `48412926225`) |
| Toàn bộ test xanh máy cloud và CI ba nền | Đạt: máy cloud 1547/1547 (net10.0); CI net48, net8.0, net10.0 đều 1547/1547 |
| `tools/list` của mọi lệnh cũ giống hệt trước M0 trừ câu `kind` mới | Đạt (mục 1) |
| `cho-cam-m.md` đủ để làm theo | Đạt (thử `m1-thu`, `m2-thu-export`); thêm hai ghi chú cho M2 và chữ số mũ cho M5 |
| Bàn giao M0 có bảng con số | Đạt |

## Chưa kiểm được

- **Chưa chạy trên Revit thật, chưa chạy trên Windows** (ngoài CI): `RunExport`, Transaction tạm, đọc tường kính / đố chỉ kiểm
  biên dịch và đọc mã. Lối tắt Windows (junction) và net48 chỉ chạy trên CI.
- Chặng giữa `PickFreeName` và `Directory.CreateDirectory` trong `Create()` vẫn còn khe rất ngắn: lối tắt cấy đúng lúc đó làm
  thư mục rỗng được tạo ở đích lối tắt (lệnh vẫn báo lỗi, không file nào được ghi). Người cấy được lối tắt vào Documents đã có
  quyền của chính khách; không sửa thêm.
- Đường dẫn tuyệt đối truyền vào `SafePaths` trên Windows được `Path.GetFullPath` bỏ dấu chấm / khoảng trắng cuối trước khi kiểm
  (đường đã chuẩn hoá là đường thật được dùng, nên vẫn an toàn); trên Linux thì bị từ chối. M5 nên truyền đường tương đối.
- Transaction tạm của IFC với phần tử workshared người khác giữ: cần Revit thật.

## Lỗi ngoài phạm vi M0 (không sửa)

- `SafetyTexts.DetailLines` (dùng cho mọi lệnh ghi, có từ giai đoạn 4) không bỏ ký tự xuống dòng trong dòng chi tiết; M0 chỉ làm
  sạch phần của lệnh xuất (trong `ForExport`). Tên do Claude đặt ở lệnh ghi khác có thể tạo dòng riêng trong hộp xác nhận.
  Đề xuất một bước sửa riêng (đổi chung ở `DetailLines`).
- `docs/ke-hoach-trien-khai.md` còn tên model (tài liệu luồng chính giữ).

## Ghi chú cho M1 / M2 / M3

- **M2:** gọi `folder.FilePath(…)` ngay trước mỗi lần Revit ghi một file (đã ghi vào mục 2.1 của `cho-cam-m.md`). Tên file do
  Revit tự đặt (PDF gộp, DWG nhiều file) thì kiểm lại sau xuất rằng mọi file mới nằm trong `folder.FullPath`. Đường dẫn đầy đủ có
  thể gần 260 ký tự khi Documents dài (gốc + `AIchatREVIT\Xuat\` + 80 + 20 + 80 + đuôi): thử trên Windows với Revit 2024
  (net48). Documents chuyển hướng lên ổ mạng (máy công ty) thì không xuất được (quyết định tự chọn 7 của M0): đáng hỏi chủ dự án.
- **M2:** lệnh xuất lỗi giữa chừng vẫn bị đếm vào `MaxExportsPerTurn` (chặn Claude lặp lại lệnh lỗi); câu lỗi nên nói rõ để
  Claude không thử mãi.
- **M1, M3:** không có ghi chú thêm ngoài `cho-cam-m.md` (đã thử thêm nhóm `m1-…` theo đúng tài liệu: xanh).
- **M5:** dùng `SafePaths` với đường tương đối; tên file trong thư viện có thể có chữ Unicode hợp lệ (tên tiếng Việt), `SafePaths`
  không chặn Unicode (đúng), nhưng nếu đưa đường dẫn cho API cũ dùng bảng mã ANSI thì cần kiểm chữ toàn khổ (`．`, `／`, `＼`).

## Con số chờ chủ dự án duyệt

Không có số mới. Bước này không đổi số nào của M0 (bảng ở `docs/ban-giao/m0.md`).

## Quyết định tự chọn

1. Không thêm ảnh chụp `tools/list` sau M0 vào repo (lý do ở mục 1); so một lần, ghi kết quả ở đây.
2. Làm sạch chữ hộp hỏi ngay trong `ForExport` (phạm vi M0), không sửa `DetailLines` chung (ngoài M0).
3. `FakeRevit.ModelTitle` để thử tên dự án độc (một thuộc tính, mặc định giữ "Project1" nên mọi test cũ không đổi).
4. Giữ phần nới trước của `Nc2StaticTests` cho `RevitWriter.M3.cs` (đúng một tên file, vẫn đòi file của N2).

## Thời gian

Theo đồng hồ máy cloud: clone 21:26, xong mã và test 21:46, đẩy 21:46, CI xong 21:56 ngày 09/12/2026. Phần tốn nhất: thử nhóm `m1-thu` /
`m2-thu-export` / `m9-thu` (mỗi lần chạy toàn bộ test khoảng 20–40 giây, 9 lần) và đọc mã cổng an toàn, `ExportLocations`. Không
xem được số token chính xác.
