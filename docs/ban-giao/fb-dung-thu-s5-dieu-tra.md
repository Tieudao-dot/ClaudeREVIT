# S5: thẻ hỏi tự thành "Không" (điều tra, chưa sửa)

**Đã rõ gốc 25/12/2026** (giả thuyết 3 đúng một phần: cửa sổ mở được nhưng thuộc nhầm cửa sổ tạm): xem mục đầu `fb-dung-thu-s5.md`. Phần dưới giữ
nguyên để tham khảo.

## Kết luận

- **Chưa biết chắc nguyên nhân.** Đọc mã và chạy bản giả trên máy cloud; chưa chạy trên Revit hay Windows. Nhật ký hiện
  tại không ghi lý do nên không lần ngược được.
- **An toàn không bị thủng:** mọi đường tìm thấy đều cho ra "Không". Không thấy đường nào tự đồng ý.
- **Không phải cú bấm lạc hay bấm đúp trên nút của thẻ:** nút bỏ qua mọi cú bấm trong 0,5 giây đầu, còn hai lần gặp chỉ
  mất 55 ms và 109 ms.
- **Nghi nhất (chưa chứng minh):** add-in tưởng khung chat chưa hiện nên trả "Không" ngay, không đưa thẻ nào lên. Kế đó:
  Windows / WPF không cho chờ cú bấm đúng lúc đó.
- **Có thêm một điểm sai nhìn thấy được:** khi không ai bấm, trợ lý và nhật ký vẫn được báo là **khách đã từ chối**.
- **Nhánh hiện tại còn nguyên:** từ 26.12.6 (`1122204`) tới `cc9d1a9` không thay đổi nào sửa các đường này.
- **Đề xuất:** bước 1 ghi lý do vào nhật ký và đổi câu báo cho trợ lý; bước 2 mới sửa đúng đường mà nhật ký chỉ ra.

Ba câu nên hỏi người thử, giúp loại bớt giả thuyết:

1. Lúc đó khung chat đang mở và thấy được không, hay đang đóng / nằm sau tab khác?
2. Trong khung chat có dòng "Mình không mở được cửa sổ hỏi, nên câu hỏi đang chờ được tính là "Không"." không?
3. Có thấy cửa sổ hỏi loé lên rồi biến mất không, và có đang gõ phím (nhất là Esc) không?

## Cách thẻ hoạt động (để đọc bảng dưới)

Lệnh ghi → `SafetyPolicyGate` → `ApprovalBroker.Ask` → kiểm khung chat (`ApprovalHost.EnsureChatPaneShown`) → đưa thẻ
cho `ApprovalCardViewModel` → mở cửa sổ thẻ (`CardWindows`) → chờ bằng `DispatcherFrameWaiter`.
55–109 ms là thời gian cả lệnh theo nhật ký (từ lúc nhận tới lúc trả lời), nên thẻ nếu có chỉ sống ngắn hơn thế.

## Mọi đường ra "Không" mà không có cú bấm

`AB` = `Tools.Core/ApprovalBroker.cs`, `AH` = `Addin/ApprovalHost.cs`, `VM` = `Chat.Core/Safety/ApprovalCardViewModel.cs`,
`CW` = `Chat/CardWindows.cs`.

| # | Đường (file:dòng) | Điều kiện | Trong 55–109 ms? | Khớp hai lần gặp? |
|---|---|---|---|---|
| 1 | Khung chat "chưa hiện" (AB:335; AH:35–51) | `_current` null, `IsShown()` false sau `Show()`, hoặc ném lỗi | Được, gần như tức thì | Được, nếu khung đang đóng / ẩn. Im lặng, không có thẻ |
| 2 | Vòng chờ lỗi hoặc thoát sớm (AB:384–399; AH:99–114) | `PushFrame` ném lỗi (dispatcher đang tạm ngưng), `ExitAllFrames` của ai đó, đang tắt | Được | Được. Im lặng |
| 3 | Không mở được cửa sổ thẻ (CW:79, 95; VM:183) | `new CardWindow` / `Show()` ném lỗi (vd handle cửa sổ chủ hỏng) | Được, nếu lỗi sớm | Được, nhưng phải để lại một dòng trong khung chat |
| 4 | Esc trên cửa sổ thẻ, nút X, Alt+F4 (CardWindow.xaml.cs:92–95; VM:406) | Cửa sổ thẻ đang có bàn phím | Được: **không** bị khoá 0,5 giây (cố ý, vì chỉ từ chối) | Cần người bấm phím; cửa sổ không tự lấy bàn phím |
| 5 | Cửa sổ thẻ bị Windows / Revit đóng (CW:101–106) | `Closed` không qua add-in | Được | Không thấy điều kiện nào gây ra |
| 6 | Esc ở khung chat (ChatPane.xaml.cs:129) | Bàn phím đang ở khung chat | Được | Cần người bấm phím |
| 7 | Dừng / Cuộc trò chuyện mới (ChatViewModel.cs:628, 662; AB:345, 372) | Gọi `DeclineAll` | Được | Không: lần thử ở ngoài lượt chat, không ai bấm |
| 8 | Khung chat đã huỷ (ChatPaneHost.cs:140; VM:362) | Revit đang đóng | Được | Không: gọi lại sẽ vẫn "Không" |
| 9 | Hỏi lồng nhau trên cùng luồng (AB:315) | Đang chờ một thẻ thì lệnh khác chen vào | Được | Không: hàng đợi lệnh đã chặn chạy chen (`_draining`) và không có thẻ khác mở |
| 10 | Không tới lượt vì thẻ khác giữ chỗ (AB:327) | Thẻ khác đang mở và vòng chờ thoát sớm | Chỉ khi kèm đường 2 | Không: không thấy thẻ trước |
| 11 | Thẻ bị huỷ qua `cancel` (AB:392; VM:372) | Đổi file, Dừng | Được | Không: thẻ xoá / nhiều phần tử không nhận `cancel`; Claude Code ngắt kết nối cũng không gỡ thẻ |
| 12 | Hết giờ | 210 giây | Không | Không |
| 13 | `Present` trả null / ném; số nút ngoài tầm (AB:358–369, 410) | Lỗi mã | Được | Không thấy điều kiện nào |

