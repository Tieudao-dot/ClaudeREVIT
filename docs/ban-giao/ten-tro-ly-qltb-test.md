# Test phần gỡ liên hệ khỏi Sheet (15/12/2026)

Nhánh `rvt/ten-tro-ly-qltb-test`, tách từ `rvt/ten-tro-ly` @ `5b8579e`. Agent test chưa viết phần này. Không sửa mã sản phẩm.

## Phạm vi đã đổi giữa chừng

Chủ dự án đổi cách gỡ hai ô cũ trong Sheet thành xoá hẳn dòng, một agent khác đang sửa mã đó. Vì vậy phần xoá ô cũ (`xoaOTongQuanDaGo_`,
`go-o-lien-he.test.js`, xoá nội dung cột A–C) CHƯA TEST, chờ commit mới. Phần tớ đã cấy lỗi trên mã xoá nội dung cũ (kiểm nhãn, xoá dòng, giới hạn
cột) chỉ để tham khảo: 8 lần cấy đều làm test đỏ, nhưng không còn giá trị khi mã đổi. File test thử phá bổ sung viết cho mã cũ đã bỏ, không commit.

## Đã kiểm

- Đúng 3 test bị xoá giữa `88c0fd5` và `5b8579e`: hai ở `lien-he.test.js` (đổi tên thành `phien-ban-moi-nhat.test.js`: "chỉ điền một trong hai ô liên hệ", "chữ liên hệ được làm sạch") và
  `AddinInfoTests.ContactFromTheSheet_…`. Các test còn lại chỉ đổi tên / sửa nội dung (đối chiếu danh sách tên phương thức trước và sau). Test JS: 121 → 127; thêm test lệch phiên bản
  (`NewAddinWithOldServer_…` 7 ca, `NewServerWithoutLienHe_…`) và tooltip, dòng "Phiên bản mới".
- Lệch phiên bản: add-in mới + máy chủ cũ còn gửi `lienHe` (bảy dạng, kể cả sai kiểu): bỏ qua, chữ ký đúng, trạng thái không đổi (test sẵn có). Máy chủ mới không có `lienHe`: máy Active vẫn Active (test sẵn có).
  Add-in CŨ (`88c0fd5`, `DeviceReply.cs`): thiếu khoá `lienHe` đọc ra `JsonValue.Missing`, không phải Object hay Null nên `ContactReported = false`, giữ liên hệ nhớ lần trước, không ném lỗi (đọc mã, không dựng test chạy
  mã cũ). File trạng thái cũ còn `lienHeTen` / `lienHeSo`: bỏ qua (test `StateFile_ReadsLatestVersionBack_AndIgnoresTheOldContactKeys`).
- Thẻ "Phiên bản mới": `UpdateNoDownload(AddinInfo.DefaultContactInfo())` ra "Liên hệ … qua Zalo / số điện thoại: … để được hỗ trợ."; không có liên hệ thì rỗng. Tooltip kích hoạt ghi "mục Giới thiệu trong Cài đặt". Đọc mã và test sẵn có.
- Chữ máy chủ không vào lời gửi Claude: không thêm đường mới (phần liên hệ chỉ lấy từ `AddinInfo` ghi sẵn). Chữ ký: không đổi mã kiểm chữ ký, khoá `lienHe` lạ nằm trong phần đã ký.
- `MayChu.js` khớp `src`: chạy `node server/apps-script/test/tao-mot-file.js`, `git diff --exit-code server/apps-script/mot-file` sạch.
- Cấy lỗi phía add-in (hoàn nguyên sau mỗi lỗi, `git status` sạch): (C1) bỏ qua `lienHe` sai kiểu thì kết thúc phân tích: 1 test đỏ trong `DeviceContactTests`; (C2) `UpdateNoDownload` luôn rỗng: 2 test đỏ; (C3) đọc file trạng thái cũ làm hỏng: 1 test đỏ. Cả ba bị bắt.

## Kết quả chạy

- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): 4230 đạt, 0 lỗi.
- `-p:AllTestFrameworks=true`: biên dịch đủ ba nền, 0 lỗi (Linux không chạy được net48 / net8).
- Build add-in 2024, 2025, 2026, 2027: 0 lỗi, 0 cảnh báo.
- `node --test "server/apps-script/test/*.test.js"`: 152 đạt, 0 lỗi (trên commit `5b8579e`, gồm cả test xoá ô cũ sẽ đổi).

