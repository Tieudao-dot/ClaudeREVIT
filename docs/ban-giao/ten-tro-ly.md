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
Không liên quan chữ: .iss dòng 604, tên file `.addin` kiểu cũ của dự án (ngoài phạm vi, không đụng).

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

Cách xử lý khi thiếu `/DBuildDate` (hiện `#error` như `AppVersion`); có hiện dòng "Đang cài" khi bản cũ trùng bản mới (hiện không); test `ProjectNameTests` từng đỏ do dòng 172 của file này; đã sửa 15/12/2026 theo cách (a) (viết lại câu, không thêm vào danh sách cho phép).

## Phần B, C và các chốt 15/12/2026 (đã làm)

### Chốt của chủ dự án 15/12/2026 (ghi theo ngày)

1. Nhóm X (9 câu "Claude Code …" như người đang làm việc): đổi thành "AIchatREVIT …"; câu khuyên cài lại / cập nhật vẫn ghi "Claude Code".
2. Nhóm Y, Z: "không spam quá nhiều cụm từ AI", dùng "add-in", "máy chủ", "mô hình" không nêu tên riêng.
3. Thẻ hỏi xem ảnh view: giữ thẻ và ba nút; lời mới nguyên văn (bảng dưới); bỏ câu Anthropic / Claude Code lưu một bản.
4. Hai câu agent trước tự sửa (tiêu đề file xuất, "kết nối với Revit"): giữ.
5. B: thêm câu dặn "Identity: …" vào `RevitRules.Text` (nguyên văn, bảng dưới).
6. C1: bỏ màn hình đồng ý dữ liệu và chặn gửi khi chưa đồng ý. C2: gộp thành màn hình giới thiệu. C3: chưa viết (khảo sát). C4: một câu ở bộ cài.
7. Checklist ~600 chỗ "Claude": để vậy; chỉ cập nhật phần mới.
8. Test `ProjectNameTests` đỏ do chữ tên cũ ở dòng 172 của file này: chọn (a), đã viết lại câu (không thêm vào danh sách cho phép). Hai điểm của phần số phiên bản: dừng khi thiếu ngày build (`#error`), không hiện dòng "Đang cài…" khi cài lại cùng bản: giữ như hiện tại.

### Đã làm

- **Nhóm X, Y, Z** (`AgentTexts.cs`, `ChatTexts.CaiDat.cs`), **thẻ hỏi ảnh** (`Tools.Core/IImageConsent.cs`), **B** (`ClaudeWorkspace.cs`, `RevitRules.Text`).
- **C1:** `GuardedChatBackend` không còn bị chặn bởi màn hình đồng ý dữ liệu: bản thử (không nối máy chủ quản lý) gửi được ngay (`SafetyServices.CanSend`). Bỏ `PrivacyStepId / Version / Title / Accept / AcceptToolTip / PrivacyParagraphs` và bước tương ứng; thẻ "Bắt đầu" còn 2 bước (`StartConsentLine` bỏ); `first-run.json` của khách cũ vẫn đọc được (mục `du-lieu-va-an-toan` bị bỏ qua, giữ nguyên trong file).
- **C2:** `src/AIchatREVIT.Chat.Core/AddinInfo.cs` là MỘT chỗ giữ tên, câu giới thiệu, liên hệ ghi sẵn (Mr. Truong, 0344644415; trang web và email trống), cách ghép các dòng; nhãn ở `ChatTexts.GioiThieu.cs`. Màn hình giới thiệu dùng lại `FirstRunPanel` / `FirstRunViewModel` / `FirstRunState` (bước `gioi-thieu`, nút "Bắt đầu", hiện một lần, nhớ ở `settings\first-run.json`); mục Cài đặt > Giới thiệu (`SettingsPanel.xaml`, `SettingsViewModel.IntroLines`, `ChatViewModel.AttachIntro`). Liên hệ từ Sheet (`DeviceStatus.Contact`) có điền (tên hoặc số) thì thay cả liên hệ ghi sẵn; trường trống thì ẩn dòng. Chỉ để hiện, không vào `ChatTurnRequest` (test). Thẻ lời chào mỗi file bỏ dòng "Cần hỗ trợ, liên hệ …", giữ câu chào, dòng phiên bản và câu "Đã có bản mới …".
- **C3 (giữ hành vi cũ cho bản có quản lý thiết bị):** bước "Dữ liệu add-in gửi cho chủ plugin" vẫn nằm trong danh sách bước sau bước giới thiệu và vẫn chặn gửi tin chỉ khi máy chủ quản lý đã nối (`CanSend`). Vì vậy KHÔNG xoá `FirstRunPanel` / `FirstRunViewModel` / `FirstRunState` (chúng còn chở bước thiết bị và bước giới thiệu). Chữ `DeviceTexts` không đổi.
- **C4:** một câu ở `installer/HuongDan.txt` dòng 3 và `Vietnamese.isl` (`ClaudePageText`); thêm: bước 2 của `HuongDan.txt` đổi theo màn hình giới thiệu (xem bảng).
- Ảnh mẫu UiSnapshot `04-lan-chay-dau` nay vẽ màn hình giới thiệu; ảnh Cài đặt có thêm mục Giới thiệu.

