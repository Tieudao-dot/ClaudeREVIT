namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Phím trong ô nhập làm gì.</summary>
    public enum ChatInputKeyAction
    {
        /// <summary>Để ô nhập tự xử lý (gõ chữ, Shift+Enter xuống dòng).</summary>
        None,

        /// <summary>Gửi tin (nếu gửi được) và không chèn dòng mới.</summary>
        Submit,
    }

    /// <summary>Luật phím của ô nhập: Enter gửi, Shift+Enter xuống dòng.</summary>
    public static class ChatInputKeys
    {
        public static ChatInputKeyAction Decide(bool isEnter, bool shift, bool control, bool alt)
        {
            if (!isEnter || shift)
            {
                return ChatInputKeyAction.None;
            }

            // Ctrl+Enter, Alt+Enter cũng coi là gửi: không chèn dòng mới ngoài ý muốn.
            return ChatInputKeyAction.Submit;
        }
    }
}
