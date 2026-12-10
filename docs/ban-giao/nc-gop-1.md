# Bàn giao: bước gộp G1 của đợt nâng cấp 1 (lượt 1: N1, N2, N3)

Nhánh `rvt/nc-gop-1`, tách từ `617d620` (cuối test N0, `rvt/nc0-test`). Agent làm bước này là agent mới, chưa viết N1, N2,
N3. Máy làm việc: Linux trên cloud, .NET SDK 10.0.405 theo `global.json` (mục "Môi trường máy cloud" của
`docs/ban-giao/chuoi-cloud.md`); không có Windows, không có Revit, không chạy Claude Code thật.

Việc: mục 3.3 bước 2, mục 3.4, đoạn "Gộp G1" cuối phần lượt 1, mục 5, 6 của `docs/nang-cap/ke-hoach.md`: gộp ba nhánh đợt,
gỡ chỗ chồng, build bốn đời, chạy toàn bộ test, đọc CI, cập nhật các file dùng chung chỉ bước gộp được sửa.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Gộp `origin/rvt/quy-tac-lam-viec` (`290e327`) | `421fd21` | Chỉ `CLAUDE.md`, không chồng |
| Gộp N1 `origin/rvt/nc1-xoay-phong-lo-mo` (`53cc272`) | `f66d00e` | Không chồng |
| Gộp N2 `origin/rvt/nc2-dam-mai-cau-thang` (`2397eec`) | `d0498c8` | `ToolGroups.cs` git tự gộp (dòng N1, N2 ở hai chỗ giữ riêng) |
| Gộp N3 `origin/rvt/nc3-view-sheet-schedule` (`0a02c65`) | `d7f9d25` | `ToolGroups.cs` git tự gộp; ngay sau gộp: bốn đời build 0 cảnh báo, test 1267/1267 (net10.0) |
| Test chỗ giao nhau, file dùng chung, bàn giao | `1f6052e` (**commit mã cuối**) | 1274/1274 (net10.0); `-p:AllTestFrameworks=true` 0 cảnh báo, 0 lỗi |
| Ghi kết quả CI (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã |

Bị ngắt giữa chừng thì: `git log` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Đã kiểm thế nào" rồi làm tiếp từ mốc
chưa có dấu xong.

### CI

Run `48338144570` trên `1f6052e` (commit mã cuối): **xanh** lần đầu, ba nền 1274/1274. Chi tiết ở mục "Kết quả CI" cuối file.

## Đã gộp

| Nhánh | Tip | Lệnh mới | Nhóm (`src/AIchatREVIT.Tools.Core/Groups/`) |
| --- | --- | --- | --- |
| N1 `rvt/nc1-xoay-phong-lo-mo` | `53cc272` | `rotate_elements`, `mirror_elements`, `create_rooms`, `list_rooms`, `create_openings` | `nc1-transform`, `nc1-room`, `nc1-opening` |
| N2 `rvt/nc2-dam-mai-cau-thang` | `2397eec` | `create_beams`, `create_roof`, `create_stairs` | `nc2-beam`, `nc2-roof`, `nc2-stairs` |
| N3 `rvt/nc3-view-sheet-schedule` | `0a02c65` | `list_views`, `create_views`, `create_sheets`, `create_schedule` | `nc3-view`, `nc3-sheet`, `nc3-schedule` |

Sau gộp: **28 lệnh Revit** (7 đọc, 21 ghi) cùng 2 lệnh đọc skill (`list_skills`, `read_skill`), tổng **30 lệnh MCP**.
Thứ tự trong `tools/list`: 16 lệnh cũ (`core`), rồi nhóm N1, N2, N3 theo chỗ giữ trong `ToolGroups.cs`, rồi hai lệnh skill.

## Chỗ chồng

- Chỉ `src/AIchatREVIT.Tools.Core/ToolGroups.cs`, đúng như kế hoạch dự kiến: ba dòng của mỗi đợt nằm dưới chỗ giữ
  `// nc1:`, `// nc2:`, `// nc3:` riêng, cách nhau một dòng trống và một dòng chú thích, nên git tự gộp, không có xung đột
  phải gỡ tay. Đã đọc lại file sau gộp: đủ 9 dòng, đúng chỗ, chú thích chỗ giữ của N4…N10 còn nguyên.
- `RevitTransactions.cs` chỉ N2 sửa; `StaticRulesTests.cs` chỉ N2 thêm một `[Fact]`; không đợt nào khác chạm. Không có file
  nào khác bị cả hai đợt sửa.
- Không phải sửa mã trong file của đợt nào để build / test xanh.

## Độ dài `tools/list`

| Đo | Ký tự | Trần `MaxToolListChars` |
| --- | --- | --- |
| Danh mục lệnh Revit (`ToolCatalog`, 28 lệnh; cách đo của `ToolListSnapshotTests`) | 50 284 | 80 000 |
| Mảng `tools` thật qua MCP HTTP (28 + 2 lệnh skill; test mới `NcGop1Tests`) | 51 916 | 80 000 |

Còn khoảng 28 000 ký tự cho lượt 2 (N4 kích thước / tag, N5 kiểm lỗi, N6 ảnh view / CAD). Theo bàn giao N3, riêng N3 chiếm
7 831 ký tự; với tốc độ đó ba đợt lượt 2 có thể chạm sát trần, bước gộp G2 cần đo lại.

## Test chỗ giao nhau

Các cơ chế gom tự động của N0 nay chạy trên cả ba đợt cùng lúc; tất cả xanh, không phải sửa:

- `WriteToolSamples` gom mẫu của `Core`, `Nc1`, `Nc2`, `Nc3` (reflection, `[WriteToolSampleSet]`): không trùng mẫu;
  `SafetyBypassTests` có mẫu cho cả 21 lệnh ghi; `Gd4AttackTests` chạy mọi mẫu trên cùng một Revit giả (toạ độ mẫu của ba
  đợt không chồng nhau) và kiểm lệnh tạo khai đúng số phần tử tạo ra.
- `SchemaSamples` (`[SchemaSampleSet]`) gom mẫu của ba đợt; `SchemaTests` đếm theo danh mục.
- `StaticRulesTests` đếm `context.Write(` trong `Tools.Core` = số lệnh ghi của danh mục (21); `RevitWriter*`, `RevitBackend*`,
  `RevitCompat*` của ba đợt theo đúng luật file phụ.
- `McpRebuildWithSkillsTests` (MCP dựng lại cổng nghe) đếm theo danh mục: đủ 28 + 2 lệnh, cùng mã Bearer.
- `ToolListSnapshotTests`: 16 lệnh cũ vẫn giống từng ký tự ảnh chụp trước N0.

Test mới của bước gộp, `tests/AIchatREVIT.Tests/Gop/NcGop1Tests.cs` (3 test):

- `Catalog_IsTheOld16ThenN1N2N3_InTheOrderOfTheirPlaceholders`: thứ tự nhóm, 12 lệnh mới đúng thứ tự sau 16 lệnh cũ, không
  trùng tên lệnh, không trùng tên tiếng Việt giữa các đợt (dòng trạng thái khung chat), lượt 1 thêm 2 lệnh đọc và 10 lệnh
  ghi. So phần đầu danh sách nhóm để G2, G3 không phải sửa.
- `TurnTotal_AddsUpAcrossBatches_DeclinedLeavesTheModelUnchanged_AndANewTurnStartsFromZero`: ngưỡng cộng dồn một lượt chat
  cộng lệnh của hai đợt (30 dầm N2 rồi 21 lỗ shaft N1 = 51 > 50: lệnh thứ hai bị hỏi, hộp hỏi ghi 30 phần tử trước đó; bấm
  Không thì mô hình không đổi; lượt mới thì chạy không hỏi).
- `McpToolsList_WithTheSkillTools_HasEveryToolOnce_AndStaysUnderTheLengthCeiling`: `tools/list` qua MCP HTTP thật (có hai
  lệnh skill) đủ tên, đúng thứ tự, dưới trần.

## File dùng chung đã sửa

- `README.md`: đoạn "Đợt nâng cấp 1, lượt 1" (12 lệnh mới, 28 + 2 lệnh, độ dài `tools/list`, link bàn giao, kế hoạch,
  checklist); khối "Cấu trúc" (lõi 28 lệnh, nhóm ở `Groups/`); mục "Build và test" thêm một gạch về file của đợt nâng cấp;
  mục "Thử trên Revit" thêm checklist N0…N3.
- `docs/tong-quan.md`: dòng cập nhật, sơ đồ các phần (28 lệnh, 7 đọc, 21 ghi), mục "Tài liệu", một dòng bảng tiến độ.
- `build.ps1`: chép thêm `docs/checklist-nc0.md` … `checklist-nc3.md` thành `out/HUONG-DAN-THU-NC0.md` … `-NC3.md`, cùng
  cách chép checklist giai đoạn cũ (chỉ ra `out/`, không vào bộ cài). `HUONG-DAN-THU.md` vẫn là `checklist-gd7.md`
  (`BuildLayoutTests` đòi checklist giai đoạn số lớn nhất). Kiểm cú pháp bằng `pwsh` (Parser, 0 lỗi).
- `tests/AIchatREVIT.Tests/BuildLayoutTests.cs`: thêm 4 dòng `InlineData` cho bốn checklist mới (test đòi `build.ps1` chép
  và file tồn tại).
- `docs/viet-skill-ve.md`: danh sách lệnh skill được dặn dùng, thêm `list_elements`, `move_elements`, `copy_elements` (bước
  test tổng thể, trước đây còn thiếu) và 12 lệnh của lượt 1, chia nhóm đọc / vẽ / bản vẽ / sửa / xoá.
- `CLAUDE.md`, mục "Build và test": một gạch cho lượt 1 (lệnh mới, file con số `ToolLimits.Nc1/2/3.cs`, test gộp, checklist
  trong `build.ps1`).

Không đụng `src/` (kể cả `src/AIchatREVIT.Device/` — nhánh này chưa có), `server/apps-script/`, phần skill `Admin`,
`docs/ban-giao/chuoi-cloud.md`, CI, bộ cài.

## Lỗi tìm và sửa

- Không có lỗi trong file của đợt nào: sau gộp bốn đời build 0 cảnh báo, 1267/1267 test xanh ngay.
- `docs/viet-skill-ve.md` thiếu ba lệnh của bước test tổng thể (`list_elements`, `move_elements`, `copy_elements`): bổ sung
  cùng lúc với lệnh lượt 1 (file dùng chung, bước gộp được sửa).

## Con số chờ chủ dự án duyệt

Bước gộp không thêm con số nào khách gặp. Gom tham chiếu:

| Đợt | Bảng | Số dòng | Ở đâu trong mã |
| --- | --- | --- | --- |
| N1 | `docs/ban-giao/nc1.md`, mục "Con số chờ chủ dự án duyệt" | 6 (số kế hoạch 1–5, 44) | `src/AIchatREVIT.Tools.Core/ToolLimits.Nc1.cs` |
| N2 | `docs/ban-giao/nc2.md`, cùng mục | 6 (số 6–11; số 10 `MaxStairs` không dùng vì mỗi lần một cầu thang) | `ToolLimits.Nc2.cs` |
| N3 | `docs/ban-giao/nc3.md`, cùng mục | 12 + 1 dùng lại (6 số theo kế hoạch 12–17; 6 số mới N3: `DefaultListViews` 100, `MaxListViews` 200, `MaxSectionDepthMm` 100 000, `SheetMarginMm` 20, `SheetViewGapMm` 10, khổ không khung tên 841 × 594) | `ToolLimits.Nc3.cs` |

Số 45 (`MaxToolListChars` 80 000, số trong test) giữ nguyên; sau G1 dùng 51 916.

## Quyết định tự chọn

Của các đợt (tham chiếu, không lặp lại): N1 10 điểm (`docs/ban-giao/nc1.md`), N2 8 điểm (`nc2.md`; đáng chú ý: một cầu
thang mỗi lần gọi, đua mái bằng dời đường bao, không tự tạo lan can), N3 11 điểm (`nc3.md`; đáng chú ý: `create_sheets` nhận
id view thay cho tên, mặt cắt nhìn sang trái của start → end và tự kiểm hướng trên Revit thật).

Của bước gộp:

1. **Chép cả `checklist-nc0.md`** vào `out/` (giao việc chỉ nêu nc1–nc3): bước 3 của checklist N0 (đọc loại dầm, mái, cầu
   thang… trên Revit thật) vẫn chờ chủ dự án làm; thêm một file vào `out/` không tốn gì và bỏ được.
2. **Tên file trong `out/`**: `HUONG-DAN-THU-NC<N>.md`, theo mẫu `HUONG-DAN-THU-GD<N>.md`.
3. **Đo `tools/list` qua MCP thật** (có lệnh skill) trong test gộp, ngoài cách đo danh mục của N0: đó là thứ Claude Code
   nhận mỗi lượt. Dùng chung hằng `ToolListSnapshotTests.MaxToolListChars`, không thêm số mới.
4. **Không sửa dòng "Trạng thái" đầu `README.md`** (còn ghi giai đoạn 3, có từ trước): chỉ thêm đoạn của lượt 1, để không
  viết lại đoạn của bước khác.

## Ghi chú cho ba agent test N1, N2, N3

- Mỗi agent tách nhánh `rvt/nc<N>-test` từ commit cuối của `rvt/nc-gop-1`; sửa lỗi trong file của đợt mình, lỗi ở file
  đợt khác hay file gộp thì ghi bàn giao.
- `NcGop1Tests` là chỗ giao nhau chung: đợt nào đổi tên tiếng Việt, thứ tự lệnh trong nhóm, hay số lệnh đọc / ghi thì test
  này đỏ; sửa cho đúng ý rồi ghi lại.
- Ngưỡng cộng dồn giữa các đợt đã có một kịch bản (dầm + shaft). Test N2, N3 có thể thêm kịch bản của mình (vd
  `create_sheets` với nhiều view đếm cả khung view vào tổng).
- Ghi chú riêng của từng đợt cho bước test vẫn ở mục "Ghi chú cho bước gộp G1 và test" của `nc1.md`, `nc2.md`, `nc3.md`
  (N1: xoay / lật phần tử phụ thuộc chéo, lỗ mở trên mái dốc, phòng ở tầng không có mặt bằng; N2: đường bao mái lõm nhiều
  khe, loại thang không nhận bề rộng; N3: hướng nhìn mặt cắt, vùng xếp view khi khung tên có cột thông tin).
- CI: lần chạy của N3 từng treo ở net48, nhóm test Skill vẽ / `Gd4AttackTests` (có từ trước N3, đạt khi chạy lại); N0 test
  từng đỏ một lần `RestartedServer_HasNewPortAndToken_OldTokenIsUseless` trên net48. Xem mục "Kết quả CI" bên dưới cho lần
  chạy của G1.

## Đã kiểm thế nào

```
export DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 -p:EnableWindowsTargeting=true   # rồi 2025, 2026, 2027
dotnet test tests/AIchatREVIT.Tests -c Release                                                      # net10.0
dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true                           # biên dịch net48, net8.0, net10.0
```

- Bốn đời Revit: 0 cảnh báo, 0 lỗi (bước gộp không đổi `src/`, nên bản build sau gộp N3 là bản cuối).
- Test net10.0: 1274/1274 (1148 của N0 + 38 N1 + 33 N2 + 48 N3 = 1267 ngay sau gộp; thêm 3 `NcGop1Tests` và 4
  `InlineData` của `BuildLayoutTests`).
- `-p:AllTestFrameworks=true`: 0 cảnh báo, 0 lỗi.
- `build.ps1`: kiểm cú pháp bằng PowerShell 7 (Parser, 0 lỗi); chạy thật chỉ trên CI Windows.

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (máy cloud Linux, không có Revit): 12 lệnh mới chỉ biên dịch bốn đời và chạy trên Revit
  giả. Checklist cho chủ dự án: `docs/checklist-nc1.md`, `-nc2.md`, `-nc3.md` (bản build: `HUONG-DAN-THU-NC1.md` …), cùng
  bước 3 của `docs/checklist-nc0.md`.
- Chưa chạy với Claude Code thật: Claude có chọn đúng lệnh mới theo mô tả không (máy cloud không chạy `claude -p`).
- net48 và net8.0 chỉ chạy thật trên CI Windows.

## Thời gian

Khoảng 1 giờ (chưa tính chờ CI). Tốn nhất: đọc bàn giao ba đợt và kế hoạch, chạy bộ test đầy đủ ba lần. Không thấy số token
chính xác.

## Kết quả CI

- Lần 1, run `48338144570` trên `1f6052e` (**commit mã cuối**, commit "G1: …"): **xanh** ngay lần đầu, không dùng lượt sửa
  theo CI (0/3). Job "Build và test (Windows)" chạy 15:35–15:41 UTC (khoảng 6,5 phút). Đọc log:
  - build bốn đời Revit 0 cảnh báo, 0 lỗi;
  - test net48 1274/1274, net8.0 1274/1274, net10.0 1274/1274 (bốn dòng checklist mới của `BuildLayoutTests` đạt ở cả ba
    nền);
  - thử mở cổng 127.0.0.1 bằng tài khoản thường: net48, net8.0, net10.0 exit code 0;
  - thử cài, cài đè, gỡ, cài lại, nâng cấp từ bản cũ, tài khoản thường: `RESULT: all checks passed.` (dòng "exit code 1"
    ở bước 5b là gỡ cài đặt bị từ chối khi Revit đang chạy, đúng kỳ vọng);
  - thử tạo PDF của Skill vẽ: net48, net8.0-windows, net10.0-windows exit 0;
  - chụp ảnh giao diện: `UI snapshot exit=0 images=32` (blank=0, failed=0).
- Lần này **không gặp** lỗi treo net48 ở nhóm test Skill vẽ / `Gd4AttackTests` mà N3 báo; cả job xong trong khoảng 6,5
  phút. Bước test vẫn nên để ý nếu gặp lại (bằng chứng cũ: run `48326421684` của N3).
- Commit cuối của nhánh chỉ sửa bàn giao này (`docs/**`, CI bỏ qua).