### Bảng "Lời văn mới chờ chủ dự án duyệt" (nguyên văn, phần B, C và các chốt)

| Chỗ | Cũ | Mới |
| --- | --- | --- |
| AgentTexts `StatusRetrying` | "Chưa nối được máy chủ Claude, đang thử lại (lần …)…" | "Chưa nối được máy chủ, đang thử lại (lần …)…" |
| AgentTexts `NoticeRetrying` | "Claude Code chưa nối được máy chủ Claude (mạng chậm, mất mạng hoặc máy chủ bận) và đang tự thử lại. Bấm Dừng nếu không muốn chờ." | "AIchatREVIT chưa nối được máy chủ (mạng chậm, mất mạng hoặc máy chủ bận) và đang tự thử lại. Bấm Dừng nếu không muốn chờ." |
| AgentTexts `NoticeStillWaiting` | "Claude Code đã N phút chưa gửi gì thêm. Có thể AIchatREVIT đang nghĩ lâu; …" | "AIchatREVIT đã N phút chưa gửi gì thêm. Có thể AIchatREVIT đang nghĩ lâu; …" |
| AgentTexts `NoticeMcpFailed` (dòng cũ "Claude Code chưa nối được với Revit (trạng thái: …). AIchatREVIT vẫn trả lời được …") | "Claude Code chưa nối được với Revit (trạng thái: …). AIchatREVIT vẫn trả lời được nhưng chưa thao tác được mô hình." | "AIchatREVIT chưa nối được với Revit (trạng thái: …). AIchatREVIT vẫn trả lời được nhưng chưa thao tác được mô hình." |
| AgentTexts `NoticeMcpMissing` | "Claude Code không nạp kết nối với Revit. AIchatREVIT vẫn trả lời được …" | "AIchatREVIT không nạp kết nối với Revit. AIchatREVIT vẫn trả lời được nhưng chưa thao tác được mô hình." |
| AgentTexts `ServerBusy` | "Máy chủ Claude đang quá tải hoặc gặp lỗi. Chờ vài phút rồi gửi lại câu hỏi." | "Máy chủ đang quá tải hoặc gặp lỗi. Chờ vài phút rồi gửi lại câu hỏi." |
| AgentTexts `Network` | "Không nối được máy chủ Claude. Kiểm tra mạng Internet …" | "Không nối được máy chủ. Kiểm tra mạng Internet (và proxy hay tường lửa của công ty nếu có) rồi gửi lại câu hỏi." |
| AgentTexts `ModelUnavailable` | "Mô hình Claude mà Claude Code chọn hiện không dùng được với tài khoản này. Thử lại sau, hoặc báo người hỗ trợ." | "Mô hình đang chọn hiện không dùng được với tài khoản này. Thử lại sau, hoặc báo người hỗ trợ." |
| AgentTexts `ModelUnavailableChosen` (cuối câu) | "… đổi Mô hình về \"Theo Claude Code\" rồi gửi lại câu hỏi." | "… đổi Mô hình về \"Theo mặc định\" rồi gửi lại câu hỏi." |
| AgentTexts `StartupTimeout` | "Claude Code không khởi động được sau X. Thử gửi lại; nếu vẫn lỗi, khởi động lại máy hoặc cài lại Claude Code." | "AIchatREVIT không khởi động được sau X. Thử gửi lại; nếu vẫn lỗi, khởi động lại máy hoặc cài lại Claude Code." |
| AgentTexts `AbnormalExit` | "Claude Code dừng bất thường (mã thoát N)…" | "AIchatREVIT dừng bất thường (mã thoát N)…" |
| AgentTexts `NoResult` | "Claude Code dừng mà không gửi câu trả lời. Thử gửi lại câu hỏi; …" | "AIchatREVIT dừng mà không gửi câu trả lời. Thử gửi lại câu hỏi; …" |
| AgentTexts `Failed` | "Claude Code báo lỗi: …" | "AIchatREVIT báo lỗi: …" |
| AgentTexts `CommandTimedOut` | "Lệnh … của Claude Code không trả lời sau X." | "Lệnh … của AIchatREVIT không trả lời sau X." |
| ChatTexts.CaiDat `SettingsFollowClaudeCode` | "Theo Claude Code" | "Theo mặc định" |
| ChatTexts.CaiDat `SettingsFollowModelDescription` | "AIchatREVIT không chọn gì: Claude Code dùng model mặc định của gói tài khoản bạn." | "AIchatREVIT không chọn gì: dùng model mặc định của gói tài khoản bạn." |
| ChatTexts.CaiDat `SettingsFollowEffortDescription` | "AIchatREVIT không chọn gì: Claude Code dùng mức suy nghĩ mặc định." | "AIchatREVIT không chọn gì: dùng mức suy nghĩ mặc định." |
| ChatTexts.CaiDat `SettingsModelLoading` | "Đang lấy danh sách model từ Claude Code…" | "Đang lấy danh sách model…" |
| Thẻ hỏi ảnh, một view (`ImageConsentTexts.Instruction`) | "AIchatREVIT muốn xem ảnh chụp view “…”." | "AIchatREVIT muốn xem ảnh của view «…» để phân tích. Cho phép gửi ảnh này?" |
| Thẻ hỏi ảnh, nhiều góc (số ảnh như cũ) | "AIchatREVIT muốn xem N ảnh chụp view “…”." | "AIchatREVIT muốn xem N ảnh của view «…» để phân tích. Cho phép gửi N ảnh này?" |
| Thẻ hỏi ảnh, phần chi tiết (`ImageConsentTexts.Content`) | "Ảnh (cạnh dài P điểm ảnh) sẽ được gửi tới Anthropic qua Claude Code, và Claude Code lưu một bản trên máy này tới khi nó tự dọn (mặc định 30 ngày). Ảnh có thể chứa tên dự án, ghi chú hay thông tin riêng trên view. Chọn “Không” thì không có gì được gửi." | "Ảnh (cạnh dài P điểm ảnh) có thể chứa tên dự án, ghi chú hay thông tin riêng trên view. Chọn “Không” thì không có gì được gửi." (nhiều góc: "N ảnh (mỗi ảnh cạnh dài P điểm ảnh) có thể chứa …"). Chỉ bỏ câu về Anthropic / Claude Code; giữ phần còn lại |
| B: lời dặn Claude (`RevitRules.Text`, tiếng Anh) | (chưa có) | "Identity: inside this add-in your name is AIchatREVIT. Refer to yourself as AIchatREVIT, the drawing assistant of this Revit add-in. Do not volunteer the names Claude or Anthropic. If the user asks directly whether you are Claude, or which AI model or company is behind you, do not deny anything and do not state anything false: simply say you are AIchatREVIT, the assistant of this add-in, without naming the underlying model or company." |
| C2: câu giới thiệu (`AddinInfo.Tagline`) | (chưa có) | "Trợ lý AI giúp bạn dựng và chỉnh mô hình Revit bằng lời nói tự nhiên." |
| C2: nhãn dòng liên hệ (`ChatTexts.GioiThieu.cs`) | (chưa có) | "Liên hệ: Mr. Truong"; "Zalo / số điện thoại: 0344644415"; "Trang web: …" và "Email: …" (ẩn khi trống); "Phiên bản đang cài: 26.12.3" |
| C2: nút màn hình giới thiệu | "Tôi đã hiểu và đồng ý" | "Bắt đầu" (gợi ý khi rê chuột: "Đóng màn hình giới thiệu và bắt đầu dùng khung chat. Xem lại trong Cài đặt, mục Giới thiệu.") |
| C2: tiêu đề mục Cài đặt | (chưa có) | "Giới thiệu" |
| C1: thẻ "Bắt đầu" | "① Đồng ý dữ liệu", "② Cài và đăng nhập Claude", "③ Thử một câu" | "① Cài và đăng nhập Claude", "② Thử một câu" |
| C4: `installer/HuongDan.txt` dòng 3 và `Vietnamese.isl` `ClaudePageText` | "AIchatREVIT chạy Claude Code đã cài trên máy bạn để trả lời và vẽ theo yêu cầu." | "Để dùng AIchatREVIT, máy cần cài Claude Code và đăng nhập tài khoản Claude trả phí." |
| `installer/HuongDan.txt` bước 2 (cần duyệt thêm, do bỏ màn hình đồng ý) | "Lần mở đầu tiên, khung chat hiện màn hình giới thiệu (add-in ghi gì trên máy, khi nào phải hỏi lại bạn): đọc rồi bấm \"Tôi đã hiểu và đồng ý\"; chưa đồng ý thì chưa gửi được tin nhắn." | "Lần mở đầu tiên, khung chat hiện màn hình giới thiệu AIchatREVIT: bấm \"Bắt đầu\" để vào khung chat (xem lại trong Cài đặt, mục Giới thiệu)." |
| Thẻ lời chào mỗi file | dòng "Cần hỗ trợ, liên hệ …." | bỏ dòng này (giữ câu chào, dòng phiên bản, câu "Đã có bản mới …. Liên hệ … để nhận bản cài.") |

