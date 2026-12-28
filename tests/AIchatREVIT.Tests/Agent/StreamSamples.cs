namespace AIchatREVIT.Tests.Agent
{
    /// <summary>
    /// Các dòng stream-json mẫu, dựng theo kiểu SDKMessage trong tài liệu Agent SDK (TypeScript) và trang headless của
    /// Claude Code (đọc 09/12/2026). Không chép từ lần chạy claude thật (giai đoạn 2 không được chạy claude -p).
    /// </summary>
    internal static class StreamSamples
    {
        public const string SessionId = "8f9c2d1e-0b7a-4c55-9e21-3f6a7b8c9d00";

        public const string Init =
            "{\"type\":\"system\",\"subtype\":\"init\",\"uuid\":\"u-1\",\"session_id\":\"" + SessionId + "\",\"apiKeySource\":\"none\","
            + "\"claude_code_version\":\"2.1.340\",\"cwd\":\"C:\\\\Users\\\\An\\\\AppData\\\\Local\\\\AIchatREVIT\\\\claude-work\","
            + "\"tools\":[\"mcp__aichatrevit__list_levels\"],\"mcp_servers\":[{\"name\":\"aichatrevit\",\"status\":\"connected\"}],"
            + "\"model\":\"some-model\",\"permissionMode\":\"dontAsk\",\"slash_commands\":[],\"output_style\":\"default\",\"skills\":[],\"plugins\":[]}";

        public const string MessageStart =
            "{\"type\":\"stream_event\",\"uuid\":\"u-2\",\"session_id\":\"" + SessionId + "\",\"parent_tool_use_id\":null,"
            + "\"event\":{\"type\":\"message_start\",\"message\":{\"id\":\"msg_01\",\"type\":\"message\",\"role\":\"assistant\",\"content\":[]}}}";

        public const string MessageStart2 =
            "{\"type\":\"stream_event\",\"uuid\":\"u-2b\",\"session_id\":\"" + SessionId + "\",\"parent_tool_use_id\":null,"
            + "\"event\":{\"type\":\"message_start\",\"message\":{\"id\":\"msg_02\",\"type\":\"message\",\"role\":\"assistant\",\"content\":[]}}}";

        public const string TextBlockStart =
            "{\"type\":\"stream_event\",\"session_id\":\"" + SessionId + "\",\"parent_tool_use_id\":null,"
            + "\"event\":{\"type\":\"content_block_start\",\"index\":0,\"content_block\":{\"type\":\"text\",\"text\":\"\"}}}";

        public const string ToolBlockStart =
            "{\"type\":\"stream_event\",\"session_id\":\"" + SessionId + "\",\"parent_tool_use_id\":null,"
            + "\"event\":{\"type\":\"content_block_start\",\"index\":1,\"content_block\":{\"type\":\"tool_use\",\"id\":\"toolu_1\",\"name\":\"mcp__aichatrevit__list_levels\",\"input\":{}}}}";

        public const string InputJsonDelta =
            "{\"type\":\"stream_event\",\"session_id\":\"" + SessionId + "\",\"parent_tool_use_id\":null,"
            + "\"event\":{\"type\":\"content_block_delta\",\"index\":1,\"delta\":{\"type\":\"input_json_delta\",\"partial_json\":\"{\\\"a\\\"\"}}}";

        public const string AssistantText =
            "{\"type\":\"assistant\",\"uuid\":\"u-3\",\"session_id\":\"" + SessionId + "\",\"parent_tool_use_id\":null,"
            + "\"message\":{\"id\":\"msg_01\",\"type\":\"message\",\"role\":\"assistant\",\"content\":[{\"type\":\"text\",\"text\":\"Xin chào! Tôi giúp gì được?\"}],"
            + "\"stop_reason\":null,\"usage\":{\"input_tokens\":10,\"output_tokens\":5}}}";

        public const string AssistantToolUse =
            "{\"type\":\"assistant\",\"session_id\":\"" + SessionId + "\",\"parent_tool_use_id\":null,"
            + "\"message\":{\"id\":\"msg_01\",\"role\":\"assistant\",\"content\":[{\"type\":\"tool_use\",\"id\":\"toolu_1\",\"name\":\"mcp__aichatrevit__list_levels\",\"input\":{}}]}}";

        public const string AssistantNotLoggedIn =
            "{\"type\":\"assistant\",\"session_id\":\"" + SessionId + "\",\"parent_tool_use_id\":null,\"error\":\"authentication_failed\","
            + "\"message\":{\"id\":\"msg_err\",\"role\":\"assistant\",\"content\":[{\"type\":\"text\",\"text\":\"Not logged in · Please run /login\"}]}}";

        public const string UserToolResult =
            "{\"type\":\"user\",\"session_id\":\"" + SessionId + "\",\"parent_tool_use_id\":null,"
            + "\"message\":{\"role\":\"user\",\"content\":[{\"type\":\"tool_result\",\"tool_use_id\":\"toolu_1\",\"content\":\"Level 1, Level 2\"}]}}";

        public const string ApiRetryNetwork =
            "{\"type\":\"system\",\"subtype\":\"api_retry\",\"attempt\":1,\"max_retries\":10,\"retry_delay_ms\":500,\"error_status\":null,"
            + "\"error\":\"unknown\",\"session_id\":\"" + SessionId + "\"}";

        public const string ApiRetryOverloaded =
            "{\"type\":\"system\",\"subtype\":\"api_retry\",\"attempt\":2,\"max_retries\":10,\"retry_delay_ms\":1200,\"error_status\":529,"
            + "\"error\":\"overloaded\",\"session_id\":\"" + SessionId + "\"}";

        public const string RateLimitRejected =
            "{\"type\":\"rate_limit_event\",\"session_id\":\"" + SessionId + "\",\"rate_limit_info\":{\"status\":\"rejected\",\"resetsAt\":1765296000,"
            + "\"rateLimitType\":\"five_hour\"}}";

        public const string ToolProgress =
            "{\"type\":\"tool_progress\",\"tool_use_id\":\"toolu_1\",\"tool_name\":\"mcp__aichatrevit__list_levels\",\"elapsed_time_seconds\":30,"
            + "\"session_id\":\"" + SessionId + "\"}";

        public const string ResultSuccess =
            "{\"type\":\"result\",\"subtype\":\"success\",\"uuid\":\"u-9\",\"session_id\":\"" + SessionId + "\",\"duration_ms\":4200,\"duration_api_ms\":3900,"
            + "\"is_error\":false,\"num_turns\":1,\"result\":\"Xin chào! Tôi giúp gì được?\",\"stop_reason\":\"end_turn\",\"total_cost_usd\":0.0123,"
            + "\"usage\":{\"input_tokens\":10,\"output_tokens\":5},\"modelUsage\":{},\"permission_denials\":[]}";

        public const string ResultNotLoggedIn =
            "{\"type\":\"result\",\"subtype\":\"success\",\"session_id\":\"" + SessionId + "\",\"duration_ms\":300,\"is_error\":true,"
            + "\"num_turns\":1,\"result\":\"Not logged in · Please run /login\",\"total_cost_usd\":0}";

        public const string ResultErrorDuringExecution =
            "{\"type\":\"result\",\"subtype\":\"error_during_execution\",\"session_id\":\"" + SessionId + "\",\"duration_ms\":900,\"is_error\":true,"
            + "\"num_turns\":1,\"total_cost_usd\":0,\"errors\":[\"Something unexpected happened\"]}";

        public const string ResultStartupFailure =
            "{\"type\":\"result\",\"subtype\":\"error_during_execution\",\"session_id\":\"" + SessionId + "\",\"is_error\":true,"
            + "\"errors\":[\"Claude Code version is too old\"],\"startup_failure_reason\":\"cli_version_too_old\"}";

        public static string TextDelta(string text) =>
            "{\"type\":\"stream_event\",\"session_id\":\"" + SessionId + "\",\"parent_tool_use_id\":null,"
            + "\"event\":{\"type\":\"content_block_delta\",\"index\":0,\"delta\":{\"type\":\"text_delta\",\"text\":" + AIchatREVIT.Json.JsonWriter.Quote(text) + "}}}";
    }
}
