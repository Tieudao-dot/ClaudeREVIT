# Bàn giao: bước test M5 (đặt family gắn chủ, thư viện family) — lượt B, đợt nâng cấp 2

Nhánh `rvt/m5-test`, tách từ `ba98169` (GB), đã gộp `origin/rvt/quy-tac-lam-viec`. Agent test là agent mới, chưa viết M5. Máy cloud
Linux, .NET SDK 10.0.405; không có Revit, không có Windows, không chạy Claude Code thật.

## Đã kiểm gì

- Rà mã `HostedFamilyTools`, `LibraryFamilyTools`, `LibraryIndex`, `FamilyLibrarySession`, `RevitWriter.M5`, `RevitBackend.M5`, đối chiếu
  điều kiện xong của M5 và quy ước chung: mm qua bộ đổi đơn vị, mọi lệnh ghi qua `ToolContext.Write`, một bước Ctrl+Z, không tham số
  confirm / force / skip, Xem trước chặn cả `load_family`, `rfa` không phải `path`, `NoOverwriteFamilyLoadOptions`, số lần nạp theo lượt
  chat (GB đã nối ở `SafetyServices.Guard`). `tools/list` không đổi (chỉ sửa chữ lỗi, không sửa mô tả lệnh): 74 204 + M4 theo bàn giao GB.
- Thử phá (`tests/AIchatREVIT.Tests/Tools/M5/M5TestAttackTests.cs`, 52 ca): file hoặc thư mục bị thay bằng lối tắt giữa lúc tìm và lúc nạp;
  tên thiết bị (`CON`, `NUL`, `COM1`, `LPT9`, `AUX`, thư mục `CON`); đuôi `.`, luồng `:stream`, ký tự NUL, `..`, `\\server`, `//server`,
  `/etc`, `C:`; tên Unicode (có dấu, chữ Hán) và tên giả bằng chữ Cyrillic; 11 lần nạp xen lần lỗi (đời mới, thiếu file) với lần thành công;
  lần nạp bị lỗi Revit không tốn lượt; lượt chat mới đặt lại bộ đếm; số âm, 0, 1e308, 1,5, NaN dạng chữ, null, chuỗi cực dài, ký tự
  wildcard, `types` sai kiểu / quá 20 / rỗng, `rfa` là mảng hoặc đối tượng; `host_id` 0, âm, thập phân, chữ, `long.MaxValue`; danh sách rỗng;
  một mục xấu trong nhiều mục (không ghi gì).
- Cấy lỗi (17, mỗi lỗi chạy nhóm test M5, MGopB, quy tắc tĩnh, SafetyBypass): bỏ kiểm tường kính / xếp chồng, bỏ "chỉ file đã tìm", bỏ trả
  lượt khi nạp lỗi, bỏ kiểm cao độ tường, bỏ kiểm điểm trong biên sàn / trần, bỏ lọc bản sao lưu `.0001.rfa`, bỏ bỏ-qua lối tắt thư mục
  con, nới độ sâu, bỏ `SafePaths` khi nạp, bỏ kiểm family trùng tên, bỏ đòi `types` khi có type catalog, bỏ trần 10 lần, bỏ đặt lại bộ
  đếm theo lượt, bỏ từ chối tường cong, bỏ kiểm `along_mm`, bỏ `NoOverwriteFamilyLoadOptions`. **16 trên 17 bị test bắt.** Còn sót 1:
  bỏ kiểm thuộc tính lối tắt của chính file lúc nạp (`FileAttributes.ReparsePoint`): vẫn được `SafePaths.Problem` chặn trước đó, nên đây
  là lớp phòng thủ thừa, không phải lỗ hổng; giữ nguyên.

## Lỗi tìm và sửa (lời thường)

