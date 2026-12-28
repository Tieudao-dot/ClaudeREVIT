# Bàn giao: đợt nâng cấp 2, bước test M4 (tường kính, mái đùn, đường phân phòng)

Nhánh `rvt/m4-test`, tách từ `ba98169` (cuối `rvt/m-gop-b`, GB), đã gộp `origin/rvt/quy-tac-lam-viec` (chỉ đổi `CLAUDE.md`). Agent
làm bước này là agent mới, chưa viết M4. Máy làm việc: Linux trên cloud, .NET SDK 10.0.405 theo `global.json`, Node 22. Không có
Windows, không có Revit, không chạy Claude Code thật. Một agent khác test M5 song song trên `rvt/m5-test`; bước này không sửa
file của M5.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Test thêm, checklist, bàn giao (commit mã cuối) | `2abb5ee` | 2678/2678 (net10.0); bốn đời 0 cảnh báo; Node 139/139; CI xanh (run `48499739031`) |
| Bàn giao kết quả CI (chỉ tài liệu) | commit cuối của nhánh | không đổi mã |

## Đã kiểm gì

- **Rà mã M4 đối chiếu "Điều kiện xong" và quy ước chung** (`CurtainWallTools.cs`, `ExtrusionRoofTools.cs`,
  `RoomSeparationTools.cs`, `Roofs/ProfileGeometry.cs`, `Backend.M4.cs`, `ToolLimits.M4.cs`, `RevitWriter.M4.cs`,
  `RevitBackend.M4.cs`): đơn vị mm qua `IUnitConverter` (không `UnitUtils` trong file M4); mỗi lệnh gọi `context.Write` đúng một
  lần; không Transaction riêng (`RevitTransactions` mở một bước tên `AIchatREVIT: <lệnh>`); lỗi trong lần ghi ném `ToolException`
  nên `RevitTransactions` rollback; không tham số confirm / force / skip; con số khách gặp đều ở `ToolLimits.M4.cs`; mô tả lệnh
  tiếng Anh, chữ khách thấy tiếng Việt; ba lệnh khai `writes: true` nên `PreviewGate` chặn (test chung và `MGopBTests` có mẫu M4).
- **Đối chiếu Revit API với `RevitAPI.xml` của bốn đời** (2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0, gói Nice3point): chữ ký
  `CurtainGrid.AddGridLine(bool, XYZ, bool)`, `CurtainGridLine.AddMullions(Curve, MullionType, bool oneSegmentOnly)`,
  `AllSegmentCurves`, `CurtainGrid.GetMullionIds`, `NewReferencePlane(XYZ, XYZ, XYZ cutVec, View)` (cutVec phải vuông góc đoạn
  nối hai đầu: `BasisZ` đúng; `View` chỉ có tác dụng với Legend / Drafting / Sheet, nên view mặt bằng hay view đang mở đều không
  làm hỏng), `NewExtrusionRoof(CurveArray, ReferencePlane, Level, RoofType, double, double)` (đo theo pháp tuyến mặt phẳng, khớp
  cách mã đổi dấu), `NewRoomBoundaryLines(SketchPlane, CurveArray, View)`, `SketchPlane.Create(Document, ElementId)` (nhận Level),
  `PlanCircuit.IsRoomLocated` / `Area` / `GetPointInside` (ném `InvalidOperationException` khi không lấy được điểm: mã đã bắt),
  `Level.ProjectElevation` (cao độ theo gốc dự án, đúng cho toạ độ hình học). Giống nhau ở cả bốn đời; không cần `RevitCompat.M4`.
  Điểm đã lưu ý (không phải lỗi): `AddMullions` "nếu đoạn đã có đố thì không đổi gì" — mã đếm đố bằng `GetMullionIds` trước / sau
  và chỉ so với số khai, nên không sai; điểm đặt đường lưới tránh trúng đường khác (giữa ô đầu tiên).
- **Thử phá bằng tham số biên** (`Tools/M4/M4HardeningTests.cs`, 66 test mới): số âm / 0 / `1e12` / `1e999` / chuỗi ở chỗ số;
  danh sách rỗng, quá dài (51 tường, 51 điểm biên dạng, 201 đường phân phòng), thiếu phần tử, 3 toạ độ trong một điểm; đoạn
  độ dài 0; `grid` rỗng / dạng mảng; khoảng chia 0, âm, `1e9`, chuỗi; loại đố là loại tường; tầng không có, tên tầng có ký tự
  điều khiển, tên loại mái có ký tự điều khiển; `top_level` bằng tầng gốc hoặc thấp hơn; hai lần gọi nối nhau (số mặt phẳng "AIchatREVIT roof N"
  tăng, Ctrl+Z trả số); đúng 200 đường lưới trên một tường qua, 201 bị từ chối (cả đứng + ngang); `top_level` kèm
  `base_offset_mm` cho đúng chiều cao ô; ba lệnh tường kính cộng dồn trong một lượt thì lệnh thứ tư hỏi; 200 đường phân phòng
  khai 201 phần tử một bước hoàn tác. Mọi ca bị từ chối: không đổi mô hình, không Transaction, không bước hoàn tác.
