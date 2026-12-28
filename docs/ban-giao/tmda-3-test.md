# Test độc lập TM3: thư mục dự án cho trợ lý

Nhánh `rvt/tmda-3-lenh-test`, tách từ `de02b59`. **Chưa chạy trên Windows, Revit hay Claude Code thật.**

## Lỗi tìm được và đã sửa

| # | Khách gặp gì | Sửa | Test |
| --- | --- | --- | --- |
| 1 | Bấm Dừng (hay mở cuộc trò chuyện mới) lúc lệnh vẽ / xoá đang xếp hàng sau thẻ "Đọc": thẻ xoá vẫn hiện ra sau khi Dừng, bấm "Đồng ý" là lệnh chạy | `ApprovalBroker` + `IApprovalDismissals`: câu hỏi còn xếp hàng lúc khách gạt thẻ thì là "Không" (chỉ siết) | `StopWhileAWriteCardIsQueuedBehindTheReadCard_TheWriteCardNeverAppears` |
| 2 | Đọc dở file A, tin sau đọc đủ 20 file khác rồi trợ lý dùng lại con trỏ cũ: thẻ hỏi file B nhưng chữ file A được trả ra dưới tên B | `ProjectToolProvider.Consent`: bỏ file đang đọc dở thì bỏ luôn phần đang giữ | `TheHalfReadFileDroppedByTheLimit_IsNeverReturnedUnderTheNextFilesName` |
| 3 | Thư mục con bị tráo lối tắt đúng lúc ghi quy tắc: sót một file tạm rỗng ở ngoài thư mục dự án (không chữ nào ra ngoài; mã có từ TM1) | `FolderAccess.WriteAtomic`: xoá theo vị trí thật của file đang mở | `ATemporaryFileCreatedOutsideThroughAPassingJunction_IsStillCleanedUp`, `SwappingTheFoldersForJunctions_NeverReadsOrWritesOutside` |

## Cổng hỏi dùng chung

- (a) Thẻ cũ giống bản `2f2f941`: `OldCards_BehaveExactlyAsBefore` (16 tình huống, so với bản sao nguyên văn
  `LegacyApprovalBroker.cs`). `SafetyBypassTests`, `Gd4AttackTests`, `ApprovalPauseTests` không sửa.
- (b) Bơm tin nhắn lúc chờ lượt không cho lệnh ghi khác chen vào:
  `WhileAWriteWaitsBehindTheReadCard_NoOtherWriteRuns_AndTheOrderIsKept` (dispatcher thật, hàng tin nhắn một luồng giả
  `DispatcherFrame`; WPF thật chưa thử).
- (c) Hai thẻ chồng nhau: `TwoStackedCards_BothIgnored_BothEndAsNo_AndTheMainThreadIsFree`,
  `TheTurnNeverComes_TheWaiterGivesUpWithNo_AndThePermitIsNotLost`.
- (d) Huỷ không bao giờ thành "Có": `Cancelled_IsNeverYes_EvenWhenTheClickAlreadyArrived`,
  `ThousandsOfRandomRounds_NoYesWithoutAClick_AndThePermitIsNeitherLostNorDoubled`.
- Thẻ tráo chỗ: `TheReadCardCancelled_...AndAnOldClickDoesNotAnswerIt`, `ASwappedCard_IgnoresTheSecondClickOfADoubleClick`.

## Gộp với `rvt/fb-cua-so-test`

Nhánh đó đổi `DeclineAll()` thành `Decline(p => true)`. Khi gộp phải giữ `Interlocked.Increment(ref _declinedAll)` trong
`DeclineAll` (không đặt ở `DeclineWindowCards`). Test ở dòng 1 đỏ nếu quên.

## Cấy lỗi

26 đột biến (broker, thẻ, dispatcher, lệnh dự án, phiên, đường ghi). Lần đầu 2 cái sống sót (cờ chống gọi lồng, đối số
lạ), đã thêm test, cấy lại thì đỏ.

## Quyết định tự chọn (chờ chủ dự án xem)

- Lỗi 1: thẻ xếp hàng là "Không" khi khách gạt thẻ, thay vì cho hiện sau. Trợ lý nhận câu "khách không đồng ý".
- Lỗi 3: sửa trong mã TM1 vì chỉ xoá thêm đúng file tạm của mình.

## Để lại, chưa sửa

- Luồng chính Revit bận hơn 5 giây đúng lúc trợ lý xin đọc: không hiện thẻ, coi như khách từ chối cả lượt (an toàn,
  nhưng câu báo cho trợ lý sai).
- Đổi sang file thuộc dự án giữa một lượt: lượt đó trợ lý chưa có lệnh `read_project_rules` trong danh sách nên lệnh
  vẽ bị trả lại; tin sau thì hết (mỗi tin là một lần chạy `claude` mới, đọc theo mã, chưa thử thật).

## Chưa kiểm được

Windows (junction thật, net48 chỉ biên dịch), WPF `DispatcherFrame` và `Dispatcher.Invoke` thật, Revit, Claude Code thật
(giới hạn kết quả lệnh, thời gian chờ lệnh, nạp lệnh theo nhu cầu).

## Kết quả trên máy cloud

Build add-in 2024, 2025, 2026, 2027: 0 lỗi, 0 cảnh báo. Biên dịch test ba nền: 0 lỗi. `dotnet test` net10.0, 4875 bài:
hai lượt đạt đủ; một lượt khác đỏ 1 bài ngoài phần này (`McpServerHardeningTests.StopWithIdleConnectionsOpen_IsQuick`,
bài đo thời gian; chạy riêng ba lần đều đạt). Chưa đẩy, chưa có CI: chờ bản sửa test `DeviceServiceTests` sau
`ff8e986` trên `rvt/on-dinh-3-test`.
