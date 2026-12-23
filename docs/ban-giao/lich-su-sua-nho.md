# Lịch sử trò chuyện, đợt sửa nhỏ 23/12/2026

**Kết luận:** xong ba phần trên nhánh `rvt/lich-su-sua-nho` (từ `4bf313d`). Xoá một cuộc nay chỉ gỡ đúng cuộc đó khỏi bản
giữ; cuộc chưa từng lên đĩa thì xoá được cả khi file chính hỏng; mỗi file hỏng chỉ báo một lần. Không đổi câu chữ nào.
**Chưa chạy trên Windows hay Revit thật; chưa đẩy, chưa có CI.** Còn một điểm chờ chủ dự án quyết (mục "Chờ chủ dự án").

## Đã làm

### (i) Xoá một cuộc: "Chỉ gỡ cuộc đó" (chốt 23/12, thay "Xoá luôn bản giữ lại" của 22/12 cho nút này)

Áp cho `.json.hong` và file `.tmp` sót của file dự án đó. Hai nút xoá lớn giữ như cũ.

| Bản giữ | Kết quả |
|---|---|
| Đọc trọn được, có cuộc đang xoá | gỡ đúng cuộc đó, giờ sửa giữ nguyên |
| Đọc trọn được, không có cuộc đó | không đụng một byte |
| Gỡ xong không còn cuộc nào | xoá file |
| Rác, rỗng, hỏng một phần, quá 16 MB, định dạng mới hơn | xoá cả file (như trước) |
| Đang bận hay lối tắt | không bỏ khỏi danh sách, câu báo như trước; file chính chưa bị đụng |

Riêng file tạm của **file chính**: gỡ xong mà còn câu khách của cuộc đã xoá thì xoá cả file tạm, để lần đọc sau không đưa
nó về làm file chính (sửa ở bước test, [`lich-su-sua-nho-test.md`](lich-su-sua-nho-test.md)).

Đọc hết các bản trước rồi mới sửa; sửa bản giữ trước, file chính sau. `history.log` ghi `kept-stripped` hay `kept-deleted`
kèm mã băm và lý do.

**Nhận "đúng cuộc đó" trong bản giữ.** Mã cuộc đổi sau mỗi lần cất lại nên không đủ.

1. Đúng mã cuộc.
2. Cuộc còn trong danh sách dưới mã khác, hoặc không có câu nào của khách: giữ.
3. Giống hệt (số tin, vai, giờ, chữ): gỡ.
4. Là phần đầu của cuộc đang hiện trên màn hình: giữ.
5. Khớp liền nhau (phần đầu, đoạn giữa, hay còn tin cũ mà cuộc đang xoá đã bị cắt) và phần khớp có câu của khách mang
   cùng giờ tới giây: gỡ. Cuộc còn tin **sau** tin cuối của cuộc đang xoá thì không thuộc luật này (hạt 1220 của bộ ngẫu
   nhiên: gỡ nó làm mất câu nói tiếp sau "Lưu thành" mà khách chưa hề xoá).
6. Tin không có giờ: chỉ gỡ khi là phần đầu **và** cùng mã phiên trợ lý.
7. Còn lại: giữ.

### (ii) File chính hỏng

Cửa sổ nhớ mọi tin đã đọc từ đĩa hay đã đem đi ghi (chỉ thêm, không bỏ). Cuộc không có tin nào trong đó thì chắc chắn chưa
từng nằm trên đĩa: xoá khỏi danh sách, **không** đụng file hỏng, bản giữ, file tạm. Mọi ca khác giữ hành vi cũ ("đang bận").

### (iii) Mỗi file hỏng báo một lần

Nhớ ở `settings\chat-history-notices.json`: `{"<mã lịch sử>":"<dấu vân tay>"}` (file quá cỡ dùng giờ ghi), tối đa 100 mục.

| Quyết định | Vì sao |
|---|---|
| File riêng, không thêm vào `chat-history.json` | Ghi mục nhớ không thể đè công tắc "Lưu lịch sử" giữa hai cửa sổ; bản add-in cũ đọc file công tắc tối đa 4 096 ký tự, dài hơn là thành "bật" |
| Chỉ nhớ khi file hỏng còn nằm tại chỗ | Đã đổi tên giữ lại thì không còn lặp |
| Chỉ nhớ khi câu báo đã lên khung chat đang mở, không tính lúc đóng file / đóng Revit | Khách phải thật sự thấy được |
| Câu báo nay đứng sau phần lịch sử vừa hiện lại | Trước đây ca "bận rồi mới đọc được, hỏng một phần" câu báo bị thay mất ngay |

