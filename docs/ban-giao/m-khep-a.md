# Bàn giao: khép lượt A của đợt nâng cấp 2 (KA, `rvt/m-khep-a`)

Ngày 10/12/2026, chạy trên máy cloud (Linux). Bước khép theo mục 3.4 (bước 4 "Khép") và dòng KA của mục 3.7 trong
`docs/nang-cap-2/ke-hoach.md`: gộp ba nhánh test của lượt A, sửa hai lỗi nhỏ bước test M2 ghi cho bước khép, chạy lại toàn bộ
test, build bốn đời Revit, đọc CI. Lượt B (M4, M5) tách từ commit cuối của nhánh này.

## Nhánh đã gộp

Xuất phát: `origin/rvt/m-gop-a` tại `af107c1` (GA). Mỗi nhánh một commit gộp, chạy lại toàn bộ test sau mỗi lần gộp.

| Nhánh | Tip | Commit gộp | Test net10.0 sau khi gộp |
| --- | --- | --- | --- |
| `rvt/m2-test` | `844c777` | `0e17790` | 2467/2467 |
| `rvt/m3-test` | `d080e11` | `71399ca` | 2487/2487 |
| `rvt/m1-test` | `fb0f2dd` | `f8f6c6e` | 2519/2519 (= 2408 của GA + 59 của test M2 + 20 của test M3 + 32 của test M1) |
| `rvt/quy-tac-lam-viec` | `a1f86d1` | không cần: đã nằm trong GA (`git merge-base --is-ancestor` đúng) | — |

## Chỗ chồng và cách gỡ

Không có chỗ chồng. Ba nhánh test đều tách từ `af107c1` và sửa ba nhóm file rời nhau:

- test M1: `TC/Bulk/BulkText.cs`, `ElementFilter.cs`, `Numbering.cs`, `TC/Groups/NumberingTools.cs`, `TT/Tools/M1/M1KiemLaiTests.cs`,
  `docs/checklist-m1.md`, bàn giao;
- test M2: `TC/Export/XlsxWriter.cs`, `TC/Groups/Export*.cs`, `TC/SafetyPolicy.cs` (`ReviewExport`), `TT/Tools/M2/M2AttackTests.cs`,
  `docs/checklist-m2.md`, bàn giao;
- test M3: `TC/Stairs/SketchedRunGeometry.cs`, `SpiralRunGeometry.cs`, `T/RevitWriter.M3.cs`, `TT/Tools/FakeRevit.M3.cs`,
  `TT/Tools/M3/M3KiemLaiTests.cs`, `docs/checklist-m3.md`, bàn giao.

Các chỗ brief nêu có thể chồng (`WriteToolSamples`, `FakeRevit.cs`, `OneLineText`, `SafetyPolicy.cs`, checklist) chỉ một nhánh
sửa, hoặc không nhánh nào sửa. Git gộp tự động, không sửa tay dòng nào. Giữ đủ phần sửa và test của cả ba nhánh; không test nào
bị bỏ, tắt hay nới.

## Hai việc của KA (lỗi nhỏ bước test M2 ghi, file chung của M0)

Commit mã `808ed07`. Cả hai sửa được gọn, không đổi `tools/list`, không thêm con số khách gặp, không nới luật nào.

### 1. Thư mục xuất: chữ trong hộp hỏi khác thư mục thật (đã sửa)

Lỗi: `ExportLocations.Plan` chọn tên thư mục cho hộp hỏi nhưng chưa giữ; `ExportFolder.Create` chọn lại. Hai lần xuất cùng giây
cùng chọn `<ngày_giờ>`; lần được bấm Có trước tạo thư mục đó, lần kia bị đẩy sang `<ngày_giờ>_2` dù hộp hỏi đã ghi `<ngày_giờ>`.

Sửa (`src/AIchatREVIT.Tools.Core/Files/ExportLocations.cs`): tên chọn lúc `Plan` được **giữ chỗ** tới lúc `Create`.

- Chỗ giữ dùng chung cho mọi lần xuất trong một Revit (mỗi lệnh có `ToolContext`, `ExportLocations` riêng), khoá bằng thư mục dự
  án, có `lock` (lệnh xuất đến từ nhiều luồng).
