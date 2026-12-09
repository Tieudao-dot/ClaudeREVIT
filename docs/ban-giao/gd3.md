# Bàn giao giai đoạn 3: MCP server nhúng và 13 lệnh

Nhánh `rvt/gd3-mcp`, tách từ `0d62f14` (= tip `rvt/gd2-test` `bb6e002` + bảng tiến độ). Agent con của luồng điều phối
chuỗi trên cloud, 09/12/2026. Chưa chạy trên Revit thật, chưa chạy với Claude Code thật (máy build là Linux, không có
Revit; quy tắc cấm chạy `claude -p`).

## Tiến độ

Cập nhật sau mỗi mốc (agent có thể bị nén ngữ cảnh: đọc mục này trước khi làm tiếp).

- [x] Đọc quy tắc, kế hoạch, bàn giao giai đoạn 0–2; tra đặc tả MCP (2025-11-25 và 2026-07-28) và trang MCP của Claude
  Code (xem "Nguồn tra cứu").
- [x] Mốc 1: MCP server (`src/AIchatREVIT.Mcp`) + test giao thức qua HTTP thật (commit `e3787e6`).
- [x] Mốc 2: bộ chuyển lệnh sang luồng chính (`MainThreadDispatcher`) + test hàng đợi / quá hạn.
- [x] Mốc 3: lõi 13 lệnh (`src/AIchatREVIT.Tools.Core`): schema, kiểm tham số, hình học, kết quả + test.
- [x] Mốc 4: phần gọi Revit API (`src/AIchatREVIT.Tools`): lệnh đọc, rồi từng nhóm lệnh ghi; build bốn đời.
- [x] Mốc 5: nối vào add-in (khởi động / tắt server, file cấu hình, ExternalEvent, hộp xác nhận xoá, tên lệnh tiếng
  Việt ở dòng trạng thái).
  Mốc 2–5 cùng một commit (`6f7c66f`): build bốn đời đạt, test 546/546 trên net10.0.
- [x] Mốc 6: test tĩnh (đơn vị, Transaction, luồng), cố ý làm hỏng mã 16 cách (commit `184bcf9`); tài liệu, checklist
  `docs/checklist-gd3.md`, `build.ps1` chép checklist mới.
- [x] Mốc 7: đẩy `rvt/gd3-mcp` (commit mã cuối `554b7f0`); CI Windows lần chạy `48216333018` xanh: build bốn đời,
  test net48 549/549, net8.0 549/549, net10.0 549/549, thử cổng 127.0.0.1 bằng tài khoản thường đạt. Trên máy build
  (Linux) build sạch bốn đời 0 cảnh báo, test net10.0 549/549, `AllTestFrameworks=true` biên dịch đủ ba nền.

## Đã làm

### Luồng một lệnh, từ Claude tới mô hình

```
Khung chat ──(mỗi tin nhắn)──> claude.exe -p … --mcp-config <file> --strict-mcp-config
                                   │  chỉ cho phép mcp__aichatrevit__*
                                   ▼  HTTP POST 127.0.0.1:<cổng ngẫu nhiên>/mcp, Authorization: Bearer <mã phiên>
McpHttpServer (luồng nền) ── kiểm Host / Origin / Bearer / cỡ thân / JSON ──> McpProtocol (initialize, tools/list, tools/call)
                                   │
                                   ▼
ToolService (luồng nền): tìm lệnh → kiểm tham số theo schema (sai thì trả lỗi, không chạm Revit)
                                   │  ToolSpec.Prepare → việc cần chạy trên luồng chính
                                   ▼
MainThreadDispatcher: xếp hàng → ExternalEvent.Raise() (gọi lại mỗi 1 s) → chờ tối đa 60 s Revit nhận việc
                                   │  quá 60 s: huỷ hẳn việc (không chạy muộn), trả "Revit is busy"
                                   ▼  Revit gọi DispatcherEventHandler.Execute trên luồng chính
RevitBackend (đọc) / ToolContext.Write (lối ghi duy nhất):
     ISafetyGate.Review (xoá → hộp xác nhận TaskDialog, mặc định "Không")
     → RevitTransactions.Run: một Transaction "AIchatREVIT: <tên lệnh>", IFailuresPreprocessor gom cảnh báo,
       lỗi thì rollback → RevitWriter (Level.Create, Grid.Create, Wall.Create, Floor.Create, NewFamilyInstance…)
                                   │
                                   ▼
Kết quả JSON (mm / độ / m² / m³, kích thước thực Revit đã tạo, cảnh báo) → Claude
```

