# Lịch sử trò chuyện, lỗi F5: test độc lập

Nhánh `rvt/lich-su-f5-test`, tách từ `rvt/lich-su-f5` @ `318841c`, gộp `rvt/lich-su2-test` @ `3062195` (commit `e24df3a`).
**Kết quả: ĐẠT phần local, chờ CI.** Không thấy lỗi mức cao mới. Chưa đẩy.

## Đã sửa (hai điều kiện luồng chính giao thêm cho bản giữ; vẫn một bản mỗi file dự án)

1. **Lịch sử không có câu nào của khách không đè lên bản giữ đang có.** Trước đó còn ba đường đè: cuộc đã cất hỏng một
   phần (`CopyDamaged`, và `KeepReplaced` khi `partly`), file chỉ có byte trống khác 0 byte, file sai định dạng mà chỉ có
   tin trợ lý. Nay cả ba đường dùng chung một phép kiểm: chỉ coi là "rỗng" khi **chắc chắn** (byte trống, hoặc đọc trọn
   được và mọi tin đều của trợ lý / hệ thống). Chưa có bản giữ thì vẫn chép như cũ.
2. **Nhật ký** `history.log`: `kept | key=… | why=replaced|damaged|partly` cho lần giữ, `kept-overwritten | …` khi đè
   bản giữ khác đang có. Ghi từ tầng kho nên có cả hai đường file hỏng (trước không ghi gì). Thử ghi lại cùng một bản thì
   không báo "đè". Dòng `kept` không còn `doc=`.

## Chờ chủ dự án biết / chọn (không đổi)

- **File hỏng không đọc được** (JSON rác, quá 16 MB, cuộc cất hỏng mà không rõ ai nói) **vẫn đè bản giữ đang có**, kể cả
  khi bản giữ còn câu của khách: khi đó mất câu trong bản giữ, còn lại file hỏng. Nhật ký ghi `kept-overwritten`. Phương
  án nếu muốn đổi: không đè bản giữ có câu của khách (khi đó mất bản hỏng mới), hoặc giữ hai bản (trái "một bản").
- Ở các ca bỏ qua không chép (mục 1), khung chat vẫn hiện câu sẵn có "… bị hỏng … Mình giữ một bản trên máy bạn 30
  ngày"; bản đang giữ lúc đó là bản cũ hơn (hành vi này đã có với file 0 byte).

## Giới hạn đã biết

- **Mã tạo file đổi ở mỗi lần mở** (nghi can chính của F5): sau 4 lần mở có chat, đĩa còn lần 4, bản giữ còn lần 3, **lần
  1 và 2 mất**; khung chat không bao giờ hiện lại lịch sử cũ. Bài `ANewCreationCodeOnEveryOpen_…`. Mở mà không gõ thì
  không đổi gì.
- Hạt 703831: F5 không che (không có mã tạo file khác nên không có bản giữ); câu gõ lúc file bận bị mất nếu sau đó tắt lưu.
- Hạt 15459: "third1" nay còn trong bản giữ, nhưng "old1" đã giữ trước đó bị đè (chỉ một bản).
- Hai cửa sổ Revit mở hai file khác mã ở **cùng đường dẫn**: cuộc của file này hiện trong **danh sách** cuộc của file kia.
  Có từ trước F5 (đã chạy cùng kịch bản trên `3062195`); trước đó đồng thời một cuộc bị xoá nhầm, nay F5 giữ cả hai nên
  danh sách của cả hai file đều còn.
- Revit không cho đọc mã tạo file, hoặc file lịch sử cũ không ghi mã: lịch sử theo đường dẫn được hiện và gộp như trước,
  không có bản giữ (không mất nội dung).

## Năm bài hạt ở `LichSu2Tests.HatConLai`

Không bài nào bị bỏ hay nới; chỉ thêm khẳng định. 12047, 726089, 729876: thêm "bản giữ còn `old1` kèm mã cũ". 15459: thêm
"bản giữ còn `third1`". 703831: thêm "không có bản giữ".

## Đã thử

- `LichSuF5Tests.DocLap.cs`: hai điều kiện trên; mã đổi mỗi lần mở; mã tài liệu dùng lại sau khi đóng; đọc hụt trường
  trung tâm / cloud; đường dẫn đến muộn khi đã gõ và khi đang chạy lượt; `ApplicationClosing` ghi phần chưa ghi được; lưu
  trước khi khung chat dựng; `Shutdown` hai lần.
- Cấy 23 lỗi vào phần mới: 7 lỗi sống lúc đầu (cuộc cất trong phép so, trường trung tâm, trường cloud, ba nhánh đường
  dẫn đến muộn / lượt đang chạy, `ApplicationClosing`, lưu trước khi gắn khung chat); thêm test, nay cả 23 đều đỏ.
- Rà tay: nút xoá xoá cả bản giữ; bản giữ không được đọc để hiện, gộp, xuất hay nối phiên; `history.log` không có tên
  file, đường dẫn, chữ chat; xoay file riêng theo tiền tố, `commands.log` không đổi; gói báo lỗi không gom `history.log`;
  `OnShutdown` ghi trước khi huỷ khung chat.

## Số đo (Linux, net10.0)

- `dotnet test`: 4728 / 4728, hai lượt (`--blame-hang-timeout 5m`).
- `-p:AllTestFrameworks=true`: 0 lỗi, 117 cảnh báo, không cảnh báo nào ở file test mới.
- Add-in 2024 đến 2027: 0 lỗi, 0 cảnh báo. Máy chủ: 164 / 164.
- Thử ngẫu nhiên trên mã cuối: bảy chế độ, hạt 1 đến 30000 và 700001 đến 730000 (420.000 chuỗi), bộ thử ở bản chép được
  sửa để ghi mọi hạt vi phạm rồi chạy tiếp: chỉ hạt 703831 (đông cuộc, một cửa sổ).

## Chưa kiểm được

Windows (khoá file, `File.Copy` / `File.Replace` khi file đang mở), net48 / net8 chỉ biên dịch, Revit thật (thứ tự sự kiện,
`CreationGUID`, file liên kết), hai cửa sổ Revit thật, CI. Nguyên nhân thật của F5 vẫn chưa biết.
