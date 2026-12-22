# Bàn giao: feedback cụm 1, F1 + F3 (nhánh `rvt/fb-cua-so`, 22/12/2026)

Xuất phát: `rvt/ux3-test` @ `d7c5a45` gộp `rvt/on-dinh-3-test` @ `ff8e986`. Không có phần vá `@đường-dẫn` (việc riêng ở
`rvt/fb-chan-file-mention`, gộp sau). **Chưa chạy trên Revit thật, chưa thử với Claude Code thật.**

## Đã làm

- **F1.** Thẻ xác nhận / kế hoạch, hỏi xem ảnh, hỏi xoá, thông báo và thẻ "Sẽ làm" hiện ở `Views/CardWindow`:
  không chặn (`Show`), thuộc cửa sổ chính của Revit, mở giữa màn Revit, kéo đi được và nhớ chỗ trong phiên Revit, theo sáng / tối.
  Khung chat còn dòng nhắc kèm "Mở cửa sổ" (`Views/WaitingBar`). Thẻ nhắc "đang bật Xem trước", thanh Hoàn tác, thẻ "Đồng ý /
  Hủy hoàn tác" (`ApprovalRequest.InChatPane`), "Đã tạo", tin đang chờ vẫn ở khung chat.
- **Luật không đổi:** chỉ nút trên thẻ đồng ý được; X / Alt+F4 / Esc = "Không" (thẻ "Sẽ làm": "Thôi"); hết giờ, Dừng = "Không";
  mỗi lúc một thẻ; Enter chỉ bấm được nút từ chối; không hiện được cửa sổ thì mọi thẻ đang chờ là "Không". `ApprovalBroker`,
  cổng an toàn và test của chúng không sửa. Khung chat vẫn phải mở được thì thẻ của cổng mới hiện (như trước).
- **F3.** `ask_user` và `record_choice` (`Tools.Core/UserDialogTools`), câu hỏi đi qua `QuestionBroker` riêng: câu trả lời chỉ là
  chữ cho trợ lý, không chạm cổng an toàn. Báo cáo điều tự chọn hiện khi lượt kết thúc (xong, Dừng, lỗi), xem lại bằng nút trong
  khung chat tới khi có báo cáo mới hoặc đổi cuộc trò chuyện. Lời dặn thêm ở `RevitRules.Text` (áp dụng từ cuộc trò chuyện mới).
- **Báo:** thẻ hay câu hỏi mới hiện thì phát `SystemSounds.Exclamation` (tắt được: Cài đặt > "Tiếng báo khi chờ trả lời") và nháy
  nút Revit trên taskbar bằng `FlashWindowEx` (P/Invoke mới duy nhất, `Chat/AttentionSignal.cs`). Chỉ nháy, không lấy tiêu điểm.
  Cửa sổ thẻ cũng không tự lấy bàn phím (`ShowActivated=False`); chỉ ra trước khi khách bấm "Mở cửa sổ" hay thử gửi tin.
  Thông báo một nút "Đóng" và thẻ "Sẽ làm" không kêu.

## Thời gian chờ

- 210 giây là hằng số có sẵn `SafetyLimits.ApprovalAnswerTimeout` (`Tools.Core/ToolLimits.cs`); không thêm số mới.
- `ApprovalPause` (`CallWaitClock.Pause`, trần `ToolLimits.ApprovalPauseBudget` = 3 × 210 giây) chỉ áp cho lệnh đang chạy trên
  luồng chính của Revit: thời gian khách đọc thẻ không tính vào hạn chờ lệnh. `ask_user` **không** chạy trên luồng chính (chạy trên
  luồng nền của MCP server, không chặn Revit) nên không dùng đồng hồ đó.
- Claude Code chờ một lệnh tối đa `ToolLimits.ClaudeToolTimeout` (ghi vào file cấu hình MCP; hiện 20 phút). 210 giây ngắn hơn
  nhiều, có test giữ. Claude Code ngắt kết nối (Dừng) thì câu hỏi bị gỡ.

## Quyết định tự chọn (đổi được)

- Câu hỏi có thêm nút "Đóng" (đóng không trả lời); bấm "Đóng", hết giờ hay Dừng đều trả cùng một lời: đừng đoán, ghi câu hỏi
  trong khung chat rồi dừng.
- Nút của thẻ dùng `TextBlock` để dấu `_` trong chữ (tên family) không thành phím tắt.
- Công tắc tiếng là nút bật / tắt cùng kiểu các công tắc khác (bảng Cài đặt cấm `CheckBox` theo test có sẵn).
- Thẻ "Sẽ làm" vừa hiện thì khoá nút 0,5 giây (dùng lại `ApprovalIgnoreClicksFor`).
- Hai lệnh mới không nằm trong danh sách nạp sẵn và lời dặn của chế độ thử "nạp lệnh theo nhu cầu"; lời dặn chung đã nêu tên đầy
  đủ nên trợ lý vẫn tìm được.

## Chữ và số chờ duyệt

Chữ đã duyệt nằm ở `Chat.Core/ChatTexts.CuaSo.cs`. **Chữ mới chờ duyệt:** tên bước "Hỏi bạn", "Ghi điều đã tự chọn"
(`Tools.Core/ToolNames.cs`; hiện ở dòng bước khi trợ lý gọi lệnh).

| Số | Giá trị | Ở đâu |
| --- | --- | --- |
| Bề rộng / cao tối đa hai cửa sổ | 420 / 560 | `RevitTheme.cs` (`CardWindowWidth`, `CardWindowMaxHeight`) |
| Câu hỏi dài tối đa | 500 ký tự | `ToolLimits.HoiDap.cs` |
| Số lựa chọn | 2 đến 4 | như trên |
| Chữ một lựa chọn | 60 ký tự | như trên |
| Một điều tự chọn | 300 ký tự | như trên |
| Số điều tự chọn mỗi lượt | 50 | như trên |

## Còn mở

- Vài câu có sẵn vẫn nói thẻ nằm "trong khung chat" / "ở thẻ phía trên" (`ApprovalFinishFirst`, `SafetyTexts` "Revit đang bận" /
  "chưa rõ kết quả"): chưa sửa vì việc này giữ nguyên chữ thẻ; chờ duyệt lời mới.
- Thẻ của lệnh ghi xếp sau một câu hỏi thì 210 giây của nó tính cả lúc chờ câu hỏi: xấu nhất là thành "Không".
- Không hiện được cửa sổ thì thẻ là "Không" mà khung chat không có câu giải thích riêng.
- Danh sách tự chọn do trợ lý khai; add-in không đảm bảo là đủ. "Tự chọn" dựa vào lời dặn, không có cờ trong add-in.
- Ảnh giao diện (cảnh 12, 18, 19, 21, 22 đến 24) chỉ vẽ được trên CI Windows.

## Cách kiểm

`dotnet test tests/AIchatREVIT.Tests` (bài mới ở `Chat/CardWindowTests.cs`); build bốn đời
`dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=<đời>`; thử tay theo `docs/checklist-fb-cua-so.md`.
