namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Phím khung chat quan tâm (đợt UX 2, U13). Giao diện đổi phím WPF sang giá trị này; luật nằm ở <see cref="ChatShortcuts"/> để test không cần WPF.</summary>
    public enum ChatShortcutKey
    {
        Other,
        Escape,
        Up,
        N,
    }

    /// <summary>Phím tắt làm gì.</summary>
    public enum ChatShortcutAction
    {
        /// <summary>Để khung chat xử lý như thường.</summary>
        None,

        /// <summary>Esc: Dừng lượt đang chạy.</summary>
        StopTurn,

        /// <summary>Mũi tên lên ở ô nhập trống: gọi lại câu trước để sửa.</summary>
        RecallLast,

        /// <summary>Ctrl+Shift+N: cuộc trò chuyện mới (đang chạy thì hỏi trước).</summary>
        NewConversation,
    }

    /// <summary>
    /// Luật phím tắt của khung chat (đợt UX 2, U13). Chỉ có hiệu lực khi con trỏ bàn phím đang ở trong khung chat; add-in không gán phím toàn
    /// cục của Revit. Phím chỉ làm việc khách vẫn làm được bằng nút (Dừng, Cuộc trò chuyện mới, Làm lại câu trước): không đường tắt nào vào
    /// cổng an toàn, thẻ xác nhận hay Claude.
    /// </summary>
    public static class ChatShortcuts
    {
        /// <param name="key">Phím vừa bấm.</param>
        /// <param name="shift">Shift đang giữ.</param>
        /// <param name="control">Ctrl đang giữ.</param>
        /// <param name="alt">Alt đang giữ.</param>
        /// <param name="inputFocused">Con trỏ đang ở ô nhập.</param>
        /// <param name="inputEmpty">Ô nhập đang trống.</param>
        /// <param name="isRunning">Claude đang làm một lượt.</param>
        /// <param name="isApprovalPending">Còn thẻ xác nhận đang mở (Esc khi đó là "Không" của thẻ, không phải Dừng).</param>
        /// <param name="suggestionOpen">Gợi ý skill đang mở (Esc khi đó đóng gợi ý).</param>
        /// <param name="panelOpen">Bảng Cài đặt hoặc Trợ giúp đang mở (Esc khi đó chỉ đóng bảng, không Dừng; chủ dự án chốt 15/12/2026).</param>
        public static ChatShortcutAction Decide(ChatShortcutKey key, bool shift, bool control, bool alt, bool inputFocused, bool inputEmpty,
            bool isRunning, bool isApprovalPending, bool suggestionOpen, bool panelOpen = false)
        {
            bool noModifiers = !shift && !control && !alt;
            switch (key)
            {
                case ChatShortcutKey.Escape:
                    return noModifiers && isRunning && !isApprovalPending && !suggestionOpen && !panelOpen ? ChatShortcutAction.StopTurn : ChatShortcutAction.None;

                case ChatShortcutKey.Up:
                    return noModifiers && inputFocused && inputEmpty && !isRunning && !isApprovalPending && !suggestionOpen
                        ? ChatShortcutAction.RecallLast
                        : ChatShortcutAction.None;

                case ChatShortcutKey.N:
                    return control && shift && !alt ? ChatShortcutAction.NewConversation : ChatShortcutAction.None;

                default:
                    return ChatShortcutAction.None;
            }
        }
    }
}
