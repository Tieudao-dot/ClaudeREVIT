# Lịch sử trò chuyện, đợt 2: test độc lập

Nhánh `rvt/lich-su2-test`, tách từ `rvt/lich-su2` @ `ea07a30`. Mã cần test: `f0c2f07..ea07a30`. **Kết quả: KHÔNG ĐẠT**, vì một
đường mất dữ liệu mới do đợt 2 (mục 1). Chỉ thêm test, không sửa `src/`. Chưa đẩy, chưa có CI.

## 1. Đường mất dữ liệu mới: chỉ mở file là lịch sử mới hơn bị ghi đè (chờ chủ dự án chọn)

Đợt 2 đổi thứ tự trong `SwitchTo`: dùng lại cuộc kẹt (`Revive`) **trước** `RetryUnsaved`. Cuộc dùng lại được ghi ngay lúc mở,
đọc file theo mã tạo file, thấy "file khác" thì ghi đè, **không qua hàng rào giờ ghi** của `ReplacesOtherFile`.

1. Cửa sổ 1: file lịch sử đang bị giữ; mở bản chép đè (mã tạo file G) ở đường dẫn B, gõ "new1", đóng file.
2. Cửa sổ 2: ở đường dẫn B là một file khác (mã T), chat "third1", lịch sử ghi được.
3. Cửa sổ 1: bản G lại nằm ở đường dẫn B, **chỉ mở, không gõ gì**: "third1" bị xoá khỏi đĩa, không lấy lại được.

Đã chạy đúng kịch bản bằng test tạm: `f0c2f07` giữ "third1" (nó nằm lại tới khi khách gõ ở bản G), `ea07a30` mất. Cần hai cửa
sổ Revit và đổi file ở cùng đường dẫn hai lần: hiếm, nhưng trái với câu "không chắc thì giữ như cũ" của bàn giao.

Phương án (chưa thử, chưa viết): (a) chỉ dùng lại trước khi giờ ghi của file còn đúng `BlockedFileTime`, không thì giữ thứ tự
cũ (đề xuất); (b) trả lại thứ tự cũ, chấp nhận H4 còn một ca; (c) nhận là giới hạn.

## 2. Hạt 12047: đúng là hành vi cố ý, cần chủ dự án xác nhận

Lịch sử ở đường dẫn A là của file đã bị "Lưu thành" đè lên. Mở file mới ở A lúc file lịch sử bận, chat, đóng: cuộc mới thay
lịch sử cũ. `f0c2f07` còn giữ câu cũ trên đĩa (không hiện cho khách) tới lần chat kế tiếp ở file đó, rồi cũng bỏ; đợt 2 bỏ
ngay lúc ghi cuộc kẹt. Khi file không bận thì cả hai bản đều bỏ lịch sử cũ ở tin đầu. Bàn giao ghi đây là "Quyết định tự
chọn"; vì có xoá dữ liệu nên chủ dự án cần duyệt.

## 3. Có từ trước đợt 2 (không sửa)

| Hạt | Ca |
|---|---|
| 703831 | Tin gõ lúc file lịch sử bận, đóng file, mở lại, **tắt lưu** rồi đóng: tin đó mất (`f0c2f07` cũng vậy; bộ thử đã ghi "đã chấp nhận" ở chế độ mở rộng) |
| 726089, 729876 | File khác chép đè lúc lịch sử bận, chat: lịch sử cũ bị thay (đỏ cả trên `f0c2f07`; bộ thử ghi "chưa thử ca này") |

## 4. Đã làm

- `LichSu2Tests.DocLap.cs` (8 bài): hàng rào "thay lịch sử file bị chép đè" (không có mã tạo file, file thứ ba mở mà không ghi,
  chỉ biết qua Save As, giờ lấy ở lần đọc hụt đầu), thẻ "Cuộc mới" giữa hai file chưa lưu, xoá một cuộc sau khi cửa sổ kia
  đã xoá, đường ghi (quá 16 MB, cuộc cất quá 200 tin).
- `HistoryRandomTests`: phần "tha" file chép đè chỉ tha câu mất đúng lúc đó (trước tha mãi mọi câu từng nằm trong file).
- Test cũ đổi: khớp bảng trong bàn giao đợt 2, không thấy bài nào bị nới hay bỏ mà không ghi.
- Windows: rà test mới, không thấy chỗ dựa riêng vào Linux (chưa chạy trên Windows).

## 5. Số đo (Linux, net10.0)

- 4604 / 4604, ba lượt. `AllTestFrameworks`: 0 lỗi, 120 cảnh báo. Add-in 2024 đến 2027: 0 lỗi. Máy chủ: 164 / 164.
- Thử ngẫu nhiên: sáu chế độ, hạt 1 đến 30000 và 700001 đến 730000 (360.000 chuỗi): 4 hạt vi phạm (12047, 703831, 726089,
  729876). Hai chế độ đông cuộc chạy lại sau khi siết phần "tha": chỉ còn 703831.
