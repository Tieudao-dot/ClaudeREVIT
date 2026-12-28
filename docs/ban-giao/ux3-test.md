# Bàn giao: lượt test độc lập của UX 3

Ngày 22/12/2026. Nhánh `rvt/ux3-test`, rà thay đổi `69168e8..ba3d00a`, rồi gộp `rvt/ux3` @ `fae9987` (chốt đợt C) thành
`2137d03`. Người test chưa viết phần nào của UX 3. Số build và test bên dưới đo trên bản **sau khi gộp**.

**Chưa chạy trên Revit thật.** Máy cloud Linux không chạy được WPF; phần đã có CI Windows ghi ở mục "Lượt rà L8, L9 và CI". Người
test không sửa gì trong `src/`.

## Lỗi tìm được ở lượt đầu (L1, L2: đã sửa, xem "Lượt test lại")

### L1, mức vừa: khối "Bắt đầu nhanh" bị kéo về đầu khi khách đang cuộn xem

- **Chỗ:** `src/AIchatREVIT.Chat/Views/ChatPane.xaml.cs`, `OnViewModelPropertyChanged` gọi `MessageScroller.ScrollToTop()` mỗi khi
  nhận thông báo `ShowQuickStart` và giá trị đang là `true`. `src/AIchatREVIT.Chat.Core/ViewModels/ChatViewModel.GonBang.cs`,
  `RaiseQuickStartState` phát thông báo đó cả khi giá trị không đổi.
- **Cách tái hiện:** cuộc trò chuyện trống, khung chat đủ thấp để khối phải cuộn; cuộn xuống; rồi chọn một phần tử trong Revit,
  hoặc sửa mô hình, hoặc bấm "Bỏ" ở "Câu của tôi" (nút nằm ngay trong khối).
- **Khách gặp:** chỗ đang xem nhảy về đầu khối, phải cuộn lại. Cú nhảy còn bị tính là khách tự cuộn, nên tin hệ thống đến sau đó
  có thể làm hiện "↓ Có tin mới".
- **Bằng chứng:** test tạm (không commit) cho thấy phần lõi phát `ShowQuickStart = true` thêm một lần khi bỏ một câu đã lưu và khi
  tình trạng mô hình đổi. Phần cuộn về đầu là đọc mã, chưa chạy trên WPF.
- **Phương án:**
  - A (đề xuất): khung chat nhớ giá trị lần trước, chỉ cuộn về đầu khi khối vừa chuyển từ ẩn sang hiện. Sửa vài dòng ở một file.
  - B: phần lõi chỉ phát thông báo khi giá trị đổi. Đụng nhiều ràng buộc hiển thị hơn.
  - C: để nguyên, ghi vào checklist.
- **Test kèm khi sửa theo A:** quy tắc "chỉ khi chuyển ẩn sang hiện" nên đặt ở lõi để test được. Theo B thì test là:

```csharp
int count = 0;
chat.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(ChatViewModel.ShowQuickStart)) count++; };
chat.SavedPrompts[0].RemoveCommand.Execute(null); // khối đang hiện và vẫn hiện
Assert.Equal(0, count);
```

### L2, mức nhẹ: "↓ Có tin mới" ở cuộc trò chuyện trống đưa xuống cuối khối, không tới tin mới

- **Chỗ:** `ChatPane.xaml`, khối `QuickStart` nằm **dưới** danh sách tin trong cùng `MessageScroller`; `OnNewMessagesClick` cuộn tới
  cuối.
- **Tái hiện / khách gặp:** chưa gửi câu nào, khung thấp, cuộn trong khối, có tin hệ thống mới (ví dụ câu báo đăng nhập): bấm nút thì
  xuống cuối khối, tin mới nằm ở phía trên. Chỉ đọc mã, chưa chạy.
- **Phương án:** A (đề xuất): không hiện nút khi khối "Bắt đầu nhanh" đang hiện. B: bấm nút thì cuộn tới tin mới. C: để nguyên.

## Đã rà, không thấy lỗi

