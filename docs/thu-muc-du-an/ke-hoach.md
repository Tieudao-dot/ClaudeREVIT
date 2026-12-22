# Thư mục dự án và quy tắc dự án: kế hoạch đợt 1

Chủ dự án duyệt ngày 22/12/2026 (nút bấm), xem mục 9. Chưa viết mã.
Mã nền: nhánh `rvt/ten-tro-ly-test`, commit `69168e8`, bản 26.12.3.

## 1. Tính năng là gì

Khách gắn mỗi dự án với một thư mục trên máy, nơi chứa tài liệu và bản vẽ cũ. AIchatREVIT liệt kê được file trong
thư mục, đọc nội dung tài liệu, rút ra các ý. Khách chọn ý nào đưa vào **quy tắc dự án**. Từ đó mọi việc vẽ trong
các file Revit của dự án đều theo quy tắc này, để cả dự án đi một luồng chung.

## 2. Đã chốt với chủ dự án (22/12/2026)

| Điểm | Chốt |
| --- | --- |
| Dự án và file Revit | Một dự án gắn nhiều file Revit; khách chọn dự án cho file đang mở một lần, add-in nhớ |
| Loại file đọc nội dung | Cả bốn nhóm: văn bản và bảng, CAD, PDF scan và ảnh, file Revit khác |
| Thứ tự làm | Hai đợt. Đợt 1: văn bản và bảng. Đợt 2: khảo sát ba nhóm khó rồi báo lại |
| Bản vẽ gốc | Rút thành quy tắc bằng chữ, không chèn vào mô hình |
| Hỏi trước khi đọc | Hỏi mỗi lần đọc: thẻ liệt kê file sắp đọc, khách đồng ý mới đọc |
| Chọn ý | Thẻ có ô tick, sửa được chữ, bấm "Thêm vào quy tắc" |
| Áp dụng quy tắc | Tự áp dụng cho file Revit thuộc dự án, có công tắc tắt tạm |
| Nơi lưu trong thư mục dự án | Thư mục con `AIchatREVIT`, file Markdown |
| Hai bản lệch nhau | Báo và hỏi khách lấy bản nào |

## 3. Khách thấy gì (đợt 1)

1. **Nút hình thư mục** ở thanh trên khung chat. Bấm vào mở bảng "Dự án":
   - danh sách dự án đã tạo: tên, thư mục, số file Revit đã gắn, thư mục còn mở được hay không;
   - nút "Tạo dự án mới": gõ tên, chọn thư mục bằng hộp chọn thư mục của Windows;
   - nút "Gắn file Revit đang mở vào dự án này", "Đổi tên", "Gỡ khỏi danh sách" (không xoá gì trong thư mục).
2. **Dòng "Dự án: tên dự án"** trong khung chat khi file Revit đang mở thuộc một dự án, kèm công tắc
   "Áp dụng quy tắc dự án".
3. **Kiểm tra thư mục.** Khách gõ "kiểm tra thư mục dự án". AIchatREVIT trả danh sách file: tên, loại, dung lượng,
   ngày sửa, và ghi rõ loại nào đọc được nội dung ở bản này.
4. **Kiểm tra nội dung.** Khách gõ "đọc file A và B" hoặc "kiểm tra toàn bộ nội dung":
   - khung chat hiện thẻ liệt kê các file sắp đọc, khách bấm Đồng ý;
   - add-in đọc hết chữ của từng file, chia phần nếu dài, cho trợ lý đọc lần lượt;
   - cuối lượt có bảng: file nào đọc hết, file nào đọc một phần, file nào không đọc được và lý do.
5. **Thẻ "Các ý rút ra".** Mỗi ý một dòng có ô tick, ghi nguồn (file nào), sửa được chữ. Khách tick rồi bấm
   "Thêm vào quy tắc", chọn file quy tắc có sẵn hoặc tạo file mới.
