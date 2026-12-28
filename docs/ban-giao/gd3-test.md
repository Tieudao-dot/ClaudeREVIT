# Bàn giao bước test giai đoạn 3: MCP server nhúng và 13 lệnh

Nhánh `rvt/gd3-test`, tách từ `3f363ee` (= commit cuối giai đoạn 3 `df783d8` + bảng tiến độ + gộp quy tắc `3db7d97`).
Agent test mới, chưa viết phần nào của giai đoạn 3. 09/12/2026. **Chưa chạy trên Revit thật, chưa chạy với Claude
Code thật** (máy build Linux, không có Revit; quy tắc cấm `claude -p`).

## Tiến độ

Cập nhật sau mỗi mốc (bị ngắt thì agent sau đọc mục này rồi làm tiếp).

- [x] Đọc quy tắc, kế hoạch (giai đoạn 3, 4), bàn giao `gd3.md`, `gd2-test.md`, checklist; rà toàn bộ mã giai đoạn 3.
- [x] Mốc 0: build bốn đời 0 cảnh báo, test net10.0 549/549 trên `3f363ee` (điểm xuất phát).
- [x] Mốc 1: sửa 8 lỗi, thêm test (`Tools/AdversarialToolTests.cs`, `Mcp/McpServerHardeningTests.cs`, 6 test tĩnh mới).
- [x] Mốc 2: cố ý làm hỏng mã 32 cách (D1–D10, E1–E9 ở mục "Cố ý làm hỏng mã"); mọi đột biến đã gỡ, `md5sum` khớp bản
  trước khi làm hỏng.
- [x] Mốc 3a: tài liệu (checklist bước 10–13, README, tổng quan, mục "Build và test" của CLAUDE.md); đẩy `e596562`.
- [x] CI lượt 1 (`48234924471`) đỏ: test có sẵn `TooManyConnections_Get503` (lỗi 16) và hai test mới chập chờn (lỗi 8).
  Sửa: đóng êm trong `McpHttpServer`, bỏ test đo thời gian. Sau sửa: build bốn đời 0 cảnh báo, test net10.0 620/620 ba
  lần liền, `AllTestFrameworks=true` biên dịch đủ net48, net8.0, net10.0.
- [x] CI lượt 2 (`48236143987`) đỏ: vẫn mất câu trả lời 503 / 401 trên Windows. Nguyên nhân: sau `Shutdown(Send)`,
  `TcpClient.GetStream()` ném lỗi nên server không đọc bỏ gì mà đóng luôn. Sửa: lấy stream trước khi `Shutdown`; test
  `EarlyRefusal_…` gửi thân hai đợt nên nay bắt được lỗi này cả trên Linux (đã thử: đỏ với thứ tự cũ, xanh với thứ tự
  mới). Build bốn đời 0 cảnh báo, test net10.0 620/620 ba lần liền, `AllTestFrameworks=true` biên dịch đủ ba nền.
- [x] CI lượt 3 (`48237172548`) xanh trên commit mã cuối `496cfd3`. Commit này chỉ ghi kết quả vào tài liệu.

## Đã kiểm gì

- **Rà mã** toàn bộ `src/AIchatREVIT.Mcp`, `src/AIchatREVIT.Tools.Core`, `src/AIchatREVIT.Tools`, `McpHost.cs`,
  `RevitConfirmation.cs`, phần nối với Claude Code (`ClaudeCommandLine.cs`, `ClaudeWorkspace.cs`), đối chiếu "Điều kiện
  xong" của giai đoạn 3 và bốn điểm kiểm của kế hoạch.