- Chỉ giữ tên của **dấu ngày giờ mới nhất** của mỗi thư mục dự án: lần chọn sau không bao giờ ra tên của giây cũ, nên lần xuất
  khách bấm Không (không bao giờ `Create`) không giữ tên mãi, bảng giữ chỗ không phình ra. Lần xuất cũ được bấm Có muộn vẫn tạo
  đúng tên của nó và không làm mất chỗ giữ của giây mới.
- Chỉ khi **chương trình khác** tạo đúng thư mục đó trên đĩa giữa lúc hỏi và lúc tạo thì `Create` mới phải sang tên sau (như cũ;
  kết quả gửi Claude vẫn ghi thư mục thật). Không bao giờ dùng thư mục đã có file (giữ nguyên).
- Test: `tests/AIchatREVIT.Tests/Tools/KhepA/KhepAExportTests.cs` (4 test thư mục: lần chọn sau được tạo trước, 24 lần chọn cùng
  lúc từ nhiều luồng, lần bị từ chối không giữ tên sang giây sau, thư mục do chương trình khác tạo). Sửa một dòng của test cũ
  `ExportLocationsTests.TwoExportsInTheSameSecond_…`: dòng đó ghi đúng hành vi lỗi (hai lần chọn cùng giây ra cùng tên), nay
  kiểm lần thứ hai ra `_2` ngay từ lúc chọn; phần còn lại của test giữ nguyên và vẫn xanh. Cấy lại lỗi cũ (bỏ giữ chỗ): 4 test
  đỏ (3 test mới + test cũ đã sửa).

### 2. Excel: đầy ổ giữa lúc ghi để lại file dở (đã sửa trong giới hạn luật)

Lớp lõi không được xoá file (`SafetyBypassTests.EveryDeleteInTheRevitLayer_…`, `M2StaticTests.XlsxWriter_WritesNoFormulasAndRemovesNothing`):
**không nới luật**. Sửa (`src/AIchatREVIT.Tools.Core/Export/XlsxWriter.cs`, câu lỗi ở `Files/ExportErrors.cs`):

- Gói `.xlsx` đã dựng trọn trong bộ nhớ (như cũ); nay **kiểm dung lượng trống của ổ trước khi tạo file**: không đủ cho cả gói thì
  báo lỗi `NotEnoughDiskSpaceForFile` ("The file was not created…"), không có file nào. Không đọc được dung lượng thì ghi như cũ.
  Không thêm con số: so đúng kích thước gói.
- Đĩa vẫn lỗi sau khi file đã tạo (ổ đầy vì chương trình khác ghi cùng lúc): câu lỗi `IncompleteFile` nêu đúng tên file và tên
  thư mục của lần xuất, dặn Claude bảo khách tự xoá file đó và dọn ổ. Câu lỗi không kèm câu gốc của Windows (có thể chứa đường dẫn
  đầy đủ, tên tài khoản). Lỗi trước khi tạo file (file đã có…) vẫn ném nguyên như cũ.
- `FileStream` mở không đệm (`bufferSize` 1, gói đã ở trong bộ nhớ) để lúc đóng file không ném lỗi thứ hai che mất câu báo file dở.
- Test (3): thiếu chỗ thì không có file; đĩa đầy sau 64 byte thì câu lỗi nêu `"Bang.xlsx"` và thư mục, file dở 64 byte còn nguyên
  (lớp lõi không xoá); file đã có vẫn bị từ chối bằng lỗi cũ.

### 3. Không làm

- Gom cách viết `SafetyPolicyGate.ReviewExport` với phần đếm phần tử (test M2 gợi ý): chỉ đổi cách viết, rủi ro không đáng.

## `tools/list` trên commit mã cuối (`808ed07`)

Đo bằng `MGopATests.ToolsList_DuLenhCaHaiDot_DungTenDungThuTu_DuoiTran` qua MCP HTTP thật (net10.0):

| | Số lệnh | Ký tự |
| --- | --- | --- |
| Sau GA | 44 | 70 977 / 80 000 |
| **Sau KA** | **44** (42 Revit: 11 đọc, 31 ghi / xuất; + 2 skill) | **70 977** / 80 000 (9 lệnh lượt A: 10 243) |
| **Còn lại cho M4 + M5** | | **9 023** (phần đã chia: M4 3 600 + M5 3 600 = 7 200, `M0StaticTests.Budget`) |

