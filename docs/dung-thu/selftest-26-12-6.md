# Lỗi dùng thử: selftest bản 26.12.6 trên Revit 2024 thật (24/12/2026)

Kết luận: 12 lỗi (4 cao, 5 trung bình, 3 thấp) và 5 điểm cần xem thêm. Nguồn (theo thread Dùng thử): nhật ký lệnh thật
296 dòng (22 và 23/12), 186 lệnh gọi thẳng qua cổng 127.0.0.1 trên Revit 2024 (lệnh ghi chỉ trên bản sao), rà mã nguồn.

Sửa trên nhánh `rvt/fb-dung-thu`, xuất phát từ `rvt/ve-shop` @ `cc9d1a9`. "Đã sửa" ở đây là đã có bài test trên Revit
giả; chưa lỗi nào được thử lại trên Revit thật (thread sửa không có Revit).

## Bảng trạng thái

| Mã | Mức | Lỗi (tóm tắt) | Còn ở `cc9d1a9`? (đọc mã) | Trạng thái |
| --- | --- | --- | --- | --- |
| S1 | Cao | `create_roof` hỏng 100% | Còn (mã không đổi so với 26.12.6); chưa rõ gốc | cách sửa thử đã vào mã, chưa chứng minh; chờ thử Revit thật |
| S2 | Cao | `create_type` sàn / trần có lớp hỏng 100% | Còn | đã sửa, chờ thử Revit thật |
| S3 | Cao | `copy_elements` `to_level` hỏng khi tường có cửa | Còn | đã sửa, chờ thử Revit thật |
| S4 | Cao | `create_room_layout` có sàn tự huỷ (đếm thừa nét phác) | Còn | đã sửa, chờ thử Revit thật (chưa chắc Revit sinh thêm phần tử gì cho mỗi sàn) |
| S5 | Trung bình | Thẻ hỏi tự thành "Không" | Còn (không đường nào được sửa ở nhánh vẽ shop) | chưa chữa gốc; đã ghi đúng lý do (phương án A), chờ thử Revit thật |
| S6 | Trung bình | `set_parameters_by_filter` báo "2 parameters" | Còn | đã sửa, chờ thử Revit thật |
| S7 | Trung bình | `check_model` báo trùng sai | Còn (có bài tái hiện) | đã sửa, chờ thử Revit thật |
| S8 | Trung bình | `delete_elements` hỏi rồi mới lộ không xoá được | Còn | đã sửa, chờ thử Revit thật (chưa chắc Revit báo trước được đố tường kính) |
| S9 | Trung bình | `create_rooms` auto: một vùng diện tích 0 huỷ cả lệnh | Còn | đã sửa, chờ thử Revit thật |
| S10 | Thấp | `create_stairs` `railings:false` vẫn có lan can | Còn | đã sửa, chờ thử Revit thật |
| S11 | Thấp | `create_material` không nhận "Solid fill" | Còn (có bài tái hiện) | đã sửa, chờ thử Revit thật |
| S12 | Thấp | Lỗi bất ngờ không ghi loại lỗi, stack trace | Còn | đã sửa, chờ thử Revit thật |

## Mô tả

### Cao

- **S1. `create_roof` hỏng 100%** (nhật ký 9/9, thử lại 2/2: mái bằng, mái dốc 30 độ, "Basic Roof: Generic - 9\"", cả
  "Sloped Glazing"): "Revit reported an error while running create_roof: Value cannot be null. The whole command was
  rolled back; nothing was changed." sau khoảng 10 ms. `create_extrusion_roof` chạy được. Mã:
  `src/AIchatREVIT.Tools/RevitWriter.Nc2.cs`, `CreateFootPrintRoof`. Chưa rõ gốc. Tham số đã hỏng:
  `{"level":"Tầng 2","roof_type":"Basic Roof: Generic - 9\"","boundary":[{"x_mm":30000,"y_mm":0},{"x_mm":38000,"y_mm":0},{"x_mm":38000,"y_mm":5000},{"x_mm":30000,"y_mm":5000}]}`
- **S2. `create_type` kind floor và ceiling có `layers` hỏng 100%** (6/6 trong nhật ký, thử lại cả sàn và trần):
  "Revit did not accept these layers: Input compound structure has wrong EndCap condition for this element type.
  Parameter name: srcStructure". Tường, mái được. Mã: `RevitWriter.Lv1L1.cs` dùng
  `CompoundStructure.CreateSimpleCompoundStructure(layers)` cho mọi loại. Gợi ý: lấy `GetCompoundStructure()` của loại
  vừa nhân bản rồi `SetLayers`. Tham số hỏng:
  `{"kind":"floor","name":"ST sàn 120","based_on":"Floor: Concrete 6\"","layers":[{"material":"Concrete, Cast-in-Place gray","thickness_mm":120,"function":"structure"}]}`;
  `{"kind":"ceiling","name":"ST trần 50","based_on":"Compound Ceiling: 5/8\" GWB on Metal Stud","layers":[{"material":"Gypsum Wall Board","thickness_mm":50,"function":"structure"}]}`