### Bảng test đổi nội dung (trước kiểm gì / nay kiểm gì)

| Test | Trước | Nay |
| --- | --- | --- |
| `FirstRunTests` (cơ chế bước) | bước "dữ liệu và an toàn" thật | cùng cơ chế (nhớ, hỏi lại khi đổi phiên bản, file hỏng / sửa tay, lưu lỗi, nhiều bước) với một bước thử chung |
| `FirstRunTests.PrivacyWording_ChangesOnlyWithANewVersionNumber`, `Wording_CoversWhatThePlanRequires` | dấu vân tay và nội dung lời văn đồng ý dữ liệu | BỎ (lời văn không còn). Thay bằng `OldSettingsFile_WithTheRemovedPrivacyStep_…`, `IntroScreen_ShowsTheProductInfo_AndSaysNothingAboutData`, `IntroScreen_DoesNotBlockSending_…` |
| `FirstRunTests.ChatBeforeAccepting_SendsNothing_AndExplains` | chưa đồng ý thì không gửi gì (bản nào cũng vậy) | cơ chế chặn của `GuardedChatBackend` giữ nguyên (nay chỉ dùng ở bản có quản lý thiết bị) |
| `LvSauTestTests` | lời văn bản 3, khách bản 2 thấy lại một lần | file cũ (bản 2 / 3) đọc không lỗi, chỉ làm màn hình giới thiệu hiện đúng một lần; các mục chữ cũ không còn |
| `NcGop3Tests` (lịch sử, gợi ý, bảng khi chưa đồng ý), `SafetyAndSkillsTests` | chưa đồng ý lời văn thì không gửi gì | giữ nguyên ý, dùng bước dữ liệu thiết bị làm "bước chưa đồng ý" |
| `NghiemThuRig.PrivacyStep` | bước đồng ý dữ liệu | bước giới thiệu (cùng chữ ký hàm) |
| `Ux2BTests` (thẻ Bắt đầu) | dòng ① đồng ý dữ liệu đã xong | không còn dòng đó; kiểm không có chữ "Đồng ý dữ liệu" |
| `GreetingAndExpiryTests` | lời chào có dòng liên hệ | không có dòng "Cần hỗ trợ…"; số dòng giảm một; câu "Đã có bản mới" giữ liên hệ |
| `InstallerTests` | trang hướng dẫn nêu nút "Tôi đã hiểu và đồng ý", "chưa gửi được tin nhắn", "AIchatREVIT chạy Claude Code" | nêu nút "Bắt đầu"; không còn "chưa gửi được tin nhắn"; câu C4 mới |
| `LvGopTests.SingleView_…`, `Nc6ViewImageTests.ConsentTexts_…` | câu cũ; nội dung có "Anthropic" | câu mới nguyên văn (một view và nhiều góc); nội dung không có "Anthropic" / "Claude" |
| `UxAgentTests` (model chọn không dùng được) | chứa "Theo Claude Code" | chứa "Theo mặc định" |
| `ClaudeCodeBackendTests.LongSilence_…` | bắt đầu bằng "Claude Code đã" | bắt đầu bằng "AIchatREVIT đã" |
| `MGopBTests`, `Nc6WiringAndLogTests`, `PreviewWiringTests`, `SafetyBypassTests`, `DeviceAttackTests` (kiểm tĩnh) | chuỗi `() => firstRun.IsComplete` trong `SafetyServices.Guard` | chuỗi `CanSend` (cùng ý: cổng nằm đúng chỗ, đúng thứ tự) |
| Mới | | `AddinInfoTests` (7 test: dòng giới thiệu, trường trống ẩn, Sheet đè, không vào lời gửi Claude, mục Cài đặt, bản thử gửi được ngay); `AccountAndInstallationTests.Rules_StateTheAssistantName_…` và `Rules_FileSentToClaudeCode_HasTheIdentityLine` (có câu tự xưng, không có lời bảo chối) |

