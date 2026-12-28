namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Feedback cụm 1 (F1, F3, 22/12/2026): chữ của cửa sổ thẻ, dòng nhắc trong khung chat, cửa sổ báo cáo và công tắc tiếng báo.
    /// Chủ dự án đã duyệt ("Dùng bộ này"). Nút đóng của câu hỏi và cửa sổ báo cáo dùng cùng chữ "Đóng".
    /// </summary>
    public static partial class ChatTexts
    {
        /// <summary>Tiêu đề cửa sổ thẻ.</summary>
        public const string CardWindowTitle = "AIchatREVIT cần bạn trả lời";

        public const string WaitingReminder = "Đang chờ bạn trả lời ở cửa sổ riêng.";

        public const string OpenCardWindow = "Mở cửa sổ";

        public const string ChoiceReportTitle = "Những điều mình đã tự chọn";

        public const string WindowClose = "Đóng";

        public const string ShowChoicesAgain = "Xem lại lựa chọn";

        public const string SettingsAnswerSound = "Tiếng báo khi chờ trả lời";

        /// <summary>Lời mới, chờ duyệt.</summary>
        public const string CardWindowFailed = "Mình không mở được cửa sổ hỏi, nên câu hỏi đang chờ được tính là \"Không\".";
    }
}
