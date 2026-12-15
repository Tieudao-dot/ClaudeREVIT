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