## Lỗi tìm được

Không có lỗi mức cao hoặc thấp ở phần đã test (chưa sửa gì). Hai nhận xét nhỏ, không phải lỗi:

1. `CLAUDE.md` còn nhắc cũ: dòng "`DeviceStatus.Contact`" (đợt UX bước 2) và "`DeviceContact.cs`" (đợt UX 1a). Phương án: sửa chữ, thuộc phạm vi tài liệu.
2. Hai chỗ ở mã xoá ô cũ (sẽ đổi) coi ô công thức cột A tính ra đúng nhãn là khớp; Sheet giả không tính công thức nên không kiểm được. Nên xem lại khi viết lại bản xoá dòng.

## Chưa kiểm được

Phần xoá ô cũ (xem trên, chờ commit mới); Google Sheet thật; Revit thật; Claude Code thật; CI; net48 và net8 chạy thật; add-in cũ chạy thật với phong bì mới (chỉ đọc mã).

---

# Lượt 2: test phần xóa hẳn dòng (commit `d8a8a5b`)

Gộp `origin/rvt/ten-tro-ly` @ `d8a8a5b` vào nhánh này (không xung đột). Phần "chưa test" ở trên nay đã test; phần cấy lỗi trên mã xóa nội dung cũ không còn giá trị.

## Đã kiểm (xóa dòng `xoaOTongQuanDaGo_`)
- Test sẵn có của `go-o-lien-he.test.js` (12 test) phủ: chỉ trang Tổng quan, nhãn khớp nguyên văn, nhãn trùng chỉ dòng đầu, không thấy thì không làm gì, chạy lại không hại, xóa từ dưới lên, dòng còn lại dịch lên đúng,
  đọc theo nhãn đúng sau khi dịch, định dạng chữ giữ, dòng có công thức không xóa kèm dòng báo, dòng báo đúng.
- Test thêm (xanh, đã commit) `server/apps-script/test/go-dong-pha.test.js`, 4 test: chín nhãn trông giống (NBSP, rộng bằng 0, toàn chiều rộng, chữ Kirin, gạch chéo khác, BOM, dấu tổ hợp rời) không bị xóa; dòng xa 399 – 402
  (hai dòng bị xóa, dòng kề dịch lên, số dòng báo là số TRƯỚC khi xóa); trang đổi tên có dấu cách thừa không bị đụng; dòng kề giữ dữ liệu cột B, C và ô "Bản mới nhất" đã gõ vẫn đọc đúng sau khi dịch.
- Cấy lỗi (thư mục tạm riêng, hoàn nguyên, mã trong repo không đổi), nền 153 đạt: xóa từ trên xuống (+5 đỏ), bỏ kiểm công thức (+2), khớp bằng `trim` (+3), khớp bằng NFKC (+2), xóa mọi dòng khớp (+2), xóa ở trang khác (+11),
  khớp bằng `indexOf` (+4), chỉ kiểm công thức ở cột A (+2), khớp không phân biệt hoa thường (+2). Cả chín bị bắt. (Một test `mau.test.js` đỏ ở mọi lần trong thư mục tạm vì phụ thuộc đường dẫn repo; trong repo đạt.)
- Hướng dẫn 10.2 (`huong-dan-chu-du-an.md`): nói rõ "Việc xoá dòng không hoàn lại được: cậu cần giữ số điện thoại cũ ở đâu thì chép ra trước khi chạy", xóa từ dưới lên, chỉ đúng hai dòng, nhãn khớp nguyên văn, nhắc kiểm công thức / vùng
  đặt tên trỏ số dòng. Đạt.
- Câu thẻ lời chào: đủ ("Liên hệ Tên Giả qua Zalo / số điện thoại: 0900000000 để được hỗ trợ."), thiếu tên ("Liên hệ qua Zalo / số điện thoại: … để được hỗ trợ."), thiếu số ("Liên hệ Tên Giả để được hỗ trợ."), trống (chỉ "Đã có bản mới 0.2.0."): đều có test ở `GreetingAndExpiryTests`. Đạt.
- `MayChu.js` sinh lại khớp `src`.

## Kết quả chạy
`dotnet test` net10.0: 4230 đạt, 0 lỗi. `AllTestFrameworks=true`: biên dịch 0 lỗi. Build bốn đời 2024 – 2027: 0 lỗi, 0 cảnh báo. Node: 160 đạt, 0 lỗi.

