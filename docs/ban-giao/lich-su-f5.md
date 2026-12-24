# Lịch sử trò chuyện: lỗi F5 (mở lại file mới thì khung chat trống)

Nhánh `rvt/lich-su-f5`, tách từ `f2f4a4e`. **Chưa chạy trên Windows, Revit thật hay Claude Code thật; chưa đẩy, chưa có
CI.** Test độc lập: [`lich-su-f5-test.md`](lich-su-f5-test.md) (có sửa thêm hai điều kiện cho bản giữ). Nguyên nhân thật của F5 **chưa biết**: đợt này giữ lại nội dung để không mất, chữa các đường
sự kiện đáng ngờ và thêm nhật ký để phân định.

Báo lỗi: Revit 2024, bản 26.12.4, file mới từ mẫu, chat, lưu lần đầu, tắt, mở lại thì trống, không câu báo.

## Đã làm (S1 không làm)

- **S2, giữ một bản:** `ChatHistoryStore.Commit` (đường ghi duy nhất) thấy file trên đĩa mang mã tạo file khác mà nội dung
  không nằm trọn trong bản sắp ghi thì chép sang `<mã>.json.hong` rồi mới thay hay xoá. Chép không được thì không ghi,
  báo câu "chưa lưu được" sẵn có, thử lại sau. Bản giữ không bao giờ được hiện, gộp hay nối phiên. 1 bản mỗi file, 30
  ngày, ba nút xoá xoá luôn. Lịch sử chắc chắn không có câu nào của khách thì không đè bản giữ đang có.
- **S3:** đọc lại danh tính ở `ViewActivated`, `DocumentOpened`, `DocumentClosing`, không dùng bản nhớ tạm. Trường đọc
  hụt giữ giá trị đã biết; chỉ "Lưu thành" mới được đổi file cloud / trung tâm thành file thường. `DocumentOpened` không
  đổi khung chat và không nhớ tài liệu chưa xem (file link). Đường dẫn hay mã tạo file đến muộn mà khách chưa gõ gì thì
  mở lại như mở file.
- **S4:** `ApplicationClosing` chỉ ghi; gỡ sự kiện ở `OnShutdown`.
- **S5:** `logs\history.log`, cùng giới hạn cỡ / số file với nhật ký lệnh.
- Tách `HistoryEventRouter` (Chat.Core) để test đúng thứ tự sự kiện.

## Quyết định tự chọn (chủ dự án xem lại)

| Quyết định | Hệ quả |
|---|---|
| Bản giữ dùng chung chỗ `.json.hong` với bản file hỏng | Mỗi file chỉ một trong hai; cái mới đè cái cũ, trừ file hỏng (xem "Bổ sung 23/12") |
| "Đã nằm trọn" = mỗi cuộc cũ là phần đầu của một cuộc trong bản mới | Không chắc thì giữ bản |
| Nhận ra "đã xoá ở cửa sổ khác" bỏ qua bản giữ đọc được mà không chứa tin của cửa sổ đang hỏi | Không có điều này thì một bản giữ tạo sau khi xoá làm nội dung đã xoá sống lại ở cửa sổ kia |
| ~~Xoá một cuộc xoá cả bản giữ~~ Đã đổi 23/12: chỉ gỡ đúng cuộc đó (xem [`lich-su-sua-nho.md`](lich-su-sua-nho.md)) | Các cuộc khác trong bản giữ còn nguyên |
| Nhật ký ở file riêng `history.log`, **không** vào "gói báo lỗi" | Khi cần phải gửi tay file này; không làm ngập `commands.log` |
| Đường dẫn đến muộn mà khách đã gõ thì theo luật lưu lần đầu (gộp) như cũ | Ca gần như không xảy ra |

## Giới hạn đã biết

- **File hỏng mới không được cất** khi đang có bản giữ còn đọc được (chốt 23/12): nó nằm nguyên chỗ tới lần lưu sau ghi đè;
  phần hỏng (và câu của khách trong đó, nếu có) mất.
- **Chỉ giữ một bản.** Nếu nguyên nhân F5 là Revit đổi mã tạo file ở mỗi lần mở, thì mỗi lần bạn mở lại rồi chat, bản giữ
  là lịch sử của **lần liền trước**; các lần trước nữa mất.
