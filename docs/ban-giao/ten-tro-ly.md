# Tên trợ lý AIchatREVIT: phần A (đổi chữ khách thấy) và khảo sát B, C1-C4

Nhánh `rvt/ten-tro-ly` (tách từ `rvt/ux2-gop-test` @ 75888bb, đã gộp `rvt/quy-tac-lam-viec` @ 3512719). Ngày 15/12/2026.
Chưa chạy trên Revit thật. CI: chưa chạy (chỉ chạy local).

## 1. Phần A đã làm

Đổi chữ "Claude" (nghĩa trợ lý đang làm việc) thành "AIchatREVIT" ở 74 dòng trong 16 file (ChatTexts.*, SkillTexts, SafetyTexts,
IImageConsent, EditTools, SkillErrors, AgentTexts). Hai dòng sửa thêm cho khỏi lặp chủ ngữ: AgentTexts `NoticeMcpFailed`
("kết nối giữa Claude và Revit" thành "kết nối với Revit") và `ExportHeaderConversation` ("Cuộc trò chuyện với Claude (AIchatREVIT)" thành
"Cuộc trò chuyện với AIchatREVIT"). Nhãn người nói trong file xuất: `ExportRoleAssistant` = "AIchatREVIT".
Checklist `docs/checklist-*.md`: chỉ thay các câu hiện trên màn hình đúng nguyên văn các câu đã đổi (18 file); phần còn lại (khoảng 600 chỗ
"Claude" trong lời hướng dẫn người thử) chưa đổi, xem mục Vấn đề.
Không đổi: FirstRunTexts, installer/, tên trong mã, lời dặn tiếng Anh cho Claude, docs/ban-giao, UiSnapshot.

## 2. Test cũ đổi chuỗi mong đợi (chỉ kiểm nguyên văn câu đã đổi)

| Test | Cũ | Mới |
| --- | --- | --- |
| AdversarialToolTests.Delete_ElementAndItsDependent_DoesNotCountTwice | "Claude muốn xoá 2 phần tử khỏi mô hình." | "AIchatREVIT muốn xoá 2 phần tử khỏi mô hình." |
| LvGopTests.SingleView_StillAsksForOnePicture_WithTheOldWording | "Claude muốn xem ảnh chụp view “Level 1”." | "AIchatREVIT muốn xem …" |
| M0ExportTests.ExportQuestion_IsInVietnamese_… (2 chỗ) | "Claude muốn xuất mô hình ra IFC …", "Claude muốn xuất 25 sheet ra PDF …" | "AIchatREVIT muốn xuất …" |
| TurnTotalTests.DialogText_SaysTheWholeTurnIsCounted_… | "Claude muốn thay đổi thêm 8 phần tử …"; "…khi Claude trả lời xong) Claude đã thay đổi 45 phần tử" | "AIchatREVIT muốn …"; "…khi AIchatREVIT trả lời xong) AIchatREVIT đã thay đổi 45 phần tử" |
| TinhHuongLoiTests.RevitDangBan_… | "nhờ Claude thử lại" | "nhờ AIchatREVIT thử lại" |
| Gd4AttackTests (DoesNotContain) | "Claude sẽ đọc lại" | "AIchatREVIT sẽ đọc lại" (giữ ý: câu "đã dừng" không được nói là sẽ đọc lại) |

Test kiểm hành vi khác: không cái nào hỏng.

## 3. Bảng "Lời văn mới chờ chủ dự án duyệt" (nguyên văn, dòng nguồn)

