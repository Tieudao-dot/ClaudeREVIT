# Bàn giao: đợt nâng cấp 2, bước gộp GB (lượt B: M4, M5)

Nhánh `rvt/m-gop-b`, tách từ `0452198` (KA, cuối `rvt/m-khep-a`). Agent làm bước này chưa viết hay test đợt nào của đợt 2. Máy làm
việc: Linux trên cloud, .NET SDK 10.0.405 theo `global.json`, Node 22, PowerShell 7 (chỉ kiểm cú pháp); không có Windows, không
có Revit, không chạy Claude Code thật.

Theo mục 3.4 (bước 2 "Gộp"), 3.6, 3.7 (dòng GB) của `docs/nang-cap-2/ke-hoach.md`. Không gộp nhánh nào của đợt 1: phần sửa của test
N10 và NT (`rvt/nc-test-tong`) vào ở bước gộp cuối MG.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Gộp `origin/rvt/m4-tuong-kinh-mai-phong` (`099543e`) | `3361e35` | không chồng (M4 tách thẳng từ KA; cây giống hệt tip M4, 2574/2574 trên nhánh M4) |
| Gộp `origin/rvt/m5-dat-family` (`3458d4c`) | `eef4175` | chồng 1 file (bảng dưới); 2604/2604 (net10.0) |
| Gộp `origin/rvt/quy-tac-lam-viec` (`a1f86d1`) | — | "Already up to date" (đã nằm trong KA), không có commit gộp |
| Việc gom, test chỗ giao nhau, bàn giao | `81a228d` (commit mã cuối) | 2612/2612 (net10.0); bốn đời 0 cảnh báo; Node 139/139 |
| CI của `81a228d` | run `48495992928` | **xanh** lượt đầu (mục CI) |
| Bàn giao kết quả CI (chỉ tài liệu) | commit cuối của nhánh | không đổi mã |

Bị ngắt giữa chừng thì: `git log --first-parent` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Build và test".

## Chỗ chồng và cách gỡ

| File | Cách gỡ |
| --- | --- |
| `tests/AIchatREVIT.Tests/Gop/MGopATests.cs` (test của GA, viết cứng 44 lệnh, "9 lệnh lượt A nằm cuối") | M4 nới thành `SkipWhile(…).Take(9)`, `Take(4)` nhóm, `>= 44`; M5 sửa chặt hơn: tách phần lượt B (nhóm `m4-` / `m5-`, hàm `IsLuotB`), kiểm lượt B nằm cuối, 9 lệnh lượt A nằm cuối phần trước lượt B, nhóm lượt A đúng 4. Lấy bản M5 (giữ được ý của test GA với cả hai lượt) và **chốt số chính xác**: `luotB.Count == 6`, `names.Count - luotB.Count == 44`, `names.Count == 50`. Không còn kiểm lỏng `>=` nào |

`ToolGroups.cs` gộp tự động (mỗi bên một dòng dưới `// m4:` / `// m5:`). `FakeRevit.Nc1.cs` (M4 sửa một dòng: vùng kín tính cả
đường phân phòng) chỉ M4 sửa, gộp tự động; test N1 vẫn xanh. Không có chỗ chồng ở `FakeRevit.cs`, `WriteToolSamples*`,
`SchemaSamples*`, `SafetyServices.cs`, `StaticRulesTests`, `SafetyBypassTests`. Mọi test của hai đợt giữ nguyên, không bỏ, không tắt.

**Số lệnh:** brief dự kiến 47; đếm thật trên nhánh là **50** (44 sau lượt A + 3 của M4 + 3 của M5). Số 47 trong bàn giao M5 là số
sau riêng M5 (chưa có M4).

## `tools/list` trên commit mã cuối

Đo bằng `MGopBTests.ToolsList_DuLenhHaiDot_50Lenh_DungTenDungThuTu_DuoiTran` qua MCP HTTP thật (net10.0):

| | Số lệnh | Ký tự |
| --- | --- | --- |
| Sau KA | 44 | 70 977 / 80 000 |
| Sau gộp M4 + M5 (chưa gợi ý `list_types`) | 50 | 77 707 / 80 000 |
| **Sau GB** | **50** (48 lệnh Revit: 12 đọc, 36 ghi / xuất; + 2 skill) | **77 776** / 80 000 |
| Riêng M4 (cách đo `M0StaticTests.Budget`, mỗi lệnh + 1) | 3 | 3 503 / 3 600 |
| Riêng M5 | 3 | 3 227 / 3 600 |
| Gợi ý M5 trong mô tả `kind` của `list_types` (GB thêm) | | +69 |
| **Còn lại** | | **2 224** |