- Bản giữ không tự hiện. Khách thấy khung chat trống như trước; nội dung cũ nằm trong thư mục lịch sử 30 ngày.
- Bạn gõ lúc lịch sử đang bị chương trình khác giữ, đóng file, mở lại, **tắt "Lưu lịch sử"** rồi đóng: câu gõ lúc bận mất
  (hạt 703831, có từ trước). S2 không che được vì không có mã tạo file khác.
- File lịch sử do bản add-in mới hơn ghi: xoá một cuộc không đụng file đó, cũng không xoá bản giữ cạnh nó.
- Xoá một cuộc: các ca bản giữ còn sót hay bị xoá cả, và ca file chính hỏng vẫn báo "đang bận", ở
  [`lich-su-sua-nho.md`](lich-su-sua-nho.md) mục "Giới hạn đã biết".
- Đường dẫn đổi (không phải mã tạo file) thì lịch sử cũ nằm dưới tên băm khác: không mất, không hiện, không có bản giữ.

## Đọc nhật ký để phân định F5

So phiên đầu (lúc chat và lưu) với phiên mở lại (khác `pid`). `key` là mã file lịch sử, `file` / `mine` / `disk` là mã tạo
file đã băm.

| Thấy | Ca |
|---|---|
| Phiên sau: `read … result=OtherFile`, `mine` khác `disk`; sau khi chat có `kept` (lần sau nữa: `kept-overwritten`) | Revit đổi mã tạo file. Lịch sử cũ còn trong `<key>.json` (chưa chat) hay `.json.hong` |
| Phiên sau: `result=NotFound` với `key` khác `key` của dòng `write` phiên trước | Danh tính đổi (đường dẫn, hoặc `kind` File / Central / Cloud khác nhau) |
| Phiên trước không có `write … result=created` / `written` cho file đó | Chưa từng ghi: xem có `DocumentSavedAs status=Succeeded` không, `write … result=failed` hay `error` không |
| Chỉ có `ViewActivated kind=Unsaved`, không có dòng `kind=File` nào sau đó | Revit không cho đọc đường dẫn |
| `ViewActivated kind=Unsaved` rồi `DocumentOpened … kind=File` | Đường dẫn đến muộn (ca đợt này đã chữa) |
| `result=Busy` / `Unreadable` / `Expired` / `Linked` / `Newer` / `Off` | Đúng như tên; các ca này (trừ `Off`) có câu báo trong khung chat |
| `result=Loaded` mà khung chat vẫn trống | Lỗi ở phần hiện: gửi nhật ký |
| `error | where=… | type=…` | Lỗi bị nuốt ở bước đó |

Mỗi dòng `ViewActivated`, `read`, `write` chỉ ghi khi khác lần trước (bắt đầu lại sau khi đóng một file).

## Test

- Mới: `LichSuF5Tests` (bản giữ, thứ tự sự kiện, nhật ký).
- `HistoryRandomTests` thêm bất biến: bị thay vì mã khác thì còn ở file mới hay bản giữ; đã xoá thì không còn ở bản giữ.
  Nới đúng hai chỗ, đều là hệ quả của S2: bản giữ bị bản giữ mới đè; nút xoá (một cuộc, file này) xoá luôn bản giữ.
- Chạy tay `AICHAT_HISTORY_SEEDS=30000` (hạt 1 đến 30000) cả bảy chế độ, trên mã S2 (`7933122`; phần sau không đổi đường
  đọc / ghi mà bộ thử đi qua): không vi phạm. Khoảng 700001 đến 730000 chưa chạy lại hết; chạy riêng 703831, 726089,
  729876: chỉ 703831 còn vi phạm (chế độ đông cuộc một cửa sổ), giống hệt trên `f2f4a4e`.
- Đổi ở test cũ (hệ quả của S3 / S2):

| Test | Cũ → mới |
|---|---|
| `Static_HistoryHost_ForgetsAFileOnlyWhenRevitReallyClosedIt` | kiểm `Status` + `CloseDocument` trong `HistoryHost` → `HistoryHost` chuyển `Status`, thứ tự kiểm ở `HistoryEventRouter` |
| `Static_BothHosts_MatchTheCloseEventsTheSameWay` | `DocumentCloseTracker` ở `HistoryHost` → ở `HistoryEventRouter` |
| `EveryPlaceThatWritesDeletesOrRenames_IsOnTheReviewedList` | thêm hai dòng chép bản giữ |

