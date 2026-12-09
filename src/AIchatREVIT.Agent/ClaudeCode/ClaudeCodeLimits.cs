using System;
using System.Collections.Generic;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// CHỖ DUY NHẤT ghi các con số của phần nối Claude Code mà khách sẽ gặp (giai đoạn 2). Mọi số ở đây là số đề xuất,
    /// chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt" trong docs/ban-giao/gd2.md). Đổi số thì đổi ở đây.
    /// </summary>
    public static class ClaudeCodeLimits
    {
        /// <summary>Chờ Claude Code khởi động (tới dòng đầu tiên của luồng JSON); quá thì báo lỗi và tắt.</summary>
        public static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(60);

        /// <summary>Đang chạy mà không có đầu ra trong khoảng này thì báo "Claude Code vẫn đang làm…" (không tắt).</summary>
        public static readonly TimeSpan SilenceNotice = TimeSpan.FromSeconds(120);

        /// <summary>Gom chữ hiện dần: đẩy vào khung chat nhiều nhất một lần mỗi khoảng này (10 lần mỗi giây).</summary>
        public static readonly TimeSpan TextFlushInterval = TimeSpan.FromMilliseconds(100);

        /// <summary>Độ dài tối đa của một câu hỏi (ký tự). Claude Code nhận tối đa 10 MB qua stdin.</summary>
        public const int MaxPromptLength = 100000;

        /// <summary>Chờ các lệnh ngắn (claude --version, claude auth status, claude auth logout).</summary>
        public static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(20);

        /// <summary>Đã có kết quả của lượt mà Claude Code chưa tự thoát sau khoảng này thì tắt hẳn.</summary>
        public static readonly TimeSpan ExitAfterResultGrace = TimeSpan.FromSeconds(10);

        /// <summary>
        /// Số kỹ thuật bên trong (bước test tổng thể): đã ra lệnh tắt Claude Code thì chờ luồng đọc xong và tiến trình thoát
        /// nhiều nhất ngần này (chung một hạn), rồi thôi chờ và báo lỗi. Trước đây là hai lần chờ 5 giây viết thẳng trong mã,
        /// cộng thêm một khoảng <see cref="ExitAfterResultGrace"/>.
        /// </summary>
        public static readonly TimeSpan AfterKillWait = TimeSpan.FromSeconds(5);

        /// <summary>
        /// Số kỹ thuật bên trong (khách không thấy, giai đoạn 7): đọc file quy tắc mà gặp "file đang được dùng" (cửa sổ Revit
        /// khác đang tạo đúng file đó, hay trình diệt virus đang quét file mới) thì thử lại tối đa ngần này lần, cách nhau
        /// <see cref="RulesFileReadRetryDelay"/>.
        /// </summary>
        public const int RulesFileReadAttempts = 20;

        public static readonly TimeSpan RulesFileReadRetryDelay = TimeSpan.FromMilliseconds(25);

        /// <summary>
        /// Phiên bản Claude Code tối thiểu. Giai đoạn 2 chọn 2.1.248 vì cờ <c>--restricted</c> có từ bản này; bước test giai
        /// đoạn 2 bỏ cờ đó nhưng giữ mức này (các cờ còn dùng đều có trước bản này; hạ mức cần đối chiếu thêm và chủ dự án
        /// duyệt). Bản cũ hơn thì khung chat báo cần cập nhật.
        /// </summary>
        public static readonly ClaudeVersion MinimumVersion = new ClaudeVersion(2, 1, 248);

        /// <summary>
        /// Bản đã đối chiếu cờ và định dạng JSON (claude --help của bản này và tài liệu hiện hành, 09/12/2026). Máy khách
        /// có bản khác số chính hoặc số phụ (vd 2.2.x, 3.x) thì khung chat nhắc: có thể Claude Code đã đổi cách chạy nền.
        /// </summary>
        public static readonly ClaudeVersion VerifiedVersion = new ClaudeVersion(2, 1, 340);
    }

    /// <summary>
    /// Thiết lập cho một bên trả lời Claude Code. Mặc định lấy từ <see cref="ClaudeCodeLimits"/>; test đổi các khoảng thời
    /// gian cho nhanh. Giai đoạn 3 truyền <see cref="McpConfigPath"/>.
    /// </summary>
    public sealed class ClaudeCodeOptions
    {
        public TimeSpan StartupTimeout { get; set; } = ClaudeCodeLimits.StartupTimeout;

        public TimeSpan SilenceNotice { get; set; } = ClaudeCodeLimits.SilenceNotice;

        public TimeSpan TextFlushInterval { get; set; } = ClaudeCodeLimits.TextFlushInterval;

        public int MaxPromptLength { get; set; } = ClaudeCodeLimits.MaxPromptLength;

        public TimeSpan CommandTimeout { get; set; } = ClaudeCodeLimits.CommandTimeout;

        public TimeSpan ExitAfterResultGrace { get; set; } = ClaudeCodeLimits.ExitAfterResultGrace;

        /// <summary>Khoảng kiểm đồng hồ chờ (số kỹ thuật, khách không thấy).</summary>
        public TimeSpan WatchInterval { get; set; } = TimeSpan.FromMilliseconds(250);

        /// <summary>
        /// Đường dẫn file cấu hình MCP (giai đoạn 3 truyền vào khi đã có MCP server của add-in). Null: không nạp MCP server
        /// nào (vẫn có <c>--strict-mcp-config</c>, nên MCP server riêng của người dùng cũng không nạp).
        /// </summary>
        public string? McpConfigPath { get; set; }

        /// <summary>Tên MCP server của add-in, để kiểm nó đã nối trong sự kiện mở đầu.</summary>
        public string McpServerName { get; set; } = "aichatrevit";

        /// <summary>
        /// Lý do MCP server của add-in không mở được (Revit khởi động lỗi phần này), hoặc null. Có lý do thì mỗi lượt khung
        /// chat nhắc khách rằng Claude chưa thao tác được mô hình.
        /// </summary>
        public string? McpUnavailableReason { get; set; }

        /// <summary>Tên tiếng Việt của các lệnh (khoá: tên lệnh không có tiền tố) cho dòng trạng thái; null thì hiện tên gốc.</summary>
        public IReadOnlyDictionary<string, string>? ToolDisplayNames { get; set; }
    }
}