### Các phần

- `src/AIchatREVIT.Mcp` (netstandard2.0, không thư viện ngoài): MCP server HTTP tự viết trên `TcpListener`, chỉ nghe
  `127.0.0.1`, cổng 0 (hệ điều hành chọn cổng trống), mã Bearer 32 byte ngẫu nhiên sinh mới mỗi phiên Revit, so sánh
  không lộ thời gian. Hai thời kỳ giao thức: 2025-03-26 / 2025-06-18 / 2025-11-25 (có bắt tay `initialize`) và
  2026-07-28 (không trạng thái, phiên bản ở header `MCP-Protocol-Version`). Không giữ phiên, trả JSON (không SSE). Kiểm
  `Host`, `Origin` (chặn trang web gọi vào), thân ≤ 1 MiB, header ≤ 16 KiB, tối đa 16 kết nối, đọc yêu cầu quá 15 s thì
  cắt. Claude Code đóng kết nối giữa chừng thì lệnh chưa bắt đầu bị huỷ. `McpClientConfigFile` ghi file cấu hình cho
  Claude Code ở `%LocalAppData%\AIchatREVIT\mcp\mcp-<pid>-<ngẫu nhiên>.json` (tên server `aichatrevit`, `type: http`,
  header Bearer, `timeout` 5 phút, `alwaysLoad: true`), xoá khi Revit đóng; dọn file của tiến trình Revit đã tắt.
- `src/AIchatREVIT.Tools.Core` (netstandard2.0, chỉ tham chiếu Json và Mcp, không Revit): toàn bộ phần quyết định của
  13 lệnh, test được không cần Revit.
  - `Schema.cs`: một bộ khai báo vừa sinh JSON Schema cho Claude vừa kiểm tham số (khoá lạ bị từ chối, lỗi theo đường
    dẫn `segments[2].start.x`, tối đa 10 lỗi, câu kết "Nothing was changed.").
  - `MainThreadDispatcher.cs`: hàng đợi sang luồng chính. Mỗi việc đổi trạng thái đúng một lần (chờ → chạy, hoặc chờ →
    bỏ), nên việc đã báo "bận" không bao giờ chạy muộn. Huỷ trước khi chạy thì không chạy. Revit đóng thì mọi việc đang
    chờ nhận lỗi "Revit is closing".
  - `ToolContext.Write`: lối ghi duy nhất (cổng an toàn rồi `IRevitBackend.RunWrite`). `Safety.cs`: `ISafetyGate`,
    `ConfirmDestructiveGate`, `IUserConfirmation`.
  - `Geometry.cs` (`PlanGeometry`): kiểm đoạn ngắn, điểm trùng, đa giác tự cắt, diện tích, chiều; `GridLabels` đặt tên
    trục (1, 2, 3… / A, B, C…, bỏ I và O, sau Z là AA).
  - `ReadTools.cs`, `DrawTools.cs`, `PlaceTools.cs`, `EditTools.cs`: 13 lệnh (mô tả tiếng Anh cho Claude, schema,
    cách chạy). `ToolService` + `ToolCatalog`: nối vào MCP server.
  - `ToolLimits.cs` (`ToolLimits`, `ToolDefaults`): mọi con số khách gặp, một chỗ. `ToolNames.cs`: tên lệnh, tên
    Transaction, tên tiếng Việt. `ToolErrors.cs`: câu lỗi tiếng Anh cho Claude.
  - `Backend.cs`: giao diện `IRevitBackend` / `IRevitWriter` và các bản ghi trao đổi, theo đơn vị nội bộ của Revit.
