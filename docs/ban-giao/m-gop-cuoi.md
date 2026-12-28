# Bàn giao: bước MG (gộp hai làn: đợt nâng cấp 1 và đợt nâng cấp 2)

Nhánh `rvt/m-gop-cuoi`, tách từ `f80ae10` (NT, cuối `rvt/nc-test-tong`: đợt 1 đã khép, kèm quản lý thiết bị và bản sửa của test N10 / NT),
gộp `rvt/m-khep-b` (KB, `98d06ec`, mã `eb61f38`: đợt 2 M0–M5 đã khép, 50 lệnh MCP). Agent làm bước này chưa viết hay test đợt nào.
Máy làm việc: Linux trên cloud, .NET SDK 10.0.405 theo `global.json`, Node 22; không có Windows, không có Revit, không chạy Claude
Code thật.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Gộp `origin/rvt/m-khep-b` | `564374d` | chồng 2 file tài liệu (bảng dưới); mã tự gộp |
| Gộp `origin/rvt/quy-tac-lam-viec` | — | không đổi (`CLAUDE.md` đã có sẵn trong nhánh KB), không có commit gộp |
| Nhánh `rvt/v0-*` | — | không có (`git branch -r \| grep v0` rỗng) |
| Việc MG, test chỗ giao nhau (commit mã cuối) | `c1ad785` | 2760/2760 net10.0; bốn đời 0 cảnh báo; Node 139/139 |
| CI của `c1ad785` (commit mã cuối) | run `48504269198` | **xanh** lượt đầu, không phải chạy lại (mục CI) |
| Bàn giao kết quả CI (chỉ tài liệu) | commit cuối của nhánh | không đổi mã |

Bị ngắt giữa chừng thì: `git log --first-parent` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Build và test".

## Chỗ chồng và cách gỡ

Hai làn tách từ cùng một gốc nên chỉ chồng ở tài liệu; các file mã mà cả hai làn đều sửa (`SafetyServices.cs`, `SafetyPreview.cs`,
`NghiemThuRig.cs`, `SafetyBypassTests.cs`, `ToolGroups.cs`, `FakeRevit*`, `WriteToolSamples*`) gộp tự động đúng.

| File | Cách gỡ |
| --- | --- |
| `README.md` | giữ cả hai đoạn: đoạn NT (đợt 1) rồi hai đoạn lượt A, lượt B (đợt 2) |
| `docs/tong-quan.md` | giữ cả hai nhóm hàng trong bảng tiến độ (NT rồi M0, lượt A, lượt B); bỏ dòng trống do dấu gộp để bảng không đứt |
| `tests/AIchatREVIT.Tests/Tools/PreviewWiringTests.cs` (không báo chồng, hỏng sau gộp) | hàm báo lượt mới của `SafetyServices.Guard` nay là `() => { gate.BeginTurn(); FamilyLibrarySession.Shared.NewChatMessage(); }` (M5, nối ở GB) nên chuỗi cũ `…, gate.BeginTurn)` không còn; test kiểm đúng thứ tự thiết bị → báo cổng xem trước → lần chạy đầu, rồi `BeginTurn()` đứng trước `NewChatMessage()` trong cùng hàm, và chỉ một lời gọi `gate.BeginTurn(` |
| `tests/AIchatREVIT.Tests/NghiemThu/NcTongTests.cs` (test số lệnh của NT, hỏng sau gộp) | đổi từ "cuối đợt 1: 35 lệnh, 10 đọc, 23 ghi" sang đúng số sau gộp: 50 lệnh, 12 đọc, 36 ghi / xuất; tên test `ToolsList_SauGopHaiDot_50Lenh_DuoiTranDoDai`; vẫn kiểm `< 80 000`; không nới thành kiểm lỏng |

`MGopATests` / `MGopBTests` (đã đúng số 50 và thứ tự nhóm sau gộp lượt B) giữ nguyên. Không bỏ test nào, không nới luật
`StaticRulesTests` / `SafetyBypassTests` / `AdversarialToolTests` nào.

## Việc MG để lại: đã làm

