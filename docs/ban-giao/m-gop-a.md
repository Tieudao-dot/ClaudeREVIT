# Bàn giao: đợt nâng cấp 2, bước gộp GA (lượt A: M1, M2, M3 cùng N10 của đợt 1)

Nhánh `rvt/m-gop-a`, tách từ `07bff12` (KM0, cuối `rvt/m0-test`). Agent làm bước này chưa viết hay test đợt nào của đợt 2.
Máy làm việc: Linux trên cloud, .NET SDK 10.0.405 theo `global.json`, Node 22, PowerShell 7 (chỉ kiểm cú pháp); không có
Windows, không có Revit, không chạy Claude Code thật.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Gộp `origin/rvt/m3-cau-thang` (`60dc516`) | `2a5b450` | không chồng |
| Gộp `origin/rvt/m2-xuat-ban` (`f4ffda0`) | `30a3d75` | không chồng |
| Gộp `origin/rvt/m1-sua-hang-loat` (`5d705ba`) | `e3abe6c` | không chồng; 1698/1698 (net10.0) |
| Gộp `origin/rvt/nc10-xem-truoc` (`7352564`, đã chứa K2 `b1dd684`, K3 `451024d`) | `0ed9406` | chồng 3 file (bảng dưới); 2399/2399 |
| Gộp `origin/rvt/quy-tac-lam-viec` (`a1f86d1`) | — | "Already up to date", không có commit gộp |
| Việc gom, test chỗ giao nhau, bàn giao | `7997786` (commit mã cuối) | 2408/2408 (net10.0); bốn đời 0 cảnh báo; Node 139/139 |
| CI của `7997786` | run `48467393230` | **xanh** lượt đầu (bảng CI dưới) |
| Bàn giao kết quả CI (chỉ tài liệu) | commit cuối của nhánh | không đổi mã |

Bị ngắt giữa chừng thì: `git log --first-parent` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Build và test".

## Chỗ chồng và cách gỡ

Ba nhánh của lượt A gộp sạch vào KM0 (mỗi đợt chỉ thêm dòng dưới chỗ giữ `// m1:`, `// m2:`, `// m3:` của `ToolGroups.cs`,
một dòng ở `RibbonSetup.cs`). Gộp N10 báo chồng ở 3 file; mọi chỗ giữ phần của cả hai đợt:

| File | Cách gỡ |
| --- | --- |
| `src/AIchatREVIT.Tools.Core/SafetyPolicy.cs` (`Review`) | Giữ kiểm `null` và rẽ sang `ReviewExport` của M0 (lệnh xuất không chạm bộ đếm phần tử), rồi phần của đợt 1 (bước test quản lý thiết bị, có trong N10): xét ngưỡng và cộng trong cùng một `lock (_turnSync)` để hai lệnh song song không cùng lọt dưới ngưỡng |
| `src/AIchatREVIT.Tools.Core/SafetyTexts.cs` (`Confirmation`) | Dòng chi tiết đã một dòng (`DetailLines` dùng `OneLineText.Flatten`, K2); lệnh xuất rẽ sang `ExportConfirmation` của M0 trước, lệnh ghi dùng `flatSummary` của K2 |
| `src/AIchatREVIT.Tools/RevitTransactions.cs` | M0 thêm `temporary` (Transaction tạm của IFC, luôn huỷ) vào `RunTransaction`; N10 tách `RunTransaction` nhận tên Transaction (`ToolNames.TransactionName` cho bước Ctrl+Z, `ToolNames.InnerTransactionName` cho Transaction bên trong scope cầu thang). Gộp thành **một** hàm đủ thân `RunTransaction<T>(document, toolName, transactionName, work, bool temporary = false)` (đặt trước, để `M0StaticTests` đọc đúng thân) và hai hàm chuyển tiếp một dòng: `RunTransaction(document, toolName, work)` (lệnh thường) và `RunTransaction(document, toolName, work, bool temporary)` (không giá trị mặc định, nhận lời gọi `temporary: true` của `WriteScope.ExportTemporaryTransaction`). Giữ nguyên mọi luật tĩnh: một `new Transaction(document, transactionName)`; tên chỉ từ `ToolNames` (đúng hai lời gọi có tên: `TransactionName(toolName)`, `InnerTransactionName(session.ToolName)`); `temporary:` chỉ ở một chỗ, `temporary =` chỉ ở giá trị mặc định; nhánh tạm kết thúc bằng `return` trước `Commit` |

