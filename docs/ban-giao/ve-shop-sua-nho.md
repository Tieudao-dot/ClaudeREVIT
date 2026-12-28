# Bàn giao: vẽ shop, sửa nhỏ và gom tài liệu

Nhánh `rvt/ve-shop-sua-nho`, tách từ `rvt/ve-shop` @ `c43f067` (chưa có B1). **Chưa chạy trên Revit thật.**

## Đã làm

| Mục | Sửa | File chính |
| --- | --- | --- |
| a. Đổi file rồi "Cho tôi xem" | Thẻ nhớ mã file lúc được đưa ra (kể cả thẻ còn xếp hàng); lúc bấm mà khác thì không chọn, báo một câu. `check_3d show` so với mã file lúc lệnh tới | `ElementViewer.cs` (thêm `DocumentKey`), `ApprovalCardViewModel.cs`, `RevitElementViewer.cs`, `ClashTools.cs`, `ToolContext.cs` |
| b. Tờ giữ chỗ | `VsA8Revisions.Placeholders`; `export_shop_set` trả `placeholder_sheets`, không để trong `missing` | `Backend.VsA8.cs`, `RevitBackend.VsA8.cs`, `ExportShopSetTools.cs` |
| c. Ghi đè mã | `number_by_rule` ghi đè ít nhất một mã đang có thì dùng `RequiringConfirmation` (thêm câu mở đầu, câu hỏi riêng). `renumber_elements` không đổi | `ShopNumberingTools.cs`, `Safety.cs`, `SafetyTexts.cs` |
| Tài liệu | `docs/ve-shop/cho-duyet.md`, `docs/ve-shop/thu-tay.md` (build chép thành `HUONG-DAN-THU-VE-SHOP-TONG.md`) | `build.ps1` |

`VsA8ReadRevisions` và `ShopSet.Compare` giữ chữ ký (B1 dùng). Không đổi mô tả lệnh nên trần chữ không đổi. B1 thêm gì cài `IElementViewer` thì phải có `DocumentKey`.

## Cách test

`DoiFile/SwitchedFileTests` (thẻ, thẻ xếp hàng, `check_3d show`), `VsA8/ShopSetExportTests.PlaceholderSheets_AreNotReportedAsMissing`,
`VsA6/ShopTakeoffToolTests.OverwritingExistingCodes_AlwaysAsks_EvenBelowTheThreshold`. Gỡ từng chốt trong mã thì cả bốn bài đỏ. Kết quả chạy đủ: xem "Tiến độ".

## Quyết định tự chọn

| # | Chọn | Vì sao |
| --- | --- | --- |
| 1 | Mã file của thẻ lấy lúc thẻ được đưa ra, không lúc hiện hay lúc bấm | lúc đó cổng vừa kiểm đúng file; thẻ xếp hàng có thể hiện sau khi khách đổi file |
| 2 | Ghi đè mã: đếm mã thật sự đổi (điền chỗ trống, mã trùng như cũ không tính) | chỉ hỏi khi mất dữ liệu |
| 3 | Thẻ ghi đè trên 50 phần tử cũng không đặt lại bộ đếm cộng dồn (như mọi việc khó đảo) | chỉ chặt hơn |

## Câu chữ chờ chủ dự án duyệt

Hai câu mới (thẻ ghi đè mã, câu sau nút "Cho tôi xem"): xem `docs/ve-shop/cho-duyet.md`.

## Chưa kiểm được

Trên Revit thật: `ActiveUIDocument` lúc bấm nút trên thẻ sau khi đổi file; thu thập tờ giữ chỗ.

## Tiến độ

Xong. Build add-in 2024 – 2027: 0 lỗi (2024 còn 1 cảnh báo có sẵn ở `Layout/CodeRules.cs`, không thuộc việc này); test biên dịch ba nền 0 lỗi;
`test-shards.sh`: 6047 bài GREEN (net10.0). Không chạy CI. Còn lại: bổ sung mục B1 vào `cho-duyet.md` và `thu-tay.md` sau khi B1 xong.