- **Thử phá MCP server** (`tests/AIchatREVIT.Tests/Mcp/McpServerHardeningTests.cs`, 32 trường hợp, chạy qua TCP thật):
  mã Bearer sai đúng một ký tự ở đầu / giữa / cuối (401); vòng so mã không dừng ở ký tự sai đầu tiên (kiểm cấu trúc);
  lỗi trả sớm vẫn đọc được khi máy khách còn đang gửi thân; mã không lộ trong mọi câu trả lời lỗi (400, 403, 404, 405, 411, 415, 401); `Content-Length` lớn hơn
  thân (cắt sau thời gian nhận, lệnh không chạy) và nhỏ hơn thân (400); khung HTTP mơ hồ (hai `Content-Length`, dấu `+`,
  số âm, số mũ, số tràn, kèm `Transfer-Encoding`: 411); hai yêu cầu dồn trong một kết nối (chỉ phục vụ yêu cầu đầu,
  `Connection: close`); đường dẫn viết kiểu khác (`http://…/mcp`, `/mcp/../mcp`, `/MCP`, `//mcp`, `/mcp/`, `/mcp%2f`:
  404); Host / Origin giả dạng (`localhost` thiếu cổng, `127.0.0.1.`, `localhost.evil…`, `[::1]`, `https://`,
  `…:<cổng>.evil…`, `file://`: 403); header quá 16 KiB (400, server vẫn chạy); kết nối im lặng giữ hết chỗ (503 hoặc
  đóng, lệnh không chạy, hết thời gian nhận thì phục vụ lại); tắt server khi còn kết nối im lặng (dưới 5 s); tắt rồi bật
  lại (mã mới, cổng cũ đóng, mã cũ bị 401, server đã Dispose không Start lại được); file cấu hình MCP nằm trong thư mục
  `mcp` của add-in, không có file `.tmp` sót, chỉ có 5 khoá (`type`, `url`, `headers`, `timeout`, `alwaysLoad`), tên
  file không chứa mã, xoá khi Dispose. Các ca có sẵn của giai đoạn 3 (thiếu Bearer, non-POST, đường dẫn khác, lệnh lạ,
  JSON sâu, thân quá lớn, Origin lạ, dừng khi đang chờ) chạy lại đạt.
- **Thử phá 13 lệnh** (`tests/AIchatREVIT.Tests/Tools/AdversarialToolTests.cs`, 34 trường hợp, trên Revit giả): toạ độ
  không phải số hữu hạn (1e400, -1e400, 1e308, `"NaN"`, `"Infinity"`, `null`, `true`, mảng); tường dài 0 / gần 0; đường
  gấp có điểm lặp; tên tầng / trục có ký tự Revit cấm; tên chỉ khác hoa thường coi là trùng; cửa vào tường không có hoặc
  không phải tường (rollback cả lệnh); cửa ngoài đầu tường; sửa thông số của phần tử / thông số không có (liệt kê cái có
  sẵn), giá trị sai kiểu (từ chối trước khi ghi); **sửa thông số của loại (type)**; **xoá tường có cửa, xoá tầng, xoá
  loại, xoá phần tử kèm phần tử phụ thuộc của nó**; lỗi trả Claude là câu văn, không có stack trace; không lệnh nào có
  tham số nhận mã, đường dẫn file, tên lớp, URL; hai lệnh khi Revit bận đều bị huỷ, lệnh sau chạy bình thường; huỷ sau
  khi Revit đã bắt đầu; lệnh tới lúc đang tắt bị từ chối và không bao giờ chạy; Claude Code chờ lâu hơn add-in; số trong
  schema lấy từ `ToolLimits`.
- **Kiểm tĩnh thêm** (`StaticRulesTests.cs`): kiểu `Transaction` / `SubTransaction` / `TransactionGroup` chỉ được nhắc
  trong `RevitTransactions.cs` (bắt cả tên đầy đủ, khai kiểu rồi `new(...)`, bí danh `using`); `IFailuresPreprocessor`
  gắn trước `Start()`, có `SetClearAfterRollback`, `ProceedWithRollBack`, `DeleteWarning`, hai nhánh `catch` đều
  rollback; `ConvertTo/FromInternalUnits`, `UnitTypeId` chỉ ở `RevitUnitConverter.cs`; `new RevitBackend(` chỉ ở
  `McpHost.cs`; toạ độ hình học không lấy `Level.Elevation`; hộp xoá hỏi `GetDependentElements`, `set_parameter` từ
  chối `ElementType` ở cả lõi và lớp Revit.
- **Đối chiếu Revit API** với `RevitAPI.xml` / `RevitAPIUI.xml` trong gói `Nice3point.Revit.Api.*` 2024.0.0, 2025.0.2,
  2026.0.4, 2027.0.0 (chỉ đọc siêu dữ liệu trong kho gói NuGet, không chép, không commit): mọi hàm / thuộc tính lớp
  `Tools` và `Addin` dùng có ở cả bốn đời (`Wall.Create`, `Floor.Create(Document, IList<CurveLoop>, ElementId,
  ElementId)`, `Grid.Create`, `Level.Create`, `Level.ProjectElevation`, `ViewPlan.Create`,
  `Creation.Document.NewFamilyInstance(XYZ, FamilySymbol, Element, Level, StructuralType)` và
  `(XYZ, FamilySymbol, Level, StructuralType)`, `ElementTransformUtils.RotateElement`, `FamilySymbol.Activate`,
  `Element.GetDependentElements`, `Category.BuiltInCategory`, `ExternalEvent.Create/Raise`, `ExternalEventRequest`,
  `TaskDialog`, `IFailuresPreprocessor`, `FailureHandlingOptions.SetFailuresPreprocessor/SetClearAfterRollback`,
  `UnitUtils.Convert*InternalUnits(double, ForgeTypeId)`, `UnitTypeId.*`, `ElementId(long)`, `ElementId.Value`).
  `ElementId(int)` và `IntegerValue` đã bỏ ở 2026/2027: mã dùng `RevitCompat`, đúng.