- **S3. `copy_elements` với `to_level`:** chép tường có cửa, cửa sổ lên tầng khác luôn hỏng (1 lần ở bước 27 của
  `run_steps`; thử lại 2/2, kể cả chỉ đưa id tường): "Revit rejected the change (RolledBack). Revit said: Can't cut
  instance of 36\" x 48\" out of Wall. … Instance(s) of 36\" x 84\" not cutting anything." Chép bằng `dz_mm` 3900 hoặc
  `dy_mm` thì được. Mã: `RevitWriter.cs`, `Copy(…, targetLevelId)`: chép tại chỗ (dịch 0) rồi mới đổi tầng. Gợi ý:
  chép thẳng với dịch Z bằng chênh cao hai tầng rồi chỉnh tầng, độ lệch.
- **S4. `create_room_layout` có sàn** (`floors` mặc định true) luôn tự huỷ: "The command created 28 elements but its
  approved plan listed only 13. The whole command was rolled back" (3 phòng); 1 phòng: 10 so với 5; thừa 5 mỗi sàn.
  Không sàn thì được. Mã: `RevitBackend.Lv1At.cs`, `ModelElementIds` chỉ loại `Sketch` và `SketchPlane`, vẫn đếm nét
  phác của sàn. Giữ luật "tạo thừa thì huỷ"; kiểm cả `create_rooms` auto và `run_steps`.

### Trung bình

- **S5. Thẻ hỏi tự thành "Không"** sau 0,05–0,1 giây dù khách không bấm (2 trong khoảng 20 thẻ: xoá cầu thang 109 ms;
  `create_openings` shaft với thẻ "vượt 50 phần tử mỗi lượt" 55 ms). Gọi lại thì thẻ hiện bình thường. Lần thử gọi lệnh
  ngoài lượt chat (không `BeginTurn`). Nghi: `ApprovalHost.EnsureChatPaneShown`, `CardWindows.cs`,
  `ApprovalBroker.AskCore`. **Chỉ điều tra, chưa sửa** (thuộc cổng an toàn).
- **S6. `set_parameters_by_filter` trên cột kết cấu:** "changes[0].parameter: element 1206056 has 2 parameters named
  \"Base Offset\" (a shared or project parameter has the same name as another one)…" (cả "Top Offset").
  `set_parameter` cùng tên chạy được. Trong nhật ký làm `run_steps` 32 bước hoàn tác sau 47 giây. Mã:
  `RevitBackend.M1.cs`, `M1ParameterOf`. Gợi ý: chọn như `set_parameter`; câu báo không đổ cho shared parameter khi
  không phải.
- **S7. `check_model` (duplicates) báo sai:** 57 "Balusters" "cùng chỗ" tại (0,0) và đố tường kính ở góc, kèm "fix":
  `delete_elements`. Gợi ý: bỏ bộ phận con (thanh lan can; đố, tấm tường kính, đã có `RevitCompat.IsCurtainWallPart`)
  và phần tử không có vị trí riêng.
- **S8. `delete_elements` với phần tử không xoá riêng được** (đố tường kính): thẻ hỏi vẫn hiện, đồng ý xong mới lộ
  "Revit reported an error while running delete_elements: One or more of the elementIds cannot be deleted. Parameter
  name: elementIds". Gợi ý: kiểm trước khi hỏi (`DocumentValidation.CanDeleteElement`), nêu id, lý do, gợi ý xoá phần
  tử chủ.
- **S9. `create_rooms` auto:** một vùng kín diện tích 0 là huỷ cả lệnh ("Revit made room 1207668 with area 0 (not
  enclosed). The whole command was rolled back"). Chủ dự án chốt 24/12: giữ phòng hợp lệ, bỏ riêng phòng diện tích 0,
  báo số vùng bị bỏ.

### Thấp

- **S10. `create_stairs` `railings:false` vẫn ra 2 lan can.** Mã: `Groups/StairsTools.cs` và phần sau cầu thang ở
  `RevitWriter.Lv1L1.cs`. Chủ dự án chốt 24/12: tự gỡ lan can Revit vừa tự dựng cho chính cầu thang đó, cùng lệnh,
  cùng một bước Ctrl+Z, không thẻ hỏi; ngoại lệ chỉ cho lan can do chính lệnh vừa sinh.
- **S11. `create_material` không nhận "Solid fill"** (Revit: "<Solid fill>"); mẫu `SchemaSamples` cũng dùng
  "Solid fill". Gợi ý: nhận cả hai.
- **S12. Lỗi bất ngờ chỉ ghi câu báo** (`ToolErrors.cs`), không có loại lỗi, stack trace. Thêm file chẩn đoán riêng
  trong `logs\`, đưa vào gói báo lỗi.

## Điểm cần xem thêm (ghi nhận, không tự sửa khi chưa hỏi)

- Q1. "Revit đang bận": 22/12 23:07–23:13, 9 lệnh đọc liên tiếp chờ đủ 60 giây rồi hỏng, sau tự hết. Chưa dựng lại.
  Chỉ tìm gốc, không nới hạn chờ.
- Q2. `list_elements` 26.12.6 không liệt kê mái, dầm, cầu thang, trần (26.12.7 đã mở danh mục: cần thử máy thật).
- Q3. Nhiễu: cảnh báo 'Elements have duplicate "Type Mark" values' kèm lệnh không liên quan; chữ tag phòng dính liền
  ("Tiểu cảnh103"); `list_types` family liệt kê Rebar Shape trước; ba kiểu kích thước trùng tên.
- Q4. Ảnh gửi trợ lý theo nền tối của Revit, góc chụp tạm là nét khuất không màu.
- Q5. `place_openings_by_room` đặt cửa vào chỗ đã có cửa mà không cảnh báo.
