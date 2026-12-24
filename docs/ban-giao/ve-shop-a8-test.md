# Test độc lập: vẽ shop, việc A8 (lần sửa, mây sửa đổi, xuất bộ bản vẽ)

Nhánh `rvt/ve-shop-a8-kiem`, tách từ `rvt/ve-shop-a8` @ `70d6bff`. Người test chưa viết phần này. **Chưa chạy trên Revit thật.** Kết luận: **ĐẠT** phần kiểm được trên máy build.

## Lỗi tìm được và đã sửa

| # | Lỗi | Sửa |
| --- | --- | --- |
| 1 | Cổng của `run_steps` cho bước tạo mới đi qua kế hoạch đã duyệt mà không nhìn `IrreversibleWarning`. Chưa lệnh nào tới được đường này (A8 không là bước), nhưng gói sau thêm vào thì phát hành không hỏi | `RunStepsGate`: việc khó đảo luôn đi cổng thật; lượt chạy thử từ chối |
| 2 | Xuất từng tờ lỗi giữa chừng: chỉ có câu lỗi, không nói tờ nào đã ra file | Lỗi nêu tờ dừng, tờ đã có file (kèm tên), tờ chưa xuất |
| 3 | DWG `merge_views: false`: `sheets[].file` là file xref (đứng trước khi sắp theo tên), không phải file của tờ | Lấy tên ngắn nhất trong các file mới |
| 4 | Tên tờ dài làm tên file bị cắt mất lần sửa ở cuối | Cắt tên tờ trước (`ShopSet.FileName` có `maxChars`) |
| 5 | Mẫu `{number} ({rev})`, tờ chưa có lần sửa: ra `A1)` | Bỏ cả cặp ngoặc rỗng `()` / `[]` |
| 6 | Đỉnh mây trùng liền nhau (vd lặp đỉnh đầu để khép vòng): Revit không dựng được đoạn thẳng, lỗi khó hiểu | Bỏ đỉnh trùng; còn dưới 3 đỉnh thì từ chối |
| 7 | `list_revisions` của dự án lớn quá 40 000 ký tự: lỗi "gọi lại trang nhỏ hơn" mà lệnh không có trang, hỏng vĩnh viễn; `current_by_sheet` cắt ở 100 tờ không báo | Tự cắt bằng `ResultFit`; thêm `revised_sheet_count` |
| 8 | Mốc so "tờ khác không đổi" đọc trước thẻ phát hành: khách sửa tay trong lúc thẻ mở thì lệnh hỏng oan, tờ mới tạo không được so | Đọc lại mốc ngay đầu Transaction |
| 9 | `ExportLayerTable.Add` có thể ném `ArgumentException` (RevitAPI.xml cả bốn đời), làm hỏng cả lần xuất | Bắt, ghi vào `layers_not_applied` |

Thêm: số tờ khớp đúng hoa thường được ưu tiên trước khi khớp không phân biệt.

## Đã kiểm, không thấy lỗi

- Cổng: `RequiringConfirmation` chỉ thêm một lý do hỏi; lệnh không có cảnh báo đi đúng đường cũ. Phát hành hỏi ở mọi số phần tử; đồng ý không đặt lại bộ đếm; xem trước từ chối trước khi tới cổng; bấm Không thì không có Transaction.
- Chỉ đúng tờ: đánh số theo dự án và theo tờ, mây cũ ở tờ khác, view phụ thuộc trên tờ ngoài danh sách, lần sửa đã phát hành.
- Xuất: trần lượt và hỏi khi nhiều tờ đi đường `ForExport` cũ; `export_sheets` không đổi; tên file qua `CleanName` (test ngẫu nhiên 4 000 tên độc).
- RevitAPI.xml: `RevisionCloud.Create` từ chối lần sửa đã phát hành và view 3D; danh sách view của `Export` PDF được ghi là "ordered"; `ACADVersion` R2007 – R2018 có ở cả bốn đời.
- `VsA8ReadRevisions` và `ShopSet.Compare` giữ nguyên chữ ký (B1 dùng).

## Kết quả

Build add-in 2024 – 2027: 0 lỗi, 0 cảnh báo. Test biên dịch ba nền: 0 lỗi. Toàn bộ test net10.0 (`test-shards.sh`): 5 973 bài, GREEN. Chưa chạy CI (nên chưa chạy test net48 / net8.0).
Cấy lỗi 7 chỗ: 6 chỗ test đỏ; bỏ chốt "view còn ở tờ khác" thì chốt sau khi ghi vẫn chặn (hai lớp), đã thêm test cho lớp trước.

## Còn để ý

- Mô tả ba lệnh A8 đã gọn, không cắt thêm được đáng kể; bước gộp vẫn phải đo gói shop (trần 30 000).
- Chỉ kiểm được trên Revit thật: bảng layer (tên khoá, dòng mới có được nhận không; `Add` có thể đòi modifier Category), thứ tự trang PDF gộp, chiều bướu mây, tên file xref DWG, mây trên tờ.
- Tờ giữ chỗ (placeholder) trong danh sách xuất bị báo là "missing".
