using System;

namespace AIchatREVIT.Mcp
{
    /// <summary>
    /// Giới hạn kỹ thuật của MCP server (khách không thấy, không làm đổi kết quả): chặn yêu cầu quá lớn, chậm hay quá
    /// nhiều làm nghẽn Revit. Ghi trong bàn giao giai đoạn 3. Test đổi các số này qua <see cref="McpServerOptions"/>.
    /// </summary>
    public static class McpLimits
    {
        /// <summary>Thân yêu cầu tối đa (byte). Một lệnh vẽ vài trăm phần tử chỉ vài chục KB.</summary>
        public const int MaxBodyBytes = 1024 * 1024;

        /// <summary>Phần đầu HTTP (dòng yêu cầu + header) tối đa (byte).</summary>
        public const int MaxHeaderBytes = 16 * 1024;

        /// <summary>Số kết nối xử lý cùng lúc; quá thì trả 503.</summary>
        public const int MaxConcurrentConnections = 16;

        /// <summary>Thời gian tối đa để nhận xong một yêu cầu (header + thân); chậm hơn thì đóng kết nối.</summary>
        public static readonly TimeSpan ReceiveTimeout = TimeSpan.FromSeconds(15);

        /// <summary>Khoảng kiểm kết nối của Claude Code còn mở trong lúc chờ lệnh chạy (đóng = huỷ lệnh chưa chạy).</summary>
        public static readonly TimeSpan DisconnectPollInterval = TimeSpan.FromMilliseconds(250);

        /// <summary>
        /// Thời gian tối đa đọc bỏ phần yêu cầu chưa đọc trước khi đóng kết nối (để câu trả lời lỗi sớm không bị RST xoá mất
        /// trên Windows).
        /// </summary>
        public static readonly TimeSpan CloseLinger = TimeSpan.FromMilliseconds(500);
    }

    /// <summary>Thiết lập của một MCP server; mặc định lấy từ <see cref="McpLimits"/>.</summary>
    public sealed class McpServerOptions
    {
        public int MaxBodyBytes { get; set; } = McpLimits.MaxBodyBytes;

        public int MaxHeaderBytes { get; set; } = McpLimits.MaxHeaderBytes;

        public int MaxConcurrentConnections { get; set; } = McpLimits.MaxConcurrentConnections;

        public TimeSpan ReceiveTimeout { get; set; } = McpLimits.ReceiveTimeout;

        public TimeSpan DisconnectPollInterval { get; set; } = McpLimits.DisconnectPollInterval;

        public TimeSpan CloseLinger { get; set; } = McpLimits.CloseLinger;

        /// <summary>Lời dặn ngắn (tiếng Anh) gửi kèm kết quả bắt tay để Claude biết cách dùng server.</summary>
        public string? Instructions { get; set; }

        /// <summary>Phiên bản add-in ghi trong <c>serverInfo</c>.</summary>
        public string ServerVersion { get; set; } = "0.0.0";
    }
}
