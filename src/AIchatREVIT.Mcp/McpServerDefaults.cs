using System.Collections.Generic;
using System.Net;

namespace AIchatREVIT.Mcp
{
    /// <summary>
    /// Các mặc định cố định của MCP server (quy tắc trong CLAUDE.md, mục "MCP server"): chỉ nghe 127.0.0.1, cổng trống
    /// ngẫu nhiên, mã Bearer mới mỗi phiên Revit, tên server <c>aichatrevit</c>.
    /// </summary>
    public static class McpServerDefaults
    {
        /// <summary>Tên server trong cấu hình Claude Code; lệnh hiện ra dạng mcp__aichatrevit__*.</summary>
        public const string ServerName = "aichatrevit";

        /// <summary>Tên hiển thị trong <c>serverInfo</c>.</summary>
        public const string ServerTitle = "AIchatREVIT";

        /// <summary>Chỉ nghe trên 127.0.0.1, không nghe trên mạng ngoài.</summary>
        public static IPAddress BindAddress => IPAddress.Loopback;

        /// <summary>Cổng 0: hệ điều hành chọn một cổng trống ngẫu nhiên mỗi phiên Revit.</summary>
        public const int Port = 0;

        /// <summary>Đường dẫn duy nhất của MCP server ("MCP endpoint" trong đặc tả Streamable HTTP).</summary>
        public const string EndpointPath = "/mcp";

        /// <summary>
        /// Phần truy vấn của URL cho chế độ nạp lệnh theo nhu cầu: file cấu hình MCP "nạp theo nhu cầu" trỏ tới
        /// <c>/mcp?load=ondemand</c>. Đường dẫn vẫn là <see cref="EndpointPath"/> (server bỏ phần sau dấu <c>?</c> khi so đường
        /// dẫn); không có truy vấn này thì server trả lời y như cũ.
        /// </summary>
        public const string OnDemandQuery = "load=ondemand";

        /// <summary>
        /// Phiên bản giao thức kiểu mới (không bắt tay, mỗi yêu cầu mang phiên bản trong <c>_meta</c>), đặc tả 2026-07-28.
        /// Claude Code chạy "v2 runtime" (MCP TypeScript SDK 2.0) hỏi phiên bản này trước.
        /// </summary>
        public static IReadOnlyList<string> ModernVersions { get; } = new[] { "2026-07-28" };

        /// <summary>
        /// Phiên bản kiểu cũ (bắt tay <c>initialize</c>), mới nhất trước. Claude Code "v1 runtime" (SDK 1.x) dùng nhóm này.
        /// 2024-11-05 dùng cách truyền HTTP+SSE cũ, không nằm trong danh sách: khách gửi bản đó thì server trả bản mới nhất.
        /// </summary>
        public static IReadOnlyList<string> LegacyVersions { get; } = new[] { "2025-11-25", "2025-06-18", "2025-03-26" };
    }
}
