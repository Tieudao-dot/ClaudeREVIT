# Test độc lập vẽ shop A4 (đọc .rvt, .rfa trong thư mục dự án)

Nhánh `rvt/ve-shop-a4-kiem` (từ `rvt/ve-shop-a4` @ `97c4f56`, gộp `rvt/ve-shop` có B2). Người test chưa viết phần này.
**Chưa chạy trên Windows hay Revit thật**, mọi kiểm thử dùng Revit giả.

## Lỗi tìm được và đã sửa

| # | Mức | Lỗi | Sửa |
| --- | --- | --- | --- |
| 1 | Vừa | Trong cùng một tin, trợ lý gọi đọc lại một file Revit đã đọc thì Revit mở lại mà không hỏi (mỗi lần đứng tới 10 phút, không trần) | Mở lại thì hỏi lại; đọc tiếp phần chữ đã có thì không hỏi |
| 2 | Vừa | Dọn bản tạm sót xoá MỌI thư mục con không bị khoá trong `temp\revit-read`, kể cả thư mục lạ; thư mục gốc là lối tắt thì xoá ở đích | Chỉ xoá thư mục tên 32 chữ số hex, không phải lối tắt; gốc là lối tắt thì không dọn |
| 3 | Vừa (chưa chứng minh trên Revit) | Một lệnh đang chờ khách bấm thẻ (bơm tin nhắn) có thể bị ExternalEvent mở file chen vào | Hàng đợi mở file bỏ qua khi `MainThreadDrain.Active` |
| 4 | Vừa (chưa chứng minh) | Bộ xử lý lỗi khi mở ngầm rollback cả khi mức lỗi là None | None thì không đụng |
| 5 | Vừa | Một liên kết không đặt được "không nạp" làm bỏ cả vòng, Revit nạp hết liên kết | Đặt từng cái, ghi những cái được, vẫn báo |
| 6 | Nhẹ | Một view hay bảng lỗi làm mất cả phần | Bỏ riêng mục lỗi, ghi phần đọc thiếu |
| 7 | Nhẹ | `.rfa` vẫn đọc TransmissionData, lỗi thì báo nhầm "không bỏ nạp được liên kết" | Family không làm bước này |
| 8 | Nhẹ | Số "chữ font cũ" bị đếm hai lần ở mục quy luật đặt tên | Đếm một lần |
| 9 | Nhẹ | `BasicFileInfo`, `TransmissionData`, `OpenOptions`… không giải phóng (có thể giữ file tạm) | `using` |

## Đã rà, không thấy lỗi

- File gốc chỉ mở `FileAccess.Read`; Revit chỉ nhận đường dẫn bản tạm; `Close(false)`; một chỗ duy nhất gọi `OpenDocumentFile`; không
  Save / Sync / Transaction. File trung tâm: chỉ mở bản sao, tách (`DetachAndPreserveWorksets`), đóng workset.
- Mọi chỗ nghe sự kiện tài liệu trong Addin (HistoryHost, UndoHost, PromptHost) bỏ qua khi đang mở ngầm; SelectionHost nghe `Idling`
  (không chạy trong lúc API đang mở file); B2 không thêm chỗ nghe nào. Hộp thoại và lỗi chỉ xử lý trong lúc mở, gỡ ở `finally`,
  không bao giờ chọn đồng ý.
- Thời gian: thẻ 210 s + xem đầu file 15 s + chép 3 ph + chờ 60 s + mở 10 ph nhỏ hơn hạn Claude Code (khoảng 20 ph). Dừng trước khi
  Revit nhận thì không mở; Dừng trong lúc mở (khung chat đang đứng nên thực tế khó bấm) vẫn đóng và xoá; Revit đóng khi việc còn chờ
  thì bản tạm được xoá.
- Bộ xem đầu file: 3000 mẫu hỏng ngẫu nhiên, vòng FAT bị chặn, luồng tối đa 64 KB.
- Định dạng `BasicFileInfo`: nguồn công khai tra được (The Building Coder) chỉ xác nhận luồng UTF-16 có đời Revit; không tìm được bản
  dump có đúng nhãn `Worksharing:` / `Central Model Path:` / `Format:`. **Chưa xác minh**, checklist có bước so.

## Cấy lỗi

10 lỗi cấy, test bắt cả 10: bỏ hỏi lại, bỏ lọc tên thư mục, bỏ lọc lối tắt, bỏ xoá bản tạm, mở file gốc, không đóng, mở file đời mới,
HistoryHost không bỏ qua, không dựng cờ đang chạy lệnh, bỏ trần 5 file.

## Còn lại (không sửa)

- Mục "file liên kết" có thể gồm cả bảng keynote, bảng mã lắp ráp (cũng bị đặt không nạp trên bản tạm).
- Bản sao lưu `ten.0001.rvt` cũng được liệt kê và có thể chiếm suất 5 file khi "kiểm tra toàn bộ".
- `BasicFileInfo.Extract` ném lỗi vì file đời rất cũ hay cấu trúc mới thì báo "hỏng" (đời mới thường đã bị chặn từ bước xem đầu file).
- Cần Revit thật: mọi mục ở `docs/checklist-ve-shop-a4.md`.

## Kết quả

Build add-in Revit 2024, 2025, 2026, 2027: 0 lỗi, 0 cảnh báo. Test biên dịch ba nền: 0 lỗi. Toàn bộ test (net10.0, chia phần):
**5817 đạt, 0 trượt, GREEN**. Chưa chạy CI (theo lời dặn 24/12).
