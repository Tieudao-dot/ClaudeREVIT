using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Chữ của đợt UX 2, đợt C (U12 nút "Tiếp tục việc dở", U16 nhiều cuộc trò chuyện mỗi file). Mọi câu ở đây là lời văn mới chờ chủ dự án duyệt
    /// (bảng trong <c>docs/ban-giao/ux2-c.md</c>).
    /// </summary>
    public static partial class ChatTexts
    {
        // ---------------- U12: hết hạn mức, Tiếp tục việc dở ----------------

        public const string ContinueCardText = "AIchatREVIT dừng giữa chừng vì hết hạn mức. Khi hạn mức làm mới, bấm nút này để AIchatREVIT làm tiếp việc đang dở.";

        public const string ContinueButton = "Tiếp tục việc dở";

        public const string ContinueButtonToolTip = "Gửi lại câu \"Hãy tiếp tục việc vừa dang dở.\" vào cùng cuộc trò chuyện.";

        public const string ContinueDismiss = "Để sau";

        /// <summary>Câu gửi Claude khi khách bấm "Tiếp tục việc dở" (cố định, không lấy chữ từ đâu khác).</summary>
        public const string ContinueMessage = "Hãy tiếp tục việc vừa dang dở.";

        // ---------------- U10 (bổ sung đợt C): nút "Mẫu câu" ở thanh trên ----------------

        public const string PromptLibraryButton = "Mẫu câu";

        public const string PromptLibraryButtonToolTip = "Mở các câu mẫu có chỗ trống và \"Câu của tôi\", bất cứ lúc nào.";

        public const string PromptLibraryEmpty = "Chưa có câu mẫu nào cho file này, và chưa có câu nào được lưu. Bấm dấu ☆ trên câu đã gửi để lưu vào \"Câu của tôi\".";

        // ---------------- U16: nhiều cuộc trò chuyện mỗi file ----------------

        public const string ConversationsMenuItem = "Các cuộc trò chuyện của file này…";

        public const string ConversationsMenuItemToolTip = "Xem, mở lại, tìm, xuất ra file hoặc xoá từng cuộc trò chuyện của file dự án đang mở.";

        public const string ConversationsTitle = "Các cuộc trò chuyện của file này";

        public const string ConversationsPanelName = "Các cuộc trò chuyện của file này";

        public const string ConversationsClose = "Đóng";

        public const string ConversationsCloseToolTip = "Đóng danh sách các cuộc trò chuyện.";

        public const string ConversationsSearchLabel = "Tìm theo chữ";

        public const string ConversationsSearchToolTip = "Gõ chữ cần tìm trong tên và nội dung các cuộc trò chuyện của file này.";

        public const string ConversationsEmpty = "Chưa có cuộc trò chuyện nào được lưu cho file này.";

        public const string ConversationsNothingFound = "Không có cuộc trò chuyện nào có chữ này.";

        public const string ConversationsNotSaved =
            "Lịch sử không được lưu lúc này (đang tắt, hoặc file chưa lưu). Các cuộc trò chuyện bên dưới chỉ giữ tới khi đóng file.";

        public const string ConversationCurrentTag = "đang mở";

        public static string ConversationLine(string title, string date, int messages, bool current) =>
            title + " — " + date + " — " + messages.ToString(CultureInfo.InvariantCulture) + " tin" + (current ? " (" + ConversationCurrentTag + ")" : string.Empty);

        public const string ConversationOpen = "Mở lại";

        public const string ConversationOpenToolTip = "Đưa cuộc trò chuyện này lên khung chat. Cuộc đang mở được cất vào danh sách.";

        public const string ConversationExport = "Xuất";

        public const string ConversationExportToolTip = "Lưu cuộc trò chuyện này thành file .md hoặc .txt (bạn chọn nơi lưu).";

        public const string ConversationDelete = "Xoá";

        public const string ConversationDeleteToolTip = "Xoá cuộc trò chuyện này khỏi máy.";

        public const string ConversationDeleteTitle = "Xoá cuộc trò chuyện";

        public const string ConversationDeleteMessage = "Xoá cuộc trò chuyện này khỏi máy? Không lấy lại được. Mô hình Revit không đổi.";

        public const string ConversationRename = "Đổi tên";

        public const string ConversationRenameToolTip = "Đặt tên khác cho cuộc trò chuyện này (tối đa 60 ký tự). Để trống thì giữ tên cũ.";

        public const string ConversationRenameDisabledToolTip = "Lưu file Revit hoặc bật lịch sử để đổi tên";

        public const string ConversationRenameOk = "Lưu tên";

        public const string ConversationRenameCancel = "Bỏ";

        public const string ConversationRenameBoxName = "Tên cuộc trò chuyện";

        public static string ConversationRenamed(string title) => "Đã đổi tên thành \"" + title + "\".";

        public const string ConversationUntitled = "Cuộc trò chuyện";

        public static string ConversationOpened(string title) => "Đã mở lại cuộc trò chuyện \"" + title + "\".";

        public const string ConversationNotRemembered =
            "AIchatREVIT không còn nhớ cuộc trò chuyện này: các tin ở trên chỉ để xem lại, AIchatREVIT bắt đầu cuộc trò chuyện mới ở tin kế tiếp.";

        public const string ConversationFull =
            "Mỗi file giữ tối đa 20 cuộc trò chuyện: cuộc cũ nhất trong danh sách đã bị bỏ để nhường chỗ.";

        public const string ExportSaveTitle = "Lưu cuộc trò chuyện";

        public const string ExportSaveFilter = "Markdown (*.md)|*.md|Chữ thường (*.txt)|*.txt";

        public static string ExportSuggestedName(string stamp) => "AIchatREVIT-" + stamp;

        public static string ExportDone(string fileName) => "Đã lưu cuộc trò chuyện vào \"" + fileName + "\".";

        public const string ExportFailed = "Không lưu được file (không có quyền ghi hoặc ổ đĩa lỗi). Thử chọn nơi khác.";

        public const string ExportUnavailable = "Chưa xuất được lúc này (khung chat chưa gắn hộp lưu file).";

        public const string ExportHeaderConversation = "Cuộc trò chuyện với AIchatREVIT";

        public const string ExportRoleUser = "Bạn";

        public const string ExportRoleAssistant = "AIchatREVIT";

        public const string ExportRoleSystem = "Thông báo";

        public static string ExportDate(string date) => "Ngày: " + date;
    }
}
