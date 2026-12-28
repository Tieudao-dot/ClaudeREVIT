# Bàn giao: test độc lập việc A5 (bản vẽ 2D)

Nhánh `rvt/ve-shop-a5-kiem` (tách từ `rvt/ve-shop-a5` @ `7483bb8`). **Chưa chạy trên Revit thật.** Kết quả: ĐẠT phần build và test trên máy
Linux; lớp Revit mới chỉ được đối chiếu với tài liệu trong gói `Nice3point.Revit.Api` (bản 2024) và biên dịch bốn đời.

## Lỗi tìm được, đã sửa

| # | Lỗi | Sửa |
| --- | --- | --- |
| 1 | Cao độ và kích thước mặt đứng lấy tham chiếu từ `GetInstanceGeometry`; tài liệu nói tham chiếu trong bản sao đó không dùng để ghi kích thước được (dầm, cột, mọi family) | dùng `GetSymbolGeometry` kèm phép biến đổi (`VsA5Face.cs`) |
| 2 | Điểm ghi cao độ không nằm trên mặt thì lặng lẽ dời tới giữa mặt | chỉ dời theo phương nhìn (mặt cắt, mặt đứng); không trúng thì báo lỗi |
| 3 | Ghi chú nhiều dòng gửi LF; `TextNote.Create` chỉ ngắt dòng bằng CR | đổi sang CR |
| 4 | Callout trên mặt bằng trần / diện tích: Revit không cho loại Detail | từ chối trước, gợi ý mặt bằng sàn; lớp Revit kiểm thêm |
| 5 | `create_views` không kiểm loại mẫu view (Revit mới từ chối giữa chừng) | kiểm trước khi ghi |
| 6 | `GetReferences` và `TextPosition` có thể null: cả lệnh hỏng với lỗi lạ | kiểm null |
| 7 | Vùng cắt view bị xoay tính từ hai góc: có thể bẹp | tính bốn góc; `CropBox` null thì báo lỗi |
| 8 | Tường xiên, trục xiên / cong bị bỏ im lặng; cột xoay làm hỏng cả lệnh; trục đã ẩn vẫn được ghi | bỏ riêng từng phần, ghi trong `note` (kèm id tường xiên) và trong câu lỗi |
| 9 | Đổi tên tờ trùng tên tờ khác bị từ chối (Revit cho trùng) | chỉ cấm trùng với view |
| 10 | Tag quá dày vẫn chồng mà không nói | ghi số tag còn chồng |
| 11 | Family chi tiết vừa `Activate` chưa `Regenerate`; Revit từ chối tạo kích thước / cao độ / mặt đứng thì câu lỗi không có gợi ý | thêm |
| 12 | Câu "gói shop chưa có lệnh" lỗi thời | sửa ở README, tong-quan, checklist và bàn giao B2 |

## Test thêm

`tests/AIchatREVIT.Tests/Tools/VsA5/ShopViewCheckTests.cs` (có test tĩnh giữ luật API mà Revit giả không kiểm được, và thử tường góc ngẫu nhiên).
Cấy 6 lỗi (CR, chuỗi đè nhau, mất ghi chú phần bỏ, bỏ đối chiếu số đo, bỏ kiểm khoá mẫu, bỏ kiểm loại mẫu): test đều đỏ, đã phục hồi.

## Đã soát, không thấy lỗi

Mọi lệnh ghi qua `ToolContext.Write` (một Transaction, xem trước và ngưỡng đi cùng cổng chung), `run_steps` chỉ nhận lệnh ghi không phá,
đổi file giữa chừng được B2 chặn, hai test cũ bị sửa không nới điều kiểm (Nc3: ca "kind sai" đổi sang `drafting`; Nc4: chỉ thêm một file
được gọi `NewDimension`), tham số cũ của `create_views`, `create_dimensions`, `tag_elements` giữ nguyên hành vi, số mặc định đều ghi đè được.

## Kết quả

Build Revit 2024, 2025, 2026, 2027: 0 lỗi. Test biên dịch ba nền: 0 lỗi. `test-shards.sh`: 5 811 test GREEN (net10.0).

## Chưa kiểm được (chỉ Revit thật)

- Tham chiếu từ hình của loại family (mục 16 checklist) có thể cần đổi qua chuỗi tham chiếu ổn định.
- Mép cửa trái / phải, tim cột, tim tường trong mặt cắt, mặt phẳng nét chi tiết trên mặt bằng, xoay dấu mặt đứng, mẫu view khoá tham số nào.
- Mặt bằng xoay: toạ độ vẫn theo trục dự án; chuỗi kích thước không theo hướng view.
