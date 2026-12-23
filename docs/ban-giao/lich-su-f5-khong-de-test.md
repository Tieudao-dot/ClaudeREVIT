# Test độc lập: "file hỏng không đè bản giữ còn đọc được" (commit `5cf0c7c`)

Nhánh `rvt/tmda-gop-23-12b-test`, tách từ `5cf0c7c`. **Chưa chạy trên Windows hay Revit thật; chưa đẩy, chưa có CI.**

**Kết quả: ĐẠT** sau khi sửa hai lỗi dưới đây.

## Lỗi tìm được và đã sửa

| Mức | Lỗi | Sửa |
|---|---|---|
| Vừa | Câu "Trên máy bạn vẫn còn một bản cũ hơn." hiện cả khi bản giữ là rác, rỗng hay chỉ có câu của trợ lý (file byte trống, file hỏng một phần không có câu của khách) | Chỉ hiện khi bản giữ còn quý (`HasWorthyCopy`); bản giữ đang bị khoá thì dùng câu cũ, vẫn lưu chat bình thường |
| Nhẹ | Cùng câu đó hiện khi file của dự án khác hỏng một phần còn câu của khách, dù chat tiếp là file đó được cất đè lên bản cũ | Ca này dùng câu cũ |
| Nhẹ | File chỉ có byte trống không còn được dọn, nên mỗi lần mở lại báo "bị hỏng" tới khi khách chat | Dọn như trước (không có gì để mất) |

Luật giữ / không giữ không đổi.

## Test cũ đổi

| Test | Đổi | Lý do |
|---|---|---|
| `HistoryLossTests.AnEmptyFile_DoesNotReplaceTheCopyAlreadyKept` | câu mới → câu `HistoryDamaged` (trở về đúng nội dung ở `8c7d63b`) | bản giữ trong bài này là rác |

Test mới: `LichSuF5Tests.KhongDeDocLap.cs`.

## Đã kiểm

- Chín dạng file hỏng (rác, cắt cụt, 0 byte, byte trống, byte NUL, quá 16 MB, sai cấu trúc, hỏng một phần, hỏng một phần mang
  mã file khác) qua mở, gõ, đổi file, hai cửa sổ, tắt / bật "Lưu lịch sử", đóng file, thoát: bản giữ nguyên byte và giờ sửa.
- Save As đè lên file hỏng; hai nút xoá lớn; dọn bản giữ quá 30 ngày; bản giữ bị khoá.
- Cấy 12 lỗi vào `ChatHistoryStore` trong bản sao riêng: test bắt cả 12.
- Thử ngẫu nhiên 30000 hạt, chín bài: cả chín đạt (chạy trên mã đã sửa).
- `dotnet test` net10: 5384/5384; `-p:AllTestFrameworks=true`: 0 lỗi, 123 cảnh báo (bằng `8c7d63b`); add-in 2024 đến 2027: 0 lỗi, 0 cảnh báo; máy chủ: 164/164.

## Còn lại (mức thấp, chưa sửa)

- Tắt "Lưu lịch sử" khi file hỏng còn nằm nguyên chỗ, chat, "Cuộc mới", rồi xoá cuộc vừa cất: báo "chưa xoá được vì lịch sử
  đang bận" tới khi file được ghi đè hoặc bấm một trong hai nút xoá lớn. Không mất và không sót gì của cuộc đó trên đĩa.
- Khách chưa chat thì câu báo "bị hỏng" lặp lại mỗi lần mở Revit, tới khi chat hoặc bản giữ quá 30 ngày.
- Bản giữ đã quá 30 ngày nhưng chưa tới lượt dọn vẫn được tính là còn quý: file hỏng mới bị ghi đè, rồi bản giữ bị dọn.
- Bản giữ lớn hơn 16 MB (chính nó là file quá cỡ được cất trước đó) coi như không đọc được, bị file hỏng mới thay.

## Chưa kiểm được

Khoá file và chép đè trên Windows, net48 / net8 (chỉ biên dịch), Revit thật, hai cửa sổ Revit thật.
