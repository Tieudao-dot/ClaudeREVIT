using System;
using System.Collections.Generic;
using AIchatREVIT.Json;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Một dòng của luồng <c>--output-format stream-json</c> mà add-in dùng tới. Kiểu sự kiện và tên trường theo tài liệu
    /// Agent SDK (TypeScript, kiểu <c>SDKMessage</c>) và headless của Claude Code, đọc 09/12/2026. Sự kiện và trường lạ bị
    /// bỏ qua.
    /// </summary>
    public abstract class ClaudeEvent
    {
        /// <summary>Mã phiên kèm theo dòng (mọi sự kiện của SDK đều có <c>session_id</c>); null nếu không có.</summary>
        public string? SessionId { get; internal set; }
    }

    /// <summary><c>{"type":"system","subtype":"init",…}</c>: mở đầu phiên.</summary>
    public sealed class InitEvent : ClaudeEvent
    {
        public string? ClaudeCodeVersion { get; internal set; }

        public string? ApiKeySource { get; internal set; }

        /// <summary>Tên MCP server → trạng thái (connected, failed, needs-auth, pending…).</summary>
        public IReadOnlyDictionary<string, string> McpServers { get; internal set; } = new Dictionary<string, string>();
    }

    /// <summary>Bắt đầu một tin của Claude (<c>stream_event</c> / <c>message_start</c>).</summary>
    public sealed class MessageStartEvent : ClaudeEvent
    {
        public string? MessageId { get; internal set; }

        /// <summary>Tên model trả lời; null nếu luồng không có.</summary>
        public string? Model { get; internal set; }

        /// <summary>Tổng ba số token đầu vào của lần gọi này (<see cref="ContextUsage"/>); null nếu không đọc được.</summary>
        public long? InputTokens { get; internal set; }
    }

    /// <summary>Một mẩu chữ đang hiện dần (<c>stream_event</c> / <c>content_block_delta</c> / <c>text_delta</c>).</summary>
    public sealed class TextDeltaEvent : ClaudeEvent
    {
        public string Text { get; internal set; } = string.Empty;
    }

    /// <summary>Claude bắt đầu gọi một lệnh (<c>stream_event</c> / <c>content_block_start</c> kiểu <c>tool_use</c>).</summary>
    public sealed class ToolUseEvent : ClaudeEvent
    {
        public string ToolName { get; internal set; } = string.Empty;

        /// <summary>Mã lời gọi lệnh (<c>tool_use.id</c>) để khớp với kết quả; null nếu luồng không có.</summary>
        public string? ToolUseId { get; internal set; }
    }

    /// <summary>Kết quả của một lời gọi lệnh (<c>{"type":"user"}</c> chứa khối <c>tool_result</c>); đợt UX 2, đợt B (U11).</summary>
    public sealed class ToolResultEvent : ClaudeEvent
    {
        public IReadOnlyList<ToolResultItem> Results { get; internal set; } = Array.Empty<ToolResultItem>();
    }

    /// <summary>Một khối <c>tool_result</c>: mã lời gọi và có báo lỗi không (<c>is_error</c>).</summary>
    public sealed class ToolResultItem
    {
        public ToolResultItem(string toolUseId, bool isError)
        {
            ToolUseId = toolUseId;
            IsError = isError;
        }

        public string ToolUseId { get; }

        public bool IsError { get; }
    }

    /// <summary>Một tin hoàn chỉnh của Claude (<c>{"type":"assistant",…}</c>).</summary>
    public sealed class AssistantMessageEvent : ClaudeEvent
    {
        public string? MessageId { get; internal set; }

        /// <summary>Ghép các khối <c>text</c> của tin.</summary>
        public string Text { get; internal set; } = string.Empty;

        public IReadOnlyList<string> ToolNames { get; internal set; } = Array.Empty<string>();

        /// <summary>Mã lời gọi của từng lệnh, cùng thứ tự với <see cref="ToolNames"/> (chuỗi rỗng nếu luồng không có mã).</summary>
        public IReadOnlyList<string> ToolIds { get; internal set; } = Array.Empty<string>();

        /// <summary>
        /// Loại lỗi API nếu tin này là tin báo lỗi (authentication_failed, billing_error, rate_limit, overloaded,
        /// server_error, …); null nếu là tin thường.
        /// </summary>
        public string? Error { get; internal set; }
    }

    /// <summary><c>{"type":"system","subtype":"api_retry",…}</c>: Claude Code đang thử gọi lại máy chủ.</summary>
    public sealed class ApiRetryEvent : ClaudeEvent
    {
        public int Attempt { get; internal set; }

        public int MaxRetries { get; internal set; }

        public long? RetryDelayMs { get; internal set; }

        /// <summary>Mã HTTP; null khi không nhận được trả lời (mạng).</summary>
        public int? ErrorStatus { get; internal set; }

        public string? Error { get; internal set; }
    }

    /// <summary><c>{"type":"rate_limit_event",…}</c>: thông tin hạn mức của gói.</summary>
    public sealed class RateLimitEvent : ClaudeEvent
    {
        /// <summary>allowed, allowed_warning, rejected.</summary>
        public string? Status { get; internal set; }

        public DateTimeOffset? ResetsAt { get; internal set; }

        public string? ErrorCode { get; internal set; }

        /// <summary>Số thô <c>utilization</c> Claude Code gửi (tài liệu SDK ghi kiểu number, không ghi thang đo); null nếu không có.</summary>
        public double? Utilization { get; internal set; }

        /// <summary>
        /// Phần trăm đã dùng (0 đến 100) suy ra từ <see cref="Utilization"/>: số từ 0 đến 1 coi là tỉ lệ (0,8 = 80%), số lớn hơn 1
        /// coi là đã tính phần trăm. Tài liệu không nói rõ thang đo: chưa kiểm với Claude Code thật.
        /// </summary>
        public int? UsedPercent
        {
            get
            {
                if (!Utilization.HasValue || double.IsNaN(Utilization.Value) || Utilization.Value < 0)
                {
                    return null;
                }

                double percent = Utilization.Value <= 1.0 ? Utilization.Value * 100.0 : Utilization.Value;
                return (int)Math.Min(100, Math.Round(percent));
            }
        }
    }

    /// <summary>Tin báo Claude Code còn sống (<c>tool_progress</c>, <c>system/status</c>…): chỉ dùng để biết đang chạy.</summary>
    public sealed class ActivityEvent : ClaudeEvent
    {
        /// <summary>Feedback F6: khác null khi tin báo nói về việc Claude Code tự nén phần trò chuyện cũ (<see cref="ClaudeCompaction"/>).</summary>
        public CompactionPhase? Compaction { get; set; }

        /// <summary><c>message_delta</c>: số token trả ra của lần gọi model vừa xong; null nếu tin này không phải thế.</summary>
        public long? CallOutputTokens { get; internal set; }

        /// <summary><c>message_delta</c> có kèm số đầu vào: dùng khi <c>message_start</c> không có.</summary>
        public long? CallInputTokens { get; internal set; }
    }

    /// <summary><c>{"type":"result",…}</c>: kết thúc lượt.</summary>
    public sealed class ResultEvent : ClaudeEvent
    {
        /// <summary>success, error_max_turns, error_during_execution, error_max_budget_usd, …</summary>
        public string Subtype { get; internal set; } = string.Empty;

        public bool IsError { get; internal set; }

        public long? DurationMs { get; internal set; }

        public double? TotalCostUsd { get; internal set; }

        /// <summary>Cửa sổ của từng model đã dùng (<c>modelUsage.*.contextWindow</c>); rỗng nếu không có.</summary>
        public IReadOnlyList<ModelWindow> ModelWindows { get; internal set; } = Array.Empty<ModelWindow>();

        public int? ApiErrorStatus { get; internal set; }

        /// <summary>Chữ kết quả (với lượt thành công là câu trả lời cuối; lượt lỗi thường là câu báo lỗi tiếng Anh).</summary>
        public string? ResultText { get; internal set; }

        public IReadOnlyList<string> Errors { get; internal set; } = Array.Empty<string>();

        /// <summary>Lý do lỗi khởi động (khi có CLAUDE_CODE_STARTUP_FAILURE_RESULTS=1), vd cli_version_too_old.</summary>
        public string? StartupFailureReason { get; internal set; }

        public bool IsSuccess => !IsError && string.Equals(Subtype, "success", StringComparison.Ordinal);
    }
}