| File:dòng | Câu cũ | Câu mới |
| --- | --- | --- |
| Chat.Core/ChatTexts.cs:41 | `public const string SkillsToolTip = "Mở danh sách skill vẽ: bật / tắt, thêm, tạo, sửa, xuất skill để Claude vẽ theo.";` | `public const string SkillsToolTip = "Mở danh sách skill vẽ: bật / tắt, thêm, tạo, sửa, xuất skill để AIchatREVIT vẽ theo.";` |
| Chat.Core/ChatTexts.TroGiup.cs:8 | `/// máy chủ và không bao giờ gửi tới Claude. Thêm hay đổi khả năng của add-in thì sửa các dòng "Claude làm được" ở đây cho khớp.` | `/// máy chủ và không bao giờ gửi tới AIchatREVIT. Thêm hay đổi khả năng của add-in thì sửa các dòng "AIchatREVIT làm được" ở đây cho khớp.` |
| Chat.Core/ChatTexts.TroGiup.cs:16 | `public const string HelpButtonToolTip = "Trợ giúp: Claude làm được gì, câu mẫu, phím tắt. Cũng mở được bằng cách gõ /giup hoặc ? rồi bấm Gửi.";` | `public const string HelpButtonToolTip = "Trợ giúp: AIchatREVIT làm được gì, câu mẫu, phím tắt. Cũng mở được bằng cách gõ /giup hoặc ? rồi bấm Gửi.";` |
| Chat.Core/ChatTexts.TroGiup.cs:50 | `public const string HelpCanDoTitle = "Claude làm được";` | `public const string HelpCanDoTitle = "AIchatREVIT làm được";` |
| Chat.Core/ChatTexts.TroGiup.cs:59 | `"Skill vẽ: dặn Claude vẽ theo bài hướng dẫn của bạn (nút Skill vẽ, hoặc gõ / rồi chọn skill).",` | `"Skill vẽ: dặn AIchatREVIT vẽ theo bài hướng dẫn của bạn (nút Skill vẽ, hoặc gõ / rồi chọn skill).",` |
| Chat.Core/ChatTexts.TroGiup.cs:64 | `public const string HelpCannotTitle = "Claude không làm hoặc sẽ hỏi lại";` | `public const string HelpCannotTitle = "AIchatREVIT không làm hoặc sẽ hỏi lại";` |
| Chat.Core/ChatTexts.TroGiup.cs:83 | `"Esc: Dừng việc Claude đang làm.",` | `"Esc: Dừng việc AIchatREVIT đang làm.",` |
| Chat.Core/ChatTexts.TroGiup.cs:106 | `public const string NewConversationRunningMessage = "Claude đang làm việc. Bắt đầu cuộc trò chuyện mới sẽ dừng việc đó. Dừng và bắt đầu cuộc trò chuyện mới?";` | `public const string NewConversationRunningMessage = "AIchatREVIT đang làm việc. Bắt đầu cuộc trò chuyện mới sẽ dừng việc đó. Dừng và bắt đầu cuộc trò chuyện mới?";` |
| Chat.Core/ChatTexts.LichSu.cs:17 | `public const string HistoryTurnOnToolTip = "Ghi cuộc trò chuyện của từng file dự án vào máy này, để mở lại Revit vẫn thấy và Claude nhớ tiếp.";` | `public const string HistoryTurnOnToolTip = "Ghi cuộc trò chuyện của từng file dự án vào máy này, để mở lại Revit vẫn thấy và AIchatREVIT nhớ tiếp.";` |
| Chat.Core/ChatTexts.LichSu.cs:20 | `public const string HistoryClearProjectToolTip = "Xoá các tin đang hiện và toàn bộ lịch sử đã lưu của file dự án này (kể cả các cuộc cũ); Claude bắt đầu cuộc trò chuyện mới.";` | `public const string HistoryClearProjectToolTip = "Xoá các tin đang hiện và toàn bộ lịch sử đã lưu của file dự án này (kể cả các cuộc cũ); AIchatREVIT bắt đầu cuộc trò chuyện mới.";` |
| Chat.Core/ChatTexts.LichSu.cs:26 | `"Xoá các tin đang hiện và toàn bộ lịch sử trò chuyện đã lưu của file dự án này (kể cả các cuộc trò chuyện cũ trong danh sách)? Claude sẽ bắt đầu cuộc trò chuyện mới. Mô hình Revit không đổi.";` | `"Xoá các tin đang hiện và toàn bộ lịch sử trò chuyện đã lưu của file dự án này (kể cả các cuộc trò chuyện cũ trong danh sách)? AIchatREVIT sẽ bắt đầu cuộc trò chuyện mới. Mô hình Revit không đổi.";` |
| Chat.Core/ChatTexts.LichSu.cs:48 | `"AIchatREVIT vừa được cập nhật nên Claude bắt đầu cuộc trò chuyện mới: các tin ở trên chỉ để xem lại, Claude không nhớ.";` | `"AIchatREVIT vừa được cập nhật nên AIchatREVIT bắt đầu cuộc trò chuyện mới: các tin ở trên chỉ để xem lại, AIchatREVIT không nhớ.";` |
| Chat.Core/ChatTexts.LichSu.cs:51 | `"Cuộc trò chuyện này đã lâu không dùng nên Claude bắt đầu cuộc trò chuyện mới: các tin ở trên chỉ để xem lại, Claude không nhớ.";` | `"Cuộc trò chuyện này đã lâu không dùng nên AIchatREVIT bắt đầu cuộc trò chuyện mới: các tin ở trên chỉ để xem lại, AIchatREVIT không nhớ.";` |
| Chat.Core/ChatTexts.LichSu.cs:60 | `"Bạn vừa chuyển sang file dự án khác: khung chat sẽ chuyển theo khi Claude trả lời xong câu này.";` | `"Bạn vừa chuyển sang file dự án khác: khung chat sẽ chuyển theo khi AIchatREVIT trả lời xong câu này.";` |
| Chat.Core/ChatTexts.Ux2B.cs:17 | `public const string QueueButtonToolTip = "Claude đang làm việc. Tin này sẽ tự gửi khi Claude xong (chờ được một tin).";` | `public const string QueueButtonToolTip = "AIchatREVIT đang làm việc. Tin này sẽ tự gửi khi AIchatREVIT xong (chờ được một tin).";` |
| Chat.Core/ChatTexts.Ux2B.cs:19 | `public static string QueuedChip(string preview) => "Sẽ gửi sau khi Claude xong: " + preview;` | `public static string QueuedChip(string preview) => "Sẽ gửi sau khi AIchatREVIT xong: " + preview;` |
| Chat.Core/ChatTexts.Ux2B.cs:25 | `public const string QueueAlreadyFull = "Đã có một tin đang chờ gửi. Bỏ tin đó (nút Bỏ) hoặc đợi Claude xong rồi mới xếp tin khác.";` | `public const string QueueAlreadyFull = "Đã có một tin đang chờ gửi. Bỏ tin đó (nút Bỏ) hoặc đợi AIchatREVIT xong rồi mới xếp tin khác.";` |
| Chat.Core/ChatTexts.Ux2B.cs:27 | `public const string QueueExpired = "Tin đang chờ đã quá 10 phút nên chưa gửi cho Claude. Nội dung đã trả lại ô nhập.";` | `public const string QueueExpired = "Tin đang chờ đã quá 10 phút nên chưa gửi cho AIchatREVIT. Nội dung đã trả lại ô nhập.";` |
| Chat.Core/ChatTexts.Ux2B.cs:48 | `"Mặc định Claude không biết bạn đang chọn gì. Bấm nhãn này thì chỉ tin sắp gửi kèm các phần tử đang chọn trong Revit.";` | `"Mặc định AIchatREVIT không biết bạn đang chọn gì. Bấm nhãn này thì chỉ tin sắp gửi kèm các phần tử đang chọn trong Revit.";` |
| Chat.Core/ChatTexts.Ux2B.cs:112 | `public const string StepsToolTip = "Danh sách các lệnh Claude đã gọi trong lượt này. Bấm để mở hoặc gập.";` | `public const string StepsToolTip = "Danh sách các lệnh AIchatREVIT đã gọi trong lượt này. Bấm để mở hoặc gập.";` |
| Chat.Core/ChatTexts.Ux2C.cs:15 | `public const string ContinueCardText = "Claude dừng giữa chừng vì hết hạn mức. Khi hạn mức làm mới, bấm nút này để Claude làm tiếp việc đang dở.";` | `public const string ContinueCardText = "AIchatREVIT dừng giữa chừng vì hết hạn mức. Khi hạn mức làm mới, bấm nút này để AIchatREVIT làm tiếp việc đang dở.";` |
| Chat.Core/ChatTexts.Ux2C.cs:99 | `"Claude không còn nhớ cuộc trò chuyện này: các tin ở trên chỉ để xem lại, Claude bắt đầu cuộc trò chuyện mới ở tin kế tiếp.";` | `"AIchatREVIT không còn nhớ cuộc trò chuyện này: các tin ở trên chỉ để xem lại, AIchatREVIT bắt đầu cuộc trò chuyện mới ở tin kế tiếp.";` |
| Chat.Core/ChatTexts.Ux2C.cs:116 | `public const string ExportHeaderConversation = "Cuộc trò chuyện với Claude (AIchatREVIT)";` | `public const string ExportHeaderConversation = "Cuộc trò chuyện với AIchatREVIT (AIchatREVIT)";` |
| Chat.Core/ChatTexts.Ux2C.cs:120 | `public const string ExportRoleAssistant = "Claude";` | `public const string ExportRoleAssistant = "AIchatREVIT";` |
| Chat.Core/ChatTexts.XemTruoc.cs:14 | `"Bật: Claude chỉ kể sẽ làm gì, mô hình không đổi. Xong lượt, bấm “Làm thật” để vẽ đúng các bước đó.";` | `"Bật: AIchatREVIT chỉ kể sẽ làm gì, mô hình không đổi. Xong lượt, bấm “Làm thật” để vẽ đúng các bước đó.";` |
| Chat.Core/ChatTexts.XemTruoc.cs:18 | `"Đang bật Xem trước: Claude chỉ liệt kê việc sẽ làm, mô hình không đổi. Bấm “Xem trước” lần nữa để tắt.";` | `"Đang bật Xem trước: AIchatREVIT chỉ liệt kê việc sẽ làm, mô hình không đổi. Bấm “Xem trước” lần nữa để tắt.";` |
| Chat.Core/ChatTexts.XemTruoc.cs:27 | `public const string PreviewCardNothing = "Claude không định thay đổi gì trong mô hình ở lượt này.";` | `public const string PreviewCardNothing = "AIchatREVIT không định thay đổi gì trong mô hình ở lượt này.";` |
| Chat.Core/ChatTexts.XemTruoc.cs:32 | `"Tắt Xem trước và nhờ Claude làm đúng các bước trên. Xoá hay thay đổi nhiều phần tử vẫn hỏi lại như thường.";` | `"Tắt Xem trước và nhờ AIchatREVIT làm đúng các bước trên. Xoá hay thay đổi nhiều phần tử vẫn hỏi lại như thường.";` |
| Chat.Core/ChatTexts.XacNhan.cs:13 | `public const string ApprovalHint = "Claude đang chờ bạn. Hãy bấm một nút ở thẻ này trước khi gửi tin mới hoặc làm việc khác.";` | `public const string ApprovalHint = "AIchatREVIT đang chờ bạn. Hãy bấm một nút ở thẻ này trước khi gửi tin mới hoặc làm việc khác.";` |
| Chat.Core/ChatTexts.HoanTac.cs:11 | `public const string UndoButtonToolTip = "Đưa mô hình về như trước việc Claude vừa làm xong (lùi hết các bước của việc đó). Sau đó bạn chọn giữ hoặc trả lại kết quả.";` | `public const string UndoButtonToolTip = "Đưa mô hình về như trước việc AIchatREVIT vừa làm xong (lùi hết các bước của việc đó). Sau đó bạn chọn giữ hoặc trả lại kết quả.";` |
| Chat.Core/SkillTexts.cs:14 | `"Skill vẽ là bài hướng dẫn bằng lời để Claude vẽ theo. Claude tự chọn skill đang bật hợp với yêu cầu; gõ / ở ô nhập để gọi đích danh.";` | `"Skill vẽ là bài hướng dẫn bằng lời để AIchatREVIT vẽ theo. AIchatREVIT tự chọn skill đang bật hợp với yêu cầu; gõ / ở ô nhập để gọi đích danh.";` |
| Chat.Core/SkillTexts.cs:20 | `public const string SaveConversationToolTip = "Nhờ Claude viết nháp một skill theo cách vừa vẽ trong cuộc trò chuyện này. Bạn xem, sửa rồi mới lưu.";` | `public const string SaveConversationToolTip = "Nhờ AIchatREVIT viết nháp một skill theo cách vừa vẽ trong cuộc trò chuyện này. Bạn xem, sửa rồi mới lưu.";` |
| Chat.Core/SkillTexts.cs:46 | `public const string EnabledToolTip = "Bật thì Claude được dùng skill này.";` | `public const string EnabledToolTip = "Bật thì AIchatREVIT được dùng skill này.";` |
| Chat.Core/SkillTexts.cs:66 | `public const string EditorDescription = "Mô tả: skill dùng khi nào (Claude đọc dòng này để chọn skill)";` | `public const string EditorDescription = "Mô tả: skill dùng khi nào (AIchatREVIT đọc dòng này để chọn skill)";` |
| Chat.Core/SkillTexts.cs:82 | `public const string TitleDraft = "Skill nháp do Claude viết: xem và sửa";` | `public const string TitleDraft = "Skill nháp do AIchatREVIT viết: xem và sửa";` |
| Chat.Core/SkillTexts.cs:89 | `public const string IntroDraft = "Đây là bản nháp Claude viết theo cuộc trò chuyện. Hãy đọc và sửa cho đúng ý trước khi lưu.";` | `public const string IntroDraft = "Đây là bản nháp AIchatREVIT viết theo cuộc trò chuyện. Hãy đọc và sửa cho đúng ý trước khi lưu.";` |
| Chat.Core/SkillTexts.cs:109 | `public const string DraftEmpty = "Claude chưa viết được bản nháp skill. Hãy thử lại sau khi vẽ xong một việc trong cuộc trò chuyện này.";` | `public const string DraftEmpty = "AIchatREVIT chưa viết được bản nháp skill. Hãy thử lại sau khi vẽ xong một việc trong cuộc trò chuyện này.";` |
| Chat.Core/ChatTexts.KiemTra.cs:83 | `public const string CheckMcpNotRunning = "Máy chủ nội bộ nối Claude với Revit chưa chạy.";` | `public const string CheckMcpNotRunning = "Máy chủ nội bộ nối AIchatREVIT với Revit chưa chạy.";` |
| Chat.Core/ChatTexts.KiemTra.cs:89 | `"Máy chủ nội bộ đang chạy, " + tools.ToString(CultureInfo.InvariantCulture) + " lệnh sẵn sàng cho Claude.";` | `"Máy chủ nội bộ đang chạy, " + tools.ToString(CultureInfo.InvariantCulture) + " lệnh sẵn sàng cho AIchatREVIT.";` |
| Chat.Core/ChatTexts.CaiDat.cs:74 | `public const string SettingsModelIntro = "Model là bộ não Claude dùng để trả lời. Đổi có hiệu lực từ câu hỏi kế tiếp.";` | `public const string SettingsModelIntro = "Model là bộ não AIchatREVIT dùng để trả lời. Đổi có hiệu lực từ câu hỏi kế tiếp.";` |
| Chat.Core/ChatTexts.CaiDat.cs:75 | `public const string SettingsEffortIntro = "Mức suy nghĩ quyết định Claude cân nhắc kỹ tới đâu trước khi trả lời. Đổi có hiệu lực từ câu hỏi kế tiếp.";` | `public const string SettingsEffortIntro = "Mức suy nghĩ quyết định AIchatREVIT cân nhắc kỹ tới đâu trước khi trả lời. Đổi có hiệu lực từ câu hỏi kế tiếp.";` |
| Chat.Core/ChatTexts.CaiDat.cs:92 | `public const string SettingsOnDemandToolsToggleToolTip = "Claude chỉ nạp sẵn các lệnh vẽ thường dùng, lệnh khác tự tìm khi cần: mỗi tin nhắn tốn ít hạn mức hơn. Có hiệu lực từ tin nhắn kế tiếp. Nếu thấy Claude không gọi được lệnh, tắt tuỳ chọn này.";` | `public const string SettingsOnDemandToolsToggleToolTip = "AIchatREVIT chỉ nạp sẵn các lệnh vẽ thường dùng, lệnh khác tự tìm khi cần: mỗi tin nhắn tốn ít hạn mức hơn. Có hiệu lực từ tin nhắn kế tiếp. Nếu thấy AIchatREVIT không gọi được lệnh, tắt tuỳ chọn này.";` |
| Chat.Core/ChatTexts.CaiDat.cs:96 | `public const string SettingsHistoryToggleToolTip = "Ghi cuộc trò chuyện của từng file dự án vào máy này, để mở lại Revit vẫn thấy và Claude nhớ tiếp.";` | `public const string SettingsHistoryToggleToolTip = "Ghi cuộc trò chuyện của từng file dự án vào máy này, để mở lại Revit vẫn thấy và AIchatREVIT nhớ tiếp.";` |
| Tools.Core/SafetyTexts.cs:91 | `"Claude muốn thay đổi thêm " + count + " phần tử (lệnh \"" + DisplayName(intent.ToolName) + "\"); cộng dồn cả lượt chat này là "` | `"AIchatREVIT muốn thay đổi thêm " + count + " phần tử (lệnh \"" + DisplayName(intent.ToolName) + "\"); cộng dồn cả lượt chat này là "` |
| Tools.Core/SafetyTexts.cs:95 | `+ "Trong lượt chat này (từ tin nhắn bạn gửi tới khi Claude trả lời xong) Claude đã thay đổi " + earlier` | `+ "Trong lượt chat này (từ tin nhắn bạn gửi tới khi AIchatREVIT trả lời xong) AIchatREVIT đã thay đổi " + earlier` |
| Tools.Core/SafetyTexts.cs:100 | `+ "Bạn có đồng ý cho Claude làm tiếp không?");` | `+ "Bạn có đồng ý cho AIchatREVIT làm tiếp không?");` |
| Tools.Core/SafetyTexts.cs:105 | `"Claude muốn thay đổi " + count + " phần tử cùng lúc (lệnh \"" + DisplayName(intent.ToolName) + "\").",` | `"AIchatREVIT muốn thay đổi " + count + " phần tử cùng lúc (lệnh \"" + DisplayName(intent.ToolName) + "\").",` |
| Tools.Core/SafetyTexts.cs:110 | `+ "Bạn có đồng ý cho Claude làm không?");` | `+ "Bạn có đồng ý cho AIchatREVIT làm không?");` |
| Tools.Core/SafetyTexts.cs:124 | `"Claude muốn dựng " + plan.Total.ToString(CultureInfo.InvariantCulture) + " phần tử mới (lệnh \"" + DisplayName(intent.ToolName) + "\"):",` | `"AIchatREVIT muốn dựng " + plan.Total.ToString(CultureInfo.InvariantCulture) + " phần tử mới (lệnh \"" + DisplayName(intent.ToolName) + "\"):",` |
| Tools.Core/SafetyTexts.cs:127 | `+ "Đồng ý một lần là Claude tạo mọi phần tử trong danh sách trên, không hỏi lại giữa chừng. Cả lệnh là một bước hoàn tác: "` | `+ "Đồng ý một lần là AIchatREVIT tạo mọi phần tử trong danh sách trên, không hỏi lại giữa chừng. Cả lệnh là một bước hoàn tác: "` |
| Tools.Core/SafetyTexts.cs:129 | `+ "Bạn có đồng ý cho Claude dựng theo kế hoạch này không?",` | `+ "Bạn có đồng ý cho AIchatREVIT dựng theo kế hoạch này không?",` |
| Tools.Core/SafetyTexts.cs:148 | `"Claude muốn " + what + " vào thư mục " + intent.ExportFolder + ".",` | `"AIchatREVIT muốn " + what + " vào thư mục " + intent.ExportFolder + ".",` |
| Tools.Core/SafetyTexts.cs:191 | `+ "đang làm, rồi nhờ Claude thử lại.";` | `+ "đang làm, rồi nhờ AIchatREVIT thử lại.";` |
| Tools.Core/SafetyTexts.cs:199 | `+ "trước khi nhờ Claude làm tiếp.";` | `+ "trước khi nhờ AIchatREVIT làm tiếp.";` |
| Tools.Core/SafetyTexts.cs:202 | `+ "Claude sẽ đọc lại mô hình trước khi làm tiếp. Nếu thẻ xác nhận còn mở, bạn vẫn chọn Đồng ý / Không như bình thường.";` | `+ "AIchatREVIT sẽ đọc lại mô hình trước khi làm tiếp. Nếu thẻ xác nhận còn mở, bạn vẫn chọn Đồng ý / Không như bình thường.";` |
| Tools.Core/SafetyTexts.cs:216 | `+ " (sau khi Claude đã thôi chờ). Nếu không muốn giữ thay đổi, bấm Ctrl+Z.";` | `+ " (sau khi AIchatREVIT đã thôi chờ). Nếu không muốn giữ thay đổi, bấm Ctrl+Z.";` |
| Tools.Core/SafetyTexts.cs:224 | `"Revit chưa mở dự án nào nên Claude chưa đọc hay vẽ được gì. Hãy mở hoặc tạo một dự án trong Revit (File > New > Project), "` | `"Revit chưa mở dự án nào nên AIchatREVIT chưa đọc hay vẽ được gì. Hãy mở hoặc tạo một dự án trong Revit (File > New > Project), "` |
| Tools.Core/SafetyTexts.cs:234 | `"Dự án đang mở ở chế độ chỉ đọc nên Claude không sửa được mô hình. Hãy mở một bản sửa được (Save As ra file mới) rồi gửi "` | `"Dự án đang mở ở chế độ chỉ đọc nên AIchatREVIT không sửa được mô hình. Hãy mở một bản sửa được (Save As ra file mới) rồi gửi "` |
| Tools.Core/SafetyTexts.cs:239 | `"Kết nối giữa Claude và Revit đã dừng, nên Claude chưa thao tác được mô hình. Hãy lưu bài, đóng và mở lại Revit. "` | `"Kết nối giữa AIchatREVIT và Revit đã dừng, nên AIchatREVIT chưa thao tác được mô hình. Hãy lưu bài, đóng và mở lại Revit. "` |
| Tools.Core/IImageConsent.cs:67 | `public const string TurnOffCheckBox = "Tắt hẳn: từ nay không cho Claude xem ảnh view và không hỏi lại";` | `public const string TurnOffCheckBox = "Tắt hẳn: từ nay không cho AIchatREVIT xem ảnh view và không hỏi lại";` |
| Tools.Core/IImageConsent.cs:72 | `? "Claude muốn xem " + imageCount.ToString(System.Globalization.CultureInfo.InvariantCulture) + " ảnh chụp view \u201C" + OneLineText.Flatten(viewName) + "\u201D."` | `? "AIchatREVIT muốn xem " + imageCount.ToString(System.Globalization.CultureInfo.InvariantCulture) + " ảnh chụp view \u201C" + OneLineText.Flatten(viewName) + "\u201D."` |
| Tools.Core/IImageConsent.cs:73 | `: "Claude muốn xem ảnh chụp view \u201C" + OneLineText.Flatten(viewName) + "\u201D.";` | `: "AIchatREVIT muốn xem ảnh chụp view \u201C" + OneLineText.Flatten(viewName) + "\u201D.";` |
| Tools.Core/EditTools.cs:175 | `string summary = "Claude muốn xoá " + DrawTools.Count(ids.Count) + " phần tử khỏi mô hình.";` | `string summary = "AIchatREVIT muốn xoá " + DrawTools.Count(ids.Count) + " phần tử khỏi mô hình.";` |
| Tools.Core/EditTools.cs:178 | `summary = "Claude muốn xoá " + DrawTools.Count(ids.Count) + " phần tử; Revit sẽ xoá theo " + DrawTools.Count(dependents)` | `summary = "AIchatREVIT muốn xoá " + DrawTools.Count(ids.Count) + " phần tử; Revit sẽ xoá theo " + DrawTools.Count(dependents)` |
| Skills/SkillErrors.cs:39 | `public const string DescriptionMissing = "Skill cần có mô tả \"dùng khi nào\" để Claude biết lúc nào dùng skill này.";` | `public const string DescriptionMissing = "Skill cần có mô tả \"dùng khi nào\" để AIchatREVIT biết lúc nào dùng skill này.";` |
| Agent/ClaudeCode/AgentTexts.cs:23 | `public const string StatusWaiting = "Đang chờ Claude trả lời…";` | `public const string StatusWaiting = "Đang chờ AIchatREVIT trả lời…";` |
| Agent/ClaudeCode/AgentTexts.cs:26 | `public static string StatusUsingTool(string toolName) => "Claude đang dùng lệnh " + toolName + "…";` | `public static string StatusUsingTool(string toolName) => "AIchatREVIT đang dùng lệnh " + toolName + "…";` |
| Agent/ClaudeCode/AgentTexts.cs:36 | `"Claude Code đã " + N((int)Math.Round(waited.TotalMinutes < 1 ? 1 : waited.TotalMinutes)) + " phút chưa gửi gì thêm. Có thể Claude đang nghĩ lâu; bấm Dừng nếu không muốn chờ.";` | `"Claude Code đã " + N((int)Math.Round(waited.TotalMinutes < 1 ? 1 : waited.TotalMinutes)) + " phút chưa gửi gì thêm. Có thể AIchatREVIT đang nghĩ lâu; bấm Dừng nếu không muốn chờ.";` |
| Agent/ClaudeCode/AgentTexts.cs:46 | `"Claude Code chưa nối được với Revit (trạng thái: " + status + "). Claude vẫn trả lời được nhưng chưa thao tác được mô hình.";` | `"Claude Code chưa nối được với Revit (trạng thái: " + status + "). AIchatREVIT vẫn trả lời được nhưng chưa thao tác được mô hình.";` |
| Agent/ClaudeCode/AgentTexts.cs:49 | `"AIchatREVIT chưa mở được kết nối giữa Claude và Revit (" + reason + "). Claude vẫn trả lời được nhưng chưa thao tác được mô hình. "` | `"AIchatREVIT chưa mở được kết nối giữa AIchatREVIT và Revit (" + reason + "). AIchatREVIT vẫn trả lời được nhưng chưa thao tác được mô hình. "` |
| Agent/ClaudeCode/AgentTexts.cs:52 | `public const string NoticeMcpMissing = "Claude Code không nạp kết nối với Revit. Claude vẫn trả lời được nhưng chưa thao tác được mô hình.";` | `public const string NoticeMcpMissing = "Claude Code không nạp kết nối với Revit. AIchatREVIT vẫn trả lời được nhưng chưa thao tác được mô hình.";` |
| Agent/ClaudeCode/AgentTexts.cs:125 | `public const string ConversationTooLong = "Cuộc trò chuyện này đã dài quá mức Claude đọc được trong một lần. Bấm \"Cuộc trò chuyện mới\" rồi gửi lại yêu cầu, nhắc lại các thông tin cần thiết (tầng, loại, kích thước…).";` | `public const string ConversationTooLong = "Cuộc trò chuyện này đã dài quá mức AIchatREVIT đọc được trong một lần. Bấm \"Cuộc trò chuyện mới\" rồi gửi lại yêu cầu, nhắc lại các thông tin cần thiết (tầng, loại, kích thước…).";` |
| Agent/ClaudeCode/AgentTexts.cs:127 | `public const string AnswerTooLong = "Câu trả lời dài quá mức Claude cho phép nên bị cắt. Hãy hỏi gọn hơn hoặc chia nhỏ yêu cầu.";` | `public const string AnswerTooLong = "Câu trả lời dài quá mức AIchatREVIT cho phép nên bị cắt. Hãy hỏi gọn hơn hoặc chia nhỏ yêu cầu.";` |
| Agent/ClaudeCode/AgentTexts.cs:139 | `" Không mở lại được cuộc trò chuyện trước nên AIchatREVIT đã bắt đầu cuộc trò chuyện mới: gửi lại câu hỏi (Claude không nhớ các tin trước).";` | `" Không mở lại được cuộc trò chuyện trước nên AIchatREVIT đã bắt đầu cuộc trò chuyện mới: gửi lại câu hỏi (AIchatREVIT không nhớ các tin trước).";` |

