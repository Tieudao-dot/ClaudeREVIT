using AIchatREVIT.Agent;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Chữ của bảng Cài đặt (đợt cải thiện UX, nhóm A): tài khoản, model, mức suy nghĩ, công tắc, dòng nhắc đăng nhập. Lời văn là
    /// đề xuất, chờ chủ dự án duyệt (bảng "Lời văn chờ duyệt" của docs/ban-giao/ux-giao-dien.md).
    /// </summary>
    public static partial class ChatTexts
    {
        public const string SettingsButton = "Cài đặt";
        public const string SettingsButtonToolTip = "Mở Cài đặt: tài khoản, model, mức suy nghĩ, lưu lịch sử.";

        public const string SettingsAccountHeader = "Tài khoản";
        public const string SettingsModelHeader = "Model";
        public const string SettingsEffortHeader = "Mức suy nghĩ";
        public const string SettingsOptionsHeader = "Tuỳ chọn";

        public const string SettingsModelIntro = "Model là bộ não Claude dùng để trả lời. Đổi có hiệu lực từ câu hỏi kế tiếp.";
        public const string SettingsEffortIntro = "Mức suy nghĩ quyết định Claude cân nhắc kỹ tới đâu trước khi trả lời. Đổi có hiệu lực từ câu hỏi kế tiếp.";

        public const string SettingsFollowClaudeCode = "Theo Claude Code";
        public const string SettingsFollowModelDescription = "AIchatREVIT không chọn gì: Claude Code dùng model mặc định của gói tài khoản bạn.";
        public const string SettingsFollowEffortDescription = "AIchatREVIT không chọn gì: Claude Code dùng mức suy nghĩ mặc định.";
        public const string SettingsModelLoading = "Đang lấy danh sách model từ Claude Code…";
        public const string SettingsCustomModelDescription = "Model bạn đã chọn trước đó; không có trong danh sách hiện tại.";

        public const string EffortLowName = "Thấp";
        public const string EffortLowDescription = "Trả lời nhanh, ít cân nhắc; hợp yêu cầu đơn giản.";
        public const string EffortMediumName = "Vừa";
        public const string EffortMediumDescription = "Cân bằng giữa tốc độ và độ kỹ; hợp phần lớn việc hằng ngày.";
        public const string EffortHighName = "Cao";
        public const string EffortHighDescription = "Cân nhắc kỹ hơn, hợp yêu cầu nhiều bước; chậm hơn và tốn hạn mức hơn.";

        public const string SettingsHistoryToggle = "Lưu lịch sử trò chuyện";
        public const string SettingsHistoryToggleToolTip = "Ghi cuộc trò chuyện của từng file dự án vào máy này, để mở lại Revit vẫn thấy và Claude nhớ tiếp.";
        public const string SettingsHistoryOn = "Đang bật";
        public const string SettingsHistoryOff = "Đang tắt";

        public const string SettingsInstallCommandLabel = "Cài tay: mở PowerShell, dán lệnh này rồi Enter.";
        public const string SettingsCopyInstallCommand = "Chép lệnh cài";
        public const string SettingsCopyInstallCommandToolTip = "Chép lệnh cài Claude Code vào bộ nhớ tạm để bạn tự dán vào PowerShell.";
        public const string SettingsCopied = "Đã chép lệnh.";
        public const string SettingsSaveFailed = "Không lưu được lựa chọn vào máy (thư mục cài đặt bị khoá?). Lựa chọn vẫn dùng đến khi đóng Revit.";
        public const string SettingsNoAccount = "Khung chat đang ở chế độ thử, không có tài khoản Claude Code.";
        public const string SettingsClose = "Đóng";

        public const string AccountPlanNotUsableLine = "Gói tài khoản này chưa dùng được: cần gói Pro, Max hoặc Ultra. Bấm Đăng xuất để đổi sang tài khoản khác.";

        // Dòng nhắc ở đầu khung chat khi chưa đăng nhập / chưa cài / gói không dùng được.
        public const string NagNotInstalled = "Chưa cài Claude Code trên máy. Bấm Đăng nhập: AIchatREVIT sẽ cài giúp rồi mở trang đăng nhập.";
        public const string NagLoggedOut = "Bạn chưa đăng nhập Claude. Bấm Đăng nhập để bắt đầu.";
        public const string NagPlanNotUsable = "Gói tài khoản Claude này chưa dùng được: cần gói Pro, Max hoặc Ultra.";
        public const string NagOpenSettings = "Mở Cài đặt";
        public const string NagOpenSettingsToolTip = "Mở Cài đặt để Đăng xuất và đổi sang tài khoản khác.";

        public const string LoginPasteCodeNotice =
            "Một cửa sổ lệnh vừa mở. Nếu trang đăng nhập trên trình duyệt hiện một mã, dán mã đó vào cửa sổ lệnh rồi bấm Enter.";

        /// <summary>Dòng "Gói: Pro" cho phần Tài khoản; rỗng khi chưa biết.</summary>
        public static string SettingsPlanLine(AccountPlan plan)
        {
            string name = AgentTexts.PlanName(plan);
            return name.Length == 0 ? string.Empty : "Gói tài khoản: " + name;
        }
    }
}