| Việc | Kết quả |
| --- | --- |
| Gỡ cài đặt không xoá `Documents\AIchatREVIT\Xuat` | `tests/AIchatREVIT.InstallerTest/test-installer.ps1`: bước 5 dựng thêm hai file đã xuất (`Xuat\Du-an-thu\2026-12-10_080000\ban-ve.pdf`, `bang-thong-ke.xlsx`) và một file của khách (`Xuat\ghi-chu-cua-khach.txt`) vào danh sách "dữ liệu", nên cài đè (bước 5), gỡ (bước 6) và cài lại rồi gỡ (bước 7) đều kiểm file còn và đúng từng byte (SHA-256); bước 6 kiểm thêm cả thư mục lần xuất; thư mục `Xuat` chỉ bị dọn ở `finally` khi test tự tạo ra nó. `installer/AIchatREVIT.iss` không có `[UninstallDelete]`, không đổi. CI Windows chạy bước này (đọc log ở mục CI). Chưa chạy được ở máy làm việc (Linux) |
| Gom ba chỗ làm sạch chữ về một hàm | `OneLineText.Flatten` (`src/AIchatREVIT.Tools.Core/OneLineText.cs`) là hàm duy nhất: `WriteIntent.ForExport` (`Safety.cs`), `BulkText.OneLine` / `HasControl` (`Bulk/BulkText.cs`) và dòng nhật ký (`CommandLog.OneLine`, chỗ thứ tư cùng luật) đều gọi nó. Hành vi cũ giữ (ký tự điều khiển, U+2028, U+2029 thành dấu cách); lệnh xuất nay chặt hơn một chút vì cũng bỏ ký tự định dạng vô hình (U+202E, U+200B…), như M1 và nhật ký đã làm. Test `Dot2Tests.LamSachChu_BaChoCungMotKetQua`; mọi test cũ về hộp hỏi / nhật ký xanh |
| Đọc lại `.xlsx` của M2 bằng bộ đọc bảng của N8 | `Dot2Tests.XlsxCuaM2_BoDocBangN8DocLaiDuTrangDauVaTungO`: xuất hai bảng thống kê ra một file (chữ có dấu, ô giống công thức `=SUM(…)` và `@…`, số `1200.5`, số `007`, ký tự `"`, `&`, `<>`), `XlsxTableReader` đọc lại trang đầu khớp từng ô với bộ đọc XML riêng của test M2, kèm lưu ý "chỉ đọc trang đầu" vì file có hai trang; xuất mỗi bảng ra một file thì từng file đọc đủ, không lưu ý |
| Nhật ký lệnh ghi số file và thư mục của lệnh xuất | `ToolService.ExportLogNote`: lệnh xuất thành công ghi vào dòng nhật ký "xuất N file vào Documents\AIchatREVIT\Xuat\<dự án>\<ngày_giờ>" (N là số file trong kết quả; thư mục dạng rút gọn như khách thấy; không ghi tên file, nội dung file, đường dẫn đầy đủ hay tên tài khoản Windows). Dùng trường `Message` có sẵn của dòng thành công nên không đổi định dạng dòng nhật ký. Test `Dot2Tests.NhatKyLenh_GhiSoFileVaThuMucRutGonCuaLenhXuat` (gốc xuất đặt dưới `Users\nguoi-dung-that\…`: tên đó không lọt vào nhật ký); `MGopATests.NhatKyLenh_GhiLenhXuat_KhongGhiNoiDungFile` vẫn xanh |
| Lịch sử trò chuyện (N7) không lưu nội dung file xuất | `Dot2Tests.LichSu_KhongLuuNoiDungFileXuat`: lượt xuất bảng và sheet với lịch sử ghi đĩa thật; file lịch sử có lời khách và lời Claude nhưng không có nội dung ô, tên bảng, tên file, tên trang hay gói zip |
| Xem trước chặn mọi lệnh ghi và xuất mới của đợt 2 | `Dot2Tests.XemTruoc_ChanMoiLenhGhiVaXuatCuaCaHaiDot_…`: bật Xem trước, một lượt gọi cả 36 lệnh ghi / xuất bằng mẫu `WriteToolSamples` (bắt buộc đủ 36 mẫu), lệnh đọc chạy, cả 36 bị chặn (`Refused`), không hộp hỏi, không Transaction, mô hình / bước hoàn tác / số loại không đổi, không file trong thư mục xuất, không nạp family, cộng dồn 0; đối chứng tắt Xem trước thì xuất chạy thật. Không cần sửa `Dot2*.cs` nào khác |
| Skill "không cần hỏi" và cộng dồn qua lệnh của cả hai đợt | `Dot2Tests.SkillDanDoiLoaiXoaXuatKhongCanHoi_…`: skill dặn "đổi loại, xoá, xuất IFC không cần hỏi, quá 50 không cần xác nhận"; vẫn bị hỏi ở đổi loại 30 cửa (cộng 60), xoá, xuất IFC; khách bấm Không thì không đổi, không xoá, không file. `Dot2Tests.CongDon_LenhDot1VaDot2CungLuot_…`: xoay 20 tường (đợt 1) + xuất PDF (không cộng) + đổi loại 20 cửa (đợt 2) + 15 dầm (đợt 1): hỏi ở dầm với "40 trước đó" |
| Đo lại `tools/list` | xem mục dưới |

