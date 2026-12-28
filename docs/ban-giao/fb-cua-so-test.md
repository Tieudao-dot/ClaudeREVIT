# Bàn giao test: feedback cụm 1, F1 + F3 (`rvt/fb-cua-so-test`)

Ngày 22/12/2026. Test `rvt/fb-cua-so` @ `52bee31` bằng agent chưa viết phần này, đã gộp `rvt/fb-chan-file-mention-test`
@ `61d93c1` (xung đột duy nhất ở `build.ps1`, danh sách checklist chép vào `out/`: giữ cả hai).
**Chưa chạy trên Revit thật, chưa thử với Claude Code thật.**

## Lỗi tìm được và đã sửa

1. "Cuộc mới" giữa lượt có điều tự chọn mở ra một cửa sổ báo cáo trống; đổi cuộc trò chuyện khi cửa sổ báo cáo đang mở
   cũng để lại cửa sổ trống. Nay không mở, và đóng cửa sổ đang mở.
2. Thử gửi tin lần thứ hai lúc thẻ còn mở thì cửa sổ thẻ không ra trước nữa (chỉ lần đầu).
3. Cửa sổ thẻ bị đóng mà không qua add-in thì tham chiếu cũ còn lại, thẻ sau không hiện (hết giờ thành "Không"); việc
   hết thẻ chen vào giữa lúc cửa sổ đang mở có thể để lại cửa sổ trống không đóng được. Sửa trong `CardWindows.cs`,
   `CardWindow.xaml.cs`; chỉ canh bằng test đọc mã, chưa chạy WPF thật.
4. Không mở được cửa sổ thì thẻ bị tính "Không" mà khung chat không nói gì; tin báo một nút thì mất luôn. Nay khung chat
   thêm một dòng.
5. Bốn câu vẫn nói thẻ nằm "trong khung chat" / "ở thẻ phía trên".

6. Ảnh giao diện trên CI không chụp được cảnh nào của cửa sổ thẻ (07, 08, 12, 18, 19, 21) và hết 8 phút trước cảnh 22
   đến 24: công cụ chụp chờ kiểm tài khoản mà không nạp trang khung chat. Bước CI này được phép hỏng nên lần chạy vẫn
   xanh. Sửa ở `tests/AIchatREVIT.UiSnapshot` (lần chạy `51125046187` lộ ra).

Test tĩnh P/Invoke thêm điều kiện cấm `EntryPoint` ở `AttentionSignal.cs` (không nới gì).

## Chữ mới chờ chủ dự án duyệt

| Chỗ | Chữ |
| --- | --- |
| `ChatTexts.CardWindowFailed` | Mình không mở được cửa sổ hỏi, nên câu hỏi đang chờ được tính là "Không". |
| `ChatTexts.ApprovalFinishFirst` | "ở thẻ phía trên" đổi thành "ở cửa sổ này" |
| `SafetyTexts`, 3 câu "Revit đang bận" / "chưa rõ kết quả" | "trong khung chat" đổi thành "ở cửa sổ riêng" |
| Của bước viết | tên bước "Hỏi bạn", "Ghi điều đã tự chọn"; bảng số trong `fb-cua-so.md` |

Không thêm số mới.

## Đã rà, không sửa

- `ApprovalBroker`, cổng an toàn và test của chúng không đổi; không test nào bị bỏ, tắt hay nới so với `rvt/ux3-test`.
- Trả lời `ask_user` (kể cả nút chữ "Đồng ý") không trả lời thẻ nào của cổng; có test.
- Câu trả lời và lời dặn mới không đi đường tin của khách, nên lớp chặn `@` không đổi; lời dặn không chứa `@`.

## Còn mở (để chủ dự án quyết)

- Thẻ của lệnh ghi xếp sau một câu hỏi vẫn tốn 210 giây của nó trong lúc chờ; luồng chính của Revit bơm tin nhắn tối đa
  210 giây, xấu nhất là "Không".
- Cửa sổ câu hỏi trông giống cửa sổ xác nhận (chữ câu hỏi và nút do trợ lý đặt). Không lách được cổng, nhưng khách có
  thể tưởng mình đã duyệt; thẻ thật của add-in vẫn hỏi sau đó.

## Sửa sau bước test: thẻ hoàn tác về lại khung chat

Phạm vi cửa sổ riêng được duyệt chỉ gồm thẻ hỏi và thông báo; hoàn tác ở chỗ cũ. Thẻ "Đồng ý / Hủy hoàn tác" nay hiện lại
ngay trên ô nhập như ở `rvt/ux3-test` @ `d7c5a45`: không tiếng báo, không nháy, không dòng "chờ ở cửa sổ riêng", Esc trong
khung chat là "Hủy hoàn tác". Logic hoàn tác và hàng đợi thẻ không đổi; chỉ `UndoController` đánh dấu
`ApprovalRequest.InChatPane`. Mỗi lúc vẫn một thẻ: thẻ hoàn tác chen lên tin báo ở cửa sổ (cửa sổ đóng, tin báo quay lại
sau); thẻ hỏi khác xếp sau thì chờ. Đang có thẻ hỏi thì nút Hoàn tác chỉ nhắc như trước.