Hai nút xoá lớn bỏ mục nhớ; file lịch sử mất thì mục tự dọn; không ghi được thì cùng lắm báo lại.

## Test

- Mới: `LichSuF5Tests.SuaNho.cs`. `HistoryRandomTests`: bản giữ đọc trọn được không còn được tha khi mất câu; thêm bất biến
  "xoá một cuộc không làm mất cuộc khác ở bản giữ" (bất biến "cuộc đã xoá không còn trong bản giữ" đã có sẵn).
- `NoKeptCopy` của bộ ngẫu nhiên tha đúng một ca: cuộc trong bản giữ còn câu khách nằm sau cuộc đã xoá (ca chờ chủ dự
  án quyết; hạt 1220).
- Thử ngẫu nhiên 30000 hạt, chín bài: cả chín đạt (tám bài trên mã cuối; bài chép đè chạy lại sau khi tha ca trên, mã add-in
  không đổi).
- Add-in Revit 2024 trước, rồi test net48 biên dịch, rồi 2025 đến 2027: 0 lỗi, 0 cảnh báo.
- `dotnet test -c Release` (net10): 5434/5434. `-p:AllTestFrameworks=true`: 0 lỗi, 123 cảnh báo (bằng mốc).

### Test cũ đổi (theo chốt, không bài nào bị tắt)

| Test | Đổi | Lý do |
|---|---|---|
| `LichSuF5Tests.EveryDeleteButton_AlsoRemovesTheKeptCopy` | bỏ dòng dữ liệu `"one"` | xoá một cuộc không còn xoá cả bản giữ; ca mới ở `DeleteOne_AfterTheCreationCodeChanged_…` |
| `HistoryLossTests.EveryPlaceThatWritesDeletesOrRenames_…` | danh sách chỗ ghi: đổi một dòng, bớt một, thêm hai | chỗ ghi đổi |
| `XoaThatTests` (một lời gọi `RemoveConversation`) | thêm tham số cho bản giữ | chữ ký hàm đổi |

## Giới hạn đã biết

- **Cuộc đã xoá còn trong bản giữ (tới 30 ngày)** khi: tin không có giờ (lịch sử ghi trước đợt UX 3), bản giữ chỉ là một
  đoạn của cuộc và không cùng mã phiên; hoặc bản giữ là **nhánh khác** của cuộc (hai cửa sổ nói tiếp hai hướng, mã cuộc đã
  đổi), hoặc **bản nói tiếp dài hơn** mang mã khác. Cả ba được giữ vì không kết luận được.
- File chính (không phải bản giữ) vẫn dùng luật nhận cuộc cũ, không đổi.
- **Vẫn báo "đang bận"** khi file chính hỏng mà cuộc đã từng lên đĩa dù chỉ một tin, hay đã đem đi ghi nhưng ghi hụt, tới
  khi file được ghi đè hoặc bấm một trong hai nút xoá lớn.
- Hai cửa sổ: cửa sổ 1 xoá cuộc cuối cùng, mà bản giữ còn lại cuộc **khác** cửa sổ 2 từng thấy trên đĩa, thì cửa sổ 2
  không nhận ra là đã xoá và có thể ghi lại cuộc đó (cùng loại "xoá từng cuộc ở hai cửa sổ", đợt 3).
- Bản giữ ghi lại sau khi gỡ mất các khoá lạ mà bản add-in này không hiểu, và tin quá trần 200 mỗi cuộc (như file chính).
- Câu báo hỏng tính là "đã hiện" khi khung chat chưa đóng; bảng chat đang ẩn trong Revit thì không biết được.

## Chờ chủ dự án

Ca mơ hồ ở mục "Giới hạn đã biết" (dòng đầu): hiện **giữ** (không mất gì; nội dung đã xoá có thể còn trong `.hong` tới 30
ngày, và câu báo vẫn coi như đã xoá). Các cách khác:

- Xoá cả bản giữ như khi không đọc được: sạch nội dung đã xoá, nhưng mất các cuộc khác trong đó.
- Riêng ca "bản nói tiếp dài hơn": gỡ phần đầu trùng với cuộc đã xoá, giữ các câu nói sau. Sạch và không mất câu chưa xoá,
  nhưng sửa bên trong một cuộc (chốt hiện nói gỡ cả cuộc, giữ nguyên nội dung cuộc khác).

## Chưa kiểm được

Revit thật, Windows (khoá file, chép đè, lối tắt tới file), net48 / net8 chỉ biên dịch, hai cửa sổ Revit thật. Checklist:
[`../checklist-lich-su.md`](../checklist-lich-su.md) phần Q, R.
