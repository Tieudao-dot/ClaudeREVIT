# Selftest AIchatREVIT 26.12.6 trên Revit 2024 thật: danh sách feedback

**Kết luận:** tìm được **12 lỗi** (4 mức cao, 5 mức trung bình, 3 mức thấp) và 5 điểm cần xem thêm. Bốn lỗi mức cao làm hỏng hẳn bốn việc hay dùng: vẽ mái thường, tạo loại sàn / trần, chép tường có cửa lên tầng khác, dựng phòng theo bố cục có sàn. Trạng thái sửa ở mục 0. Trong 186 lệnh thử trực tiếp, khoảng 165 lệnh chạy đúng (kể cả các ca cố ý sai được chặn đúng).

- Ngày thử: 24/12/2026. Máy: máy Windows của chủ dự án, Revit 2024, add-in 26.12.6 (commit `1122204`).
- Nguồn 1, nhật ký thật: 296 lệnh của hai buổi chủ dự án dùng ngày 22 và 23/12 (`%LocalAppData%\AIchatREVIT\logs\commands.log`).
- Nguồn 2, thử trực tiếp: gọi lệnh của add-in qua cổng nội bộ 127.0.0.1 (đúng đường trợ lý vẫn gọi), 6 đợt, 186 lệnh. Lệnh đọc chạy trên một file nhà phố; lệnh ghi chỉ chạy trên bản sao của file đó, chưa lưu.
- Nguồn 3, rà source: bản 26.12.6 và nhánh `rvt/ve-shop` (các file dính lỗi giống nhau ở hai bản, trừ chỗ ghi riêng).
- Bộ chạy thử và kết quả nằm trên máy chủ dự án (`mcp-run.ps1`, `r1.jsonl`, `w1.jsonl` … `w4b.jsonl`), không đưa vào repo. Chạy lại được sau khi cài bản sửa.

## 0. Trạng thái sửa (24/12/2026, nhánh `rvt/fb-dung-thu-12-loi`)

11 lỗi đã sửa mã và có bài test; S5 mới thêm nhật ký để tìm nguyên nhân. **Chưa bản sửa nào chạy trên Revit thật.**

| Mã | Đã làm | Còn phải thử trên Revit thật |
| --- | --- | --- |
| S1 `create_roof` | Tạo sẵn `ModelCurveArray` trước khi gọi `NewFootPrintRoof` (Revit đọc tham số `out` này như tham số vào). Gốc lỗi suy từ tài liệu và mẫu mã của người dùng Revit API, chưa chứng minh trên máy thật | Bắt buộc: chưa vẽ được mái thì chưa coi là xong |
| S2 `create_type` sàn, trần | Đặt kiểu bọc đầu (`EndCap`) theo loại gốc | Có |
| S3 `copy_elements` sang tầng | Chép thẳng lên cao độ mới rồi mới gắn tầng; phần tử lệch cao độ thì huỷ cả lệnh | Có |
| S4 `create_room_layout` có sàn | Không đếm nét phác của sàn; luật "tạo thừa thì huỷ" giữ nguyên | Có |
| S5 thẻ tự thành "Không" | Chỉ ghi lý do vào `logs\errors.log`, chưa đổi hành vi. Phương án ở `docs/ban-giao/fb-dung-thu.md` | Chờ chủ dự án chọn |
| S6 `set_parameters_by_filter` | Thông số có sẵn trùng tên thì chọn như `set_parameter`; thông số dự án trùng tên vẫn báo | Có |
| S7 `check_model` | Bỏ thanh lan can, đố và tấm tường kính, family lồng khỏi phép tìm trùng | Có |
| S8 `delete_elements` | Kiểm trước khi hỏi, nêu id và phần tử chứa nó | Có |
| S9 `create_rooms` tự động | Giữ phòng hợp lệ, bỏ phòng diện tích 0, báo số vùng bị bỏ (chủ dự án duyệt 24/12/2026) | Có |
| S10 `create_stairs` không lan can | Gỡ lan can Revit tự dựng cho chính cầu thang đó, cùng một bước Ctrl+Z (chủ dự án duyệt 24/12/2026) | Có |
| S11 mẫu tô | Nhận cả `Solid fill` và `<Solid fill>` | Có |
| S12 nhật ký | File `logs\errors.log`: tên lệnh, loại lỗi, tên hàm; không ghi câu báo, tham số, tên file, đường dẫn | Xem file sau khi thử |