Ba bước test và KA không đổi mô tả hay schema lệnh nào.

## Build và test

```
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 -p:EnableWindowsTargeting=true   # rồi 2025, 2026, 2027
dotnet test tests/AIchatREVIT.Tests -c Release                                                      # net10.0
dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true -p:EnableWindowsTargeting=true --no-incremental
dotnet build tests/AIchatREVIT.UiSnapshot -c Release -p:EnableWindowsTargeting=true
node --test "server/apps-script/test/*.test.js"
```

Máy cloud, .NET SDK 10.0.405 (`global.json`: 10.0.100, `latestMajor`), commit mã `808ed07`:

- Add-in Revit 2024, 2025, 2026, 2027: `0 Warning(s)`, `0 Error(s)`.
- Test net10.0: **2526/2526** (2519 sau ba lần gộp + 7 test mới của KA).
- `-p:AllTestFrameworks=true` (net48, net8.0, net10.0): 0 cảnh báo, 0 lỗi.
- `tests/AIchatREVIT.UiSnapshot`: 0 cảnh báo, 0 lỗi.
- Node máy chủ: `# pass 139`, `# fail 0`.

### CI

Run `48476992077` trên `3924620` (commit bàn giao, gồm commit mã `808ed07`; lần đẩy đầu của nhánh nên CI chạy), job "Build và
test (Windows)" (`148914884242`, khoảng 11 phút, 05:06–05:18 UTC): **xanh** (success), lượt đầu, không có lượt sửa theo CI,
không chạy lại.

- Build bốn đời Revit và các bước build khác: `0 Warning(s)`, `0 Error(s)`.
- Test: net48, net8.0, net10.0 mỗi nền `Total tests: 2526`, `Passed: 2526`.
- Máy chủ quản lý thiết bị: Node `# pass 139`, `# fail 0`.
- Thử bộ cài: `RESULT: all checks passed.` (dòng `exit code 1` trong log là bước 5b: gỡ cài đặt khi Revit đang chạy bị từ chối,
  đúng ý test).
- PDF probe: net48, net8.0-windows, net10.0-windows đều exit 0.
- Ảnh giao diện: `UI snapshot exit=0 images=48`.
- SIGNTEST đủ bốn bước (không secret thì không ký 41 file; ký thử bằng chứng thư tự tạo 41 file, mật khẩu không vào log; ca biên;
  dọn chứng thư); `NOT SIGNED (chua ky)` vì chưa có chứng thư.
- Không gặp các lỗi chập chờn đã biết (treo net48 ở `SkillHardeningTests` / `Gd4AttackTests`, `StopWithIdleConnectionsOpen_IsQuick`).
- Commit cuối của nhánh chỉ sửa bàn giao này (CI bỏ qua lần đẩy chỉ sửa `docs/**`).

## Con số chờ chủ dự án duyệt

Không có số mới. Không đổi số nào của M0–M3 (bảng số của `docs/ban-giao/m0.md`, `m1.md`, `m2.md`, `m3.md` vẫn chờ duyệt như cũ).
Số kỹ thuật trong test (khách không thấy): 24 lần chọn thư mục cùng lúc; đĩa giả đầy sau 64 byte; ổ giả còn 100 byte.

## Quyết định tự chọn

| # | Quyết định | Lý do | Đổi lại |
| --- | --- | --- | --- |
| 1 | Giữ tên thư mục xuất trong bộ nhớ của Revit (chung cho mọi lệnh), theo thư mục dự án, chỉ cho dấu ngày giờ mới nhất | Sửa tận gốc chỗ lệch chữ hộp hỏi mà không đổi chữ khách thấy, không tạo thư mục trước khi khách bấm Có, không cần dọn chỗ giữ | Hộp hỏi chỉ ghi thư mục dự án (bỏ phần ngày giờ) nếu thấy cách giữ chỗ phức tạp |
| 2 | Hai Revit cùng máy xuất cùng dự án trong cùng giây: vẫn có thể lệch (bên sau sang `_2`) | Giữ chỗ chỉ trong một tiến trình; giữa hai tiến trình phải tạo thư mục trước khi hỏi (trái luật "bấm Không thì không có thư mục") | — |
| 3 | Excel: kiểm dung lượng trước khi tạo file bằng đúng kích thước gói, không thêm biên | Không thêm con số khách gặp; ổ đã qua ngưỡng `ExportMinFreeDiskMb` lúc chọn thư mục | Thêm biên nếu thấy hay gặp file dở |
| 4 | Câu lỗi file dở không kèm câu gốc của Windows | Câu gốc có thể chứa đường dẫn đầy đủ (tên tài khoản Windows) và đi tới Claude | Kèm mã lỗi nếu cần chẩn đoán |