1. **Đặt family gắn chủ lên tường kính / tường xếp chồng** được nhận như tường thường (GB đã nêu nghi ngờ; đúng). Trên Revit thật tường kính
   không có mặt tường đặc nên khó đặt được, lệnh có thể lỗi khó hiểu. Nay bị từ chối trước khi ghi, kèm gợi ý (thay tấm kính bằng cửa
   đi / cửa sổ bằng tay, hoặc đặt lên tường thường, sàn, trần). Sửa `HostedFamilyTools.cs`, `Backend.M5.cs` (thêm `IsCurtain`, `IsStacked`),
   `RevitBackend.M5.cs` (đọc `WallType.Kind`), Revit giả `FakeRevit.M5.cs`; sửa đúng test của GB
   `MGopBTests.TuongKinh…` (đổi tên: đặt lên tường kính bị từ chối, đặt lên tường thường được, vẫn ba bước Ctrl+Z).
2. **`along_mm: null` được coi là 0** (đèn bị đặt ở đầu tường mà không báo), tương tự `x_mm` / `y_mm` / `rotation_deg` null. Nay null
   như thiếu: tường đòi `along_mm`, khoá không hợp chủ bị từ chối. Sửa `HostedFamilyTools.cs`.
3. **Thư viện nằm trên ổ mạng ánh xạ (vd `Z:`)** không bị bỏ qua (chỉ chặn đường `\\server`), trái với "chỉ thư mục trên ổ của máy".
   Nay bỏ qua kèm lý do, trong `LibraryIndex.RootProblem` (`DriveInfo.DriveType == Network`). Không kiểm được trên máy cloud (không có ổ
   mạng): ghi vào checklist.

Không thấy lỗi nào ở: lối tắt đổi giữa tìm và nạp (bị chặn, cả tệp lẫn thư mục), tên thiết bị, Unicode, bộ đếm 10 lần.

## Kết quả build / test (máy cloud, trước CI)

- Build bốn đời (`-p:RevitVersion=2024..2027`, `EnableWindowsTargeting`): 0 cảnh báo, 0 lỗi.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): **2664/2664** (trước khi sửa: 2612).
- `-p:AllTestFrameworks=true` (ba nền biên dịch) và `tests/AIchatREVIT.UiSnapshot`: 0 cảnh báo, 0 lỗi. Node `server/apps-script`: 139/139.
- CI: xem mục "Kết quả CI" bên dưới.

## Con số chờ chủ dự án duyệt

Không thêm số mới.

## Quyết định tự chọn

1. Tường kính / xếp chồng: từ chối trước khi ghi kèm gợi ý (cách rẻ, an toàn; nếu muốn để Revit báo lỗi rồi rollback thì chỉ cần bỏ khối
   `IsCurtain || IsStacked`).
2. Ổ ánh xạ mạng bị bỏ qua như đường `\\`; đổi lại được bằng cách bỏ `IsMappedNetworkDrive`.
3. `name_contains` có ký tự điều khiển không bị từ chối (chỉ là chuỗi tìm, không dùng làm đường dẫn).

## Chưa kiểm được / chuyển cho nhánh khác

- Chưa chạy trên Revit thật. Cần thử tay (đã thêm vào `docs/checklist-m5.md`): tường có Location Line khác Centerline (điểm đặt dời
  nửa bề dày từ đường định vị, có thể lệch nếu đường định vị là mặt hoàn thiện), tường kính và tường xếp chồng, ổ mạng ánh xạ.
- `GetSideFaces` của tường nhiều lớp và mặt cong chưa kiểm trên Revit thật (đã có đường "không có mặt phẳng" báo lỗi rõ).
- Lỗi ngoài phạm vi cho KB: không có.

## Kết quả CI

Run `48499036464` trên `dad2c7c` (**commit mã cuối**): **xanh**. Đọc log job "Build và test (Windows)": 7 lần build, 0 cảnh báo, 0 lỗi;
test net48, net8.0, net10.0 đều `Total tests: 2664` (3 lần, 0 lỗi); Node `# pass 139`, `# fail 0`; thử cài, cài đè, gỡ, cài lại:
`RESULT: all checks passed.`; chụp ảnh giao diện `UI snapshot exit=0 images=48`; SIGNTEST đạt (không secret: bỏ ký sạch 41 file;
chứng thư thử: ký 41 file, mật khẩu không lọt log, chứng thư thử đã xoá). Không có lượt sửa theo CI; không gặp treo net48.