Q1 đến Q5 chưa làm.

## 1. Lỗi mức cao

| Mã | Lệnh | Hiện tượng | Bằng chứng | Chỗ trong mã, gợi ý |
| --- | --- | --- | --- | --- |
| S1 | `create_roof` | Hỏng 100%, mọi loại mái, mái bằng lẫn mái dốc. Câu báo: `Revit reported an error while running create_roof: Value cannot be null.` Khách không vẽ được mái thường; trợ lý phải lách bằng mái đùn. | Nhật ký 9/9 lần hỏng, thử lại 2/2 (W15, W16). `create_extrusion_roof` chạy được. | `src/AIchatREVIT.Tools/RevitWriter.Nc2.cs`, `CreateFootPrintRoof`. Chưa rõ gốc: câu báo không có tên tham số và nhật ký không ghi stack trace (xem S12). Hỏng trong khoảng 10 ms, tức ngay quanh `NewFootPrintRoof` hoặc vòng ghép cạnh. |
| S2 | `create_type` kind `floor` và `ceiling` có `layers` | Hỏng 100%: `Input compound structure has wrong EndCap condition for this element type. Parameter name: srcStructure`. Tường và mái thì được. | Nhật ký 6/6 (sàn), thử lại sàn W18 và trần W21. | `src/AIchatREVIT.Tools/RevitWriter.Lv1L1.cs`: dùng `CompoundStructure.CreateSimpleCompoundStructure(layers)` cho mọi loại. Gợi ý: lấy `GetCompoundStructure()` của loại vừa nhân bản rồi `SetLayers`, giữ nguyên thiết lập của loại gốc. |
| S3 | `copy_elements` với `to_level` | Chép tường có cửa / cửa sổ lên tầng khác luôn hỏng: `Can't cut instance of 36" x 48" out of Wall … Instance(s) of 36" x 84" not cutting anything`. Đây là việc "chép tầng" khách hay nhờ. Chép bằng `dz_mm` thì được (P05). | Nhật ký 1 lần (bước 27 của `run_steps`), thử lại 2/2 (P01 có kèm cửa, P03 chỉ tường). | `src/AIchatREVIT.Tools/RevitWriter.cs`, `Copy(…, targetLevelId)`: chép tại chỗ (dịch 0) rồi mới đổi tầng, nên bản sao nằm chồng lên tường gốc và cửa không cắt được. Gợi ý: chép thẳng với độ dịch Z bằng chênh cao hai tầng. |
| S4 | `create_room_layout` có sàn (mặc định có sàn) | Luôn tự huỷ: `The command created 28 elements but its approved plan listed only 13.` (1 phòng: 10 so với 5). Không sàn thì chạy được (L11, L13). | Thử 2/2 (L01, L12). Thừa đúng 5 phần tử mỗi sàn. | `src/AIchatREVIT.Tools/RevitBackend.Lv1At.cs`, `ModelElementIds`: chỉ loại `Sketch` và `SketchPlane`, vẫn đếm các nét phác của sàn. Revit giả trong bộ test không có các nét này nên test không bắt được. |

## 2. Lỗi mức trung bình