## Việc cho MG / MT

- **MT:** nhóm `family` của `find_elements` (M1) và `list_elements` (đợt 1) gồm mọi `FamilyInstance` thuộc nhóm mô hình trừ cửa,
  cửa sổ, cột, dầm, nên gồm cả tấm kính (Curtain Panels) và đố kính (Mullions) của tường kính. Đổi loại hàng loạt vẫn an toàn,
  nhưng số "family" trên mô hình có tường kính sẽ lớn. Lượt B có tường kính (M4): MT xem có tách tấm kính, đố kính khỏi `family`
  ở **cả hai lệnh cùng lúc** không (ghi chú của test M1).
- **MT / chủ dự án:** cầu thang theo nét chỉ nhắc `tread_note` khi mặt bậc ngắn; đường đi quá dài cho mặt bậc rất sâu mà không
  nhắc. Thêm nhắc cần một con số mới (ngưỡng), nên chưa làm (ghi chú của test M3).
- **MG:** không có việc chuyển từ KA (hai lỗi ở mục trên đã sửa). Còn lại của test M2 (không phải lỗi): `sheets` kèm
  `all_sheets: false` bị từ chối "not both" (quyết định tự chọn 5 của test M2).

## Ghi chú cho M4 / M5

- Ngân sách `tools/list`: còn **9 023** ký tự; phần đã chia M4 3 600, M5 3 600 (`M0StaticTests.Budget`, đo theo cách của
  `M0StaticTests`: định nghĩa MCP mỗi lệnh + 1). Dự kiến sau lượt B khoảng 78 177 / 80 000. Vượt phần thì rút mô tả, không nâng trần.
- Chỗ giữ đăng ký nhóm: `src/AIchatREVIT.Tools.Core/ToolGroups.cs`, dòng `// m4:` và `// m5:` (dòng 69, 71 trên commit này), thêm
  dòng đăng ký ngay dưới chú thích của mình. Tên nhóm bắt đầu `m4-` / `m5-`.
- Lệnh ghi mới phải có mẫu trong `WriteToolSamples.M<k>.cs` (`SafetyBypassTests`, `PreviewGateTests`, `MGopATests` dùng);
  `StaticRulesTests` đếm lời gọi `context.Write(`.
- Thư mục xuất (nếu M5 cần đọc thư viện family): không ghi vào `Documents\AIchatREVIT\Xuat`; `ExportLocations` chỉ cho lệnh xuất.

## Đề xuất cho `CLAUDE.md` (luồng chính quyết)

Mục "Build và test" có thể thêm một dòng: "Khép lượt A (10/12/2026, `docs/ban-giao/m-khep-a.md`): tên thư mục xuất chọn cho
hộp hỏi được giữ tới lúc tạo (`ExportLocations`); Excel kiểm dung lượng trước khi tạo file, lỗi đĩa giữa chừng thì câu lỗi nêu
tên file dở (lớp lõi vẫn không xoá file)."

## Chưa kiểm được

- **Chưa chạy trên Revit thật, chưa chạy trên Windows** (ngoài CI). Hai việc của KA chạy được trên máy cloud (không cần Revit);
  dung lượng ổ Windows thật (`DriveInfo.AvailableFreeSpace`) chỉ chạy thật trên CI và máy khách.
- Các điểm chưa kiểm của M1, M2, M3 giữ như bàn giao từng bước (`docs/checklist-m1.md`, `-m2.md`, `-m3.md`).
- net48 và net8.0 chỉ chạy thật trên CI (máy cloud chỉ có runtime .NET 10).

## Thời gian

Khoảng 35 phút (từ khoảng 04:50 tới 05:25 UTC ngày 10/12/2026). Phần tốn nhất: sửa và test thư mục xuất, chờ CI (khoảng 12 phút).
Không xem được số token chính xác.