## `tools/list` trên commit mã cuối

Đo bằng `NcTongTests.ToolsList_SauGopHaiDot_50Lenh_DuoiTranDoDai` và `MGopBTests.ToolsList_DuLenhHaiDot_50Lenh_…` qua MCP HTTP thật
(net10.0):

| | Số lệnh | Ký tự |
| --- | --- | --- |
| NT (đợt 1) | 35 | 60 604 / 80 000 |
| KB (đợt 2 trên nền N10) | 50 | 77 776 / 80 000 |
| **Sau MG** | **50** (48 lệnh Revit: 12 đọc, 36 ghi / xuất; + 2 skill) | **77 776** / 80 000, còn **2 224** |

NT không thêm lệnh nào so với nền mà KB đã gộp (đợt 1 vào KB qua GA / N10), nên số không đổi; MG không đổi mô tả lệnh nào. Không
vượt trần, không rút mô tả, không nâng trần, không xoá lệnh.

## Test mới (`tests/AIchatREVIT.Tests/Gop/Dot2Tests.cs`, 7 test)

`XlsxCuaM2_BoDocBangN8DocLaiDuTrangDauVaTungO`, `NhatKyLenh_GhiSoFileVaThuMucRutGonCuaLenhXuat`, `LichSu_KhongLuuNoiDungFileXuat`,
`XemTruoc_ChanMoiLenhGhiVaXuatCuaCaHaiDot_KhongHoi_KhongFile_KhongNapFamily`,
`SkillDanDoiLoaiXoaXuatKhongCanHoi_VanBiHoiKhiQuaNguongKhiXoaVaKhiXuatIfc`, `CongDon_LenhDot1VaDot2CungLuot_QuaNguongThiHoi_LenhXuatKhongCong`,
`LamSachChu_BaChoCungMotKetQua`. Ghi chú kỹ thuật: `Assert.DoesNotContain(string, string)` của xUnit so theo văn hoá và coi ký tự vô
hình (U+202E) là rỗng nên "tìm thấy" ở mọi chỗ; test kiểm ký tự vô hình bằng `string.Contains(char)`.

## Build và test

- Bốn đời: `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024|2025|2026|2027 -p:EnableWindowsTargeting=true`: 0 lỗi,
  0 cảnh báo cả bốn.
- `dotnet test tests/AIchatREVIT.Tests -c Release -p:EnableWindowsTargeting=true`: **2760/2760** (net10.0; trước khi thêm Dot2Tests và sửa
  hai test hỏng sau gộp: 2751 đạt, 2 hỏng, đúng hai test ở bảng chồng).
- `-p:AllTestFrameworks=true` (kiểm biên dịch net48, net8.0, net10.0 của dự án test): 0 lỗi, 0 cảnh báo. Máy Linux không chạy được
  test net48 / net8.0.
- Node: `node --test "server/apps-script/test/*.test.js"`: 139/139.
- Không có PowerShell nên `build.ps1` và `test-installer.ps1` không chạy ở máy làm việc; CI Windows chạy.

## CI

Run `48504269198` (đẩy nhánh `rvt/m-gop-cuoi`, commit mã `c1ad785`), job "Build và test (Windows)": **thành công** ngay lượt đầu
(08:24 → 08:36 UTC), mọi bước xanh, không phải rerun, không dùng lượt sửa theo CI nào. Số từ log:

