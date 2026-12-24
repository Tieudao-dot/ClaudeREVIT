# Bàn giao: vẽ shop, việc A1 (danh mục loại phần tử mở)

Nhánh `rvt/ve-shop-a1` (tách từ `rvt/ve-shop` @ `70734d6`). Chưa chạy trên Revit thật.

## Đã làm

- **Một danh mục** `src/AIchatREVIT.Tools.Core/ElementCatalog.cs`: mỗi loại một dòng (tên số ít / số nhiều cho trợ lý, tên tiếng Việt,
  category Revit dạng chữ `OST_…`, bảng thống kê, cặp tag, đánh số được, theo phòng được, tham số mã số `Mark` / `Number`, có tầng, tên loại gốc).
- Lệnh lấy loại từ danh mục: `list_elements`, `find_elements`, `create_schedule`, `tag_elements`, `renumber_elements`, `change_types`,
  `set_parameters_by_filter` (và đoạn đọc tường / cột / sàn của `set_parameter`, `create_stairs`). Không còn enum / switch loại riêng ở lệnh.
- Lớp Revit đổi `OST_…` sang `BuiltInCategory` ở một chỗ (`RevitCompat.Vs1.cs`); 63 tên đã đối chiếu có trong `RevitAPI.dll` của cả 2024, 2025, 2026, 2027.
- Loại thêm: cột kết cấu / cột kiến trúc, tấm và đố tường kính, móng, đồ đạc, mô hình chung, tủ, thiết bị chuyên dụng, thiết bị vệ sinh, cơ, điện,
  ổ cắm, đèn, ống, phụ kiện ống, ống gió, phụ kiện, miệng gió, máng cáp, ống luồn dây. Không thêm lệnh vẽ nào.
- Kèm sửa một lỗi có sẵn: `BuiltInCategory` là enum 64 bit nên `Enum.IsDefined(typeof(BuiltInCategory), (int)value)` ở `Addin/RevitElementKinds.cs`
  (nhãn "Đang chọn", thẻ "Đã tạo") sẽ ném `ArgumentException` trên Revit thật; đổi sang `long`. Chưa thử trên Revit thật.

## Dùng cho việc sau (A5, A6, A7)

- Thêm loại: một dòng `Common("tên", "tên_số_nhiều", "tên Việt", "OST_X", "OST_XTags")` (tìm, liệt kê, thống kê, tag, đánh số cùng lúc), hoặc `Def(…)`
  nếu cần cờ riêng. Test thêm loại giả: `ElementCatalog.Default.With(dòng)` truyền vào `ToolHarness(elements: …)` / `ToolService(elements: …)`.
- Lệnh đọc loại qua `context.Catalog` (không dùng `ElementCatalog.Default` trong lớp lệnh): `Parse(tên, context.Catalog.Findable)` (tên sai thì lỗi liệt kê
  tên), `Matches(loại, element.Facts)`, `PrimaryOf`, `RenumberKindOf`, `TagTargets`, `loại.RevitCategories`, `loại.Tags`.
- Đọc phần tử: `ElementFilter.InCategory(context, loại, thông số)` (đã lọc đúng loại, điền `Kind`); `context.Backend.ListElements(loại)`.
- **A6 (đánh số mọi loại):** tường, sàn, trần, mái, cột, dầm, cầu thang, lan can, móng nằm trong danh mục nhưng loại gốc cũ chưa đánh số được (giữ hành vi
  cũ và test cũ "Allowed: door, window, room"). Bật bằng `renumber: true` ở dòng đó; đổi test đó kèm theo.
- **A7 (va chạm):** nhận hai tên loại, `Parse` với `Findable`, lấy `RevitCategories`; thêm cờ riêng cho file liên kết ở lớp Revit.
- **A5 (tag, kích thước):** `TagTargets` / `loại.Tags` (category phần tử, category tag, chữ); thêm nhóm tag mới chỉ cần cặp trong dòng.

## Cách hiểu "loại" của phần tử (giữ như trước)