Chỗ không chồng về chữ nhưng chồng về luật (git gộp tự động, test đỏ sau gộp):

| Chỗ | Đỏ | Cách gỡ |
| --- | --- | --- |
| Cảnh báo Revit trong kết quả lệnh xuất (M2) với luật của K2 (mọi lệnh ghi: cảnh báo có trần, kèm `warnings_count` / `warnings_note` khi bị cắt) | `NcKhep2Tests.EveryWriteTool_WithThousandsOfLongRevitWarnings_…` (ba lệnh xuất trả nguyên danh sách, `ResultFit` cắt nhưng mất tổng số) | Tách phần cảnh báo của `DrawTools.Result` thành `DrawTools.AddWarnings` (K2, cùng trần, cùng câu); `ExportSheetTools.ExportResult` (dùng chung cho ba lệnh xuất) gọi hàm đó thay cho `JsonValue.ArrayOf(warnings)`. Test K2: lệnh xuất phải **không** có câu `undo` (xuất không tạo bước Ctrl+Z), lệnh ghi vẫn phải có. Không nới gì khác |
| Đếm lệnh của N10 (`NcGop4Tests.McpToolsList_…`: đúng 35) | 44 ≠ 35 | Test N10 nay đếm phần đợt 1 (tổng trừ lệnh của các nhóm `m<k>-…`) = 35; tổng 44 của cả hai đợt kiểm ở `Gop/MGopATests` |

Không có chỗ chồng ở `ToolGroups.cs`, `RibbonSetup.cs`, `SafetyServices.cs`, `FakeRevit*`, `WriteToolSamples*`, `SchemaSamples*`,
`StaticRulesTests`, `SafetyBypassTests`, `AdversarialToolTests`, `build.ps1`, README, `docs/tong-quan.md`, `CLAUDE.md` (lượt A
không sửa các tài liệu dùng chung; `CLAUDE.md` sau gộp giống hệt bản N10). Mọi test của hai đợt giữ nguyên, không bỏ, không
tắt; luật của hai đợt không nới.

Đã kiểm thêm sau gộp:

- `PreviewGateTests` (N10) gom mẫu bằng reflection nên tự chạy cả 8 lệnh ghi / xuất mới của M1, M2, M3 (`WriteToolSamples.M1/.M2/.M3`):
  xanh, mọi lệnh bị chặn trước khi hỏi và trước Transaction.
- M3 gọi `RevitTransactions.EditStairs` của N2, nên Transaction bên trong của hai lệnh cầu thang mới cũng mang
  `ToolNames.InnerTransactionName` (mục "Cho N10 / MG" của `m3.md` đã xong nhờ N10, không cần sửa thêm).
- "Lỗi ngoài phạm vi M0" của `m0-test.md` (`SafetyTexts.DetailLines` không bỏ xuống dòng) đã được K2 sửa; sau gộp có hiệu lực
  cho mọi hộp hỏi, kể cả hộp hỏi xuất.

## `tools/list` trên commit gộp cuối

Đo bằng `MGopATests.ToolsList_…` qua MCP HTTP thật (net10.0):

| | Số lệnh | Ký tự |
| --- | --- | --- |
| Sau N10 (đợt 1) | 35 (33 Revit + 2 skill) | 60 604 |
| Sau GA | **44** (42 Revit: 11 đọc, 31 ghi / xuất; + 2 skill) | **70 977** / 80 000 |
| Riêng 9 lệnh lượt A (định nghĩa MCP, mỗi lệnh + 1) | 9 | 10 243 (M1 4 742, M2 3 129, M3 2 394 theo cách đo của `M0StaticTests`; M0 +130 ở `list_types`) |
| **Còn lại cho M4, M5** | | **9 023** (phần đã chia: M4 3 600 + M5 3 600 = 7 200; dự kiến sau KB khoảng 78 177, còn khoảng 1 823) |

Không vượt trần, không rút mô tả lệnh nào. Dư rất ít: M3 còn 6 ký tự trong phần của mình, M1 còn 58; M4, M5 phải giữ đúng phần.

## Việc gom đã làm (hàng GA mục 5 của kế hoạch)

