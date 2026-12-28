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

## Đổi file sau khi gửi tin (thẻ "ghi vào file này?")

| # | Làm | Phải thấy |
| --- | --- | --- |
| 9 | Ở A gõ "tạo tầng cao 15 m", Gửi rồi đổi **ngay** sang view của B | Cửa sổ thẻ nêu đã đổi sang file B, lúc gửi ở file A; chưa file nào đổi |
| 10 | Bấm **Không** | Không file nào có tầng mới; trong lượt đó không hỏi lại |
| 11 | Ở A làm lại mục 9, bấm **Ghi vào file này** | Tầng tạo ở B |
| 12 | Làm lại mục 9, đổi sang một view khác của A, hoặc mở thêm file mà vẫn đứng ở A | Không có thẻ |
| 13 | Đóng hết file, gửi một câu nhờ vẽ, rồi mở B trong lúc trợ lý đang trả lời | Không có thẻ "đã đổi file" |
| 14 | Ở A gõ việc dài, trong lúc trợ lý chạy gõ thêm "tạo tầng cao 18 m" rồi bấm **Gửi sau**, đổi sang B trước khi tin đó tự đi | Lượt sau hiện thẻ, nêu file A |

Ở mục 4, nếu bạn đổi file trước khi trợ lý kịp gọi lệnh thì sẽ thấy thẻ ở mục 9; bấm Không, kết quả vẫn là không file nào đổi.

Nếu ở mục 2 hay 3 Revit không cho đổi file khi thẻ đang mở thì ghi lại như vậy. Nếu mục 6 báo đổi file thì báo ngay.
