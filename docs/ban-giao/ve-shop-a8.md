# Bàn giao: vẽ shop, việc A8 (bộ bản vẽ và lần sửa)

Nhánh `rvt/ve-shop-a8` (tách từ `rvt/ve-shop` @ `9045f75`). **Chưa chạy trên Revit thật.**

## Đã làm

| Lệnh (gói `shop`) | Làm gì |
| --- | --- |
| `create_revisions` | tạo lần sửa (mô tả, ngày, người phát hành / nhận, dãy số) hoặc dùng lần sửa chưa phát hành (`revision_id`); gắn vào đúng `sheets`; mây sửa đổi theo `box`, `points`, `element_ids` trong view (`view_id`) hoặc trên tờ (`sheet`), kèm ghi chú; `issue` đánh dấu đã phát hành |
| `list_revisions` | chỉ đọc: cách đánh số (theo dự án / theo tờ), dãy số, lần sửa và tờ mang nó, số hiện tại của từng tờ |
| `export_shop_set` | xuất đúng danh sách số tờ theo thứ tự: PDF gộp hoặc từng tờ, DWG từng tờ; tên file theo mẫu `{number} {name} {rev} {order}`; thiết lập DWG có sẵn, đời DWG, gộp view / xref, bảng layer; báo tờ thiếu, lặp, ngoài danh sách, không in được, lỗi |

`export_sheets` giữ nguyên.

## Luật quan trọng

- **Chỉ đúng tờ:** trước khi ghi, view có mây phải không nằm trên tờ ngoài `sheets` (tính cả view chính và view phụ thuộc); trong cùng Transaction, lệnh đọc lại mọi tờ,
  tờ ngoài danh sách đổi lần sửa thì ném lỗi và hoàn tác cả lệnh.
- **Phát hành:** `WriteIntent.RequiringConfirmation` làm cổng LUÔN hỏi (`ConfirmationReason.Irreversible`), thẻ nói rõ "ĐÃ PHÁT HÀNH" và liệt kê tờ; khách bấm Không thì
  không làm gì; đồng ý không đặt lại bộ đếm cộng dồn. Chỉ làm cổng chặt hơn. Lần sửa đã phát hành: không thêm mây, không thêm tờ (báo rõ).
- **Cách đánh số của dự án:** chỉ đọc và báo; không có tham số nào đổi được.
- **Xuất:** đường lệnh xuất cũ (`ForExport`, thư mục mới, không nhận đường dẫn, hỏi khi quá 20 tờ, 10 lệnh xuất mỗi lượt). Bảng layer đặt trên bản `DWGExportOptions` trong bộ nhớ,
  không sửa file Revit hay thiết lập đã lưu. Không lệnh A8 nào là bước `run_steps`.

## B1 lấy dữ liệu

- Danh sách tờ: `list_views kind=sheet`.
- Lần sửa theo tờ: `list_revisions` → `current_by_sheet` (số tờ → số hiện tại), `revisions[].sheets`, `numbering`. Trong mã: `IRevitBackend.VsA8ReadRevisions()`.
- Kết quả xuất: `export_shop_set` → `folder`, `sheets[{number,name,rev,status(ok|check|failed|cannot_print),file}]`, `missing`, `not_in_list{count,numbers}`, `repeated`, `layers_not_applied`.
- Phần thuần so danh sách: `ShopSet.Compare` (`Tools.Core/Export/ShopSet.cs`).

## File

`Tools.Core`: `Groups/ShopRevisionTools.cs`, `Groups/ExportShopSetTools.cs`, `Export/ShopSet.cs`, `Backend.VsA8.cs`, `ToolLimits.VsA8.cs`; sửa `Safety.cs`, `SafetyPolicy.cs`,
`SafetyTexts.cs`, `ToolErrors.cs` (việc khó đảo), `Groups/ShopViews.cs` (`ToModelInternal`), `Packs/ToolPacks.cs`. `Tools`: `RevitBackend.VsA8.cs`, `RevitWriter.VsA8.cs`.
Test: `tests/AIchatREVIT.Tests/Tools/VsA8/`, `FakeRevit.VsA8.cs`; `VeShopA2Tests` bỏ `create_revisions` khỏi `Planned`. Skill `ve-shop` bước 8.1, 8.4.

## Điều kiện xong

| Điều kiện | Kết quả |
| --- | --- |
| Xuất đủ bộ đúng danh sách | `ShopSetExportTests.TheWholeSet_…`, `CombinedPdf_…` (Revit giả) |
| Sửa một góp ý thì lần sửa tăng đúng tờ | `RevisionToolTests.OneComment_OnOneSheet_…`, `ViewAlsoOnAnotherSheet_…`, `IfRevitWouldChange…` |

## Trần chữ (gói shop, dạng gọn)