| Việc | Kết quả |
| --- | --- |
| `README.md` | Đoạn "Đợt nâng cấp 2, lượt A" kèm bảng 9 lệnh (tên, tên tiếng Việt, đọc / ghi / xuất, đợt), nút "Thư mục xuất", số lệnh và độ dài `tools/list`; số lệnh ở khối "Cấu trúc" (33 → 42); danh sách checklist M0–M3 ở mục "Thử trên Revit". Chỉ thêm, không viết lại đoạn của luồng khác |
| `docs/tong-quan.md` | Dòng "Cập nhật", số lệnh ở "Các phần", dòng tài liệu đợt 2, hai hàng tiến độ (M0, lượt A) |
| `build.ps1`, `BuildLayoutTests` | Chép `docs/checklist-m0.md` … `checklist-m3.md` thành `out/HUONG-DAN-THU-M0.md` … `-M3.md` (giữ đủ GD1–GD6, NC0–NC10, `VIET-SKILL-VE.md`, `HUONG-DAN-THU-QLTB.md`); bốn dòng kiểm mới. `build.ps1` kiểm cú pháp bằng `pwsh` (0 lỗi) |
| `docs/viet-skill-ve.md` | `find_elements` (đọc); sửa hàng loạt luôn qua `find_elements` → `change_types` / `set_parameters_by_filter` với id, tên thông số theo ngôn ngữ Revit; đánh số `renumber_elements` (cửa phải nói kiểu đánh số); xuất bản vẽ ba lệnh (thư mục cố định, skill không đổi được đường dẫn, IFC luôn hỏi); cầu thang xoắn và theo nét (chữ L chung điểm góc, chữ U đặt cạnh nhau, mỗi lệnh một cầu thang) |
| `RibbonIcons` cho nút "Thư mục xuất" (việc M2 ghi cho GA) | `RibbonIcons.ExportFolder` (thư mục có vạch, cỡ 32 và 16, màu theo theme như hai biểu tượng cũ); `RibbonSetup.cs` dùng biểu tượng này thay cho biểu tượng tạm "Giới thiệu". Chưa xem trên Revit thật (ảnh giao diện của CI không vẽ ribbon) |
| Đề xuất sửa `CLAUDE.md` | Ghi ở mục cuối, cho luồng chính; không tự sửa |

## Test mới (`tests/AIchatREVIT.Tests/Gop/MGopATests.cs`, 5 test, đường thật của `NghiemThuRig` trừ test đầu)

