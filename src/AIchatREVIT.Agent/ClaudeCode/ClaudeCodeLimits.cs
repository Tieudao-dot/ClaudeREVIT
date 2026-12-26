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

        /// <summary>
        /// Bản Claude Code đầu tiên hiểu <c>_meta["anthropic/alwaysLoad"]</c> của lệnh MCP (tài liệu MCP của Claude Code, đọc
        /// 11/12/2026). Bản cũ hơn thì chế độ nạp theo nhu cầu tự tắt cho lượt đó (nạp hết như cũ).
        /// </summary>
        public static readonly ClaudeVersion OnDemandToolsMinimumVersion = new ClaudeVersion(2, 1, 285);

        /// <summary>
        /// Bản Claude Code tối thiểu để chạy lệnh dọn bản ghi trò chuyện. Lệnh mang tên này từ 2.1.288; nhưng theo CHANGELOG
        /// (đọc 22/12/2026) trước 2.1.353 lệnh có thể xoá lây dữ liệu của dự án khác có đường dẫn giống (2.1.352, 2.1.353) và trước
        /// 2.1.346 báo xong khi còn sót (2.1.293, 2.1.345, 2.1.346). Cũ hơn thì không chạy, báo khách cập nhật.
        /// </summary>
        public static readonly ClaudeVersion PurgeMinimumVersion = new ClaudeVersion(2, 1, 353);

        /// <summary>
        /// Từ bản này <c>total_cost_usd</c> của lượt <c>--resume</c> là cộng dồn cả cuộc (CHANGELOG 2.1.277, đọc 23/12/2026):
        /// <see cref="TurnCost"/>.
        /// </summary>
        public static readonly ClaudeVersion CumulativeCostVersion = new ClaudeVersion(2, 1, 277);

        /// <summary>Số kỹ thuật bên trong: chờ lệnh dọn tối đa ngần này (chạy nền, khung chat không treo); quá thì tắt.</summary>
        public static readonly TimeSpan PurgeTimeout = TimeSpan.FromSeconds(60);

        // Đợt cải thiện UX (nhóm A, 10/12/2026): số khách gặp ở đăng nhập và cài Claude Code. Số đề xuất, chờ chủ dự án duyệt
        // (bảng "Con số chờ chủ dự án duyệt" trong docs/ban-giao/ux-agent.md).

        /// <summary>Chờ khách đăng nhập tối đa ngần này (tính từ lúc bấm Đăng nhập); quá thì báo chưa xong, bấm lại được.</summary>
        public static readonly TimeSpan LoginTimeout = TimeSpan.FromMinutes(5);

        /// <summary>Trong lúc chờ đăng nhập, hỏi lại <c>claude auth status</c> mỗi khoảng này.</summary>
        public static readonly TimeSpan LoginPollInterval = TimeSpan.FromSeconds(3);

        /// <summary>Đăng nhập ẩn quá khoảng này mà chưa xong thì hiện cửa sổ lệnh (có chỗ dán mã).</summary>
        public static readonly TimeSpan LoginWindowRevealAfter = TimeSpan.FromSeconds(60);

        /// <summary>Chờ trình cài Claude Code tối đa ngần này; quá thì báo lỗi kèm cách tự cài.</summary>
        public static readonly TimeSpan InstallTimeout = TimeSpan.FromMinutes(10);

        /// <summary>Số kỹ thuật bên trong: chờ Claude Code trả lời câu hỏi gói tài khoản và danh sách model.</summary>
        public static readonly TimeSpan AccountInfoTimeout = TimeSpan.FromSeconds(15);

        /// <summary>Số kỹ thuật bên trong: tên model dài nhất nhận vào <c>--model</c>.</summary>
        public const int MaxModelNameLength = 64;

        /// <summary>Số kỹ thuật bên trong: số model tối đa nhận từ Claude Code vào danh sách chọn.</summary>
        public const int MaxModelChoices = 24;

        /// <summary>Số kỹ thuật bên trong: đầu ra tối đa đọc của lệnh kiểm chữ ký số (PowerShell).</summary>
        public const int MaxSignatureOutputBytes = 8 * 1024;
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

        /// <summary>Đợt UX: tổng thời gian chờ đăng nhập.</summary>
        public TimeSpan LoginTimeout { get; set; } = ClaudeCodeLimits.LoginTimeout;

        /// <summary>Đợt UX: chu kỳ hỏi lại trạng thái đăng nhập.</summary>
        public TimeSpan LoginPollInterval { get; set; } = ClaudeCodeLimits.LoginPollInterval;

        /// <summary>Đợt UX: sau ngần này mà chưa đăng nhập xong thì hiện cửa sổ lệnh.</summary>
        public TimeSpan LoginWindowRevealAfter { get; set; } = ClaudeCodeLimits.LoginWindowRevealAfter;

        /// <summary>Đợt UX: hạn chờ cài Claude Code.</summary>
        public TimeSpan InstallTimeout { get; set; } = ClaudeCodeLimits.InstallTimeout;

        /// <summary>Đợt UX: hạn chờ hỏi Claude Code về gói tài khoản và danh sách model.</summary>
        public TimeSpan AccountInfoTimeout { get; set; } = ClaudeCodeLimits.AccountInfoTimeout;

        private ClaudeRunPreferences _runPreferences = ClaudeRunPreferences.Default;

        /// <summary>
        /// Đợt UX: model và mức suy nghĩ khách chọn trong Cài đặt. Đổi lúc nào cũng được (thay nguyên cả đối tượng bất biến);
        /// mỗi lượt chat đọc giá trị hiện tại khi bắt đầu. Mặc định "Theo Claude Code".
        /// </summary>
        public ClaudeRunPreferences RunPreferences
        {
            get => System.Threading.Volatile.Read(ref _runPreferences);
            set => System.Threading.Volatile.Write(ref _runPreferences, value ?? ClaudeRunPreferences.Default);
        }

        /// <summary>Khoảng kiểm đồng hồ chờ (số kỹ thuật, khách không thấy).</summary>
        public TimeSpan WatchInterval { get; set; } = TimeSpan.FromMilliseconds(250);

        /// <summary>
        /// Đường dẫn file cấu hình MCP (giai đoạn 3 truyền vào khi đã có MCP server của add-in). Null: không nạp MCP server
        /// nào (vẫn có <c>--strict-mcp-config</c>, nên MCP server riêng của người dùng cũng không nạp).
        /// </summary>
        public string? McpConfigPath { get; set; }

        /// <summary>
        /// File cấu hình MCP cho chế độ nạp lệnh theo nhu cầu (thử nghiệm): cùng server, URL có truy vấn riêng, không
        /// <c>alwaysLoad</c> ở cấp server. Null: chế độ đó không dùng được, lượt chat luôn dùng <see cref="McpConfigPath"/>.
        /// </summary>
        public string? McpOnDemandConfigPath { get; set; }

        /// <summary>Tên MCP server của add-in, để kiểm nó đã nối trong sự kiện mở đầu.</summary>
        public string McpServerName { get; set; } = "aichatrevit";

        /// <summary>
        /// Lý do MCP server của add-in không mở được (Revit khởi động lỗi phần này), hoặc null. Có lý do thì mỗi lượt khung
        /// chat nhắc khách rằng Claude chưa thao tác được mô hình.
        /// </summary>
        public string? McpUnavailableReason { get; set; }

        /// <summary>Tên tiếng Việt của các lệnh (khoá: tên lệnh không có tiền tố) cho dòng trạng thái; null thì hiện tên gốc.</summary>
        public IReadOnlyDictionary<string, string>? ToolDisplayNames { get; set; }

        /// <summary>
        /// Lệnh (tên không có tiền tố) không được hiện ở dòng trạng thái và danh sách bước: máy không được cấp tính năng của lệnh đó mà trợ lý
        /// vẫn gọi (bị từ chối) thì khung chat không được nêu tên tính năng. Null: hiện mọi lệnh. Ném lỗi coi như ẩn.
        /// </summary>
        public Func<string, bool>? ToolHidden { get; set; }
    }
}