- **`claude --help` 2.1.340** (chỉ `--version`, `--help`): `--mcp-config <configs...>` nhận nhiều giá trị; add-in gửi
  lời nhắn qua stdin nên không bị nuốt nhầm. `--strict-mcp-config`, `--permission-mode dontAsk`, `--tools ""`,
  `--allowedTools` vẫn có.
- **Lặp test**: bộ test net10.0 chạy 3 lần liền sau lần sửa cuối, đều 619/619; hai test thời gian dễ chập chờn đã
  được làm chắc (xem lỗi 8).

## Danh sách lỗi

| # | Lỗi | Mức | Trạng thái |
| --- | --- | --- | --- |
| 1 | `set_parameter` nhận id của một **loại** (type): đổi thông số loại là đổi mọi phần tử dùng loại đó, trái mô tả "chỉ sửa phần tử" | vừa | Đã sửa: lõi (`EditTools.cs`) từ chối trước khi ghi, kèm tên loại và lý do; lớp Revit (`RevitWriter.SetParameter`) chặn lần nữa. Test `SetParameter_OnATypeId_IsRefused_AndNothingChanges` |
| 2 | Hộp xác nhận xoá chỉ đếm phần tử được chọn: xoá tầng ghi "Levels: 1" nhưng Revit xoá theo mặt bằng, tường, cột trên tầng; xoá loại xoá mọi phần tử dùng loại | vừa | Đã sửa: `DescribeElements(ids, withDependents)` lấy `Element.GetDependentElements` (bỏ phần nội bộ: sketch, mặt phẳng sketch, nét sketch, phần tử không có nhóm), câu tóm tắt ghi "Revit sẽ xoá theo N phần tử phụ thuộc (tổng …)", có dòng cảnh báo khi xoá loại; `WriteIntent.ElementCount` gồm cả phần phụ thuộc. 4 test `Delete_*` |
| 3 | Lớp Revit dùng `Level.Elevation` làm cao độ Z của hình học. `Level.Elevation` đo từ gốc cao độ của loại tầng (Project Base Point hoặc Survey Point), không phải gốc nội bộ: dự án có gốc dời lên / xuống thì cột, cửa, family bị đặt lơ lửng / chìm | vừa | Đã sửa: `RevitWriter.BaseZ(level) = level.ProjectElevation` cho tường, sàn, cột, family; tạo tầng xong đặt lại `Level.Elevation` đúng số Claude xin (cùng hệ với `list_levels`). Test tĩnh `Geometry_UsesProjectElevation_NotLevelElevation`; checklist bước 10 |
| 4 | Thời gian Claude Code chờ một lệnh (5 phút) **bằng** `BusyTimeout + FinishTimeout` (60 s + 4 phút): Claude Code có thể thôi chờ đúng lúc add-in sắp trả câu báo rõ ràng, Claude nhận lỗi mù mờ | thấp–vừa | Đã sửa: `ClaudeToolTimeout = BusyTimeout + FinishTimeout + ClaudeTimeoutMargin` (30 s) = 5 phút 30 s, tự đúng khi đổi hai số kia. Test `ClaudeCodeWaitsLongerThanTheAddinCanTake`. **Số đổi, chờ duyệt** |
| 5 | Huỷ (Claude Code ngắt) **sau khi** Revit đã bắt đầu lệnh (vd đang mở hộp xác nhận xoá) vẫn báo "cancelled before Revit started it; nothing was changed": sai, lệnh có thể đã ghi | thấp | Đã sửa: `ToolErrors.CancelledWhileRunning` ("kết quả chưa rõ, đọc lại mô hình"). Test `CancelledAfterRevitStarted_SaysOutcomeUnknown_NotNothingChanged` |
| 6 | Bảy giới hạn khách gặp viết thẳng trong lệnh / schema, không ở `ToolLimits` và không có trong bảng duyệt (độ dư trục tối đa, số trục đầu tối đa, độ dài chữ trục, góc xoay, độ dài tên, độ dài chữ, độ dài bộ lọc) | thấp | Đã sửa: chuyển vào `ToolLimits` (giữ nguyên giá trị), thêm vào bảng duyệt. Test `ToolCore_HasNoCustomerNumbersOutsideToolLimits`, `SchemaNumbers_ComeFromToolLimits` |
| 7 | `StaticRulesTests` lách được: `new Autodesk.Revit.DB.Transaction(`, `Transaction t = new(…)`, bí danh `using`; không kiểm `IFailuresPreprocessor` và rollback (đột biến "bỏ rollback", "lỗi vẫn commit", "bỏ preprocessor" sống sót) | thấp (lỗ của test) | Đã sửa: 5 test tĩnh mới (mục "Đã kiểm gì"); 9 cách lách E1–E9 và D5a–c, D7b đều bị bắt |
| 8 | Test chập chờn / treo: `Shutdown_FailsPendingWork_AndRejectsNewWork` treo mãi (không đỏ) khi `Shutdown` quên huỷ việc chờ; test đo thời gian so mã Bearer (viết ở bước này) đỏ trên CI Windows vì máy dùng chung nhiễu | thấp (lỗ của test) | Đã sửa: test Shutdown có hạn 10 s; bỏ đo thời gian, thay bằng kiểm cấu trúc vòng so (không `return` / `break` trong vòng, so hết độ dài mã đúng) cộng kiểm chức năng; test kết nối im lặng chờ phục hồi tới 10 s |
| 9 | `gd3.md`, bảng con số: dòng `FinishTimeout` ghi "nhỏ hơn 5 phút của Claude Code", thực ra 60 s + 4 phút = đúng 5 phút (gốc của lỗi 4) | thấp (tài liệu) | Ghi ở đây, không sửa `gd3.md` theo quy tắc; bảng đúng ở mục "Con số" dưới |
| 10 | Vòng nhận kết nối (`McpHttpServer.AcceptLoopAsync`) chỉ bắt `SocketException`: lỗi loại khác khi chưa tắt làm vòng dừng im lặng, server không nhận kết nối mới tới khi khởi động lại Revit | thấp | Chưa sửa: chưa thấy đường nào gây ra trên .NET; sửa đúng cần cách báo "MCP chết" lên khung chat (giai đoạn 4 / test tổng thể) |
| 11 | Ghi câu trả lời không có hạn giờ: tiến trình cục bộ đã có mã Bearer mà không đọc câu trả lời sẽ giữ một chỗ kết nối | thấp | Chưa sửa: cần có mã Bearer mới làm được, câu trả lời ≤ 40 000 ký tự vừa bộ đệm socket; ghi để test tổng thể xem |
| 12 | `get_model_info`, `list_levels` không có tham số phân trang; mô hình rất lớn thì kết quả bị cắt ở 40 000 ký tự (có lời nhắn) | thấp | Chưa sửa: không gặp ở dự án thường; ghi cho giai đoạn sau |
| 13 | Chiều cao tường trả về đọc từ hộp bao (bounding box), không từ thông số `WALL_USER_HEIGHT_PARAM`; tường có profile sửa tay có thể báo lệch | thấp | Chưa sửa: cần Revit thật để so; checklist bước 3, 10 |
| 14 | Các tầng dùng loại tầng có gốc cao độ khác nhau (một Project Base Point, một Survey Point) thì hiệu cao độ `list_levels` báo không còn là khoảng cách thật | thấp | Chưa sửa: hiếm; nên báo `ProjectElevation` kèm theo ở giai đoạn sau nếu chủ dự án gặp |
| 16 | Server trả lỗi sớm (503 đầy chỗ, 401, 413…) rồi đóng ngay khi yêu cầu chưa đọc hết: trên Windows việc đóng như vậy sinh RST, máy khách mất luôn câu trả lời (thấy "connection aborted" thay cho 503). CI lần đầu của nhánh này bắt được ở test có sẵn `TooManyConnections_Get503` (net48 và net8.0) | thấp–vừa | Đã sửa: `McpHttpServer` đóng êm (`Shutdown(Send)`, đọc bỏ phần còn lại tối đa `McpLimits.CloseLinger` = 500 ms, khi server không đang tắt). Test `EarlyRefusal_IsStillReadable_WhileTheClientIsStillSendingTheBody` (chỉ Windows mới tái hiện được lỗi gốc) |
| 15 | `Transaction.Start()` ném lỗi (không trả `Failed`) khi Revit đang ở chế độ sửa (edit mode) mà `DocumentProblem` không bắt được | thấp | Chưa sửa: lỗi vẫn thành câu "unexpected error" kèm tên lệnh, mô hình không đổi; cần Revit thật để biết trường hợp |

