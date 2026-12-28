using System;

namespace AIchatREVIT.Chat.History
{
    /// <summary>
    /// Con số của lịch sử trò chuyện theo từng file dự án (đợt N7). Số khách gặp là số đề xuất, chờ chủ dự án duyệt (mục 6 của
    /// docs/nang-cap/ke-hoach.md, dòng 32–36; bảng "Con số chờ chủ dự án duyệt" của docs/ban-giao/nc7.md). Đổi số ở đây.
    /// </summary>
    public static class HistoryLimits
    {
        /// <summary>Mỗi file dự án giữ ngần này tin gần nhất (bỏ tin cũ nhất). Số 32 của kế hoạch.</summary>
        public const int HistoryMaxMessages = 200;

        /// <summary>
        /// Lịch sử không mở quá ngần này ngày thì tự xoá; phiên Claude cũ hơn ngần này cũng không nối lại (Claude Code tự xoá bản
        /// ghi phiên sau <c>cleanupPeriodDays</c>, mặc định 30 ngày). Số 33 của kế hoạch.
        /// </summary>
        public const int HistoryKeepDays = 30;

        /// <summary>Lịch sử một file dự án tối đa ngần này byte trên đĩa (bỏ tin cũ nhất cho vừa). Số 34 của kế hoạch, nới từ 2 MB lên 8 MB theo chủ dự án 15/12/2026 (đợt UX 2, đợt C).</summary>
        public const int HistoryMaxFileBytes = 8 * 1024 * 1024;

        /// <summary>Giữ lịch sử của tối đa ngần này file dự án (bỏ file lâu không mở nhất). Số 35 của kế hoạch.</summary>
        public const int HistoryMaxProjects = 100;

        /// <summary>Lịch sử lưu mặc định (khách tắt được trong menu "Lịch sử"). Số 36 của kế hoạch, điểm Đ1.</summary>
        public const bool HistoryEnabledByDefault = true;

        /// <summary>
        /// Đợt UX 2, đợt C (U16): mỗi file dự án giữ ngần này cuộc trò chuyện (cuộc đang mở và các cuộc cất đi). Chỉ lúc khách gửi tin đầu của cuộc mới
        /// mà số cuộc cất đã đủ thì bỏ tối đa một cuộc cũ nhất; gộp (Save As, file bận) có thể làm dư và mức dư được giữ. Mỗi cuộc tối đa
        /// <see cref="HistoryMaxMessages"/> tin. Số đã được chủ dự án duyệt 15/12/2026 (20). File vẫn tối đa <see cref="HistoryMaxFileBytes"/>
        /// byte cho cả file: quá thì bỏ cuộc cất cũ nhất trước.
        /// </summary>
        public const int MaxConversationsPerFile = 20;

        /// <summary>
        /// Tên cuộc trò chuyện dài tối đa ngần này ký tự, cả tên tự đặt từ câu đầu của khách lẫn tên khách tự đổi (chủ dự án chốt 15/12/2026: 60).
        /// Tên tự đặt dài hơn thì cắt và thêm dấu "…".
        /// </summary>
        public const int TitleMaxChars = 60;

        /// <summary>File lịch sử đang bận thì thử đọc ngần này lần (chủ dự án chốt 22/12/2026).</summary>
        public const int ReadAttempts = 5;

        /// <summary>Nghỉ giữa hai lần thử đọc, mili giây (chủ dự án chốt 22/12/2026): Revit khựng thêm tối đa khoảng 0,2 giây.</summary>
        public const int ReadRetryDelayMilliseconds = 50;

        /// <summary>Bản giữ lại của file lịch sử hỏng tự xoá sau ngần này ngày (chủ dự án chốt 22/12/2026).</summary>
        public const int DamagedKeepDays = 30;

        /// <summary>Số bản giữ lại file hỏng của mỗi file dự án (chủ dự án chốt 22/12/2026); tên file <c>.json.hong</c> chỉ chứa được một.</summary>
        public const int DamagedCopiesPerProject = 1;

        public static TimeSpan ReadRetryDelay => TimeSpan.FromMilliseconds(ReadRetryDelayMilliseconds);

        /// <summary>Chữ tìm kiếm dài tối đa ngần này ký tự (số kỹ thuật).</summary>
        internal const int SearchMaxChars = 100;

        public static TimeSpan KeepPeriod => TimeSpan.FromDays(HistoryKeepDays);

        // ---- Số kỹ thuật (khách không thấy, không cần duyệt) ----

        /// <summary>File lịch sử lớn hơn ngần này byte thì coi là hỏng, không đọc (gấp đôi giới hạn ghi, phòng đổi số về sau; 16 MB).</summary>
        internal const long MaxReadBytes = 2L * HistoryMaxFileBytes;

        /// <summary>File công tắc "Lưu lịch sử" đọc tối đa ngần này ký tự.</summary>
        internal const int MaxSettingsChars = 4 * 1024;

        /// <summary>Nhớ tối đa ngần này file hỏng đã báo (mỗi file lịch sử một mục), bằng số file lịch sử được giữ.</summary>
        internal const int MaxDamagedNotices = HistoryMaxProjects;

        /// <summary>File nhớ câu đã báo đọc tối đa ngần này byte.</summary>
        internal const int MaxNoticeFileBytes = 32 * 1024;

        /// <summary>Số lần thử ghi / đổi tên file khi file đang bị giữ (cửa sổ Revit khác, trình diệt virus).</summary>
        internal const int WriteAttempts = 3;

        /// <summary>Nghỉ giữa hai lần thử ghi.</summary>
        internal static readonly TimeSpan WriteRetryDelay = TimeSpan.FromMilliseconds(50);
    }
}
