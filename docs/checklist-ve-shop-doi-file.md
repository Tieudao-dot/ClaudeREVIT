# Thử tay: chặn lệnh ghi khi đổi file (Revit 2024)

Chuẩn bị: hai dự án mới từ mẫu mặc định, mở cả hai trong một Revit (gọi là A và B). Chưa lưu file nào.

| # | Làm | Phải thấy |
| --- | --- | --- |
| 1 | Ở file A, gõ "vẽ một bức tường dài 5 m ở Level 1" | Tường có ở A, như trước |
| 2 | Ở A, gõ "vẽ 60 đoạn tường song song cách nhau 1 m". Khi thẻ xác nhận hiện, đổi sang view của B rồi bấm Đồng ý | Không file nào có tường mới; trợ lý báo bạn đã đổi file và hỏi làm ở file nào |
| 3 | Ở A, gõ "xoá bức tường vừa vẽ", đổi sang B khi thẻ đang mở, bấm Đồng ý | Tường ở A còn nguyên |
| 4 | Mở cửa sổ soạn lệnh Door (để Revit bận), ở khung chat gõ "tạo tầng cao 12 m", đổi sang B rồi thoát lệnh trong vòng 60 giây (nếu làm được) | Không file nào có tầng mới |
| 5 | Ở A (chưa lưu), gõ "vẽ 60 đoạn tường…" rồi KHÔNG đổi file, bấm Đồng ý | Tường vẽ vào A |
| 6 | Lưu A lần đầu, gõ "tạo tầng cao 9 m"; "Lưu thành" tên khác, gõ "tạo tầng cao 12 m" | Cả hai đều chạy, không báo đổi file |
| 7 | Làm lại mục 2, đổi sang B rồi đổi về A trước khi bấm Đồng ý | Tường vẽ vào A |
| 8 | Mở `%LocalAppData%\AIchatREVIT\logs\commands.log` sau mục 2 | Dòng lệnh ghi là từ chối |

Nếu ở mục 2 hay 3 Revit không cho đổi file khi thẻ đang mở thì ghi lại như vậy. Nếu mục 6 báo đổi file thì báo ngay.