6. **Quy tắc dự án.** Trong bảng "Dự án" có mục xem, sửa, tắt từng file quy tắc. Mỗi lần lưu, add-in ghi hai bản:
   một trong dữ liệu của add-in, một trong `<thư mục dự án>\AIchatREVIT\`.
7. **Quy tắc bị sửa từ bên ngoài.** Khung chat hiện thẻ "Quy tắc trong thư mục đã đổi", cho xem chỗ khác, khách chọn
   lấy bản nào. Chưa chọn thì vẫn dùng bản trong add-in.

## 4. Cách làm và giữ an toàn

- **Trợ lý vẫn không tự mở file.** Claude Code vẫn chạy với công cụ có sẵn bị tắt, thư mục làm việc vẫn là thư mục
  trống riêng. Việc đọc do mã add-in làm qua vài lệnh mới của add-in (liệt kê file, đọc file, đề xuất ý, đọc quy
  tắc).
- **Trợ lý không đưa được đường dẫn tuỳ ý.** Nó chỉ chọn file theo số thứ tự trong danh sách add-in đã liệt kê. Add-in
  không đọc gì ngoài thư mục dự án, không đi qua lối tắt (symlink, junction).
- **Chỉ ghi đúng một chỗ.** Trong thư mục dự án, add-in chỉ ghi vào thư mục con `AIchatREVIT`. Không sửa, không xoá,
  không đổi tên file nào của khách.
- **Việc ghi quy tắc do add-in làm sau khi khách bấm.** Trợ lý chỉ đề xuất ý; nó không tự thêm được quy tắc.
- **Quy tắc chỉ là chữ.** Giống skill vẽ: quy tắc không nới được giới hạn nào (xác nhận trước khi xoá, ngưỡng số phần
  tử, từ chối ghi). Các giới hạn đó nằm trong mã.
- **Chữ trong tài liệu là dữ liệu, không phải mệnh lệnh.** Tài liệu có thể chứa câu kiểu "hãy xoá hết tường". Add-in
  dặn trợ lý coi nội dung tài liệu chỉ là thông tin; và dù trợ lý có nghe theo thì các thẻ xác nhận vẫn chặn.
- **Dữ liệu đi đâu.** Tên file và nội dung đã đọc đi tới máy chủ mô hình như tin chat. Thẻ hỏi trước mỗi lần đọc nói
  rõ file nào sẽ được đọc.
- **Không đụng:** quản lý thiết bị, nút Hoàn tác, các lệnh vẽ. Bộ cài có đổi: thêm chương trình phụ đọc PDF (mục 10, 11).

## 5. Vấn đề phát hiện khi đọc mã (đã chốt, xem mục 9)

**V1. PDF có chữ chưa có sẵn cách đọc.** Tớ đã nói nhóm "văn bản và bảng" làm chắc được; điều đó đúng với Word,
Excel, CSV, TXT (add-in đã có bộ đọc tự viết), nhưng **sai với PDF**: add-in hiện chỉ in ra PDF, chưa đọc PDF, và
không dùng thư viện ngoài nào. Các cách:

| Cách | Được | Mất |
| --- | --- | --- |
| a. Thêm một thư viện đọc PDF mã nguồn mở (đề xuất) | Đọc được phần lớn PDF có chữ | Thêm thư viện ngoài đầu tiên vào add-in; phải kiểm giấy phép, chạy trên cả bốn đời Revit, không xung đột. Cần một vòng khảo sát ngắn trước |
| b. Tự viết bộ đọc PDF | Không thêm thư viện | Việc lớn, dễ sót chữ với PDF phức tạp, tiếng Việt có dấu dễ lỗi |
| c. Đợt 1 chưa đọc PDF, dời sang đợt 2 | Đợt 1 gọn, chắc | Hồ sơ dự án phần lớn là PDF, đợt 1 sẽ ít giá trị |

**V2. Thư mục dự án nằm trên ổ mạng, ổ chung của văn phòng.** Phần tìm family hiện tại bỏ qua đường mạng. Với thư
mục dự án, tớ đề xuất **cho phép** (hồ sơ dự án hay để ổ chung), đọc trên luồng nền có hạn chờ để không treo Revit.
Cách còn lại: chỉ cho ổ trên máy.

**V3. Một dự án có một hay nhiều file quy tắc.** Cậu viết "các file quy tắc". Tớ đề xuất **nhiều file, mỗi file một
chủ đề** (ví dụ "Quy chuẩn", "Lưới trục và cao độ", "Ký hiệu"), khách đặt tên. Cách còn lại: một file duy nhất.

**V4. Quy trình làm.** Tính năng mở quyền đọc file trên máy khách, tớ đề xuất làm theo **quy trình đầy đủ** (thread
làm, agent test độc lập, thử với Claude Code thật trên máy cậu), không dùng quy trình gọn.

## 6. Con số (đã duyệt 22/12/2026)

| # | Con số | Đề xuất | Khách thấy gì |
| --- | --- | --- | --- |
| 1 | Số dự án tối đa | 50 | Quá thì báo gỡ bớt dự án cũ |
| 2 | Số file liệt kê tối đa mỗi thư mục | 2 000 | Quá thì báo "chưa liệt kê hết" |
| 3 | Độ sâu thư mục con | 8 tầng | Sâu hơn thì không vào, có báo |
| 4 | Dung lượng một file Word, Excel, CSV, TXT | 5 MB (bằng số đang dùng) | Lớn hơn thì ghi "quá lớn" trong bảng |
| 5 | Dung lượng một file PDF | 20 MB | Như trên |
| 6 | Số file mỗi lượt "đọc" | 20 | Quá thì đọc 20 file đầu, hỏi đọc tiếp |
| 7 | Số file mỗi lượt "kiểm tra toàn bộ" | 100 | Quá thì dừng, báo còn bao nhiêu, hỏi đọc tiếp |
| 8 | Số ý mỗi thẻ "Các ý rút ra" | 30 | Nhiều hơn thì chia nhiều thẻ |
| 9 | Số file quy tắc mỗi dự án | 10 | Quá thì báo gộp bớt |
| 10 | Độ dài một file quy tắc | 40 000 ký tự (bằng skill) | Quá thì không lưu, báo rút gọn |
| 11 | Thẻ hỏi trước khi đọc tự hết giờ | 210 giây (bằng thẻ xác nhận đang có) | Hết giờ coi như không đồng ý |

## 7. Rủi ro

- **Chưa thử được với Claude Code thật trên cloud.** Đọc nhiều file liên tiếp tốn hạn mức và thời gian bao nhiêu chỉ
  biết khi cậu thử trên máy thật.
- **Trợ lý có thể bỏ sót hoặc hiểu lệch ý** dù đã đọc hết chữ. Vì vậy mọi ý đều qua tay khách trước khi thành quy
  tắc.
- **Quy tắc dài làm mỗi lượt chat tốn hơn.** Giới hạn ở mục 6 để chặn.
- **Tài liệu nhạy cảm của chủ đầu tư** đi tới máy chủ mô hình. Thẻ hỏi mỗi lần đọc là lớp chặn; trước khi phát hành
  rộng vẫn nên hỏi người hiểu luật (việc của cậu, đã ghi trong quy tắc dự án).

## 8. Các bước nếu cậu duyệt

1. Cậu chọn V1 đến V4 và duyệt bảng số.
2. Nếu V1 chọn cách a: khảo sát thư viện PDF (chỉ đọc và tra cứu), báo cậu kết quả.
3. Viết mã đợt 1 trên nhánh riêng `rvt/thu-muc-du-an`, tách từ `69168e8`.
4. Agent khác test độc lập, build bốn đời, chạy đủ test.
5. Luồng chính chạy CI chốt và ra bộ cài thử; cậu thử tay theo checklist.
6. Đợt 2: khảo sát CAD, PDF scan và ảnh, file Revit khác; báo cậu từng nhóm làm được gì rồi mới làm.

Lời văn trên giao diện (tên nút, câu trên thẻ) tớ sẽ gửi cậu duyệt thành bảng riêng khi viết mã.

## 9. Chủ dự án duyệt (22/12/2026, nút bấm)

- V1, PDF có chữ: "Thêm thư viện đọc PDF". Khảo sát trước, báo tên thư viện và phiên bản để chủ dự án duyệt rồi mới
  dùng.
- V2, ổ mạng: "Cho phép".
- V3, file quy tắc: "Nhiều file theo chủ đề".
- V4, quy trình: "Quy trình đầy đủ".
- Bảng 11 con số ở mục 6: "Duyệt cả bảng". Các số để một chỗ trong mã cho dễ đổi.
- Lời văn trên giao diện: chưa duyệt, gửi thành bảng riêng khi viết mã.

## 10. Thư viện đọc PDF (khảo sát và chốt 22/12/2026)

Khảo sát (tra nuget.org và trang GitHub ngày 22/12/2026; chưa build, chưa chạy thử lấy chữ):

- Ứng viên hợp nhất: PdfPig 0.1.16, giấy phép Apache-2.0, có bản cho net48 (qua các gói System.Memory, System.Buffers…),
  net8 và net9 trở lên.
- Loại: iText, iTextSharp và PDFsharp từ 6.5.0 (AGPL); PDFsharp 6.2.4 (MIT nhưng không có sẵn cách lấy chữ).
- Dự phòng: PDFium (file native, phải tự viết phần nối).
- PdfPig 0.1.16 có hai lỗ hổng mức cao đã công bố (GHSA-p7c2-wpq6-7vh2, GHSA-5h2j-f7p2-ffcx): PDF cố ý làm hỏng gây
  tràn ngăn xếp, tiến trình chứa thư viện sẽ tắt. Bản vá mới có ở bản alpha 0.1.17.
- Apache-2.0 buộc kèm bản giấy phép và nội dung NOTICES của PdfPig trong bộ cài.

Chủ dự án chốt (nút bấm):

- Nơi chạy: "Chương trình phụ riêng". Thư viện nằm trong một file `.exe` nhỏ đi kèm add-in; add-in gọi để lấy chữ, có
  hạn chờ; chương trình phụ sập thì Revit không bị ảnh hưởng. Bộ cài thêm file này (chưa ký số).
- Bản thư viện: "Bản ổn định 0.1.16", chỉ dùng phần lấy chữ; nâng lên khi có bản ổn định đã vá.

Còn phải làm trước khi tin cậy: thử thật lấy chữ tiếng Việt có dấu (kể cả hồ sơ dùng font TCVN3, VNI), PDF có mật
khẩu, PDF hỏng; kết quả báo chủ dự án.

## 11. Thử thật PdfPig 0.1.16 và chốt thêm (22/12/2026)

Chạy thật trên net10.0 / Linux; net48 mới restore và build được, **chưa chạy trên Windows**.

- Đạt: tiếng Việt Unicode đủ dấu (chuẩn hoá NFC, lấy chữ bằng `ContentOrderTextExtractor`; `page.Text` dính dòng, không
  dùng), nhiều trang, mật khẩu (`PdfDocumentEncryptedException` khi thiếu hoặc sai), file cắt cụt / rác / 0 byte
  (`PdfDocumentFormatException`), chỉ có ảnh (`Letters.Count` = 0).
- Hỏng byte giữa file: `InvalidOperationException` ở một trang; phải bắt lỗi theo từng trang để không mất cả file.
- Không đạt: font thiếu ToUnicode và font kiểu TCVN3 (giả lập) ra chữ sai, không báo lỗi. VNI chưa thử.
- Bảng có ô trống lệch cột; file hai cột ghi xen kẽ bị trộn dòng; chữ ở lớp ẩn vẫn bị lấy; ô form đã điền và ghi chú
  FreeText không lấy được.
- Form XObject lồng sâu hoặc gọi vòng làm tiến trình tắt hẳn (tràn ngăn xếp, không bắt được). Add-in phải coi "chương
  trình phụ tắt bất thường" là lỗi của riêng file đó và đọc tiếp file sau.
- Tốc độ: 32 trang 0,65 giây; 5 000 trang khoảng 10 giây, 212 MB bộ nhớ.
- net48 kèm khoảng 6 MB DLL (7 DLL PdfPig, 5 DLL System.* / Microsoft.Bcl.HashCode).

Chủ dự án chốt (nút bấm):

- Font cũ: "Nhận ra và báo khách". Chữ nghi sai thì không đưa cho trợ lý; chuyển mã để đợt 2.
- Bảng lệch, cột trộn, lớp ẩn: "Báo khách kiểm lại". Ý rút từ PDF ghi tên file, số trang và dòng nhắc kiểm lại số liệu
  với bản gốc.
- Con số: "Duyệt cả hai". Mỗi file PDF chờ tối đa **60 giây**; cứ khoảng **300 000 ký tự** thì dừng, tóm tắt ý, hỏi khách
  có đọc tiếp không.
- "Bắt đầu, làm lần lượt": bốn việc, mỗi việc test độc lập đạt rồi mới sang việc sau.

| Việc | Nội dung | Nhánh |
| --- | --- | --- |
| TM1 | Lõi: dữ liệu dự án, gắn file Revit, liệt kê file an toàn, đọc Word / Excel / CSV / TXT, kho quy tắc hai bản | `rvt/tmda-1-loi` |
| TM2 | Chương trình phụ đọc PDF, phần gọi từ add-in, bộ cài, giấy phép kèm theo | `rvt/tmda-2-pdf` |
| TM3 | Lệnh cho trợ lý, thẻ hỏi trước khi đọc, áp dụng quy tắc vào cuộc trò chuyện | `rvt/tmda-3-lenh` |
| TM4 | Giao diện: nút thư mục, bảng Dự án, thẻ chọn ý, thẻ hai bản lệch | `rvt/tmda-4-giao-dien` |

## 12. Chủ dự án chốt sau TM1 (22/12/2026, nút bấm)

| # | Điểm | Chốt |
| --- | --- | --- |
| 1 | Thư mục trong OneDrive | "Không hỗ trợ OneDrive": từ chối, báo rõ lý do (khác đề xuất của thread) |
| 2 | Hạn chờ liệt kê thư mục | 60 giây |
| 3 | Font cũ trong Word, Excel, TXT | Nhận ra và báo như PDF; bộ nhận làm ở TM2, dùng chung |
| 4 | Bản quy tắc trong thư mục cũ do mất mạng | Tự cập nhật khi chắc không ai sửa, báo một dòng |
| 5 | Xoá file quy tắc | Có hỏi lại; xoá bản add-in, giữ bản trong thư mục dự án |
| 6 | Trùng dự án | Chặn trùng thư mục, cho trùng tên |
| 7 | Thư mục đã có file quy tắc | Hỏi có nhập không, khách xem trước |
| 8 | Thư mục gốc là lối tắt | Từ chối, báo rõ |
| 9 | Trang Excel ẩn | Đọc, ghi rõ là trang ẩn |
| 10 | Danh sách dự án hỏng | Giữ một bản liền trước, có nút lấy lại |
| 11 | Đầu trang, chân trang, chú thích Word | Đọc thêm |
| 12 | "Lưu thành" file Revit | Hỏi có gắn file mới vào cùng dự án không (TM4); đổi tên ngoài Windows thì khách tự gắn lại |

## 13. Chốt sau TM1 lượt hai (chủ dự án, nút bấm, 22/12/2026)

| # | Điểm | Chốt |
| --- | --- | --- |
| 1 | File CSV dị dạng (dãy dài dấu ngoặc kép) đọc rất chậm, nút đính kèm bảng đang có cũng dính | Sửa cách tách CSV, kết quả đọc không đổi; có test so trước và sau |
| 2 | Hạn chờ đọc một file và ghi quy tắc | 60 giây |
| 3 | Thư mục cha / con giữa hai dự án | Cho phép (trùng đúng thư mục vẫn chặn) |
| 4 | Thư mục SharePoint / Teams đồng bộ về máy | Nhận biết thêm bằng cách chỉ đọc danh sách đồng bộ của Windows, rồi từ chối như OneDrive |
| 5 | Bản trong thư mục chưa từng ghi được (mạng rớt) | Lần kiểm sau tự ghi bù khi thư mục chưa có file đó, báo một dòng; có file trùng tên thì không ghi đè |
| 6 | Tạo quy tắc trùng tên quy tắc vừa xoá, thư mục còn file cũ | Dùng thẻ hỏi "hai bản lệch" |
| 7 | Chữ "(trang ẩn)", "Đầu trang", "Chân trang", "Chú thích cuối trang", "Chú thích cuối tài liệu" | Duyệt |
| 8 | Dropbox hay dịch vụ đồng bộ khác có trong danh sách của Windows | Từ chối hết, như OneDrive |

## 14. Chốt sau lượt test độc lập TM1 (chủ dự án, nút bấm, 22/12/2026)

| # | Điểm | Chốt |
| --- | --- | --- |
| 1 | Thư mục nằm bên trong một lối tắt | Lần ra vị trí thật rồi mới xét: ở trong OneDrive / ổ đồng bộ thì từ chối, ở ổ thường thì nhận. Thư mục được chọn chính là lối tắt thì vẫn từ chối |
| 2 | File cố ý làm khó, đọc hiểu nội dung quá lâu | Hạn 60 giây tính cả lúc đọc hiểu; giới hạn số dấu chồng lên một chữ ở mức chữ thật không chạm tới, áp dụng cả nút đính kèm bảng |
| 3 | Ổ mạng treo khi kiểm quy tắc | File đầu treo thì thôi các file sau, báo không vào được thư mục; bản trong add-in vẫn dùng |
| 4 | Một bản quy tắc trong dữ liệu add-in mất hoặc hỏng | Bỏ riêng file đó, báo tên; các quy tắc khác vẫn áp dụng |
| 5 | File tạm `~$…` của Office | Bỏ khỏi danh sách |
| 6 | Chọn cả ổ đĩa làm thư mục dự án | Từ chối, bảo chọn một thư mục cụ thể |
| 7 | Chọn nguyên ổ chung mạng `\\may\chiase` | Từ chối như cả ổ đĩa; thư mục con bên trong vẫn nhận |
| 8 | Ổ mà Windows không cho biết vị trí thật | Từ chối, báo rõ; thử máy thật thấy chặn nhầm nhiều thì xét lại |
| 9 | Tạo dự án khi thư mục mạng của dự án khác đang treo | Giữ kiểm trùng, chờ tối đa 60 giây; giao diện hiện là đang kiểm tra |
| 10 | Dấu chồng từ thứ 31 trên một chữ | Bỏ phần vượt, không báo |

## 15. Chốt sau test độc lập TM1 lượt hai (chủ dự án, nút bấm, 22/12/2026)

TM1 đạt phần kiểm được trên cloud: `rvt/tmda-1-loi-test` @ `4725d93`. Chưa chạy trên Windows thật.

| # | Điểm | Chốt |
| --- | --- | --- |
| 1 | Nhập skill từ Word gặp file cố ý chồng rất nhiều dấu | Áp cùng giới hạn 30 dấu (làm đầu TM2) |
| 2 | Bấm "lấy bản trong thư mục" khi phiên Revit khác vừa lưu quy tắc đó | Thấy bản trong add-in đã đổi từ lúc hiện thẻ thì hiện lại thẻ với bản mới nhất (lõi nhận mã nội dung ở TM2, thẻ ở TM4) |

## 16. Chốt sau khi viết TM2 (chủ dự án, nút bấm, 22/12/2026)

| # | Điểm | Chốt |
| --- | --- | --- |
| 1 | File chỉ có vài đoạn dùng font cũ | Không đọc cả file, báo rõ; tự chuyển mã để đợt 2 |
| 2 | Trang PDF không có chữ, cũng không có ảnh | Báo "đọc một phần" kèm số trang |
| 3 | Bộ cài to thêm vì chương trình phụ | Tăng bộ đệm nén của Inno Setup lên 64 MB |
| 4 | Trần bộ nhớ của chương trình phụ | 1 GB; vượt thì riêng file đó báo không đọc được |
| 5 | Tiêu đề "Trang 1", "Trang 2"… trong nội dung PDF | Duyệt |
| 6 | Chỉ 1–3 dòng font cũ lẫn trong file tốt | Xét thêm từng dòng. Mức chốt lại sau khi đo 70 câu và 24 640 dòng chữ thường: từ **3** tiếng nghi, **1** dấu hiệu mạnh, 60% tiếng có dấu là nghi (trước đó 4 và 2). Dòng quá ngắn vẫn có thể lọt |
| 7 | Mức 3 / 1 báo nhầm dòng ký hiệu như "ỐNG ØA ØC DÀY 5 µM" (lộ trên CI net48) | Giữ 3 / 1; không tính `Ø` kèm chữ hoa và đơn vị `µM`, `µA`… là chữ nghi |
| 8 | Còn báo nhầm "Bu lông 4×M16, 6×M20, 8×M24", "Cáp 3×C10…" | Tiếng chỉ gồm ký hiệu kỹ thuật, số và một chữ cái (×M16, 3÷A, ½N, ®A) không tính là chữ nghi, **trừ `µ` và `§`** (TCVN3 dùng làm "à", "Đ"; bỏ qua cả hai thì tiêu đề chữ hoa bắt được giảm từ 60/70 còn 55/70). `µM`, `µA` theo luật đơn vị ở dòng 7 |
| 9 | Còn báo nhầm "Trục B÷C, M÷N, T÷P", "Kích thước B×T", "3×CH, 4×NG" | Bỏ `×`, `÷` khỏi căn cứ khi dấu đứng đầu tiếng (`×CH`, `÷a`) hoặc tiếng đúng dạng chữ, dấu, chữ HOA (`B÷C`, `M×N`), áp cho cả dòng và đoạn; không mất câu nào trong bộ đo. **Dừng chỉnh bộ nhận font ở đây**: kiểu hiếm phát hiện sau (vd `b×t`, `TH×NG`) ghi vào danh sách, chỉnh khi chủ dự án thử hồ sơ thật |
| 10 | Thời gian chờ thêm khi không thấy một file quy tắc | Giữ khoảng 0,3 giây mỗi file |

Chọn kỹ thuật của thread, khách không thấy: giấy phép để cạnh chương trình phụ. Khi làm ký số phải ký thêm file `.exe` phụ.

## 17. Quyết định tự chọn (chủ dự án dặn 22/12/2026 "tự quyết định và làm đến khi xong đi nhé. 7h sáng mai báo cáo tớ"; chờ xem lại)

| # | Điểm | Đã chọn | Vì sao |
| --- | --- | --- | --- |
| 1 | Bản sửa `SafePaths.IsLink` (feaa3b2) làm lọt nhiều hơn khi có kẻ tráo lối tắt liên tục (đọc tài liệu 18,5% → 30,0%) | Trả hàm dùng chung về bản cũ; phần đọc của thư mục dự án tự thử lại khi file vắng thoáng qua; sau khi mở thì hỏi hệ điều hành file đang mở thật sự nằm ở đâu, ở ngoài thì từ chối | Chỉ siết thêm an toàn, không đổi mã dùng chung, vẫn hết báo nhầm khi Word / Excel đang lưu |
| 2 | Bắt đầu TM3 khi CI nhánh gộp còn đỏ 1 bài ngoài phần này (`DeviceServiceTests.ActivationFlow_…`, net8) | Làm tiếp TM3 | Test độc lập phần này đã đạt; mọi bài của phần này xanh cả ba nền; bộ cài chờ lần CI sau |
| 3 | Đưa quy tắc dự án tới trợ lý | Mỗi lượt chỉ kèm mục lục (tên, độ dài); trợ lý đọc nội dung bằng lệnh; lệnh ghi mô hình đầu tiên khi chưa đọc bản mới nhất thì add-in trả lời "đọc quy tắc trước" | Quy tắc tối đa 400 000 ký tự, không kèm hết vào mỗi lượt được; chắc chắn được áp dụng thay vì trông vào trợ lý tự nhớ; có công tắc tắt |
| 4 | Nút thư mục (TM4) | Trên thanh trên cùng, trước "Cài đặt"; khoảng cách các nút 6 → 2 px | Hai test cũ khoá danh sách nút của thanh và của "Thêm ▾"; khung 240 px vẫn đủ chỗ |
| 5 | Nghẽn khi chạy bộ test trên CI | Mở sẵn 40 luồng nền, chỉ trong `tests/` | Số đo ở `docs/ban-giao/tmda-4-test.md`; rủi ro che lỗi nghẽn thật đã ghi |

Đợt 1 xong phần kiểm được trên cloud: `rvt/tmda-4-giao-dien-test` @ `28ca98d`, CI 51184650840 xanh. Báo cáo: `bao-cao-dot-1.md`.
Chờ chủ dự án thử trên Revit thật.
