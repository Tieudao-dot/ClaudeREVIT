# Bàn giao: test độc lập việc B2 (gói lệnh, nạp theo nhu cầu)

Nhánh `rvt/ve-shop-b2-kiem`, tách từ `rvt/ve-shop-b2` @ `b3afe0f`. Chưa chạy trên Revit thật, chưa thử với Claude Code thật.

## Lỗi tìm được và đã sửa
| # | Lỗi | Sửa |
| --- | --- | --- |
| 1 | Khách đổi sang file Revit khác lúc lệnh gói đang chờ Revit thì lệnh chạy trên file kia | so dấu file (`ProjectSession.FileStamp`) trước khi chạy; khác thì từ chối |
| 2 | Điều kiện của một gói ném lỗi thì mọi gói tắt | chỉ gói đó tắt |
| 3 | Gói khai lệnh phá (ngoài `run_steps`) được nhận | từ chối lúc dựng |
| 4 | Lệnh `export_…` khai làm bước `run_steps` được: lượt chạy thử ghi file thật | từ chối lúc dựng |
| 5 | Hai gói trùng tên loại phần tử: lọt lúc dựng, nổ lúc gọi | kiểm chung một lần |
| 6 | Lệnh gói trùng tên `ask_user` / `read_skill` sẽ che mất lệnh kia | lớp gói từ chối |
| 7 | Loại phần tử của gói đánh số theo phòng không đọc được phòng ở lớp Revit | `ToolPacks.AsksRoom` (1 dòng ở `RevitBackend.M1`) |

## API gói
Không đổi chữ ký nào của `ToolPack`, `PackStep`, `ToolPackRegistry`, `PackContext`. Thêm: `ToolService.PackFileStamp`, `ProjectSession.FileStamp`, `ToolPacks.AsksRoom`.
Siết thêm (gói hợp lệ không bị ảnh hưởng): các mục 3, 4, 5, 6 ở trên.

## Đã kiểm
- Người không dùng dự án: `tools/list` và lời dặn chỉ đổi khi gói có lệnh (hiện chưa có), bằng cấu trúc và test danh sách từng ký tự.
  Khi A5… thêm lệnh, lời dặn server của MỌI người dùng thêm câu "ask the user to create or choose a project" (chủ ý: kế hoạch yêu cầu đề nghị tạo dự án).
- Số đo: lõi + Skill + hỏi đáp 108 638 (trần 110 000, còn 1 362; không phải 2 700 như bàn giao B2); file thuộc dự án 111 006, đúng là đã quá
  110 000 từ trước; trần 110 000 áp cho phần ngoài dự án. Test nay giữ cả ba trần (110 000 / 30 000 / 145 000) và lời dặn 4 096.
- Cấy lỗi: 8 trên 9 lỗi cấy bị test bắt; lỗi còn lại (bỏ lối tắt "không gói nào bật") cho cùng kết quả nên không bắt được.
- Build bốn đời 0 lỗi; biên dịch test ba nền 0 lỗi; `test-shards.sh` GREEN, 5693 test (net10.0).

## Còn lại (không sửa)
- Gỡ file khỏi dự án (không đổi file) lúc lệnh gói đang chờ: lệnh vẫn chạy (xét lại cần đọc đĩa trên luồng chính).
- Lệnh lõi ghi cũng không xét lại file khi khách đổi file lúc chờ (có từ trước B2; luật "đọc quy tắc" xét trước khi xếp hàng).
- Mô tả lệnh không tự nêu loại phần tử của gói: gói nêu trong `guidance`.

## Quyết định tự chọn
| # | Quyết định | Vì sao |
| --- | --- | --- |
| 1 | Chỉ từ chối khi đổi file với lệnh gói và `run_steps` có bước gói | không đổi hành vi lệnh lõi |
| 2 | Câu từ chối đổi file là tiếng Anh cho trợ lý | như các câu từ chối khác |