Không vượt trần, không rút mô tả lệnh nào, không nâng trần.

## Việc gom đã làm

| Việc | Kết quả |
| --- | --- |
| Số lần nạp family theo lượt chat (M5, quan trọng) | `src/AIchatREVIT.Addin/SafetyServices.cs` (`Guard`): hàm báo lượt mới của `GuardedChatBackend` nay là `() => { gate.BeginTurn(); FamilyLibrarySession.Shared.NewChatMessage(); }`, cùng chỗ, cùng lúc cổng an toàn biết lượt mới (sau khi khách đã đồng ý lần chạy đầu, trước khi gửi gì tới Claude). Luật cũ giữ nguyên: chỉ `SafetyServices.cs` gọi `BeginTurn`, đúng một lần, `GuardedChatBackend` gọi sau kiểm đồng ý và trước `_inner.RunTurnAsync`; ba test so chuỗi (`SafetyBypassTests.Static_OnlyTheChatPanelStartsATurn`, `Nc6WiringAndLogTests`, `DeviceAttackTests.Addin_ChatBackend_GoesThrough…`) nay so chuỗi mới, bỏ qua khác biệt khoảng trắng / xuống dòng. `NghiemThuRig` gọi y như vậy (`Revit.FamilyLibrary.NewChatMessage()`). Test mới: lượt mới đặt lại bộ đếm (đường thật) và test tĩnh chỉ `SafetyServices.cs` gọi `NewChatMessage` |
| `Types` vào ảnh chụp hoàn tác của `FakeRevit` | Làm (gọn): `UndoStep` giữ bản sao danh sách `Types`; Ctrl+Z và rollback trả lại. Bỏ `M5SyncTypes` và `_m5LoadedTypeIds` khỏi `FakeRevit.M5.cs`, bỏ hai lời gọi trong `M5LibraryTests`, `NghiemThu/M5Tests` (các khẳng định "loại của family đã mất sau Ctrl+Z" giữ nguyên, nay chứng minh ảnh chụp). Toàn bộ test cũ xanh, không test nào phải sửa thêm |
| Gợi ý `list_types` cho family `hosted` / `work_plane` (M5 ghi) | Làm: nối một câu vào mô tả tham số `kind` ("Family types placed hosted or work_plane: use place_hosted_families."), +69 ký tự. Không đổi kết quả lệnh, không đổi cột `placeable`; `ToolListSnapshotTests` cho phép nối câu vào mô tả `kind` (như M0) |
| `README.md` | Đoạn "Đợt nâng cấp 2, lượt B" kèm bảng 6 lệnh, số lệnh và độ dài `tools/list`; số lệnh ở khối "Cấu trúc" (42 → 48); checklist M4, M5 ở mục thử tay. Chỉ thêm, không viết lại đoạn khác |
| `docs/tong-quan.md` | Dòng "Cập nhật", số lệnh ở sơ đồ, dòng tài liệu đợt 2, hàng tiến độ lượt B |
| `build.ps1`, `BuildLayoutTests` | Chép `docs/checklist-m4.md`, `checklist-m5.md` thành `out/HUONG-DAN-THU-M4.md`, `-M5.md` (giữ đủ GD1–GD6, NC0–NC10, M0–M3, `VIET-SKILL-VE.md`, `HUONG-DAN-THU-QLTB.md`); hai dòng kiểm mới. `build.ps1` kiểm cú pháp bằng `pwsh` (0 lỗi) |
| `docs/viet-skill-ve.md` | `create_curtain_walls` (loại `curtain_wall`, khoảng chia ô, đố, đoạn `[[x, y], [x, y]]`), `create_extrusion_roof` (`plane`, `shape`, mặt phẳng tham chiếu đừng xoá), `create_room_separation_lines` (cần mặt bằng, rồi `create_rooms`); `place_hosted_families`, `find_library_families` → `load_family` (chỉ file vừa tìm, không ghi đè, 10 lần mỗi tin nhắn) |
| `Gop/MGopATests.cs` | Gỡ chồng, chốt 50 lệnh (mục trên) |

