# Bàn giao: vẽ shop, việc A5 (bản vẽ 2D)

Nhánh `rvt/ve-shop-a5` (tách từ `rvt/ve-shop-b2` @ `b3afe0f`). **Chưa chạy trên Revit thật.**

## Đã làm

Bảy lệnh mới trong gói `shop` (chỉ hiện khi file đang mở thuộc một dự án):

| Lệnh | Làm gì |
| --- | --- |
| `set_view_settings` | tỷ lệ, mức chi tiết, kiểu hiển thị, tên, mẫu view (`"none"` để bỏ), vùng cắt (theo góc hoặc theo phần tử), bật / hiện khung cắt; nhiều view một lần |
| `manage_view_templates` | liệt kê, tạo từ view, áp, sửa tỷ lệ / chi tiết / kiểu; **không xoá** |
| `set_view_visibility` | ẩn / hiện loại (danh mục A1, thêm trục, tầng) và phần tử, đổi màu / nét / halftone, `graphics.reset` |
| `create_text_notes` | ghi chú, có đường dẫn, kiểu chữ có sẵn |
| `create_spot_elevations` | cao độ mặt trên / dưới trên mặt bằng, mặt cắt, mặt đứng |
| `auto_dimension_plan` | chuỗi cửa, tường / cột, trục, tổng theo bốn phía; khoảng cách tính trên giấy × tỷ lệ; đoạn ngắn dời chữ so le; Revit đo khác hình học thì hoàn tác cả lệnh |
| `create_detail_items` | nét chi tiết, vùng tô, detail component đã nạp |

Nâng lệnh lõi (tương thích ngược):
- `create_views` thêm `ceiling_plan`, `elevation` (`start` = chỗ đặt dấu, `facing`), `callout` (`view` cha, `start` / `end` là hai góc), `scale`, `template`.
- `create_dimensions` chạy cả trên mặt cắt / mặt đứng: `grids`, `wall_ids` (ngang) và `levels`, `element_ids` (đứng: mặt sàn, dầm, mái); `through` = [dọc theo view, cao độ], bắt buộc.
- `tag_elements` thêm `avoid_overlap` (mặc định tắt); loại tag theo danh mục A1 đã có từ trước.

Toạ độ trong view: mặt bằng là [x, y] mm; mặt cắt / mặt đứng là [dọc phương phải của view, z] mm.

## Trần chữ (đo sau khi gộp A1, A3 và bản test B2)

| Đo | Số | Trần |
| --- | --- | --- |
| Lõi + Skill + hỏi đáp (file ngoài dự án) | 109 129 | 110 000 (còn 871: A6, A9 nên để phần mới vào lệnh gói) |
| Gói shop (7 lệnh) | 13 112 | 30 000 |
| Cả danh sách ở file thuộc dự án | 124 609 | 145 000 |

Từ khi gói có lệnh, lời dặn server của mọi người dùng có thêm câu đề nghị tạo hoặc chọn dự án (chủ ý của B2).

## File

`Tools.Core`: `Groups/ShopViews.cs`, `ShopViewTools.cs`, `ShopAnnotateTools.cs`, `ShopDimensionTools.cs`, `AnnotationTools.VsA5.cs`, `ViewTools.VsA5.cs`; `Layout/PlanDimensionLayout.cs` (xếp chuỗi, tránh chồng tag; thuần), `Layout/PolygonCheck.cs`; `Backend.VsA5.cs`; `ToolLimits.VsA5.cs`.
`Tools`: `RevitBackend.VsA5.cs`, `RevitWriter.VsA5.cs`. Gói đăng ký ở `Packs/ToolPacks.cs` (chỗ `// a5:`), bước `run_steps` cũng ở đó.
Test: `tests/AIchatREVIT.Tests/Tools/VsA5/`, `FakeRevit.VsA5.cs`.

## Điều kiện xong

| Điều kiện | Kết quả |
| --- | --- |
| Một tờ mẫu có đủ mặt bằng, mặt cắt, kích thước, cao độ, ghi chú | `SampleSheetTests.OneSheet_HasPlanSectionDimensionsElevationsAndNotes` (Revit giả, số đo đối chiếu từng đoạn) |
| Bốn đời build | xem "Tiến độ" |
| Cổng an toàn, xem trước, một bước Ctrl+Z | mẫu `[PackWriteSampleSet]` chạy qua `ToolPackTests`; `run_steps` có test riêng |
| Hình học thuần test được, kể cả ngẫu nhiên | `PlanDimensionLayoutTests` |

## Quyết định tự chọn