| Test | Kiểm |
| --- | --- |
| `ToolsList_DuLenhCaHaiDot_DungTenDungThuTu_DuoiTran` | MCP HTTP thật: đúng thứ tự đăng ký, không trùng tên, 9 lệnh lượt A nằm cuối (trước 2 lệnh skill), nhóm `m1-bulk`, `m1-numbering`, `m2-export`, `m3-stairs` sau mọi nhóm đợt 1, mẫu lệnh mỗi đợt của đợt 1 còn đủ, lệnh ghi / xuất mới có cờ ghi, đúng ba lệnh `export_`, 44 lệnh, dưới 80 000; in số đo |
| `XemTruoc_ChanMoiLenhGhiVaXuatMoi_KhongHoi_KhongFileXuat_MoHinhKhongDoi` | Bật Xem trước, một lượt gọi `find_elements` (chạy) và 8 lệnh ghi / xuất mới (bị chặn, nhật ký `Refused`): không Transaction, không hộp hỏi (kể cả IFC), mô hình và số bước hoàn tác không đổi, cộng dồn 0, đếm lệnh xuất 0, không thao tác xuất nào tới Revit giả, thư mục Documents giả không có file, thẻ "Sẽ làm" 8 dòng. Đối chứng: tắt Xem trước thì cùng lệnh xuất PDF ghi file |
| `NguongLuot_CongDonQuaLenhM1VaLenhCu_LenhXuatKhongTinh` | Lượt 1: 30 tường → xuất PDF → đổi loại 30 cửa: hỏi ở `change_types` với "30 trước đó", lệnh xuất không cộng; lượt 2 đếm lại: đặt thông số 30 cửa sổ không hỏi, thêm 30 tường thì hỏi, bấm Không thì không vẽ |
| `CauThangM3_CungLuotVoiLenhGhiDot1_MoiLenhMotBuocHoanTac` | Một lượt: tường (lệnh cũ), cầu thang xoắn (M3), cầu thang thẳng (N2), cầu thang theo nét (M3): đúng 4 bước Ctrl+Z mang tên lệnh; câu nhắc Ctrl+Z vẫn 4 bước khi Revit báo thêm tên Transaction bên trong của từng cầu thang; 4 lần Ctrl+Z bỏ đúng thứ tự ngược, mô hình về như trước |
| `NhatKyLenh_GhiLenhXuat_KhongGhiNoiDungFile` | Xuất một bảng thống kê có ô chữ riêng: file `.xlsx` có ô đó (đối chứng), nhật ký lệnh (bản trong bộ nhớ và file trong `logs\`) có tên lệnh, đối số (tên bảng), kết quả, không có chữ trong ô, không có gói `.xlsx` |

Sửa test cũ (chỉ do gộp, ghi ở bảng "Chỗ chồng"): `NcKhep2Tests.EveryWriteTool_WithThousandsOfLongRevitWarnings_…` (lệnh xuất không
có câu hoàn tác), `NcGop4Tests.McpToolsList_…` (35 là phần đợt 1). `BuildLayoutTests` thêm 4 dòng.

## Build và test

```
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 -p:EnableWindowsTargeting=true   # rồi 2025, 2026, 2027
dotnet test tests/AIchatREVIT.Tests -c Release                                                      # net10.0
dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true -p:EnableWindowsTargeting=true --no-incremental
dotnet build tests/AIchatREVIT.UiSnapshot -c Release -p:EnableWindowsTargeting=true
node --test "server/apps-script/test/*.test.js"
```

Trên máy cloud, commit mã cuối: bốn đời Revit 0 cảnh báo, 0 lỗi; test net10.0 **2408/2408** (2399 sau gộp N10 + 5
`MGopATests` + 4 dòng `BuildLayoutTests`); `-p:AllTestFrameworks=true` 0 cảnh báo, 0 lỗi; `UiSnapshot` build được; Node
**139/139**. Số test sau gộp N10 (2399) = lượt A trên KM0 (1698) cộng phần đợt 1 từ K1 tới N10; không test nào bị bỏ.

### CI

Run `48467393230` trên commit mã `7997786`, job "Build và test (Windows)" (`148882784278`, khoảng 7 phút): **xanh** (success),
lượt đầu, không có lượt sửa theo CI, không chạy lại.

- Build bốn đời Revit và các bước build khác: `0 Warning(s)`, `0 Error(s)`.
- Test: net48, net8.0, net10.0 mỗi nền `Total tests: 2408`, `Passed: 2408`.
- Máy chủ quản lý thiết bị: Node `# pass 139`, `# fail 0`.
- Thử bộ cài: `RESULT: all checks passed.`
- PDF probe: net48, net8.0-windows, net10.0-windows đều exit 0.
- Ảnh giao diện: `UI snapshot exit=0 images=48`.
- SIGNTEST đủ bốn bước (không secret thì không ký 41 file; ký thử bằng chứng thư tự tạo 41 file, mật khẩu không vào log; ca biên;
  dọn chứng thư); `NOT SIGNED (chua ky)` vì chưa có chứng thư.
- Không gặp các lỗi chập chờn đã biết (treo net48 ở `SkillHardeningTests` / `Gd4AttackTests`,
  `StopWithIdleConnectionsOpen_IsQuick`).

## Quyết định tự chọn

| # | Quyết định | Lý do | Đổi lại |
| --- | --- | --- | --- |
| 1 | `RevitTransactions`: một hàm đủ thân nhận cả tên Transaction và `temporary`, hai hàm chuyển tiếp | Giữ đủ luật tĩnh của M0 (một chỗ `temporary:`, một chỗ `temporary =`, thân hàm đầu tiên có nhánh tạm) và của N10 (tên chỉ từ `ToolNames`, đúng hai lời gọi có tên) mà không sửa test nào của hai đợt | Gộp hai hàm chuyển tiếp thành một nếu sau này sửa test tĩnh |
| 2 | Lệnh xuất dùng chung trần cảnh báo của K2 (`DrawTools.AddWarnings`), sửa một chỗ ở `ExportSheetTools.ExportResult` (hàm kết quả chung của ba lệnh xuất) | Luật K2 "mọi lệnh ghi" gặp lệnh xuất mới (đi đường lệnh ghi); sửa chỗ dùng chung thay vì nới test K2; thứ tự khoá trong kết quả giữ nguyên trừ hai khoá mới khi có hơn khoảng 70 cảnh báo dài | Bỏ cảnh báo khỏi kết quả xuất (Revit thật gần như không báo cảnh báo khi xuất ngoài Transaction) |
| 3 | Test K2 đòi lệnh xuất **không** có câu `undo` | Xuất không tạo bước Ctrl+Z (M0); câu "One Ctrl+Z undoes…" sẽ sai | — |
| 4 | `NcGop4Tests` (N10) đếm riêng phần đợt 1 thay vì đổi 35 thành 44 | Giữ ý của test N10 (hai làn đợt 1 không mất lệnh); tổng hai đợt kiểm ở `MGopATests` | Đổi thành tổng nếu thấy thừa |
| 5 | Biểu tượng "Thư mục xuất" vẽ bằng mã như hai biểu tượng cũ, cùng khoá màu theme | Không thêm file ảnh, theo sáng / tối của Revit | Đổi hình trong `RibbonIcons.ExportFolder` |
| 6 | Không làm các việc thuộc MG dù N8, `test-installer.ps1` đã có trên nhánh | Giao việc chia rõ GA / MG; MG còn gộp NT và lượt B | — |

## Con số chờ chủ dự án duyệt

Không có số mới. Bước này không đổi số nào của đợt 1 hay đợt 2 (`ToolLimits*`, `SafetyLimits`, `PreviewLimits` giữ nguyên).
Trần cảnh báo của lệnh xuất là trần sẵn có của K2 (số kỹ thuật, khách không thấy).

## Việc cho MG (không làm ở GA)

- `tests/AIchatREVIT.InstallerTest/test-installer.ps1`: kiểm gỡ cài đặt không xoá `Documents\AIchatREVIT\Xuat` (M2, kế hoạch mục MG / MT).
- Gom `OneLineText.Flatten` (K2) với phần làm sạch chữ trong `WriteIntent.ForExport` (M0) và `BulkText` (M1) về một hàm (nc10.md
  Quyết định tự chọn 2, mục "Việc cho NT"). Sau GA cả ba cùng có trên nhánh; hành vi hiện đúng (mỗi chỗ tự làm sạch), chỉ là trùng mã.
- Đọc lại `.xlsx` của M2 bằng bộ đọc bảng của N8 (`src/AIchatREVIT.Chat.Core/Tables/`, đã có trên nhánh này): test chỗ giao nhau
  của MG (`TT/Gop/Dot2*.cs`).
- Nhật ký lệnh ghi thêm số file và thư mục rút gọn của lệnh xuất (M2, Quyết định tự chọn 10): cần sửa `CommandLog` / `ToolService`
  dùng chung.
- Lịch sử trò chuyện (N7) không lưu nội dung file xuất (kế hoạch mục MG): lệnh xuất chỉ trả tên file, KB, thư mục rút gọn; MG kiểm
  bằng test.
- Đo lại `tools/list` sau KB và sau gộp NT (còn 9 023 ký tự sau GA, phần M4 + M5 là 7 200).

## Ghi chú cho test M1 / M2 / M3

- **Chung:** nhánh test tách từ commit cuối của GA nên đã có N10: mọi lệnh ghi / xuất mới bị `PreviewGate` chặn khi Xem trước
  (`PreviewGateTests`, `MGopATests`); kết quả lệnh ghi quá trần được `ResultFit` (K2) thu gọn; hộp hỏi đã một dòng (`OneLineText`).
  `SafetyPolicyGate.Review` xét và cộng ngưỡng trong một khoá (từ đợt 1).
- **M1:** ba lệnh ghi trả cảnh báo qua `DrawTools.Result` (đã có trần của K2). `renumber_elements` không đổi gì thì trả
  `warnings` rỗng, không câu hoàn tác (đúng: không có bước). Nên thử lách ngưỡng bằng cách xen lệnh xuất giữa các lệnh ghi
  (`MGopATests` đã có một ca).
- **M2:** GA đổi `ExportSheetTools.ExportResult` sang `DrawTools.AddWarnings` (Quyết định tự chọn 2): rà lại kết quả ba lệnh xuất
  khi có nhiều cảnh báo. `SafetyPolicyGate.ReviewExport` (M0) đọc `ExportsInTurn` rồi cộng ở hai lần khoá riêng: hai lệnh xuất
  chạy song song có thể cùng lọt ở lệnh thứ 10 (không do gộp; lệnh chạy nối tiếp trên luồng chính của Revit nên khó xảy ra;
  khoá của đợt 1 chỉ bọc phần đếm phần tử). Agent test M0 / M2 xem có cần gom vào một khoá không. Biểu tượng nút
  "Thư mục xuất" mới (`RibbonIcons.ExportFolder`) cần xem trên Revit thật (checklist M2).
- **M3:** Transaction bên trong scope cầu thang nay tên `AIchatREVIT (bên trong) <lệnh>` (N10); bước Ctrl+Z vẫn là scope
  `AIchatREVIT: <lệnh>`. Checklist M3 bước 7 (menu Undo một hay hai dòng) vẫn cần thử tay. `M3StaticTests` và `Nc2StaticTests`
  xanh với `RevitTransactions` sau gộp.

## Đề xuất sửa `CLAUDE.md` (cho luồng chính)

- Khối "Cấu trúc": `src/AIchatREVIT.Tools.Core/` và `src/AIchatREVIT.Tools/` ghi "16 lệnh" → 42 lệnh (11 đọc, 31 ghi / xuất),
  thêm các thư mục con mới của lõi: `Files/` (thư mục xuất, đường dẫn an toàn, M0), `Export/` (M2), `Bulk/` (M1), `Stairs/` (M3);
  thêm dòng `tests/AIchatREVIT.Tests/Gop/MGopATests.cs` vào dòng `Gop/` (bước gộp GA).
- Mục "Build và test", thêm một gạch đợt nâng cấp 2 (M0, lượt A, GA): chỗ cắm `docs/nang-cap-2/cho-cam-m.md` (năm chỗ giữ
  `// m1:` … `// m5:`, tên nhóm `m<k>-`, file phụ `X.M<k>.cs`); lệnh xuất tên `export_…` khai `WriteIntent.ForExport` (0 phần tử,
  `WriteScope.Export` / `ExportTemporaryTransaction`, chỉ trong `Groups/Export*.cs`, `Backend.cs`, `RevitTransactions.cs`), không
  nhận đường dẫn, ghi vào `Documents\AIchatREVIT\Xuat\<dự án>\<ngày_giờ>`, hỏi khi quá `ToolLimits.ConfirmAboveExportItems` hoặc
  IFC, tối đa `ToolLimits.MaxExportsPerTurn` mỗi lượt; ngân sách `tools/list` từng bước ở `M0StaticTests.Budget`;
  `RevitTransactions.RunTransaction` một hàm đủ thân (tên Transaction + `temporary`) và hai hàm chuyển tiếp (luật tĩnh của M0 và
  N10); kết quả lệnh xuất dùng `DrawTools.AddWarnings`, không có câu hoàn tác; `build.ps1` chép `HUONG-DAN-THU-M0.md` … `-M3.md`.
- Dòng ở mục "Build và test" nói `build.ps1` chép checklist "NC0–NC10": thêm "M0–M3".

## Chưa kiểm được

- **Chưa chạy trên Revit thật, chưa chạy trên Windows** (ngoài CI): mọi lệnh mới của lượt A, biểu tượng nút "Thư mục xuất", câu
  nhắc Ctrl+Z với cầu thang M3. Thử tay: `docs/checklist-m1.md`, `-m2.md`, `-m3.md` (bản build `HUONG-DAN-THU-M1.md` … `-M3.md`),
  `docs/checklist-nc10.md` cho Xem trước.
- Chưa thử Claude Code thật với 44 lệnh (độ dài `tools/list` 70 977 ký tự mỗi lượt).
- net48 và net8.0 chỉ chạy thật trên CI (máy cloud chỉ có runtime .NET 10).

## Thời gian

Khoảng 1 giờ (clone, gộp, gỡ chồng và build / test trên máy cloud khoảng 45 phút; CI 7 phút). Phần tốn nhất: gỡ chồng
`RevitTransactions.cs` sao cho giữ đủ luật tĩnh của M0 và N10, tìm gốc test K2 đỏ với lệnh xuất, viết `MGopATests`. Không xem
được số token chính xác.