| Mã | Lệnh / chỗ | Hiện tượng | Bằng chứng | Chỗ trong mã, gợi ý |
| --- | --- | --- | --- | --- |
| S5 | Thẻ hỏi (cổng an toàn) | Thẻ tự bị tính là "Không" sau 0,05 đến 0,1 giây dù khách không bấm Không. Trợ lý nhận câu "khách từ chối" rồi dừng việc oan. | 2 lần trên khoảng 20 thẻ: D05 (xoá cầu thang, 109 ms), O01 (lỗ thông tầng, thẻ vượt 50 phần tử, 55 ms). Gọi lại sau đó thì thẻ hiện bình thường. | Chưa rõ gốc. Hai chỗ nghi: `ApprovalHost.EnsureChatPaneShown` (gọi `pane.Show()` rồi hỏi `IsShown()` ngay), và `Chat/CardWindows.cs` (`ShowCard` lỗi thì `WindowFailed`). Cần hỏi chủ dự án có thấy dòng "Mình không mở được cửa sổ hỏi…" trong khung chat không. |
| S6 | `set_parameters_by_filter` trên cột | Báo `element … has 2 parameters named "Base Offset"` (cả "Top Offset"), đổ cho "shared or project parameter" trong khi đó là hai thông số có sẵn của Revit. `set_parameter` cùng tên thì chạy được. | Nhật ký: làm `run_steps` 32 bước bị hoàn tác sau 47 giây. Thử lại W25, W26 hỏng, W24 được. | `src/AIchatREVIT.Tools/RevitBackend.M1.cs`, `M1ParameterOf`: gom mọi thông số trùng tên. Gợi ý: trùng tên mà đều là thông số có sẵn thì chọn cái ghi được, như `set_parameter` đang làm. |
| S7 | `check_model` (trùng lặp) | Báo sai: 57 "Balusters" (thanh lan can) "cùng chỗ" tại (0,0) và các đố tường kính ở góc, kèm lời khuyên `delete_elements`. | R1-30, W38, R01. | Phần trùng lặp của `check_model`. Gợi ý: bỏ qua bộ phận con (thanh lan can, đố và tấm tường kính) và phần tử không có vị trí riêng. |
| S8 | `delete_elements` | Xoá phần tử không xoá riêng được (đố tường kính): thẻ hỏi vẫn hiện, khách đồng ý rồi mới lộ lỗi thô `One or more of the elementIds cannot be deleted. Parameter name: elementIds`, không nói id nào và vì sao. | Nhật ký 1 lần, thử lại D02. Chính S7 khuyên xoá đúng các id này. | Gợi ý: kiểm trước khi hỏi (`DocumentValidation.CanDeleteElement`), nêu id và lý do. |
| S9 | `create_rooms` với `auto` | Một vùng kín diện tích 0 là huỷ cả lệnh: `Revit made room … with area 0 (not enclosed). The whole command was rolled back`. Mô hình thật hay có khe nhỏ nên `auto` gần như không dùng được. | L06. | Gợi ý: bỏ phòng diện tích 0, giữ các phòng còn lại, báo số phòng bị bỏ. |

## 3. Lỗi mức thấp

| Mã | Lệnh / chỗ | Hiện tượng | Bằng chứng |
| --- | --- | --- | --- |
| S10 | `create_stairs` với `railings: false` | Vẫn ra 2 lan can, trong khi mô tả lệnh ghi "false = no railings". | S04. `StairsTools.cs` không gỡ lan can Revit tự dựng. |
| S11 | `create_material` | Không nhận `"Solid fill"`; Revit đặt tên là `"<Solid fill>"`. Trợ lý gọi sai một lần mỗi lần dùng; mẫu test của add-in cũng dùng `"Solid fill"`. | Nhật ký 1 lần, W22. Gợi ý: so tên bỏ qua dấu `< >`. |
| S12 | Nhật ký | Lỗi bất ngờ chỉ ghi câu báo, không ghi loại lỗi và stack trace, nên S1 không dò được từ xa. | Gợi ý: ghi loại lỗi và stack trace vào một file chẩn đoán riêng, không chứa tên file, tham số hay chữ chat. |

## 4. Điểm cần xem thêm (chưa đủ căn cứ gọi là lỗi)

| Mã | Điểm | Ghi chú |
| --- | --- | --- |
| Q1 | "Revit đang bận" | Ngày 22/12 từ 23:07 đến 23:13, 9 lệnh đọc liên tiếp chờ đủ 60 giây rồi hỏng, sau đó tự hết. Không biết lúc đó Revit đang làm gì; chưa dựng lại được. |
| Q2 | `list_elements` | Bản 26.12.6 chỉ liệt kê tường, sàn, cột, cửa, lưới, tầng, family; không liệt kê mái, dầm, cầu thang, trần. Bản 26.12.7 đã mở danh mục, cần thử lại. |
| Q3 | Nhiễu trong kết quả | Cảnh báo `Elements have duplicate "Type Mark" values` đi kèm lệnh không liên quan; chữ tag phòng dính liền ("Tiểu cảnh103"); `list_types family` liệt kê Rebar Shape trước; ba kiểu kích thước trùng tên. |
| Q4 | Ảnh gửi trợ lý | Ảnh theo nền tối của Revit (nét trắng trên nền xanh đen), các góc chụp tạm là nét khuất, không màu. Trợ lý vẫn đọc được hình khối. |
| Q5 | Hai cửa chồng nhau | `place_openings_by_room` đặt cửa vào đúng chỗ đã có cửa mà không cảnh báo (L16). |

