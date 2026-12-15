# Bàn giao: đợt UX 2, đợt A (U3, U6, U13, U14, U15)

Nhánh `rvt/ux2-a`, tách từ `rvt/ci-cai-thien-test` (`1129b8a`), đã gộp `rvt/quy-tac-lam-viec`. Soạn 15/12/2026. **Chưa chạy trên Revit thật, chưa thử Claude Code thật.**

## Đã làm

- **U3 Cho tôi xem.** Khảo sát: thẻ xác nhận có sẵn id phần tử (`WriteIntent.ElementIds`, phần tử có sẵn lệnh sửa / xoá); lúc chờ thẻ luồng chính Revit bơm tin nhắn
  (`DispatcherFrameWaiter`) và vẫn trong ngữ cảnh ExternalEvent, nên chọn / phóng tới được ngay trên luồng đó. Làm: `ApprovalRequest.ShowElementIds`,
  `IElementViewer` (`Tools.Core/ElementViewer.cs`), nút + dòng kết quả trên `ApprovalCard.xaml`, `ApprovalCardViewModel.ShowElementsCommand`,
  phần Revit `Addin/RevitElementViewer.cs` (`Selection.SetElementIds` + `ShowElements`, không Transaction). Nút không trả lời thẻ, không thêm lựa chọn
  nào, không tham số hay lệnh MCP. Tối đa `ToolLimits.ShowElementsMax` = 500.
- **U6 Trợ giúp.** Nút `?`, `Views/HelpPanel.xaml`, `HelpViewModel`, chữ ở `ChatTexts.TroGiup.cs`; gõ `/giup` hay `?` rồi Gửi mở bảng, không gửi gì cho Claude.
- **U13 Phím tắt.** `ChatShortcuts` (luật thuần, test được): Esc Dừng (không khi có thẻ hay gợi ý skill), mũi tên lên ở ô trống gọi lại câu trước, Ctrl+Shift+N
  cuộc trò chuyện mới (đang chạy thì hỏi bằng thẻ), Ctrl+0 về cỡ chữ 100%.
- **U14 Cỡ chữ.** 5 mức 85/100/115/130/150 (`ChatFontScale`), nhân các cỡ chữ ở `RevitTheme.Resources(kind, percent)`, `ThemeState.SetFontScale`, lưu `fontScale` trong
  `chat-preferences.json` (chỉ ghi khi khác 100), nút A− / A+ trong Cài đặt, Ctrl + lăn chuột.
- **U15 Đã dùng skill.** Dòng "Đã dùng skill: Tên (Nhãn)" dưới câu trả lời, bấm mở skill để xem (`SkillsPanelViewModel.DescribeSkill / ShowSkill`).

## Chạy test

`dotnet test tests/AIchatREVIT.Tests -c Release -p:EnableWindowsTargeting=true` (net10.0): 4106/4106 đạt; `-p:AllTestFrameworks=true` biên dịch 0 lỗi. Test mới ở
`tests/AIchatREVIT.Tests/Chat/Ux2ATests.cs`; sửa thêm một test cũ của skill (`SkillsPanelViewModelTests`). Build add-in Revit 2027 đạt. Không chờ CI.

## Việc tự chọn khi làm (báo để chủ dự án xem lại)

1. Dòng cũ "Đang dùng skill vẽ …" vẫn giữ (test cũ cần), dòng "Đã dùng skill" thêm bên dưới nên hai chỗ cùng nói một thông tin.
2. Cỡ chữ áp cho mọi cửa sổ dùng chung `ThemeState` (kể cả cửa sổ soạn skill), không chỉ khung chat.
3. Ctrl+Shift+N bằng chuột (nút) vẫn không hỏi, chỉ phím tắt mới hỏi khi đang chạy.
4. Phím tắt đăng ký riêng (`OnShortcutPreviewKeyDown`) để không đổi hàm xử lý thẻ xác nhận mà test tĩnh `LvGopTestTests` đang khoá.
5. Esc trong cửa sổ Cài đặt (Popup) có thể Dừng việc đang chạy: chưa kiểm, ghi trong checklist C.8.

## Lời văn mới chờ chủ dự án duyệt

| Chỗ | File | Nội dung |
| --- | --- | --- |
| Nút / dòng kết quả "Cho tôi xem" | `ChatTexts.XacNhan.cs` | `ShowElementsButton`, `ShowElementsToolTip`, `ShowElementsResult` |
| Trợ giúp (toàn bộ) | `ChatTexts.TroGiup.cs` | ví dụ, "Claude làm được", "không làm hoặc hỏi lại", phím tắt, "Cần hỗ trợ" |
| Hỏi Ctrl+Shift+N khi đang chạy | `ChatTexts.TroGiup.cs` | `NewConversationRunning*` |
| Đã dùng skill | `ChatTexts.TroGiup.cs` | `UsedSkillsLabel`, `UsedSkillToolTip` |
| Cỡ chữ | `ChatTexts.CaiDat.cs` | `SettingsFontScale*`, `SettingsFont*` |

Lời màn hình lần chạy đầu không đổi (không tăng `PrivacyVersion`).

## Chưa kiểm được

Chưa chạy trên Revit thật (chọn / phóng tới; `ShowElements` có đổi view không; Esc trong Popup), chưa thử trên Windows với DPI khác. Checklist: `docs/checklist-ux2.md` (phần A–E), `build.ps1` chép thành `HUONG-DAN-THU-UX2.md`.

## Tiến độ

Đợt A xong, đã đẩy `rvt/ux2-a`. Không ý nào phải dừng.

## Ghi chú đã đổi ở đợt B (15/12/2026, chủ dự án chốt)

- Việc tự chọn số 1 ở trên (giữ dòng cũ "Đang dùng skill vẽ …"): **đã đổi**, chỉ còn dòng "Đã dùng skill: Tên (Nhãn)".
- Việc tự chọn số 3 (nút Cuộc trò chuyện mới bấm chuột không hỏi): **đã đổi**, nút chuột và Ctrl+Shift+N đều hỏi lại khi đang chạy dở.
- Việc tự chọn số 5 (Esc trong Cài đặt): **đã đổi**, Esc khi Cài đặt hoặc Trợ giúp mở chỉ đóng bảng, không Dừng.
- Số 2 (cỡ chữ áp mọi cửa sổ) và số 4 (handler phím tắt riêng): chủ dự án giữ nguyên.