- `src/AIchatREVIT.Tools` (build theo đời Revit, chỉ RevitAPI, không RevitAPIUI):
  - `RevitCompat.cs`: chỗ gom khác biệt giữa các đời (ElementId dạng `long`, so loại phần tử theo `Category.Id`).
  - `RevitUnitConverter.cs`: chỗ duy nhất gọi `UnitUtils` (mm, độ, m², m³).
  - `RevitTransactions.cs`: chỗ duy nhất `new Transaction(…)`; `IFailuresPreprocessor` xoá cảnh báo (gửi về Claude, tối
    đa 20 dòng) và rollback khi có lỗi; exception thì rollback.
  - `RevitBackend.cs`: lệnh đọc, kiểm tài liệu (không có tài liệu, family editor, chỉ đọc, đang có Transaction khác),
    đọc / đổi thông số.
  - `RevitWriter.cs`: các lệnh ghi.
- `src/AIchatREVIT.Addin`:
  - `McpHost.cs`: mở dispatcher, `ExternalEvent`, MCP server và file cấu hình lúc Revit khởi động; tắt tất cả và xoá
    file lúc Revit đóng. `DispatcherEventHandler` lấy tài liệu đang mở và phần tử đang chọn ngay trên luồng chính.
  - `RevitConfirmation.cs`: hộp xác nhận xoá kiểu Revit (`TaskDialog`, chữ tiếng Việt, Có / Không, mặc định Không).
  - `App.cs`: server không mở được thì không hiện hộp thoại; khung chat báo mỗi lượt "chưa vẽ được" kèm lý do.
- `src/AIchatREVIT.Agent`: `ClaudeCodeOptions` thêm `McpUnavailableReason`, `ToolDisplayNames`; dòng trạng thái hiện
  "Claude đang dùng lệnh Vẽ tường…" thay cho tên kỹ thuật; `RevitRules` (lời dặn Claude trong thư mục làm việc) viết lại
  theo đúng 13 lệnh: đơn vị mm, đọc trước khi vẽ, gặp "bận" thì không thử lại liên tục, xoá cần người dùng đồng ý, tóm
  tắt việc đã làm cuối mỗi lượt.

## Bảng 13 lệnh

Claude thấy tên `mcp__aichatrevit__<tên>`. Lệnh ghi: một Transaction `AIchatREVIT: <tên>` = một bước Ctrl+Z, nhận danh
sách, lỗi giữa chừng thì không tạo gì.

| Lệnh | Tên ở dòng trạng thái | Loại | Nhận | Trả về | Revit API chính |
| --- | --- | --- | --- | --- | --- |
| `get_model_info` | Đọc thông tin mô hình | đọc | (không) | tên tài liệu, đời Revit, view đang mở, tầng + cao độ mm, đếm tường / sàn / cột / cửa / trục, workshared | `FilteredElementCollector` |
| `list_levels` | Xem danh sách tầng | đọc | (không) | id, tên, cao độ mm, chiều cao tới tầng trên | `Level.Elevation` |
| `list_types` | Xem danh sách loại | đọc | `kind` (wall, floor, column, door, window, family), `name_contains`, `limit` ≤ 1000 | id, "Family: Type", bề dày mm (tường, sàn), cách đặt (family) | `WallType`, `FloorType`, `FamilySymbol` |
| `get_selection` | Đọc các phần tử đang chọn | đọc | `limit` | id, loại, tên, tầng | `Selection.GetElementIds` |
| `create_level` | Tạo tầng | ghi | ≤ 50 tầng: `name`, `elevation_mm`; `create_plan_views` | tầng đã tạo, cao độ thực, tên mặt bằng | `Level.Create`, `ViewPlan.Create` |
| `create_grids` | Vẽ lưới trục | ghi | `lines` (≤ 100 đoạn) hoặc `rectangular` (`x_spacings_mm`, `y_spacings_mm`, `origin`, `overhang_mm`, `first_number`, `first_letter`) | tên + chiều dài thực mm từng trục | `Grid.Create` |
| `create_walls` | Vẽ tường | ghi | `level`, `wall_type`, `segments` (≤ 200) hoặc `polyline` (+ `closed`), `height_mm` hoặc `top_level`, `base_offset_mm`, `structural` | id, chiều dài, cao thực mm | `Wall.Create`, `WALL_HEIGHT_TYPE` |
| `create_floor` | Vẽ sàn | ghi | `level`, `floor_type`, `boundary` ≤ 200 điểm, `offset_mm` | id, diện tích m² do Revit tính | `Floor.Create`, `HOST_AREA_COMPUTED` |
| `place_columns` | Đặt cột | ghi | `level`, `column_type`, `points` ≤ 500, `height_mm` hoặc `top_level`, `rotation_deg` | id, vị trí, cao thực | `NewFamilyInstance(…, level, structural)`, `RotateElement` |
| `place_door_window` | Đặt cửa | ghi | `openings` ≤ 200: `wall_id`, `kind`, `type`, `offset_mm` từ đầu tường, `sill_height_mm` | id, vị trí, cao bậu thực | `NewFamilyInstance(point, symbol, wall, level, …)` |
| `place_family_instance` | Đặt family | ghi | `level`, `family_type` (family đặt theo tầng), `instances` ≤ 500 (`x_mm`, `y_mm`, góc, offset) | id, vị trí thực | `NewFamilyInstance(point, symbol, level, …)` |
| `set_parameter` | Sửa thông số | ghi | `changes` ≤ 200: `element_id`, `parameter`, `value` (mm / độ / m² / m³, số, chữ, có/không) | giá trị cũ và mới như Revit hiện | `Parameter.Set`, `SetValueString` |
| `delete_elements` | Xoá phần tử | ghi, phá | `element_ids` ≤ 500 | số phần tử Revit đã xoá (kể cả phần tử phụ thuộc) | `TaskDialog` rồi `Document.Delete` |

