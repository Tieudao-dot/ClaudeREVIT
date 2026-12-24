# Bàn giao vẽ shop A4: đọc .rvt, .rfa trong thư mục dự án

Nhánh `rvt/ve-shop-a4` (từ `e3349df`, gồm A1–A3). **Chưa chạy trên Windows hay Revit thật**: mọi kiểm thử dùng Revit giả.

## Đã làm

| Chỗ | Việc |
| --- | --- |
| `Chat.Core/Projects/RevitFileHeader.cs` | Xem nhanh không mở: đọc luồng `BasicFileInfo` của file OLE (đời lưu, workshared, central). Không đọc được thì "chưa rõ" |
| `Chat.Core/Projects/RevitTempCopies.cs` | Bản tạm `%LocalAppData%\AIchatREVIT\temp\revit-read\<mã>\` kèm khoá; dọn sót lúc khởi động và trước mỗi lần chép |
| `Chat.Core/Projects/ProjectDocumentReader.cs` | `QuickLook`; đọc Revit: kiểm lối tắt / vị trí thật như đường đọc cũ, chép, gửi sang luồng chính, dịch kết quả |
| `Chat.Core/Projects/RevitSummary.cs` | Bản tóm tắt chữ (không phụ thuộc Revit), có quy luật đặt tên (`#` = chữ số), giữ lại chữ font cũ |
| `Tools.Core/RevitFiles/` | `IBackgroundRevit`, `BackgroundRevitReader` (trình tự, luôn đóng), `RevitReadRequest` (ai xoá bản tạm), `BackgroundDocumentScope` |
| `Tools/RevitBackgroundAccess.cs`, `RevitModelExtractor.cs` | Chỗ duy nhất gọi `OpenDocumentFile`; `Close(false)`; rút dữ liệu |
| `Addin/RevitFileHost.cs` | `ExternalEvent` + hàng đợi riêng; đóng hộp thoại và xử lý cảnh báo trong lúc mở |
| `Addin/HistoryHost.cs`, `UndoHost.cs`, `PromptHost.cs`, `McpHost.cs` | Bỏ qua sự kiện / lệnh trong lúc mở ngầm |
| `ProjectToolProvider`, `ProjectReadConsent`, `ChatTexts.DuAn.cs`, `ProjectScanner`, `DocumentContent` | Loại `Revit`, danh sách ghi `revit {saved_with, workshared, central}`, thẻ hỏi, ghi chú. Không thêm lệnh, `tools/list` không đổi |

Đọc: tách khỏi trung tâm, giữ workset và đóng hết, không audit, `TransmissionData` của bản tạm đặt mọi liên kết thành không nạp.

## Điều kiện xong (kế hoạch, việc 12)

| Điều kiện | Trạng thái |
| --- | --- |
| Tờ, khung tên, mẫu view, kiểu chữ, loại cấu kiện khớp mở tay | **Chưa kiểm được** (cần Revit). Test kiểm chữ tóm tắt từ dữ liệu giả |
| File gốc không đổi ngày sửa / dung lượng; không chạm trung tâm | Đạt trong test (chỉ mở đọc, mở bản tạm); trung tâm thật chưa thử |
| File đời mới, file hỏng có câu báo; Revit vẽ tiếp | Đạt trong test; Revit thật chưa thử |
| Bốn đời 2024–2027 | Build đạt cả bốn; chưa chạy đời nào |

## Chỗ A9 (ghi chú PDF) cắm vào

Trên cùng đường đọc: thêm dòng ở giao thức chương trình đọc PDF và `PdfHelperOutput`, ghi chú là chữ trong `DocumentContent`
(thêm cờ `ReadNotes` kế sau bit 24). Không đụng phần Revit.

## Quyết định tự chọn

1. Xem nhanh tự đọc đầu file thay vì gọi `BasicFileInfo` (chạy được trên luồng nền, test được); Revit vẫn kiểm lại trên bản
   tạm trước khi mở, đó mới là chỗ quyết định.
2. Mỗi lần gọi `read_project_files` mở tối đa một file Revit, không ghép sau file khác (giữ tổng thời gian dưới hạn chờ
   lệnh của Claude Code).
3. Đóng workset theo kế hoạch; file nhóm làm việc ghi rõ "số lượng có thể thiếu". Nếu thử tay thấy đếm sai nhiều thì mở workset.
4. Hộp thoại trong lúc mở: TaskDialog trả "Đóng", hộp khác "Huỷ", không bao giờ đồng ý; cảnh báo xoá, lỗi rollback.
5. File cũng đang mở: vẫn đọc bản đã lưu trên đĩa và nói rõ.
6. Dự án được coi là không đọc được khi Revit đang chạy không rõ đời (0) thì chỉ dựa vào kiểm của Revit lúc mở.
7. (test độc lập) Mở lại cùng một file Revit trong một tin thì hỏi lại (không tính thêm vào trần 5 file); đọc tiếp phần chữ
   đã có thì không hỏi.
8. (test độc lập) Đang có lệnh khác chạy dở trên luồng chính (chờ bấm thẻ) thì không mở file; chờ tối đa 60 giây rồi báo
   "Revit đang bận".

## Con số / câu chữ chờ chủ dự án duyệt

| Số (`ToolLimits.VsA4.cs` (lớp `ToolLimits`)) | Người dùng thấy gì | Vì sao |
| --- | --- | --- |
| 300 MB `.rvt`, 50 MB `.rfa` | Lớn hơn: "quá lớn" | Mở lâu, tốn bộ nhớ |
| 5 file Revit mỗi tin | File thứ 6 hỏi lại ở tin sau | Mỗi lần mở Revit đứng |
| chép 3 phút, mở 10 phút, chờ Revit nhận 60 giây | Quá: báo "lâu quá, Revit vẫn mở tiếp" / "Revit đang bận" | Tổng < hạn chờ lệnh |
| 15 giây xem đầu file | Quá: "chưa rõ đời lưu" | |
| 100 mục mỗi phần, 30 loại mỗi nhóm, 40 cột, 30 loại family, 120 ký tự mỗi tên | "còn N mục không liệt kê" | Tóm tắt vừa vài phần |

Chữ tiếng Việt mới (`ChatTexts.DuAn.cs`): thẻ hỏi thêm "Trong đó có N file Revit (tổng X MB): mình nhờ chính Revit này mở
ngầm một bản sao rồi đóng, không lưu. Trong lúc mở, Revit sẽ bận, bạn chưa thao tác được và khó dừng giữa chừng. File đời cũ
hơn mở lâu hơn."; mỗi dòng file Revit: "(12,0 MB, lưu bằng Revit 2023, file trung tâm)" / "chưa rõ đời lưu". Tiêu đề trong bản
tóm tắt là tiếng Việt (trợ lý đọc).

## Chưa kiểm được (cần Revit thật)

Định dạng `BasicFileInfo` thật; `TransmissionData` trên bản tạm (có hiện hộp "file đã chuyển" hay không); mở tách workshared;
hộp thoại lúc mở; số đếm với workset đóng; việc lớn; `IsOpenInRevit`; sự kiện khi mở ngầm; `ExternalEvent` chạy trong lúc
Revit đang mở; `-Clean` bản tạm trên Windows khi Revit còn giữ file.

## Cách test

`dotnet test … --filter FullyQualifiedName~RevitFileReadTests`; checklist `docs/checklist-ve-shop-a4.md`.

## Tiến độ

Mã, test, build bốn đời xong. Chưa chạy CI (theo lời dặn 24/12).