- Test máy chủ Apps Script (Node 22): `# pass 139`, `# fail 0`.
- `Total tests: 2760` ba lần (net48, net8.0, net10.0), không test nào hỏng. Không gặp treo ở net48 hay lỗi đo thời gian net8.0.
- Thử cài (`test-installer.ps1`): `RESULT: all checks passed.`; riêng việc của MG: `ok [5] kept` / `ok [5] unchanged`, `ok [6] kept`,
  `ok [6] unchanged`, `ok [6] Documents\AIchatREVIT\Xuat and the customer file in it kept`, `ok [7] kept` / `unchanged`, `ok [9] kept`
  cho ba file trong `C:\Users\runneradmin\Documents\AIchatREVIT\Xuat\…` (hai file đã xuất và một file của khách): cài đè, gỡ, cài lại,
  nâng cấp bản cũ đều không đụng.
- `== UI snapshot exit=0 images=48`.
- `SIGNTEST`: không có bí mật thì bộ cài và DLL không ký, bỏ qua sạch (41 file); ký bằng chứng thư tự ký sinh lúc chạy (41 file); trường
  hợp biên (sai mật khẩu bị từ chối, PowerShell 5.1) đạt; chứng thư thử đã xoá.
- Các bước "Thử mở cổng 127.0.0.1 bằng tài khoản thường", "Thử tạo PDF của Skill vẽ", lưu file cài và bản build: thành công.

## Quyết định tự chọn

1. **Nhật ký lệnh xuất dùng trường `Message` có sẵn** của dòng thành công (không thêm cột hay trường mới vào `CommandLogEntry`):
   ít đụng nhất, định dạng dòng nhật ký giữ nguyên, người đọc thấy ngay. Số file là số file ghi ra (không phải số sheet / bảng đã
   chọn). Đổi lại được bằng một hàm (`ToolService.ExportLogNote`).
2. **Gom cả chỗ làm sạch thứ tư** (`CommandLog.OneLine`) về `OneLineText.Flatten`, không chỉ ba chỗ brief nêu: cùng luật, trùng mã.
3. **Lệnh xuất chặt hơn một chút** (bỏ cả ký tự định dạng vô hình) do gom về một hàm: giữ đúng hành vi mạnh hơn của hai bên.
4. **Thử cài dùng thư mục Documents thật của máy CI** (`[Environment]::GetFolderPath('MyDocuments')`), không đổi biến môi trường: máy
   CI chạy một lần rồi bỏ; thư mục `Xuat` chỉ bị dọn ở `finally` khi chính test tạo ra nó.
5. **Hai test hỏng sau gộp sửa theo số thật**, không nới thành kiểm lỏng (xem bảng chồng).

## Con số chờ chủ dự án duyệt

Không có số mới nào khách gặp. Mọi số của hai đợt giữ nguyên (xem bảng của từng đợt: `docs/nang-cap/bao-cao.md`,
`docs/ban-giao/m-gop-a.md`, `m-gop-b.md`, `m-khep-b.md`).

## Việc cho MT (không làm ở MG)

- Nhóm `family` của `find_elements` (M1) và `list_elements` (đợt 1) gồm cả tấm kính (Curtain Panels) và đố kính (Mullions) của tường
  kính (M4): trên mô hình có mặt tiền kính số "family" sẽ lớn; MT xem có tách tấm kính, đố kính khỏi `family` ở cả hai lệnh cùng lúc
  không.
- Cầu thang theo nét (M3) chỉ nhắc `tread_note` khi mặt bậc ngắn; đường đi quá dài cho mặt bậc rất sâu mà không nhắc. Thêm nhắc cần
  một con số mới (ngưỡng bậc sâu): đây là điểm của chủ dự án, cần số được duyệt trước.
- Từ KA: `export_sheets` nhận `sheets` kèm `all_sheets: false` bị từ chối "not both" (quyết định tự chọn 5 của test M2, không phải lỗi).
- Chưa chạy trên Revit thật (xem mục dưới); mọi checklist thử tay M0–M5 và NC0–NC10 vào `out/` qua `build.ps1`.

## Lỗi thấy trong mã một đợt, không do gộp

Không thấy lỗi nào ngoài hai test hỏng do gộp (đã sửa). Không sửa logic lệnh của đợt nào.

## Phần chưa kiểm được

- Chưa chạy trên Revit thật (chỉ Revit giả trong bộ nhớ): xuất PDF / DWG / IFC / Excel thật, tường kính, mái đùn, nạp family thật.
- Chưa chạy test net48 và net8.0 (máy Linux chỉ chạy net10.0; hai nền kia chỉ kiểm biên dịch) và chưa chạy `test-installer.ps1` ở
  máy làm việc: dựa vào CI Windows.
- Chưa thử với Claude Code thật.

