# Bàn giao: vẽ shop, việc A6 (đánh số và bảng vật tư)

Nhánh `rvt/ve-shop-a6` (từ `rvt/ve-shop-a5`, đã gộp `rvt/ve-shop`). **Chưa chạy trên Revit thật.**

## Đã làm

Bốn lệnh mới trong gói `shop`:

| Lệnh | Làm gì |
| --- | --- |
| `number_by_rule` | đánh mã mọi loại đánh số được: tiền tố / hậu tố có `{level}`, `{grid}`, mã tầng ngắn, đếm lại theo tầng, thứ tự hàng / cột; phần tử giống nhau (loại, dài, cao, diện tích, chu vi, thể tích, tham số tự chọn) chung mã; ghi Mark hay tham số chữ khác; mặc định giữ mã đang có (`existing: replace` mới ghi đè, thẻ xác nhận nói số mã bị ghi đè); số đã dùng không cấp lại; báo mã trùng, nhóm mang hai mã |
| `create_takeoff_schedule` | bảng khối lượng: tiêu đề cột, đơn vị mm / m / m² / m³, số lẻ, tổng cột, gộp nhóm, tổng nhóm và tổng cả bảng, lọc theo tầng / chữ / chiều dài, bảng bóc vật liệu |
| `place_on_sheet` | đặt view và bảng lên tờ mới hoặc tờ có sẵn, tự xếp không chồng trong vùng vẽ (né thứ đã có) hoặc theo vị trí cho trước; ghi ô khung tên (tờ → khung tên → thông tin dự án); không còn chỗ thì hoàn tác cả lệnh |
| `check_drawing_codes` | chỉ đọc: số lượng theo mã trong bảng và trên view đã tag; mã thiếu hai chiều; phần tử chưa tag, chưa có mã; tag hiện chữ khác |

Lõi (chỉ thêm rất ngắn): `renumber_elements` nhận cả tường, sàn, trần, mái, cột, dầm, cầu thang, lan can, tấm / đố tường kính, family (cửa, cửa sổ, phòng như cũ);
`tag_elements` gắn được trên mặt cắt, mặt đứng, chi tiết (tag phòng chỉ ở mặt bằng) và trả `untagged_left` khi còn phần tử chưa tag.

## File

`Tools.Core`: `Groups/Shop{Numbering,Schedule,Sheet}Tools.cs`, `Layout/CodeRules.cs`, `Layout/SheetPacking.cs`, `Backend.VsA6.cs`, `ToolLimits.VsA6.cs`; sửa `ElementCatalog.cs`, `Groups/AnnotationTools.cs`, `Backend.Nc4.cs`, `Packs/ToolPacks.cs`.
`Tools`: `RevitBackend.VsA6.cs`, `RevitWriter.VsA6.cs`, `RevitUnitConverter.VsA6.cs`; sửa `RevitBackend.Nc4.cs`, `RevitWriter.Nc4.cs`.
Test: `tests/AIchatREVIT.Tests/Tools/VsA6/`, `FakeRevit.VsA6.cs`. Skill `ve-shop` bước 6.

## Trần chữ (đo sau khi gộp `rvt/ve-shop` @ da81458)

| Đo | Số | Trần |
| --- | --- | --- |
| Lõi + Skill + hỏi đáp | 109 191 | 110 000 (còn 809) |
| Gói shop | 20 141 (trong đó A6: 7 029) | 30 000 (còn 9 859 cho A7, A8, B1) |
| Cả danh sách ở file thuộc dự án | 131 700 | 145 000 |

## Điều kiện xong

| Điều kiện | Kết quả |
| --- | --- |
| Mã trên bản vẽ khớp mã trong bảng; số lượng khớp đếm tay | `ShopTakeoffToolTests.Number_Tag_Schedule_Place_ThenDrawingAndTableAgree` (Revit giả) |
| Luật đánh số, xếp tờ thuần, test ngẫu nhiên | `CodeRulesTests` |
| Cổng an toàn, xem trước, một bước Ctrl+Z | mẫu `[PackWriteSampleSet]`, qua `ToolPackTests` |

## Cách test

