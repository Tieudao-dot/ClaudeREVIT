# Feedback của chủ dự án và kế hoạch sửa

Thread "Feedback" giữ file này, trên nhánh `rvt/feedback` (chỉ tài liệu). Quy tắc chung: `CLAUDE.md`.

## Cách làm

- Chủ dự án gõ feedback vào thread Feedback. Mỗi feedback ghi **nguyên văn** kèm ngày, đánh số F1, F2…, rồi lên kế hoạch.
- **Chỉ sửa mã khi chủ dự án báo sửa** (ví dụ "sửa F2", "sửa hết").
- Khi được báo sửa: báo luồng chính mục và vùng mã sẽ đụng, chờ nhánh xuất phát; nhánh `rvt/fb-<việc>` và nhánh test
  kết thúc bằng `-test`; agent viết và agent test khác nhau.
- Repo đang công khai: không đưa ảnh chụp, file `.rvt`, dữ liệu dự án thật hay thông tin cá nhân vào file này.

## Trạng thái

`mới ghi` → `đã lên plan` → `chờ chủ dự án báo sửa` → `đang sửa` → `đã sửa` (kèm nhánh, commit, CI); hoặc `không làm`.

## Bảng theo dõi

| Số | Ngày | Tóm tắt | Trạng thái | Nhánh / commit / CI |
| --- | --- | --- | --- | --- |
| (chưa có) | | | | |

## Chi tiết từng mục

Mẫu cho mỗi mục:

### F<số> — <tên ngắn> (<ngày>) — <trạng thái>

- **Nguyên văn:** "…"
- **Hiểu là:** … (điểm đã hỏi lại và câu trả lời)
- **Chỗ liên quan trong mã:** nhánh, commit, file, dòng
- **Cách sửa đề xuất:** …
- **Rủi ro:** thấp / vừa / cao, vì …
- **Quy trình:** gọn / đầy đủ
- **Câu chữ, con số chờ duyệt:** …
- **Đụng việc đang chạy:** …
- **Thử tay trên Revit:** bấm gì, gõ gì, phải thấy gì
