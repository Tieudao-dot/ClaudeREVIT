# Test độc lập bước gộp bản 26.12.6 (23/12/2026)

**Kết luận: ĐẠT phần kiểm được trên máy cloud; chờ CI Windows và thử trên Revit 2024.** Không thấy lỗi mã add-in ở chỗ
giao nhau. Còn một bài test cũ chập chờn (đỏ 1 trong 4 lần chạy đủ), chưa sửa.

Nhánh `rvt/ban-26-12-6-gop-test`, từ `rvt/ban-26-12-6-gop` @ `901486b`.

## Đã soát

- Test và mã của bốn nhánh: file trong `src/`, `tests/` của mỗi nhánh giống hệt bản gộp; `build.ps1` đủ mọi dòng danh sách
  của cả bốn nhánh. Không test nào bị tắt do gộp. Hai chỗ bớt dòng kiểm so với 26.12.5 thuộc nhánh con, đã ghi ở bàn giao
  của chúng (`lich-su-sua-nho.md`: bỏ dòng dữ liệu `"one"` theo chốt; bài chập chờn `TheTurnNeverComes…`: thay cách chờ).
- Test mới `tests/AIchatREVIT.Tests/Gop/Ban26126Tests.cs` (14 bài): tráo file family / thư mục xuất trong lúc thẻ đang mở;
  xem trước chặn nạp và xuất, không tính lượt nạp; `run_steps` không nhận nạp / xuất; thứ tự tắt (lịch sử, khung chat,
  cổng); số đo độ dài và dòng USD qua cuộc mới, cuộc mở lại, xoá lịch sử, mở lại add-in; số đo và tiền không vào file lịch
  sử; `context.log` là file riêng, không lẫn vào `commands.log`.
- Cấy lỗi: bỏ trả lại lượt nạp hụt, và để tổng tiền / số đo theo sang cuộc khác: đỏ. Tắt các bước kiểm lối tắt trong
  `PathPin`: **không đỏ** (bước so vị trí thật vẫn chặn; Windows còn có khoá).
- Cổng MCP khi tắt / dựng lại, cùng mã Bearer, tiến trình con còn sống: `McpPortInheritanceTests` đã có (phần tiến trình
  con chỉ chạy trên Windows); không thêm.
- Gói báo lỗi vẫn chỉ đọc `commands.log`; dòng độ dài ở "Kiểm tra hệ thống" chỉ có số và giờ.

## Đã sửa / thêm

- `DeviceChatTests.cs` dòng 409: `Assert.Empty(… Where …)` thành `Assert.DoesNotContain`, cùng điều kiện, để bỏ 3 cảnh báo
  biên dịch mới (1 cảnh báo × 3 nền, từ nhánh kích hoạt).
- Thêm `docs/checklist-cong-mcp.md` (đóng Revit khi Notepad còn mở; chép ra `HUONG-DAN-THU-CONG.md`), ghi "Revit 2024
  trước" ở mục Q của `checklist-lich-su.md`, thêm hai dòng vào `BuildLayoutTests`.
- `<Version>` 26.12.6, `gd6.md`, `ban-26-12-6.md`.

## Số liệu

- Add-in Revit 2024, biên dịch test net48, rồi 2025, 2026, 2027: 0 lỗi, 0 cảnh báo.
- `-p:AllTestFrameworks=true`: 0 lỗi, 123 cảnh báo (bằng 26.12.5; trước khi sửa là 126).
- `dotnet test -c Release` (net10.0), sau lần sửa mã test cuối: ba lần, 5588/5589, 5589/5589, 5589/5589.
- `node --test "server/apps-script/test/*.test.js"`: 164/164.

## Còn lại (không sửa)

- **Bài chập chờn** `GopDocLapTheTests.ADoubleClick_NeverFallsOntoTheNextCard(order: "RQG")`: đỏ một lần trong lần chạy đủ,
  đạt ở hai lần chạy đủ kế và 15 lần chạy riêng. Chưa bắt được câu lỗi. File test và mã thẻ không đổi so với 26.12.5. Suy đoán
  chưa chứng minh: thẻ kế được đưa lên từ luồng khác trong test (chú thích ở `Rig.NextCard(chat)` nói về khoảng này).
- `checklist-tmda-1..3.md` còn câu "chưa bấm được gì" (đã ghi ở bản giới thiệu).
- Trần `tools/list`: bốn nhánh không thêm lệnh; bài trần chữ đạt.

## Chưa kiểm được

Revit thật, Claude Code thật, Windows (khoá file, kế thừa socket, khoá file lịch sử), net48 / net8.0 chỉ biên dịch, hai cửa
sổ Revit thật, `build.ps1` và bộ cài (không có PowerShell).

## Dọn lối tắt trên net48 (sau CI Windows 51288214890)

- Ba ca `ExportFolderSwappedWhileTheCardIsOpen_WritesNothingOutside` đỏ vì phần dọn: `Directory.Delete(…, recursive: true)`
  của .NET Framework gặp junction thì gỡ junction nhưng vẫn ném `IOException`, che kết quả Assert. Chỉ sửa test.
- Bài tự gỡ lối tắt trong `finally` (không đệ quy, lỗi được giữ lại và kiểm sau), kiểm thư mục ngoài trống trước, rồi kiểm
  lại sau khi dọn. Trên Windows không tạo được junction thì đỏ.
- `FakeRevit.DeleteExportBaseFolder` (chạy trong `Dispose` của mọi `ToolHarness`, kể cả `PinRaceTests`) dùng
  `M0TempFolder.DeleteTree`: không đi theo lối tắt, không ném lỗi.
- Thử trên Linux: tắt tạm bước kiểm lối tắt của add-in (bản sao riêng) thì 3 ca đỏ ở câu `Assert.Empty` của thư mục ngoài,
  kể cả khi giả thêm lỗi dọn; chỉ giả lỗi dọn thì đỏ ở `Assert.Null(cleanup)`. net10.0: 5623 / 5623 đạt. Chưa chạy lại trên
  Windows / net48.