`RevitRules.Text` không có trần độ dài hay dấu vân tay; tên file quy tắc có mã nội dung nên cuộc trò chuyện cũ không nối lại được (đã nêu ở mục 5).

### Soát 74 câu phần A theo nguyên tắc "tránh lặp chữ AI, dùng add-in / máy chủ / mô hình" (CHỈ đề xuất, chưa sửa)

Câu hiện tại lặp "AIchatREVIT" trong một câu, đề xuất bỏ lần lặp (chờ duyệt):

| Câu hiện tại | Đề xuất |
| --- | --- |
| "AIchatREVIT vừa được cập nhật nên AIchatREVIT bắt đầu cuộc trò chuyện mới: các tin ở trên chỉ để xem lại, AIchatREVIT không nhớ." | "AIchatREVIT vừa được cập nhật nên cuộc trò chuyện mới được bắt đầu: các tin ở trên chỉ để xem lại, không còn được nhớ." |
| "AIchatREVIT không còn nhớ cuộc trò chuyện này: các tin ở trên chỉ để xem lại, AIchatREVIT bắt đầu cuộc trò chuyện mới ở tin kế tiếp." | "Cuộc trò chuyện này không còn được nhớ: các tin ở trên chỉ để xem lại, tin kế tiếp bắt đầu cuộc trò chuyện mới." |
| "Cuộc trò chuyện này đã lâu không dùng nên AIchatREVIT bắt đầu cuộc trò chuyện mới: các tin ở trên chỉ để xem lại, AIchatREVIT không nhớ." | "Cuộc trò chuyện này đã lâu không dùng nên cuộc trò chuyện mới được bắt đầu: các tin ở trên chỉ để xem lại, không còn được nhớ." |
| "Đang chờ AIchatREVIT trả lời…" / "AIchatREVIT đang dùng lệnh X…" (dòng trạng thái) | "Đang chờ trả lời…" / "Đang dùng lệnh X…" |
| "AIchatREVIT chưa nối được với Revit (trạng thái: …). AIchatREVIT vẫn trả lời được nhưng chưa thao tác được mô hình." | "AIchatREVIT chưa nối được với Revit (trạng thái: …). Vẫn trả lời được nhưng chưa thao tác được mô hình." |
| "AIchatREVIT không nạp kết nối với Revit. AIchatREVIT vẫn trả lời được nhưng chưa thao tác được mô hình." | "Chưa nạp được kết nối với Revit. Vẫn trả lời được nhưng chưa thao tác được mô hình." |
| "AIchatREVIT chưa mở được kết nối với Revit (lý do). AIchatREVIT vẫn trả lời được …" | "AIchatREVIT chưa mở được kết nối với Revit (lý do). Vẫn trả lời được …" |
| "AIchatREVIT đã N phút chưa gửi gì thêm. Có thể AIchatREVIT đang nghĩ lâu; bấm Dừng nếu không muốn chờ." | "Đã N phút chưa có gì thêm. Có thể đang xử lý lâu; bấm Dừng nếu không muốn chờ." |
| Thẻ xác nhận: "AIchatREVIT muốn thay đổi thêm N phần tử …; … Trong lượt chat này (từ tin nhắn bạn gửi tới khi AIchatREVIT trả lời xong) AIchatREVIT đã thay đổi M … Bạn có đồng ý cho AIchatREVIT làm tiếp không?" | "AIchatREVIT muốn thay đổi thêm N phần tử …; … Trong lượt chat này (từ tin nhắn bạn gửi tới khi trả lời xong) đã thay đổi M … Bạn có đồng ý làm tiếp không?" |
| "Đồng ý một lần là AIchatREVIT tạo mọi phần tử … Bạn có đồng ý cho AIchatREVIT dựng theo kế hoạch này không?" | "Đồng ý một lần là mọi phần tử … được tạo … Bạn có đồng ý dựng theo kế hoạch này không?" |
| "Revit chưa mở dự án nào nên AIchatREVIT chưa đọc hay vẽ được gì." / "… nên AIchatREVIT không sửa được mô hình." | "Revit chưa mở dự án nào nên chưa đọc hay vẽ được gì." / "… nên không sửa được mô hình." |
| "Kết nối giữa AIchatREVIT và Revit đã dừng, nên AIchatREVIT chưa thao tác được mô hình." | "Kết nối với Revit đã dừng, nên chưa thao tác được mô hình." |
| "AIchatREVIT không làm hoặc sẽ hỏi lại" (tiêu đề Trợ giúp) và "AIchatREVIT làm được" | "Không làm hoặc sẽ hỏi lại" và "Làm được gì" |
| "Mặc định AIchatREVIT không biết bạn đang chọn gì …", "Danh sách các lệnh AIchatREVIT đã gọi …", "Bật thì AIchatREVIT được dùng skill này." | "Mặc định add-in không biết …", "Danh sách các lệnh đã gọi …", "Bật thì skill này được dùng." |
| "Model là bộ não AIchatREVIT dùng để trả lời." | "Model là mô hình dùng để trả lời." |
| Các câu "Xem trước" ("AIchatREVIT chỉ kể sẽ làm gì …", "AIchatREVIT không định thay đổi gì …") | giữ một lần ở đầu câu, bỏ lần lặp trong cùng khối thẻ |