- **Cấy lỗi** (bảng dưới): 31 lỗi cấy vào mã đợt, mỗi lỗi chạy bộ test lọc M4 + gộp + chung (`M4`, `MGop`, `Nc0Kiem`, `Preview`,
  `Gd4Attack`, `StaticRules`, `SafetyBypass`, `ToolListSnapshot`).

## Cấy lỗi

| Lỗi cấy | Kết quả ban đầu |
| --- | --- |
| Bỏ biên 10 mm của đường lưới cuối (`Positions`) | bắt |
| Số đố của đường ngang thiếu 1 | bắt |
| Trần 200 đường lưới nới thêm 1 | bắt |
| Số khai cho cổng bỏ phần đố | bắt |
| Bỏ từ chối `grid` của loại tự chia lưới | bắt |
| Có loại đố thì khai 1 đố thay vì 0 khi không có đố | bắt |
| Ô cuối tính từ đường lưới đầu | bắt |
| `extrude_from` không xếp lại (from < to) | bắt |
| Mái khai 1 phần tử thay vì 2 | bắt |
| Đường phân phòng khai thiếu mặt phẳng vẽ (+1) | bắt |
| Mặt bằng đang mở không được ưu tiên | **lọt**, đã thêm test |
| Bỏ kiểm biên dạng khép kín | bắt |
| Bỏ kiểm biên dạng gấp ngược | bắt |
| Bỏ kiểm tự cắt | bắt |
| Bỏ kiểm biên dạng đứng | bắt |
| Bỏ kiểm điểm đầu / cuối là cung | bắt |
| Cao độ đỉnh cung tính sai dấu | bắt |
| Bỏ so diện tích phòng trước / sau (liệt kê cả phòng không đổi) | **lọt**, đã thêm test |
| Bỏ khớp vùng kín cũ (báo cả vùng đã có) | **lọt**, đã thêm test |
| Bỏ ghi chú "Not enclosed any more." | lọt, **không thêm được test** (xem "Chưa kiểm được") |
| Bỏ kiểm đoạn ngắn của đường phân phòng | bắt |
| Bỏ gợi ý `create_walls` cho loại tường thường | bắt |
| Bỏ kiểm `height_mm` cùng `top_level` | bắt |
| Bỏ biên dưới của khoảng chia | bắt |
| Bỏ kiểm chiều dài đùn | bắt |
| Bỏ kiểm "Revit tạo thừa đố" ở `RevitWriter.M4.cs` | bắt |
| Bỏ đổi dấu đùn khi pháp tuyến ngược (`RevitWriter.M4.cs`) | bắt |
| Bỏ kiểm hướng đường lưới (`RevitWriter.M4.cs`) | **lọt**, đã thêm test tĩnh |
| Đảo hằng `M4VerticalIsU` chỉ cho đường ngang (hai hướng trùng nhau) | **lọt**, đã thêm test tĩnh |
| Sau ghi phòng sau = phòng trước (`RevitWriter.M4.cs`) | bắt |
| Bỏ kiểm số đường Revit tạo (`lines.Size`) | **lọt**, đã thêm test tĩnh |

Sau khi thêm test, sáu lỗi "lọt" (trừ ghi chú "Not enclosed") đều bị bắt (chạy lại từng lỗi với bộ lọc `M4`).

## Lỗi tìm / sửa (lời thường)

- **Không tìm thấy lỗi hành vi trong mã M4** ở các điều kiện kiểm được trên Revit giả: mọi thử phá bằng tham số đều bị từ chối
  đúng chỗ với lời gợi ý, mô hình không đổi.
- **Lỗ hổng test (sửa bằng test, không đổi mã):** năm chỗ test cũ không bắt được lỗi cấy: ưu tiên mặt bằng đang mở; chỉ liệt
  kê phòng đổi diện tích; không báo lại vùng kín đã có; kiểm hướng đường lưới; hướng đứng / ngang phải ngược nhau; số đường
  Revit tạo phải bằng số đường gửi. Đã thêm test (4 test, trong `M4HardeningTests.cs`).