Câu hỏi "thẻ trước vừa đóng có làm thẻ sau thành Không không": **không tìm thấy đường nào**. Nút thẻ cũ chỉ trả lời đúng
thẻ cũ (`ChooseFor`); `CloseCard` gỡ sự kiện `Closed` trước khi đóng; mỗi vòng chờ có khung và đồng hồ riêng.

## So `1122204` (26.12.6) với `cc9d1a9` (và nhánh này: `src/` giống `cc9d1a9`)

- `ApprovalHost.cs`, `CardWindows.cs`, `CardWindow`, `CardDeskViewModel`, `DispatcherFrameWaiter`: không đổi.
- `ApprovalBroker.cs`: chỉ thêm `ConfirmFileSwitch` (thêm một loại thẻ, chỉ trong lượt chat). Không liên quan.
- `ApprovalCardViewModel.cs`: chỉ thêm kiểm "đúng file" cho nút "Cho tôi xem". Không liên quan.
- `MainThreadDispatcher.cs`, `McpHost.cs`: cờ `MainThreadDrain`, chốt đổi file. Không liên quan; lỗi đổi file có câu
  báo khác, không phải "khách từ chối".

Vậy nguyên nhân (chưa rõ) nhiều khả năng vẫn còn ở nhánh hiện tại.

## Giả thuyết, xếp theo khả năng (không cái nào đã chứng minh)