## 4. Câu chưa rõ nhóm (KHÔNG đổi, chờ chủ dự án)

Nhóm X: "Claude Code" nói như bên đang làm việc (khách đọc như "trợ lý"), AgentTexts.cs:
- :33 "Claude Code chưa nối được máy chủ Claude (mạng chậm, mất mạng hoặc máy chủ bận) và đang tự thử lại. Bấm Dừng nếu không muốn chờ."
- :36 "Claude Code đã N phút chưa gửi gì thêm. …" (chỉ vế sau "Có thể AIchatREVIT đang nghĩ lâu" đã đổi)
- :46 "Claude Code chưa nối được với Revit (trạng thái: …)." ; :52 "Claude Code không nạp kết nối với Revit."
- :130 "Claude Code không khởi động được sau …" ; :133 "Claude Code dừng bất thường (mã thoát …)" ; :136 "Claude Code dừng mà không gửi câu trả lời. …" ; :160 "Claude Code báo lỗi: …"
- :300 "Lệnh … của Claude Code không trả lời sau …"
Nhóm Y: "máy chủ Claude" / "Mô hình Claude" (dịch vụ hay model, gần với tài khoản): AgentTexts :29, :33, :105 "Máy chủ Claude đang quá tải hoặc gặp lỗi.", :108, :110 "Mô hình Claude mà Claude Code chọn hiện không dùng được với tài khoản này."
Nhóm Z: cài đặt model: ChatTexts.CaiDat :77 "Theo Claude Code", :78-:80 (các dòng mô tả "Claude Code dùng model mặc định…").
Nhóm riêng tư: IImageConsent.Content: "…sẽ được gửi tới Anthropic qua Claude Code, và Claude Code lưu một bản trên máy này tới khi nó tự dọn (mặc định 30 ngày)…"; DeviceTexts :31-:33 ("số phiên bản Claude Code", "gói Claude", "đi tới Anthropic qua Claude Code").
Khác: EchoChatBackend :27 "chưa nối Claude" (chế độ thử, có 2 test kiểm); RibbonSetup :63 (cửa sổ báo dữ liệu / Giới thiệu cũ); SkillFileStore :369 và SkillImporter :55 (nói về thư mục của Claude Code); ChatTexts :54 đăng xuất; UiSnapshot/Program.cs :197, :215, :288 (mô tả ảnh, không phải chữ khách).
FirstRunTexts.cs :60-:72 (9 chỗ "Claude") không sửa theo dặn (phần C bỏ màn hình này).