Cả 13 lệnh đã đủ theo kế hoạch (mục giai đoạn 3 của `docs/ke-hoach-trien-khai.md`). Giới hạn: `place_family_instance`
chỉ nhận family đặt theo tầng (không nhận family cần mặt chủ hay mặt phẳng làm việc); `set_parameter` chỉ sửa thông số
của phần tử (instance), không sửa thông số của loại (type).

## Đã kiểm thế nào

- Build bốn đời (`-p:RevitVersion=2024 | 2025 | 2026 | 2027`, Release, Linux, `EnableWindowsTargeting`): 0 cảnh báo,
  0 lỗi. Mọi thành viên Revit API dùng tới đã đối chiếu trong `RevitAPI.xml` của gói Nice3point bốn đời (2024.0.0,
  2025.0.2, 2026.0.4, 2027.0.0).
- `dotnet test tests/AIchatREVIT.Tests -c Release` trên net10.0: 549/549, chạy ba lần liền đều đạt.
  `-p:AllTestFrameworks=true` biên dịch đủ net48, net8.0, net10.0.
- Test mới (thư mục `tests/AIchatREVIT.Tests/Tools/` và `tests/AIchatREVIT.Tests/Mcp/`):
  - Giao thức MCP qua HTTP thật trên 127.0.0.1 (53 test): bắt tay hai thời kỳ, Bearer sai / thiếu, Host / Origin lạ,
    thân quá lớn, JSON hỏng, phương thức lạ, Claude Code đóng kết nối giữa chừng.
  - Dispatcher với đồng hồ giả: chạy đúng luồng, quá 60 s thì "bận" và không chạy muộn, quá 4 phút thì "chưa rõ kết
    quả", huỷ trước khi chạy, Revit đóng, gọi lại Raise.
  - Schema: mẫu hợp lệ của cả 13 lệnh, và cách đột biến chung (bỏ trường bắt buộc, sai kiểu, thêm khoá lạ, số vô lý)
    cho từng lệnh, đều bị từ chối trước khi chạm Revit.
  - Hành vi từng lệnh trên một Revit giả trong bộ nhớ (`FakeRevit.cs`: đơn vị nội bộ khác mm, rollback bằng ảnh chụp,
    kiểm đúng luồng): đổi đơn vị, mặc định chiều cao, tên trục, chiều đa giác, xoá bị từ chối thì mô hình không đổi, lỗi
    giữa chừng thì không còn gì.
  - Cả chuỗi qua HTTP: Claude gọi `tools/call` → dispatcher → Revit giả → kết quả.
  - Test tĩnh (`StaticRulesTests.cs`) quét mã nguồn: không có hệ số đơn vị viết tay (304.8, 0.3048, 25.4…); `UnitUtils`
    chỉ ở `RevitUnitConverter`; `new Transaction` chỉ ở `RevitTransactions`; chuỗi "AIchatREVIT: " chỉ ở `ToolNames`;
    `RunWrite` chỉ gọi từ `ToolContext.Write`; đúng 9 lệnh gọi `context.Write(`; không tạo luồng, không chặn chờ
    (`.GetAwaiter().GetResult()`) trong lõi; lõi không tham chiếu Autodesk; `ExternalEvent` và `Drain` chỉ ở `McpHost`;
    add-in truyền file cấu hình MCP cho Claude Code.