### DeviceTexts và các câu "Khác" (KHÔNG đổi; nguyên văn kèm đề xuất)

| Chỗ | Nguyên văn hiện tại | Đề xuất |
| --- | --- | --- |
| DeviceTexts `FirstRunParagraphs` đoạn 1 | "… lên Google Sheet riêng của chủ plugin (không phải Anthropic, không phải Autodesk)." | giữ (nói rõ không phải bên nào khác); nếu cần bớt tên riêng: "(không phải máy chủ của hãng nào khác)" |
| DeviceTexts đoạn 2 | "… các đời Revit có add-in, phiên bản add-in và số phiên bản Claude Code. Tên máy và tên tài khoản Windows thường có họ tên của bạn." | "… phiên bản add-in và phiên bản phần mềm trợ lý đang dùng." |
| DeviceTexts đoạn 3 | "Không gửi: nội dung chat, tài khoản / email / gói Claude, tên file hay đường dẫn dự án Revit, dữ liệu mô hình. Nội dung chat vẫn chỉ đi tới Anthropic qua Claude Code như đã nói ở bước trước." | "Không gửi: nội dung chat, tài khoản / email / gói đăng nhập, tên file hay đường dẫn dự án Revit, dữ liệu mô hình." (câu cuối "như đã nói ở bước trước" nay SAI vì bước trước đã bỏ: cần quyết cùng C3) |
| `EchoChatBackend.ModeDescription` | "Chế độ thử: trả lời giả, lặp lại câu bạn gõ (chưa nối Claude)" | "… (chưa nối bên trả lời thật)" |
| `RibbonSetup.cs` dòng 63 | "Mỗi tin nhắn, AIchatREVIT chạy Claude Code đã cài trên máy này để trả lời; bạn tự đăng nhập bằng tài khoản Claude của mình." | "Để dùng AIchatREVIT, máy cần cài Claude Code và đăng nhập tài khoản Claude trả phí." (cùng câu C4) |
| `SkillFileStore.cs` dòng 369 | "không xuất vào thư mục riêng của add-in hay của Claude Code; hãy chọn thư mục khác (vd Tài liệu)." | giữ (nói về thư mục của phần mềm khác) |
| `SkillImporter.cs` dòng 55 | "add-in không đọc thư mục .claude của Claude Code. Hãy chép skill ra thư mục khác rồi thêm." | giữ (tên thư mục thật) |
| UiSnapshot mô tả cảnh ảnh (`Program.cs`) | "Khung chat khi Claude đang chạy lệnh: …", "… Claude Code chưa đăng nhập: …", "Thẻ xác nhận đăng xuất Claude Code …" | không phải chữ khách thấy; đổi "Claude đang chạy lệnh" thành "trợ lý đang chạy lệnh" nếu muốn đồng bộ |

