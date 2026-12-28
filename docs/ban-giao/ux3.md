# Bàn giao: UX / UI khung chat đợt 3

Kế hoạch và chốt: `docs/cai-thien/ke-hoach-ux3.md`, điểm "22/12/2026, UX / UI khung chat đợt 3" trong `CLAUDE.md`. Đi theo quy
trình gọn. CI Windows 50977705045 trên `6aa542d` (nhánh test) xanh: test 4322/4322 trên net48, net8.0, net10.0; `build.ps1` đã
chạy trên Windows; chụp 200 ảnh trong khoảng 50 giây. Các sửa sau đó (mục cuối) chưa qua CI.

## Đợt A (ý 1, 2, 4, 5, 6), nhánh `rvt/ux3`

**Chưa chạy trên Revit thật; giao diện WPF chưa xem bằng mắt** (máy cloud Linux chỉ biên dịch được).

| Ý | Đã làm | Chỗ chính |
| --- | --- | --- |
| 1 Bảng thật | Bộ đọc nhận bảng kiểu GitHub, chỉ cho câu trả lời (nơi khác gọi bộ đọc, kể cả xuất PDF skill, giữ như cũ); tối đa 30 hàng dữ liệu, 8 cột; cuộn ngang; nút Chép vẫn ra chữ gốc | `Markdown/MarkdownParser.cs`, `Controls/MarkdownView.cs` |
| 2 Chép | Câu trả lời luôn thấy nút Chép mờ, rõ khi rê chuột hoặc khi bàn phím đứng ở nút; khối mã có "Chép mã"; chép được thì hiện "Đã chép" 2 giây. Tin của khách và tin hệ thống giữ như cũ | `ChatPane.xaml`, `Controls/CopyFeedback.cs` |
| 4 Có tin mới | Nút nổi góc dưới danh sách, chỉ hiện khi khách đã cuộn lên **và** có tin mới hay chữ mới; bấm hoặc tự cuộn xuống cuối thì ẩn | `ViewModels/ScrollFollower.cs` |
| 5 Đồng hồ | " · 0:42" ngay sau chữ trạng thái từ đầu lượt (từ một giờ: " · 1:02:03"); hẹn giờ chỉ chạy khi có lượt, tắt khi lượt xong và khi khung đóng | `ViewModels/ChatViewModel.DongHo.cs`, `ChatPane.xaml.cs` |
| 6 Nhãn | File xuất cuộc trò chuyện ghi "Trợ lý" (nhãn trên màn hình vốn đã là "Trợ lý") | `ChatTexts.Ux2C.cs` |

### Cách hiểu đã dùng (chủ dự án đổi được)

- "30 hàng" là 30 hàng dữ liệu, không tính hàng tiêu đề.
- Số ô của dòng tiêu đề và dòng gạch lệch nhau thì không coi là bảng (hiện nguyên văn). Hàng thiếu ô thì bù ô trống; hàng thừa
  ô thì phần thừa gộp vào ô cuối, ngăn bằng " | ", để không mất chữ.
- Bảng phải có dấu `|` ở dòng gạch. Căn lề cột (`:---:`) chưa làm: chữ trong ô căn trái.

### Số khách gặp

| Số | Ở đâu | Trạng thái |
| --- | --- | --- |
| 30 hàng, 8 cột | `Ux3Limits.cs` | Đã chốt 22/12/2026 |
| "Đã chép" 2 giây | `Ux3Limits.cs` | Đã chốt 22/12/2026 |
| Ô bảng rộng tối đa 240 (quá thì xuống dòng trong ô) | `RevitTheme.cs` (`TableCellMaxWidth`) | **Chờ duyệt** (đề xuất: bằng bề rộng tối thiểu của khung chat) |
| Nút Chép mờ 55 % | `RevitTheme.cs` (`FadedOpacity`) | **Chờ duyệt** |

### Lời văn mới (đợt A), chờ duyệt

| Chỗ hiện | Câu cũ | Câu mới |
| --- | --- | --- |
| Nút ở khối mã | (không có) | Chép mã |
| Rê chuột vào "Chép mã" | (không có) | Chép đoạn mã này. |
| Nút Chép / Chép mã sau khi bấm | (không đổi chữ) | Đã chép |
| Nút nổi | (không có) | ↓ Có tin mới |
| Rê chuột vào nút nổi | (không có) | Xuống cuối cuộc trò chuyện. |
| Dưới bảng quá hàng | (không có) | Còn 12 hàng, bấm Chép để lấy cả bảng. |
| Dưới bảng quá cột | (không có) | Còn 3 cột, bấm Chép để lấy cả bảng. |
| Dưới bảng quá cả hai | (không có) | Còn 12 hàng và 3 cột, bấm Chép để lấy cả bảng. |
| Cạnh dòng trạng thái | (không có) | · 0:42 |
| Người nói trong file xuất | AIchatREVIT | Trợ lý |

Câu "còn N hàng…" là câu đã chốt; hai câu có "cột" là câu viết thêm theo cùng kiểu.

### Kiểm

- `dotnet test` (net10.0, máy cloud): 4262/4262 (trước đợt: 4238/4238; thêm 24 ca ở `tests/AIchatREVIT.Tests/Chat/Ux3ATests.cs`).
  Không sửa, không bỏ test cũ. `build.ps1` thêm một dòng chép `checklist-ux3.md` vào `out/` (test
  `BuildScript_CopiesEveryChecklist` đòi; commit `103e640` còn thiếu nên đỏ đúng 1 ca đó, đã sửa ở commit sau).
- Build add-in Revit 2025 (Release) và `AIchatREVIT.UiSnapshot` (kéo theo khung chat WPF trên net48, net8.0, net10.0): 0 cảnh báo.
- Chưa kiểm: hình dạng thật của bảng, cuộn ngang và lăn chuột trên bảng, nút mờ / rõ, vị trí nút nổi và đồng hồ, cỡ 240 px, giao
  diện tối.

## Đợt B (ý 3, 8, 9, 16) và sửa tự cuộn, nhánh `rvt/ux3`

**Chưa chạy trên Revit thật; giao diện WPF chưa xem bằng mắt.** Commit: `680e5f8` (đợt B), `147d25d` (tự cuộn); các chốt
22/12/2026 sau đợt B làm ở một commit riêng trong đợt C (mục "Chốt sau đợt B"). Đợt B không còn điểm chờ.

