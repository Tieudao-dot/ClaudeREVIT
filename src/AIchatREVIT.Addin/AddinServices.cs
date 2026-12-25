using System;
using AIchatREVIT.Chat.Safety;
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

        /// <summary>Cửa sổ chính của Revit, chủ của mọi cửa sổ và hộp thoại của add-in. <see cref="App"/> đặt lúc khởi động.</summary>
        public static OwnerWindow RevitWindow { get; set; } = new OwnerWindow(() => IntPtr.Zero);

        /// <summary>Khung chat đã đăng ký; null nếu đăng ký lỗi.</summary>
        public static ChatPaneHost? ChatPane { get; set; }

        /// <summary>Lỗi khi đăng ký khung chat lúc khởi động (nếu có).</summary>
        public static Exception? ChatPaneError { get; set; }

        /// <summary>MCP server của phiên Revit này; null nếu mở lỗi.</summary>
        public static McpHost? Mcp { get; set; }

        /// <summary>
        /// Đợt cải thiện UX nhóm D: tiến độ lệnh hàng loạt và đường huỷ (nối ToolService của MCP với khung chat). Một cái cho cả phiên Revit.
        /// </summary>
        public static AIchatREVIT.Tools.Core.ToolProgressHub ToolProgress { get; } = new AIchatREVIT.Tools.Core.ToolProgressHub();

        /// <summary>Lý do MCP server không mở được (khung chat nhắc mỗi lượt), hoặc null.</summary>
        public static string? McpStartError { get; set; }
    }
}
