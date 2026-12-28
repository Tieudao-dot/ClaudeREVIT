# Bàn giao vẽ shop A9: đọc góp ý trên PDF

Nhánh `rvt/ve-shop-a9` (từ `rvt/ve-shop` @ `ceb2e37`). **Chưa chạy trên Windows hay Revit thật; chưa thử với PDF do Acrobat,
Bluebeam, Foxit thật tạo ra**: mẫu test viết tay theo ISO 32000 (12.5) và cách ghi công khai của ba phần mềm.

## Đã làm

| Chỗ | Việc |
| --- | --- |
| `PdfReader/Markups.cs`, `PdfStrings.cs` | Đọc /Annots từng trang: Text, FreeText, Highlight, Underline, StrikeOut, Squiggly, Square, Circle, Polygon (đám mây BE /C), PolyLine, Line, Ink, Stamp, Caret, FileAttachment, Redact; chữ bị đánh dấu theo QuadPoints; chữ gần đó; số hiệu tờ; toạ độ theo trang người xem thấy (xoay, CropBox). Không đọc /AP, không dùng `GetAnnotations`. Bỏ Link, Widget, Popup, chữ SHX của AutoCAD (chỉ dùng làm chữ gần đó) |
| `PdfReader/Program.cs` | Thêm dòng `M` (bản ghi) và `X` (không lấy hết) sau mục của trang |
| `Chat.Core/Projects/PdfComments.cs` | `PdfComment` (cấu trúc), gom trả lời (IRT), nhóm (RT /Group), trạng thái (StateModel), mã ổn định, giữ lại chữ font cũ từng mục, viết thành chữ |
| `DocumentContent`, `ProjectDocumentReader`, `PdfHelperOutput` | Góp ý là các phần đầu của nội dung, chữ từng trang theo sau |
| `ProjectToolProvider` | `read_project_files` có `comments_only`; ghi chú cho trợ lý. Vẫn thẻ hỏi, chia phần, khối DOC |
| `ProjectScanner` | `tên.0001.rvt` / `.rfa` không vào danh sách khi `tên.rvt` / `.rfa` nằm cùng thư mục; đếm ở `revit_backups_not_listed` |
| `docs/ve-shop/skill/ve-shop/SKILL.md` | Bước 8.2, 8.3 |

## Cách B1 dùng

`ProjectDocumentReader.Read(...)` trả `DocumentContent.Comments`: mỗi `PdfComment` có `Id`, `Page`, `SheetNumber`, `Kind`,
`Intent`, `X`, `Y` (% từ trái, từ trên), `Author`, `Date`, `State`, `StateBy`, `Text`, `Quoted`, `Nearby`, `Replies`.
`Id` theo /NM nếu có (giữ nguyên khi xuất lại PDF), không thì theo trang, loại, khung trong file, ngày tạo tới giây, người viết, lời
(đổi một thứ là thành mã mới). Sổ lưu bền chưa làm: B1 lưu `Id` kèm trạng thái "đã sửa" của mình. Danh sách cần sửa hiện là bảng trợ lý lập
trong câu trả lời (skill bước 8), không lưu; thẻ ý không dùng (thẻ đó cho quy tắc).

## Điều kiện xong (kế hoạch, việc 13)

"Đủ mọi ghi chú của một bộ góp ý mẫu, đúng trang": đạt trên bộ mẫu tự viết 2 trang
(`ProjectPdfCommentTests.TheWholeReviewSet_…`). Chưa đạt trên bộ góp ý thật của tư vấn.

## Thay đổi hành vi