| Ý | Đã làm | Chỗ chính |
| --- | --- | --- |
| 3 Một lúc một bảng | Mở Trợ giúp / Cuộc trò chuyện / Skill vẽ / Mẫu câu thì bảng kia đóng; ô nhập, hộp điền mẫu câu, ô tìm và tên đang đổi dở được giữ; vùng thẻ phía trên cao tối đa 40 %, vượt thì cuộn, lăn chuột không kẹt | `ViewModels/ChatViewModel.GonBang.cs`, `ChatPane.xaml` (`TopCards`) |
| 8 Thanh một dòng | "Cuộc trò chuyện mới", "Cài đặt", "Thêm ▾", "?" | xem "Thanh nút và Thêm ▾" |
| 9 Bắt đầu nhanh | Cuộc trò chuyện trống hiện khối ở vùng tin: gợi ý (tối đa 6), câu mẫu, "Câu của tôi", "Xem trợ giúp". Khối đang hiện thì "Mẫu câu" và "5 phút đầu" chỉ trỏ về khối | `Views/QuickStartView.xaml` |
| 16 Gợi ý một dòng | Đã chat thì trên ô nhập có một dòng gợi ý; câu không vừa ẩn sau "+N", bấm mở danh sách đủ | `Controls/SuggestionLine.cs`, `Ux3Layout.cs` |
| Tự cuộn (chủ dự án chốt "Sửa luôn" 22/12/2026) | Chỉ khi khách tự cuộn mới thôi bám cuối; thẻ hiện ra làm vùng tin thấp đi thì vẫn bám; vị trí bị kẹp không tính; sự kiện của khung cuộn con (bảng, khối mã) bị bỏ qua | `ViewModels/ScrollFollower.cs`, `ChatPane.xaml.cs` |

### Đã duyệt (chủ dự án, 22/12/2026), thay các chỗ ghi "Chờ duyệt" của đợt A

Ô bảng rộng tối đa 240; 30 hàng không tính hàng tiêu đề; hàng thừa ô thì dồn vào ô cuối; bảng lệch hiện nguyên chữ; nút Chép mờ
55 %; toàn bộ lời văn mới của đợt A.

### Thanh nút và "Thêm ▾" (cho nhánh khác muốn thêm nút)

Tất cả ở `src/AIchatREVIT.Chat/Views/ChatPane.xaml`, `Grid.Row="0"`:

- `controls:ShrinkFirstPanel x:Name="Toolbar"` (`Controls/ShrinkFirstPanel.cs`): một dòng, **chỉ phần tử đầu co lại**. Thứ tự:
  `NewConversationButton`, `views:SettingsBar`, `MoreButton`, `views:HistoryBar x:Name="HistoryMenu"` (không có nút, chỉ là bảng nổi),
  `HelpToggle`, `Popup x:Name="MorePopup"`.
- Mục trong "Thêm ▾": `StackPanel x:Name="MoreItems"` trong `MorePopup` (Skill vẽ, Lịch sử, Mẫu câu).
- Thêm một nút ít dùng: thêm `Button` / `ToggleButton` vào `MoreItems` (`Margin="{DynamicResource CR.BlockMargin}"`), gắn
  `Click="OnMoreItemClick"` để đóng bảng, chữ ở `ChatTexts`, có `AutomationProperties.Name`; sửa `MoreMenuToolTip` và test
  `Ux3BTests.Toolbar_HasTheThreeAlwaysVisibleButtons_AndMoreHasTheOtherThree` (test khoá danh sách mục). Đây là cách nên dùng.
- Thêm nút luôn thấy trên thanh: đặt trước `MoreButton`, `Style="{DynamicResource CR.ToolbarButton}"` (hoặc `CR.ToolbarToggle`),
  `Margin="{DynamicResource CR.ControlGap}"`. Cân nhắc: ở 240 px thêm nút nữa thì "Cuộc trò chuyện mới" gần như mất chữ.
- Nút mở bảng trong vùng thẻ: thêm giá trị vào `ChatPanel` và `CloseOtherPanels` (`ChatViewModel.GonBang.cs`) nếu là "bảng".

### Cách hiểu đã dùng (chủ dự án đổi được)

- Khung hẹp: chữ "Cuộc trò chuyện mới" bị cắt bằng "…" (ước tính ở 240 px, chưa đo thật).
- Khối "Bắt đầu nhanh" ẩn theo quy tắc cũ của gợi ý (ô nhập có chữ, đang chạy, bị khoá, đang xem trước bảng). Lúc khối ẩn thì
  "Mẫu câu" mở danh sách trên ô nhập như trước, "5 phút đầu" liệt kê câu mẫu như trước.
- Trần 40 % gồm cả mục Skill vẽ (chốt 22/12/2026), chung một khung cuộn `TopCards`.
- Bảng Cài đặt và bảng Lịch sử (bảng nổi, bấm ra ngoài là đóng) không tính là "bảng".
- Khách tự bấm Đóng danh sách cuộc trò chuyện thì ô đổi tên dở bỏ như cũ; chỉ giữ khi bảng tự đóng.
- Esc đóng "Thêm", Lịch sử, danh sách "+N" trước (không Dừng việc đang chạy). Bảng vừa mở trong vùng thẻ tự cuộn vào tầm mắt.
- Dòng gợi ý đứng đúng chỗ khối gợi ý cũ (đầu `PromptBar`).

### Số

| Số | Ở đâu | Trạng thái |
| --- | --- | --- |
| Vùng thẻ tối đa 40 % | `Ux3Limits.cs` | Đã chốt 22/12/2026 |
| Gợi ý tối đa 6 | `PromptLimits.MaxPromptSuggestions` | Đã chốt 22/12/2026 |
| Nút trên thanh: đệm 6/2, không bề rộng tối thiểu (nút thường: 10/2, 64); chỉ áp cho thanh này | `RevitTheme.cs` (`ToolbarButtonPadding`), `RevitStyles.xaml` | Đã duyệt 22/12/2026 |

### Lời văn mới (đợt B), đã duyệt 22/12/2026

| Chỗ hiện | Câu cũ | Câu mới |
| --- | --- | --- |
| Nút trên thanh | (không có) | Thêm ▾ (tên đọc màn hình: Thêm) |
| Rê chuột vào "Thêm ▾" | (không có) | Mở Skill vẽ, Lịch sử, Mẫu câu. |
| Đầu khối ở trò chuyện trống | Gợi ý câu lệnh | Bắt đầu nhanh |
| Nút cuối khối | (không có) | Xem trợ giúp |
| "5 phút đầu" khi khối đang hiện | Bấm một câu để điền vào ô nhập (chưa gửi). Sửa nếu cần rồi bấm Gửi. (kèm 3 câu mẫu) | Xem các câu ở khối “Bắt đầu nhanh” |
| Cuối dòng gợi ý | (không có) | +N |
| Rê chuột vào "+N" | (không có) | Xem cả danh sách gợi ý (còn N câu chưa hiện). |
| Rê chuột vào câu trên dòng gợi ý | Điền câu này vào ô nhập (chưa gửi). | (cả câu gợi ý, xuống dòng) Điền câu này vào ô nhập (chưa gửi). |
| Tiêu đề và dòng nhắc trên gợi ý sau khi đã chat | Gợi ý câu lệnh / Bấm một câu để điền… | (bỏ) |
| Trợ giúp, dòng Skill vẽ (chốt 22/12/2026) | (nút Skill vẽ, hoặc gõ / rồi chọn skill) | (bấm Thêm ▾ rồi Skill vẽ, hoặc gõ / rồi chọn skill) |
| Chữ trên nút đầu thanh (chốt 22/12/2026) | Cuộc trò chuyện mới | Cuộc mới (chỉ chữ trên nút; tên đọc màn hình, rê chuột, các chỗ khác giữ nguyên) |

