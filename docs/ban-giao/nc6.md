# Bàn giao: đợt nâng cấp N6, Claude xem ảnh view và đọc đường nét CAD

Nhánh `rvt/nc6-anh-cad`, tách từ `7a0b5e5` (cuối khép K1 `rvt/nc-khep-1`; gộp `origin/rvt/quy-tac-lam-viec` lúc bắt đầu:
không có gì mới). Agent làm bước này là agent mới. Máy làm việc: Linux trên cloud, .NET SDK theo `global.json`; không có
Windows, không có Revit, không chạy Claude Code thật (máy build cấm `claude -p`).

Việc: làm đủ mục N6 của `docs/nang-cap/ke-hoach.md` theo `docs/nang-cap/cho-cam.md`: hai lệnh `get_view_image` (hỏi đồng
ý trước khi gửi ảnh) và `read_cad_lines`; kết quả MCP có ảnh; nhật ký không ghi dữ liệu ảnh; test; checklist
`docs/checklist-nc6.md`.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Nhận việc, đọc kế hoạch, chỗ cắm, brief lượt 2; chạy lại test gốc | `7a0b5e5` | 1422/1422 (net10.0) |
| Mã N6, test, checklist, bàn giao | `6db2f91` (**commit mã cuối**) | 1474/1474 (net10.0); bốn đời Revit build 0 cảnh báo, 0 lỗi; `-p:AllTestFrameworks=true` biên dịch đủ ba nền, 0 cảnh báo; CI xanh |
| Ghi kết quả CI (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã |

Bị ngắt giữa chừng thì: `git log` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Đã kiểm thế nào" rồi làm tiếp từ mốc
chưa có dấu xong.

### CI

- Lần 1, run `48398967074` trên `6db2f91`: **xanh** (job "Build và test (Windows)"). Đọc log: 7 lần build đều 0 cảnh báo,
  0 lỗi; test net48, net8.0, net10.0 đều 1474/1474; thử cài, cài đè, gỡ, cài lại: `RESULT: all checks passed.`. Không cần
  lượt sửa nào theo CI.

## Đã làm

### Lệnh (`src/AIchatREVIT.Tools.Core/`)

- `Groups/ViewImageTools.cs`: lệnh `get_view_image` (đọc, tên tiếng Việt "Xem ảnh chụp view"). Tham số: `view` (tên như
  `list_views`; không có thì là view đang mở), `kind` (lọc loại khi trùng tên, vd mặt bằng sàn và mặt bằng trần cùng tên
  "Level 1"; giá trị giống `kind` của `list_views`), `view_id` (id từ `list_views`), `max_size_px` (256…1 568, mặc định
  1 024). Chọn view bằng `GetNc3Views()` của N3, **không đổi hợp đồng `list_views`**. Thứ tự: tìm view → xét luật ảnh
  (công tắc, số ảnh trong lượt, lời cho phép, rồi mới hỏi) → chụp vào thư mục con mới `%LocalAppData%\AIchatREVIT\tmp\view-<guid>\`
  → đọc PNG vào bộ nhớ, kiểm chữ ký PNG và cỡ (≤ `ViewImageMaxBytes`) → **xoá thư mục con trong `finally`** (kể cả khi
  lỗi) → trả JSON (view, view_id, kind, scale, image {format, width, height, kb}, pictures_left_this_turn, note) kèm ảnh.
  Thư mục con `view-*` sót lại (Revit sập giữa chừng) bị xoá ở lần chụp sau; file khác trong `tmp\` không bị đụng.
- `IImageConsent.cs`: giao diện hộp hỏi `IImageConsent`, câu trả lời `ImageConsentAnswer` (No là giá trị mặc định),
  chữ hộp hỏi `ImageConsentTexts` (một chỗ để đổi), và `ViewImagePolicy`: luật ảnh của một phiên Revit.
  - Công tắc tắt hẳn: file `%LocalAppData%\AIchatREVIT\settings\view-images.json` = `{"allow_view_images":false}`; đọc lại
    mỗi lần (sửa tay có hiệu lực ngay); file hỏng coi như chưa tắt (vẫn phải hỏi, nên vẫn an toàn). Bật lại = xoá file.
  - "Cho xem tới khi đóng Revit": chỉ nhớ trong bộ nhớ của phiên.
  - "Không" không được nhớ: lần sau Claude xin lại thì hỏi lại (lời từ chối gửi Claude dặn không xin lại trong lượt này).
  - Số ảnh mỗi lượt chat: `MaxImagesPerTurn`, chỉ đếm ảnh đã gửi thật (chụp lỗi không tính); khung chat báo lượt mới.
  - Hỏi lỗi (ném exception) = Không; không có hộp hỏi (`consent` null, hoặc ToolService dựng không có luật ảnh) = Không.
  - Không có tham số lệnh nào bỏ qua được hộp hỏi (test `Nc6WiringAndLogTests` kiểm tên tham số).
- `Groups/CadTools.cs`: lệnh `read_cad_lines` (đọc, "Đọc đường nét CAD").
  - Không có `cad` / `cad_id`: liệt kê file CAD (id, tên, link hay nhập, tầng, chỉ trong view nào, cao độ, số lớp, tên lớp;
    tổng số tên lớp tối đa `MaxCadLayersListed`).
  - Có `cad` (tên, không phân biệt hoa thường, bỏ đuôi được: "plan" cho "plan.dwg") hoặc `cad_id` (khi một file đặt hai
    lần): nét của file theo toạ độ dự án, mm, làm tròn 0,1 mm, áp phép đặt (dời, xoay, phóng; bán kính đường tròn nhân hệ
    số phóng), gom theo lớp: `lines` [x1,y1,x2,y2], `arcs` [đầu, giữa, cuối], `circles` [cx,cy,r]; polyline và đường cong
    khác (spline, ellipse) thành đoạn thẳng, báo số đoạn xấp xỉ; đoạn ngắn dưới 0,05 mm bỏ.
  - `layers` lọc lớp (lớp không có trong file thì lỗi kèm danh sách lớp), `level` quy cao độ về tầng đó, `limit` (≤ 500) /
    `offset` chia trang; trang đầu có `layer_counts` (số đoạn từng lớp) để Claude chọn lớp; kết quả luôn dưới
    `MaxResultChars` (dừng sớm và báo `offset=` trang sau).
  - Đọc tối đa `MaxCadCurvesRead` nét mỗi file; quá thì báo file đã bị cắt.
- `Backend.Nc6.cs`: `partial interface IRevitBackend` thêm `ExportNc6ViewImage`, `GetNc6CadImports`, `ReadNc6CadGeometry`
  và các kiểu dữ liệu `Nc6Point`, `Nc6Transform`, `Nc6CadImport`, `Nc6CadCurve`, `Nc6CadPart`, `Nc6CadGeometry`.
- `ToolLimits.Nc6.cs`: các con số (bảng dưới).
- `ToolGroups.cs`: hai dòng dưới `// nc6`.
- `ToolService.cs` (phần trả kết quả): tham số tuỳ chọn thứ năm `ViewImagePolicy? images = null`; mỗi lần chạy lệnh gắn
  luật ảnh vào `ToolContext` qua `ToolCallExtras` (`ConditionalWeakTable`, vì không sửa được `ToolContext.cs`); lệnh đọc
  gắn được tối đa một ảnh, ToolService lấy ra và trả `McpToolResult.Success(text, image)`; lệnh ghi không bao giờ trả ảnh.
  Nhật ký ghi `ToolImage.LogText` ("ảnh PNG W×H, N KB") thay vì kết quả.
- `CommandLog.cs`: `CommandLogFile.WithoutImageData` bỏ mọi chuỗi base64 của ảnh (PNG, JPEG, GIF, WebP, có hay không có
  `data:image/…;base64,`) khỏi tham số và chi tiết trước khi ghi file, thay bằng "[dữ liệu ảnh đã bỏ, N ký tự]". Lưới an
  toàn cuối; kết quả có ảnh vốn không vào nhật ký.

### MCP (`src/AIchatREVIT.Mcp/McpTools.cs`)

- `McpToolResult` thêm `Image` và `Success(text, McpToolImage)`; `ToJson` trả khối chữ trước, khối
  `{"type":"image","data":<base64>,"mimeType":"image/png"}` sau. Kết quả lỗi không bao giờ kèm ảnh. `McpToolImage` giữ bản
  sao byte, đổi base64 lúc gửi.

### Phần Revit thật (`src/AIchatREVIT.Tools/RevitBackend.Nc6.cs`)

- Chụp: `ImageExportOptions` với `ExportRange.SetOfViews` + `SetViewsAndSheets` (đúng một view), `ZoomType = FitToPage`,
  `PixelSize` = cạnh dài, `FitDirection` theo `View.Outline` (cao hơn rộng thì Vertical), PNG cho cả view thường và view
  có bóng, `FilePath` trong thư mục con mới; `Document.ExportImage` gọi ngoài Transaction (lệnh đọc). Lỗi
  `Autodesk.Revit.Exceptions.ApplicationException` (chế độ không cho xuất, mất thiết bị DirectX…) thành lỗi rõ cho Claude.
  View mẫu (template) hay id không phải view: lỗi rõ.
- CAD: `ImportInstance` (link và nhập), tên lấy từ tên kiểu (thường là tên file), tầng từ `LevelId`, chỉ-trong-view từ
  `ViewSpecific` / `OwnerViewId`, lớp từ `Category.SubCategories`, cao độ từ `GetTransform().Origin.Z`. Hình: `Options`
  (có `View` khi CAD chỉ nằm trong một view), `GeometryInstance` ngoài cùng → `GetSymbolGeometry()` + `Transform` của
  instance (để trả về phép đặt riêng), lồng nhau thì `GetInstanceGeometry()` (sâu tối đa 16); `Line`, `Arc` (cung: ba
  điểm; cung kín: đường tròn), `PolyLine`, đường cong khác `Tessellate()` (đánh dấu xấp xỉ); lớp từ
  `GraphicsStyle.GraphicsStyleCategory.Name`.
- Mọi API trên có trong RevitAPI.xml / RevitAPIUI.xml của 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0 (đã tra), nên không cần
  `RevitCompat.Nc6.cs`.

### Add-in (`src/AIchatREVIT.Addin/`)

- `RevitImageConsent.cs` (mới): hộp `TaskDialog` của Revit, tiêu đề như hộp xác nhận xoá; ba nút lệnh "Cho xem lần này",
  "Cho xem tới khi đóng Revit", "Không" (`DefaultButton = CommandLink3` = Không); ô tích "Tắt hẳn…" (tích thì là tắt hẳn,
  bấm nút nào cũng vậy); đóng hộp hay lỗi = Không. `Session`: một `ViewImagePolicy` cho cả phiên Revit, thư mục dữ liệu
  `SafetyServices.DataDirectory`. `CountImageTurns` bọc bên trả lời của khung chat để mỗi lượt mới đếm lại số ảnh.
- `McpHost.cs` (một dòng): `new ToolService(dispatcher, SafetyServices.Gate, log: SafetyServices.Log, images: RevitImageConsent.Session)`.
- `SafetyServices.cs` (một dòng, ngoài danh sách file của đợt, xem "Sửa ngoài file của đợt").

### Test (`tests/AIchatREVIT.Tests/`)

- `Tools/FakeRevit.Nc6.cs`: Revit giả chụp ảnh (ghi PNG thật: chữ ký, IHDR có CRC, IEND; tên file kiểu Revit), giả lỗi
  chụp sau khi đã ghi file, giả file không phải PNG, file quá lớn, không ghi file; file CAD giả với phép đặt, nét theo mm.
- `Tools/SchemaSamples.Nc6.cs`: mẫu tham số cho test chung (cả hai khoá loại trừ nhau, để test "tài liệu có vấn đề" thấy
  lệnh bị chặn ở bước kiểm tham số).
- `Tools/Nc6/Nc6ViewImageTests.cs` (20 test): danh mục, chọn view (tên, id, loại, view đang mở, trùng tên, không có),
  hỏi trên luồng chính, "lần này" hỏi mỗi lần, "tới khi đóng Revit" hỏi một lần, Không / đóng hộp / lỗi hộp / không hỏi
  được = không chụp, không gửi; tắt hẳn ghi file, phiên sau vẫn tắt, xoá file thì hỏi lại; file công tắc sửa tay, file
  hỏng; 5 ảnh mỗi lượt, lượt mới đếm lại, chụp lỗi không tính; thư mục tạm bị xoá khi thành công, khi Revit lỗi, khi
  không phải PNG, quá lớn, không có file; thư mục sót bị dọn; nhật ký (bộ nhớ và file thật) chỉ có "ảnh PNG W×H, N KB";
  không Transaction, không cổng an toàn; đọc cỡ PNG; chữ hộp hỏi.
- `Tools/Nc6/Nc6CadTests.cs` (13 test): danh mục, không có CAD, liệt kê (sắp tên, tầng, chỉ trong view, cao độ theo tầng),
  phép đặt dời + xoay 90° + phóng 2 lần, polyline / đoạn quá ngắn / xấp xỉ, lọc lớp (hoa thường, lớp lạ, lớp rỗng,
  `layers` thiếu `cad`), chia trang, 3 000 nét vẫn dưới `MaxResultChars`, trần tên lớp khi liệt kê, file đặt hai lần,
  file bị cắt, file rỗng, không có tài liệu.
- `Tools/Nc6/Nc6WiringAndLogTests.cs` (12 test): chỗ nối trong add-in (đọc mã: McpHost, SafetyServices, hộp mặc định
  Không, lỗi = Không, ô tích = tắt hẳn), lệnh ảnh không có tham số kiểu confirm / allow / skip, xoá thư mục trong
  `finally`; `WithoutImageData` bỏ base64 PNG / JPEG / GIF / data URI / base64 có `\/`, giữ chữ thường.
- `Mcp/McpImageResultTests.cs` (4 test): dạng JSON khối chữ + khối ảnh, lỗi chỉ có chữ, ảnh giữ bản sao byte, qua HTTP thật
  (kiểu cũ và kiểu 2026-07-28), `tools/list` có hai lệnh N6 và phần N6 dưới 4 000 ký tự.
- `NghiemThu/Nc6Tests.cs` (3 kịch bản qua khung chat → Claude giả → MCP HTTP thật): xem ảnh mặt bằng (hỏi, ảnh 1024×768,
  nhật ký trên đĩa không có base64), 6 ảnh trong một lượt (5 được, ảnh 6 bị từ chối, không hỏi thêm), lượt mới đếm lại;
  khách bấm Không thì Claude nhận lỗi rõ và làm tiếp bằng dữ liệu mô hình; "dựng tường theo lớp A-WALL của file CAD tầng
  1" (`read_cad_lines` liệt kê → đọc lớp → `create_walls` trùng đúng nét, một Transaction).

### Độ dài `tools/list`

Đo bằng `ToolSpec.ToDefinition().ToJson()`: `get_view_image` 1 275 ký tự, `read_cad_lines` 1 646 ký tự, phần N6 khoảng
2 923 ký tự. Danh mục lệnh Revit sau N6: 53 226 ký tự; cả `tools/list` qua MCP (thêm `list_skills`, `read_skill`) khoảng
54 840 / 80 000 (51 916 sau lượt 1 + 2 923). `McpImageResultTests` giữ phần N6 dưới 4 000 ký tự.

## Đã kiểm thế nào

```
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024   # rồi 2025, 2026, 2027: 0 cảnh báo, 0 lỗi
dotnet test tests/AIchatREVIT.Tests -c Release                       # 1474/1474 (net10.0)
dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true   # net48, net8.0, net10.0: 0 cảnh báo, 0 lỗi
```

1422 test cũ vẫn xanh (hai test cũ đổi kỳ vọng, có lý do ở "Sửa ngoài file của đợt"); 52 test mới.

## Con số chờ chủ dự án duyệt

Số trong kế hoạch (mục 6 của `docs/nang-cap/ke-hoach.md`), dùng đúng số đề xuất:

| # | Số | Tên trong mã | Khách thấy gì |
| --- | --- | --- | --- |
| 25 | 1 024 px | `ToolLimits.ViewImageDefaultPx` | Ảnh view gửi Claude cạnh dài 1 024 điểm ảnh (hộp hỏi ghi số này) |
| 26 | 1 568 px | `ToolLimits.ViewImageMaxPx` | Claude xin to hơn cũng không quá 1 568 |
| 27 | PNG | (hành vi, `ViewImageTools.PngMimeType`) | Ảnh dạng PNG |
| 28 | 5 | `ToolLimits.MaxImagesPerTurn` | Một lượt chat Claude xem tối đa 5 ảnh |
| 29 | Hỏi một lần mỗi phiên Revit | (hành vi, `ViewImagePolicy`) | "Cho xem tới khi đóng Revit" thì không hỏi lại trong phiên đó |
| 30 | 500 | `ToolLimits.MaxCadSegments` | Đọc CAD tối đa 500 nét mỗi lần (cũng là mặc định), xin thêm bằng `offset` |
| 31 | 200 | `ToolLimits.MaxCadLayersListed` | Liệt kê tối đa 200 tên lớp CAD; lọc tối đa 200 lớp một lần |

Số mới của N6 (đề xuất, để ở `src/AIchatREVIT.Tools.Core/ToolLimits.Nc6.cs`):

| Số | Tên trong mã | Khách thấy gì | Vì sao |
| --- | --- | --- | --- |
| 256 px | `ViewImageMinPx` | Claude không xin được ảnh nhỏ hơn 256 điểm ảnh | Nhỏ hơn thì không đọc được nét |
| 3 750 000 byte (khoảng 3,6 MB) | `ViewImageMaxBytes` | File PNG lớn hơn thì không gửi, Claude được bảo xin ảnh nhỏ hơn | Base64 của nó khoảng 5 MB, dưới giới hạn ảnh của Claude và giới hạn thân trả lời 16 MiB (cần kiểm với Claude Code thật) |
| 100 000 nét | `MaxCadCurvesRead` | File CAD hơn 100 000 nét chỉ đọc 100 000 nét đầu và báo bị cắt | Không giữ Revit quá lâu trên luồng chính; bản vẽ một tầng thường dưới số này |
| 30 ngày | (chỉ trong lời hộp hỏi) | Hộp hỏi nói Claude Code lưu ảnh tới khi tự dọn, mặc định 30 ngày | Theo tài liệu Claude Code (`cleanupPeriodDays`), đọc 09/12/2026 |

## Lời văn chờ duyệt

Hộp hỏi (`src/AIchatREVIT.Tools.Core/IImageConsent.cs`, lớp `ImageConsentTexts`; một chỗ để đổi):

| Chỗ | Lời văn |
| --- | --- |
| Tiêu đề | `SafetyTexts.DialogTitle` (như hộp xác nhận xoá) |
| Dòng chính | Claude muốn xem ảnh chụp view “Level 1”. |
| Nội dung | Ảnh (cạnh dài 1024 điểm ảnh) sẽ được gửi tới Anthropic qua Claude Code, và Claude Code lưu một bản trên máy này tới khi nó tự dọn (mặc định 30 ngày). Ảnh có thể chứa tên dự án, ghi chú hay thông tin riêng trên view. Chọn “Không” thì không có gì được gửi. |
| Nút 1 | Cho xem lần này |
| Nút 2 | Cho xem tới khi đóng Revit |
| Nút 3 (mặc định) | Không |
| Ô tích | Tắt hẳn: từ nay không cho Claude xem ảnh view và không hỏi lại |

Câu gửi Claude khi không được chụp (tiếng Anh, Claude đọc; `ViewImageTools.Refusal`): khách bấm Không; đã tắt hẳn (kèm
đường dẫn file để bật lại); hết 5 ảnh trong lượt; không hỏi được. Câu báo lần chạy đầu về ảnh gửi tới Anthropic do N7 thêm
(N6 không sửa `FirstRunTexts`).

## Quyết định tự chọn

1. **Thêm `kind` và `view_id` cho `get_view_image`.** Template mặc định có mặt bằng sàn và mặt bằng trần cùng tên "Level 1";
   chỉ có `view` thì không chọn được. `kind` dùng đúng giá trị của `list_views`; trùng tên thì lỗi liệt kê "id N (loại)".
   Thêm `cad_id` cho `read_cad_lines` vì cùng một file có thể đặt hai lần (link ở tầng 1, nhập ở tầng 2).
2. **"Không" không được nhớ.** Kế hoạch chỉ có ba nút; nhớ "Không" sẽ cần nút thứ tư. Muốn khỏi bị hỏi thì tích "Tắt hẳn".
   Lời từ chối dặn Claude không xin lại trong lượt.
3. **Công tắc tắt hẳn là file `settings\view-images.json`**, bật lại bằng cách xoá file (câu gửi Claude nói rõ đường dẫn).
   Chưa có nút bật lại trong khung chat (sửa khung chat ngoài phạm vi N6); `ViewImagePolicy.TurnBackOn()` có sẵn cho sau này.
4. **Đếm ảnh theo lượt chat bằng lớp bọc trong add-in** (`RevitImageConsent.CountImageTurns`, gọi ở `SafetyServices.Guard`).
   Không dùng `BeginTurn` của cổng an toàn (test tĩnh chỉ cho `SafetyServices` gọi đúng một lần). Lúc chưa có lượt nào báo
   thì mọi ảnh tính chung một lượt (chặt hơn).
5. **Kết quả nhật ký:** khách bấm Không hay tích Tắt hẳn → `DeclinedByUser`; đã tắt từ trước, hết lượt, không hỏi được →
   `Refused`. Cả hai không đổi mô hình.
6. **Ảnh qua `ConditionalWeakTable` gắn với `ToolContext`** thay vì sửa `ToolContext.cs` (không có trong danh sách file của
   N6). Chỉ lệnh đọc trả được ảnh, tối đa một ảnh mỗi lần gọi.
7. **Mỗi lần chụp một thư mục con mới** (Revit tự thêm tên view vào tên file khi xuất theo danh sách view, nên không đoán
   trước được tên file); đọc file `*.png` đầu tiên trong đó rồi xoá cả thư mục.
8. **Kiểm file trước khi gửi:** đúng chữ ký PNG + khối IHDR (rộng, cao lấy từ đây), không quá `ViewImageMaxBytes`.
9. **CAD trả toạ độ dự án theo gốc nội bộ (internal origin)**, cùng hệ toạ độ với các lệnh vẽ; cao độ báo theo tầng của file
   (hoặc `level` được chọn), không thì theo gốc nội bộ. Đoạn ngắn dưới 0,05 mm bỏ (số kỹ thuật, sau khi làm tròn 0,1 mm).
10. **Trang đầu của `read_cad_lines` có `layer_counts`** để Claude chọn lớp trước khi đọc hết.

## Sửa ngoài file của đợt

- `src/AIchatREVIT.Addin/SafetyServices.cs`, hàm `Guard` (một dòng): bọc kết quả bằng `RevitImageConsent.CountImageTurns(…)`
  để mỗi lượt chat đếm lại số ảnh. Chuỗi `new GuardedChatBackend(backend, () => firstRun.IsComplete, Notices, gate.BeginTurn)`
  và số lần `BeginTurn` giữ nguyên (test tĩnh của bước test tổng thể vẫn xanh). Không có chỗ nào khác báo được lượt mới.
- `tests/AIchatREVIT.Tests/Tools/SafetyBypassTests.cs` (`EveryDeleteInTheRevitLayer_IsAKnownOne_IncludingWriterPartialFiles`):
  thêm ba chỗ xoá mới vào danh sách đã duyệt, kèm chú thích: `Directory.Delete(folder, true)` và `File.Delete(file)` trong
  `ViewImageTools.cs` (xoá ảnh tạm), `File.Delete(SettingsFile)` trong `IImageConsent.cs` (bật lại). Chỉ là file của
  add-in, không chạm mô hình Revit; test riêng ở `Nc6ViewImageTests`.
- `tests/AIchatREVIT.Tests/Gop/SafetyAndSkillsTests.cs` (`Static_SkillCode_HasNoPathToRevitTheGateOrATransaction`): chuỗi
  kỳ vọng của dòng `new ToolService(…)` trong `McpHost.cs` thêm `, images: RevitImageConsent.Session` (dòng N6 được phép
  sửa). Cổng an toàn và nhật ký giữ nguyên.
- `tests/AIchatREVIT.Tests/NghiemThu/NghiemThuRig.cs`: tham số tuỳ chọn `IImageConsent? imageConsent = null`, thuộc tính
  `Images`, ToolService có luật ảnh, lượt chat mới gọi `Images.NewChatTurn()` rồi `Gate.BeginTurn()` (như add-in). Test cũ
  không đổi hành vi.
- Không sửa Claude giả (`tests/AIchatREVIT.FakeClaude`): nó chỉ ghép khối chữ, bỏ qua khối ảnh; khối ảnh qua HTTP kiểm ở
  `McpImageResultTests`.

## Chưa kiểm được

- **Chưa chạy trên Revit thật.** Cần thử (`docs/checklist-nc6.md`):
  - `Document.ExportImage` gọi trong `ExternalEvent`, ngoài Transaction, có chạy không; thời gian chụp; view 3D, mặt cắt,
    sheet, mặt bằng trần; view chưa mở lần nào; máy yếu / mất DirectX báo lỗi rõ;
  - hộp `TaskDialog` đúng kiểu Revit, nút mặc định Không, ô tích tắt hẳn, sáng / tối;
  - Revit có thật sự thêm tên view vào tên file, file có đúng PNG không; `FitDirection` theo `View.Outline` cho ảnh đúng
    cạnh dài không (với sheet, view 3D `Outline` có thể khác khung thật);
  - CAD: tên lấy từ tên kiểu có đúng tên file không; lớp từ `SubCategories` / `GraphicsStyleCategory`; DWG link theo
    "Origin to Internal Origin", "Center to Center", xoay, đơn vị lạ; CAD "Current view only"; file nhiều nét (thời gian).
- **Cần kiểm với Claude Code thật** (máy build cấm `claude -p`):
  - Claude Code có nhận khối ảnh MCP và cho Claude thấy ảnh không (tài liệu "Images in tool results" nói có, đọc 09/12/2026);
  - ảnh 1 568 px có bị thu nhỏ không; tốn bao nhiêu token mỗi ảnh (kế hoạch ước khoảng 1 400 token cho 1 024 px);
  - kết quả có ảnh có vướng `MAX_MCP_OUTPUT_TOKENS` (mặc định 25 000) không; ảnh gần `ViewImageMaxBytes` có qua được không;
  - Claude Code lưu ảnh ở `tool-results` dưới `~/.claude/projects/` và tự xoá sau `cleanupPeriodDays` như lời hộp hỏi;
  - Claude có làm đúng lời từ chối (không xin lại trong lượt, làm tiếp bằng dữ liệu mô hình);
  - dòng trạng thái "Claude đang dùng lệnh Xem ảnh chụp view…".
- Chưa thử nhóm Revit cũ (2024, net48) bằng chạy thật: chỉ build và biên dịch test (CI chạy test net48).

## Ghi chú cho bước gộp G2 và test

- N6 là đợt duy nhất của lượt 2 sửa `Mcp/McpTools.cs`, phần trả kết quả của `ToolService.cs`, `CommandLog.cs`, `McpHost.cs`
  (một dòng). Nếu N4 / N5 cũng đổi dòng `new ToolService(…)` trong `McpHost.cs` hay `SafetyServices.Guard` thì gộp tay, giữ
  `images: RevitImageConsent.Session` và lớp bọc `CountImageTurns`; sửa theo chuỗi kỳ vọng trong `SafetyAndSkillsTests`,
  `Nc6WiringAndLogTests`.
- `SafetyBypassTests` (danh sách chỗ xoá): nếu N4 / N5 cũng thêm chỗ xoá thì gộp cả hai danh sách.
- `NghiemThuRig` có thêm tham số tuỳ chọn ở cuối; đợt khác thêm tham số thì đặt sau hoặc gộp tay.
- Đo lại tổng `tools/list` sau khi gộp N4, N5, N6 (`NcGop1Tests`, `ToolListSnapshotTests` có trần 80 000).
- Câu lần chạy đầu về ảnh gửi tới Anthropic: N7 thêm vào `FirstRunTexts` (tăng `PrivacyVersion`).
- Bước test N6 nên thử: tên view có ký tự lạ (Revit thêm vào tên file), hai Revit cùng chụp (thư mục con riêng theo guid),
  file công tắc bị khoá / chỉ đọc, CAD có khối lồng nhiều tầng, cung bị phản chiếu (mirror) khi đặt.

## Thời gian

Khoảng 3 giờ thực tế, chia hai phiên (bị ngắt một lần vì hết hạn mức, làm tiếp từ đúng chỗ dừng). Tốn nhất: tra API Revit
trong RevitAPI.xml bốn đời, viết test (52 test), build bốn đời và chạy toàn bộ test. Không thấy số token chính xác.