- **Không sửa `src/`** nên không đổi độ dài `tools/list`: M4 vẫn 3 503 / 3 600 ký tự, cả `tools/list` sau GB 77 776 / 80 000.

## File đã sửa

- Thêm `tests/AIchatREVIT.Tests/Tools/M4/M4HardeningTests.cs` (66 test).
- `docs/checklist-m4.md`: thêm "Bước 6b" (sáu mục chỉ kiểm được trên Revit thật).
- `docs/ban-giao/m4-test.md` (file này).

## Build và test

```
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 -p:EnableWindowsTargeting=true   # rồi 2025, 2026, 2027
dotnet test tests/AIchatREVIT.Tests -c Release                                                      # net10.0
dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true -p:EnableWindowsTargeting=true --no-incremental
dotnet build tests/AIchatREVIT.UiSnapshot -c Release -p:EnableWindowsTargeting=true
node --test "server/apps-script/test/*.test.js"
```

Trên máy cloud, commit mã cuối: bốn đời Revit 0 cảnh báo, 0 lỗi; test net10.0 **2678/2678** (2612 của GB + 66 mới);
`-p:AllTestFrameworks=true` 0 cảnh báo, 0 lỗi; `UiSnapshot` 0 cảnh báo, 0 lỗi; Node **139/139**.

### CI

Run `48499739031` trên commit mã `2abb5ee` (lần đẩy đầu của nhánh), job "Build và test (Windows)" (`148990786018`): **xanh** lượt
đầu, không có lượt sửa theo CI, không chạy lại, không gặp treo net48 hay lỗi đo thời gian đã biết.

- Build: 7 lần `0 Warning(s)`, không lỗi.
- Test: net48, net8.0, net10.0 mỗi nền `Total tests: 2678`, `Passed: 2678`.
- Máy chủ quản lý thiết bị: Node `# pass 139`, `# fail 0`.
- Thử bộ cài: `RESULT: all checks passed.`
- Ảnh giao diện: `UI snapshot exit=0 images=48`.
- SIGNTEST đủ bốn dòng (không secret thì không ký 41 file; ký thử bằng chứng thư tự tạo 41 file; ca biên; dọn chứng thư).

## Con số chờ chủ dự án duyệt

Không có số mới. Năm số của M4 (27–31) vẫn như `docs/ban-giao/m4.md`.

## Quyết định tự chọn

1. Không sửa mã M4 vì không tìm thấy lỗi hành vi; chỉ thêm test và checklist (cách rẻ, đổi lại được).
2. Test tĩnh cho `RevitWriter.M4.cs` so mẫu mã (regex) vì không chạy được Revit thật; nếu đổi cách viết đoạn kiểm hướng đường
   lưới thì sửa mẫu trong test.

## Chưa kiểm được

- **Chưa chạy trên Revit thật, chưa chạy trên Windows** (net48, net8.0 chỉ CI chạy): mọi lệnh của M4. Ba chỗ đoán cách Revit làm
  vẫn là rủi ro chính: hướng U / V của `AddGridLine` (mã có rào: sai hướng thì rollback, đổi hằng `M4VerticalIsU`), chiều pháp
  tuyến mặt phẳng tham chiếu (mã đổi dấu theo `Normal`), điểm trong vùng kín của `PlanCircuit`. Thêm sáu mục ở `docs/checklist-m4.md`
  "Bước 6b".
- Ghi chú "Not enclosed any more." (phòng không còn kín sau khi vẽ đường): Revit giả không có trường hợp vẽ đường mà phòng mất
  vùng kín (thêm đường chỉ chia nhỏ vùng), nên nhánh này chưa có test; mã chỉ là so sánh `b == 0`, lỗi nếu có thì chỉ làm câu
  ghi chú thiếu, không làm sai mô hình.
- Chưa thử Claude Code thật gọi ba lệnh.

## Lỗi ngoài phạm vi cho KB

- Không có. (M5: nghi lỗi `place_hosted_families` trên tường kính do agent test M5 xét ở nhánh của họ.)

## Thời gian

Khoảng 1 giờ 30 phút, gồm chạy 31 + 6 lượt cấy lỗi (mỗi lượt build và chạy bộ test lọc) trên máy dùng chung với agent test M5 nên
chậm hơn. Phần tốn nhất: chờ các lượt cấy lỗi. Không xem được số token chính xác.
