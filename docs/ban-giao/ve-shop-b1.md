# Bàn giao: vẽ shop, việc B1 (danh sách tờ, sổ trình duyệt, tự kiểm)

Nhánh `rvt/ve-shop-b1` (gộp A1–A9, B2; A6, A8, A9 bản đã test). **Chưa chạy trên Revit thật.**

## Đã làm

| Lệnh (gói `shop`) | Làm gì |
| --- | --- |
| `shop_sheet_list` | ghi / đổi / bỏ tờ trong danh sách tờ (số, tên, nội dung, tỷ lệ, khung tên, trạng thái, số liệu còn thiếu, việc phải kiểm), ô khung tên bắt buộc, loại phải có tag. Thẻ xác nhận liệt kê đủ từng dòng; từ chối thì không ghi |
| `shop_register` | ghi một lần trình (ngày, tờ, lần sửa lúc trình, file), một lần tư vấn trả lời (giữ mọi lần), góp ý (mã, trang, tờ, lời, đã sửa, lịch sử). Luôn qua thẻ |
| `export_shop_register` | xuất Excel: Trình duyệt, Góp ý, Trả lời, Danh sách tờ (vào thư mục xuất như mọi lệnh xuất) |
| `check_shop_sheets` | chỉ đọc: `view=check` tự kiểm; `list`, `register` đọc danh sách và sổ |

Tự kiểm: thiếu / thừa tờ so mô hình, khác tên, khác tỷ lệ, khác khung tên, số gần trùng, chỗ nhảy số, tờ trống, view ngoài khung, ô khung tên trống / không có,
view thiếu kích thước / cao độ / ghi chú, phần tử chưa tag (theo tiêu chí đã lưu), số liệu còn thiếu, góp ý chưa sửa, "đã sửa" mà tờ chưa thêm lần sửa, tờ đổi lần sửa mà
không có góp ý. Kết quả luôn kèm `not_checked`, `eyeball` và `also_run` (`check_model`, `check_3d`, `check_drawing_codes`); không bao giờ nói "đạt".

## Lưu trữ

