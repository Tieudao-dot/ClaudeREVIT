# Lỗi dùng thử S12: lỗi bất ngờ không để lại dấu vết

**Kết luận:** đã sửa trên nhánh `rvt/fb-dung-thu-s12`. Lỗi bất ngờ của một lệnh nay ghi loại lỗi và stack trace vào
`%LocalAppData%\AIchatREVIT\logs\errors.log`, và file đó đi theo gói báo lỗi. Chưa chạy trên Revit thật. Việc này
không sửa S1; nó để lần hỏng kế tiếp của S1 cho biết hỏng ở đâu.

## Gốc

`ToolService` và `RevitTransactions` chỉ giữ `ex.Message` (qua `ToolErrors.Unexpected`), bỏ loại lỗi và stack.

## Cách sửa

- `Tools.Core/ErrorDiagnostics.cs` (mới): `ErrorLogFile`, ghi khối nhiều dòng qua `CommandLogFile` (cùng cỡ 1 MB,
  10 file, xoay vòng, khoá giữa hai Revit, ghi hỏng thì bỏ qua). Không có luật chặn lối tắt / junction vì các nhật ký
  khác (`commands`, `history`, `context`) cũng không có.
- Lỗi "bất ngờ" = trong chuỗi (InnerException, AggregateException) có lỗi không phải `ToolException` hay
  `OperationCanceledException`. Lỗi đã lường trước không ghi.
- Ghi: giờ, tiến trình, tên lệnh, phiên bản add-in, đời Revit, mỗi lỗi có tên loại, HResult, `param` (chỉ
  `ArgumentException` kiểu .NET hay Revit, chỉ khi có dạng tên trong mã), khung stack `Kiểu.Hàm(Kiểu tham số)
  [assembly] File.cs line N IL 0x….`. Không ghi `Message`, `Data`, tham số lệnh, đường dẫn. Tối đa 8 lỗi, 80 khung mỗi
  lỗi (cắt khúc giữa, giữ chỗ ném).
- Nội dung dựng ngay chỗ bắt lỗi (stack còn nguyên), ghi đĩa lúc trả lời, ngoài luồng chính. Riêng lệnh mà bên chờ đã
  bỏ cuộc thì ghi khi Revit chạy xong, trên luồng chính. Mỗi lần gọi lệnh nhiều nhất một bản ghi.
- Đường đã nối: lệnh Revit đọc và ghi, `run_steps` (bước con), lệnh thư mục dự án, lệnh qua `CommandLoggedTools`
  (skill, hỏi đáp). Nối qua chính đối tượng nhật ký lệnh (`IErrorLog`), nên không đổi chỗ dựng lệnh.
- Thêm `, ex` ở hai chỗ bọc lỗi Revit mà làm mất stack (`RevitBackend.Nc6.cs`, `RevitWriter.Lv1L3.cs`) và ở nhánh
  `scope` lạ của `RevitTransactions.cs`. Không thấy `throw ex;` nào trong mã.
- Gói báo lỗi: thêm `chan-doan-loi.txt` (256 KB cuối). Chỉ dòng đúng dạng mới vào gói (`SupportBundleErrorFilter`), rồi
  che tên tài khoản và tên máy. Không dùng `SupportBundleSanitizer.Clean` cho file này: luật che tên file nuốt
  `Autodesk.Revit.DB.IFC…`, luật che chuỗi dài nuốt tên hàm từ 32 ký tự.
- Câu lỗi gửi trợ lý (`ToolErrors.Unexpected`) không đổi.

## Số dòng trong bản phát hành

Build Release có `.pdb` (portable) trong `out/Revit<đời>/` và bộ cài chép cả thư mục đó, nên không cần thêm gì vào bộ
cài. Suy đoán, chưa kiểm: Revit 2024 (.NET Framework 4.8) có thể không đọc pdb portable để in số dòng, tuỳ cấu hình của
`Revit.exe`. Vì vậy mỗi khung luôn có `IL 0x…`; tra dòng bằng đúng dll và pdb của bản đó (ildasm, ILSpy). Phương án nếu
máy thật không ra số dòng: đặt `DebugType=embedded` hoặc `full` cho project add-in (chưa làm).

