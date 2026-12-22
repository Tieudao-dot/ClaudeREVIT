# Bàn giao: lượt test độc lập của UX 3

Ngày 22/12/2026. Nhánh `rvt/ux3-test`, rà thay đổi `69168e8..ba3d00a`, rồi gộp `rvt/ux3` @ `fae9987` (chốt đợt C) thành
`2137d03`. Người test chưa viết phần nào của UX 3. Số build và test bên dưới đo trên bản **sau khi gộp**.

**Chưa chạy trên Revit thật, chưa vẽ ra giao diện WPF** (máy cloud Linux). Không sửa gì trong `src/`.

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

## Phần chưa kiểm được

- Mọi thứ cần WPF thật: XAML nạp lúc chạy (`StaticResource`, khoá theme), thanh nút ở 240 px và 150 %, bảng và cuộn ngang, lăn chuột
  lồng nhau, "+N", bảng nổi và bàn phím trong đó, chỗ cắt 12 dòng, giao diện tối.
- Nghi vấn cần nhìn trên máy thật (checklist bước 29, 30): bấm câu trong danh sách "+N" có đưa con trỏ về ô nhập không (bảng nổi
  đóng trước khi tìm khung chat); mở lại Skill vẽ có tự cuộn vào tầm mắt không (WPF có thể không báo đổi cỡ lần hai).
- net48 và net8.0 mới biên dịch, chưa chạy test. Cảnh ảnh mới chưa vẽ lần nào. `build.ps1` chưa chạy trên Windows.
- Chưa có CI Windows (lần chốt của quy trình gọn).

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
| Khối ẩn làm nội dung ngắn lại | Nội dung còn lại vừa vùng tin: nút tự ẩn (ScrollFollower về bám cuối). Còn cuộn được: xem L3 |

### L3, mức nhẹ (chưa sửa): nút "↓ Có tin mới" còn lại dù đang ở cuối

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