### Chốt sau đợt B (chủ dự án, 22/12/2026)

Duyệt, giữ như đã viết: nút trên thanh đệm hai bên 6, bỏ bề rộng tối thiểu, chỉ áp cho thanh này, số ở một chỗ; khối "Bắt đầu
nhanh" ẩn khi ô nhập có chữ; Cài đặt và Lịch sử ngoài luật "một lúc một bảng"; Esc đóng "Thêm ▾", Lịch sử, "+N" trước, không dừng
việc đang chạy; toàn bộ lời văn mới của đợt B.

Năm việc làm thêm:

1. Test `UiHygieneTests.Toolbar_WrapsItsButtons_SoFourOfThemFitTheMinimumWidth` đổi thành
   `Toolbar_StaysOnOneLine_WithAllItsButtons`: trước đòi `WrapPanel` chứa `SettingsBar`, `HistoryBar`; nay đòi `ShrinkFirstPanel`,
   cấm `WrapPanel` trong thanh, đủ các nút đúng thứ tự. Đã thử tạm đổi sang `WrapPanel`: test đỏ.
2. Đổi tên (nội dung giữ nguyên) `PromptToolsViewModelTests.Suggestions_HideAfterTheFirstMessage_…` thành
   `QuickStartSuggestions_HideAfterTheFirstMessage_…`.
3. Dòng Skill vẽ trong Trợ giúp: "bấm Thêm ▾ rồi Skill vẽ".
4. Chữ trên nút đầu thanh: "Cuộc mới" (`ChatTexts.NewConversationButtonText`). Các chỗ khác còn ghi "Cuộc trò chuyện mới" chưa đổi.
5. Mục Skill vẽ chuyển vào chung khung cuộn với các thẻ (`TopCards`): hai phần cộng lại không quá 40 % chiều cao khung chat. Danh
   sách skill bên trong vẫn có trần riêng.

### Kiểm (đợt B)

- `dotnet test` (net10.0): 4280/4281; 1 đỏ là test ở mục "Chờ quyết" 1. Thêm 19 ca (`Ux3BTests.cs`, `Ux3ScrollTests.cs`). Không
  sửa, không bỏ test cũ.
- Build add-in Revit 2025 và `AIchatREVIT.UiSnapshot` (Release): 0 cảnh báo, 0 lỗi.

### Phần chưa kiểm được

- Mọi thứ nhìn bằng mắt: thanh nút ở 240 px và cỡ chữ 150 %, dòng gợi ý và "+N", khối "Bắt đầu nhanh", vùng thẻ 40 %, lăn chuột
  lồng nhau, bàn phím trong các bảng nổi, tự cuộn khi thẻ hiện ra.

## Đợt C (ý 11, 12, 7), nhánh `rvt/ux3`

**Chưa chạy trên Revit thật.** Ảnh của ý 7 vẽ trên CI Windows.

| Ý | Đã làm | Chỗ chính |
| --- | --- | --- |
| 11 Giờ trên tin | Chữ giờ cạnh nhãn người nói; khác ngày hôm nay thì kèm ngày, sang ngày thì tính lại khi khung hiện lại, được rê chuột hay có tin mới. File lịch sử thêm khoá tuỳ chọn `time` (định dạng số 1 không đổi): file cũ đọc được, tin cũ để trống, giá trị hỏng coi như không có giờ; giới hạn cỡ file tính cả giờ. Giờ không vào lời gửi Claude, nút Chép, file xuất | `ViewModels/ChatViewModel.GioTin.cs`, `History/ChatHistoryRecord.cs` |
| 12 Tin dài gập lại | Tin của khách quá 12 dòng thấy được (kể cả dòng tự xuống) chỉ hiện 12 dòng, có "Xem thêm / Thu gọn". Chữ của tin, gửi, Chép, lưu câu, lịch sử vẫn đủ; tin nạp từ lịch sử cũng gập | `Controls/FoldingBody.cs`, `Ux3Layout.cs`, `Ux3Limits.cs` |
| 7 Ảnh chụp | Thêm cảnh 22 đến 40, cảnh chính có thêm bản 240 px (tên kèm `-240`); đồng hồ và giờ cố định; dữ liệu mẫu | `tests/AIchatREVIT.UiSnapshot/Ux3Scenes.cs` |

### Cảnh ảnh mới

22 thẻ Bắt đầu; 23 tin đang chờ và đồng hồ; 24 thẻ Đã tạo (+240); 25 nhãn đang chọn; 26 Trợ giúp; 27 danh sách cuộc trò chuyện;
28 Mẫu câu và hộp điền; 29 Việc đã làm; 30 Tiếp tục việc dở; 31 bảng thật và Chép mã (+240); 32 bảng bị cắt (+240); 33 "↓ Có tin
mới" (+240); 34 Bắt đầu nhanh và thanh nút (+240); 35 gợi ý một dòng "+N" (+240); 36 giờ trên tin (+240); 37 tin dài gập (+240);
38 tin dài đã mở (+240); 39 nhiều thẻ cùng lúc (+240); 40 bảng "Thêm ▾". Mỗi cảnh sáng / tối, 100 % / 150 % như cũ.

Từ 21 lên 50 cảnh (khoảng 200 ảnh). Hạn chung của chương trình chụp nới từ 6 lên 8 phút (số kỹ thuật). Bước CI in ảnh ra log
chỉ giữ cảnh 01, 03, 04, 05 khi quá 6 MB (quy tắc có sẵn trong `ci.yml`, không sửa): ảnh còn lại xem ở artifact.

### Cách hiểu đã dùng (chủ dự án đổi được)

- Mọi tin đều có giờ, kể cả tin "Hệ thống"; giờ của câu trả lời là lúc ô trả lời hiện ra (đầu lượt).
- Ngày viết `dd/MM/yyyy HH:mm` như danh sách cuộc trò chuyện.
- Chỉ tin của khách gập. Khoảng trống giữa các đoạn không tính là dòng.
- Trạng thái "đã mở" không lưu: mở lại cuộc trò chuyện thì gập.
- Bấm "Xem thêm / Thu gọn" không kéo danh sách xuống cuối.

### Số khách gặp (đợt C)

| Số | Ở đâu | Trạng thái |
| --- | --- | --- |
| Gập khi quá 12 dòng | `Ux3Limits.cs` (`MessageCollapseLines`) | Đã chốt 22/12/2026 |