- Cố ý làm hỏng mã 16 cách, test bắt được cả 16: hàng đợi chạy việc đã báo bận; bỏ đổi đơn vị chiều cao tường; bỏ cổng
  an toàn; nhận khoá lạ; sai tiền tố Transaction; nhận Bearer sai; bỏ kiểm Origin; nhận chữ O làm tên trục; hệ số
  304.8 viết tay; bỏ kiểm tài liệu; không đảo chiều đa giác; không báo bận; quên tầng trên của tường; xoá không đánh dấu
  là lệnh phá; cổng an toàn bỏ qua câu trả lời "Không"; lệnh đọc mở Transaction.
- `build.ps1` và `run-as-standard-user.ps1` qua bộ phân tích cú pháp PowerShell (pwsh trên Linux).
- CI Windows (GitHub Actions, lần chạy `48216333018` trên `554b7f0`): xanh; `build.ps1` build bốn đời, test net48
  549/549, net8.0 549/549, net10.0 549/549; bước thử mở cổng 127.0.0.1 bằng tài khoản thường đạt; artifact
  `AIchatREVIT-addin-554b7f0` có bản add-in bốn đời.

## Con số chờ chủ dự án duyệt

Mọi số dưới đây là số đề xuất, ghi ở một chỗ: `src/AIchatREVIT.Tools.Core/ToolLimits.cs` (trừ dòng ghi chỗ khác).

| Số | Dùng ở đâu | Khách thấy gì | Vì sao đề xuất |
| --- | --- | --- | --- |
| 60 giây | `ToolLimits.BusyTimeout` | Revit bận (đang mở hộp thoại, đang trong lệnh khác) quá 60 s thì Claude báo "Revit đang bận", lệnh không chạy | Số trong kế hoạch |
| 4 phút | `ToolLimits.FinishTimeout` | Lệnh đã chạy (kể cả lúc hộp xác nhận xoá đang mở) quá 4 phút thì Claude báo chưa rõ kết quả và đọc lại mô hình | Đủ để đọc hộp xác nhận; nhỏ hơn 5 phút của Claude Code |
| 5 phút | `ToolLimits.ClaudeToolTimeout` (file cấu hình MCP) | Thời gian Claude Code chờ một lệnh | Mặc định của Claude Code (60 s) không đủ khi người dùng đang đọc hộp xác nhận |
| 3000 mm | `ToolDefaults.WallHeightMm` | Tường / cột không nói chiều cao, không có tầng trên thì cao 3 m (có tầng trên thì lên tới tầng trên) | Chiều cao tầng nhà ở thường gặp |
| 1500 mm | `ToolDefaults.GridOverhangMm` | Lưới trục chữ nhật: mỗi trục dư ra 1,5 m ngoài trục biên | Đủ chỗ cho đầu trục |
| I, O | `ToolDefaults.SkippedGridLetters` | Tên trục chữ bỏ I và O | Dễ nhầm với 1 và 0 (thói quen bản vẽ) |
| 1, A | `ToolDefaults.FirstGridNumber`, `FirstGridLetter` | Trục số bắt đầu 1, trục chữ bắt đầu A | Thói quen bản vẽ |
| có | `ToolDefaults.CreatePlanViews` | Tầng mới có sẵn mặt bằng | Giống vẽ tầng tay trong Revit |
| 50 / 100 / 200 / 200 / 500 / 200 / 500 / 200 / 500 | `MaxLevels`, `MaxGridLines`, `MaxWalls`, `MaxFloorPoints`, `MaxColumns`, `MaxOpenings`, `MaxInstances`, `MaxParameterChanges`, `MaxDeleteIds` | Một lần gọi tạo / sửa / xoá quá số này thì Claude phải chia nhỏ | Chặn yêu cầu vô lý; giai đoạn 4 thêm ngưỡng phải xác nhận riêng |
| 200 / 1000 | `DefaultListItems`, `MaxListItems` | `list_types`, `get_selection` trả tối đa 200 dòng (xin thêm được tới 1000) | Giữ kết quả ngắn |
| 40 000 ký tự | `MaxResultChars` | Kết quả quá dài bị cắt, kèm lời nhắn | Claude Code lưu kết quả > 50 000 ký tự ra file, Claude trong khung chat không đọc file được |
| 10 mm | `MinSegmentMm` | Tường / trục ngắn hơn 10 mm bị từ chối | Revit từ chối đường quá ngắn; báo sớm, rõ hơn |
| 0,01 m² | `MinFloorAreaMm2` | Sàn nhỏ hơn bị từ chối | Chặn đường bao gần như thẳng hàng |
| 1 mm | `PointToleranceMm` | Hai điểm cách dưới 1 mm coi là trùng | Sai số nhập liệu |
| 1 000 km, 1 000 m | `MaxCoordinateMm`, `MaxHeightMm` | Toạ độ / chiều cao lớn hơn bị từ chối | Chặn số vô lý (gõ nhầm đơn vị) |
| 20 dòng | `RevitTransactions.MaxWarnings` (`src/AIchatREVIT.Tools/RevitTransactions.cs`) | Claude nhận tối đa 20 cảnh báo của Revit mỗi lệnh | Giữ kết quả ngắn |

