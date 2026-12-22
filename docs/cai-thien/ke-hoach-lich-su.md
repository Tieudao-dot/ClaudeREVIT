# Kế hoạch: việc riêng "Lịch sử trò chuyện"

Trạng thái: **chủ dự án đã duyệt 22/12/2026, đang làm đợt 1.** Viết ngày 22/12/2026 trên nhánh `rvt/lich-su`.

## Chủ dự án chốt (22/12/2026, nút bấm)

| Câu | Chốt |
|---|---|
| 1. Đang tắt lưu mà xoá một cuộc | A: "Xoá thật trên máy" |
| 2. Hai cửa sổ Revit | A: "Sửa hai nút xoá lớn trước"; xoá từng cuộc chờ đợt 3 |
| 3. Bản Claude Code giữ | A: "'Xoá toàn bộ' dọn luôn", chỉ thư mục làm việc của add-in; dọn không được thì báo chưa xoá hết |
| 4. Lưu đè lên dự án đủ 20 cuộc | A: "Giữ hết, bỏ dần có báo"; câu báo đợt 2 đã duyệt 22/12/2026 ("Duyệt câu mới"): "Danh sách đã đầy nên mình bỏ cuộc trò chuyện cũ nhất để nhường chỗ cho cuộc mới." |
| 5. Phạm vi | B: "Cả ba đợt". Trước đợt 2 và đợt 3 gửi điểm cần chốt; đợt 3 gửi thiết kế, cách chuyển dữ liệu cũ, cách lùi bản trước khi viết . Chủ dự án gõ thêm cùng ngày: "Đợt 1 và 2 trước", nên xong đợt 2 thì hỏi lại rồi mới làm đợt 3 |

Câu chữ đợt 1: "Duyệt cả bốn". Xoá một cuộc: "Xoá luôn bản giữ lại" (`.hong` và file tạm của dự án đó). Các điểm "sẽ tự
chọn" còn lại: đồng ý. Câu báo "chưa xoá hết" của lệnh dọn là câu chữ mới, phải duyệt trước khi đẩy.

Hai câu "chưa xoá hết" của lệnh dọn (22/12/2026, đã duyệt): "Mình đã xoá lịch sử trong khung chat, nhưng một bản ghi trên
máy vẫn còn. Bạn thử lại sau nhé." và khi Claude Code quá cũ: "Mình đã xoá lịch sử trong khung chat, nhưng một bản ghi trên
máy vẫn còn. Bạn cập nhật Claude Code rồi xoá lại nhé."

Ràng buộc lệnh dọn: máy build không chạy lệnh này (chỉ `--version`, `--help`), test bằng FakeClaude; đường dẫn chỉ được là thư
mục làm việc riêng của add-in, không qua lối tắt, có test tĩnh chặn; đi qua lớp chạy tiến trình sẵn có; bản Claude Code không
có lệnh thì báo chưa xoá hết, không lỗi; chủ dự án thử trên máy thật.

Cách kiểm ghi cạnh từng khẳng định:

- **[test]**: tái hiện bằng test tạm trên máy cloud Linux (đã xoá sau khi chạy). Chưa chạy trên Windows / Revit thật.
- **[đọc mã]**: đọc mã, chưa chạy.
- **[tài liệu]**: tài liệu Claude Code đọc ngày 22/12/2026, chưa kiểm trên máy thật.

Viết tắt: `C` = `src/AIchatREVIT.Chat.Core/History/ChatHistoryController.cs`, `CC` = `…Controller.Conversations.cs`,
`S` = `…/ChatHistoryStore.cs`.

## (a) Làm đầu tiên: khách bấm xoá mà nội dung còn hay sống lại

### Thẻ hỏi và câu báo đang hứa gì (`ChatTexts.LichSu.cs`, `ChatTexts.Ux2C.cs`)