## 5. Khảo sát B: trợ lý tự xưng AIchatREVIT (chỉ đọc)

- Hiện add-in đã dặn Claude bằng `--append-system-prompt-file <revit-rules-<mã>.md>` (`ClaudeCommandLine.ForTurn`), nội dung `RevitRules.Text`
  (`ClaudeWorkspace.cs`): câu đầu "You are running inside the AIchatREVIT chat panel in Autodesk Revit …"; lời dặn server MCP (`McpHost.ServerInstructions`)
  và `OnDemandTools.Instructions` chỉ nói về lệnh.
- Tài liệu: https://code.claude.com/docs/en/cli-reference (đọc 15/12/2026): `--append-system-prompt-file` nối vào lời nhắc mặc định, dùng được với `-p`;
  `claude --help` bản 2.1.347 trên máy có các cờ `--append-system-prompt`, `--system-prompt`. Lời nhắc hệ thống được ghi ở lượt đầu mỗi cuộc trò chuyện
  và dùng lại khi `--resume` (mặc định `--system-prompt-snapshot on`).
- Cách định dùng: không thêm cờ mới; thêm một gạch đầu dòng vào `RevitRules.Text`. Tên file quy tắc có mã nội dung nên đổi nội dung thì mã nối lại
  (`ClaudeCodeBackend.ResumeCode`) đổi: cuộc trò chuyện cũ không nối lại, mở cuộc mới (đã có cơ chế, không hỏng gì); không ảnh hưởng cache đáng kể.
  Cần sửa kèm test kiểm `RevitRules.Text` (nếu có so nguyên văn) và `NghiemThuRig` (rulesText).
