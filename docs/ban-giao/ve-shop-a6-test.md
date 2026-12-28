# Test độc lập: vẽ shop A6 (đánh số và bảng vật tư)

Nhánh `rvt/ve-shop-a6-kiem` (từ `rvt/ve-shop-a6` @ 459f716). **Chưa chạy trên Revit thật.**

## Lỗi tìm được và đã sửa

| Mức | Lỗi | Sửa |
| --- | --- | --- |
| Cao | Chung mã chỉ theo loại và số đo tổng: cửa / lỗ mở khác chỗ, tường gương, dầm cắt đầu khác, sàn gương, khác vật liệu đều chung mã | thêm tiêu chí `shape` (mặc định bật), `Layout/PieceShape.cs`; lớp Revit `VsA6Shapes` đọc cạnh khối đã cắt, cửa / lỗ mở / tấm gắn trên nó (chỗ, hướng), vật liệu |
| Cao | `check_drawing_codes` báo `matches: true` khi bảng không liệt kê phần tử nào (kể cả tag trên bản vẽ) | bảng rỗng thì không khớp, có ghi chú |
| Vừa | Bảng có tính cả file liên kết vẫn báo khớp | không khớp, ghi chú phần liên kết không đối chiếu được |
| Vừa | Cùng một mã ở phần tử ngoài tập chọn (vd tầng khác) mà khác nhau thì không báo `duplicate_codes` | báo |
| Vừa | `{grid}` khi mô hình không có trục (hay phần tử không có vị trí) cho mã cụt "-1" | từ chối |
| Vừa | `length_mm` lọc trên cột diện tích / thể tích: đổi đơn vị sai, lọc sai lặng lẽ | từ chối |
| Thấp | `level_codes` rỗng làm mất `{level}` | từ chối |

## Cách "giống nhau" hoạt động và giới hạn (nói cho khách)

- Được quay quanh trục đứng và dời; không lật gương. Tường vẽ ngược chiều nhưng cùng cấu kiện vẫn cùng mã; tường đảo mặt ngoài là khác.
- Không đọc được hình (không có khối): mỗi cái một mã, liệt kê ở `shape_unreadable`.
- **Thận trọng nên hay tách mã:** tường / cột / sàn nối (join) hay bị cắt khác nhau là khác mã. Trong công trình thật, tường nối ở góc có thể mỗi cái một mã.
  Muốn gom lỏng thì bỏ `shape` khỏi `same_code_by`; khi đó kết quả nêu `same_code_different_shape`.
- Chỗ cắt / chia mặt khác nhau của hai khối giống nhau, hay cửa đối xứng bị lật tay nắm, cũng tách mã.
- Không so: cao độ đặt (cùng cấu kiện ở cao độ khác vẫn chung mã; muốn tách thì `same_code_parameters`), sơn cùng vật liệu trên mặt khác nhau, gờ / phào tường
  (phần tử riêng), cốt thép, tham số chữ (dùng `same_code_parameters`).
- Phần tử ở file liên kết không đánh mã, không xét trùng. Mã của phần tử đã xoá có thể được cấp lại (add-in không giữ sổ mã).
- `existing: replace` dưới ngưỡng 50 phần tử không hiện thẻ (giống `renumber_elements`); mặc định giữ mã đang có.
- Xếp tờ: không chồng tính theo hộp view; nhãn tên view bên dưới và chữ vẽ thẳng trên tờ chưa được tính.

## Rà khác

- Ba test cũ đổi (M1RenumberTests, ElementCatalogTests, Nc4TestStepTests): đổi đúng hành vi mới theo kế hoạch, không nới quá.
- API schedule, viewport, tag, `FindInserts`, `GetMaterialIds`, `IncludeLinkedFiles` có trong RevitAPI.xml cả 2024–2027; bốn đời build 0 lỗi, 0 cảnh báo.
- Cấy 6 lỗi (bỏ so hình, cho lật gương, bỏ nhãn cửa, bỏ né số đã dùng, bỏ né chồng tờ, bỏ chặn bảng rỗng): test bắt cả 6, đã phục hồi.

## Trần chữ (đo net10.0)

| Đo | Số | Trần |
| --- | --- | --- |
| Gói shop (A5, A6, A7) | 24 093 | 30 000 (còn 5 907) |
| Cả danh sách ở file thuộc dự án | 135 652 | 145 000 (còn 9 348) |

A8 và B1 ước khoảng 4 000 mỗi việc: gói sẽ khoảng 32 100, **vượt trần gói khoảng 2 100**. Chưa gọn được chừng đó ở A6 mà không mất nghĩa; bước sau phải gọn mô tả
(`check_3d` 3 901, `set_view_settings` 2 413, `number_by_rule` 2 413, `create_detail_items` 2 311, `set_view_visibility` 2 300) hoặc xét lại trần gói.

## Quyết định tự chọn

| # | Quyết định | Vì sao |
| --- | --- | --- |
| 1 | `shape` là tiêu chí mặc định; mirrored luôn khác | sai mã nguy hiểm hơn thừa mã |
| 2 | Không so được thì cấp mã riêng | như trên |

## Con số chờ duyệt

| Số | Ở đâu | Người dùng thấy gì |
| --- | --- | --- |
| So hình: đỉnh lệch tối thiểu cho phép 0,1 mm (ngoài ra theo `tolerance_mm`, mặc định 1 mm) | `ToolLimits.VsA6.cs` | hai cấu kiện có chung mã không |
