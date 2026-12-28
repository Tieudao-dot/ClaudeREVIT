# Bàn giao: lỗi dùng thử S6, S7, S8, S9 (nhánh `rvt/fb-dung-thu-s6789`)

## Kết luận

Bốn lỗi đã sửa và có bài test trên Revit giả (đỏ trước khi sửa, xanh sau). Chưa lỗi nào được thử trên Revit thật.

## Từng lỗi

### S6. `set_parameters_by_filter` báo "2 parameters"
- Gốc (đọc mã + selftest): lệnh hàng loạt đếm mọi thông số cùng tên; `set_parameter` dùng `LookupParameter`. Ngoài ra lệnh
  hàng loạt đọc thông số đầu tiên trong `Element.Parameters` nhưng ghi bằng `LookupParameter`: hai chỗ có thể khác nhau.
- Sửa: một hàm chọn `RevitBackend.ParameterNamed` cho đọc và ghi của cả hai lệnh (lọc, bảng giá trị, ghi). Luật "rõ hay
  không" ở `SameNameParameters.UnclearCount`: mọi thông số cùng tên đều có sẵn của Revit (id âm) thì chọn như
  `set_parameter`; có thông số dùng chung / dự án / family thì vẫn từ chối, câu báo nêu đúng nguyên nhân.
- Hai thông số có sẵn mà khác giá trị, khác kiểu, hay một cái chỉ đọc: theo đúng cái `LookupParameter` trả (như
  `set_parameter`). Cái đó chỉ đọc thì báo "read-only", không tự chuyển sang cái kia. Suy đoán: chưa xem cặp thông số thật
  của cột khác nhau thế nào.
- `set_parameter` giữ nguyên hành vi (kể cả khi trùng tên với thông số dùng chung).

### S7. `check_model` báo trùng sai
- Sửa: bỏ khỏi phép so trùng đố và tấm tường kính, thanh / trụ lan can (`OST_StairsRailingBaluster`), thành phần lồng trong
  family (`SuperComponent`). Luật ở `PlacedParts`. Vế thang, chiếu nghỉ, dầm đỡ không phải `FamilyInstance` nên vốn không
  nằm trong phép so. Không loại theo toạ độ: hai bàn chồng nhau tại gốc vẫn bị báo. `checked_elements` giảm tương ứng.
- Cảnh báo "identical instances" của chính Revit giữ nguyên.
- Suy đoán: 57 "Balusters" trên mô hình thật thuộc đúng category trên. Chưa xác minh.

### S8. `delete_elements` hỏi rồi mới lộ không xoá được
- Sửa: `FbCannotDelete` (`DocumentValidation.CanDeleteElement`, theo tài liệu) chạy trước `context.Write`: nêu id, loại, id
  chủ (`SuperComponent` hoặc `Host`), gợi ý; chưa hỏi, chưa xoá gì. `run_steps` kiểm mọi bước xoá trước mọi thẻ.
- Chưa xác minh: `CanDeleteElement` có trả false cho đố tường kính hay không (nếu trả true thì hành vi như cũ); và nó có trả
  false cho thứ nào mà trước đây xoá được khi đi cùng phần tử chủ trong một lời gọi hay không.

### S9. `create_rooms` auto: một vùng diện tích 0 huỷ cả lệnh
- Sửa: trong cùng Transaction, `Lv1L2CreateRoomsAuto` chụp id phòng trước khi tạo, bỏ riêng phòng diện tích 0 vừa sinh
  (`RoomAutoCleanup`), đặt lại số phòng giữ lại theo dãy Revit vừa cấp (không thủng). Mọi phòng đều lỗi thì báo lỗi, không
  đổi gì. Đường `rooms` (điểm chỉ định) giữ nguyên.
- Số khai cho cổng vẫn là số vùng Revit đếm được: thẻ kế hoạch có thể ghi nhiều hơn số phòng thật tạo.
- Chưa xác minh trên Revit thật: `Document.Delete` một phòng vừa tạo trong cùng Transaction, và cách Revit cấp số.

## Bài test cũ đã đổi (trước / sau)

| Bài | Trước | Sau | Lý do |
| --- | --- | --- | --- |
| `SafetyBypassTests.EveryDeleteInTheRevitLayer_…` | 3 dòng đã biết | thêm `RevitWriter.Lv1L2.cs: Delete(cleanup.Remove);` | ngoại lệ S9 được giao |
| `Nc3AttackTests.SectionSelfCheck_IsTheOnlyOtherDelete_…` | 2 lời gọi `Delete` | 3, kèm kiểm chỗ mới chỉ xoá phòng vừa tạo | cùng ngoại lệ S9; bài canh thứ hai, không được nêu tên trong việc giao |
| `Lv1L2Tests.CreateRooms_Auto_…` (đổi tên đuôi `_AndSkipsAnOpenRoom`) | một phòng hở: lỗi "area 0" | giữ 2 phòng, `skipped_not_enclosed` 1 | chốt 24/12 |

Sửa nhỏ Revit giả: `Delete` ném lỗi với phần tử đánh dấu không xoá được; phòng ma có thể được đánh số trước.

## Chờ chủ dự án duyệt (tiếng Anh cho trợ lý đọc, có thể thuật lại cho khách)

| Chữ cũ | Chữ mới | Hiện ở đâu |
| --- | --- | --- |
| "(a shared or project parameter has the same name as another one)" | "(at least one of them is a shared, project or family parameter, not built into Revit)" | lỗi `find_elements`, `set_parameters_by_filter` |
| "Revit reported an error … cannot be deleted" (sau khi hỏi) | "Revit does not allow deleting these elements: they cannot be deleted on their own (…): element N (loại), part of element M. Nothing was deleted and the user was not asked. Leave those ids out; …" | lỗi `delete_elements`, `run_steps` |
| "Revit made room N with area 0 (not enclosed)…" | "Revit made no usable room: every room it made had area 0 (not enclosed)…" | lỗi `create_rooms` auto |
| (không có) | "skipped_not_enclosed": N, "N enclosed area(s) gave a room with area 0 and were left without a room. Tell the user; check_model helps find gaps in the walls." | kết quả `create_rooms` auto |

Không đổi chữ tiếng Việt, không đổi `tools/list`.

## Cần thử lại trên Revit 2024 thật (trên bản sao)

1. `set_parameters_by_filter` với `{"element_ids":[<cột kết cấu>],"changes":[{"parameter":"Base Offset","value":150}]}`:
   chạy được; bảng Properties đổi đúng 150; `find_elements` lọc `Base Offset` ra giá trị mới.
2. `check_model` `{"checks":["duplicates"]}` trên mô hình có lan can và tường kính: không còn "Balusters", đố, tấm; đặt
   chồng hai bàn thì vẫn báo.
3. `delete_elements` `{"element_ids":[<id đố tường kính>]}`: không thẻ hỏi, lỗi nêu id và tường chủ. Thêm: đưa cả tường
   chủ lẫn đố, xem lỗi gì. Xoá thử một tường thường: thẻ hỏi như cũ.
4. `create_rooms` `{"level":"…","auto":true}` trên tầng có một vùng kín diện tích 0: phòng khác được tạo, số liền nhau,
   phòng diện tích 0 khách đặt từ trước còn nguyên, một Ctrl+Z hoàn tác hết.
