namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Mọi chữ tiếng Việt khung chat hiện cho người dùng (trừ chữ do bên trả lời gửi về). Sửa lời văn ở đây.
    /// </summary>
    public static partial class ChatTexts
    {
        public const string PaneTitle = "AIchatREVIT";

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

        // Mục "Skill vẽ" (giai đoạn 5; chữ chi tiết ở SkillTexts.cs).
        public const string SkillsHeader = "Skill vẽ";
        public const string SkillsToolTip = "Mở danh sách skill vẽ: bật / tắt, thêm, tạo, sửa, xuất skill để AIchatREVIT vẽ theo.";
        public const string SkillsPlaceholder = "Skill vẽ chưa dùng được trong phiên Revit này: add-in không mở được thư mục skill trên máy. Khung chat vẫn dùng bình thường; khởi động lại Revit để thử lại.";

        // Dòng tài khoản (giai đoạn 2). Chữ trạng thái tài khoản do phần nối Claude Code gửi lên (AgentTexts).
        public const string Login = "Đăng nhập";
        public const string LoginToolTip = "Mở cửa sổ đăng nhập của Claude Code. Cần tài khoản Claude trả phí (Pro, Max…).";
        public const string Logout = "Đăng xuất";
        public const string LogoutToolTip = "Đăng xuất Claude Code trên máy này.";
        public const string RefreshAccount = "Kiểm lại";
        public const string RefreshAccountToolTip = "Tìm lại Claude Code trên máy và kiểm lại trạng thái đăng nhập.";

        public const string LogoutConfirmTitle = "Đăng xuất Claude Code";
        public const string LogoutConfirmMessage =
            "AIchatREVIT dùng chung đăng nhập với Claude Code trên máy này. Đăng xuất ở đây là đăng xuất Claude Code trên cả máy, "
            + "kể cả khi bạn dùng Claude Code ngoài Revit. Muốn dùng lại, bạn phải đăng nhập lại.\n\nBạn vẫn muốn đăng xuất?";
        public const string LogoutConfirmButton = "Đăng xuất";
        public const string CancelButton = "Huỷ";

        public static string StatusReadyWith(string summary) => string.IsNullOrEmpty(summary) ? StatusReady : StatusReady + " · " + summary;

        // Thông tin phiên bản (cửa sổ Giới thiệu cũ đã bỏ; nay nằm trong Cài đặt > Kiểm tra hệ thống, bước gộp LV1).
        public const string AboutHeader = "Thông tin phiên bản";
        public const string AboutIntro =
            "Số phiên bản add-in, đời Revit, thư mục add-in và tình trạng quản lý thiết bị, để kiểm add-in đã nạp đúng đời Revit. "
            + "Bôi đen được; bấm Chép thông tin rồi gửi cho người hỗ trợ khi cần.";
        public const string AboutCopy = "Chép thông tin";
        public const string AboutCopied = "Đã chép thông tin.";
        public const string AboutUnavailable = "Không đọc được thông tin phiên bản.";

        public const string PaneLoadFailed = "Khung chat không mở được. Hãy chụp màn hình này gửi người hỗ trợ.";
    }
}