| # | Quyết định | Vì sao |
| --- | --- | --- |
| 1 | Lệnh mới ở gói shop; lõi chỉ nâng tham số (tốn 491 ký tự) | lõi còn ít chữ |
| 2 | Mặt đứng cần đã có một mặt bằng sàn (dấu đặt trên mặt bằng tầng thấp nhất có sẵn) | đường chắc nhất của API; mặt bằng tạo cùng lần gọi chưa tính |
| 3 | Hướng mặt đứng: tạo rồi xoay dấu cho khớp, không đoán chỉ số của Revit | tài liệu không nói chỉ số nào là hướng nào |
| 4 | `auto_dimension_plan` chỉ xét tường thẳng theo trục X / Y; tường xiên, cong, tường kính bị bỏ (kết quả báo số bỏ) | đơn giản, không ra số sai |
| 5 | Chuỗi cửa chỉ lấy cửa trên tường ngoài của phía đó (dải 600 mm), kèm mép tường ngang qua | cách ghi thường gặp; số 600 ở `ToolDefaults.SideBandMm` |
| 6 | Mẫu view không áp chung với tỷ lệ / chi tiết / vùng cắt trong một lần | mẫu có thể khoá đúng các phần đó |
| 7 | Không có lệnh xoá mẫu, không xoá ghi chú / chi tiết (dùng `delete_elements`, vẫn hỏi) | giữ cổng xoá |
| 8 | Test cũ đổi: ca "kind sai" `ceiling_plan` của `Nc3AttackTests` thành `drafting` (nay hợp lệ); `Nc4SafetyAndHttpTests` cho phép `RevitWriter.VsA5.cs` gọi `NewDimension`; danh sách `Planned` của `VeShopA2Tests` bỏ lệnh A5 | ý kiểm giữ nguyên; câu từ chối mặt cắt cũ vẫn được giữ khi không có `through` |
| 9 | Tham số đổi nét đặt tên `graphics` (không phải `override`) | test cổng an toàn chặn tên nghe như bỏ qua câu hỏi |

## Con số / câu chữ chờ chủ dự án duyệt

| Số | Ở đâu | Người dùng thấy gì | Vì sao |
| --- | --- | --- | --- |
| Chuỗi đầu cách mép nhà 10 mm, giữa hai chuỗi 8 mm (trên giấy) | `ToolLimits.VsA5.cs` | vị trí đường kích thước tự động; quy tắc dự án đè bằng tham số | khoảng cách quen dùng |
| Đoạn ngắn < 6 mm giấy thì dời chữ 4 mm | cùng file | chữ so le | chữ kích thước cao khoảng 2,5 mm |
| Dải tường ngoài 600 mm | cùng file | chuỗi cửa / tường của một phía | dày hơn tường thường |
| Chỗ một tag chiếm 12 × 6 mm giấy | cùng file | tag bị dời khi `avoid_overlap` | tag cửa mặc định |
| Lề cắt theo phần tử 500 mm; tỷ lệ mặt đứng 1:100 | cùng file | vùng cắt, mặt đứng mới | |
| Trần mỗi lần: 50 view, 500 phần tử ẩn / đổi nét, 100 ghi chú 1 000 chữ, 100 cao độ, 200 nét / vùng / chi tiết | cùng file | lỗi nhắc chia lần gọi | |
| Tên tiếng Việt: "Cài đặt view", "Mẫu view", "Ẩn hiện trong view", "Ghi chú chữ", "Ghi cao độ", "Vẽ nét chi tiết", "Tự ghi kích thước mặt bằng" | `Groups/Shop*.cs` | dòng trạng thái, thẻ xác nhận | |

## Chưa làm / chưa kiểm

- Chưa chạy Revit thật. Rủi ro lớn nhất: tham chiếu mép cửa (`GetReferences(Left/Right)`), tim cột; tim tường trong mặt cắt (không được thì dùng `measure=faces`); mặt ngang của phần tử cho cao độ / kích thước đứng (nhất là family); xoay dấu mặt đứng; tham số nào mẫu view khoá; dời chữ đoạn ngắn; kiểu nét, loại callout.
- `tag_elements` vẫn chỉ trên mặt bằng.
- Tag đã có trong view không tính khi tránh chồng.
- Mặt bằng xoay (True North, view xoay): toạ độ lấy theo trục dự án.
- Lớp Revit không đối chiếu số phần tử ẩn thật (Revit giả bỏ qua `CanBeHidden`).
- Tham chiếu lấy từ `GetSymbolGeometry` của family (cao độ, kích thước đứng trên dầm, cột) chưa thử trên Revit thật. Bước test độc lập: `docs/ban-giao/ve-shop-a5-test.md`.

## Cách test

`dotnet build tests/AIchatREVIT.Tests -c Release` rồi `dotnet test … --filter "FullyQualifiedName~VsA5|FullyQualifiedName~VsB2"`; toàn bộ bằng `test-shards.sh`.

## Tiến độ

- Lệnh, lớp Revit, Revit giả, test, skill: xong, đã đẩy.
- Đã gộp `rvt/ve-shop` (A1, A3 đã test) và `rvt/ve-shop-b2-kiem` (B2 đã test).
