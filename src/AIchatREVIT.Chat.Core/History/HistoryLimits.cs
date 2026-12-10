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

        /// <summary>Lịch sử một file dự án tối đa ngần này byte trên đĩa (bỏ tin cũ nhất cho vừa). Số 34 của kế hoạch.</summary>
        public const int HistoryMaxFileBytes = 2 * 1024 * 1024;

        /// <summary>Giữ lịch sử của tối đa ngần này file dự án (bỏ file lâu không mở nhất). Số 35 của kế hoạch.</summary>
        public const int HistoryMaxProjects = 100;

        /// <summary>Lịch sử lưu mặc định (khách tắt được trong menu "Lịch sử"). Số 36 của kế hoạch, điểm Đ1.</summary>
        public const bool HistoryEnabledByDefault = true;

        public static TimeSpan KeepPeriod => TimeSpan.FromDays(HistoryKeepDays);

        // ---- Số kỹ thuật (khách không thấy, không cần duyệt) ----

        /// <summary>File lịch sử lớn hơn ngần này byte thì coi là hỏng, không đọc (gấp đôi giới hạn ghi, phòng đổi số về sau).</summary>
        internal const long MaxReadBytes = 2L * HistoryMaxFileBytes;

        /// <summary>File công tắc "Lưu lịch sử" đọc tối đa ngần này ký tự.</summary>
        internal const int MaxSettingsChars = 4 * 1024;

        /// <summary>Số lần thử ghi / đổi tên file khi file đang bị giữ (cửa sổ Revit khác, trình diệt virus).</summary>
        internal const int WriteAttempts = 3;

        /// <summary>Nghỉ giữa hai lần thử ghi.</summary>
        internal static readonly TimeSpan WriteRetryDelay = TimeSpan.FromMilliseconds(50);
    }
}