Không làm (thuộc MG hoặc luồng chính): xem "Việc cho MG", "Đề xuất sửa `CLAUDE.md`".

## Test mới (`tests/AIchatREVIT.Tests/Gop/MGopBTests.cs`, 6 test)

| Test | Kiểm |
| --- | --- |
| `ToolsList_DuLenhHaiDot_50Lenh_DungTenDungThuTu_DuoiTran` | MCP HTTP thật: đúng thứ tự đăng ký, không trùng tên, 6 lệnh lượt B đúng tên nằm cuối (trước 2 lệnh skill); hai nhóm `m4-curtain-roof-room`, `m5-family` sau mọi nhóm, 6 nhóm đợt 2 đúng thứ tự; 5 lệnh ghi có cờ ghi, `find_library_families` chỉ đọc, không lệnh nào tên `export_`; `list_types` chỉ sang `place_hosted_families`; 48 lệnh Revit (36 ghi / xuất), 50 lệnh; M4, M5 trong phần ngân sách; dưới 80 000; in số đo |
| `XemTruoc_ChanMoiLenhGhiM4M5_KeCaLoadFamily_…` | Bật Xem trước, một lượt gọi `find_library_families` (chạy) và 5 lệnh ghi mới (mẫu `WriteToolSamples.M4/.M5`): đều bị chặn, nhật ký `Refused`; không Transaction, không hộp hỏi, mô hình, số bước hoàn tác và số loại không đổi, cộng dồn 0, **số lần nạp vẫn 0**, không file nào được nạp, không mái nào tạo; thẻ "Sẽ làm" 5 dòng |
| `NguongLuot_CongDonQuaLenhM4M5VaLenhCu` | Lượt 1: 20 tường (lệnh cũ) + 20 đèn gắn tường (M5) = 40 → tường kính 15 (M4): hỏi ở tường kính với "40 trước đó"; lượt 2 đếm lại: đường phân phòng 3 + 40 đèn = 43, tường kính thì hỏi, bấm Không thì không vẽ, hai lệnh trước vẫn còn |
| `TuongKinhM4_RoiNapVaDatFamilyM5LenTuongDo_MotLuot_MoiLenhMotBuocHoanTac` | Một lượt: tường kính (M4) → tìm → nạp đèn tường gắn chủ (M5) → đặt 2 đèn lên mặt trong của **chính tường kính vừa vẽ**: đúng 3 bước Ctrl+Z mang tên lệnh, mỗi kết quả có câu hoàn tác của mình; 3 lần Ctrl+Z bỏ đúng thứ tự ngược, loại của family mất theo Ctrl+Z (ảnh chụp có `Types`), mô hình về như trước |
| `LuotChatMoi_DatLaiSoLanNapFamily` | Lượt 1 nạp 11 family: 10 lần đầu được, lần 11 bị từ chối "already loaded 10 families"; lượt 2 (tin mới) nạp được tiếp, kết quả tìm của lượt trước vẫn nhớ. Cấy lỗi (bỏ lời gọi `NewChatMessage` trong `NghiemThuRig`): test này đỏ |
| `Static_ChiKhungChatDatLaiSoLanNap_CungChoBaoLuotMoiChoCong` | Trong `src/`, chỉ `SafetyServices.cs` (một lần) và chính `FamilyLibrarySession.cs` có `NewChatMessage(`; lời gọi nằm trong cùng hàm báo lượt mới với `gate.BeginTurn()`; bản Revit thật dùng `FamilyLibrarySession.Shared` |

Thêm cho test: `FakeRevit.NextElementId` (id Revit giả sẽ cấp cho phần tử tạo kế tiếp) để kịch bản Claude giả nhắc tới tường kính
sẽ tạo trong cùng lượt. Sửa test cũ chỉ do gộp hoặc việc gom (mục trên): `MGopATests`, `SafetyBypassTests`, `Nc6WiringAndLogTests`,
`DeviceAttackTests`, `M5LibraryTests`, `NghiemThu/M5Tests`, `BuildLayoutTests` (thêm 2 dòng).

## Build và test