Ghi nhận thêm: các `.pdb` đang đi theo bộ cài chứa đường dẫn mã nguồn trên máy build (có thể có tên tài khoản máy CI
riêng). Có từ trước việc này, chưa sửa; `errors.log` chỉ giữ tên file nguồn.

## Bài test

`tests/AIchatREVIT.Tests/Tools/ErrorLogTests.cs`, 13 bài: lệnh ghi, lệnh đọc, `run_steps`, lỗi đã lường trước, lỗi tới
sau khi bên chờ bỏ cuộc, lỗi Revit bọc trong `ToolException` (dạng S2; đỏ khi chỉ xét lỗi ngoài cùng), `CommandLoggedTools`, lệnh thư mục dự án, ghi song song, xoay vòng, thư mục không ghi được, tên
độc và stack dài, gói báo lỗi. Đỏ khi `Capture` trả null (chạy với bản rỗng trước khi viết: 9/10 bài lúc đó đỏ).
Revit giả thêm `UnexpectedError`, `UnexpectedReadError` (ném từ một hàm riêng, như lỗi ném trong Revit).

Không bài test cũ nào bị đổi.

## Chưa ghi vào file (lỗi bị nuốt thành một phần kết quả, không làm hỏng lệnh)

`check_3d` ("Revit could not compare them"), chụp nhiều góc dừng giữa chừng, việc phụ sau cầu thang thành cảnh báo,
từng tờ hỏng trong lệnh xuất.

## So với `ErrorJournal.cs` của nhánh `rvt/fb-dung-thu-12-loi` @ `67bb8c0` (chỉ đọc)

Bản này đã có IL offset, `param`, lỗi bọc trong `ToolException`; giữ 80 khung và 8 lỗi (họ 14 và 3); đọc `ParamName`
cả của lỗi Revit. Lấy từ nhánh đó: bài test cho dạng S2. Không lấy: ghi lý do thẻ hỏi tự thành "Không" (S5) và
`ToolException.Diagnostic` cho "tạo thừa" (S4), là việc của nhánh đó.

**Lưu ý khi gộp:** hai nhánh cùng ghi `logs\errors.log` với hai định dạng khác nhau, và cùng sửa `SafetyServices.cs`,
`ToolService.cs`. Phải chọn một lớp ghi; `SupportBundleErrorFilter` của bản này bỏ mọi dòng khác định dạng của nó, nên
dòng `tool_error | …` và `card_auto_no | …` của họ sẽ không vào gói báo lỗi nếu không thêm dạng đó vào bộ lọc.

## Chờ chủ dự án duyệt

| Chỗ hiện | Cũ | Mới |
| --- | --- | --- |
| `doc-toi.txt` trong gói báo lỗi | (không có dòng này) | "Nếu có lỗi bất ngờ: thêm chẩn đoán lỗi (giờ, tên lệnh, phiên bản, loại lỗi và chỗ xảy ra trong mã; không có câu báo lỗi hay tham số lệnh)." |
| Tên file trong gói báo lỗi | (không có) | `chan-doan-loi.txt` |
| Dòng đầu `logs\errors.log` | (không có) | "# Chẩn đoán lỗi bất ngờ của AIchatREVIT: …" (`ErrorLogFile.Header`) |

## Cần thử lại trên Revit 2024 thật

1. Dự án mới có tầng "Tầng 2" (hay tầng bất kỳ). Gọi `create_roof` với tham số S1:
   `{"level":"Tầng 2","roof_type":"Basic Roof: Generic - 9\"","boundary":[{"x_mm":30000,"y_mm":0},{"x_mm":38000,"y_mm":0},{"x_mm":38000,"y_mm":5000},{"x_mm":30000,"y_mm":5000}]}`
   (hoặc gõ "vẽ mái bằng 8 x 5 m ở Tầng 2").
2. Mở `%LocalAppData%\AIchatREVIT\logs\errors.log`. Phải thấy một khối cho `create_roof`: loại lỗi của Revit, khung trong
   `RevitAPI`, khung `RevitWriter.CreateFootPrintRoof`, có `IL 0x…`; xem có `line N` không. Không có câu "Value cannot
   be null", không có đường dẫn.
3. Nếu bản đang thử đã sửa S1 thì dùng lệnh hỏng nào khác còn lại (vd S2).
4. Cài đặt > Xuất gói báo lỗi: zip có `chan-doan-loi.txt` cùng nội dung.
