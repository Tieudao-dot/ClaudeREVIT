# Vẽ shop, chặn lệnh ghi khi đổi file: test độc lập

Nhánh `rvt/ve-shop-doi-file-kiem`, tách từ `rvt/ve-shop-doi-file` @ `de9693f`. Kết luận: **ĐẠT**, không tìm thấy lỗi trong bản sửa, không sửa mã
`src/`. Chưa chạy trên Revit thật.

## Đã kiểm

`tests/AIchatREVIT.Tests/Tools/DoiFile/SwitchedFileHttpTests.cs` (9 bài): MCP qua HTTP thật trên 127.0.0.1, các lớp bọc như McpHost (skill, hỏi
đáp, gói, dự án), hàng đợi, cổng an toàn + xem trước, thẻ xác nhận thật, hai Revit giả là hai file.

- Đổi file lúc lệnh trong hàng đợi: mọi mẫu `WriteToolSamples` (gồm xuất file, xoá, `run_steps`) và một lệnh ghi của gói (dấu `PackFileStamp`
  để đứng yên): đều từ chối, không file nào bị ghi, không file xuất nào được tạo, nhật ký "từ chối".
- Đổi file lúc thẻ đang mở rồi bấm Đồng ý: xoá, xuất IFC, `run_steps`, lệnh gói.
- `run_steps`: đổi file ở từng mốc tiến độ (chạy thử, giữa hai bước); đổi giữa hai bước thì bước xoá kế không hiện thẻ.
- Lệnh đọc, Skill, ghi lựa chọn, đọc quy tắc dự án: không bị chặn. Xem trước: cùng file như cũ, khác file thì không ghi kế hoạch.
- Cấy lỗi (phục hồi sau mỗi lần), số bài đỏ trên 20 bài `DoiFile` (19 với bốn lỗi đầu): bỏ cả chốt 13; bỏ chốt ở `ToolService` 3; bỏ kiểm sau
  cổng 5; không lấy mã lúc lệnh tới 3; bỏ kiểm trước cổng 1 (lúc đầu không bài nào đỏ, đã thêm bài).
- Không chặn oan: chạy 43 mẫu lệnh ghi, có và không xem trước, khi không đổi file, với chốt bật và chốt bị tắt: kết quả, mô hình và danh sách
  Transaction giống nhau (chỉ khác tên family ngẫu nhiên của mẫu `load_family`). Đọc mã: đổi view trong cùng file, mở file mà không chuyển, đóng
  file khác không đổi mã đang xem; lưu lần đầu / Lưu thành không đổi mã; family editor vẫn bị từ chối bởi `DocumentProblem` như cũ.

## `Document.GetHashCode()` (đọc `RevitAPI.xml` của gói Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0: bốn bản giống nhau)

- "giống nhau cho mọi bản thể của cùng tài liệu đang mở trong phiên"; "sinh khi file được mở hay tạo"; mở lại cùng file thì mã khác.
- `Equals`: hai bản thể bằng nhau khi là cùng tài liệu đang mở.
- Tài liệu **không** bảo đảm hai tài liệu khác nhau luôn khác mã. Câu "mở lại thì mã khác" cho thấy mã gắn với từng lần mở nên trùng là rất khó,
  nhưng đó là suy luận. Mã không được mô tả là đổi khi lưu (chưa thử trên Revit thật).
- Có thể siết thêm: `RevitBackend` so thêm `_document.Equals(đang xem)`. Chưa làm: rẻ nhưng không test được ở đây, và chỉ có ích khi trùng mã.

## Ghi nhận, không sửa (không ghi mô hình)

- Nút Hoàn tác (`UndoHost.Post`) đã so mã tài liệu đang xem ngay lúc gửi Undo / Redo; thẻ "Đã tạo" (`CreatedElementsHost`) cũng so. Không dính lỗi.
  Mọi đường ghi mô hình khác đều qua `ToolContext.Write`.
- Nút "Cho tôi xem" trên thẻ xác nhận (`RevitElementViewer`) không so mã: đổi file lúc thẻ mở rồi bấm thì chọn / phóng tới phần tử trùng id ở
  file kia. Chỉ đổi phần chọn, không ghi. Có từ trước bản sửa.
- Lệnh đọc (kể cả `get_view_image`) vẫn chạy trên file đang xem, đúng phạm vi bản sửa.
- Đổi file sau khi gửi tin, trước khi trợ lý gọi lệnh: chưa chặn (khảo sát ở `ve-shop-doi-file.md`, chờ chủ dự án).

## Kết quả chạy

Build add-in bốn đời (2024–2027): 0 lỗi, 0 cảnh báo. Biên dịch test ba nền: 0 lỗi. Toàn bộ test (`test-shards.sh`, chạy trên net10.0): 5801 đạt,
0 đỏ, 0 bỏ qua (GREEN).