```
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 -p:EnableWindowsTargeting=true   # rồi 2025, 2026, 2027
dotnet test tests/AIchatREVIT.Tests -c Release                                                      # net10.0
dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true -p:EnableWindowsTargeting=true --no-incremental
dotnet build tests/AIchatREVIT.UiSnapshot -c Release -p:EnableWindowsTargeting=true
node --test "server/apps-script/test/*.test.js"
```

Trên máy cloud, commit mã cuối: bốn đời Revit 0 cảnh báo, 0 lỗi; test net10.0 **2612/2612** (2526 của KA + 48 của M4 + 30 của M5
= 2604 sau gộp, + 6 `MGopBTests` + 2 dòng `BuildLayoutTests`); `-p:AllTestFrameworks=true` 0 cảnh báo, 0 lỗi; `UiSnapshot` 0 cảnh
báo, 0 lỗi; Node **139/139**. Không test nào bị bỏ.

### CI

Run `48495992928` trên commit mã `81a228d` (lần đẩy đầu của nhánh), job "Build và test (Windows)" (`148978301033`, khoảng 7,5 phút,
07:28–07:36 UTC): **xanh** (success), lượt đầu, không có lượt sửa theo CI, không chạy lại.

- Build bốn đời Revit và các bước build khác: 7 lần `0 Warning(s)`, `0 Error(s)`.
- Test: net48, net8.0, net10.0 mỗi nền `Total tests: 2612`, `Passed: 2612` (có hai dòng `BuildLayoutTests` mới cho `HUONG-DAN-THU-M4.md`,
  `-M5.md`).
- Máy chủ quản lý thiết bị: Node `# pass 139`, `# fail 0`.
- Thử bộ cài: `RESULT: all checks passed.` (dòng `exit code 1` là bước 5b: gỡ cài đặt khi Revit đang chạy bị từ chối, đúng ý test;
  các dòng `exit code 7` là ca từ chối đúng ý).
- PDF probe: net48, net8.0, net10.0 đều exit 0.
- Ảnh giao diện: `UI snapshot exit=0 images=48`.
- SIGNTEST đủ bốn bước (không secret thì không ký 41 file; ký thử bằng chứng thư tự tạo 41 file, mật khẩu không vào log; ca biên;
  dọn chứng thư); `NOT SIGNED (chua ky)` vì chưa có chứng thư.
- Không gặp các lỗi chập chờn đã biết (treo net48 ở `SkillHardeningTests` / `Gd4AttackTests`, `StopWithIdleConnectionsOpen_IsQuick`).
- Commit cuối của nhánh chỉ sửa bàn giao này (CI bỏ qua lần đẩy chỉ sửa `docs/**`).

## Quyết định tự chọn

| # | Quyết định | Lý do | Đổi lại |
| --- | --- | --- | --- |
| 1 | Một hàm báo lượt mới gọi cả `gate.BeginTurn()` và `FamilyLibrarySession.Shared.NewChatMessage()` (thay vì bọc thêm một lớp bên trả lời) | Đúng chỗ M5 và brief chỉ; bộ đếm chỉ đặt lại khi lượt được phép chạy (đã đồng ý lần chạy đầu); luật "một chỗ `BeginTurn`" giữ nguyên | Tách thành một lớp bọc riêng như `RevitImageConsent.CountImageTurns` |
| 2 | Ba test so chuỗi `SafetyServices.cs` so chuỗi mới, bỏ qua khác biệt khoảng trắng | Chuỗi cũ là đúng dòng vừa sửa; luật (chỉ chỗ này, một lần, thứ tự cổng) giữ nguyên độ chặt | — |
| 3 | `Types` vào ảnh chụp hoàn tác (bản sao nông của danh sách), bỏ `M5SyncTypes` | Gọn, giống Revit (Ctrl+Z bỏ loại vừa nạp), không test cũ nào đổi | Trả lại hàm đồng bộ nếu một test sau cần thêm loại giữa hai lệnh ghi rồi Ctrl+Z mà vẫn giữ loại đó |
| 4 | Gợi ý `place_hosted_families` đặt trong mô tả `kind` của `list_types`, không thêm cột vào kết quả | Không đổi kết quả lệnh cũ; `ToolListSnapshotTests` cho phép nối câu vào mô tả `kind`; tốn 69 ký tự | Thêm cột `place_with` vào kết quả (đổi hành vi lệnh cũ, cần MG / MT xem) |
| 5 | `MGopATests` lấy bản M5 và chốt 50 lệnh | Brief đòi chốt số chính xác, không kiểm lỏng; bản M4 dùng `>=` | — |
| 6 | `FakeRevit.NextElementId` (chỉ trong Revit giả) | Claude giả chạy kịch bản cố định, không đọc được id lệnh trước trả; cần cho test "đặt family lên tường kính vừa vẽ trong một lượt" | — |