`dotnet test tests/AIchatREVIT.Tests -c Release --filter "FullyQualifiedName~VsA6|FullyQualifiedName~VsB2"`; toàn bộ bằng `test-shards.sh`.

## Quyết định tự chọn

| # | Quyết định | Vì sao |
| --- | --- | --- |
| 1 | Khả năng mới ở lệnh gói; `create_schedule`, `create_sheets` giữ nguyên | trần chữ lõi còn ít; kết quả cũ không đổi |
| 2 | Mặc định giữ mã đang có; nhóm mang hai mã thì để trống phần còn lại | không ghi đè im lặng, không đoán |
| 3 | "Giống nhau" = cùng loại, số đo trong dung sai, và cùng dấu hình (đỉnh khối, cửa / lỗ mở, vật liệu); xem `ve-shop-a6-test.md` | chung mã phải giống nhau thật |
| 4 | Family không theo đường: chỉ so loại và chiều cao (không so hộp bao mặt bằng) | xoay cấu kiện không làm đổi mã |
| 5 | Tag phòng không đặt trên mặt đứng / cắt | chưa chắc Revit cho; báo rõ |
| 6 | Không còn chỗ trên tờ thì hoàn tác cả lệnh, không đặt một phần | không để tờ dở, không cần lệnh xoá |
| 7 | Phòng vẫn đánh số bằng `renumber_elements` | giữ luật số phòng cũ |
| 8 | Test cũ đổi: chỗ đòi `tag_elements` bị từ chối trên mặt cắt / đứng / chi tiết; chỗ đòi tường, sàn… không đánh số được | hành vi mới theo kế hoạch việc 6 |

## Con số / câu chữ chờ chủ dự án duyệt

| Số | Ở đâu | Người dùng thấy gì | Vì sao |
| --- | --- | --- | --- |
| Dung sai gom mã: 1 mm, 0,01 m², 0,001 m³ (mm đổi được bằng tham số) | `ToolLimits.VsA6.cs` | phần tử nào chung mã | sai số mô hình nhỏ |
| Tối đa mỗi lần: 16 view / bảng và 40 ô khung tên; 8 bộ lọc; 6 số lẻ; 100 view đối chiếu; liệt kê 200 mã, 10 id mỗi mã | cùng file | lỗi nhắc chia lần gọi | giữ kết quả gọn |
| Lề tờ 20 mm (đổi được), khoảng hở 10 mm (cố định), dùng lại của `create_sheets` | `ToolLimits.Nc3.cs` | vị trí trên tờ | |
| Tên tiếng Việt: "Đánh số theo quy tắc", "Đối chiếu mã bản vẽ và bảng", "Lập bảng khối lượng", "Đặt lên tờ" | `Groups/Shop*.cs` | dòng trạng thái, thẻ xác nhận | |

## Chưa làm / chưa kiểm

- Chưa chạy Revit thật. Rủi ro lớn nhất: đơn vị / số lẻ và tổng cột của bảng; lọc theo tầng; kích thước bảng trên tờ (hộp bao của `ScheduleSheetInstance`) và dời bảng; tên tham số khung tên theo ngôn ngữ Revit; tag trên mặt cắt; `HOST_PERIMETER_COMPUTED` không có ở mọi loại.
- Xuất Excel của bảng: dùng `export_schedules` đã có, không đổi.
- Bảng nằm trên tờ không xếp trang khi quá dài.
- Khoảng hở giữa các hộp trên tờ không có tham số (10 mm), vùng chừa chỉ có bên phải (`reserve_right_mm`); bước nhảy số của `number_by_rule` luôn là 1 (bỏ để giữ trần chữ).

## Tiến độ

- Lệnh, lớp Revit, Revit giả, test, skill, tài liệu: xong.
- Kết quả sau khi gộp `rvt/ve-shop` @ da81458 (24/12/2026): bốn đời 2024–2027 0 lỗi, 0 cảnh báo; biên dịch test ba nền 0 lỗi; `test-shards.sh` GREEN, 5878 test (net10.0).
- Sau đó gộp thêm `rvt/ve-shop` @ 9045f75 (A7 dò va chạm): `test-shards.sh` GREEN, 5930 test, các trần chữ vẫn đạt; bốn đời build lại 0 lỗi.