Một chỗ chọn thêm: cửa sổ thẻ không mở được thì chỉ các thẻ của cửa sổ là "Không"; thẻ hoàn tác đang xếp hàng được giữ.
Dòng nhắc "tin của bạn chưa được gửi" trên thẻ hoàn tác dùng lại lời cũ "ở thẻ phía trên"
(`ChatTexts.ApprovalFinishFirstInPane`).

## Cấy lỗi (đều đỏ; ba cái đỏ bằng cách treo test)

Đóng cửa sổ thành đồng ý; hỏng cửa sổ mà không từ chối (treo); đóng cửa sổ "Sẽ làm" thành "Làm thật"; nút "Đóng" tính là
câu trả lời; bỏ hạn chờ câu hỏi (treo); ghi điều tự chọn ngoài lượt; Dừng không từ chối thẻ (treo); chỉ ra trước một lần;
báo cáo sau "Cuộc mới"; Enter bấm được nút khác; `EntryPoint` sang hàm khác.

## Kiểm

- `dotnet test` net10.0: 4531/4531.
- Build add-in bốn đời 2024, 2025, 2026, 2027: 0 cảnh báo, 0 lỗi.
- net48, net8.0, ảnh giao diện: chỉ trên CI Windows.
- CI `51125046187` (`1294e52`): test ba nền đạt; ảnh giao diện hỏng (mục 6).
- CI `51129769211` (`1ebed59`): ảnh giao diện đủ (đã xem cảnh 07, 12, 18, 19, 21 đến 24, sáng và tối); bước test **đỏ** vì ba
  bài đo theo thời gian thật, không thuộc cụm này và không đỏ ở lần chạy trước trên cùng mã sản phẩm:
  `AdversarialToolTests.CancelledAfterRevitStarted_...` (chờ 5 giây),
  `ClaudeInstallationProviderTests.NotFound_IsNotInstalled_AndNotCached` (`--version` quá 5 giây),
  `McpServerHardeningTests.IdleConnections_AreCut_AndTheServerRecovers` (nhận 503). Đoán là máy CI bận, chưa chứng minh;
  không sửa test.

## Cho bước gộp: lớp hỏi xác nhận và lớp hiện thẻ (ghi 22/12/2026)

**Đã đổi trong hai file (so với `d7c5a45`):**

- `src/AIchatREVIT.Addin/SafetyServices.cs` (`3017958`): chỉ thêm hai thuộc tính `Questions` (`QuestionBroker`, câu hỏi
  `ask_user`) và `Choices` (`ChoiceLog`). Không đổi cổng an toàn.
- `src/AIchatREVIT.Tools.Core/ApprovalBroker.cs` (`29feaa8`, lúc đưa thẻ Hoàn tác về khung chat): `ApprovalRequest` thêm
  tham số tuỳ chọn cuối `inChatPane` (mặc định false) và thuộc tính `InChatPane`. Không đổi `ApprovalBroker.Ask`, hàng
  đợi hay ai được trả lời.

**Hợp đồng của lớp hiện thẻ:**

- Nơi hiện thẻ do `ApprovalRequest.InChatPane` quyết: true (chỉ thẻ hoàn tác, `UndoController`) thì ở khung chat; false thì
  `CardDeskViewModel` đưa vào cửa sổ thẻ (`Views/CardWindow`, mở bởi `CardWindows`). Thẻ xác nhận mới (vd "hỏi trước khi
  đọc file") để mặc định là vào cửa sổ.
- "Không hiện được" = `CardWindows` ném lỗi khi mở cửa sổ → `CardDeskViewModel.WindowFailed` →
  `ApprovalCardViewModel.DeclineWindowCards()`: mọi thẻ của cửa sổ (đang hiện và đang chờ) là "Không", khung chat ghi một
  dòng; thẻ hoàn tác giữ nguyên. Cửa sổ bị đóng ngoài add-in hay khách bấm X = "Không" cho thẻ đang hiện.
- Cửa sổ thẻ mở được khi khung chat bị ẩn hay không là chuyện của add-in, chưa thử trên Revit thật. Điều kiện "khung chat
  đang hiện" của việc khác (vd `ProjectHost.PaneShown` ở TM3) không còn đúng nghĩa "khách thấy được thẻ": người gộp phải
  xét lại, không tự nới thành đồng ý.
