# Câu chữ của đợt sửa lỗi dùng thử S1–S12 (đã duyệt 24/12/2026)

**Đã duyệt 24/12/2026** (chủ dự án bấm ở luồng chính): A1–A3 "Duyệt"; B1–B12 giữ như đề xuất. Đổi câu nào sau này thì phải duyệt lại.

Kết luận: chỉ có ba dòng tiếng Việt khách có thể đọc trực tiếp (nhóm A). Phần còn lại là tiếng Anh cho trợ lý đọc; trợ lý
có thể thuật lại cho khách bằng tiếng Việt. Không có con số mới nào khách gặp.

## A. Tiếng Việt, khách đọc được

| # | Hiện ở đâu | Chữ mới | Lỗi |
| --- | --- | --- | --- |
| A1 | File `doc-toi.txt` trong gói báo lỗi | "Nếu có lỗi bất ngờ: thêm chẩn đoán lỗi (giờ, tên lệnh, phiên bản, loại lỗi và chỗ xảy ra trong mã; không có câu báo lỗi hay tham số lệnh)." Tên file trong gói: `chan-doan-loi.txt` | S12 |
| A2 | Dòng đầu file `logs\errors.log` | "# Chẩn đoán lỗi bất ngờ của AIchatREVIT: …" (đủ câu ở `ErrorLogFile.Header`) | S12 |
| A3 | Nhật ký lệnh `commands.log`, gói báo lỗi | Kết quả "Chưa hỏi được người dùng" và cột "thẻ: \<mã lý do\>" | S5 |

## B. Tiếng Anh cho trợ lý

| # | Lệnh | Khi nào | Ý của câu mới | Lỗi |
| --- | --- | --- | --- | --- |
| B1 | mọi lệnh có thẻ hỏi | Thẻ không hỏi được, lần đầu | Chưa đổi gì, khách KHÔNG từ chối, được gọi lại một lần; hụt nữa thì báo khách | S5 |
| B2 | như trên | Hụt lần hai | Không thử lại, báo khách thẻ xác nhận không hoạt động | S5 |
| B3 | `create_room_layout`, `run_steps`… | Tạo nhiều hơn kế hoạch | Thêm " New elements by category: Walls 4, Floors 1, …" | S4 |
| B4 | `copy_elements` | Bản sao lệch cao độ sau khi gắn tầng | Đã hoàn tác, gợi ý chép bằng `dz_mm` | S3 |
| B5 | `delete_elements`, `run_steps` | Có phần tử không xoá riêng được, biết trước | Nêu id, loại, phần tử chủ; chưa xoá gì, chưa hỏi khách | S8 |
| B6 | như trên | Revit chỉ từ chối lúc xoá | Đã hoàn tác, chưa xoá gì; gợi ý tìm phần tử nào hoặc xoá phần tử chủ | S8 |
| B7 | `set_parameters_by_filter`, `find_elements` | Trùng tên thông số thật sự không rõ | "at least one of them is a shared, project or family parameter, not built into Revit" | S6 |
| B8 | `create_rooms` auto | Có vùng diện tích 0 | Số vùng bị bỏ (`skipped_not_enclosed`), dặn báo khách | S9 |
| B9 | như trên | Mọi vùng đều diện tích 0 | Không tạo được phòng nào, đã hoàn tác | S9 |
| B10 | `create_stairs` | `railings: false` | Mô tả lệnh; số lan can đã gỡ (`railings_removed`); câu báo khi không gỡ được | S10 |
| B11 | `create_material` | Mô tả lệnh | Ví dụ "\<Solid fill\>", dấu \< \> không bắt buộc | S11 |
| B12 | `create_stairs` | Revit từ chối gỡ lan can | "Could not remove the railings Revit made for the stairs: Revit refused to delete them." (cầu thang vẫn được tạo) | S10 |

### Thêm 25/12/2026 (tiếng Anh cho trợ lý): luồng chính chọn giữ như đề xuất

| # | Lệnh | Khi nào | Câu mới | Lỗi |
| --- | --- | --- | --- | --- |
| B13 | `copy_elements` | Có phần tử được chép kèm (cửa trên tường) | Mục `also_copied_with_them`: loại, tầng, số lượng | N1 |
| B14 | `copy_elements` | Đã chép xong nhưng không đọc được phần chép kèm | "The copy succeeded, but what came along with the copied elements could not be read; use list_elements to check." | N1 |

Nguyên văn từng câu: mục "Chờ chủ dự án duyệt" trong `docs/ban-giao/fb-dung-thu-s5.md`, `-s12.md`, `-s234.md`, `-s6789.md`,
`-s10-s11.md`.