| Thao tác | Lời hứa |
|---|---|
| Xoá một cuộc | "Xoá cuộc trò chuyện này khỏi máy? Không lấy lại được." |
| Xoá lịch sử của file này | "Xoá … toàn bộ lịch sử trò chuyện đã lưu của file dự án này (kể cả các cuộc trò chuyện cũ…)?" Xong không báo gì |
| Xoá toàn bộ | "…của mọi file dự án trên máy này? Không lấy lại được." Xong: "Đã xoá toàn bộ lịch sử trò chuyện trên máy này." |
| Đổi tên | "Đã đổi tên thành …" |

### Đang tắt "Lưu lịch sử"

- **Xoá một cuộc:** chỉ bỏ trong bộ nhớ (`CC:341-343`; `Save` thoát ngay khi tắt, `C:778`). File trên máy còn nguyên. [test]
  - Đóng Revit hoặc đóng file rồi mới bật lại: cuộc đã xoá **hiện lại**. [test]
  - Bật lại trong cùng phiên, file dự án chưa đóng: lần ghi đó bỏ cuộc đã xoá khỏi file, **không** hiện lại. [test]
    (Bàn giao cũ ghi chung là "bật lại thì hiện lại".)
  - Tắt từ lúc mở Revit: danh sách không hiện cuộc trên đĩa nên không xoá lẻ được. [đọc mã]
- **Xoá lịch sử của file này, Xoá toàn bộ:** xoá thật trên đĩa dù đang tắt (`C:1057-1067`, `C:1098`). [test]
- **Đổi tên:** nút tắt, không có gì xảy ra (`CC:232`). [đọc mã]

### Bảng: khách bấm xoá xong thì nội dung còn ở đâu, có hiện lại không

Ô không ghi cách kiểm là [đọc mã].

| Trạng thái | Xoá một cuộc | Xoá lịch sử của file này | Xoá toàn bộ |
|---|---|---|---|
| Bật, bình thường, một cửa sổ | Hết | Hết (`.json`, `.hong`, `.tmp`) | Hết |
| Tắt lưu | **Còn trong `.json`, hiện lại** (trên) [test] | Hết | Hết |
| File bận lúc bấm | **Còn; hiện lại** nếu bận tới lúc đóng. Câu báo lại là "chưa lưu được… sẽ thử lại" [test] | Còn; có câu "chưa xoá hết" nhưng màn hình vẫn trống, lần ghi sau lặng lẽ đưa lịch sử cũ về danh sách [đọc mã] | Như cột trước, không tự xoá lại [đọc mã] |
| File bận từ lúc mở | Cuộc trên đĩa không hiện nên không xoá được | Thử xoá, không được thì báo | Như trái |
| File hỏng (đã thành `.hong`) | **Nội dung còn trong `.hong`** tới 30 ngày | Hết | Hết |
| Còn `.tmp` sót do tắt ngang | **Cuộc đã xoá còn trong `.tmp`** tới lần dọn (sau 1 ngày, lần mở Revit sau) [test] | Hết | Hết |
| File của bản mới hơn | Không đụng file (chỉ xoá được cuộc tạo trong phiên) [đọc mã] | Xoá được [test] | Xoá được [đọc mã] |
| Thư mục hoặc file là lối tắt | Không đụng file | **Không xoá gì, không báo gì** [test] | **Không xoá gì mà báo "Đã xoá toàn bộ"** [test] |
| Dự án chưa lưu | Chỉ có trong bộ nhớ, hết | Hết | Hết |
| **Cửa sổ Revit thứ hai đang mở** | **Sống lại** khi cửa sổ kia lưu hay đóng [test] | **Sống lại cả file** [đọc mã, cùng cơ chế dòng bên phải] | **Sống lại**, kể cả khi cửa sổ kia mở dự án khác và không gõ gì thêm [test] |
| Cuộc kẹt trong bộ nhớ (chưa lưu được) | Không nằm trong danh sách | Được bỏ (`C:1059`) | Được bỏ (`C:1095`) |
| Đã "lưu thành" tên khác | Bản dưới tên cũ còn | **Bản dưới tên cũ còn**, mở file cũ là thấy [test] | Hết |
| Đang hoàn tác từng bước | (nút chạy bình thường) | Màn hình không được dọn (`ChatViewModel.cs:630`), tin có thể được ghi lại (`C:1039-1083` không chặn lúc hoàn tác) [đọc mã; nút Hoàn tác mặc định tắt] | Như trái |