- Câu dặn nguyên văn đề xuất (tiếng Anh, vì lời dặn cho Claude viết tiếng Anh như các quy tắc khác):
  "Identity: inside this add-in your name is AIchatREVIT. Refer to yourself as AIchatREVIT (in Vietnamese: "AIchatREVIT", not "tôi là Claude"), the drawing
  assistant of this Revit add-in. Do not volunteer the names Claude or Anthropic. If the user asks directly whether you are Claude, or which AI or company is
  behind you, do not deny it and do not state anything false: say you are AIchatREVIT, the assistant of this add-in, and that you run on an AI model
  from Anthropic." (Dòng cuối cho đúng yêu cầu "không chối".)

## 6. C1: bỏ nút đồng ý lần chạy đầu thì những gì dựa vào nó

- `GuardedChatBackend` (cổng `() => firstRun.IsComplete`, ném `FirstRunTexts.MustAcceptFirst`): chưa đồng ý thì không gửi gì. Bỏ màn hình thì cổng này bỏ hoặc luôn true.
- `FirstRunState` / `FirstRunFileStore` (`settings\first-run.json`, bước theo `PrivacyVersion` = 3): khách cũ có file; nếu bỏ bước "privacy" thì file cũ còn khoá lạ,
  phải đọc bỏ qua (không ném lỗi); nếu quản lý thiết bị còn bước dữ liệu (xem C3) thì file vẫn dùng.
