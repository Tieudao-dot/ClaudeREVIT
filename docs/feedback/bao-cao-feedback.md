# Báo cáo thread Feedback (22/12/2026, chốt lúc 20:15 UTC)

## Đã làm

F1, F2 (ảnh và Word), F3, F4, F6 đã sửa. Tất cả nằm trên một nhánh: `rvt/fb-dinh-kem-test` @ `3e596a4`, CI
`51155493659` xanh (4607/4607 trên ba nền, thử cài đạt). Chưa gộp `main`, chưa đóng bộ cài cho khách.

| Mục | Khách thấy gì |
| --- | --- |
| F1 | Thẻ hỏi, thẻ kế hoạch, thông báo mở ở cửa sổ nhỏ riêng; ô nhập không bị đẩy mất. Thẻ Hoàn tác vẫn ở khung chat |
| F3 | Dừng chờ trả lời thì có cửa sổ, tiếng báo, nháy biểu tượng (tắt tiếng được). Có báo cáo những điều trợ lý tự chọn |
| F4 | Lời chào chỉ hiện lần đầu; bỏ thẻ "Bắt đầu" và vài dòng tin; thẻ skill mới còn một dòng |
| F2 | Đính kèm ảnh, Word (nút, kéo thả, Ctrl+V), tối đa 5 file. PDF chưa làm |
| F6 | Cuộc chat dài được Claude Code tự nén, khung chat báo một dòng |
| Vá thêm | `@đường-dẫn` trong tin không còn đọc được file trên máy; file Word dựng để phá không còn làm sập Revit (lỗi này có cả ở đường thêm skill từ Word) |

F5 (mất chat khi mở lại file) do thread lịch sử làm, không nằm trong nhánh này.

## Cần chủ dự án quyết

1. **Ba test canh đã nới** để làm đính kèm (không test nào bị bỏ hay tắt; agent test đã siết hẹp): thuộc tính lượt gửi có
   thêm file đính kèm; thêm hộp chọn file của Windows; cho mã hoá ảnh khách tự đính kèm. Đề xuất: đồng ý.
2. **Máy khách tự tắt việc nén trong cài đặt Claude Code:** add-in có bật lại cho khung chat của mình không? Đề xuất: có;
   phải đổi một test đang khoá nội dung cài đặt phiên.
3. **Thẻ "Bản này chưa nối máy chủ quản lý thiết bị"** trên bản thử vẫn hiện mỗi phiên tới khi bấm "Đã hiểu": giữ hay bỏ?
   Đề xuất: giữ.

## Chữ và số chờ duyệt, quyết định tự chọn

Ở mục "Câu chữ, con số chờ chủ dự án duyệt" và "Quyết định tự chọn" của: `docs/ban-giao/fb-cua-so.md`,
`fb-cua-so-test.md`, `fb-bot-thong-bao.md`, `fb-dinh-kem.md`, `fb-tu-nen.md` (nhánh nêu trên).

## Chưa kiểm được

- Chưa chạy trên Revit thật và Claude Code thật. Quan trọng nhất là **gửi ảnh**: cách gửi mới chỉ suy từ tài liệu; tin
  không có ảnh giữ nguyên như cũ.
- Cửa sổ thẻ, dán và kéo thả file, ảnh giao diện của cửa sổ đính kèm: chưa ai xem trên máy thật.
- Sự kiện nén của Claude Code thật chưa thấy tận mắt.

## Còn lại

- F2 phần PDF (chờ việc thư mục dự án).
- Bước gộp với thư mục dự án và lịch sử trò chuyện: hai nhánh đó sửa cùng lớp hỏi xác nhận (ghi chú ở
  `fb-cua-so-test.md`).
- Vài hạn chế nhẹ của đính kèm: `docs/ban-giao/fb-dinh-kem-test.md`.
- Test thiết bị chập chờn đã biết và ba test đo theo thời gian đỏ một lần trên CI (không sửa).

## Checklist thử tay

`docs/checklist-fb-chan-file-mention.md`, `-fb-cua-so.md`, `-fb-bot-thong-bao.md`, `-fb-dinh-kem.md`, `-fb-tu-nen.md`.