Nguyên nhân cửa sổ thứ hai: thấy file khác bản đã đọc (kể cả **không còn**), nó đọc lại, gộp "chỉ thêm" rồi ghi cả bộ nhớ của
nó (`C:793-799`, `C:491-495`). Add-in không phân biệt "chưa từng có" với "đã bị xoá". `DeleteProject`, `DeleteAll` cũng không
giữ khoá file (`S:516-555`). [đọc mã]

### Ngoài file lịch sử của add-in

- **Claude Code giữ bản riêng.** Nó ghi nguyên văn cuộc trò chuyện (cả kết quả lệnh và ảnh view đã gửi) ở
  `%USERPROFILE%\.claude\projects\`, không mã hoá, mặc định 30 ngày [tài liệu:
  [claude-directory](https://code.claude.com/docs/en/claude-directory)]. Add-in chạy `claude -p` có `--resume`, không có
  `--no-session-persistence` (`ClaudeCommandLine.cs:39-83`), và **không nút xoá nào đụng bản này**. [đọc mã]
- Nhật ký lệnh `logs\commands.log` (tên lệnh, tham số) cũng không bị xoá. File khách tự "Xuất" là của khách.

### Phương án sửa

1. **Xoá là ghi thật xuống đĩa, kể cả lúc đang tắt** (chỉ bỏ đúng cuộc đó, không ghi thêm tin mới). Cuộc trên đĩa nhận theo mã;
   cuộc chưa có mã (đang là cuộc "đang mở" trong file) thì nhận theo nội dung.
2. **Ghi được rồi mới bỏ khỏi danh sách.** Bận, lối tắt: giữ nguyên dòng, báo "chưa xoá được". Không xếp hàng xoá ngầm.
3. Xoá một cuộc thì xoá luôn `.hong` và `.tmp` của file đó. Hai nút xoá lớn giữ khoá file và báo khi gặp lối tắt.
4. **Cửa sổ thứ hai:** đã từng đọc / ghi file mà nay file không còn thì coi là khách đã xoá: bỏ phần đã lưu, chỉ giữ tin gõ
   sau đó. Xoá **một cuộc** giữa hai cửa sổ cần mã cuộc cố định, để đợt 3.
5. Đang hoàn tác thì ba nút xoá tắt.

## (b) H3, H4

Cả hai vẫn tái hiện được (3 test đỏ của `ux3-lich-su-viec-rieng.md`). [test]

**H3, lưu đè lên dự án đủ 20 cuộc thì cắt cuộc cũ.**

- Gốc: cờ `Added` ("khách đã gửi tin trong phiên") bật một lần rồi giữ suốt (`C:947`), nên lần ghi ngay sau khi gộp được quyền
  cắt về 20 (`C:794`, `S:636-661`).
- **Phương án ghi trong bàn giao cũ (tắt `Added` khi vừa gộp) không đủ:** khách gửi một tin là vẫn cắt, chỉ chậm hơn. [test]
- Phương án: gộp và ghi **không bao giờ** cắt theo số cuộc. Chỉ khi khách tạo cuộc mới thì bỏ **tối đa một** cuộc cũ nhất và
  báo câu `ConversationFull` đang có. Số cuộc đang dư thì giữ nguyên mức dư, không dồn cắt. Trần 8 MB giữ như nay. Xem (f) câu 4.

**H4, tin mới ghi vào file còn mang mã tạo file cũ rồi bị bỏ.**

- Gốc 1: `Fold` chép nguyên `CreationGuid` của bản trên đĩa (`C:627`), dù cuộc đang ghi là của file đang thật sự ở đường dẫn đó.
- Gốc 2: `SwitchTo` thử lưu cuộc kẹt (`C:347`) trước khi thử dùng lại nó (`C:353`).
- Phương án: cuộc kẹt đúng là của file đang ở đường dẫn thì ghi mã tạo file của nó; dùng lại trước, ghi sau.

## (c) Các điểm nhẹ

| Điểm | Chỗ | Phương án | Đợt |
|---|---|---|---|
| "Xoá toàn bộ" / "Xoá của file này" khi là lối tắt | `S:542` chỉ coi "không kiểm được" là lỗi; `S:757` trả danh sách rỗng | Lối tắt cũng là "chưa xoá được" | 1 |
| `.hong` còn nội dung cuộc đã xoá | `S:429-486` | Xoá `.hong` khi xoá một cuộc (mất bản giữ của phần hỏng, chấp nhận vì khách đang xoá) | 1 |
| Đang tắt lưu thì `.hong` không bao giờ hết hạn, dù đã hứa "30 ngày" | `C:1149` bỏ qua `Prune` khi tắt | Đang tắt vẫn dọn `.hong`, `.tmp` quá hạn; không đụng `.json` | 1 |
| Ghi file gần 8 MB khoảng 0,2 giây trên luồng giao diện (Linux: 7,8 MB, 206 ms) | `S:410-424`, `S:636-709` | Xem dưới | 2 |
| Gộp hơn 16 MB bị cắt còn 8 MB dù chưa thêm gì | `S:639` | Gần như không tới. Để, ghi giới hạn | không |
| Cuộc trên 200 tin kéo theo áp trần số cuộc và cỡ file | `S:639` | Cắt số tin tách khỏi cắt số cuộc | 2 |
| Cuộc này là phần đầu cuộc kia: mất tên tự đặt, giờ, mã phiên | `C:586-590` | Hết khi gộp theo mã | 3 |
| Thẻ "Cuộc mới" lúc đang trả lời, khung chat đổi file khi thẻ còn mở | `ChatViewModel.TroGiup.cs:105-117` không kiểm lại | Kiểm lại như thẻ xoá | 2 |
| Hoàn tác đang chạy mà bấm xoá lịch sử | (a) | Tắt nút | 1 |
| Đóng rồi mở lại đúng file lúc thẻ xoá mở: câu "Bạn đã chuyển sang file khác…" lệch nghĩa | `C:1124-1132` | Đổi một câu cho đúng cả hai ca | 1 |

**Chuyển ghi sang luồng nền: đề xuất không.** Rủi ro lớn hơn cái được: đóng Revit phải chờ ghi xong (không chờ thì mất tin); nút
xoá phải huỷ lệnh ghi đang xếp hàng, nếu sót thì thêm một đường "sống lại"; trạng thái sau khi ghi phải quay về luồng giao
diện. Thay vào đó, bớt số lần tuần tự hoá: một lần ghi hiện dựng JSON cả file khoảng 3 lần (`S:663`, `S:703`, `S:415`) cộng
từng cuộc, từng tin. Tớ đoán giảm được khoảng một nửa, **chưa đo**; đợt 2 đo trước và sau, không đạt thì thôi.

Giới hạn giữ nguyên, không làm trong việc này: file bận tới lúc đóng Revit thì mất tin mới; chép file khác đè cùng đường dẫn
thì bỏ lịch sử cũ; file của bản mới hơn mà bản này không phân tích nổi bị coi là hỏng; bản 26.12.x đã phát không biết các quy
tắc mới.

## (d) "Quyết định tự chọn" của UX 3 cần xem lại

| Quyết định | Đề nghị |
|---|---|
| Sau gộp giữ hơn 20 cuộc, khách gửi tin thì cắt về 20 | **Đổi** (câu 4) |
| Gộp chỉ thêm, cuộc đã xoá có thể quay lại | **Đổi** phần hai cửa sổ (câu 2). Phần "lưu thành tên khác rồi lưu về" giữ: đó là lịch sử riêng của file cũ |
| Hai cửa sổ cùng file tự gộp, không báo (thay chốt "bên lưu sau thắng") | Giữ, cần cậu biết |
| Hai cuộc trùng hết câu thì chỉ giữ một | Giữ tới đợt 3 (gộp theo mã thì hết) |
| Mỗi dịp chỉ thử lại một file bận; đóng Revit thử hết | Giữ |
| Đóng rồi mở lại: câu báo lệch nghĩa | Sửa câu |
| Menu Lịch sử để trống khi ghi hụt; lối tắt và bản mới hơn dùng câu riêng; khoá `Mutex` giữa hai cửa sổ | Giữ |
| Cuộc trên 200 tin lưu đi rồi về không nhân đôi | Giữ |

## (e) Mô hình gộp mới

### Vì sao mỗi lượt rà lại ra ca mới

Cuộc đang mở không có mã; gộp đoán "cùng một cuộc" bằng so chữ (`C:562-679`); không biết "đã xoá"; mỗi lần ghi là ghi đè cả
file bằng bộ nhớ; quyền cắt là một cờ sống cả phiên. Mỗi tổ hợp mới của các điểm này là một ca mới.

### Bất biến (kiểm bằng máy sau mỗi bước)

1. **Không sống lại:** đã báo xoá xong thì không chuỗi thao tác nào, ở cửa sổ nào, làm cuộc đó hiện lại trong file cùng mã.
2. **Không mất:** tin đã lên đĩa chỉ mất do khách xoá, hạn 30 ngày, trần lúc khách tự thêm cuộc / tin, hoặc file khác chép đè.
3. **Nói đúng:** không báo xoá xong khi nội dung còn trong `.json`, `.hong`, `.tmp`.
4. **Không đụng:** file bận, lối tắt, của bản mới hơn không đổi một byte (trừ hai nút xoá lớn).
5. Trong một file không có hai cuộc cùng mã; áp cùng một thay đổi hai lần cho cùng kết quả.
6. Mỗi lần khách thêm một cuộc, số cuộc bị bỏ theo trần là 0 hoặc 1.

### Ba thiết kế

| | A. Mã cố định + dấu "đã xoá" | B. Mỗi cuộc một file | **C. Một file, sửa theo mã, không dấu xoá (đề xuất)** |
|---|---|---|---|
| Cách làm | Gộp theo mã; file ghi danh sách mã đã xoá | Thư mục mỗi dự án; xoá = xoá file | Mọi cuộc có mã từ lúc sinh. Ghi = đọc bản mới nhất, chỉ áp phần **mình** đổi, rồi ghi. Cuộc mình từng lưu mà nay không còn = đã bị xoá |
| File đang có | Thêm khoá, `format` 1 | Phải chuyển đổi; hỏng giữa chừng là mất | Thêm khoá `id` tuỳ chọn cho cuộc đang mở, `format` 1, không chuyển đổi |
| Cài lùi bản | Bản cũ xoá mất dấu xoá khi ghi | Bản cũ **không thấy** lịch sử | Bản cũ đọc được; nó bỏ khoá `id`, bản mới cấp lại |
| Riêng tư | Giữ mã, giờ xoá (không chữ), 30 ngày; "Xoá toàn bộ" cần thêm file dấu | Không giữ gì | Không giữ gì |
| Cỡ thay đổi | Vừa đến lớn | Lớn (đọc, ghi, trần, dọn, lối tắt, khoá đều viết lại) | Vừa: thay `Merge`, `Fold`, `Covers`, `EnsureRead`, `Added` |
| Rủi ro | Dấu xoá hết hạn thì sống lại | Nhiều file, không ghi nguyên khối được | Nhầm "đã xoá" khi người khác chép bản cũ đè file: mất phần đang trong bộ nhớ |

**Đề xuất C.** Quy tắc đi kèm:

- Cùng mã mà hai bên đã viết tiếp khác nhau: giữ cả hai (bản của mình nhận mã mới). Không còn đoán bằng so chữ.
- "Đã bị xoá" chỉ kết luận khi đọc được file hoặc chắc chắn không có file. Bận, hỏng, lối tắt, bản mới hơn: không kết luận.
- Cuộc đã bị xoá mà khách vẫn gõ tiếp ở cửa sổ kia: chỉ tin gõ sau đó được lưu, thành cuộc mới, phiên trợ lý mới.
- Dọn theo trần 100 dự án không được tính là "khách xoá" (không bỏ file cửa sổ khác đang giữ).
- "Lưu thành" tên khác: chép theo mã vào file đích; cuộc đích giữ nguyên.

**Khi nào không đáng làm:** khách hầu như chỉ mở một cửa sổ Revit, và cậu chấp nhận xoá lẻ một cuộc giữa hai cửa sổ còn sống
lại. Lúc đó đợt 1 và 2 đủ che phần riêng tư và H3, H4; đợt 3 chủ yếu mua sự chắc chắn lâu dài.

### Cách test

- **Mô hình đối chiếu:** nâng `HistoryRandomTests`; bỏ danh sách "được tha" (`Excused`), chỉ còn các giới hạn ghi ở (c).
- **Thao tác (14):** mở / đổi dự án, gửi tin, cuộc mới, mở lại cuộc, đổi tên, ba nút xoá, lưu thành tên khác, đóng dự án, đóng
  Revit êm, tắt ngang, bật / tắt lưu, đổi cửa sổ; thêm "bấm xoá khi thẻ đang mở rồi đổi file".
- **Trạng thái (9):** bình thường, tắt lưu, bận, hỏng một phần, hỏng hẳn, bản mới hơn, lối tắt, chưa lưu, có cửa sổ thứ hai.
- **Tiêu chí dừng:**
  1. mọi ô thao tác × trạng thái làm được đều chạy ít nhất 30 lần (test tự đếm, ô bằng 0 thì đỏ; ô không làm được ghi tên);
  2. trên CI: 500 chuỗi một cửa sổ + 300 chuỗi hai cửa sổ, 60 bước, hạt giống cố định; trước khi chốt chạy tay thêm 100.000
     chuỗi, 0 vi phạm;
  3. cấy lỗi: mỗi bất biến ít nhất 3 lỗi cấy, mọi lỗi không tương đương phải đỏ;
  4. một lượt test độc lập không tìm ra đường mất hay sống lại mới. Nếu vẫn ra, dừng và báo cậu.
- **Windows (CI, nhánh đặt tên kết thúc `-test`):** khoá file ở Linux không chặn xoá, đổi tên. Thêm chương trình phụ nhỏ trong
  `tests/` chạy thành **tiến trình thứ hai**: giữ file thật, giữ `Mutex`, hoặc ghi / xoá xen kẽ 1.000 vòng; kiểm bất biến 1
  đến 4 sau đó. Vẫn chưa thay được thử tay hai Revit thật (thêm vào checklist).

## (f) Điểm cần chốt

Cậu có thể chỉ duyệt câu 1 đến 3 (đợt 1) rồi dừng.

**Câu 1/5. Đang tắt "Lưu lịch sử" mà khách xoá một cuộc trò chuyện.**
Chuyện xảy ra: thẻ hỏi nói "xoá khỏi máy, không lấy lại được", nhưng cuộc đó vẫn nằm trên máy và lần mở Revit sau (bật lưu
lại) nó hiện ra. Phải chọn vì "tắt lưu" đang được hiểu là add-in không đụng file nữa.

- **A (đề xuất): xoá thật trên máy, dù đang tắt.** Đúng với lời hứa. Cái giá: lúc tắt lưu add-in vẫn sửa file, nhưng chỉ để
  bỏ bớt, không ghi thêm gì.
- B: không cho xoá lẻ khi đang tắt (nút mờ, ghi lý do). Ít đụng file; khách phải bật lại hoặc xoá cả file.
- C: để nguyên, chỉ sửa câu hỏi. Rẻ nhất, khách vẫn khó hiểu.

**Câu 2/5. Khách mở hai cửa sổ Revit, xoá lịch sử ở cửa sổ này.**
Chuyện xảy ra: khi cửa sổ kia đóng, nó ghi lại đúng thứ vừa xoá, kể cả sau "Xoá toàn bộ" đã báo xong. Phải chọn vì sửa trọn
phải đổi cách lưu.

- **A (đề xuất): sửa hai nút xoá lớn ở đợt 1, xoá lẻ một cuộc ở đợt 3.** Cái giá: giữa hai đợt, xoá lẻ vẫn còn sống lại khi
  mở hai cửa sổ.
- B: sửa hết trong đợt 1 (làm luôn đợt 3). Trọn, nhưng đợt đầu lớn và lâu hơn.
- C: không sửa, thẻ hỏi nhắc "đóng các cửa sổ Revit khác trước khi xoá". Rẻ, nhưng khách dễ quên.

**Câu 3/5. Phần mềm nền (Claude Code) giữ một bản trò chuyện riêng trên máy khoảng 30 ngày, nút xoá của mình không đụng tới.**
Chuyện xảy ra: khách xoá toàn bộ, nhưng ai mở đúng thư mục ẩn của Claude Code vẫn đọc được nguyên văn. Phải chọn vì đó là dữ
liệu của phần mềm khác, và ngày 15/12 cậu đã chốt không nói mục dữ liệu, riêng tư ở đâu.

- **A (đề xuất): "Xoá toàn bộ" gọi thêm lệnh dọn chính thức của Claude Code (`claude purge`) cho riêng thư mục làm việc của
  add-in.** Không đụng cuộc trò chuyện của việc khác. Cái giá: cần Claude Code đủ mới (lệnh đổi tên ở bản 2.1.288), phải thử
  trên máy cậu; không dọn được thì phải nói "chưa xoá hết". "Xoá một cuộc" và "Xoá của file này" không dùng được cách này,
  vẫn còn bản đó tới hết 30 ngày.
- B: không dọn, chỉ thêm một dòng trên thẻ hỏi xoá cho khách biết. Rẻ, trung thực; khách biết có phần mềm nền.
- C: để nguyên, không nói. Không tốn gì; lời "xoá khỏi máy" không đúng hẳn, rủi ro về dữ liệu cá nhân.

Không đề xuất cách tắt hẳn việc Claude Code ghi bản đó: trợ lý sẽ quên ngay câu trước.

**Câu 4/5. Khách "lưu thành" đè lên dự án đã có đủ 20 cuộc.**
Chuyện xảy ra: cuộc cũ bị cắt ngay không báo, có ca mất cả 20 cuộc của dự án bị đè.

- **A (đề xuất): giữ hết, có thể hơn 20. Mỗi lần khách mở cuộc mới thì bỏ một cuộc cũ nhất và báo.** Không bao giờ mất hàng
  loạt. Cái giá: danh sách có lúc dài hơn 20; vẫn còn trần 8 MB.
- B: như A nhưng không bao giờ tự bỏ khi đang dư, khách tự xoá. An toàn nhất; danh sách chỉ dài thêm tới trần 8 MB.
- C: giữ cách hiện nay. Không tốn gì, vẫn mất cuộc cũ.

**Câu 5/5. Làm tới đâu.**

- **A (đề xuất): đợt 1 và 2, xong rồi mới quyết đợt 3.** Hết lỗi riêng tư và mất dữ liệu đã biết, trừ xoá lẻ giữa hai cửa sổ.
- B: cả ba đợt. Chắc nhất; tốn thêm một đợt lớn cùng một lượt test kỹ.
- C: chỉ đợt 1. Riêng tư được sửa; H3, H4 vẫn còn (hiếm).

### Câu chữ mới chờ duyệt (đợt 1)

| Khi nào | Lời đề xuất |
|---|---|
| Xoá mà file đang bận | "Mình chưa xoá được vì lịch sử đang bận. Bạn thử lại sau nhé." |
| Xoá mà thư mục là lối tắt | "Thư mục lịch sử là lối tắt nên mình chưa xoá được. Bạn mở thư mục đó để xoá nhé." |
| Thêm vào cuối thẻ "Xoá lịch sử của file này" | "Nếu bạn từng lưu file này thành tên khác, lịch sử dưới tên cũ vẫn còn." |
| Thay câu "Bạn đã chuyển sang file khác…" | "Khung chat đã đổi sang cuộc khác nên mình chưa xoá gì. Bạn bấm xoá lại nhé." |
| Chỉ khi chọn 3B | "Phần mềm nền trên máy vẫn giữ một bản ghi khoảng 30 ngày." |

Không có con số mới.

### Sẽ tự chọn, không hỏi

- `.hong`, `.tmp` của file đó bị xoá theo khi xoá một cuộc; đang tắt lưu vẫn dọn hai loại này khi quá hạn, không đụng `.json`
  (giữ đúng câu "lịch sử đã lưu vẫn còn cho tới khi bạn xoá").
- Ba nút xoá mờ khi đang hoàn tác; thẻ "Cuộc mới" kiểm lại file như thẻ xoá.
- "Xoá lịch sử của file này" không tự xoá bản dưới tên cũ (không lấy lại được).
- Không chuyển ghi sang luồng nền. Các giới hạn hiếm ở (c) để nguyên.

## (g) Chia đợt

Theo quy trình đầy đủ (chốt 22/12): mỗi đợt một thread làm, một thread test riêng; nhánh `rvt/lich-su<N>` rồi
`rvt/lich-su<N>-test`. Đợt sau tách từ bản test đạt của đợt trước.

| Đợt | Việc | File chính | Công | Điều kiện xong |
|---|---|---|---|---|
| **1. Riêng tư** (phương án tối thiểu, dừng ở đây được) | (a) mục 1 đến 5; lối tắt; `.hong`, `.tmp`; câu chữ; câu 3 | `C`, `CC`, `S`, `ChatTexts.LichSu.cs`, test; câu 3A thêm chỗ gọi `claude` ở `src/AIchatREVIT.Agent/` | vừa (3A thêm nhỏ đến vừa) | Mỗi dòng in đậm ở bảng (a) thuộc phạm vi có test đỏ trước, xanh sau; bất biến 3 đúng; test danh sách chỗ ghi cập nhật; CI Windows xanh, có test khoá file thật; checklist hai cửa sổ Revit |
| **2. Mất dữ liệu và điểm nhẹ** | H3, H4, thẻ "Cuộc mới", cắt 200 tin tách trần số cuộc, bớt tuần tự hoá | `C`, `S`, `ChatViewModel.TroGiup.cs` | nhỏ đến vừa | 3 test H3, H4 vào bộ test và xanh; số đo trước / sau |
| **3. Gộp theo mã (thiết kế C)** | (e) | `C`, `CC`, `ChatHistoryRecord.cs`, `S` (`Commit`), test | lớn | Đủ 4 tiêu chí dừng; mở được file lịch sử của bản 26.12.3; bản 26.12.3 đọc được file mới |

Đợt 1 làm theo hướng không bỏ đi khi sang đợt 3: cách nhận "đã xoá" và "ghi được rồi mới bỏ" dùng tiếp. Phần nhận cuộc theo
nội dung ở mục 1 là tạm, đợt 3 thay bằng mã.
