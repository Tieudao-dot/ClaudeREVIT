namespace ClaudeREVIT.Chat
{
    /// <summary>
    /// Mọi chữ tiếng Việt khung chat hiện cho người dùng (trừ chữ do bên trả lời gửi về). Sửa lời văn ở đây.
    /// </summary>
    public static class ChatTexts
    {
        public const string PaneTitle = "ClaudeREVIT";

        public const string RoleUser = "Bạn";
        public const string RoleAssistant = "Trợ lý";
        public const string RoleSystem = "Hệ thống";

        public const string Send = "Gửi";
        public const string Stop = "Dừng";
        public const string SendToolTip = "Gửi tin nhắn (Enter). Shift+Enter để xuống dòng.";
        public const string StopToolTip = "Dừng câu trả lời đang chạy.";

        public const string InputPlaceholder = "Nhập yêu cầu… (Enter để gửi, Shift+Enter để xuống dòng)";

        public const string NewConversation = "Cuộc trò chuyện mới";
        public const string NewConversationToolTip = "Xoá các tin nhắn đang hiện và bắt đầu cuộc trò chuyện mới.";

        public const string Copy = "Chép";
        public const string CopyToolTip = "Chép nội dung tin nhắn này.";

        public const string StreamingPlaceholder = "…";

        public const string StatusReady = "Sẵn sàng";
        public const string StatusRunning = "Đang trả lời…";
        public const string StatusStopped = "Đã dừng";
        public const string StatusError = "Có lỗi, xem tin hệ thống";

        public const string NoticeStopped = "Đã dừng theo yêu cầu.";
        public const string NoticeStoppedEmpty = "Đã dừng trước khi có câu trả lời.";
        public const string NoticeErrorPrefix = "Lỗi: ";
        public const string NoticeUnexpectedError = "Có lỗi không mong muốn khi trả lời. Hãy thử lại; nếu vẫn lỗi, chụp màn hình gửi người hỗ trợ. Chi tiết: ";

        // Mục "Skill vẽ": chỉ chừa chỗ, tính năng làm ở giai đoạn 5.
        public const string SkillsHeader = "Skill vẽ";
        public const string SkillsToolTip = "Danh sách skill vẽ (sắp có).";
        public const string SkillsPlaceholder = "Skill vẽ sẽ có ở bản sau: tại đây bạn xem danh sách skill, thêm skill có sẵn hoặc tạo skill mới để Claude vẽ theo.";

        public const string PaneLoadFailed = "Khung chat không mở được. Hãy chụp màn hình này gửi người hỗ trợ.";
    }
}