## 5. Đã thử và chạy đúng

- Đọc: thông tin mô hình, tầng, loại (20 nhóm), phần tử, phòng kèm biên, view, kiểm tra mô hình, thư viện, điểm theo lưới, skill; câu báo lỗi khi sai tên đều kèm danh sách tên đúng.
- Vẽ: tầng, lưới, tường thẳng và cong, sàn có lỗ, cột, dầm, cửa, cửa sổ, phòng, trần, mái đùn, loại tường và mái, vật liệu, ba kiểu cầu thang, tường kính có lưới, đường phân phòng, family, lỗ tường / sàn / thông tầng.
- Sửa: thông số, dời, chép (cùng tầng và theo `dz_mm`), xoay, lật, đổi loại.
- Bản vẽ: view mặt bằng / mặt cắt / 3D, bảng thống kê, kích thước, tag, tờ; xuất Excel, PDF, DWG, IFC.
- An toàn: xoá luôn hỏi, vượt 50 phần tử thì hỏi, `run_steps` hỏng bước 2 thì hoàn tác cả nhóm, quá 5 ảnh mỗi lượt thì từ chối, mọi ca tham số sai đều bị chặn với câu báo rõ.

## 6. Chưa thử được

- Đường chat thật qua Claude Code: lịch sử, hoàn tác, xem trước, thư mục dự án, tự nén, đính kèm.
- Khách bấm "Không" trên thẻ (hai lần định thử thì thẻ được bấm Đồng ý).
- `place_hosted_families` (dự án không có family gắn tường), xuất nhiều tờ một lần, hai file cùng mở.
- Bản 26.12.7 (vẽ shop) và Revit 2025, 2026, 2027.

## 7. Ca cho người dùng (bản đầy đủ: `docs/checklist-fb-dung-thu.md`)

| # | Câu gõ | Phải thấy | Lỗi liên quan |
| --- | --- | --- | --- |
| 1 | "Vẽ mái bằng cho tầng tum, chu vi theo tường bao" | Có mái, không phải mái đùn | S1 |
| 2 | "Tạo loại sàn BTCT dày 120 rồi vẽ sàn tầng 2 bằng loại đó" | Loại sàn mới có tên "AIchatREVIT – …", sàn dùng đúng loại | S2 |
| 3 | "Chép toàn bộ tường và cửa tầng 2 lên tầng 3" | Tầng 3 có đủ tường, cửa, cửa sổ; một bước Ctrl+Z | S3 |
| 4 | "Dựng 3 phòng: khách 4×5 m, ngủ 3,5×5 m, bếp 7,5×3 m, có sàn" | Tường, sàn, phòng được tạo, một thẻ kế hoạch | S4 |
| 5 | Nhờ xoá 5 thứ khác nhau liên tiếp, mỗi thẻ bấm Đồng ý | Không thẻ nào tự thành "Không" | S5 |
| 6 | "Hạ chân tất cả cột tầng 1 xuống 200 mm" | Cột đổi, không báo "2 parameters" | S6 |
| 7 | "Kiểm tra mô hình" trên file có cầu thang và tường kính | Không báo trùng thanh lan can, đố tường kính | S7 |
| 8 | "Xoá cái đố tường kính này" (chọn một đố) | Câu trả lời nói rõ vì sao không xoá riêng được | S8 |
| 9 | "Tự tạo phòng cho mọi vùng kín ở tầng 1" | Phòng được tạo, vùng lỗi bị bỏ qua có báo | S9 |
| 10 | "Vẽ cầu thang tầng 1 lên tầng 2, không lan can" | Cầu thang không có lan can | S10 |