Tổng: tìm **16**, sửa **9** (1–8, 16). Lỗi 9 là lỗi tài liệu đã ghi lại; 10–15 thấp, cần Revit thật hoặc thuộc phần
sau.

### Cố ý làm hỏng mã

Script ở thư mục tạm (không commit), mỗi đột biến: sửa một chỗ, build lớp Revit đời 2026 nếu chạm lớp đó, chạy cả bộ
test net10.0, rồi trả file về bản cũ; cuối cùng `md5sum -c` khớp mọi file trước khi làm hỏng.

| # | Đột biến | Kết quả |
| --- | --- | --- |
| D1 | Bỏ kiểm mã Bearer | Bị bắt (5 test) |
| D2 / D2b / D2c | Bỏ kiểm Origin / Host / giới hạn cỡ thân | Bị bắt (6 / 9 / 1 test) |
| D3a–d | Quên đổi mm cho toạ độ; đổi thông số mm như m²; đổi góc như chiều dài; hệ số tay `/ 304.8` | Bị bắt (6 / 2 / 1 / 12 test) |
| D4 | Chạy lệnh trên luồng nền, ngoài hàng đợi | Bị bắt (38 test, Revit giả ghi lời gọi sai luồng) |
| D5a–c | Bỏ rollback khi lỗi; lỗi Revit vẫn commit; bỏ `IFailuresPreprocessor` | Trước bước test: **sống sót**. Nay bị bắt (test tĩnh mới) |
| D6a–c | Cổng an toàn không hỏi; lệnh xoá không đánh dấu phá; ghi trước rồi mới hỏi | Bị bắt (6 / 6 / 5 test) |
| D7a–b | Đổi tiền tố tên Transaction; Transaction không lấy tên theo lệnh | Bị bắt (9 / 1 test) |
| D8a | Việc đã hết giờ vẫn chạy | Bị bắt (4 test) |
| D8b | `Shutdown` không huỷ việc đang chờ | Trước: **treo** cả bộ test. Nay bị bắt (2 test, đỏ sau 10 s) |
| D8c | `Drain` ném lỗi ra Revit | Sống sót: **đột biến tương đương**, `WorkItem.Run` đã tự bắt mọi lỗi nên nhánh `catch` của `Drain` là lưới an toàn không có đường tới |
| D9 | Bỏ chặn sửa thông số của loại | Bị bắt (1 test) |
| D10 | So mã Bearer dừng ở ký tự sai đầu tiên | Bị bắt (test cấu trúc vòng so) |
| E1–E3 | `Transaction` tên đầy đủ / khai kiểu + `new(…)` / bí danh `using` | Bị bắt (test tĩnh mới; trước bước test cả ba lọt) |
| E4–E9 | Hệ số tay `304.8`; `UnitUtils` ngoài converter; `Task.Run` trong lệnh; tên Transaction viết tay; ghi không qua cổng; `Level.Elevation` làm Z | Bị bắt |