### Lời văn mới (đợt C), đã duyệt 22/12/2026

| Chỗ hiện | Câu cũ | Câu mới |
| --- | --- | --- |
| Cạnh nhãn người nói | (không có) | 14:32 |
| Cạnh nhãn người nói, tin ngày khác | (không có) | 21/12/2026 14:32 |
| Nút dưới tin dài của khách | (không có) | Xem thêm |
| Cùng nút khi đã mở | (không có) | Thu gọn |

### Phần chưa kiểm được

- Hình dạng giờ trên tin ở 240 px và cỡ chữ 150 %; nút "Xem thêm"; vùng cuộn chung của Skill vẽ và thẻ, lăn chuột trong đó.

### Chốt đợt C (chủ dự án, 22/12/2026)

- Duyệt lời văn "14:32", "21/12/2026 14:32", "Xem thêm", "Thu gọn".
- Duyệt: tin Hệ thống cũng có giờ; giờ của câu trả lời là lúc bắt đầu lượt; file xuất không có giờ; mở lại khung thì tin dài gập lại.
- Ảnh CI: để nguyên `ci.yml`.
- Hạn chờ chương trình chụp 8 phút: giữ (CI đo được khoảng 50 giây).

Ba việc sửa nhỏ làm theo chốt cùng ngày:

1. Câu báo cuộc trò chuyện quá dài (`AgentTexts.ConversationTooLong`) gọi nút là "Cuộc mới" (trước: "Cuộc trò chuyện mới"). Test
   `TinhHuongLoiTests.QuaDaiNguCanh_KhongPhaiHetHanMuc` đổi dòng kiểm từ `ChatTexts.NewConversation` sang
   `ChatTexts.NewConversationButtonText`. Các chỗ khác nhắc "cuộc trò chuyện mới" giữ nguyên.
2. `README.md`: nút Lịch sử ghi đúng chỗ mới (trong "Thêm ▾").
3. Test chập chờn `Ux2BTests.Queue_WhileRunning_HoldsOneMessage_AndSendsItWhenTheTurnEnds`: test đọc `CurrentTurn` sau khi đã thả lượt
   đầu nên có lúc lấy nhầm lượt của tin chờ (đang bị giữ) và quá hạn 10 giây. Đã tái hiện bằng độ trễ tạm; nay lấy lượt đầu trước khi
   thả. Điều được kiểm và hạn chờ giữ nguyên; mã tính năng không đổi.

## Sửa hai lỗi của lượt test độc lập (L1, L2), nhánh `rvt/ux3`

Mô tả lỗi: `docs/ban-giao/ux3-test.md` trên nhánh `rvt/ux3-test`. **Chưa chạy trên Revit thật; giao diện WPF chưa xem bằng mắt.**

Chủ dự án chốt 22/12/2026:

| Lỗi | Chốt | Cách sửa |
| --- | --- | --- |
| L1 khối "Bắt đầu nhanh" bị kéo về đầu khi khách đang cuộn xem | "Chỉ cuộn về đầu lúc vừa hiện" | Khung chat nhớ khối đang hiện hay ẩn (kể từ lúc gắn view model) và chỉ cuộn về đầu khi khối chuyển từ ẩn sang hiện. View model phát thông báo như cũ |
| L2 "↓ Có tin mới" ở trò chuyện trống đưa xuống cuối khối, không tới tin mới | "Ẩn nút khi khối đang hiện" | Nút chỉ hiện khi có tin chưa thấy **và** khối đang ẩn; khối ẩn đi thì theo quy tắc cũ. Tính lại nút cả khi khối đổi trạng thái |

Hai quy tắc ở `src/AIchatREVIT.Chat.Core/ViewModels/QuickStartFollow.cs`, `ChatPane.xaml.cs` gọi. Test:
`tests/AIchatREVIT.Tests/Chat/Ux3QuickStartTests.cs` (8 ca; phần nối vào khung chat kiểm bằng cách đọc mã). Đã thử tạm bỏ quy tắc
ở lõi (4 ca đỏ) và tạm trả `ChatPane.xaml.cs` về bản cũ (1 ca đỏ). Checklist: thêm vào bước 9 và 17 của `docs/checklist-ux3.md`.

Hệ quả của L1: bấm "Cuộc mới" khi khối đang hiện sẵn thì khối không chuyển từ ẩn sang hiện nên không cuộn về đầu.


## Sửa sau ảnh CI (L3, L4, L5), nhánh `rvt/ux3`

Chủ dự án chốt 22/12/2026. **Chưa chạy trên Revit thật; máy cloud Linux không chạy được WPF nên chưa xem bằng mắt.**

| Việc | Chốt | Cách sửa |
| --- | --- | --- |
| L3 tin dài lộ dòng 13 / không gập đúng | "đo dòng thật" | `Controls/FoldingBody.cs` đo một dòng bằng `FormattedText` với đúng phông, cỡ, đậm nhạt, chế độ Display / Ideal và DPI (trước: cỡ × `LineSpacing` = 15,96, còn Display ở 100 % vẽ 15). Khối có hai phông cao khác nhau (mã trong dòng) thì đặt mọi dòng cao bằng dòng cao nhất (chỉ tin của khách). Đổi cỡ chữ thì đo lại |
| L4 Trợ giúp có hai thanh cuộn | "Chỉ giữ thanh của vùng 40 %" | Bỏ khung cuộn và trần 300 của `HelpPanel`; mở Trợ giúp thì vùng thẻ cuộn tới đầu bảng. Nút Đóng cuộn theo nội dung. Khoá `HelpPanelMaxHeight` **còn giữ** vì danh sách cuộc trò chuyện vẫn dùng |
| L5 ô chọn nền trắng ở giao diện tối | "Làm luôn" | Kiểu `ComboBox`, `ComboBoxItem` trong `RevitStyles.xaml`, chỉ dùng màu có sẵn của `RevitTheme`. Ô chọn của add-in: chỉ có ô chọn tầng ở hộp điền mẫu câu (`PromptBar.xaml`, `LevelBox`, gõ được) |

Cùng ngày: bấm "Cuộc mới" khi khối "Bắt đầu nhanh" đang hiện sẵn thì "Giữ nguyên chỗ" (không thêm ngoại lệ cho quy tắc L1).

Ảnh chụp: tin "Hệ thống" dùng giờ cố định như tin khác (đặt đồng hồ trước khi gắn lịch sử); thêm cảnh 41 (danh sách xổ của ô chọn
tầng) và 42 (Trợ giúp trong khung thấp).

Test: `tests/AIchatREVIT.Tests/Chat/Ux3FixTests.cs` (9 ca; phần WPF kiểm bằng cách đọc mã). Tạm bỏ bản sửa thì 3 ca đỏ.

