# Lịch sử trò chuyện, đợt 2: mất dữ liệu và điểm nhẹ

Nhánh `rvt/lich-su2`, tách từ `f0c2f07` (CI Windows `51063857256` xanh). Kế hoạch:
[`../cai-thien/ke-hoach-lich-su.md`](../cai-thien/ke-hoach-lich-su.md). **Chưa chạy trên Windows, Revit thật hay Claude Code
thật; chưa đẩy, chưa có CI.** Chưa có test độc lập.

## Đã làm

1. **H3:** gộp và ghi không cắt theo số cuộc. Bấm "Cuộc mới" không bỏ gì. Chỉ khi khách gửi **tin đầu tiên** trong cuộc vừa
   tạo mà đã có từ 20 cuộc cất thì bỏ đúng một cuộc cũ nhất (`DropOldestForFirstMessage`) và báo: trong bảng danh sách nếu
   đang mở, không thì một dòng sau tin của khách, trước câu trả lời (trước đợt này câu báo chỉ đặt vào bảng và bị xoá khi mở
   bảng). Mở lại cuộc cũ rồi chat tiếp thì không bỏ. Tin không gửi được (còn thẻ xác nhận, ô nhập khoá) thì không bỏ. Đang
   tắt lưu cũng theo luật này. Câu báo mới chủ dự án duyệt 22/12/2026: "Danh sách đã đầy nên mình bỏ
   cuộc trò chuyện cũ nhất để nhường chỗ cho cuộc mới." Trần 8 MB giữ nguyên.
2. **H4:** dùng lại cuộc kẹt trước, ghi sau. Cuộc kẹt của file đang ở đường dẫn ghi mã tạo file của nó và **thay** lịch sử
   của file bị chép đè (như khi file không bận), chỉ khi: chưa từng đọc hay ghi được file đó, cửa sổ này không thấy file nào
   khác ở đó sau nó, và file trên đĩa chưa ai ghi từ lúc đọc hụt. Không chắc thì giữ như cũ.
3. **Cuộc trống** không xoá, không đè lịch sử của file khác mà nó chưa hiện (hạt 29825, 8996, và cũng là nguyên nhân của hạt
   27580).
4. **Thẻ "Cuộc mới":** khách đồng ý mà khung chat đã sang cuộc hay file khác thì không làm gì, **không báo gì**.
5. **Cuộc quá 200 tin:** chỉ cắt tin cũ của cuộc đó.
6. **Ghi:** file không phải cắt thì chỉ dựng JSON cả file một lần; nội dung giống từng byte (test ở `LichSu2Tests.Ghi.cs`).
7. Bài `BothDeleteButtons_…` kiểm thêm thả file, bấm lại, thư mục trống trên mọi hệ.
8. `HistoryRandomTests` thêm hai chế độ "đông cuộc" (mỗi đường dẫn sẵn 18 đến 23 cuộc).

**Ngoài danh sách việc:** bộ thử ngẫu nhiên tìm ra một đường có từ đợt 1 (hạt 13006, 19787; test tái hiện đỏ trên
`f0c2f07`): cửa sổ kia đã xoá file, cửa sổ này bấm xoá lại file đó thì cuộc đã "lưu thành" tên khác mà chưa ghi được coi là
không bị xoá, nên nội dung quay lại dưới tên mới. Đã sửa (`AlreadyDeletedElsewhere`).

## Quyết định tự chọn (chủ dự án xem lại)

| Quyết định | Hệ quả |
|---|---|
| "Cuộc vừa tạo" chỉ nhớ trong phiên, không thêm khoá vào file | Bấm "Cuộc mới", đóng file hay Revit rồi mới gõ thì không bỏ gì, danh sách dư một và được giữ |
| Tin đã hiện trong khung chat mà lượt báo lỗi ngay (vd lớp quản lý thiết bị chặn ở bước cuối) vẫn tính là đã gửi | Tin đó đã nằm trong lịch sử của cuộc mới |
| H4: lịch sử của file bị chép đè bị thay khi cuộc kẹt ghi được | Đúng quy tắc sẵn có "file khác chép đè thì bắt đầu lại"; trước đây nó nằm lại tới khi file mới ghi |
| Thẻ "Cuộc mới" im lặng khi không làm | Câu đề xuất, chưa dùng: "Khung chat đã đổi sang cuộc khác nên mình chưa mở cuộc mới. Bạn bấm Cuộc mới lại nhé." |

## Số đo ghi (Linux, máy cloud, trung vị 30 lần `Commit`)

| File | Trước | Sau |
|---|---|---|
| 7,8 MB, 2000 tin | 256 ms | 104 ms |
| 7,8 MB, 200 tin dài | 224 ms | 87 ms |
| Chạm trần (lần nào cũng cắt) | 350 đến 422 ms | 365 đến 443 ms (như nhau trong sai số) |
| 42 KB | 1,9 ms | 1,2 ms |

## Thử ngẫu nhiên (chạy tay, `AICHAT_HISTORY_SEEDS=30000`)

Sáu chế độ, 180.000 chuỗi 60 bước: **1 chuỗi vi phạm**, hạt 12047 (một cửa sổ, chế độ cũ có nút xoá): đúng ca H4 đã đổi (lịch
sử của file bị chép đè được thay bằng cuộc kẹt của file đang ở đường dẫn); bộ kiểm của chế độ cũ không được nới để tha ca này.
Số hạt chạy trong bộ test thường không chạm tới nó.

## Test cũ đã đổi (chốt "Giữ hết, bỏ dần có báo")

| Cũ | Mới |
|---|---|
| `MergingPastTheConversationLimit_DropsTheOldest`: 20 cuộc, "cu 2" mất | `…_DropsNothing`: 22, còn "cu 2" |
| `SavingOverAFullHistory_WithoutChatting_DropsNothing_UntilTheCustomerAddsSomething`: chat thêm thì còn 20, mất "cu 1" | `…_DropsNothing_EvenAfterTheCustomerAddsSomething`: 21, còn "cu 1" |

`NewConversationWithoutAddingAnything_DropsNothing` giữ nguyên như ở `f0c2f07`.

`HistoryRandomTests`: bước "new" kiểm thêm "không bỏ cuộc nào", bước gửi tin "tin đầu của cuộc mới bỏ 0 hoặc 1, tin khác
bỏ 0"; bốn chế độ cũ không nới gì. Chỉ chế độ đông cuộc tha
thêm ca "lịch sử của file đã bị chép đè được thay bằng lịch sử của file đang ở đường dẫn".

## Bản cũ mở file có hơn 20 cuộc (đọc mã, chưa chạy)

Định dạng không đổi. 26.12.3 cắt còn 20 ở lần ghi đầu (thường là ngay khi mở file); 26.12.4 cắt ở lần ghi đầu sau khi khách
gửi tin. Cả hai cắt không báo.

## Giới hạn còn lại

- Đợt 3 (gộp theo mã): xoá một cuộc giữa hai cửa sổ vẫn sống lại; các dòng "3" của bảng ở [`lich-su1-test.md`](lich-su1-test.md).
- H4 dựa vào giờ ghi của file: hai lần ghi trong cùng một nhịp đồng hồ của ổ đĩa thì không phân biệt được.
- Giờ ghi đọc được khi file đang bị giữ trên Windows: theo cách Windows trả thuộc tính file, **chưa thử**.

## Chưa kiểm được

Windows (khoá file, giờ ghi của file bị giữ, junction), net48 / net8 chỉ biên dịch, Revit thật, hai cửa sổ Revit thật.
Checklist: [`../checklist-lich-su.md`](../checklist-lich-su.md) phần G đến J.