## Kết luận từng điểm của kế hoạch

1. **Giao thức MCP và kiểm tham số có test tự động: đạt.** `initialize`, `tools/list`, `tools/call` ở cả hai thời kỳ
   giao thức; JSON hỏng, thiếu trường, sai kiểu, số âm / 0 / quá lớn / không hữu hạn, danh sách rỗng / quá giới hạn đều
   có test, lỗi trả Claude là câu văn kèm gợi ý sửa. Sau bước test có thêm 66 trường hợp thử phá và 6 test tĩnh.
2. **Đổi đơn vị đúng: đạt (sau khi sửa lỗi 3).** Vào mm / độ / m² / m³, ra đơn vị nội bộ qua một chỗ
   (`RevitUnitConverter.cs`, chỉ nơi này gọi `UnitUtils`, test tĩnh bắt cả `ConvertToInternalUnits`, `UnitTypeId`);
   Revit giả dùng hệ số lạ (0,004) nên lệnh nào quên đổi là đỏ; kích thước trả về đọc lại từ phần tử Revit đã tạo, đổi
   về mm. Cao độ Z nay theo gốc nội bộ (`ProjectElevation`), cùng gốc với toạ độ X, Y.
3. **Không gọi Revit API ngoài luồng chính: đạt.** Mọi lệnh (cả đọc, cả nhánh lỗi / huỷ / hết giờ) đi qua
   `MainThreadDispatcher` → `ExternalEvent` → `Drain` trên luồng chính; Revit giả ghi lại mọi lời gọi sai luồng và test
   kiểm danh sách đó rỗng; đột biến chạy lệnh ngoài hàng đợi làm đỏ 38 test; việc hết giờ / huỷ / tới lúc đóng bị bỏ
   bằng một phép so-và-đổi nguyên tử nên không bao giờ chạy muộn; `Drain` không ném gì ra Revit.