Loại gốc cũ (tường, tường kính, sàn, trần, mái, cột, dầm, cửa, cửa sổ, phòng, cầu thang, lan can, family) như trước. Đồ đạc, thiết bị… (family) vẫn là
`family` và cũng hiện ra khi gọi đúng tên. Phần tử không phải family của loại mới (ống, ống gió, móng bè…) là loại đó.

## Điều kiện xong

| Điều kiện | Kết quả |
| --- | --- |
| Thêm loại chỉ bằng một dòng, không sửa lệnh lõi | `tests/AIchatREVIT.Tests/Tools/Vs1/ElementCatalogTests.cs` (loại giả `parking`: liệt kê, tìm, đổi thông số, đánh số, thống kê, tag) |
| Lệnh cũ, loại cũ như trước | toàn bộ test cũ; thay đổi trong test ghi ở "Quyết định tự chọn" |
| Schema tương thích ngược | `ToolListSnapshotTests` (mọi giá trị enum cũ vẫn nhận) |
| Bốn đời build | 2024–2027: 0 lỗi, 0 cảnh báo |
| Workshared, cổng an toàn, run_steps, xem trước | đường ghi không đổi; test sẵn có xanh |

`tools/list` (59 lệnh, nạp hết): trước 106 820, sau 107 159 / 110 000 (còn 2 841).

## Cách test

`dotnet build tests/AIchatREVIT.Tests -c Release` rồi `dotnet test … --filter "FullyQualifiedName~Vs1"`; toàn bộ bằng `test-shards.sh`.

## Quyết định tự chọn

| # | Quyết định | Vì sao |
| --- | --- | --- |
| 1 | `category` là chữ, không enum; tên sai thì lỗi liệt kê tên | loại mở không cần đổi schema; giữ trần `tools/list` |
| 2 | Loại mới đánh số được; loại gốc cũ chưa (chỉ cửa, cửa sổ, phòng) | giữ hành vi và test cũ; A6 bật |
| 3 | `list_elements` có thêm `curtain_wall`, `beam`, `roof`, `ceiling`…; "wall" liệt kê vẫn gồm tường kính, "wall" tìm vẫn không | như trước |
| 4 | `create_schedule`, `tag_elements` giữ tên số nhiều; `find` / `list` giữ số ít | tương thích ngược |
| 5 | Test cũ đổi: giá trị "sai" `beam`, `furniture`, `pipes` (nay hợp lệ) thành `rebar(s)`; `ToolListSnapshotTests` cho phép bỏ enum khi mọi giá trị cũ vẫn lọt độ dài; Revit giả đổi theo API mới | ý kiểm giữ nguyên |
| 6 | Không đổi tên tiếng Việt ở nhãn "Đang chọn" (`Chat.Core/Selection/CategoryNames`) sang danh mục | tránh đổi chữ khách đang thấy |

## Con số / câu chữ chờ chủ dự án duyệt

| Câu chữ | Ở đâu | Người dùng thấy gì | Vì sao |
| --- | --- | --- | --- |
| Tên tiếng Việt loại mới: tường kính, tấm tường kính, đố tường kính, cột kết cấu, cột kiến trúc, móng, đồ đạc, mô hình chung, "tủ bếp, tủ gắn tường", thiết bị chuyên dụng, thiết bị vệ sinh, thiết bị cơ, thiết bị điện, "ổ cắm, công tắc", đèn, ống nước, phụ kiện ống nước, ống gió, phụ kiện ống gió, miệng gió, máng cáp, ống luồn dây điện | `ElementCatalog.cs` | hộp hỏi khi đánh số, gắn tag, lập bảng | tên quen dùng |

## Chưa kiểm được

- Chưa chạy trên Revit thật: thống kê / tag các category mới (Revit có thể từ chối lập bảng một số category, lệnh báo lỗi rõ), tag ống / ống gió
  trên mặt bằng, lấy tầng cho dầm / thiết bị khi liệt kê.

## Tiến độ

Xong.
