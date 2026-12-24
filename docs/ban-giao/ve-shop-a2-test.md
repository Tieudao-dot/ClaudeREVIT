# Vẽ shop, việc A2: test độc lập

Nhánh `rvt/ve-shop-a2-kiem`, tách từ `rvt/ve-shop-a2` @ `8a99d0a`. Kết luận: **ĐẠT** phần kiểm được trên máy Linux.

## Đã kiểm

Đối chiếu từng bước của `SKILL.md` với mã: lệnh thư mục dự án, thẻ xin phép đọc, thẻ ý, cổng đọc quy tắc trước khi ghi,
`create_views`, `create_dimensions`, `tag_elements`, `renumber_elements`, `create_schedule`, `create_sheets`, `check_model`,
`list_elements`, lệnh xuất, nút thêm skill.

## Lỗi tìm được và đã sửa

| # | Lỗi | Sửa |
| --- | --- | --- |
| 1 | Thẻ ý không ghi tên nhóm, ô "Thêm vào" có thể chọn sẵn quy tắc có trước: ý của nhóm này dễ vào quy tắc nhóm khác | Bước 3: trợ lý nói thẻ nào là nhóm nào, người dùng xem ô "Thêm vào" rồi mới bấm |
| 2 | Bước 7 để hiểu là các lệnh đọc kiểm được thiếu kích thước, tag, ghi chú; thật ra không lệnh nào liệt kê chúng theo view | Nói thẳng; chỉ còn xem ảnh (hỏi trước) hoặc nhờ người dùng xem |
| 3 | `check_model` không nói chỉ soát bốn loại lỗi | Bước 7.1 nêu bốn loại |
| 4 | Quy trình đòi IFC thì skill không nhắc `export_ifc` | Bước 8.1 |
| 5 | Đặt tỷ lệ bằng tay nhưng không chờ, view có thể lên tờ theo tỷ lệ cũ | Bước 6.2 chờ đặt xong |
| 6 | Hướng dẫn và checklist ghi nút "Lưu"; nút thật là "Thêm", ô "Bật skill sau khi lưu" | Sửa chữ |
| 7 | Test bỏ qua số liệu viết trong dấu `` ` `` và số sau chữ "bước" | Siết hai biểu thức |
| 8 | Lệnh trong `Planned` đã có thật mà quên xoá thì test vẫn xanh | Thêm kiểm |

Test thêm: mỗi bước giữ câu xin phép / chờ / giới hạn; phần "Luôn giữ".

## Cấy lỗi (đều đỏ, đã phục hồi)

Số liệu trần, số trong `` ` ``, "lưới bước …", đổi tên lệnh, bỏ bước 7, bỏ chờ duyệt danh sách, bỏ cảnh báo ô "Thêm vào",
`Planned` chứa lệnh đã có, `Planned` thừa, hai dự án dùng chung quy cách, mã trộn quy tắc, mã bỏ cổng đọc quy tắc.

## Còn lại

- Chưa chạy trên Revit thật, chưa thử với Claude Code thật; kịch bản dùng Claude giả nên không chứng minh trợ lý làm đúng
  tám bước.
- Khi làm A5 (nâng `create_views`, `create_dimensions`, `tag_elements`) phải sửa bước 6.1, 6.3, 6.4: test chỉ tự báo với lệnh
  MỚI trong `Planned`, không báo khi lệnh cũ được nâng.
- Các câu chữ mới trong `SKILL.md` chờ chủ dự án duyệt cùng toàn bộ lời skill.

## Kết quả build và test

Bốn đời Revit 0 lỗi, 0 cảnh báo; bộ test biên dịch đủ ba nền; toàn bộ 5651 test đạt trên net10.0 (Linux). net48 / net8.0 chưa chạy,
chưa chạy CI.
