# Bàn giao — test quản lý thiết bị mức 1 (bước 17)

Bước 17 của chuỗi cloud, agent test (chưa viết phần nào của bước 15, 16). Nhánh `rvt/qltb-test`, tách từ tip bước 16
`1d7a570` + gộp quy tắc `60869e5` (HEAD lúc nhận việc `7d36410`). Việc: test phần B (add-in), C (bộ cài) cùng phần A (máy
chủ) đã gộp; rà độc lập ba việc thêm của bước 15 (`list_elements`, ngưỡng hỏi lại cộng dồn mỗi lượt, `move_elements` /
`copy_elements`).

## Tiến độ

| Mốc | Trạng thái |
| --- | --- |
| Đọc tài liệu, chạy test gốc (1180/1180 .NET, 122/122 Node) | Xong |
| Rà mã thiết bị (Device, Chat.Core/Device, DeviceHost, bộ cài, hướng dẫn) | Xong |
| Sửa: đọc thân trả lời có giới hạn và hết giờ; tự hỏi máy chủ chỉ sau khi khách đồng ý; file trạng thái hồi lại sau lỗi ghi; cổng ngưỡng xét-và-cộng trong một khoá | Đã sửa mã, đang viết test |
| Test thử phá bổ sung | Đang làm |
| Cấy lỗi | Chưa |
| Build bốn đời, toàn bộ test, đẩy, CI | Chưa |

Bị ngắt thì: đọc bảng trên, `git status` / `git log` nhánh này, làm tiếp mốc dở.
