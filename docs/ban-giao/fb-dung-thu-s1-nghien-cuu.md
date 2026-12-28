# Lỗi dùng thử S1: `create_roof` hỏng "Value cannot be null." (nghiên cứu)

## Kết luận

**Đã đưa cách sửa thử, chờ Revit thật.** Chưa được coi là đã sửa. Giả thuyết đứng đầu: Revit đọc tham số `out
ModelCurveArray` của `NewFootPrintRoof` như tham số vào, mà add-in đưa vào biến chưa khởi tạo (null). Thay đổi:
`RevitWriter.Nc2.cs`, tạo `new ModelCurveArray()` trước khi gọi (nhánh `rvt/fb-dung-thu-12-loi` @ `67bb8c0` làm cùng cách;
đổi này giống của họ). Bài canh: `FbS10S11Tests.S1_TheModelCurveArray_IsCreatedBeforeTheRoofCall` (chỉ canh mã; lỗi không
dựng lại được trên Revit giả).

## Đã đối chiếu gì

- Revit 2024 thật (theo selftest): hỏng 9/9 trong nhật ký và 2/2 thử lại (bằng, dốc, "Sloped Glazing"), khoảng 10 ms;
  `create_extrusion_roof` chạy được.
- Metadata của `RevitAPI.dll` (gói NuGet tham chiếu, đủ bốn đời): `NewFootPrintRoof(CurveArray, Level, RoofType,
  ModelCurveArray&)`, tham số thứ tư có cờ `[Out]`, không có `[In]`. Gói tham chiếu chỉ cho chữ ký; không cho biết thân hàm
  có đọc giá trị vào hay không. Thư viện C++/CLI không bắt buộc `[Out]` là chỉ ghi.
- Tài liệu XML cùng gói: nói đó là mảng đường mô hình ứng với đường bao; không nói phải tạo trước, không nêu ngoại lệ null.
- Tìm trên web (chỉ xem được tóm tắt của công cụ tìm kiếm; các trang bị chặn mạng, **chưa đọc nguyên văn**): mẫu C# trong
  tài liệu Autodesk tạo sẵn `ModelCurveArray` rồi truyền `out`; một câu hỏi Stack Overflow 46890404 (Revit 2018) gặp đúng
  "Value cannot be null" ở hàm này, người hỏi dùng IronPython (đưa `StrongBox`), không phải C#.
- Không tìm thấy bằng chứng nào chống lại. Cũng không có bằng chứng trực tiếp nào chứng minh.

## Loại dần

- Câu báo không kèm "Parameter name": các `ArgumentNullException` của LINQ và .NET (`modelCurves.Cast`, `FirstOrDefault`,
  `string.Join`…) đều kèm tên tham số, nên ít khả năng là chỗ hỏng.
- `level`, `type` null: mã ném `ToolException` riêng trước đó.
- Đường trước Revit (`RoofTools`, `FindLevel`, `FindType`, cổng, `DocumentGuard`): `create_extrusion_roof` đi gần như cùng
  đường mà chạy được.

## Giả thuyết, xếp theo khả năng

| # | Giả thuyết | Cho | Chống | Khung đầu stack trace (file chẩn đoán S12) |
| --- | --- | --- | --- | --- |
| G1 | Mảng `out` null bị Revit đọc | mọi tham số đều hỏng; hỏng nhanh; không có tên tham số; lời tìm được | chỉ suy đoán; chữ ký ghi `[Out]` | `Autodesk.Revit.Creation.Document.NewFootPrintRoof` rồi `RevitWriter.CreateFootPrintRoof` |
| G2 | Revit cần thứ gì ở view / tài liệu (view đang mở, sketch plane của tầng, family) và ném null bên trong | đùn mái thì chạy (mẫu khác) | không có tài liệu nào nói | cùng khung như G1, **và vẫn còn sau khi đã đưa cách sửa** |
| G3 | Lỗi ở việc sau khi tạo: `set_DefinesSlope`, `set_SlopeAngle`, `SetDouble`, `GetCompoundStructure` | — | mái bằng cũng hỏng; 10 ms; đường cong đã kiểm khác null | `RevitWriter.CreateFootPrintRoof` + tên hàm tương ứng, không có `NewFootPrintRoof` |
| G4 | Lỗi .NET trong add-in (`SameEdge`, `Select`…) | — | sẽ kèm "Parameter name" | chỉ khung `AIchatREVIT.*` / `System.Linq` |

## Phép thử ngắn nhất trên máy thật

1. Cài bản có cách sửa, mở bản sao file, gọi `create_roof` một lần, mái bằng:
   `{"level":"Tầng 2","roof_type":"Basic Roof: Generic - 9\"","boundary":[{"x_mm":30000,"y_mm":0},{"x_mm":38000,"y_mm":0},{"x_mm":38000,"y_mm":5000},{"x_mm":30000,"y_mm":5000}]}`
   - chạy được: G1 đúng; thử thêm một mái dốc 30 độ, kiểm độ dốc từng cạnh;
   - vẫn hỏng: G1 không đủ; lấy file chẩn đoán S12, xem khung đầu theo bảng trên.

## Phương án cho từng giả thuyết (chỉ G1 đã vào `src/`)

- G1 (đã đưa):
  ```csharp
  var modelCurves = new ModelCurveArray();
  FootPrintRoof roof = _doc.Create.NewFootPrintRoof(footprint, level, type, out modelCurves);
  ```
- G2: trước hết vẽ tay một mái footprint trong đúng file đó, cùng loại mái và tầng; chạy thử lại khi view đang mở là mặt
  bằng của tầng đó. Nếu chỉ hỏng ở view khác: mã kiểm trước và báo rõ "mở mặt bằng tầng X rồi thử lại". Nếu hỏng cả ở file
  mới mặc định: ghi lại stack, hỏi diễn đàn Autodesk trước khi đổi mã.
- G3: khung chỉ hàm nào thì bọc đúng hàm đó; mái bằng thì không gọi `set_DefinesSlope(curve, false)` khi
  `get_DefinesSlope(curve)` đã là false:
  ```csharp
  if (roof.get_DefinesSlope(curve) != slope.HasValue) roof.set_DefinesSlope(curve, slope.HasValue);
  ```
- G4: kiểm null tại đúng khung và báo lỗi nêu rõ.