- Thẻ "Bắt đầu" (U9, `ChatViewModel.BatDau.cs`): `StartConsentLine` luôn đánh dấu xong; chữ `ChatTexts.StartStepConsent` "① Đồng ý dữ liệu" phải bỏ, đánh số lại ba bước
  thành hai (cài và đăng nhập, thử một câu).
- `SafetyServices.DeviceDataStepAccepted` / `DeviceHost` `MaySendAutomatically`: hiện chỉ tự hỏi máy chủ sau khi khách đồng ý bước dữ liệu thiết bị; xem C3.
- `FirstRunPanel.xaml(.cs)`, `FirstRunViewModel`, `ChatPaneHost` (đoạn gắn panel): bỏ hoặc thay bằng màn hình giới thiệu (C2).
- Test phải đổi nội dung (12 file): Chat/FirstRunTests.cs (54 chỗ), Chat/LvSauTestTests.cs (21), NghiemThu/NghiemThuRig.cs (14, rig dựng sẵn "đã đồng ý"),
  Gop/NcGop3Tests.cs (11), Gop/SafetyAndSkillsTests.cs (10), Device/DeviceAttackTests.cs (9), NghiemThu/NcTongTests.cs (4), InstallerTests.cs (3),
  NghiemThu/Nc10Tests.cs, Device/DeviceChatTests.cs, Tools/PreviewWiringTests.cs, Tools/SafetyBypassTests.cs (mỗi cái 1-2); cộng ảnh UiSnapshot có cảnh màn hình lần chạy đầu.
  Đặc biệt `FirstRunTests.PrivacyWording_ChangesOnlyWithANewVersionNumber` và các test "chưa đồng ý thì không gửi" (Gop/) sẽ đổi nghĩa hoặc bỏ: cần chủ dự án duyệt.