Chưa kiểm được: chỗ cắt 12 / 13 dòng thật ở 100 % và 150 %; hình dạng ô chọn, danh sách xổ, bàn phím; cuộn Trợ giúp và lăn chuột;
hai cảnh ảnh mới chưa vẽ lần nào.

## Sửa L6: "có tin mới" còn lại sau khi nội dung ngắn đi, nhánh `rvt/ux3`

Chủ dự án chốt "Sửa luôn" 22/12/2026 (trong `ux3-test.md` trên nhánh `rvt/ux3-test` lỗi này đang ghi là "L3").

Tái hiện: chưa gửi câu nào, khung rất thấp, khách cuộn trong khối "Bắt đầu nhanh", có tin hệ thống mới, gõ chữ làm khối ẩn đi,
vị trí bị kẹp về cuối: nút "↓ Có tin mới" hiện dù đang ở cuối. Sửa ở `ViewModels/ScrollFollower.cs`: nội dung ngắn lại mà sau
đó đang ở cuối thì bám cuối lại và xoá "có tin mới"; còn cách cuối thì giữ nguyên. Test: 2 ca trong `Ux3ScrollTests.cs` (tạm bỏ
bản sửa thì 1 ca đỏ; ca còn cách cuối là ca canh). Chưa chạy trên Revit thật.

## Chốt sau các sửa L3 đến L6, và L7, nhánh `rvt/ux3`

Chủ dự án chốt 22/12/2026:

- Mũi tên ô chọn là tam giác 8 × 4 (ghi thẳng trong `RevitStyles.xaml`): "Duyệt, xem ảnh sau".
- L7 "Esc đóng danh sách trước": ô chọn tầng đang xổ danh sách mà bấm Esc thì chỉ đóng danh sách, không dừng việc đang chạy,
  không trả lời thẻ xác nhận (như "Thêm ▾"); bấm Esc lần nữa thì theo quy tắc cũ. Chữ đã gõ trong ô giữ nguyên.

Cách sửa: `TryCloseMenus` trong `Views/ChatPane.xaml.cs` tìm ô chọn đang xổ theo cây hiển thị (thấy cả ô trong DataTemplate) và đóng
nó. Test: thêm 1 ca trong `Ux3FixTests.cs` (đọc mã; tạm bỏ bản sửa thì đỏ). Khoá `HelpPanelMaxHeight` giữ nguyên.

Chưa kiểm được: phím Esc thật trên Windows (chưa chạy trên Revit thật).

## L8: thanh cuộn của danh sách xổ, nhánh `rvt/ux3`

Chủ dự án chốt "Sửa luôn" 22/12/2026. Danh sách xổ của ô chọn luôn hiện thanh cuộn dọc vì `ScrollViewer` trong `PART_Popup`
(`RevitStyles.xaml`) không đặt `VerticalScrollBarVisibility`. Nay đặt `Auto`: chỉ hiện khi danh sách dài hơn khung. Test: kiểm thêm
trong `Ux3FixTests.ComboBox_HasAThemedStyle_WithItsNamedParts` (tạm bỏ bản sửa thì đỏ). Chưa chạy trên Revit thật.

## L9: đường kẻ ở đáy vùng thẻ khi cuộn, nhánh `rvt/ux3`

Chủ dự án chốt "Thêm đường kẻ mảnh" 22/12/2026. Vùng thẻ phía trên (`TopCards`) vượt trần 40 % và phải cuộn thì chữ bị cắt dính
vào tin nhắn bên dưới. Nay có một đường kẻ mảnh (`CR.Border`, `CR.BottomBorderThickness`) ở đáy vùng, chỉ khi cuộn được. Đường
kẻ vẽ đè, không chiếm chỗ: không nhấp nháy giữa cuộn / không cuộn, tổng chiều cao vẫn không quá 40 %. Test: 1 ca trong
`Ux3FixTests.cs` (đọc XAML; tạm bỏ bản sửa thì đỏ). Chưa xem bằng mắt, chưa chạy trên Revit thật.

## Lịch sử trò chuyện: ngoài kế hoạch UX 3

Chủ dự án duyệt phương án và chốt ngày 22/12/2026. Đây là sửa lỗi mất dữ liệu của khách, không thuộc 16 ý của kế hoạch UX 3.

### Lỗi và bằng chứng

`ChatHistoryStore.Load` đọc một lần; file đang bận và file hỏng đều ra "không đọc được". Khung chat mở cuộc trống, và `Save` gặp
cuộc trống thì **xoá file**. Test tạm trên mã gốc (`d01440f`):

- file bị chương trình khác giữ lúc mở, hoặc JSON cụt: không cần chat, chỉ đóng Revit hay đổi file là file lịch sử bị xoá; chat
  thì bị ghi đè;
- tắt "Lưu lịch sử", mở lại Revit, bật lại: lịch sử cũ bị xoá;
- Save As đè lên file dự án từng có lịch sử: lịch sử ở chỗ đó bị xoá hoặc ghi đè.

Các test mới dùng được với API cũ chạy trên mã gốc: 11/12 đỏ (ca còn lại là chống trùng, mã gốc không gộp nên không trùng).
Trong đó có test tái hiện Save As: nó chạy trên mã cũ **sau khi** bản sửa đã viết (bản lấy riêng của `d01440f`), không phải
trước như yêu cầu.

Test cũ `LvGopChatTests.ClearHistory_WithoutAPromptSurface_DeletesNothing` đỏ một lần trên CI Windows: test `Flush` khi lượt trả
lời còn chạy trên luồng nền (lặp 500 lần thì cả 500 lần lượt chưa xong). Nguyên nhân thật trên Windows **chưa chứng minh**.

### Chốt

- Đọc thử 5 lần, cách 50 ms; vẫn không được thì không ghi, không xoá file đó; đọc lại khi đổi file, sau mỗi lượt, trước khi lưu,
  lúc đóng; đọc được thì gộp (chưa chat: hiện như thường; đã chat: giữ cuộc đang chat, cuộc cũ vào danh sách).
- File hỏng thật: đổi tên thành `history\<mã>.json.hong`, 1 bản mỗi dự án, tự xoá sau 30 ngày; đổi tên không được thì coi như bận.
- Bốn số ở `HistoryLimits.cs`: `ReadAttempts`, `ReadRetryDelayMilliseconds`, `DamagedKeepDays`, `DamagedCopiesPerProject`.
- Lời văn ở `ChatTexts.LichSu.cs`. Sửa cùng: tắt rồi bật lại, Save As đè.

### Cách sửa

- *(Đã thay, xem mục "Sửa sau lượt test độc lập")* `ChatHistoryController.Save` là chỗ duy nhất ghi; nó gọi `EnsureRead`, chỉ cho ghi khi
  cuộc trò chuyện đã gồm nội dung file của danh tính hiện tại (`Conversation.ReadCode`). Ngoại lệ: hai nút xoá, file quá hạn.
