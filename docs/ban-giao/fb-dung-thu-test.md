# Test độc lập: sửa 12 lỗi dùng thử

**Kết luận: ĐẠT trên máy cloud.** 6164/6164 bài (net10.0; 6141 cũ và 23 bài mới), add-in 2024–2027 build 0 lỗi 0 cảnh báo, test biên dịch đủ ba nền 0 lỗi.
**Chưa bản sửa nào chạy trên Revit thật**; S1, S2, S3 chưa coi là xong khi chưa thử.

Nhánh `rvt/fb-dung-thu-12-loi-test`, soát `git diff 9119002 dd962fd`.

## Lỗi tìm được

| Mức | Lỗi | Trạng thái |
| --- | --- | --- |
| Trung bình | S3, `RevitWriter.KeepTopOnALevelAbove`: luôn đặt tầng đỉnh trước, độ lệch sau. Khi hạ tầng đỉnh (chép tường / cột xuống một tầng) đỉnh tạm tụt xuống bằng hay thấp hơn chân, Revit có thể từ chối. Suy từ phép tính, chỉ xảy ra nếu Revit giữ nguyên ràng buộc đỉnh khi chép | Đã sửa (`LevelCopy.SetTopLevelBeforeOffset`) |
| Thấp | S12, `ErrorJournal`: phần dựng dòng nằm ngoài `try`, đọc một lỗi lạ ném ra thì thay câu trả lời của lệnh | Đã sửa |
| Thấp | S8b và luật chọn tầng giữ đỉnh gỡ đi mà test vẫn xanh | Đã thêm bài |
| Thấp | S10: gỡ lan can hỏng thì lệnh vẫn thành công, chỉ kèm cảnh báo, lan can còn lại | Còn (đổi thành huỷ cả lệnh là đổi hành vi) |
| Thấp | S3: đường nét (vd đường phân phòng) do khách chọn, nếu có tầng chân, được chép theo Z mà không gắn lại tầng và không kiểm cao độ; mã cũ từ chối | Còn, cần thử trên Revit |
| Thấp | S3: chỉ kiểm đáy bản sao, không kiểm đỉnh | Còn |
| Thấp | S8: chế độ Xem trước của `run_steps` không kiểm phần tử khoá; khách đổi file thì thẻ "ghi vào file này?" hiện trước lần kiểm; bước trước đổi loại làm đố hết bị khoá thì lần kiểm sớm vẫn từ chối | Còn |
| Thấp | S12: `errors.log` không chạy qua bộ che chữ (`AppendLine` không gọi), khác câu trong bàn giao. Nội dung chỉ gồm tên lớp, hàm, mã cố định, tên nhóm phần tử nên chưa thấy đường lọt | Còn |

Sau bước test, thread làm sửa thêm hai dòng "Còn" ở trên: `errors.log` nay chạy qua `SensitiveText.Redact`; đường nét khách chọn bị từ chối với `to_level` như mã cũ.

## Cấy lỗi (gỡ cách sửa, chạy lại test)

| Mã | Kết quả |
| --- | --- |
| S1, S2 | đỏ (bài đọc mã nguồn) |
| S3 (chép tại chỗ, bỏ gắn tầng, bỏ kiểm cao độ, thứ tự đỉnh) | đỏ; chọn tầng giữ đỉnh: xanh trước khi thêm bài, nay đỏ |
| S4 (hai chỗ), S6 (hai), S7 (ba) | đỏ |
| S8 (bốn chỗ) | đỏ; riêng lần kiểm trước của `run_steps` xanh trước khi thêm bài, nay đỏ |
| S9 (ba), S10 (ba), S11 (hai) | đỏ |
| S5, S12 | đỏ |

## Đã soát, không thấy vấn đề

- Hai chỗ xoá không hỏi (S9, S10) chỉ lấy id từ thứ chính lệnh vừa tạo; không tham số nào của trợ lý đi vào.
- Không đường nào làm thẻ tự thành "Đồng ý": mọi nhánh bất thường trả "Không".
- `errors.log` không ghi câu báo lỗi, tham số, đường dẫn; ghi hỏng không đổi kết quả lệnh.
- S4 chỉ bỏ thêm nét phác khỏi phép đếm.
- Đã đối chiếu `RevitAPI.xml` đời 2024 (đời 2027 cùng lời mô tả): `NewFootPrintRoof`, `EndCapCondition` ("Floors and roofs must use NoEndCap"), `CanDeleteElement`, `CopyElements`, `GetAssociatedRailings`, `LookupParameter` (trùng tên thì trả cái đầu, "ngẫu nhiên"), `NewRooms2`. Không chỗ nào khác trong lớp Revit khai biến `out` cho mảng Revit.

## Chỉ Revit thật trả lời được

1. S1: vẽ được mái chưa (gốc lỗi vẫn là suy đoán).
2. S2: Revit nhận cấu trúc sàn, trần.
3. S3: khi chép theo Z, Revit giữ hay đổi ràng buộc chân / đỉnh; cửa trên tường có sang tầng mới (cao độ đúng mà vẫn ghi tầng cũ thì bảng thống kê sai); đồ nội thất, family theo mặt phẳng, tường gắn mái; lần kiểm cao độ có huỷ oan.
4. S9, S10: phòng và lan can gỡ được, Ctrl+Z một lần; cầu thang nhiều tầng không tự sinh lan can; Revit cho mở `TransactionGroup` quanh chế độ sửa cầu thang.
5. S6: `LookupParameter` trả đúng "Base Offset" ghi được.

## Chờ chủ dự án

- S5: vẫn chỉ ghi nhật ký, chưa đổi hành vi (phương án ở `docs/ban-giao/fb-dung-thu.md`).
- S10 gỡ lan can hỏng: giữ cảnh báo như hiện nay, hay huỷ cả cầu thang.