1. **Khung chat "chưa hiện" (đường 1).**
   Cho: nhanh cỡ này; không để lại dấu gì; "gọi lại thì thẻ hiện bình thường" đúng nếu `Show()` chỉ có hiệu lực sau khi
   lệnh trả về. Thẻ nay ở cửa sổ riêng nên đòi khung chat đang hiện là phần còn lại từ thời thẻ nằm trong khung.
   Chống: cần khung chat đóng / ẩn ở cả hai lần. Theo
   [tài liệu `IsShown`](https://help.autodesk.com/cloudhelp/2026/ENU/Revit-API-MainReference/files/html/bdf835cc-4bf1-2b78-4b3c-d807fedbbde3.htm)
   (xem qua tóm tắt tìm kiếm) khung nằm sau tab khác vẫn tính là "shown". Việc `IsShown()` còn false ngay sau `Show()`
   là **suy đoán**.
2. **Vòng chờ WPF lỗi / thoát sớm (đường 2).**
   Cho: cùng thời gian, cùng im lặng, lần sau lại chạy. Chống: lệnh chạy từ `ExternalEvent` (lúc Revit rảnh), hiếm khi
   dispatcher đang tạm ngưng. Thuần suy đoán.
3. **Cửa sổ thẻ không mở được (đường 3).**
   Cho: `Process.MainWindowHandle` được hỏi lại mỗi lần và có thể trả cửa sổ không như ý. Chống: phải có dòng báo trong
   khung chat, người thử không nhắc tới (chưa hỏi).
4. **Phím Esc (đường 4, 6).** Cho: không bị khoá 0,5 giây; giữ Esc trong Revit là thói quen. Chống: người thử nói không
   bấm; cửa sổ thẻ không tự lấy bàn phím.
5. **Dừng, cuộc trò chuyện mới, hết giờ, đổi file, bấm đúp:** coi như loại.

## Bài test đã dựng

`tests/AIchatREVIT.Tests/Tools/FbDungThu/S5CardWithoutClickTests.cs` (6 ca, xanh trên net10.0; ghi lại hành vi hiện tại):

- cú bấm trong 0,5 giây đầu bị bỏ qua;
- Esc / đóng cửa sổ từ chối được ngay;
- khung "chưa hiện" một lần: lần đầu "Không" không có thẻ, `DeclinedByUser = true`; lần sau thẻ hiện (mô phỏng đường 1);
- vòng chờ ném lỗi hoặc thoát sớm: "Không", thẻ sau vẫn chạy;
- cửa sổ thẻ không mở được: "Không" và có dòng trong khung chat.

Không có bài đỏ. **Chỉ chạy trên WPF / Revit, không dựng được:** `IsShown()` thật, `PushFrame`, `Window.Show`, bàn phím
và tiêu điểm của cửa sổ thẻ.

## Nhật ký hiện có đủ không: không

`commands.log` chỉ có "Người dùng từ chối", thời gian, và câu "The user declined … card". Bấm Không, Esc, hết giờ, khung
chat không hiện, cửa sổ lỗi đều ra giống nhau.

Đề xuất ghi thêm **một tên lý do (enum)**, kèm số ms thẻ đã chờ; không ghi chữ trên thẻ, tên file:

`ButtonNo`, `EscapeOrClose`, `WindowClosedExternally`, `StopOrNewChat`, `Timeout`, `Cancelled`, `NoSurface`,
`NoRevitContext`, `PaneNotShown`, `PaneCheckFailed`, `WindowFailed`, `WaiterFailed`, `WaiterReturnedEarly`,
`NestedAsk`, `TurnWaitFailed`, `PresentFailed`, `BadChoice`.

Với `PaneCheckFailed`, `WindowFailed`, `WaiterFailed` ghi thêm tên loại lỗi (vd `InvalidOperationException`), trùng việc
S12.

## Phương án sửa

| | Đổi gì | Khách thấy gì | Rủi ro |
|---|---|---|---|
| **A** (đề xuất làm trước) | Ghi lý do như trên. Khi không ai bấm: vẫn "Không", nhưng báo trợ lý "thẻ không hiện / không chờ được, chưa đổi gì" thay vì "khách từ chối" | Trợ lý không còn nói khách đã từ chối; có thể hỏi lại, thẻ mới vẫn phải bấm | Thấp. Đụng cổng an toàn nên cần agent khác rà. Trợ lý gọi lại nhiều lần nếu lỗi kéo dài: câu báo cần dặn thử tối đa một lần |
| **B** (nếu nhật ký ra `PaneNotShown`) | Thẻ ở cửa sổ riêng không đòi khung chat đang hiện nữa; chỉ đòi cửa sổ thẻ mở được (vẫn cố mở khung chat) | Khung chat đóng vẫn thấy cửa sổ hỏi | Nới điều kiện "khung chat đóng thì Không": **chủ dự án phải quyết**; có bài test cũ canh hành vi này. Không tự đồng ý |
| **B'** (thay cho B) | Giữ điều kiện, sau `Show()` bơm tin nhắn một lúc ngắn rồi mới kiểm `IsShown()` | Thẻ hiện sau khi khung chat bật lên | Thời gian chờ là con số cần duyệt; chưa biết Revit có cập nhật trong lúc chờ không |
| **C** (nếu ra `WaiterFailed` / `WindowFailed`) | Đưa lại đúng thẻ đó một lần | Thẻ hiện chậm hơn một nhịp | Vừa: thêm vòng lặp trong cổng; tuyệt đối không áp cho `ButtonNo`, `EscapeOrClose`, `StopOrNewChat`, `Timeout` |

Đề xuất: **A trước**, thử lại trên Revit 2024, rồi chọn B / B' / C theo lý do ghi được.

## Câu chữ chờ duyệt (chỉ khi chọn A)

Chưa viết vào mã. Bản nháp gửi trợ lý (tiếng Anh, trợ lý sẽ thuật lại): "The AIchatREVIT confirmation card could not be
shown or answered, so nothing was changed. The user did not decline. You may try this call once more; if it fails again,
tell the user."

## Cần thử trên Revit 2024 thật (sau khi có A)

1. Đóng khung chat, gọi `delete_elements` trên một tường thử. Ghi: có cửa sổ hỏi không, lý do trong `commands.log`.
2. Mở khung chat nhưng để tab Properties / Project Browser đè lên, gọi lại.
3. Gọi 20 lần liên tiếp `delete_elements` (bấm Không), đếm số lần thẻ tự mất và lý do.
4. Gọi một lệnh hơn 50 phần tử ngay sau khi vừa bấm Đồng ý ở thẻ trước.