- `ChatHistoryStore`: trạng thái mới `Busy`, `Linked`; `Unreadable` nay nghĩa là hỏng thật (đã giữ bản `.hong`). `DeleteProject`
  (nút "Xoá lịch sử của file này") và `DeleteAll` xoá cả `.hong`, `.tmp`. `Prune` không bỏ vì quá số lượng file mà phiên này đọc hụt.
- Lưu hụt hoặc chưa đọc được lúc đóng file dự án: cuộc trò chuyện giữ trong bộ nhớ (`_unsaved`), lưu lại ở lần đổi file, sau lượt,
  lúc đóng Revit; mở lại đúng file thì hiện lại cuộc đó. Đóng Revit mà file vẫn bận thì phần chat mới mất.
- Đọc hụt rồi thì không đọc lại cho tới khi hàng đợi của luồng giao diện chạy xong (không khựng 0,2 giây hai lần liền).
- Gộp: cuộc đã cất trong phiên đứng trên, rồi cuộc đang mở cũ, rồi các cuộc cũ; quá 20 cuộc thì bỏ cuộc cũ nhất; cuộc đã có đủ
  trong bộ nhớ thì không thêm lần nữa. Đã chat thì không nối phiên cũ.
- Save As (và lưu lần đầu, lưu thành file trung tâm) sang chỗ có lịch sử: gộp vào danh sách, kể cả khi mã tạo file khác; không
  thêm câu báo nào ngoài câu "mở được lịch sử cũ" (chốt 3 bên dưới).

### Test

Mới: `tests/AIchatREVIT.Tests/Chat/History/HistoryLossTests.cs`. Cấy lỗi (bỏ chỗ chặn, không giữ bản hỏng, không thử lại, nút
xoá không xoá bản giữ, `Prune` không chừa, không giữ cuộc chưa lưu, không khử trùng, không dùng lại cuộc chưa lưu): lần nào cũng đỏ.

Test cũ đổi điều mong đợi:

| Test | Cũ | Mới |
|---|---|---|
| `ChatHistoryControllerTests.CorruptHistory_IsSkipped_WithOneLine` | câu `HistoryUnreadable` | câu `HistoryDamaged`, thêm kiểm bản `.hong` |
| `ChatHistoryStoreTests.HistoryFolderBehindALink_IsNeitherReadNorWritten` | `Unreadable` | `Linked` |
| `HistoryAttackTests.HistoryFileThatIsALinkToAFileElsewhere_…` | `Unreadable` | `Linked` |

`LvGopChatTests.ClearHistory_WithoutAPromptSurface_DeletesNothing`: thêm chờ lượt trả lời xong trước `Flush`, điều được kiểm giữ
nguyên. `TextBatcherTests.TimerFlushes_WithoutMoreInput`: hạn chờ 5 → 30 giây (CI Windows chậm).

### Ba chốt bổ sung 22/12/2026

1. File đang bận: đầu danh sách cuộc trò chuyện hiện "Mình chưa mở được lịch sử của file này nên chưa lưu được. Mình sẽ thử lại."
   (câu cũ vẫn dùng khi đang tắt hoặc file chưa lưu); đọc lại được là mất ngay. Menu Lịch sử và dòng dưới công tắc ở Cài đặt lúc
   này để trống, không nói là đang lưu; không thêm chữ mới. Thư mục lịch sử là lối tắt: menu cũng để trống.
2. Không ghi nhớ được công tắc "Lưu lịch sử": "Mình chưa ghi nhớ được lựa chọn này. Bạn thử lại sau nhé."
3. Khi thật sự thêm được cuộc cũ vào danh sách (đọc lại được, tắt rồi bật lại, Save As đè): "Mình mở được lịch sử cũ rồi. Bạn
   xem trong danh sách các cuộc trò chuyện nhé.", một lần; không thêm gì thì không hiện.

Test cũ đổi theo chốt 2: `HistoryAttackTests.TurningTheSwitch_WhenTheSettingsFolderIsBlocked_StillSwitchesForThisSession_AndSaysItOnce`
(`HistorySaveFailed` → `HistorySettingSaveFailed`).

### Sửa sau lượt test độc lập (22/12/2026)

Lượt test độc lập trên `49f5326` không đạt: còn đường làm mất dữ liệu (`ux3-test.md`, mục lịch sử). Chủ dự án chốt cách sửa.

#### Bất biến

- **B1.** Không lần ghi / xoá / đổi tên nào chạm file lịch sử khi phiên này chưa đọc được ĐÚNG nội dung hiện có của file.
- **B2.** Không cuộc trò chuyện nào bị bỏ, ngoài thao tác xoá của khách, hạn giữ 30 ngày, và các giới hạn sẵn có (20 cuộc, 200
  tin, cỡ file) khi khách thật sự thêm nội dung mới.

Ngoại lệ của B1 đã chốt: hai nút xoá của khách, hạn giữ 30 ngày.

#### Cách làm

- Khung chat ghi qua một hàm: `ChatHistoryController.Save` → `ChatHistoryStore.Commit`. `Commit` giữ khoá theo file, đọc lại
  file, so dấu vân tay (độ dài và FNV-1a) với bản đã đọc / ghi lần cuối; khác thì không ghi, khung chat đọc lại, gộp rồi mới ghi.
- Gộp chỉ thêm: không bỏ cuộc nào lúc gộp; bản cũ hơn của một cuộc đã có thì không thêm lần nữa. Số cuộc và cỡ file chỉ cắt khi
  khách đã gửi tin trong phiên (`Conversation.Added`).
- Hai cửa sổ Revit cùng file nay tự gộp, không báo gì thêm (thay chốt cũ "bên lưu sau thắng").
- 1a: đóng Revit lưu mọi dự án đang mở và mọi cuộc kẹt. 1b: cuộc đã đóng gộp vào file đã đổi thì vào danh sách, cuộc trên đĩa
  giữ nguyên; trừ khi nó chính là dự án vừa Save As lên chỗ đó. 1c: đã từng đổi danh tính thì mọi file đến sau đều gộp.
- 2: file hỏng một phần được chép sang `.hong` trước; file rỗng không đè `.hong` đang có.
- 3: `format` cao hơn: không ghi, không xoá, không đổi tên; `Prune` theo số lượng chỉ bỏ file đọc được và hiểu được.
- 5: thay file hụt mà mất file đích thì đưa bản tạm vào; không được thì giữ bản tạm, lần đọc sau lấy lại; `Prune` không xoá bản
  tạm đủ nội dung khi nó là bản duy nhất (tới hạn 30 ngày).

#### Mọi chỗ ghi / xoá / đổi tên file lịch sử, `.hong`, `.tmp`

Đường dẫn: `src/AIchatREVIT.Chat.Core/History/`; "Store" là `ChatHistoryStore.cs`, "Controller" là `ChatHistoryController.cs`.
Test canh chung: `HistoryLossTests.EveryPlaceThatWritesDeletesOrRenames_IsOnTheReviewedList` (thêm hay đổi dòng là đỏ). Cột test
là bài đỏ khi cấy lỗi vào dòng đó.

