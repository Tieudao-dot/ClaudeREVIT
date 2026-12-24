# Bàn giao: test độc lập vẽ shop B1

Nhánh `rvt/ve-shop-b1-kiem` (từ `rvt/ve-shop-b1`). **Chưa chạy trên Revit thật, chưa chạy CI.**

## Lỗi tìm được và đã sửa

| # | Lỗi | Sửa |
| --- | --- | --- |
| 1 | File chính hỏng: lần ghi kế đưa file hỏng đè lên `.bak` còn tốt | lần ghi đó không đụng `.bak` |
| 2 | Đã có `.hong` khác: sổ kẹt, khách phải tự dời | giữ `.hong2`, `.hong3`…; không đè bản nào; cả `.bak` hỏng cũng được giữ |
| 3 | File quá 2 MB coi là hỏng, không giữ bản nào, hai lần ghi sau là mất | không đọc, không ghi, không đụng |
| 4 | Byte không phải UTF-8 bị thay ký tự rồi ghi đè; file có BOM bị coi là hỏng | đọc chặt (hỏng thì giữ bản); bỏ BOM |
| 5 | Tạo file khoá trước khi kiểm lối tắt | kiểm trước |
| 6 | Gỡ dự án / gắn file sang dự án khác lúc thẻ mở: vẫn ghi vào dự án cũ | kiểm lại sau thẻ, khác thì không ghi |
| 7 | Tờ giữ chỗ bị kiểm như tờ thường; hỏi đích danh tờ ngoài danh sách thì ra "không thấy gì"; loại tag không biết, góp ý "đã sửa" không xác định được tờ bị bỏ qua im lặng | `placeholder_sheet`, `not_in_sheet_list`, ghi vào `not_checked` |
| 8 | "Số gần trùng" báo sai cho `1.1` và `11`, `1.10` và `110` | giữ ranh giới giữa hai nhóm số |
| 9 | Danh sách / sổ lớn hay chi tiết lỗi dài: lệnh đọc lỗi "quá dài" | cắt theo phần chữ, nêu số còn lại |
| 10 | Tên file trình do trợ lý đưa, có thể là đường dẫn, không đối chiếu | chỉ giữ tên, đối chiếu thư mục xuất, `files_not_found` |
| 11 | Nhật ký ghi nguyên chuỗi `reply.result` sai | chỉ ghi giá trị hợp lệ |
| 12 | (đọc mã) Tờ có hai khung tên: view trong khung thứ hai bị báo ngoài khung | ngoài MỌI khung mới báo (chưa thử Revit) |

Gọn mô tả bốn lệnh B1.

## Đã soát, không đổi

- `projects.json` không đổi; `shop\` là thư mục mới, bản 26.12.6 không liệt kê hay xoá nó (theo đọc mã). Bộ cài không có `[UninstallDelete]` / `[InstallDelete]`.
- Cổng `SaveProjectData`: luôn hỏi, xem trước chặn, không Transaction; không nằm trong `run_steps`.
- Ba test cũ bị B1 sửa: `ToolPackTests` và `StaticRulesTests` không nới (đổi đường kiểm, vẫn đòi cổng hỏi, chỉ một file được gọi `SaveProjectData`); câu canh bước 7 đổi theo lời skill mới, vẫn đòi không tuyên bố đạt.
- Excel: ô chữ inline, không công thức; `PackMax` 34 000 đã nêu ở bảng chờ duyệt.

## Test

`Tools/VsB1/ShopB1AttackTests.cs` (hỏng nhiều lần, `.bak`, quá cỡ, khoá, file tạm sót, gỡ / tạo lại dự án, ngẫu nhiên có mô hình đối chiếu, đổi dự án lúc thẻ mở, file đã xuất, Excel chữ độc, tờ sạch, mục chưa kiểm, sổ lớn).
Đổi một điều mong đợi của `ShopB1Tests.Store_…`: đã có `.hong` khác thì nay giữ `.hong2` và ghi được (trước đòi từ chối), theo yêu cầu bước test.
Cấy 8 lỗi, test bắt đủ cả 8.

## Chưa kiểm được / giới hạn

- Revit thật (đếm kích thước, khung tên, `LookupParameter`, tờ giữ chỗ); khoá file trên Windows; đĩa đầy thật (chỉ đọc mã: ghi qua file tạm, lỗi thì đích không đổi).
- Test cài / gỡ (`test-installer.ps1`) không kiểm riêng `projects\shop\`; cần PowerShell trên Windows.
- Hai cửa sổ Revit: thẻ dựng trên bản đọc trước khi bấm; thay đổi áp lên bản mới nhất.