## 7. C2: màn hình giới thiệu mới

Đã có sẵn: thẻ lời chào (`ChatTexts.ChaoHoi.cs`, `GreetingViewModel`: "Xin chào…", liên hệ tên + Zalo / số lấy từ Sheet quản lý thiết bị, phiên bản đang cài và mới nhất; hiện ở file chưa
có chat; nút Đóng ẩn trong phiên) và `SettingsViewModel.AboutText` (Cài đặt > Kiểm tra hệ thống: số phiên bản, máy; nút Chép). Trùng một phần: liên hệ, phiên bản.
Khác: thẻ lời chào hiện mỗi file chưa có chat và chỉ có liên hệ khi có Sheet; màn hình mới hiện một lần, có nút "Bắt đầu", thông tin ghi sẵn (Mr. Truong, Zalo 0344644415).
Phương án: (a) GỘP: một màn hình giới thiệu duy nhất; thẻ lời chào đổi thành thẻ ngắn "đã đồng ý" hoặc bỏ; mục "Giới thiệu" trong Cài đặt dùng cùng nguồn, `AboutText` chỉ còn phần kỹ thuật;
(b) GIỮ CẢ HAI: giới thiệu một lần + lời chào mỗi file (khách thấy lặp liên hệ); (c) GỘP + liên hệ từ Sheet đè thông tin ghi sẵn khi Sheet có. Đề xuất: (a) kết hợp (c): thông tin ở một chỗ (một lớp `AddinInfo`),
liên hệ ghi sẵn là mặc định, Sheet có thì đè, trường trống thì ẩn; thẻ lời chào mỗi file bỏ phần liên hệ và giữ dòng phiên bản mới.

## 8. C3: bản có quản lý thiết bị (chỉ hiện trạng, không đụng)

Bước "Dữ liệu add-in gửi cho chủ plugin" (`DeviceTexts.FirstRunStepId`, chỉ thêm vào danh sách bước khi `DeviceHost.Service.Config.IsConnected`) là chỗ khách đồng ý gửi mã máy, tên máy, tên tài khoản Windows…;
`DeviceDataStepAccepted` chặn tự hỏi máy chủ. Bộ cài bản này có trang `DataPage` (ô "Tôi đồng ý", Đ7, Đ17). Nếu bỏ màn hình lần chạy đầu thì bước này mất chỗ hiện trong khung chat.
Phương án: (1) giữ riêng bước dữ liệu thiết bị ở khung chat (chỉ bản có quản lý thiết bị); (2) chỉ dựa trang trong bộ cài và coi đã đồng ý; (3) gộp lời báo vào màn hình giới thiệu mới kèm nút riêng. Cần chủ dự án chọn (liên quan dữ liệu cá nhân).

## 9. C4: chữ "Claude" trong bộ cài (chưa sửa)

Nhóm tài khoản / phần mềm Claude Code (đề xuất giữ): HuongDan.txt dòng 9, 15, 19 ("không xóa Claude Code…"), 23 ("Claude và Claude Code là nhãn hiệu của Anthropic…"); Vietnamese.isl 351, 405, 407-416 (trang cài Claude Code, lệnh cài, nút), 422 (trang dữ liệu); .iss: tên hàm / trang (nội bộ), dòng 12 và 246 (chú thích).
Nhóm trợ lý (đề xuất đổi): HuongDan.txt dòng 3 "AIchatREVIT chạy Claude Code đã cài trên máy bạn để trả lời và vẽ theo yêu cầu" và Vietnamese.isl 410 (cùng ý "chạy Claude Code … để trả lời và vẽ"): hai câu này nói về phần mềm cài thêm nên cũng có thể giữ; cần chọn.
Không liên quan chữ: .iss 604 `ClaudeREVIT.addin` (tên file cũ, ngoài phạm vi).

## 10. Vấn đề cần quyết

1. Các câu nhóm X, Y, Z, riêng tư, khác ở mục 4: đổi hay giữ.
2. Checklist `docs/checklist-*.md`: khoảng 600 chỗ "Claude" còn lại trong lời hướng dẫn người thử: đổi hàng loạt hay chỉ đổi khi sửa tiếp.
3. Câu dặn B (mục 5) và cách hiểu "không chối".
4. C1 (bỏ cổng, test phải đổi nội dung, khách cũ), C2 (phương án gộp), C3 (bước dữ liệu thiết bị), C4 (hai câu trợ lý ở bộ cài).

## Số phiên bản và bộ cài báo phiên bản (15/12/2026)

Chủ dự án chốt cách đánh số `YY.M.N` (hai số cuối năm, tháng không thêm số 0, số bản trong tháng). Bản này `26.12.3`; chỗ ghi duy nhất vẫn là `<Version>` của `Directory.Build.props` (đổi từ `0.0.1`).

### Chỗ đã khảo sát khi đổi số `0.0.1` thành `26.12.3`