`create_revisions` 2 141 + `list_revisions` 330 + `export_shop_set` 1 642 = 4 113; gói shop 21 126 / 30 000; lõi không đổi (109 129 / 110 000); cả danh sách ở file thuộc dự án
132 623 / 145 000. A6 (tới 7 000) và B1 (khoảng 4 000) thêm vào gói thì gói có thể tới khoảng 32 000: **bước gộp phải đo lại** và gọn mô tả nếu vượt 30 000.

## Quyết định tự chọn

| # | Quyết định | Vì sao |
| --- | --- | --- |
| 1 | Lệnh xuất mới `export_shop_set`, không nâng `export_sheets` | lõi chỉ còn 871 ký tự; kết quả cũ giữ nguyên |
| 2 | Không có tham số đổi cách đánh số của dự án; muốn đổi thì người dùng đổi trong Revit | đổi số ảnh hưởng mọi tờ đã phát hành |
| 3 | Bảng layer chỉ đặt cho lần xuất, không tạo / sửa thiết lập lưu trong file | lệnh xuất không được đổi mô hình; đảo được |
| 4 | Lần sửa đã phát hành: từ chối cả thêm tờ, không chỉ thêm mây | không đổi hồ sơ đã phát hành |
| 5 | Chú giải (legend) không vẽ mây được qua add-in | Revit không tính mây trong chú giải vào lần sửa của tờ |
| 6 | Không sửa / xoá lần sửa, mây có sẵn (xoá bằng `delete_elements`, vẫn hỏi) | giữ cổng xoá |
| 7 | View chưa đặt tờ nào vẫn vẽ mây được, kết quả nói rõ | không tờ nào bị đổi |
| 8 | Mây trên view chỉ nhận `view_id` (không nhận tên view) | gọn chữ; trợ lý lấy id bằng `list_views` |
| 9 | Chỉ nhận số tờ (không nhận tên tờ) trong `sheets` | tên tờ trùng nhau được, số thì không |

## Con số / câu chữ chờ chủ dự án duyệt

| Số / câu | Ở đâu | Người dùng thấy gì |
| --- | --- | --- |
| Mây cách phần tử 5 mm trên giấy | `ToolLimits.VsA8.cs` | độ rộng mây |
| Tên file mặc định `{number} - {name} - {rev}` | cùng file | tên file từng tờ |
| Trần: 100 tờ, 20 mây, 50 đỉnh, 250 ký tự, 40 layer, 100 lần sửa liệt kê, 20 tờ ngoài danh sách | cùng file | lỗi nhắc chia lần gọi |
| Thẻ phát hành: "AIchatREVIT muốn đánh dấu lần sửa là ĐÃ PHÁT HÀNH." … "Sau khi phát hành sẽ không thêm được mây sửa đổi và không sửa được thông tin lần sửa này; chỉ quay lại được bằng Ctrl+Z ngay sau đó." … "Bạn có đồng ý phát hành không?" | `SafetyTexts.cs`, `ShopRevisionTools.cs` | cửa sổ xác nhận |
| Tên lệnh: "Lần sửa và mây sửa đổi", "Xem các lần sửa", "Xuất bộ bản vẽ"; tóm tắt "Tạo lần sửa «…»; gắn vào N tờ; M mây sửa đổi." | `Groups/` | dòng trạng thái, thẻ |

## Chưa làm / chưa kiểm

- Chưa chạy Revit thật. Rủi ro lớn nhất: PDF gộp có giữ thứ tự danh sách (tài liệu nói danh sách view là "ordered", chưa thử); bảng layer mặc định của `DWGExportOptions` (khoá theo tên
  category đã địa phương hoá, tạo dòng mới nếu chưa có) và layer con; bướu mây theo chiều kim đồng hồ trong mặt cắt / mặt đứng; `Regenerate` cập nhật số trên tờ;
  `GetCurrentRevision` khi lần sửa không đánh số; thông số ghi chú của mây; mây trên view bị mẫu view ẩn.
- Phần tử dùng cho mây không kiểm có đang thấy trong view không.
- Không đối chiếu khung tên có bảng lần sửa hay không.

## Cách test

`dotnet build tests/AIchatREVIT.Tests -c Release` rồi `dotnet test … --filter "FullyQualifiedName~VsA8|FullyQualifiedName~VsB2|FullyQualifiedName~VeShopA2"`; toàn bộ bằng `test-shards.sh`.

## Tiến độ

- Lệnh, lớp Revit, Revit giả, test, skill, tài liệu: xong, đã đẩy.
- 24/12/2026: build add-in bốn đời 0 lỗi, test biên dịch ba nền 0 lỗi, toàn bộ test net10.0 xanh (5 957 bài, `test-shards.sh`). Chưa chạy CI, chưa có bước test độc lập.