4. **Mỗi lệnh ghi đúng một `Transaction` tên `AIchatREVIT: <tên lệnh>`, lỗi giữa chừng rollback toàn bộ: đạt.** Một
   chỗ mở Transaction (test tĩnh nay bắt cả cách lách), tên lấy từ `ToolNames.TransactionName`, `IFailuresPreprocessor`
   gắn trước `Start()`, mọi nhánh lỗi rollback, `SetClearAfterRollback(true)`; Revit giả kiểm một Transaction mỗi lệnh,
   đúng tên, và mô hình không đổi khi lỗi giữa chừng (vd cửa thứ hai sai tường thì cửa thứ nhất cũng không còn).

**Ba chỗ Revit API rủi ro** (chỉ đọc tài liệu API bốn đời, chưa chạy thật):

- `NewFamilyInstance` cho cửa / cửa sổ: dùng đúng overload `(XYZ, FamilySymbol, Element host, Level, StructuralType)`,
  có ở cả bốn đời; symbol được `Activate()` trước khi đặt; điểm đặt nay lấy cao độ `ProjectElevation`. Còn phải thử
  thật: cửa trên tường cong, cao bậu với loại cửa không có thông số bậu.
- `ExternalEvent.Raise` khi Revit bận: tài liệu ghi Revit chỉ xử lý sự kiện ngoài khi **không có lệnh hay chế độ sửa
  nào đang chạy**; `Raise` trả `Accepted / Pending / Denied / TimedOut`. Hàng đợi gọi lại `Raise` mỗi 1 s, hết 60 s thì
  bỏ hẳn việc (không chạy muộn), nên thiết kế khớp tài liệu. Còn phải thử thật: hộp thoại modal (Project Units) có
  chặn sự kiện như mong đợi không (checklist bước 6).
- `TaskDialog` trong `IExternalEventHandler.Execute`: hợp lệ (TaskDialog phải gọi trên luồng chính, `Execute` chạy trên
  luồng chính). Trong lúc hộp mở, việc khác trong hàng hết giờ "bận" và không chạy muộn; lệnh đang mở hộp có
  `FinishTimeout` 4 phút; Claude Code chờ 5 phút 30 s. Còn phải thử thật: hộp theo giao diện tối, có bị Revit đè không.

Thêm: `IFailuresPreprocessor` gắn cho mọi lệnh ghi (một chỗ mở Transaction); API tầng / trục / sàn / cột có đủ bốn đời
(`Floor.Create` mới có từ 2022, đủ cho 2024+); thông số có đơn vị trong `set_parameter` đổi theo
`GetDataType()` → mm / độ / m² / m³ qua `UnitUtils` rồi `Set(double)`; chữ thì `Set(string)`; chỉ thông số số có đơn vị
khác (độ dốc, tiền…) mới dùng `SetValueString` theo đơn vị hiển thị của dự án (chờ thử thật, dấu thập phân theo máy).

## Con số chờ chủ dự án duyệt

Bảng của `gd3.md` vẫn đúng, trừ dòng "5 phút" và dòng `FinishTimeout` (xem lỗi 4, 9). Bổ sung, đều ở
`src/AIchatREVIT.Tools.Core/ToolLimits.cs`:

| Số | Dùng ở đâu | Khách thấy gì | Vì sao đề xuất |
| --- | --- | --- | --- |
| 5 phút 30 s (trước: 5 phút) | `ClaudeToolTimeout` = `BusyTimeout` + `FinishTimeout` + `ClaudeTimeoutMargin`, ghi vào file cấu hình MCP | Thời gian Claude Code chờ một lệnh | Phải lớn hơn tổng thời gian add-in có thể giữ một lệnh, để Claude luôn nhận câu báo rõ ràng của add-in |
| 30 giây | `ClaudeTimeoutMargin` | Không thấy trực tiếp | Biên cho đường mạng nội bộ và ghi kết quả |
| 1 000 000 mm (1 km) | `MaxGridOverhangMm` | Độ dư trục lớn hơn bị từ chối | Chặn số vô lý; số cũ giữ nguyên, chỉ chuyển chỗ |
| 100 000 | `MaxGridFirstNumber` | Số trục đầu tiên lớn hơn bị từ chối | Như trên |
| 4 chữ | `MaxGridLetterLength` | Tên trục chữ dài hơn bị từ chối | Như trên |
| 360° | `MaxRotationDeg` | Góc xoay cột / family ngoài −360…360 bị từ chối | Như trên |
| 200 ký tự | `MaxNameLength` | Tên tầng / trục / loại dài hơn bị từ chối | Như trên |
| 4 000 ký tự | `MaxTextValueLength` | Giá trị chữ (vd Comments) dài hơn bị từ chối | Như trên |
| 100 ký tự | `MaxFilterLength` | Bộ lọc tên ở `list_types` dài hơn bị từ chối | Như trên |

Số kỹ thuật (khách không thấy, không cần duyệt): `McpLimits.CloseLinger` 500 ms (đọc bỏ phần yêu cầu chưa đọc trước khi
đóng kết nối, lỗi 16); trong test: hạn 10 s cho test Shutdown, hạn nhận 1 s và 2 kết nối cho test kết nối im lặng.

## Quyết định tự chọn

1. **Hộp xoá đếm phần tử phụ thuộc bằng `GetDependentElements`, bỏ phần nội bộ** (sketch, mặt phẳng sketch, nét sketch,
   phần tử không có nhóm). Đếm thừa còn hơn giấu; chủ dự án ghi lại con số ở checklist bước 5, 11 để lọc tiếp nếu cần.
2. **`set_parameter` từ chối hẳn id của loại**, không thêm cờ "cho sửa loại": rẻ, an toàn; muốn sửa loại thì thêm lệnh
   riêng có hỏi xác nhận ở giai đoạn sau.
3. **Tạo tầng xong đặt lại `Level.Elevation`** đúng số Claude xin, để số Claude đọc ở `list_levels` và số Claude ghi
   khớp nhau dù gốc cao độ của loại tầng là gì.
4. **Không sửa lỗi 10–15** ở bước này (thấp, cần Revit thật hoặc cần đường báo lỗi lên khung chat của giai đoạn 4).
5. **Không đổi số khách gặp** ngoài `ClaudeToolTimeout` (sửa lỗi); bảy số chuyển chỗ giữ nguyên giá trị.

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (máy build Linux, không có Revit): mọi lời gọi Revit API chỉ mới biên dịch bốn đời và
  đối chiếu tài liệu. Đặc biệt các sửa ở lỗi 2 (đếm phần tử phụ thuộc thật), lỗi 3 (cao độ khi dời gốc dự án) chỉ kiểm
  được trên Revit: checklist `docs/checklist-gd3.md` bước 5, 10, 11, 12, 13.
- **Chưa chạy với Claude Code thật** (quy tắc cấm `claude -p`): mới đối chiếu cờ bằng `claude --help` 2.1.340.
- Test chạy net10.0 trên Linux; net48 và net8.0 chạy trên CI Windows.
- Hai Revit cùng lúc, tài liệu workshared, hộp thoại theo giao diện tối: chỉ kiểm được bằng tay.

## Ghi chú cho giai đoạn 4

Giai đoạn 4 và 5 chạy song song từ commit cuối của nhánh này. Để ít sửa chung file:

- **Chỗ cắm của giai đoạn 4:** cổng an toàn. Viết cổng mới trong **file mới** (vd
  `src/AIchatREVIT.Tools.Core/SafetyPolicy.cs`: ngưỡng 50 phần tử, nhật ký lệnh) bọc `ConfirmDestructiveGate`, và thay
  cổng ở **một dòng** trong `src/AIchatREVIT.Addin/McpHost.cs`. `ToolContext.Write` đã gọi cổng cho mọi lệnh ghi (test
  tĩnh bắt lệnh nào lách). Số mới thêm vào **cuối** `ToolLimits.cs` trong một khối riêng có chú thích "giai đoạn 4".
- `WriteIntent.ElementCount` của `delete_elements` nay gồm cả phần tử Revit xoá kèm: ngưỡng 50 nên dựa vào số này. Của
  `set_parameter` vẫn là số thay đổi, không phải số phần tử khác nhau.
