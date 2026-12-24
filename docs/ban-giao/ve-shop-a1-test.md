# Test độc lập: vẽ shop A1 (danh mục loại phần tử mở)

Nhánh `rvt/ve-shop-a1-kiem`, tách từ `rvt/ve-shop-a1` @ `40b1080`. Agent test chưa viết phần A1. Chưa chạy trên Revit thật.

## Cách kiểm

- So kết quả trước (`70734d6`, git worktree tạm) và sau trên cùng một mô hình giả: `list_elements`, `find_elements`,
  `set_parameters_by_filter`, `renumber_elements`, `change_types`, `tag_elements`, `create_schedule` với mọi loại cũ, tên sai,
  lỗi, hộp hỏi và schema.
- Đối chiếu 63 tên `OST_…` trong `RevitAPI.dll` của 2024 – 2027: có đủ, không trùng giá trị, `BuiltInCategory` là số 64 bit.
- Rà lớp Revit, cấy lỗi, thêm test.

## Lỗi tìm được và đã sửa

| Mức | Lỗi | Sửa |
| --- | --- | --- |
| Trung bình (hồi quy) | Tường dựng tại chỗ (`FamilyInstance` category Walls) bị coi là "tường": mất khỏi `find` nhóm `family` và không nằm trong `wall` (lệnh liệt kê theo lớp `Wall`). DirectShape category Walls được sửa hàng loạt, trước đây bị từ chối | `ElementFacts.IsWall` (`element is Wall`); chỉ lớp `Wall` mới là tường |
| Thấp | Tên loại sai do trợ lý gửi vào câu lỗi nguyên xi (xuống dòng, ký tự đảo chiều chữ, có thể cắt đôi emoji) | `OneLineText.Flatten`, không cắt đôi cặp surrogate |
| Test nới | `ToolListSnapshotTests` cho mọi tham số bỏ enum, chỉ kiểm độ dài | chỉ cho tham số `category`; giá trị enum cũ kiểm được hiểu đúng ở `ElementCatalogA1CheckTests` |

Thay đổi khác trong test của người viết (`beam` / `furniture` / `pipes` → `rebar`) vẫn kiểm đúng điều cũ (tên sai bị từ chối).

## Khác trước, có chủ ý (đã đối chiếu)

- Tên loại sai: câu lỗi mới liệt kê cả loại mới (danh sách dài hơn); lỗi được báo khi lệnh tới luồng chính của Revit chứ không
  ngay lúc kiểm tham số.
- Tường, sàn, cột… vẫn chưa đánh số được; đồ đạc, mô hình chung, thiết bị, tấm tường kính… nay đánh số được.
- Tấm và đố tường kính nay là loại riêng nên `set_parameters_by_filter` / `change_types` nhận chúng theo id (trước từ chối);
  vẫn không thuộc nhóm `family`.
- `tag_elements` với id của sàn, trần, mái, đồ đạc… nay đi tiếp (báo thiếu loại tag nếu dự án chưa nạp) thay vì báo "không gắn được".

## Điều việc sau cần biết (A5, A6, A7)

- A7: đừng chỉ lấy `RevitCategories`. Loại `family` có danh sách category rỗng, `wall` và `curtain_wall` chung `OST_Walls`,
  `column` gồm hai category: dùng `ElementCatalog.Matches(loại, facts)`. File liên kết: dựng `ElementFacts` như
  `RevitBackend.M1FactsOf` (nhớ `IsWall`).
- A6: `curtain_wall`, `architectural_column`, `family` không có bảng thống kê (`ScheduleCategory` null).
- A5: danh mục chỉ lo tag; kích thước vẫn chỉ tường và trục.
- `list_elements` nhóm `roof`, `ceiling`: tầng chỉ lấy từ `Element.LevelId` (chưa thử trên Revit thật xem mái có trống không).

## Chưa kiểm được

Revit thật: thống kê và tag category mới, tầng của dầm / móng / thiết bị, tường dựng tại chỗ.

## Kết quả

Bốn đời 2024 – 2027: 0 lỗi, 0 cảnh báo (sửa kèm một cảnh báo CS8618 do A1 ở `Nc4TagRequest.Target`). Biên dịch test ba
nền: 0 lỗi. Toàn bộ test (net10.0, chia phần): 5670 đạt, 0 trượt, GREEN. Cấy 11 lỗi: test bắt được cả 11.
