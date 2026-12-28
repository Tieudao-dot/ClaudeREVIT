# Test độc lập: lịch sử trò chuyện, đợt sửa nhỏ 23/12/2026

**Kết luận: ĐẠT phần kiểm được trên máy cloud, sau một bản sửa.** Tìm một lỗi "cuộc đã xoá sống lại" do đợt sửa này
gây ra, đã sửa kèm test. Không đổi luật của bản giữ, không đổi câu chữ. Còn hai điều cần báo chủ dự án (mục "Còn lại", ý
1 và 4). Chưa chạy trên Windows hay Revit thật; chưa đẩy, chưa có CI.

Nhánh `rvt/lich-su-sua-nho-test`, tách từ `rvt/lich-su-sua-nho` @ `086fb1e`.

## Lỗi tìm được và đã sửa

**Cuộc đã xoá sống lại qua file tạm của file chính** (nhánh sửa nhỏ mới gây ra).

- Tái hiện: file chính chỉ còn một cuộc đã cất; còn một file `.json.<số>.tmp` (ghi hụt giữa chừng) chứa bản dài hơn của
  cuộc đó; đang tắt "Lưu lịch sử"; xoá cuộc đó. File chính bị xoá, file tạm được giữ theo luật "bản nói tiếp dài hơn" của
  bản giữ; lần đọc sau đưa file tạm về làm file chính và cuộc đã xoá hiện lại. Trước nhánh này mọi file tạm bị xoá.
- Sửa: file tạm của **file chính** mà gỡ xong vẫn còn câu khách của cuộc đã xoá thì xoá cả file tạm. Luật của `.json.hong`
  (và file tạm của nó) không đổi, không đổi câu chữ.

## Test thêm (`LichSuF5Tests.SuaNhoKiemLai.cs`)

- file tạm giữ bản dài hơn không đưa cuộc đã xoá về (4 ca: có / không giờ, bật / tắt lưu; hai ca tắt lưu đỏ trước khi sửa);
- ba dạng còn sót trong bản giữ đều có test đặt tên: "không giờ, không phiên" (`DeleteOne_WhenOnlyTheOpeningWordsMatch`),
  "bản nói tiếp dài hơn" (`DeleteOne_KeepsALongerContinuationUnderAnotherId`), "nhánh khác" (mới:
  `DeleteOne_KeepsAnotherBranchOfTheConversation`);
- cuộc đã cắt tin cũ; cuộc còn trong danh sách không bị gỡ; file tạm của bản giữ không bao giờ được đưa về làm lịch sử.

## Ba dạng còn sót trong bản giữ

Đọc mã thì ba dạng ở bàn giao là ba dạng gặp được trong thực tế ("không giờ" gồm cả ca hai phía lệch nhau: một phía có
giờ, một phía đã bị bản add-in cũ bỏ giờ). Về lý thuyết còn hai ca không đáng kể, không có test: một tin duy nhất quá
8 MB bị cắt chữ (hai phía không khớp chữ), và đoạn trong bản giữ không có câu nào của khách.

## Cấy lỗi (bản chép riêng, lọc `History`)

| Cấy | Bị bắt |
|---|---|
| bỏ bảo vệ cuộc đang hiện / cho đoạn thò quá cuối / bỏ đòi giờ / bỏ đòi cùng phiên | có |
| bản hỏng một phần không xoá cả / bản rỗng không xoá / không giữ giờ sửa | có |
| file hỏng thì luôn bỏ khỏi bộ nhớ / nhớ câu báo cả lúc đóng Revit / bỏ sửa file tạm | có |
| bỏ bảo vệ cuộc còn trong danh sách; đưa file tạm của bản giữ về | có (sau khi thêm test) |
| bỏ riêng `NoteOnDisk` hoặc riêng phần thêm vào `_everOnDisk` trong `Remember` | **không** (hai chỗ che cho nhau) |

## Số liệu

- Add-in Revit 2024 (trước), test net48 biên dịch, rồi 2025, 2026, 2027: 0 lỗi.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): 5442/5442. `-p:AllTestFrameworks=true`: 0 lỗi, 123 cảnh báo.
- `node --test "server/apps-script/test/*.test.js"`: 164/164.
- Ngẫu nhiên, hạt 500001 đến 530000, chín bài: bảy bài đạt nguyên trạng; hai bài dừng ở hạt 503369 và 503811 (ý 4 dưới),
  chạy lại trên bản chép riêng có miễn đúng ca đó thì đạt đủ 30000.

## Còn lại, chưa sửa (cần biết)

1. **Hai cửa sổ Revit, xoá cuộc cuối cùng:** trước đợt này bản giữ bị xoá nên cửa sổ kia nhận ra đã xoá. Nay bản giữ còn
   cuộc khác mà cửa sổ kia từng thấy thì nó không nhận ra và có thể ghi lại cuộc đã xoá. Bàn giao đã nêu; thuộc "xoá từng
   cuộc ở hai cửa sổ" chủ dự án đã để đợt 3. Chỉ đọc mã, chưa dựng test; muốn sửa phải đổi luật.
2. Lượt vừa xong mà file đã đóng / đang chờ đổi view, đúng lúc đó mới phát hiện file hỏng: câu báo hiện rồi bị thay ngay
   (có từ trước). File bị ghi đè ngay sau đó nên việc "đã nhớ là đã báo" không làm mất thêm lần báo nào.
3. Bất biến nới trong `HistoryRandomTests.NoKeptCopy`: tha mọi cuộc trong bản giữ mà câu khách cuối không thuộc cuộc vừa
   xoá (gồm cả "bản dài hơn" và "nhánh khác"). Đúng với luật hiện tại, không rộng hơn mức đó.
4. **Bộ thử ngẫu nhiên đỏ ở hạt 503369 và 503811, đỏ y hệt trên `4bf313d`** (có từ trước đợt này). Cả hai: câu gõ lúc file
   bận, cuộc đó được dùng lại khi đang tắt lưu rồi đóng file, nên mất. Bộ test đã coi ca này là chấp nhận ở chế độ
   Extended / Broken (`CloseDoc`) nhưng chưa miễn ở hai chế độ còn lại. Không sửa test trong repo (đổi là nới điều được
   kiểm). Chạy thêm trên bản chép riêng có miễn ca đó ở mọi chế độ để phủ đủ 30000 hạt.

## Chưa kiểm được

Windows, Revit thật; net48 / net8.0 chỉ biên dịch; hai cửa sổ Revit thật; khoá file, chỉ đọc và lối tắt kiểu Windows.