- File riêng mỗi dự án: `%AppData%\AIchatREVIT\projects\shop\<mã dự án>.json` (định dạng phiên bản 1). Không đụng `projects.json`; dự án cũ chưa có file thì mở như cũ.
- Khoá `<file>.lock` (hai phiên Revit), ghi qua file tạm, bản trước ở `.bak`, không đi qua lối tắt, trần 2 MB (đầy thì từ chối, không tự xoá lịch sử).
- File hỏng: giữ bản ở `.hong` (đã có bản khác thì `.hong2`…, tối đa 99), lấy lại `.bak` (hay trống) và báo; lần ghi đó không đè `.bak`. File do bản mới hơn ghi hay quá 2 MB: không đọc, không ghi (sửa ở bước test, `ve-shop-b1-test.md`).
- Không ghi bản đọc được vào `<thư mục dự án>\AIchatREVIT\`: xuất Excel đã đủ, thêm một bản nữa là thêm chỗ lệch.

## Đường ghi dữ liệu dự án

`ToolContext.SaveProjectData`: cùng cổng an toàn và Xem trước như lệnh ghi, nhưng không mở Transaction và không có bước Ctrl+Z. Cổng luôn hỏi (`ConfirmationReason.ProjectData`),
không đụng bộ đếm phần tử. Không phải bước `run_steps`. Lệnh ghi (không phải xuất) phải chờ đọc quy tắc dự án như mọi lệnh ghi. Nhật ký chỉ ghi số dòng / mã lần trình
(`ToolSpec.LogArguments`), không ghi lời góp ý hay tên tờ.

## Trần chữ (dạng gọn)

Gói shop trước B1 (A5–A9): 28 155 (A6 sau test 24 093 chưa có A8). Sau B1: **32 662** (bốn lệnh B1 khoảng 4 400); cả danh sách ở file thuộc dự án **144 305 / 145 000**
(trước lần gọn: 144 751). `PackMax` nâng 30 000 → **34 000** (đã gọn mô tả B1; cắt thêm phải bỏ nghĩa ở lệnh đã làm). Lõi không đổi. **Chỉ còn khoảng 690 ký tự tới trần tổng**:
thêm lệnh nữa phải gọn hay bật nạp theo nhu cầu.

## Điều kiện xong

| Điều kiện | Kết quả |
| --- | --- |
| Sổ khớp với các lần trình của một bộ mẫu | `ShopB1Tests.EightSteps_…` (hai bộ quy tắc khác nhau, góp ý từ PDF thật qua chương trình phụ) |
| Tìm đủ lỗi cài sẵn; nói rõ mục phải xem bằng mắt | `ShopB1Tests.Check_FindsEverySeededFault_…` |

## File

`Tools.Core`: `Shop/ShopData.cs`, `Groups/ShopRegisterTools.cs`, `Groups/ShopCheckTools.cs`, `Groups/ExportShopRegisterTools.cs`, `Backend.VsB1.cs`, `ToolLimits.VsB1.cs`; sửa `Safety*.cs`,
`ToolContext.cs`, `ToolService.cs`, `ToolSpec.cs`, `ToolErrors.cs`, `Packs/ToolPacks.cs`. `Chat.Core/Projects/ShopStore.cs`. `Tools/RevitBackend.VsB1.cs`. `Addin/McpHost.cs`. Skill `ve-shop` bước 5, 6, 7, 8.
Test: `Tools/VsB1/`, `FakeRevit.VsB1.cs`. Test cũ sửa: `ToolPackTests` (lệnh chỉ ghi dữ liệu không có Transaction, đòi cổng hỏi), `StaticRulesTests` (đếm cả đường `SaveProjectData`),
`PackMax`, một câu canh bước 7 của `VeShopA2Tests` (check_shop_sheets nay biết view thiếu gì).

## Quyết định tự chọn

| # | Quyết định | Vì sao |
| --- | --- | --- |
| 1 | Thẻ xác nhận của cổng (Đồng ý / Không) để duyệt; muốn sửa thì bấm Không và nói | không thêm bảng mới trong khung chat |
| 2 | Bốn lệnh; đọc danh sách / sổ gộp vào `check_shop_sheets` | tiết kiệm chữ, đọc không cần thẻ |
| 3 | Đổi danh sách và sổ luôn hỏi, không ngưỡng | dữ liệu không hoàn tác được |
| 4 | Không có lệnh xoá lần trình hay góp ý; bỏ tờ khỏi danh sách vẫn giữ lịch sử trình | không xoá im lặng |
| 5 | Góp ý lưu cả trang và lời; lời / trang khác bản đã ghi thì thẻ cảnh báo | mã GY- của ghi chú giống hệt đổi khi xoá bớt |
| 6 | Số nhảy chỉ báo khi cách nhau tối đa năm | tránh báo ồn khi quy tắc chia loạt |
| 7 | Tiêu chí kiểm lưu cùng danh sách (từ quy tắc, khách duyệt), không ghi cứng | theo kế hoạch |
| 8 | Ô khung tên tìm ở tờ, khung tên rồi thông tin dự án | đúng nơi `place_on_sheet` ghi |

## Con số / câu chữ chờ chủ dự án duyệt

| Số / câu | Ở đâu | Người dùng thấy gì |
| --- | --- | --- |
| 200 tờ, 60 tờ mỗi lần, 200 lần trình, 500 góp ý mỗi lần (60 mỗi lần gọi), 20 ô khung tên, 10 mục thiếu, 100 file, 200 / 500 ký tự, 60 lỗi liệt kê, 10 lần trình và 60 góp ý khi xem, 2 MB | `ToolLimits.VsB1.cs` | lỗi nhắc chia lần gọi; đầy thì không ghi |
| Tên lệnh: "Danh sách tờ", "Sổ trình duyệt", "Tự kiểm bản vẽ shop", "Xuất sổ trình duyệt" | `Groups/` | dòng trạng thái |
| Thẻ: "AIchatREVIT muốn ghi vào sổ của dự án: …" + "Đây là dữ liệu dự án lưu trên máy này (không đổi mô hình Revit, Ctrl+Z không hoàn tác được). Muốn sửa dòng nào thì bấm Không rồi nói cho mình. Bạn có đồng ý ghi không?" | `SafetyTexts.cs` | cửa sổ xác nhận |
| Trạng thái "chưa vẽ / đang vẽ / xong", kết quả "đang chờ / duyệt / duyệt có góp ý / trả lại", cột Excel | `ShopData.cs`, `ExportShopRegisterTools.cs` | thẻ, Excel |
| `PackMax` 34 000 | `ToolListSnapshotTests.cs` | không thấy |

## Chưa làm / chưa kiểm

- Chưa chạy Revit thật: đếm kích thước / cao độ / ghi chú theo view, khung tên và view ngoài khung (dung sai khoảng 3 mm), `LookupParameter` theo tên ô (ngôn ngữ Revit).
- Số kích thước chỉ đếm có hay không, không biết đủ hay đúng; view phụ thuộc / chú giải / bảng / 3D không kiểm kích thước, ghi chú, tag.
- File đã xuất do trợ lý đưa tên; add-in chỉ nhìn tên trong thư mục xuất của dự án (không thấy thì ghi rõ), không kiểm nội dung. Sửa hai lần song song hai cửa sổ Revit: ghi theo khoá, mỗi thay đổi áp lên bản mới nhất.
- Gỡ dự án khỏi danh sách rồi tạo lại: dự án mới trống; dữ liệu cũ vẫn nằm ở `projects\shop\<mã cũ>.json`, chưa có cách nối lại trong add-in.

## Cách test

`dotnet test … --filter "FullyQualifiedName~VsB1|FullyQualifiedName~VsB2|FullyQualifiedName~VeShopA2"`; toàn bộ bằng `test-shards.sh`.

## Tiến độ

- Mã, test, skill, tài liệu: xong. Chưa có bước test độc lập.
- 24/12/2026, sau khi gộp `rvt/ve-shop` @ c582c6a (A6, A8 đã vào) và `rvt/ve-shop-a9-kiem`: build add-in bốn đời 0 lỗi, 0 cảnh báo; biên dịch test ba nền 0 lỗi;
  `test-shards.sh` GREEN, 6 034 bài (net10.0). Chưa chạy CI.
- Sau đó gộp tiếp `rvt/ve-shop` @ c36a021 (A9, CI ba máy, sửa nhỏ): bốn đời 0 lỗi, biên dịch test ba nền 0 lỗi, `test-shards.sh` GREEN 6 056 bài. Gói shop 32 662, tổng 144 305 / 145 000.
