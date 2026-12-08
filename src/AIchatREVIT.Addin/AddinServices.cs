using System;
using AIchatREVIT.Chat.Theming;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Những thứ add-in tạo lúc Revit khởi động và các lệnh trên ribbon cần dùng lại. Chỉ đọc / ghi trên luồng chính
    /// của Revit.
    /// </summary>
    internal static class AddinServices
    {
        /// <summary>Bộ màu hiện tại (luôn có; mặc định sáng nếu không đọc được Revit).</summary>
        public static ThemeState Theme { get; set; } = new ThemeState();

        /// <summary>Khung chat đã đăng ký; null nếu đăng ký lỗi.</summary>
        public static ChatPaneHost? ChatPane { get; set; }

        /// <summary>Lỗi khi đăng ký khung chat lúc khởi động (nếu có).</summary>
        public static Exception? ChatPaneError { get; set; }
    }
}