- Cấy 44 lỗi: trước khi thêm test 16 lỗi sống, sau đó còn 7:
  - `StampCode` trong `ReplacesOtherFile`: cần tranh chấp ghi rồi bận ngay, không dựng được nếu không thêm móc vào mã;
  - `HasContent`, `retained`: hàng rào dự phòng / đã được lọc từ lúc đọc;
  - `Foreign` không đặt lại (2 chỗ), cờ chờ tin đầu không đặt lại khi xoá: không đổi được gì khách thấy trong các đường đã xét;
  - "Cuộc mới" không làm dấu đổi: thẻ đang mở thì không gửi được tin, nên không có gì để mất.
  - Ngoài ra: bỏ mã lịch sử khỏi dấu của thẻ cũng sống (lưu lần đầu khi thẻ mở thì thẻ im lặng, chưa có test giữ).

## Chưa kiểm được

Windows (khoá file, giờ ghi của file bị giữ), net48 / net8 chỉ biên dịch, Revit thật, hai cửa sổ Revit thật. Đi và về với bản
cũ: agent khác đã đo.

## Đã sửa sau lượt test (phương án a, mục 1)

- `SwitchTo` chỉ dùng lại cuộc kẹt trước khi giờ ghi của file còn đúng lúc đọc hụt; không thì ghi trước như `f0c2f07`.
- Cuộc kẹt được dùng lại mà khách chưa gõ (kể cả khi lúc mở lại file còn bận, lần ghi đến sau) đi qua cùng hàng rào
  `ReplacesOtherFile` như cuộc đã đóng; không qua thì cất vào lịch sử trên đĩa, không thay.
- Đã rà các đường ghi: đóng Revit, đóng file, thử lại cuộc kẹt đều qua `Save` nên qua hàng rào; đổi tên và xoá lẻ chỉ chạy
  khi đã đọc được file; Save As thì gộp, không thay; bật lại lưu chỉ thay khi khách đã gõ ở cuộc đó. Còn một ca có từ trước:
  cuộc đang mở khách đã gõ (hạt 15459, xem bàn giao đợt 2).
- Test: `LichSu2Tests.DungLai.cs` (hai cửa sổ, đóng Revit / đóng file / đổi file, lúc file còn bận, H4 một cửa sổ, thẻ "Cuộc
  mới" khi file lưu sang tên khác). Cấy lại ba lỗi (bỏ mã lịch sử khỏi dấu của thẻ, bỏ hàng rào cho cuộc dùng lại, bỏ điều
  kiện giờ ghi) đều đỏ.
- `HistoryRandomTests`: thêm chế độ "chép đè" với bộ kiểm riêng; sáu chế độ cũ và phần "tha" đã siết không đổi.

## Kết luận mới (lượt 2, sau bản sửa và sau khi gộp chặn `@`): ĐẠT phần local, chờ CI

Thay cho "KHÔNG ĐẠT" ở đầu file. Kiểm `eacad80..f2f4a4e` rồi gộp `rvt/fb-chan-file-mention-test` @ `61d93c1`.

- **Ca cũ (mục 1):** đã hết. Chỉ mở lại file, đổi file, đóng file, đóng Revit, tắt bật lưu, "Cuộc mới", lưu thành tên khác,
  xoá cuộc kẹt đều giữ lịch sử của file kia. Gõ rồi thì theo quy tắc sẵn có: lịch sử là của file đang mở, gồm câu kẹt và câu
  mới; gõ lúc bận rồi đóng thì giữ cả hai. Không thấy đường mất dữ liệu mới.
- **Test thêm:** `LichSu2Tests.Pha.cs` (thử phá `Reopened`, `Revive(onlyIfUntouched)`, `untyped`, `Fold`),
  `LichSu2Tests.HatConLai.cs` (một bài tên riêng cho mỗi ca còn vi phạm, khẳng định hành vi hiện nay, xét ở việc F5).
- **Gộp:** `build.ps1` giữ cả hai dòng checklist. Một test đỏ do gộp: danh sách nơi chạy `claude` của
  `FileMentionBlockTests` thiếu `ClaudeLocalDataCleaner.cs` (chỗ này đã dùng `ChildEnvironment`): thêm vào danh sách.
- **Cấy 18 lỗi ở phần sửa:** 14 đỏ. 4 sống: `untyped` không trừ `concurrent` (chỉ làm hàng rào chặt hơn),
  `AllowOverwrite` không đặt lại `Reopened`, so giờ khi cả hai đều không có file, `Revive` không đặt lại `Closed` (mã có từ
  trước): không đổi điều khách thấy trong các đường đã xét.
- **Điểm nhẹ, không sửa (đổi chữ / hành vi khách thấy):** ca hai cửa sổ, cuộc kẹt được mở lại mà chưa gõ và đã cất vào lịch
  sử của file kia: nút Đổi tên mờ và danh sách ghi "Lịch sử không được lưu lúc này (đang tắt, hoặc file chưa lưu)…" tới khi
  khách gõ.
- **Thử ngẫu nhiên:** bảy chế độ, hạt 900001 đến 930000 (210.000 chuỗi): 7 hạt vi phạm, đều thuộc hai ca đã biết (6 như
  703831, 1 như 15459).
- **Số đo (Linux, net10.0):** 4677 / 4677 ba lượt (có `--blame-hang-timeout 5m`); `AllTestFrameworks` 0 lỗi, 117 cảnh báo;
  add-in 2024 đến 2027 0 lỗi; máy chủ 164 / 164. Không có `pwsh` nên **chưa kiểm cú pháp `build.ps1`** bằng PowerShell.
- **Chưa kiểm được:** Windows, Revit thật, hai cửa sổ Revit thật, CI.
