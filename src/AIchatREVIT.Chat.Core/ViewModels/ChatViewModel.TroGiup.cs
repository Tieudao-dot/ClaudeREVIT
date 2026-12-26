using System;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Đợt UX 2, đợt A: bảng Trợ giúp (U6) và phím tắt (U13) của khung chat. Không gửi gì cho Claude và không đụng cổng an toàn: bảng chỉ là chữ
    /// tĩnh, phím tắt chỉ làm thay các nút Dừng, Cuộc trò chuyện mới, Làm lại câu trước.
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private HelpViewModel? _help;

        /// <summary>Bảng Trợ giúp (nút "?" ở đầu khung chat, hoặc gõ /giup / ? rồi Gửi).</summary>
        public HelpViewModel Help => _help ?? CreateHelp();

        private HelpViewModel CreateHelp()
        {
            _help = new HelpViewModel(FillInputFromHelp, RequestQuickStart) { PointsToQuickStart = ShowQuickStart };
            _help.ShowProjectLine(ProjectFeatureAvailable);
            _help.PropertyChanged += OnHelpPanelChanged; // đợt UX 3 (ý 3)
            return _help;
        }

        private void FillInputFromHelp(string text)
        {
            if (!_disposed && !IsInputLocked)
            {
                InputText = text; // chỉ điền; khách đọc, sửa rồi tự bấm Gửi
            }
        }

        /// <summary>
        /// Gõ <c>/giup</c> hay <c>?</c> ở ô nhập rồi Gửi: mở bảng Trợ giúp, xoá ô nhập, KHÔNG gửi gì cho Claude. Trả true nếu đã xử lý.
        /// Gọi sau khi đã kiểm thẻ xác nhận / hoàn tác (như tin thường).
        /// </summary>
        private bool TryOpenHelpFromInput()
        {
            if (_disposed || !HelpViewModel.IsHelpCommand(InputText))
            {
                return false;
            }

            InputText = string.Empty;
            Help.IsOpen = true;
            return true;
        }

        /// <summary>
        /// Phím tắt của khung chat (<see cref="ChatShortcuts"/>): Esc Dừng, mũi tên lên gọi lại câu trước, Ctrl+Shift+N cuộc trò chuyện mới.
        /// Trả true nếu phím đã được dùng (giao diện đánh dấu đã xử lý).
        /// </summary>
        public bool HandleShortcut(ChatShortcutKey key, bool shift, bool control, bool alt, bool inputFocused, bool suggestionOpen)
        {
            if (_disposed)
            {
                return false;
            }

            bool panelOpen = Settings.IsOpen || Help.IsOpen || (_history?.IsListOpen ?? false) || (ProjectPanel?.IsOpen ?? false);
            if (key == ChatShortcutKey.Escape && !shift && !control && !alt && !IsApprovalPending && !suggestionOpen && panelOpen)
            {
                // Đợt UX 2, đợt B: Esc khi Cài đặt hay Trợ giúp đang mở chỉ đóng bảng đó, không Dừng việc đang chạy.
                Settings.IsOpen = false;
                Help.IsOpen = false;
                _history?.CloseList(); // đợt UX 2, đợt C (U16)
                if (ProjectPanel != null)
                {
                    ProjectPanel.IsOpen = false; // TM4: Esc chỉ đóng bảng Dự án
                }

                return true;
            }

            ChatShortcutAction action = ChatShortcuts.Decide(key, shift, control, alt, inputFocused, string.IsNullOrEmpty(InputText),
                IsRunning, IsApprovalPending, suggestionOpen, panelOpen);
            switch (action)
            {
                case ChatShortcutAction.StopTurn:
                    Stop();
                    return true;

                case ChatShortcutAction.RecallLast:
                    if (!CanRedoLast)
                    {
                        return false;
                    }

                    RedoLast();
                    return true;

                case ChatShortcutAction.NewConversation:
                    NewConversationFromKeyboard();
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>
        /// Ctrl+Shift+N. Đang chạy thì hỏi bằng thẻ trước vì việc đang dở sẽ dừng (nút "Cuộc trò chuyện mới" bấm bằng chuột không hỏi: bấm chuột
        /// là chủ ý rõ hơn). Không hỏi được (không có nơi hiện thẻ, còn thẻ khác đang mở) thì không làm gì.
        /// </summary>
        internal void NewConversationFromKeyboard() => NewConversationAsked();

        /// <summary>Nút "Cuộc trò chuyện mới" và Ctrl+Shift+N (chủ dự án chốt 15/12/2026): đang chạy dở thì hỏi lại bằng thẻ trong khung chat.</summary>
        private void NewConversationAsked()
        {
            if (IsUndoWorking)
            {
                return;
            }

            if (IsRunning)
            {
                // Nhớ trước khi hỏi: thẻ còn mở thì lượt vẫn xong được, khung chat đổi file, khách mở cuộc khác.
                (int Changes, string? Code)? asked = _history?.ScreenMark;
                if (_prompts == null
                    || !_prompts.Confirm(ChatTexts.NewConversationRunningTitle, ChatTexts.NewConversationRunningMessage,
                        ChatTexts.NewConversationRunningConfirm, ChatTexts.CancelButton)
                    || !Equals(asked, _history?.ScreenMark))
                {
                    return; // đã sang cuộc khác: cuộc đang hiện không phải cuộc khách đã đồng ý bỏ (chưa có câu báo được duyệt)
                }
            }

            NewConversation();
        }
    }
}