| Chỗ (file:dòng) | Đường gọi | Vì sao giữ B1, B2 | Test |
|---|---|---|---|
| Controller:793 `Commit` | mọi lần lưu | so dấu vân tay trong khoá; khác thì gộp | `AChatThatCouldNotBeWritten_…`, `TwoRevitSessions_WritingTheSameFile_…` |
| Store:854, 858, 862, 108 ghi tạm rồi thay | `Commit` → `Write` | chỉ sau khi so; luôn còn một bản đủ | `WhenReplaceLosesTheTarget_…` |
| Store:867 đưa bản tạm vào khi thay hụt | `WriteAtomic` | chỉ khi file đích vừa mất | `WhenReplaceLosesTheTarget_…` |
| Store:874 xoá tạm sau khi ghi | `WriteAtomic` | chỉ khi file đích còn, hoặc bản tạm dở | `WhenReplaceLosesTheTarget_…(true)` |
| Store:314 lấy lại từ tạm | `Load` khi không có file đích | chỉ bản đọc được trọn | `TheOnlyFullCopy_…`, `WhenReplaceLosesTheTarget_…` |
| Store:442, 446 đổi tên file hỏng | `Load` | đã đọc trong khoá; nội dung còn nguyên ở `.hong` | `ADamagedFile_IsKeptAsOneCopy_…` |
| Store:456, 479 đặt giờ `.hong` | như trên | chỉ đổi giờ file giữ | `TheKeptCopy_CountsItsDays_…` |
| Store:478 chép file hỏng một phần | `Load` | chép trước khi có lần ghi nào | `APartlyDamagedFile_IsCopiedAside_…` |
| Store:503 xoá tạm, :508 xoá file | `Commit` (cuộc trống), `Load` (quá hạn) | đã so dấu vân tay, hoặc quá hạn | `DeletingAnEmptyHistory_…`, `WhileTheFileIsBusy_…` |
| Store:525 `DeleteProject` (Controller:1056) | nút "Xoá lịch sử của file này" | khách xoá | `BothDeleteButtons_…` |
| Store:545 `DeleteAll` (Controller:1092) | nút "Xoá toàn bộ" | khách xoá | `ClearAll_DeletesEveryFile_…` |
| Store:581 dọn theo tuổi | `Prune` | hạn 30 ngày; tạm quá 1 ngày chỉ khi còn file đích hoặc dở | `Prune_RemovesLeftoverTemporaryFiles…`, `TheOnlyFullCopy_…` |
| Store:600, 608 bỏ theo trần 100 dự án | `Prune` | chỉ file đọc được, hiểu được, phiên này không đọc hụt; kèm `.hong` của nó | `TheProjectCount_NeverDropsAFileItCannotUnderstand`, `Pruning_DoesNotDrop…`, `TheProjectCount_AlsoDropsTheKeptCopy…` |
| Store:916, 920 `TryDelete` | hàm dùng chung của các dòng trên | | |
| Store `KeepReplaced` chép sang `.hong`, đặt giờ (lỗi F5) | `Commit`, trước khi thay hay xoá file mang mã tạo file khác | chép trong khoá, trước khi ghi; chép hụt thì không thay, không xoá | `LichSuF5Tests.ReopenedWithAnotherCreationCode_…`, `WhileTheCopyCannotBeMade_…` |
| Controller:808, 1135 gọi `Prune` | tạo file mới, lúc gắn khung chat | như `Prune` | `TheProjectCount_IsAppliedWhen…` |
| Store `ApplyCopy` xoá hay ghi lại `.hong`, `.tmp` (23/12) | nút xoá một cuộc | chỉ gỡ đúng cuộc khách xoá; đọc hết các bản rồi mới sửa; bản không đọc trọn thì xoá | `LichSuF5Tests.DeleteOne_…` |
| Store `DeleteDamagedNotices`, `ChangeDamagedNotices` (23/12) | hai nút xoá lớn; câu báo hỏng đã hiện; `Prune` | chỉ đụng `settings\chat-history-notices.json`, không phải file lịch sử | `LichSuF5Tests.TheDeleteButtons_ForgetTheNotice` |

Ngoài bảng: `ChatHistorySettings.cs` ghi `settings\chat-history.json` (công tắc), `ChatHistoryController.Conversations.cs` ghi file
xuất do khách chọn; không phải file lịch sử. `ChatHistoryStore.Save` chỉ test dùng.

#### Quyết định tự chọn

- Menu Lịch sử để trống khi vừa ghi hụt.
- Cuộc trên 200 tin Save As đi rồi về: không nhân đôi, không báo gộp.
- Mỗi dịp chỉ thử lại một file bận; lúc đóng Revit thử hết.
- Thư mục lối tắt, và file của bản mới hơn: đầu danh sách dùng đúng câu của tình huống đó (không nói "sẽ thử lại").
- Sau khi gộp quá 20 cuộc mà khách chưa thêm gì, danh sách và file giữ hơn 20 cuộc; khách gửi tin thì cắt về 20.
- Khoá giữa hai cửa sổ là `Mutex` đặt tên theo thư mục và mã file; không lấy được thì coi là bận.

#### Test cũ đổi nghĩa

- `ChatHistoryStoreTests.BrokenFile_IsUnreadable_NotAnException`: bỏ dòng dữ liệu `format:2` (nay là `Newer`, canh ở
  `AFileFromANewerAddin_…` và `TheProjectCount_…`).
- `Ux2GopTests.DoubleClickSend_…`: lấy lượt trước `Release(0)`; điều được kiểm giữ nguyên.
- `HistoryLossTests.OnlyOnePlaceWritesHistory_…` (thêm ở lượt trước) thay bằng bài danh sách chỗ ghi.

### Giới hạn đã biết

- File bận tới lúc đóng Revit thì tin mới của phiên đó mất; lịch sử cũ còn nguyên.
- Chép file khác đè cùng đường dẫn (không phải Save As) thì bỏ lịch sử cũ.
- Gộp chỉ thêm, nên cuộc đã xoá có thể quay lại: xoá khi đang ở tên khác rồi Save As về tên cũ, hoặc cửa sổ Revit kia còn giữ.
  Tên tự đổi ở một cửa sổ có thể không giữ khi gộp.
- Hai cuộc có đúng cùng các câu, hoặc cuộc này là phần đầu của cuộc kia, thì chỉ giữ cuộc dài hơn.
- Gộp ra hơn 16 MB thì cắt ngay như khi ghi thường.
- File của bản mới hơn mà bản này không phân tích nổi (quá 16 MB, JSON khác kiểu) bị coi là hỏng: đổi tên `.hong`, xoá sau 30
  ngày. Bản add-in cũ đã phát (26.12.x) không biết các quy tắc này.