## Con số chờ chủ dự án duyệt

Không có số mới. Bước này không đổi số nào của đợt 1 hay đợt 2 (`ToolLimits.M4.cs`, `ToolLimits.M5.cs` và các bảng số của
`docs/ban-giao/m4.md`, `m5.md` vẫn chờ duyệt như cũ). Số trong test (khách không thấy): 20 / 40 đèn, 11–12 family giả.

## Việc cho MG (không làm ở GB)

Chép tiếp từ `m-gop-a.md` và `m-khep-a.md`, cộng phần của GB:

- `tests/AIchatREVIT.InstallerTest/test-installer.ps1`: kiểm gỡ cài đặt không xoá `Documents\AIchatREVIT\Xuat` (M2).
- Gom `OneLineText.Flatten` (K2) với phần làm sạch chữ trong `WriteIntent.ForExport` (M0) và `BulkText` (M1) về một hàm (trùng mã,
  hành vi hiện đúng).
- Đọc lại `.xlsx` của M2 bằng bộ đọc bảng của N8 (`src/AIchatREVIT.Chat.Core/Tables/`): test chỗ giao nhau `TT/Gop/Dot2*.cs`.
- Nhật ký lệnh ghi thêm số file và thư mục rút gọn của lệnh xuất (M2, Quyết định tự chọn 10): sửa `CommandLog` / `ToolService`.
- Lịch sử trò chuyện (N7) không lưu nội dung file xuất: kiểm bằng test.
- Đo lại `tools/list` sau gộp NT: sau GB **77 776 / 80 000**, còn **2 224**. NT không thêm lệnh nào thì vẫn dưới trần; MG không còn
  chỗ cho lệnh mới nếu không rút mô tả.
- Từ KA: `sheets` kèm `all_sheets: false` bị từ chối "not both" (quyết định tự chọn 5 của test M2; không phải lỗi).
- **MT** (từ KA): nhóm `family` của `find_elements` (M1) và `list_elements` (đợt 1) gồm cả tấm kính, đố kính. Lượt B đã có tường
  kính (M4) nên số "family" trên mô hình có mặt tiền kính sẽ lớn; xem có tách khỏi `family` ở cả hai lệnh cùng lúc không. Cầu
  thang theo nét không nhắc khi đường đi quá dài (cần con số mới).

## Ghi chú cho test M4 / M5

- **Chung:** nhánh test tách từ commit cuối của GB. Mọi lệnh ghi mới bị `PreviewGate` chặn khi Xem trước (`PreviewGateTests`,
  `MGopBTests`); ngưỡng cộng dồn qua lệnh M4, M5 và lệnh cũ đúng (`MGopBTests`). `FakeRevit` nay giữ `Types` trong ảnh chụp hoàn
  tác (không còn `M5SyncTypes`); `FakeRevit.NextElementId` dùng được khi cần nhắc phần tử sẽ tạo trong cùng lượt.
- **M5 (lỗi có thể có, không do gộp, chưa sửa):** `place_hosted_families` nhận **tường kính** làm chủ như tường thường (lớp lệnh
  không xét `Kind == Curtain`; phần giả của M4 có `Unconnected Height`, `Base Offset` nên đặt được). Trên Revit thật: family gắn
  tường kiểu `Hosted` thường không gắn được vào tường kính, `HostObjectUtils.GetSideFaces` của tường kính (không có lớp) có thể
  rỗng hoặc lỗi. Test M5 xem nên từ chối tường kính kèm gợi ý (thay tấm kính, dùng cửa trong tường kính…) hay để Revit báo lỗi
  rồi rollback; `MGopBTests.TuongKinhM4_RoiNapVaDatFamilyM5LenTuongDo…` hiện chỉ kiểm phần bước hoàn tác trên Revit giả, đổi
  hành vi thì sửa cả test đó.