## Chưa kiểm được

Revit thật (thứ tự sự kiện thật, `CreationGUID`, file link), Windows (khoá file, chép đè file đang mở), net48 / net8 chỉ
biên dịch, hai cửa sổ Revit thật. Checklist: [`../checklist-lich-su.md`](../checklist-lich-su.md) phần L đến O.

## Bổ sung 23/12/2026: file hỏng không đè bản giữ còn đọc được

Chủ dự án chốt "Không đè", vẫn "Giữ 1" bản mỗi file dự án. Nhánh `rvt/tmda-gop-23-12b`. **Chưa chạy trên Windows / Revit
thật, chưa đẩy, chưa có CI.**

Luật (ở `ChatHistoryStore`):

- "Còn đọc được" (`IsWorthKeeping`): đọc trọn hay một phần theo định dạng lịch sử và có ít nhất một câu của khách trong phần
  đọc được; hoặc do bản add-in mới hơn ghi. Bản giữ đang bị giữ / từ chối quyền: báo bận, không đổi gì, thử lại sau.
- `KeepDamaged` (không đọc được): không đổi tên, file hỏng nằm nguyên chỗ; lần lưu có nội dung ghi đè. Lần lưu cuộc trống
  không xoá nó (`Commit`).
- `CopyDamaged` (hỏng một phần): không chép, phần đọc được vẫn hiện và đi tiếp.
- `KeepReplaced` (mã tạo file khác): như cũ, bản mới thay bản giữ. Riêng bản hỏng một phần mà mọi câu đọc được đã nằm trong
  bản mới thì không đè bản giữ còn đọc được.
- Bản giữ không bị đụng: nguyên byte, nguyên giờ sửa (30 ngày tính từ lúc giữ nó).
- Bản giữ cũng hỏng, rỗng hay không có câu của khách: như cũ.
- Nhật ký: `keep-skipped | key=… | why=damaged|partly`, một dòng cho mỗi file hỏng tới khi đóng file.

Lời văn (đã duyệt 23/12/2026):

| Chỗ hiện | Câu |
|---|---|
| File hỏng (cả hay một phần) không được cất vì bản giữ cũ hơn được giữ (`ChatTexts.HistoryDamagedOlderCopy`) | "Lịch sử cũ của file này bị hỏng nên mình không hiện được. Trên máy bạn vẫn còn một bản cũ hơn." |

Sửa ở lượt test độc lập ([`lich-su-f5-khong-de-test.md`](lich-su-f5-khong-de-test.md)): câu trên chỉ hiện khi bản giữ còn
quý; file chỉ có byte trống vẫn được dọn ở lần lưu cuộc trống như trước.

Với ca hỏng một phần, phần đọc được vẫn hiện nên "không hiện được" chỉ đúng với phần hỏng (câu cũ cũng vậy).

Test cũ đổi theo chốt (không bài nào bị bỏ):

| Test | Cũ → mới | Lý do |
|---|---|---|
| `AnUnreadableGarbageFile_StillReplacesTheKeptCopy` → `…_NeverReplacesAReadableKeptCopy` | rác đè bản giữ → bản giữ nguyên | đúng điều đã đổi |
| `…DamagedPartHasCustomerText_IsStillCopied` → `…_NeverOverwritesAReadableKeptCopy` | chép đè → bản giữ nguyên | đúng điều đã đổi |
| `TheJournal_SaysWhenAKeptCopyIsOverwritten` | làm bản giữ hỏng trước hai bước `damaged` / `partly` | chỉ khi đó file hỏng mới còn đè |
| `HistoryLossTests.AnEmptyFile_DoesNotReplaceTheCopyAlreadyKept` | câu `HistoryDamaged` → câu mới | bản cũ hơn được giữ nên câu "giữ một bản 30 ngày" sai |

Test mới: `LichSuF5Tests.KhongDe.cs`; `HistoryRandomTests` thêm hai bài có thao tác làm hỏng file và bất biến "bản giữ còn
đọc được không bị thay bằng nội dung hỏng".