Số kỹ thuật khách không thấy (không cần duyệt): gọi lại `Raise` mỗi 1 s; thân yêu cầu ≤ 1 MiB, header ≤ 16 KiB, 16 kết
nối, đọc yêu cầu ≤ 15 s (`src/AIchatREVIT.Mcp/McpLimits.cs`); mã Bearer 32 byte; tối đa 10 lỗi tham số mỗi lần.

## Quyết định tự chọn

1. **MCP server tự viết** trên `TcpListener`, không dùng `HttpListener` (trên Windows cần đăng ký URL với http.sys;
   giai đoạn 0 đã thử cổng bằng `TcpListener`) và không dùng SDK MCP chính thức (thư viện ngoài, kéo theo nhiều assembly
   dễ xung đột trong Revit). Đổi lại được: giao thức gom ở `McpProtocol.cs`.
2. **Hỗ trợ cả hai thời kỳ giao thức** (2025-xx có bắt tay, 2026-07-28 không trạng thái), không giữ phiên, chỉ trả JSON
   (không SSE, không thông báo tiến độ): Claude Code bản nào cũng nói chuyện được, mã ít hơn.
3. **File cấu hình MCP riêng mỗi phiên Revit** ở `%LocalAppData%\AIchatREVIT\mcp\` (mã Bearer nằm trong file trong thư
   mục của người dùng; xoá khi Revit đóng), truyền bằng `--mcp-config` + `--strict-mcp-config`. Không ghi vào cấu hình
   của Claude Code trên máy. `alwaysLoad: true` để 13 lệnh luôn có mặt, không bị Claude Code hoãn nạp.
4. **Một ExternalEvent + hàng đợi** cho mọi lệnh, thay vì mỗi lệnh một ExternalEvent; việc quá hạn bị huỷ hẳn.
5. **Tách `Tools.Core`** (netstandard2.0) khỏi `Tools` (Revit API): kiểm tham số, hình học, đặt tên trục, kết quả JSON
   nằm ở lõi và có test; lớp Revit chỉ gọi API.
6. **Toạ độ tính từ gốc nội bộ (internal origin)** của dự án, không theo Survey Point / Project Base Point (mô tả lệnh ghi
   rõ). Rẻ và không mơ hồ; giai đoạn sau có thể thêm lựa chọn.
7. **Chiều cao mặc định:** không nói chiều cao thì tường / cột lên tới tầng ngay trên (gắn tầng trên, đổi cao tầng thì
   tường đổi theo); không có tầng trên thì 3000 mm. Kết quả ghi rõ đã dùng mặc định nào để Claude báo lại.
8. **Xoá luôn hỏi người dùng**, bất kể số phần tử (giai đoạn 4 thêm ngưỡng cho lệnh sửa nhiều phần tử). Hộp xác nhận
   mặc định "Không"; người dùng từ chối thì Claude nhận lỗi và mô hình không đổi.
9. **Đường bao sàn tự cắt bị từ chối** trước khi gọi Revit; đường bao chiều kim đồng hồ được đảo lại cho ổn định.
10. **`set_parameter` kiểm hết rồi mới ghi**: một thay đổi sai thì không đổi gì. Thông số chiều dài / góc / diện tích /
    thể tích nhận số theo mm / độ / m² / m³ (đổi qua `UnitUtils`); thông số kiểu khác nhận chữ như người dùng gõ trong
    bảng Properties (`SetValueString`).
11. **Đổi tên `ParameterValue` thành `ParameterSetting`** trong lõi để không trùng `Autodesk.Revit.DB.ParameterValue`.
12. **Server không mở được thì không hiện hộp thoại** lúc Revit khởi động; khung chat báo mỗi lượt "chưa vẽ được" kèm lý
    do, Claude vẫn trò chuyện được.
13. **Dòng trạng thái hiện tên lệnh tiếng Việt** (`ToolNames.DisplayNames`).
14. **Kết quả lệnh tiếng Anh** (Claude đọc); chữ cho khách (hộp xác nhận, dòng trạng thái, thông báo) tiếng Việt.

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (máy build Linux, không có Revit) và **chưa chạy với Claude Code thật** (quy tắc cấm
  `claude -p`; đã đối chiếu cờ và định dạng file cấu hình theo `claude --help` bản 2.1.340 và trang MCP của Claude
  Code). Checklist thử tay: `docs/checklist-gd3.md`.
- Chưa thử trên nhóm Revit cũ (2024, .NET Framework 4.8) và mới (2025–2027) ngoài bước biên dịch; test chạy net10.0 trên
  Linux, CI chạy thêm net48 và net8.0 trên Windows.
- Các lời gọi Revit API chỉ mới biên dịch, rủi ro nhất trước:
  1. `Document.Create.NewFamilyInstance(point, symbol, wall, level, StructuralType.NonStructural)` cho cửa: vị trí tính
     từ đường định vị tường, cao bậu đặt bằng `INSTANCE_SILL_HEIGHT_PARAM` sau khi tạo; tường cong có thể lệch.
  2. `ExternalEvent.Raise` + hàng đợi khi Revit đang mở hộp thoại hay đang trong lệnh khác: chưa thấy Revit thật có gọi
     lại đúng lúc rảnh không (đó là cách tính 60 s "bận").
  3. `TaskDialog` mở từ trong `IExternalEventHandler.Execute` (chặn luồng chính tới khi người dùng chọn).
  4. `Wall.Create(…, height, offset, flip, structural)` rồi đặt `WALL_HEIGHT_TYPE` để gắn tầng trên; `Floor.Create` với
     `CurveLoop`.
  5. `FamilySymbol.Activate()` + `Regenerate()` trong cùng Transaction trước khi đặt cột / family.
  6. `ElementTransformUtils.RotateElement` cho cột xoay; `Level.Create` + `ViewPlan.Create` (cần loại view Floor Plan
     có sẵn trong template).
  7. `IFailuresPreprocessor`: xoá cảnh báo, rollback khi có lỗi; chưa thấy hết các loại cảnh báo thật (tường chồng, cửa
     ngoài tường…).
  8. `Parameter.SetValueString` với đơn vị hiển thị của dự án và dấu thập phân theo máy.
- Hai Revit mở cùng lúc: mỗi Revit một cổng, một file cấu hình; mới kiểm trên test, chưa kiểm thật.
- Tài liệu workshared: lệnh ghi chưa kiểm phần tử người khác giữ (để giai đoạn 4); hiện chỉ báo `workshared` trong
  `get_model_info`; Revit tự báo lỗi khi ghi phải phần tử không giữ được, lệnh rollback.

## Nguồn tra cứu

Đọc 09/12/2026.

- Đặc tả MCP: <https://modelcontextprotocol.io/specification/latest>; bản thô các thời kỳ
  <https://raw.githubusercontent.com/modelcontextprotocol/modelcontextprotocol/main/docs/specification/2025-11-25/> và
  `…/2026-07-28/` (kèm `changelog.mdx`); trang transport
  <https://modelcontextprotocol.io/specification/2025-11-25/basic/transports.md> (kiểm Origin, chỉ nghe localhost,
  `MCP-Protocol-Version`).
- Claude Code: <https://code.claude.com/docs/en/mcp.md> (file `--mcp-config`, `type: http`, `headers`, `timeout`,
  `alwaysLoad`, kết quả dài bị lưu ra file), <https://code.claude.com/docs/en/cli-reference>,
  <https://code.claude.com/docs/en/env-vars>. `claude --version` trên máy build: 2.1.340.
- Revit API: `RevitAPI.xml` trong gói `Nice3point.Revit.Api.RevitAPI` 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0 (chữ ký
  `Wall.Create`, `Floor.Create`, `Grid.Create`, `Level.Create`, `ViewPlan.Create`, `NewFamilyInstance`,
  `ExternalEvent.Create`, `IFailuresPreprocessor`, `UnitUtils`, `ForgeTypeId`, `ElementId(long)`).

## Ghi chú cho giai đoạn 4

- **Cắm vào một chỗ:** `ISafetyGate.Review(WriteIntent)` (`src/AIchatREVIT.Tools.Core/Safety.cs`) được gọi cho mọi lệnh
  ghi, ngay trước Transaction, trên luồng chính. `WriteIntent` có `ToolName`, `ElementCount`, `Destructive`, `Summary`,
  `Details` (tiếng Việt). Ngưỡng 50 phần tử phải xác nhận, nhật ký lệnh, từ chối ghi phần tử workshared do người khác
  giữ: thêm vào cổng (bọc `ConfirmDestructiveGate` hoặc thay cổng trong `McpHost`), không sửa từng lệnh. Test tĩnh bắt
  lệnh nào ghi mà không qua `ToolContext.Write`.
- `ElementCount` của `set_parameter` là số thay đổi, không phải số phần tử khác nhau; giai đoạn 4 cân nhắc đếm phần tử.
- "Revit đang bận" đã có (60 s, `ToolLimits.BusyTimeout`); giai đoạn 4 hoàn thiện câu báo cho khách và thử thật.
- Hoàn tác: mỗi lệnh ghi đúng một Transaction `AIchatREVIT: <tên>`; tên lấy từ `ToolNames.TransactionName`.
- Từ chối ghi đã có cho: không có tài liệu, family editor, tài liệu chỉ đọc, đang có Transaction khác
  (`RevitBackend.DocumentProblem`). Workshared mới ở mức Revit tự từ chối rồi rollback.

## Ghi chú cho giai đoạn 5

- Danh sách skill cho Claude: thêm lệnh đọc (vd `list_skills` / `read_skill`) vào `ToolCatalog`
  (`src/AIchatREVIT.Tools.Core/ToolService.cs`). Lệnh đọc skill không cần Revit: nên chạy thẳng trên luồng nền, không
  qua dispatcher (thêm một kiểu `ToolSpec` không dùng `IRevitBackend`, hoặc một `IMcpToolProvider` thứ hai gộp vào
  `McpHttpServer`). Nhớ thêm tên tiếng Việt vào `ToolNames.DisplayNames` và cập nhật `RevitRules` trong
  `src/AIchatREVIT.Agent/ClaudeCode/ClaudeWorkspace.cs`.
- Skill không nới được giới hạn: mọi giới hạn ở `ToolLimits` và cổng an toàn nằm trong mã, skill chỉ là chữ.

## Thời gian

Khoảng 6–7 giờ thực tế (09/12/2026), có một lần nén ngữ cảnh. Tốn nhất: viết lõi 13 lệnh và Revit giả cho test, đối
chiếu chữ ký Revit API bốn đời, MCP server và test giao thức. Không xem được số token chính xác.