- **M5:** số lần nạp nay đếm theo tin nhắn (`SafetyServices.Guard`). Lần nạp bị Xem trước chặn không tính (đã kiểm). Nên thử thêm:
  lượt bị chặn vì chưa đồng ý lần chạy đầu hay máy bị khoá (quản lý thiết bị) không đặt lại bộ đếm cho lượt sau (hiện: chưa đồng
  ý thì `GuardedChatBackend` ném trước khi gọi; cổng thiết bị nằm bên trong, nên lượt bị cổng thiết bị chặn vẫn đặt lại, như
  `BeginTurn`).
- **M4:** sau gộp, đường phân phòng (M4) tính vào vùng kín của phòng giả (`FakeRevit.Nc1.cs`); `MGopBTests` dùng mẫu đường phân
  phòng và tường kính trong lượt có lệnh cũ, xanh. Ghi chú trong `m4.md` (hướng U / V, pháp tuyến mặt phẳng tham chiếu,
  `PlanCircuit`) giữ nguyên.

## Đề xuất sửa `CLAUDE.md` (cho luồng chính, không tự sửa)

- Khối "Cấu trúc": `src/AIchatREVIT.Tools.Core/` và `src/AIchatREVIT.Tools/` ghi "16 lệnh" → 48 lệnh (12 đọc, 36 ghi / xuất); thêm
  thư mục con `Roofs/` (biên dạng mái đùn, M4) và `Library/` (thư viện family, M5) cạnh `Files/`, `Export/`, `Bulk/`, `Stairs/` (GA
  đề xuất); dòng `tests/AIchatREVIT.Tests/Gop/` thêm `MGopATests.cs`, `MGopBTests.cs`.
- Mục "Build và test", thêm một gạch lượt B: "Lượt B đợt nâng cấp 2 (10/12/2026, `docs/ban-giao/m4.md`, `m5.md`, `m-gop-b.md`): M4
  ba lệnh nhóm `m4-curtain-roof-room` (`Groups/CurtainWallTools.cs`, `ExtrusionRoofTools.cs`, `RoomSeparationTools.cs`,
  `Roofs/ProfileGeometry.cs`; phần Revit `RevitWriter.M4.cs`; đoạn / điểm viết `[[x, y], [x, y]]`); M5 ba lệnh nhóm `m5-family`
  (thư viện chỉ từ `GetLibraryPaths`, `load_family` chỉ nạp file `find_library_families` đã trả trong phiên, không ghi đè
  `NoOverwriteFamilyLoadOptions`, số lần nạp mỗi lượt ở `FamilyLibrarySession`, đặt lại ở `SafetyServices.Guard` cùng
  `gate.BeginTurn()`; chỉ chỗ đó gọi `NewChatMessage`); `tools/list` 50 lệnh, 77 776 / 80 000; Revit giả giữ `Types` trong ảnh
  chụp hoàn tác; `build.ps1` chép `HUONG-DAN-THU-M4.md`, `-M5.md`."
- Dòng nói `build.ps1` chép checklist "NC0–NC10" (GA đề xuất thêm "M0–M3"): nay "M0–M5".

## Chưa kiểm được

- **Chưa chạy trên Revit thật, chưa chạy trên Windows** (ngoài CI): mọi lệnh của lượt B; đặt family lên tường kính trên Revit thật
  (xem ghi chú M5); số lần nạp đặt lại mỗi tin nhắn trong add-in thật (chỉ kiểm tĩnh và qua `NghiemThuRig`). Thử tay:
  `docs/checklist-m4.md`, `-m5.md` (bản build `HUONG-DAN-THU-M4.md`, `-M5.md`).
- Chưa thử Claude Code thật với 50 lệnh (77 776 ký tự mỗi lượt).
- net48 và net8.0 chỉ chạy thật trên CI (máy cloud chỉ có runtime .NET 10).

## Thời gian

Khoảng 1 giờ 15 phút (từ khoảng 06:20 tới 07:40 UTC ngày 10/12/2026), gồm chờ CI khoảng 8 phút. Phần tốn nhất: gỡ chồng `MGopATests` và chốt số, nối "lượt mới" cho số lần nạp mà
giữ các test tĩnh, viết `MGopBTests`. Không xem được số token chính xác.