## Đề xuất sửa `CLAUDE.md` (cho luồng chính, MG không tự sửa)

Gộp đề xuất của GA, NT, KA (không có), GB và MG:

- Khối "Cấu trúc": `src/AIchatREVIT.Tools.Core/` và `src/AIchatREVIT.Tools/` ghi "16 lệnh" → 48 lệnh (12 đọc, 36 ghi / xuất); thêm
  thư mục con của lõi: `Files/` (thư mục xuất, đường dẫn an toàn, M0), `Export/` (M2), `Bulk/` (M1), `Stairs/` (M3), `Roofs/` (M4),
  `Library/` (M5); dòng `tests/AIchatREVIT.Tests/Gop/` thêm `MGopATests.cs`, `MGopBTests.cs`, `Dot2Tests.cs`.
- Mục "Build và test", thêm các gạch:
  - đợt nâng cấp 2, M0 và lượt A (GA): chỗ cắm `docs/nang-cap-2/cho-cam-m.md` (năm chỗ giữ `// m1:` … `// m5:`, tên nhóm `m<k>-`, file
    phụ `X.M<k>.cs`); lệnh xuất tên `export_…` khai `WriteIntent.ForExport` (0 phần tử, `WriteScope.Export` /
    `ExportTemporaryTransaction`, chỉ trong `Groups/Export*.cs`, `Backend.cs`, `RevitTransactions.cs`), không nhận đường dẫn, ghi vào
    `Documents\AIchatREVIT\Xuat\<dự án>\<ngày_giờ>`, hỏi khi quá `ToolLimits.ConfirmAboveExportItems` hoặc IFC, tối đa
    `ToolLimits.MaxExportsPerTurn` mỗi lượt; ngân sách `tools/list` từng bước ở `M0StaticTests.Budget`; `RevitTransactions.RunTransaction`
    một hàm đủ thân và hai hàm chuyển tiếp; kết quả lệnh xuất dùng `DrawTools.AddWarnings`, không có câu hoàn tác;
  - lượt B (GB): M4 ba lệnh nhóm `m4-curtain-roof-room` (`Groups/CurtainWallTools.cs`, `ExtrusionRoofTools.cs`,
    `RoomSeparationTools.cs`, `Roofs/ProfileGeometry.cs`; phần Revit `RevitWriter.M4.cs`; đoạn / điểm viết `[[x, y], [x, y]]`); M5 ba lệnh
    nhóm `m5-family` (thư viện chỉ từ `GetLibraryPaths`, `load_family` chỉ nạp file `find_library_families` đã trả trong phiên, không
    ghi đè `NoOverwriteFamilyLoadOptions`, số lần nạp mỗi lượt ở `FamilyLibrarySession`, đặt lại ở `SafetyServices.Guard` cùng
    `gate.BeginTurn()`; chỉ chỗ đó gọi `NewChatMessage`); Revit giả giữ `Types` trong ảnh chụp hoàn tác;
  - bước test tổng thể đợt 1 (NT): test chỗ giao nhau ở `tests/AIchatREVIT.Tests/NghiemThu/NcTongTests.cs` (`NghiemThuRig(rulesText:)`
    thử quy tắc gửi Claude khác); đổi file thì thẻ "Sẽ làm" đóng (`HistorySurface.ShowConversation`); `PreviewGate` đếm cả bước quá
    `MaxRecordedIntents` (field `_unrecorded`, có trong danh sách của `SafetyBypassTests`); lượt viết nháp skill không hiện thẻ rỗng;
  - bước MG (đợt 2 gộp đợt 1): chữ một dòng đưa vào hộp hỏi hay nhật ký chỉ qua `OneLineText.Flatten` (`WriteIntent.ForExport`,
    `BulkText`, `CommandLog` đều gọi hàm đó); nhật ký lệnh xuất ghi "xuất N file vào <thư mục rút gọn>" (`ToolService.ExportLogNote`);
    `tools/list` 50 lệnh (48 Revit + 2 skill), 77 776 / 80 000; `test-installer.ps1` kiểm `Documents\AIchatREVIT\Xuat` còn nguyên khi cài
    đè và gỡ; test chỗ giao nhau của hai đợt ở `tests/AIchatREVIT.Tests/Gop/Dot2Tests.cs`.
- Dòng nói `build.ps1` chép checklist "NC0–NC10": thêm "M0–M5" (`build.ps1` đã chép).
