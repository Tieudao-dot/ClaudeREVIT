# Test độc lập vẽ shop A3 (đọc DWG, DXF)

Nhánh `rvt/ve-shop-a3-kiem`, tách từ `rvt/ve-shop-a3` @ `b7c5b4d`. Chạy trên Linux; **chưa chạy trên Windows, Revit, AutoCAD
hay Claude Code thật; không tải được / không dùng file DWG mẫu công khai ở lượt này.**

## Cách đối chiếu

- DXF viết bằng script Python riêng (không dùng ACadSharp): layer chữ có dấu, tắt / đóng băng / không in / màu RGB; kiểu chữ
  TrueType, `.VnTime`, VNI, font trong dữ liệu mở rộng; mtext nhiều mã; kích thước ghi đè, đường kính, góc; block lồng vòng;
  thuộc tính; ba trang in, khung nhìn 1:20 và 1:100; xref, ảnh; đơn vị mm, m; bảng mã 1251, 1252, 1258, 936.
- DWG sáu đời do ACadSharp ghi, cắt cụt và lật byte; file rỗng, giả đuôi, rác, 40 bản DXF bị sửa ngẫu nhiên, chữ 3 triệu ký
  tự, 200 000 đoạn chữ, 800 000 đối tượng, 5 000 block gọi vòng, tên có ký tự đảo chiều / ngắt dòng.
- `strace`: chương trình phụ không mở xref hay ảnh trỏ ra thư mục khác.
- `check-package.ps1` chạy thật bằng pwsh trên `out/`: đạt (227 file, bốn đời). `build.ps1` đúng cú pháp. ACadSharp chỉ nằm
  trong `AIchatREVIT\cad\`, không có ở thư mục add-in Revit nạp; bộ cài chép đệ quy nên mang đủ `cad\` và giấy phép.

## Lỗi tìm và đã sửa

| Lỗi | Sửa |
| --- | --- |
| DXF trước 2007 bảng mã ANSI_1258 (tiếng Việt Windows): ACadSharp không biết bảng mã này, mọi chữ có dấu thành ký tự lỗi | Đổi cả file sang UTF-8 trước khi đưa cho thư viện (`DxfText.FromVietnameseCodePage`); gộp dấu tổ hợp. DWG không bị (bảng của thư viện có 1258) |
| `MText.PlainText` của thư viện để sót `\~ \L \O \K \S \W \Q \T \X \N ^I` trong chữ (rất hay gặp) | Tự bóc mã (`DxfText.Plain`) |
| mtext dài nhiều mã dở làm chương trình phụ chạy quá 75 giây | Cùng bản sửa trên (còn khoảng 10 giây) |
| Bản vẽ có ít chữ font cũ: bộ nhận nghi cả bản gộp thì giữ lại cả chữ ASCII ("KC-01", "1:50") và chữ Việt Unicode | Khi nghi cả bản chỉ giữ lại đoạn có ký tự ngoài ASCII và không có chữ Việt dựng sẵn (U+1E00–U+1EFF) |
| `build.ps1` chép checklist A3 không điều kiện: 2 bài `CiScopeTests` (chạy `build.ps1` bằng pwsh trên repo giả) đỏ; không có pwsh thì không lộ | Đưa vào danh sách chép chung (có kiểm file tồn tại) |
| DXF thiếu `EOF` bị báo hỏng cả file (giới hạn đã khai) | Đọc phần còn đối tượng, ghi rõ "CHỈ đọc được một phần", trạng thái "một phần" |

Test đổi có lý do: hai mẫu "DXF cắt nửa", "DXF mất đuôi" trong `BrokenOrFakeFiles_AreReported_AsDamaged` nay đọc một phần
(kiểm ở `CutDxf_WithObjects_IsReadInPart_AndSaysSo`); thay bằng mẫu cắt trước khi có đối tượng.

Cấy lỗi: 10 lỗi, test bắt 9. Không bắt được: bỏ bước gộp dấu trong chương trình phụ (phía add-in cũng gộp khi làm sạch chữ).

## Còn lại, không sửa

- DXF gần 30 MB nhiều đối tượng nhỏ (800 000 điểm, 28 MB) tốn khoảng 1,4 GB bộ nhớ: quá trần 1 GB, trên Windows sẽ báo
  "bộ đọc không đọc được file này" (chưa thử). DWG hỏng có thể khiến thư viện xin nhiều GB; trần Job Object chặn (chưa thử).
- Chữ TCVN3 trong bản vẽ trước 2007 bảng mã 1258: chưa thử, có thể lọt nếu kiểu chữ không lộ tên font.
- DXF nhị phân bảng mã 1258 không được đổi mã.
- Số đo kích thước là số đo hình học, chưa nhân "hệ số đo" của kiểu (bảng kiểu kích thước có ghi hệ số).

## Quyết định tự chọn

1. Đọc một phần DXF bị cắt thay vì từ chối: có dữ liệu dùng được, trợ lý được dặn phải nói rõ và xin file đầy đủ.
2. Đổi mã 1258 bằng cách khai lại đời 2007 cho thư viện; bản tóm tắt vẫn ghi đời thật.

Không thêm con số hay chữ giao diện mới; bản tóm tắt cho trợ lý thêm một dòng "Lưu ý: file DXF thiếu dấu kết thúc…".
