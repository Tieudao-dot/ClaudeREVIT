# Bàn giao TM2 test độc lập: đọc PDF và nhận font cũ

Nhánh `rvt/tmda-2-pdf-test`, tách từ `0772337`. Chưa chạy trên Windows thật của khách hay Revit thật.

## Đã sửa

| Lỗi | Khách gặp gì | Sửa |
| --- | --- | --- |
| Chữ trong PDF có dòng `## Trang 7` giống hệt tiêu đề trang add-in chèn | Trợ lý có thể ghi sai số trang khi trích | Add-in thêm `\` trước dấu `#` của dòng như vậy (`PdfHelperOutput`); chữ khác giữ nguyên |
| Trần chữ tính khác nhau: chương trình phụ đếm chữ của trang, add-in đếm cả tiêu đề "Trang n" | PDF sát trần 20 triệu ký tự bị báo "không đọc được" | Add-in đếm chữ của trang như chương trình phụ |

## Test thêm

`tests/AIchatREVIT.Tests/Projects/ProjectPdfReviewTests.cs`: tiêu đề giả, trần chữ, trạng thái của các dấu trang, ngưỡng
font cũ trong PDF, font khai trong Word, đúng 20 MB / quá 20 MB, tiến trình treo / in vô hạn / đóng stdin sớm (chạy bằng
`/bin/sh`, không chạy trên Windows), mã thoát khác 0, số đã duyệt, chỉ chương trình đọc PDF có trần bộ nhớ, và
`MemoryCap_IsReallyEnforcedOnWindows` (chỉ có tác dụng trên Windows: trần 40 MB thì file 20 MB phải hỏng).

Cấy 19 lỗi vào phần mới: 17 bị bắt ngay; font khai trong Word chưa có test (đã thêm, đã bắt); bỏ chuẩn hoá NFC trong
chương trình phụ không đổi kết quả vì add-in chuẩn hoá lại (tương đương).

## Đã phá mà không thấy lỗi

- PDF thật từ ReportLab, Chrome, LibreOffice: tiếng Việt đủ dấu; mã hoá RC4 40/128, AES 128/256 (không mật khẩu mở thì đọc
  được, có thì báo mật khẩu); object stream + xref stream; `/Count` khai sai (thiếu, thừa, âm, 2 tỉ); trang xoay 90/180/270
  kiểu bản in CAD; trang trắng / chỉ nét xen kẽ; 5 000 trang (4,9 giây, 219 MB); BOM đứng trước `%PDF`.
- 3 000 bản PDF bị làm hỏng ngẫu nhiên: 2 203 đọc, 772 báo hỏng, 22 báo mật khẩu, 3 sập (tràn ngăn xếp hai lần, hết bộ
  nhớ một lần) đều là mã thoát khác 0; không treo, không đầu ra sai định dạng.
- Phiên bản assembly trong gói net48 khớp mọi tham chiếu, không cần binding redirect.
- `check-package.ps1` trên `out/` thật: đạt; `.exe`, `.bat`, `.ps1` đặt chỗ khác (kể cả sâu hơn trong `pdf\`) đều bị từ chối.
- LICENSE, NOTICES của PdfPig và LICENSE của dotnet/maintenance-packages khớp nguyên văn bản ở đúng commit ghi trong gói.

## Số đo bộ nhận font cũ (mẫu tự viết của bước test)

| Mẫu | Không khai font | Có khai font |
| --- | --- | --- |
| Văn 3 dòng và bảng 5 dòng (TCVN3 / VNI) | 19/19, 19/19 | 19/19, 19/19 |
| Ba tiêu đề chữ hoa (TCVN3 / VNI) | 7/8, 8/8 | 8/8, 8/8 |
| Một dòng văn (TCVN3 / VNI) | 15/15, 14/15 | 15/15, 15/15 |
| Một hàng bảng (TCVN3 / VNI) | 13/15, 6/15 | 14/15, 13/15 |
| Một tiêu đề chữ hoa (TCVN3 / VNI) | 4/10, 6/10 | 7/10, 10/10 |
| Một câu ngắn 2–4 tiếng (TCVN3 / VNI) | 14/25, 5/25 | 18/25, 17/25 |
| Tổng TCVN3 / VNI | 88/110, 58/92 | 99/110, 82/92 |
| Báo nhầm (Việt NFC, NFD, chữ hoa, ngoại ngữ, ký hiệu, mã thép, đường dẫn, công thức, không dấu) | 0/227 | 0/227 |

## Chờ chủ dự án quyết

1. **Vài đoạn font cũ trong file tốt bị lọt** (trái mục 16.1 "không đọc cả file"). File 60 dòng tốt, chèn N dòng font cũ,
   10 vị trí: TCVN3 N=1, 2, 3, 4, 8 bắt được 0, 0, 1, 7, 10; VNI bắt được 0, 0, 6, 8, 10. Đề xuất: xét thêm từng dòng
   (cần từ 4 tiếng nghi, 2 dấu hiệu mạnh, 60% tiếng ngoài ASCII là nghi). Thử nháp: 120/120, báo nhầm vẫn 0/227. Chưa đưa vào.
2. **Chữ dọc / xoay trong bản vẽ** ra mỗi tiếng một dòng; PDF in từ LibreOffice còn bị cắt giữa tiếng và giữa số
   (`+3,` / `600`). Thử kiểu CAD (ReportLab) thì số và tiếng còn nguyên. Đề xuất: giữ, thử bản vẽ thật rồi quyết.

## Kiểm đã chạy (cloud, Linux)

- Xoá `obj` / `bin` / `out`, build add-in 2024–2027: 0 cảnh báo, 0 lỗi. Biên dịch test ba nền: 0 lỗi, không cảnh báo ở file TM2.
- `dotnet test` net10.0: 4462/4462.
- CI lần 1, `dd4040a` (run 51027188352): **đỏ**. net10.0 4462/4462; net48 4460/4461; net8.0 4459/4461. Mọi test PDF, font
  cũ đạt trên cả ba nền, chạy bản `.exe` net48 thật (kể cả trần bộ nhớ). Test đỏ đều ngoài phần TM2:
  `LvGopChatTests.ClearHistory_WithoutAPromptSurface_DeletesNothing` (net48, net8.0: đọc lịch sử ra `Unreadable`) và
  `TextBatcherTests.TimerFlushes_WithoutMoreInput` (net8.0, test hẹn giờ, đã từng ghi ở `tmda-1.md`). Chưa sửa, chưa chạy
  lại. Chưa loại trừ được việc test nặng mới thêm làm máy CI bận hơn.
- Vì test đỏ nên bước **biên dịch bộ cài chưa chạy**: chưa kiểm cú pháp `.iss` bằng ISCC, chưa đo kích thước bộ cài, chưa
  thử cài / gỡ.

## Chưa kiểm được

Hộp báo sập của Windows, Job Object "tắt khi đóng" lúc Revit sập, SmartScreen / diệt virus, PDF và font cũ thật của khách
(gồm tên font `.Vn…` đúng như phần mềm thật ghi vào PDF).