### Chưa kiểm được

Chưa chạy trên Windows / Revit thật; test net48, net8 mới biên dịch. Khoá file trên Linux không chặn xoá hay đổi tên, nên "xoá
không hết", "lưu lúc file bận", lỗi 1176 / 1177 của `File.Replace` (giả bằng test) và khoá giữa hai tiến trình Revit chưa kiểm
được thật.

### Sửa H1, H2 (lượt test độc lập thứ hai, chốt 22/12/2026)

Chủ dự án chốt: sửa H1, H2 ngay; H3, H4 và các điểm nhẹ không sửa trong UX 3.

- **Lỗi:** thẻ xoá còn mở mà khách đổi sang dự án khác rồi bấm Xoá thì xoá nhầm: H1 cả lịch sử của dự án đang đứng
  (`ClearProject` đọc `_active` sau khi hỏi), H2 một cuộc theo vị trí cũ (`DeleteConversation`).
- **Sửa:** nhớ cuộc trò chuyện và mã lịch sử trước khi hỏi; đồng ý xong mà khung chat không còn đúng cái đó
  (`StillAskedAbout`) thì không xoá gì và hiện "Bạn đã chuyển sang file khác nên mình chưa xoá gì." Cuộc cần xoá được tìm lại
  theo mã. Đổi sang B rồi quay về A thì xoá bình thường. Đóng rồi mở lại A lúc thẻ mở cũng không xoá (cuộc trong khung chat đã
  là cuộc khác), bấm xoá lại là được. Không đụng phần gộp / ghi file.
- **Test:** `HistoryCardTests` (thẻ thật `CardPrompts`, `ApprovalCardViewModel`); 8 ca đỏ trước khi sửa. Cấy lỗi: bỏ từng phép
  kiểm, dùng vị trí cũ, bỏ câu báo đều đỏ. Gán lại `_active` sau phép kiểm thì xanh vì lúc đó hai cái là một.

#### Các thẻ hỏi lại trong khung chat

| Thẻ | Giữ gì lúc mở | Đổi dự án lúc thẻ mở thì sao |
|---|---|---|
| Xoá lịch sử của file này | cuộc, mã lịch sử | đã sửa (H1) |
| Xoá một cuộc trò chuyện | cuộc, mã, mã cuộc cần xoá | đã sửa (H2) |
| Xoá toàn bộ lịch sử | không | xoá mọi dự án như đã hỏi; không sai đích |
| Cuộc trò chuyện mới lúc đang trả lời | không | lượt xong lúc thẻ mở và khung chat chuyển file thì bấm đồng ý sẽ mở cuộc mới ở file kia; cuộc đang mở ở đó được cất, nhưng file kia đã đủ 20 cuộc và đã chat trong phiên thì cuộc cũ nhất bị bỏ theo trần (gần như không gặp; để việc riêng) |
| Đăng xuất | không | không liên quan dự án |
| Skill: xoá, khôi phục bản trước | mã skill | skill không theo dự án |
| Skill: ghi đè khi xuất | đường dẫn đã chọn | không liên quan dự án |
| Cổng an toàn (ghi, xoá, xuất, kế hoạch), xem ảnh view | tài liệu của lượt lệnh (`McpHost` lấy lúc bắt đầu) | lệnh vẫn chạy trên tài liệu đã hỏi (đọc mã, chưa thử trên Revit) |
| Hoàn tác (Đồng ý / Hủy hoàn tác) | mã tài liệu | kiểm tài liệu đang xem trước mỗi bước (đọc mã) |

### Giới hạn đã biết, để việc riêng

Số dòng theo `src/AIchatREVIT.Chat.Core/History/` lúc ghi. Mã tái hiện H3, H4:
[`ux3-lich-su-viec-rieng.md`](ux3-lich-su-viec-rieng.md).

| Điểm | Tái hiện | Chỗ | Phương án |
|---|---|---|---|
| **H3** (mất dữ liệu, hiếm): đã chat trong phiên rồi Save As đè lên dự án đủ 20 cuộc thì cắt ngay về 20 (1 + 20 mất 1; 20 + 20 mất cả 20 cuộc của dự án đích) | test H3 | `ChatHistoryController.cs:947` (`Added` bật từ lượt trước, giữ suốt), `:794`; `ChatHistoryStore.cs:636` | tắt `Added` khi vừa gộp, bật lại ở lượt sau |
| **H4** (mất dữ liệu, gần như không gặp): lịch sử ở đường dẫn mang mã tạo file khác, đúng lúc file bận: tin mới được giữ rồi ghi vào file còn mang mã cũ; mở lại bị coi là file khác và bỏ cả tin mới | test H4 | `ChatHistoryController.cs:625` (`Fold` giữ `CreationGuid` cũ), `:347` thử lại trước `:353` `Revive` | khi gộp cuộc của file đang thật ở đường dẫn thì ghi mã của file đó; dùng lại cuộc kẹt trước khi thử ghi nó |
| "Xoá toàn bộ" báo đã xoá khi thư mục lịch sử là lối tắt (không xoá gì) | đặt `history\` là junction, bấm "Xoá toàn bộ" | `ChatHistoryStore.cs:539` (`OwnFiles` trả rỗng) | báo chưa xoá được khi thư mục là lối tắt |
| `.hong` còn giữ nội dung cuộc đã xoá tới 30 ngày | làm hỏng một cuộc đã cất, mở file, xoá một cuộc, xem `.json.hong` | `ChatHistoryStore.cs:467`, `:429` | xoá `.hong` khi khách xoá một cuộc, hoặc ghi rõ ở hộp hỏi |
| Ghi file gần 8 MB mất khoảng 0,2 giây trên luồng giao diện (đo trên Linux: 7,8 MB, 206 ms) | lịch sử 20 cuộc đầy, gửi một tin | `ChatHistoryStore.cs:331`, `:410` | ghi nền, hoặc không tuần tự hoá lại cả file để đo cỡ |
| Gộp hơn 16 MB bị cắt về 8 MB dù khách chưa thêm gì | gộp hai lịch sử gần 8 MB | `ChatHistoryStore.cs:639` | nâng trần đọc, hoặc hỏi trước khi cắt |
| Cuộc này là phần đầu của cuộc kia: không mất chữ, có thể mất tên tự đặt, giờ, mã phiên của cuộc ngắn | đổi tên cuộc ngắn rồi gộp | `ChatHistoryController.cs:640` (`Covers`) | giữ tên tự đặt khi thay |
| Cuộc đang mở trên 200 tin (kể cả do tin hệ thống) thì áp luôn trần 20 cuộc và 8 MB dù khách chưa thêm gì (đọc mã) | cuộc 201 tin, gộp quá 20 | `ChatHistoryStore.cs:639` | chỉ cắt số tin, giữ số cuộc |