- PDF không có ghi chú: kết quả như trước (test `NoComments_NothingChanges`). Riêng dòng chữ trang giả tiêu đề
  "## Góp ý trên PDF" nay có thêm `\` đằng trước.
- PDF có trang font cũ mà có góp ý: trước là "không đọc được", nay đọc một phần (chỉ góp ý).
- PDF toàn ảnh mà có đánh dấu: trước là "không có chữ", nay trả góp ý.

## Quyết định tự chọn

1. Không thêm lệnh; thêm tham số `comments_only` (file không phải PDF không mở, không hỏi).
2. Góp ý đứng trước chữ của trang, để đọc phần đầu là thấy.
3. Trả lời xếp phẳng dưới góp ý gốc; trạng thái lấy lần đặt mới nhất; mô hình "Marked" bỏ qua.
4. Số hiệu tờ chỉ lấy khi có nhãn ("Số bản vẽ", "Sheet No"…) ở góc dưới / dải phải và đúng một mã cạnh nhãn.
5. Khung có tác giả "AutoCAD SHX Text" không tính là góp ý.
6. Bản sao lưu nhận theo `.0xxx.rvt` (bốn chữ số bắt đầu bằng 0), để tên kết thúc bằng năm không bị bỏ, và chỉ khi file gốc
   nằm cạnh (file đứng một mình có thể là file duy nhất khách có).
7. Ghi chú mang cờ ẩn vẫn đưa ra, kèm "đang ẩn trên PDF".
8. `/CL` chỉ tính khi `/IT` là `FreeTextCallout` (đúng chuẩn).

## Con số / câu chữ chờ chủ dự án duyệt

| Số (`PdfCommentLimits.cs`) | Người dùng thấy gì | Vì sao |
| --- | --- | --- |
| 1000 góp ý, 200 000 ký tự mỗi file | Quá thì "chưa đọc hết góp ý" | Bộ góp ý thật vài trăm mục |
| 2000 ký tự mỗi lời, 500 chữ bị đánh dấu, 200 chữ gần đó (12 từ), 100 tên người | Dài hơn bị cắt, có "…" | |
| 50 000 mục xét, 20 giây | Quá thì thôi phần ghi chú, chữ trang vẫn đủ | Chặn file cố ý hỏng |

Chữ tiếng Việt mới (`PdfCommentTexts` trong `PdfComments.cs`): "Góp ý trên PDF (n mục)", "Trang n, tờ X", tên loại (ghi chú
dán, hộp chữ, đám mây, tô sáng, gạch ngang, nét vẽ tay, dấu…), vị trí ("góc trên trái"…), "trạng thái: đã xong / đã chấp
nhận / đã từ chối / đã huỷ", "Lời:", "Chữ bị đánh dấu:", "Chữ gần đó trên bản vẽ:", "Trả lời", "(đánh dấu không có lời)",
"(lời viết bằng font cũ, không đưa ra để tránh sai chữ)", "đang ẩn trên PDF".

## Chưa kiểm được / giới hạn

- PDF thật của Acrobat, Bluebeam, Foxit; trạng thái tuỳ biến của Bluebeam (cột riêng của Markups List) không nằm trong
  chuẩn nên có thể không thấy.
- Góp ý viết tay rồi scan, hay đã "flatten" vào trang: không phải ghi chú, không đọc được.
- Ghi chú lồng cực sâu (thử tới 1 triệu lớp): PdfPig tự chặn, mục đó bị bỏ và báo "chưa đọc hết góp ý", không sập.
- Không có /NM mà hai ghi chú giống hệt nhau (cùng khung, cùng giây, cùng người, cùng lời): mã phân biệt bằng đuôi `-2` theo
  thứ tự trong file; xoá cái đầu thì cái sau nhận mã không đuôi. Hai ghi chú cùng /NM cũng vậy.
- Chữ trong RC dạng luồng (stream) không đọc (báo "chưa đọc hết góp ý"); chỉ đọc RC dạng chuỗi.
- Chữ gần đó, số tờ dựa trên cách tách từ của PdfPig; chữ viết dọc có thể tách kém.
- Bản net48 của chương trình phụ chỉ biên dịch.

## Cách test

`dotnet test … --filter FullyQualifiedName~ProjectPdfComment` (PDF mẫu viết tay: `Projects/CommentPdf.cs`).

## Tiến độ

Mã, test, tài liệu xong.
