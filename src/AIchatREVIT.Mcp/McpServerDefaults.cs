using System.Net;

namespace AIchatREVIT.Mcp
{
    /// <summary>
    /// Các mặc định cố định của MCP server (quy tắc trong CLAUDE.md, mục "MCP server").
    /// Giai đoạn 3 viết server; giai đoạn 0 chỉ ghi các ràng buộc và kiểm chúng bằng test.
    /// </summary>
    public static class McpServerDefaults
    {
        /// <summary>Tên server trong cấu hình Claude Code; lệnh hiện ra dạng mcp__aichatrevit__*.</summary>
        public const string ServerName = "aichatrevit";

        /// <summary>Chỉ nghe trên 127.0.0.1, không nghe trên mạng ngoài.</summary>
        public static IPAddress BindAddress => IPAddress.Loopback;

        /// <summary>Cổng 0: hệ điều hành chọn một cổng trống ngẫu nhiên mỗi phiên Revit.</summary>
        public const int Port = 0;
    }
}
