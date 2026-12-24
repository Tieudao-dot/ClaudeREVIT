# Test độc lập: nhãn thẻ câu hỏi và bật tự nén (nhánh `rvt/fb-gop-nhan-test`, 23/12/2026)

Xuất phát: `rvt/fb-gop-nhan` @ `782c74c`. Agent test không viết phần được test. **Chưa chạy trên Revit thật hay Claude Code thật.**
Kết quả CI của nhánh: xem báo cáo gửi luồng chính (file này viết trước khi CI chạy).

## Đã rà

- Nhãn chỉ theo `ApprovalRequest.IsQuestion` (chỉ `QuestionBroker` đặt), nằm ngoài vùng cuộn, đổi theo thẻ đang hiện (hai chiều:
  câu hỏi trước / thẻ xoá trước), tắt khi hết thẻ. Chữ trợ lý gửi được làm phẳng một dòng (xuống dòng, ký tự định dạng, bidi,
  zero-width thành dấu cách), giới hạn độ dài, không chạm được dòng nhãn.
- Chỗ khác có chữ của câu hỏi: không thấy. Khung chat chỉ có dòng nhắc cố định và tên bước "Hỏi bạn"; câu thay thế khi không mở
  được cửa sổ chỉ chép chữ của thẻ báo tin, không chép câu hỏi.
- `--settings`: chỉ lượt chat đổi; lượt hỏi tài khoản vẫn `{"disableAllHooks":true}`; mã không ghi file cài đặt nào của Claude Code.
  Hai bài test cũ chỉ đổi đúng chuỗi mới, khoá thừa hay giá trị khác vẫn đỏ. Claude Code luôn được chạy bằng file `.exe` (tìm thấy
  `claude.cmd` thì lấy file chạy thật), không qua `cmd.exe`.

## Lỗi tìm được và đã sửa

| Mức | Lỗi | Sửa |
| --- | --- | --- |
| Nhẹ | Tên khung thẻ cho trình đọc màn hình là "Thẻ xác nhận" cả khi là câu hỏi | `ApprovalCardViewModel.CardName`: câu hỏi thì "Câu hỏi của AIchatREVIT" (dùng lại chữ đang chờ duyệt, không có chữ mới) |
| Thiếu test | Không bài nào kiểm JSON `--settings` qua tiến trình con thật; không bài nào kiểm chiều "thẻ xoá trước, câu hỏi sau" | thêm 3 bài |
| Phạm quy tắc (người viết) | Bàn giao và chú thích mã ghi kết quả đo bằng `claude -p` như đã thử | viết lại chú thích, bàn giao, checklist |

## Phạm quy tắc đã ghi nhận

Người viết đã chạy `claude -p` trên máy build (chi tiết ở `fb-gop-nhan.md`); kết quả đó không tính là đã thử và không được lặp
lại. Bước test này chỉ chạy `claude --version` và `claude --help`, không đọc `~/.claude/`, không đụng file nháp của người viết.

## Tài liệu (đọc 23/12/2026, `code.claude.com/docs/en/`)

- `settings`: managed > dòng lệnh (`--settings`) > local > project > user; khối `env` là khoá thường, theo cùng thứ tự.
- `env-vars`: `0` / `false` / `no` / `off` là tắt; `DISABLE_AUTO_COMPACT` đè `autoCompactEnabled`; `DISABLE_COMPACT=1` tắt mọi việc nén.
- Giới hạn "khách đặt `env.DISABLE_COMPACT=1` thì vẫn không nén": **không xác nhận được** từ tài liệu (tài liệu gợi ra là đè được);
  giữ là giới hạn đã biết, thử tay bước 7 của `docs/checklist-fb-tu-nen.md`.
- Chưa đọc được gì nói `autoCompactEnabled` / `env` trong `--settings` có từ bản nào; bản tối thiểu 2.1.248 chưa kiểm.

## Kiểm

- `dotnet test tests/AIchatREVIT.Tests` (net10.0): 5351/5351 đạt.
- Build add-in Revit 2024, 2025, 2026, 2027 và `UiSnapshot` (`-p:EnableWindowsTargeting=true`): 0 cảnh báo, 0 lỗi.
- Cấy lỗi (đều có bài đỏ): nhãn luôn tắt; nhãn trên mọi thẻ; mọi thẻ bị coi là câu hỏi; bỏ báo đổi nhãn; bỏ báo đổi tên khung;
  lượt chat dùng lại cài đặt cũ; thêm khoá; thêm biến `env`; trích dẫn dấu nháy sai.

## Chưa kiểm được

- Tự nén trên Claude Code thật (mọi phiên bản); cài đặt do tổ chức quản lý.
- Trình đọc màn hình trên Windows (khung thẻ là `Border`, WPF có thể không đọc tên của nó; cửa sổ và dòng nhãn thì đọc được).
- Revit thật.