### C3: cách ít đụng nhất (chưa viết thêm gì ngoài việc giữ hành vi cũ)

Đã làm (không đổi hành vi bản có quản lý thiết bị): giữ danh sách bước của `FirstRunState` (thêm bước thiết bị sau bước giới thiệu khi `DeviceHost.Service.Config.IsConnected`), giữ `DeviceDataStepAccepted` / `MaySendAutomatically` và chặn gửi tin chỉ khi đã nối máy chủ (`SafetyServices.CanSend`). Phần còn phải quyết: (1) giữ bước thiết bị như hôm nay (nút "Tôi đồng ý" ở khung chat) — ít đụng nhất; (2) dựa hoàn toàn trang "Tôi đồng ý" của bộ cài và coi đã đồng ý khi cài; (3) gộp lời báo vào màn hình giới thiệu kèm nút riêng. Đoạn 3 của lời bước thiết bị nhắc "như đã nói ở bước trước" nay không còn đúng, cần sửa theo phương án.

## Tiến độ

Phần A xong. Phần B, C1, C2, C4 và các chốt 15/12/2026 xong (mục "Phần B, C…" ở trên); C3 chưa viết, chỉ giữ hành vi cũ cho bản có quản lý thiết bị. Test net10 4213/4213 đạt (gồm `ProjectNameTests`), `-p:AllTestFrameworks=true` biên dịch đạt (0 lỗi), build bốn đời (2024-2027) 0 lỗi 0 cảnh báo, UiSnapshot biên dịch đạt. Chưa chạy trên Revit thật, chưa thử với Claude Code thật (câu tự xưng), chưa biên dịch bộ cài (không có ISCC); CI chưa chạy.