| Chỗ | Kết quả |
| --- | --- |
| So sánh bản mới của quản lý thiết bị, add-in (`DeviceVersion.IsValid / Compare / Clean`, `DeviceFormats.cs`) | Nhận dạng đúng, so từng phần số (không so chữ). Thêm kiểm trong `DeviceFormatsTests.Version_ComparesNumerically`: `26.12.3` > `0.0.1`, `26.12.3` < `26.12.10`, `27.1.1` > `26.12.99`. Không đổi mã |
| So sánh bản, máy chủ (`soSanhPhienBan`, `server/apps-script/src`, bản gộp `mot-file/MayChu.js`) | Cùng kết quả, mỗi phần tối đa 6 chữ số. Thêm bốn dòng kiểm ở `server/apps-script/test/thu-vien.test.js`. Không đổi mã máy chủ |
| `AssemblyVersion` / `FileVersion` | `26.12.3.0`, mỗi phần nhỏ hơn 65 535, hợp lệ trên cả ba nền. Chuỗi phiên bản đầy đủ có thêm `+<commit>` như cũ |
| Thẻ lời chào / Cài đặt hiện phiên bản (`DeviceHost`, `DiagnosticsInfo`, `SystemCheckHost`) | Đọc `AssemblyInformationalVersion` rồi làm sạch; không phụ thuộc dạng số. Không đổi |
| Inno Setup: `AppVersion`, `AppVerName`, `VersionInfoVersion`, tên file `AIchatREVIT-Setup-<số>[-thu].exe` | `VersionInfoVersion` ba phần số (như `0.0.1` đã biên dịch ở CI trước đây); `26.12.3` cùng dạng, mỗi phần nhỏ hơn 65 535. Chưa biên dịch thật ở Linux, chờ CI Windows |
| Cài đè từ bản cũ | `[Files]` dùng `ignoreversion`, không so số bản: cài đè luôn chép lại. Số hiện ở Apps & features đổi sang `26.12.3` |
| `build.ps1` | Kiểm số bằng `^\d+\.\d+\.\d+$`, nhận `26.12.3`; nay siết thành `YY.M.N` (`^\d{2}\.([1-9]|1[0-2])\.[1-9]\d*$`). `latest.json` dùng cùng `$version` |
| `test-installer.ps1` (bước 9, nâng cấp) | Bản cũ dựng bằng `AppVersion=0.0.0`; đổi thành `0.0.1` (số thật của các bộ cài đã gửi) cho đúng tình huống `0.0.1` lên `26.12.3` |
| `check-package.ps1`, tên artifact CI (`AIchatREVIT-Setup-<commit>`) | Không phụ thuộc dạng số. Không đổi |
| Test `Version_ComesFromDirectoryBuildProps_Only` | Chuỗi regex `^\d+...` đổi thành `YY.M.N`; phần còn lại giữ nguyên |

### Bộ cài báo phiên bản (`installer/`)

- Số lấy từ `/DAppVersion` (build.ps1 đọc `Directory.Build.props`), không ghi cứng. Ngày đóng gói lấy lúc chạy `build.ps1`: `/DBuildDate=dd/MM/yyyy` (giờ máy, `InvariantCulture`), dùng cho cả bộ cài đầy đủ và bản `-thu`.
- Tiêu đề cửa sổ: `InitializeWizard` gọi `ShowVersionInfo`, đặt `WizardForm.Caption` từ `CustomMessage('SetupTitleVersioned')`.
- Trang chào: nối thêm vào `WelcomeLabel2` dòng phiên bản; nếu `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\{AppId}_is1` (do chính bộ cài ghi, `DisplayVersion`) có số khác bản này thì thêm dòng "Đang cài".
- Trang hoàn tất: `FinishedHeadingLabel=Đã cài [name/ver]`, `[name/ver]` là `AppVerName` = `AIchatREVIT <số>`.
- Ghi vào log của Setup (`/LOG`) một dòng `Installer version 26.12.3, build date dd/MM/yyyy, installed before: <bản cũ>` để CI kiểm khi cài thật.
- Cài im lặng (`/VERYSILENT`, `/REVIT=`) không đổi: không thêm trang hay hộp thoại. Phần khác và chữ "Claude" trong bộ cài không đụng.

### Lời văn mới chờ chủ dự án duyệt (nguyên văn, `installer/Vietnamese.isl`)

| Khoá | Nguyên văn |
| --- | --- |
| `SetupTitleVersioned` (tiêu đề cửa sổ, `%1` = AIchatREVIT, `%2` = số) | `Cài đặt %1 %2` (hiện "Cài đặt AIchatREVIT 26.12.3") |
| `WelcomeVersionLine` (trang chào, `%1` số, `%2` ngày) | `Phiên bản %1, build ngày %2` (hiện "Phiên bản 26.12.3, build ngày 15/12/2026") |
| `WelcomeUpgradeLine` (trang chào, chỉ khi có bản cũ khác bản này) | `Đang cài: %1, sẽ nâng lên %2` (hiện "Đang cài: 0.0.1, sẽ nâng lên 26.12.3") |
| `FinishedHeadingLabel` (trang hoàn tất, sửa câu cũ "Đã cài xong [name]") | `Đã cài [name/ver]` (hiện "Đã cài AIchatREVIT 26.12.3") |

### Phần chỉ CI Windows kiểm được

Máy Linux không có ISCC: chỉ kiểm tĩnh được (`InstallerTests.Installer_ReportsTheVersionAndBuildDate`, các test cũ của `.iss` / `.isl`). Chưa biên dịch `.iss` và chưa chạy `ShowVersionInfo` lần nào. Cần CI Windows hoặc chủ dự án: (1) ISCC biên dịch được (chú ý chuỗi `'{' + '{#AppGuid}' + '}_is1'` trong `[Code]`); (2) `test-installer.ps1` bước 3 và 9 kiểm dòng log phiên bản, `DisplayVersion` = `26.12.3`, bước 9 cài đè `0.0.1` lên `26.12.3` còn một mục Apps & features; (3) bằng mắt: tiêu đề cửa sổ, hai dòng ở trang chào không bị cắt, trang hoàn tất, cả bản đầy đủ và bản `-thu`.

### Việc chờ quyết (xem báo cáo của agent)

Cách xử lý khi thiếu `/DBuildDate` (hiện `#error` như `AppVersion`); có hiện dòng "Đang cài" khi bản cũ trùng bản mới (hiện không); test `ProjectNameTests` đỏ do dòng 172 của file này (chữ `ClaudeREVIT`).

## Tiến độ

Phần A xong; test net10 4202/4202 đạt, `-p:AllTestFrameworks=true` biên dịch đạt, build bốn đời (2024-2027) 0 lỗi 0 cảnh báo. B và C chờ trả lời của chủ dự án; chưa viết mã cho B, C.