## Lỗi và nhận xét (không sửa mã sản phẩm)
Không có lỗi. Nhận xét: nhãn khớp mà dòng có công thức thì mã báo "giữ nguyên" rồi dừng cho nhãn đó (không thử dòng khớp thứ hai bên dưới); nếu có hai dòng cùng nhãn, dòng giá trị thật ở dưới vẫn còn. Đúng chốt (chỉ dòng đầu khớp), ghi để chủ dự án biết.
Điểm "dòng có công thức không xóa" đang chờ chủ dự án duyệt. `CLAUDE.md` còn nhắc `DeviceStatus.Contact` và `DeviceContact.cs` (chữ cũ; sửa chữ nếu muốn).

## Chưa kiểm được
Google Sheet thật (xóa dòng, công thức tính ra nhãn, vùng đặt tên / bảo vệ), Revit thật, Claude Code thật, CI, net48 / net8 chạy thật, add-in cũ chạy thật với phong bì mới.

**Cập nhật:** chủ dự án chốt dòng có công thức VẪN XÓA (khác `d8a8a5b`). Phần kiểm "dòng có công thức không xóa" (test sẵn có thứ 12, cấy lỗi bỏ kiểm công thức, nhận xét dòng khớp thứ hai) CHƯA TEST lại, chờ commit mới.

---

# Lượt 3: phần công thức (commit `db25c41`)

Gộp `origin/rvt/ten-tro-ly` @ `db25c41` (không xung đột). Đoạn "dòng có công thức không xóa / chờ commit mới" ở lượt 2 nay thay bằng lượt này.

## Đã kiểm
- Test của agent làm (`go-o-lien-he.test.js`) phủ: cột A là công thức tính ra đúng nhãn thì xóa; ô khác của dòng có công thức, cột A nhãn thật thì xóa; công thức tính ra nhãn lệch (thừa dấu cách) thì giữ; dòng đầu khớp có công thức + dòng thứ hai trùng nhãn thì chỉ dòng đầu bị xóa;
  dòng báo có ghi chú "dòng có công thức, " khi có công thức và không có khi không.
- Ba điểm agent làm nêu: mã đọc nhãn bằng `getValues` và chỉ nhận kiểu chuỗi (`typeof … === 'string'` và bằng nhãn); công thức cột A trả chuỗi rỗng hoặc cột A rỗng thì không khớp, không xóa; ô lỗi (`#REF!`, `#N/A`) trả về chuỗi lỗi khác nhãn nên không khớp, số cũng không.
  Trước lượt này chưa có test riêng cho ba điểm đó; đã thêm (xanh, đã commit) vào `go-dong-pha.test.js`: một test cho công thức trả `''`, cột A rỗng, `=#REF!`, `=NA()`, công thức ra số (không dòng nào bị xóa, không dòng báo), một test hai dòng (một công thức, một giá trị, nhãn thứ hai nằm trên) xóa đúng, không lệch.
  Giới hạn: Sheet giả không tính công thức, giá trị tính sẵn do test đặt; ô lỗi thật của Google Sheet trả chuỗi `#REF!` qua `getValues` (đúng tài liệu Google, chưa chạy thật).
- `go-dong-pha` của lượt 2 vẫn xanh với mã mới (6 test sau khi thêm).
- Cấy lỗi (thư mục tạm, hoàn nguyên, nền 157 đạt, 1 đỏ sẵn do `mau.test.js` phụ thuộc đường dẫn): bỏ ghi chú công thức (+3 đỏ), xóa cả dòng trùng thứ hai (+3), giữ lại bước "giữ nguyên dòng có công thức" (+4), chấp nhận chuỗi rỗng / ô khác khi khớp (+15). Cả bốn bị bắt.

## Kết quả chạy
`dotnet test` net10.0: 4230 đạt, 0 lỗi. `AllTestFrameworks=true`: biên dịch 0 lỗi. Build bốn đời: 0 lỗi, 0 cảnh báo. Node: 164 đạt, 0 lỗi. `MayChu.js` khớp `src`.

## Lỗi, chưa kiểm
Không có lỗi. Lưu ý: công thức tính ra nhãn nhưng lỗi trong vùng khác ngoài cột A–C không ảnh hưởng. Chưa kiểm: Google Sheet thật (xóa dòng công thức, giá trị trả về của `getValues` với ô lỗi), Revit thật, CI, net48 / net8 chạy thật.
