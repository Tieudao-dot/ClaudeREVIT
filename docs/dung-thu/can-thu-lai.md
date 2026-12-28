# Cần thử lại trên Revit 2024 thật, lượt 2

**Kết luận: lượt 1 (25/12/2026, bản `c489f53`) có 10 lỗi đạt. Lượt này chỉ thử S5 vừa sửa gốc, S12, và phần lượt 1 chưa kiểm hết.** File này viết để
thread Dùng thử đọc từ GitHub và làm theo được ngay. Cài bản này lên máy chủ dự án phải được chủ dự án đồng ý trong thread Dùng thử.

## Bản cần cài

Bản thử **26.12.8**, bộ cài `AIchatREVIT-Setup-26.12.8-thu.exe`. File và cách tải ở thread Lưu trữ bộ cài. Có gì mới, phần nào chưa thử: `docs/ban-giao/ban-26-12-8.md`.

1. Đóng Revit. Chép `%AppData%\AIchatREVIT\` và `%LocalAppData%\AIchatREVIT\history\` ra chỗ khác.
2. Lượt 1 từng chép tay add-in vào `%AppData%\Autodesk\Revit\Addins\2024\`: bộ cài ghi đè đúng chỗ đó, không cần xoá trước. Bản dự phòng chép tay thì để
   NGOÀI thư mục `Addins`, không thì Revit nạp hai bản.
3. Chạy bộ cài (Windows cảnh báo vì file chưa ký số), chọn Revit 2024.
4. Mở Revit, vào Cài đặt > Kiểm tra hệ thống: phiên bản phải là `26.12.8+5121076b…`.

## Cách thử

- Chỉ thử trên **bản sao** của dự án. Không gửi file `.rvt`, ảnh hay cả file nhật ký ra ngoài máy; chỉ chép câu lỗi và các dòng cần.
- Nhật ký ở `%LocalAppData%\AIchatREVIT\logs\`: `commands.log`, `errors.log` (chỉ có khi từng gặp lỗi bất ngờ).

| Thứ tự | Mã | Làm gì | Phải thấy | Ghi lại |
| --- | --- | --- | --- | --- |
| 1 | **S5** | Như lượt 1: 21 lệnh `delete_elements` liên tiếp, mỗi lệnh một tường, gọi lệnh sau ngay khi thẻ trước vừa đóng; xen kẽ Đồng ý và Không | Đủ 21 thẻ, không thẻ nào tự mất. Trong `commands.log` không dòng nào `WindowClosedExternally` | Số thẻ, số tự mất, thời gian từng thẻ. Thẻ nào tự mất: lớp và kích thước cửa sổ chủ của nó |
| 2 | S5 | Lặp lại 2 thẻ khi khung chat đang đóng (bản `c489f53` đã đạt), 5 thẻ khi Revit thu nhỏ rồi mở lại, và 5 thẻ khi Revit ở màn hình phụ (nếu có) | Thẻ hiện, đứng trên cửa sổ Revit, chờ bấm; không bấm thì mô hình không đổi. Đang có thẻ mà chuyển sang ứng dụng khác thì thẻ KHÔNG đè lên ứng dụng đó (đè lên nghĩa là add-in không lấy được cửa sổ Revit) | Mã trong cột "thẻ:"; thẻ có đè lên ứng dụng khác không |
| 3 | S5 | Mở cửa sổ soạn skill và hộp chọn thư mục dự án | Mở đúng trên cửa sổ Revit, đóng bình thường, Revit vẫn bấm được | Có khác thường không |
| 4 | N1 | `copy_elements` tường có 2 cửa, `to_level` tầng khác; lặp lại bằng `dy_mm` | Kết quả có `also_copied_with_them`: `count` 2, loại cửa, `level` là tầng mới (với `dy_mm` là tầng cũ) | Cả mục đó. Với `to_level` mà `level` vẫn là tầng cũ thì bảng thống kê cửa sẽ sai tầng: ghi lại để sửa tiếp |
| 5 | Ctrl+Z | 16 lệnh đã đạt ở bản `c489f53`. Chỉ còn: `create_roof`, `create_type`, `create_material`, `set_parameters_by_filter`; sau mỗi lệnh bấm Ctrl+Z **một** lần | Mất hết đúng phần lệnh đó tạo hay sửa | Lệnh nào cần hơn một lần |
| 6 | S12 | Nếu có lệnh nào trả câu lỗi lạ của Revit: Cài đặt > Kiểm tra hệ thống > Xuất gói báo lỗi | Có `chan-doan-loi.txt`; không đường dẫn thư mục người dùng, không tên file dự án | Loại lỗi và tên hàm. Không gặp lỗi lạ thì ghi "chưa gặp", không cố tạo lỗi |

## Lượt 1 đã xong (25/12/2026, thread Dùng thử báo)

ĐẠT: S1, S2, S3, S4, S6, S7, S8, S9, S10, S11, nút "Không" trên thẻ. Chi tiết: bảng trạng thái và mục N1–N3 trong `selftest-26-12-6.md`.