| Mục | Đã kiểm |
| --- | --- |
| Bộ đọc bảng | 5 000 cột, một hàng 100 000 ô, 20 000 hàng, 200 000 dấu `\`, nhiều dấu lẻ, 20 000 dòng có `\|` không thành bảng: xong trong hạn, giữ đúng trần 30 × 8. Bảng về dở từng ký tự không ném lỗi. `\|`, `\\|`, gạch đứng trong mã, CRLF, bảng kết thúc trước danh sách / tiêu đề / khối mã. Chép ra nguyên chữ gốc |
| Đồng hồ, "Đã chép" | Đồng hồ xoá khi lượt xong, lỗi, Dừng, "Cuộc mới"; khung đóng thì dừng hẹn giờ. Hẹn giờ "Đã chép" tự tắt sau 2 giây (đọc mã) |
| Tự cuộn | Khách cuộn lên, vùng tin đổi cỡ, nội dung ngắn lại, đổi cuộc trò chuyện, tin bị bỏ |
| Một lúc một bảng | Mọi đường mở (Skill vẽ, Trợ giúp, "/giup", danh sách cuộc trò chuyện, Mẫu câu); tên đang đổi dở không áp sang file khác |
| Thanh nút, phím | Esc đóng "Thêm", Lịch sử, "+N" trước, không Dừng (đọc mã); phím tắt cũ không đổi |
| Bắt đầu nhanh, "+N" | Không vào tin nhắn, lịch sử, file xuất; gợi ý tối đa 6 |
| Lịch sử có `time` | File cũ, giá trị hỏng, giá trị cực đoan, giới hạn cỡ, cắt chữ, cất và mở lại cuộc, múi giờ. Bản add-in cũ chỉ đọc `role`, `text`, `error` nên bỏ qua khoá mới (đọc mã bản `69168e8`) |
| Gập 12 dòng | Chữ, Chép, lưu câu, lịch sử vẫn đủ; chỉ tin của khách |
| Chữ khách thấy | Không chữ mới nào nhắc "Claude" |
| Số | Số mới nằm ở `Ux3Limits.cs`, `RevitTheme.cs`, `PromptLimits.cs` |
| Phần gộp `fae9987` | Test hàng chờ: lỗi là của test (đọc `CurrentTurn` sau khi đã thả lượt đầu), không thấy lỗi của hàng chờ. Test vẫn kiểm đúng điều cũ (2 lượt, đúng chữ tin chờ, hết chip, tin vào danh sách). Câu "Cuộc mới" khớp chữ trên nút |

Ghi nhận, không tính là lỗi (đã chốt "vượt thì cuộn"): khung thấp mà mở Skill vẽ / Trợ giúp thì thẻ thiết bị, thẻ skill `Admin`,
lời chào có thể nằm dưới mép vùng thẻ, phải cuộn mới thấy.

## Test bổ sung

`tests/AIchatREVIT.Tests/Chat/Ux3DocLapTests.cs`, 20 ca: bảng độc, bảng về dở, tự cuộn, đồng hồ, giờ qua cất và mở lại cuộc, một
lúc một bảng, gợi ý không rò, gỡ hẹn giờ. Không sửa, không xoá, không tắt test cũ.

## Cấy lỗi

Đổi tạm mã, chạy các bài `Ux*`, `UiHygiene*`, `Markdown*`, rồi trả lại. Chạy trên bản trước khi gộp `fae9987` (phần gộp không đụng
các chỗ được cấy).

| # | Lỗi cấy | Kết quả |
| --- | --- | --- |
| 1 | Trần 30 hàng thành 31 | đỏ |
| 2 | Bỏ kiểm số ô tiêu đề và dòng gạch | đỏ |
| 3 | Mất ô thừa | đỏ |
| 4 | Bỏ thoát `\|` | đỏ |
| 5 | Bảng cả trong tin của khách | đỏ |
| 6 | Lượt xong không xoá đồng hồ | đỏ |
| 7 | Vùng tin đổi cỡ tính là khách cuộn | **xanh lúc đầu**; đã thêm `Follower_PositionAndViewportChangingTogether_IsNotAUserScroll` |
| 8 | Đổi cuộc không bám cuối lại | đỏ |
| 9 | Cắt chữ làm mất giờ | đỏ |
| 10 | Bản sao cuộc đã cất mất giờ | đỏ |
| 11 | Gập từ đúng 12 dòng | đỏ |
| 12 | Gợi ý vừa khít vẫn hiện "+N" | đỏ |
| 13 | Mở Skill vẽ không đóng bảng khác | đỏ |
| 14 | Mất tên đang đổi dở | đỏ |
| 15 | Tên đổi dở áp sang file khác | đỏ |
| 16 | Dòng gợi ý hiện cả khi trò chuyện trống | đỏ |
| 17 | Khối hiện lại không đóng danh sách mẫu câu | đỏ |
| 18 | Giờ ngày khác không kèm ngày | đỏ |
| 19 | Đồng hồ không đếm lại từ 0 | đỏ |
| 20 | Đóng khung không dừng hẹn giờ | đỏ (test đọc mã) |
| 21 | Gập cả tin trợ lý | đỏ (test đọc XAML) |
| 22 | Trần vùng thẻ 40 % thành 60 % | đỏ |

## Build và test (sau khi gộp)

| Việc | Kết quả |
| --- | --- |
| Add-in Revit 2024, 2025, 2026, 2027 (Release, xoá `obj` / `bin` giữa các đời) | đạt, 0 cảnh báo, 0 lỗi (như `69168e8`) |
| `AIchatREVIT.UiSnapshot` (net48, net8.0, net10.0) | đạt, 0 cảnh báo (như `69168e8`); chỉ biên dịch |
| Project test `-p:AllTestFrameworks=true` | đạt, 0 lỗi, 120 cảnh báo xUnit (bằng `69168e8`) |
| `dotnet test` net10.0 | 4322 / 4322, không bỏ qua (`69168e8`: 4238) |
| `UiHygieneTests`, `ThemeKeyCollisionTests` | 13 / 13 |
| `node --test "server/apps-script/test/*.test.js"` | 164 / 164 |

## Lượt test lại sau khi sửa L1, L2

Chủ dự án chốt phương án A cho cả hai. Gộp `rvt/ux3` @ `d1a1509` thành `2ac21b5`. Người test không viết bản sửa. Không sửa `src/`.

### Kết quả rà

| Điểm | Kết quả |
| --- | --- |
| L1 đúng chốt | Đạt: chỉ cuộn về đầu khi khối chuyển từ ẩn sang hiện; báo lại cùng giá trị (bỏ câu đã lưu, mô hình đổi) không cuộn |
| Trạng thái đầu | Đạt: khung đọc `ShowQuickStart` lúc gắn view model; khối hiện sẵn thì không cuộn |
| Khung ẩn / hiện lại | Đạt theo mã: Revit giữ một khung suốt phiên, trạng thái đã nhớ giữ nguyên |
| "Cuộc mới" khi khối đang hiện sẵn | Không cuộn về đầu, đúng câu chốt "chỉ cuộn về đầu lúc vừa hiện" (bàn giao `ux3.md` đã ghi hệ quả) |
| L2 đúng chốt | Đạt: khối đang hiện thì nút ẩn; đổi trạng thái khối thì tính lại nút |
| Khối ẩn làm nội dung ngắn lại | Nội dung còn lại vừa vùng tin: nút tự ẩn (ScrollFollower về bám cuối). Còn cuộn được: xem L6 |

### L6, mức nhẹ (đã sửa ở `0f3bd93`): nút "↓ Có tin mới" còn lại dù đang ở cuối

Trước đây mục này ghi là "L3"; số L3 nay chỉ lỗi gập tin dài (`ux3.md`).

- **Chỗ:** `src/AIchatREVIT.Chat.Core/ViewModels/ScrollFollower.cs`, `ScrollChanged`: khi nội dung ngắn lại và vị trí bị kẹp về cuối
  trong lúc khách đã cuộn lên, `extentChange != 0` nên không coi là đã thấy tin mới.
- **Tái hiện:** chưa gửi câu nào, khung rất thấp (riêng lời chào và tin hệ thống đã cao hơn vùng tin); cuộn trong khối; có tin hệ
  thống mới; gõ chữ cho khối ẩn.
- **Khách gặp:** đang ở cuối mà vẫn thấy nút; chữ mới sau đó không tự cuộn cho tới khi khách bấm nút hoặc cuộn. Bấm nút là hết.
- **Bằng chứng:** test tạm ở lõi (không commit): sau bước kẹp, `HasUnseen = true`, `IsFollowing = false`. Chưa chạy trên WPF. Không do
  bản sửa L2 gây ra; hành vi này của `ScrollFollower` có từ trước bản sửa.
- **Phương án:** A (đề xuất): nội dung ngắn lại (`extentChange <= 0`) mà vị trí đang ở cuối thì coi là đã tới cuối, bám cuối lại;
  kèm test. B: để nguyên.

### Cấy lỗi (chạy các bài `Ux3*`)

| Lỗi cấy | Kết quả |
| --- | --- |
| Báo lại cũng cuộn về đầu (lõi) | đỏ |
| Bỏ trạng thái đầu (lõi) | đỏ |
| Không nhớ trạng thái ẩn / hiện | đỏ |
| Nút vẫn hiện khi khối đang hiện (lõi) | đỏ |
| Khung cuộn về đầu như cũ | đỏ (test đọc mã) |
| Khung gắn sai trạng thái đầu | đỏ (test đọc mã) |
| Đổi khối không tính lại nút | đỏ (test đọc mã) |
| Nút theo quy tắc cũ trong khung | đỏ (test đọc mã) |
| Cấy lại lỗi 7 lượt trước (bỏ điều kiện vùng tin đổi cỡ) | đỏ: `Follower_PositionAndViewportChangingTogether_IsNotAUserScroll` |

Phần nối vào khung chat (`ChatPane.xaml.cs`) chỉ được kiểm bằng cách đọc mã; hành vi cuộn thật chờ thử trên Windows.

### Build và test (sau khi gộp `d1a1509`)

| Việc | Kết quả |
| --- | --- |
| Add-in Revit 2024, 2025, 2026, 2027 | đạt, 0 cảnh báo, 0 lỗi |
| `AIchatREVIT.UiSnapshot` | đạt, 0 cảnh báo |
| Project test ba nền | đạt, 0 lỗi, 120 cảnh báo xUnit (bằng `69168e8`) |
| `dotnet test` net10.0 | 4330 / 4330 |
| `UiHygieneTests`, `ThemeKeyCollisionTests` | 13 / 13 |
| Node máy chủ | 164 / 164 |

## Lượt rà cuối: L3 đến L7

Gộp `rvt/ux3` @ `0f3bd93` (L3 đến L6), quy tắc làm việc, rồi `rvt/ux3` @ `8c01667` (L7). Người rà không viết các bản sửa. Không sửa
`src/`. **Chưa chạy trên Revit thật; phần WPF rà bằng cách đọc mã.**

| Sửa | Kết quả rà |
| --- | --- |
| L3 gập theo dòng đo thật | Phép tính đúng: 12 dòng mở, 13 dòng gập. Đặt `LineHeight` rồi đo lại dừng sau một lượt (`NaN` so bằng `NaN`). Đổi cỡ chữ đo lại. Tin trợ lý không đụng (`IsCollapsible` sai thì không đo dòng). `FormattedText` biên dịch đạt trên net48 |
| L4 Trợ giúp một thanh cuộn | Esc và nút "?" không đổi đường đóng; mở thì cuộn tới đầu bảng; lăn chuột do vùng thẻ xử lý; danh sách cuộc trò chuyện vẫn dùng `HelpPanelMaxHeight` |
| L5 ô chọn theo theme | Đủ `PART_EditableTextBox`, `PART_Popup`, `ItemsPresenter`; gõ được và không gõ được; tài nguyên theme dùng `DynamicResource`. Kiểu chỉ gắn vào tài nguyên của khung và cửa sổ của add-in, không vào `Application`. Một điểm hình thức: xem L8 |
| L6 bám cuối lại | Còn cách cuối thì không bám; nội dung dài ra không kéo khách đang đọc |
| L7 Esc đóng danh sách xổ | Đóng danh sách trước thẻ xác nhận và trước phím Dừng; phím đã nhận nên không tới `OnShortcutPreviewKeyDown`; chữ đã gõ giữ nguyên. Duyệt cây hiển thị chỉ chạy khi bấm Esc, chỉ đi qua phần tử hiển thị nên không ném lỗi. Các đường Esc khác không đổi |
| Ảnh chụp | Đồng hồ cố định đặt trước khi gắn lịch sử. Cảnh 41 (mẫu đầu có ô chọn tầng, mô hình mẫu có 2 tầng) và 42 không thấy chỗ treo vô hạn (mọi bước chờ có hạn 20 giây, cả chương trình 8 phút). Popup trên máy CI chưa chạy lần nào: nếu không mở được thì cảnh 41 báo đỏ |

**Nghi vấn Esc lúc đang chạy** (hộp điền mẫu câu còn mở khi lượt chạy): xảy ra được ở mã trước L7. `StartTurn` chỉ đóng khối "Mẫu
câu", không đóng hộp điền; khách gõ tin khác rồi gửi thì hộp và ô chọn tầng vẫn còn; Esc đi qua `OnShortcutPreviewKeyDown` trước ô
chọn nên dừng việc. Có sẵn từ `69168e8`. L7 sửa chỗ này.

### L8, mức nhẹ (đã sửa ở `07cd176`): danh sách xổ có thanh cuộn dọc luôn hiện

- **Chỗ:** `RevitStyles.xaml`, kiểu `ComboBox`, phần `PART_Popup`: `<ScrollViewer>` không đặt `VerticalScrollBarVisibility`. Giá trị
  mặc định của `ScrollViewer` là `Visible`; hai Setter `ScrollViewer.…` đặt trên `ComboBox` không tự truyền vào khung cuộn trong mẫu.
- **Khách gặp:** danh sách chỉ vài tầng vẫn có rãnh thanh cuộn bên phải. Chỉ đọc mã, chưa xem; ảnh cảnh 41 trên CI sẽ cho thấy.
- **Phương án:** A (đề xuất): thêm `VerticalScrollBarVisibility="Auto"` vào `ScrollViewer` đó. B: để nguyên.

### Cấy lỗi

| Sửa | Lỗi cấy | Kết quả |
| --- | --- | --- |
| L3 | Lấy dòng thấp nhất; không coi là lẫn phông; đo theo `LineSpacing` như cũ; bỏ DPI | đỏ |
| L3 | Bỏ đo lại sau khi đặt `LineHeight`; đổi cỡ chữ không đo lại | xanh lúc đầu, đã thêm test đọc mã, nay đỏ |
| L4 | Trợ giúp lại có khung cuộn riêng | đỏ |
| L4 | Mở Trợ giúp không cuộn tới đầu | xanh lúc đầu, đã thêm test đọc mã, nay đỏ |
| L5 | Mất `PART_Popup`; nền danh sách xổ viết cứng | đỏ |
| L5 | Ô gõ không hiện khi `IsEditable` | xanh lúc đầu, đã thêm test, nay đỏ |
| L6 | Trở lại `extentChange == 0`; nội dung ngắn lại là bám dù còn cách cuối | đỏ |
| L6 | Ở cuối là bám kể cả khi nội dung dài ra | xanh lúc đầu, đã thêm test, nay đỏ |
| L7 | Không đóng danh sách; đóng mà không nhận phím; chỉ tìm ở gốc; thẻ xác nhận nhận Esc trước | đỏ |
| L7 | Bỏ hẳn nhánh đóng danh sách | xanh lúc đầu, đã thêm test đọc mã, nay đỏ |

Phần lớn test cho phần WPF chỉ đọc mã: chúng giữ mã khỏi bị đổi, không chứng minh hành vi trên Windows.

### Build và test (bản sau khi gộp `8c01667`)

| Việc | Kết quả |
| --- | --- |
| Add-in Revit 2024, 2025, 2026, 2027 | đạt, 0 cảnh báo, 0 lỗi |
| `AIchatREVIT.UiSnapshot` | đạt, 0 cảnh báo (chỉ biên dịch) |
| Project test ba nền | đạt, 0 lỗi, 120 cảnh báo xUnit |
| `dotnet test` net10.0 | 4346 / 4346, không bỏ qua |
| Node máy chủ | 164 / 164 |

## Lượt rà L8, L9 và CI

Gộp quy tắc làm việc rồi `rvt/ux3` @ `cdc46cb`. Người rà không viết hai bản sửa. Không sửa `src/`.

| Sửa | Kết quả rà (đọc mã) |
| --- | --- |
| L8 thanh cuộn danh sách tầng | Đúng chốt: `VerticalScrollBarVisibility="Auto"`, chỉ hiện khi danh sách dài hơn khung |
| L9 đường kẻ đáy vùng thẻ (`TopCardsEdge`) | Đúng chốt: hiện theo `ComputedVerticalScrollBarVisibility` nên vùng trống hay không cuộn thì ẩn. Vẽ đè trong cùng ô lưới, cao một nét, `IsHitTestVisible="False"` nên không chặn thẻ hay thanh cuộn, không đổi phép đo của khung cuộn (không đổi qua lại, trần 40 % giữ nguyên). Màu và độ dày lấy bằng `DynamicResource` nên đổi theme theo |

### Cấy lỗi: 9 / 9 đỏ

| Lỗi cấy | Kết quả |
| --- | --- |
| L8: bỏ `Auto`; đặt `Visible` | đỏ |
| L9: đường kẻ luôn hiện; chặn chuột; mất canh đáy; buộc theo thanh cuộn ngang; kẻ cạnh trên; màu viết cứng; chiếm hàng riêng | đỏ (test đọc XAML) |

### CI Windows 50982430946 trên `1b7f473` (bản có L1 đến L7, chưa có L8, L9)

Số do thread UX 3 chuyển; người test không tự đọc CI.

- net48 và net10.0: 4346 / 4346. net8.0: 4345 / 4346.
- Đỏ đúng một test của quản lý thiết bị, `DeviceServiceTests.SlowWriter_DoesNotStarveTheOtherSession_NoWriteIsLost` (mong 20,
  được 19). Chủ dự án giao thread Quản lý thiết bị soi; UX 3 không đụng.
- Ảnh giao diện: 208 ảnh, 0 lỗi; L3, L4, L5 nhìn đúng trong ảnh.

### Build và test (bản sau khi gộp `cdc46cb`, máy cloud)

| Việc | Kết quả |
| --- | --- |
| Add-in Revit 2024, 2025, 2026, 2027 | đạt, 0 cảnh báo, 0 lỗi |
| `AIchatREVIT.UiSnapshot` | đạt, 0 cảnh báo (chỉ biên dịch) |
| Project test ba nền | đạt, 0 lỗi, 123 cảnh báo xUnit (trước đó 120) |
| `dotnet test` net10.0 | 4347 / 4347, không bỏ qua |
| Node máy chủ | 164 / 164 |

Ba cảnh báo thêm là một câu `xUnit2029` ở `Ux3FixTests.TopCards_DrawAThinLineAtTheBottom_…` (dùng `Assert.Empty(… .Where(…))`
thay cho `Assert.DoesNotContain`), đếm trên ba nền. Đã sửa ở `49474f4`: gộp lại thì còn 120 cảnh báo, `dotnet test` net10.0
4347 / 4347, câu kiểm mới vẫn đỏ khi cấy lỗi "đường kẻ chiếm hàng riêng".

### Chưa kiểm được (tính tới lượt này)

- Chưa chạy trên Revit thật.
- L8, L9 chưa có CI: chưa thấy trong ảnh.
- Thao tác thật: phím Esc (L7), bàn phím trong bảng nổi và ô chọn, lăn chuột lồng nhau, tự cuộn, "+N" có đưa con trỏ về ô nhập
  không, mở lại Skill vẽ có tự cuộn vào tầm mắt không (checklist bước 29, 30).
- Chỗ cắt 12 / 13 dòng ở màn hình 100 % và 150 % thật; chữ dùng phông thay thế (biểu tượng cảm xúc, chữ Hán…) có thể cao hơn dòng
  đo bằng chữ thử "Ăg"; thời gian đo với tin dán vài trăm dòng khi kéo đổi cỡ khung.


## Rà bản sửa mất lịch sử trò chuyện (`63614d1`, `49f5326`)

Đọc mã, thử phá bằng test tạm, cấy lỗi. Máy cloud Linux; chưa chạy trên Windows / Revit thật.

### Lỗi còn trong `src/` (chưa sửa, chờ chủ dự án chọn)

| Mức | Lỗi | Chỗ |
|---|---|---|
| Vừa | Cuộc chưa lưu được của file còn mở nhưng không đang xem không được ghi lúc đóng Revit, dù file đã hết bận | `ChatHistoryController.Flush` |
| Vừa | Cuộc kẹt trong bộ nhớ của một đường dẫn ghi đè lịch sử của file được Save As lên đó sau đó | `RetryUnsaved`, `ReadCode` |
| Vừa | Save As về lại đường dẫn lúc mở, nơi nay là lịch sử của file khác: bị ghi đè | `EnsureRead`, `adopting` |
| Nhẹ | Save As (chưa chat) đè lên file đã có 20 cuộc: mất cuộc cũ nhất | `Merge` |
| Nhẹ | Một cuộc đã cất hỏng một phần thì bị bỏ lặng lẽ, không có bản `.hong` | `ChatHistoryRecord.FromJson` |
| Nhẹ | Trên 200 tin, Save As đi rồi về: cuộc bị nhân đôi, báo "mở được lịch sử cũ" | `Merge`, `StartsWith` |
| Nhẹ | Ghi hụt (không phải đọc hụt) thì menu vẫn ghi "Đang lưu lịch sử…" | `StateText` |
| Nhẹ | Mỗi cuộc kẹt thêm khoảng 0,2 giây mỗi lần đổi file và sau mỗi lượt | `RetryUnsaved` |

### Test bổ sung

`tests/AIchatREVIT.Tests/Chat/History/HistoryLossGuardTests.cs`: các chỗ chặn mà cấy lỗi cho thấy chưa test nào canh.

### Cấy lỗi

36 lỗi trong `Chat.Core/History`. Sau khi thêm test: 34 đỏ trên Linux; 2 lỗi còn lại (`DeleteProject` / `DeleteAll` nuốt lỗi)
chỉ test chạy trên Windows mới bắt được.

### Build và test (sau khi gộp `49f5326`)

Addin 2024–2027 và UiSnapshot: 0 cảnh báo, 0 lỗi. Test biên dịch ba nền: 120 cảnh báo, 0 lỗi. `dotnet test` (net10.0) hai
lần: 4384 / 4384. Node: 164 / 164.

### Test chập chờn

`Ux2GopTests.DoubleClickSend_…` là đua trong test: nó đọc `chat.CurrentTurn` sau `Release(0)`, lúc đó có thể đã là lượt của
tin chờ. Chèn tạm độ trễ 300 ms sau `Release(0)` thì đỏ đúng kiểu này. Không do UX 3. Chưa sửa.

## Rà bản viết lại phần lưu lịch sử trò chuyện (`9d2ae73`), KHÔNG ĐẠT

Lượt test độc lập mới, máy cloud Linux. Chưa chạy trên Windows / Revit thật. Mã trong `src/` không sửa.

### Lỗi đã tái hiện bằng test tạm (không commit), chờ chủ dự án chọn cách xử lý

| Mã | Loại | Lỗi | Chỗ | Gặp thật |
| --- | --- | --- | --- | --- |
| H1 | Mất dữ liệu | Thẻ "Xoá lịch sử của file này" đang mở mà khách đổi view sang dự án khác rồi bấm Xoá: lịch sử của dự án KHÁC bị xoá hết, dự án định xoá còn nguyên | `ChatHistoryController.ClearProject` đọc `_active` sau `Confirm` | Hiếm (chưa thử trên Revit là đổi view được lúc thẻ mở) |
| H2 | Mất dữ liệu | Như H1 với nút xoá một cuộc: xoá cuộc cùng vị trí trong danh sách của dự án khác (hoặc ném lỗi vượt chỉ số) | `ChatHistoryController.Conversations.cs` `DeleteConversation` | Hiếm |
| H3 | Mất dữ liệu | Đã chat trong phiên rồi Save As đè lên dự án đủ 20 cuộc: cắt ngay về 20 (1 + 20 mất 1 cuộc; 20 + 20 mất cả 20 cuộc của dự án đích) | `Conversation.Added` dính từ trước lúc gộp; `Fit` | Hiếm |
| H4 | Mất dữ liệu | Lịch sử ở đường dẫn đang mang mã tạo file khác (file khác chép đè, hay Save As đè lúc đang tắt lưu), đúng lúc đó file bận: tin mới được giữ, rồi ghi nốt vào file còn mang mã cũ; mở lại thì bị coi là file khác và bỏ cả tin mới | `RetryUnsaved` / `Flush` → `Fold` giữ `CreationGuid` cũ; `SwitchTo` gọi `RetryUnsaved` trước `Revive` | Gần như không |

### Cách cư xử đã xét

- Gộp hơn 16 MB bị cắt về 8 MB dù khách chưa thêm gì: đúng như mã; cần hai lịch sử gần 8 MB cùng gộp, gần như không tới.
- Cuộc này là phần đầu của cuộc kia: không mất chữ; có thể mất tên tự đặt, giờ và mã phiên của cuộc ngắn.
- `Fit` khi cuộc đang mở trên 200 tin (kể cả do tin hệ thống) áp luôn trần số cuộc và 8 MB dù khách chưa thêm gì (đọc mã).

### Test thêm (đều xanh)

- `HistoryRandomTests`: 150 chuỗi một cửa sổ và 80 chuỗi hai cửa sổ, 60 bước, hạt giống cố định, khoảng 2 giây. Lúc rà đã chạy
  thêm 20.000 chuỗi một cửa sổ, 15.000 chuỗi hai cửa sổ không tắt / bật: không mất gì ngoài ca đã chấp nhận. Hai cửa sổ kèm
  tắt / bật lộ H4. Chuỗi ngẫu nhiên không đổi dự án lúc thẻ xoá đang mở (H1, H2).
- `HistoryLossGuardTests`: thêm 6 bài cho các chỗ cấy lỗi mà chưa test nào canh.

### Cấy lỗi

48 lỗi trong `Chat.Core/History` (không tính bài soi danh sách chỗ ghi). 45 đỏ sau khi thêm test. Còn xanh: hai lỗi nuốt lỗi
của nút xoá (chỉ test trên Windows bắt được) và bỏ câu kiểm lối tắt trong `Commit` (tương đương: dòng kế vẫn chặn ghi).

Bài `EveryPlaceThatWritesDeletesOrRenames_IsOnTheReviewedList` không soi lời gọi `Delete(code)`, `KeepDamaged`, `CopyDamaged`,
`RestoreFromTemporary` bên trong `ChatHistoryStore`.

### Đo thời gian ghi (Linux, chạy trên luồng giao diện)

| Cỡ file | Ghi khi chưa thêm gì | Ghi sau khi thêm tin | Đọc |
| --- | --- | --- | --- |
| 1,2 MB | 46 ms | 94 ms | 35 ms |
| 4,2 MB | 55 ms | 88 ms | 50 ms |
| 7,8 MB | 76 ms | 206 ms | 32 ms |

Ghi sau lượt, khi danh sách tin đổi, khi đổi dự án và lúc đóng Revit (mỗi dự án một lần); không ghi lúc đang gõ hay chữ đang về.

### Quyết định tự chọn

- Gộp `origin/rvt/qltb-test-on-dinh` @ `016fe26` (hai bài test thiết bị chập chờn, người khác đã rà) theo tin của bên giao việc,
  trước lượt kiểm cuối. Không xung đột; `DeviceServiceTests.cs` không rà lại, không sửa.

## Rà bản sửa thẻ xoá (`da15026`), ĐẠT

Chỉ rà phần xoá nhầm (H1, H2). H3, H4 và các điểm nhẹ để việc riêng theo chốt của chủ dự án, không tính cho lượt này. Máy
cloud Linux; chưa chạy trên Windows / Revit thật.

- Ba nút xoá lịch sử chỉ được gọi từ `HistoryBar.xaml` và `ConversationsPanel.xaml`. Sau thẻ, "Xoá lịch sử của file này" và
  "Xoá một cuộc" đều kiểm lại đúng cuộc, đúng mã file; "Xoá toàn bộ" không giữ ngữ cảnh. Không tìm ra đường xoá nhầm khác.
- `HistoryCardGuardTests`: thêm các tình huống lúc thẻ mở (mở cuộc khác kể cả cuộc đang hỏi, cửa sổ khác ghi rồi gộp, Save As
  đi rồi về, nút xoá thứ hai, đóng khung chat, đóng Revit, tắt lưu, dự án chưa lưu).
- Cấy lỗi 15 nhánh: 14 đỏ. Còn xanh: gán lại `_active` sau phép kiểm (tương đương).
- Tài liệu `ux3-lich-su-viec-rieng.md`: chép mã ra chạy đúng 3 ca đỏ (20/21, 20/40, mất "new1"), rồi bỏ; bộ test không có bài
  đỏ hay `Skip` vì H3, H4.

Ghi nhận, không sửa, không tính là lỗi của lượt này:

- Thẻ "Cuộc trò chuyện mới lúc đang trả lời": lượt xong lúc thẻ mở và khung chat chuyển sang file B thì đồng ý sẽ mở cuộc mới
  ở B. Cuộc đang mở của B được cất, nhưng nếu B đã đủ 20 cuộc và đã chat trong phiên thì cuộc cũ nhất của B bị bỏ theo trần
  (đã tái hiện bằng test tạm; bảng ở `ux3.md` ghi "không mất" là chưa đủ). Gần như không gặp.
- Đang tắt lưu lịch sử mà xoá một cuộc: chỉ bỏ trong bộ nhớ, trên đĩa còn, bật lại thì hiện lại (tái hiện bằng test tạm; có từ
  trước). Hộp hỏi ghi "Xoá ... khỏi máy? Không lấy lại được".
- Đang hoàn tác từng bước mà bấm "Xoá lịch sử của file này": `NewConversation` bỏ qua, các tin trên màn hình có thể được ghi
  lại (đọc mã, chưa tái hiện; nút Hoàn tác mặc định tắt).

## CI của bản cuối `b5b19ef`: XANH

Lần chạy `51021049849` (22/12/2026): test 4450/4450 trên net48, net8.0, net10.0; Node 164/164; 208 ảnh giao diện, 0 lỗi; đóng gói
được cả hai bộ cài. Bước thử cài, PDF và ký thử không chạy lần này (CI tự bỏ vì lần đẩy không chạm vùng đó); lần gần nhất đạt là
`50977705045` trên `6aa542d`. Bản sửa hai test thiết bị (`016fe26`) nằm trong lần chạy này.