- Từ chối phần tử workshared do người khác giữ: cổng chỉ nhận `WriteIntent` (không có id). Thêm `ElementIds` vào
  `WriteIntent` (`Safety.cs`) hoặc kiểm trong `RevitBackend.DocumentProblem` / `RevitWriter`; giai đoạn 5 không đụng các
  file này.
- Lỗi 10 (vòng nhận kết nối chết im lặng): khi làm thông báo "Revit đang bận" / trạng thái cho khách, nên thêm cách báo
  "kết nối với Claude đã dừng" (`McpHttpServer.IsRunning` hiện vẫn `true`).
- Huỷ giữa chừng sau khi Revit đã bắt đầu nay trả `ToolErrors.CancelledWhileRunning`; nhật ký lệnh nên ghi trường hợp
  này là "chưa rõ kết quả".
- `StaticRulesTests.RevitTransactions_RunOnlyFromBackendRunWrite_…` đếm đúng 9 lời gọi `context.Write`: thêm lệnh ghi
  thì sửa số này.

## Ghi chú cho giai đoạn 5

- **Chỗ cắm của giai đoạn 5:** lệnh đọc skill nên là một `IMcpToolProvider` riêng trong **file / project mới** (không
  cần Revit, chạy thẳng trên luồng nền, không qua `MainThreadDispatcher`), gộp với `ToolService` ở chỗ dựng server trong
  `McpHost.cs` (giai đoạn 4 chỉ sửa dòng tạo cổng ở file này: hai bên sửa hai chỗ khác nhau). Tên tiếng Việt thêm vào
  `ToolNames.DisplayNames` (giai đoạn 4 không đụng `ToolNames.cs`); lời dặn cho Claude ở
  `src/AIchatREVIT.Agent/ClaudeCode/ClaudeWorkspace.cs`.
- Số của skill (độ dài, số skill) để trong file riêng của skill (vd `SkillLimits.cs`), không chen vào `ToolLimits.cs`
  mà giai đoạn 4 đang thêm.
- Lệnh skill không được có tham số nhận đường dẫn file hay mã: `AdversarialToolTests.NoToolAcceptsCodePathsOrClassNames`
  quét mọi lệnh của `ToolService`; provider mới nên có test tương tự.
- Skill không nới được giới hạn: mọi giới hạn ở `ToolLimits` và cổng an toàn nằm trong mã.
- File dễ chạm cả hai bên: `README.md`, `docs/tong-quan.md`, mục "Build và test" của `CLAUDE.md`, `docs/checklist-*`.
  Mỗi bên viết đoạn của mình ở cuối mục, không sửa đoạn của giai đoạn 3.

## CI

Đọc bằng `gh api` (chỉ đọc). Ba lượt, đúng giới hạn 3 lượt sửa theo CI:

| Lượt | Commit | Lần chạy | Kết quả |
| --- | --- | --- | --- |
| 1 | `e596562` | `48234924471` | Đỏ: `TooManyConnections_Get503` (test có sẵn, net48 và net8.0) mất câu trả lời 503 trên Windows (lỗi 16); test mới đo thời gian so mã và test kết nối im lặng chập chờn (lỗi 8) |
| 2 | `d816cd7` | `48236143987` | Đỏ: cách đóng êm chưa chạy (`GetStream()` sau `Shutdown` ném lỗi), vẫn mất 503 / 401 |
| 3 | `496cfd3` | `48237172548` | **Xanh**: build bốn đời Revit, test net48 620/620, net8.0 620/620, net10.0 620/620, thử mở cổng 127.0.0.1 bằng tài khoản thường đạt, lưu artifact `AIchatREVIT-addin-496cfd3…` |

Trên máy build (Linux) sau lần sửa cuối: build bốn đời 0 cảnh báo, test net10.0 620/620 ba lần liền,
`AllTestFrameworks=true` biên dịch đủ ba nền. Không sửa file `.ps1` nào.

## Thời gian

Khoảng 5 giờ 30 phút thực tế (09/12/2026), có một lần nén ngữ cảnh. Tốn nhất: chạy 32 đột biến (mỗi lần build + cả bộ
test, gần một giờ máy, một lần treo 23 phút vì lỗi 8), đối chiếu Revit API bốn đời, viết hai bộ test thử phá, ba lượt CI
cho lỗi 16. Không xem được số token chính xác.
