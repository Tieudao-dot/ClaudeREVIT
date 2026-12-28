using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using AIchatREVIT.Json;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Đọc từng dòng của luồng stream-json thành <see cref="ClaudeEvent"/>. Dòng trống, dòng hỏng, dòng không phải object
    /// JSON, kiểu sự kiện lạ và trường lạ đều bị bỏ qua (trả null), không ném lỗi: Claude Code thêm sự kiện mới theo bản
    /// cập nhật.
    /// </summary>
    public static class ClaudeStreamParser
    {
        public static ClaudeEvent? Parse(string? line)
        {
            if (line == null)
            {
                return null;
            }

            string trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed[0] != '{')
            {
                return null;
            }

            if (!JsonParser.TryParse(trimmed, out JsonValue root) || root.Kind != JsonKind.Object)
            {
                return null;
            }

            ClaudeEvent? result = ParseObject(root);
            if (result != null)
            {
                result.SessionId = NonEmpty(root["session_id"].AsString);
            }

            return result;
        }

        private static ClaudeEvent? ParseObject(JsonValue root)
        {
            string? type = root["type"].AsString;
            switch (type)
            {
                case "system":
                    return ParseSystem(root);
                case "stream_event":
                    return IsFromSubagent(root) ? null : ParseStreamEvent(root["event"]);
                case "assistant":
                    return IsFromSubagent(root) ? new ActivityEvent() : ParseAssistant(root);
                case "rate_limit_event":
                    return ParseRateLimit(root["rate_limit_info"]);
                case "result":
                    return ParseResult(root);
                case "user":
                    return IsFromSubagent(root) ? new ActivityEvent() : ParseUser(root);
                case "tool_progress":
                case "tool_use_summary":
                case "auth_status":
                case "keep_alive":
                    return new ActivityEvent();
                default:
                    return null;
            }
        }

        /// <summary>Tin <c>user</c> có khối <c>tool_result</c>: kết quả lệnh (đợt UX 2, đợt B, U11). Không có khối nào thì chỉ là tin báo còn sống.</summary>
        private static ClaudeEvent ParseUser(JsonValue root)
        {
            var results = new List<ToolResultItem>();
            foreach (JsonValue block in root["message"]["content"].Items)
            {
                if (block["type"].AsString == "tool_result")
                {
                    string? id = NonEmpty(block["tool_use_id"].AsString);
                    if (id != null)
                    {
                        results.Add(new ToolResultItem(id, block["is_error"].AsBoolean == true));
                    }
                }
            }

            return results.Count == 0 ? (ClaudeEvent)new ActivityEvent() : new ToolResultEvent { Results = results };
        }

        private static bool IsFromSubagent(JsonValue root) => root["parent_tool_use_id"].HasValue;

        private static ClaudeEvent? ParseSystem(JsonValue root)
        {
            switch (root["subtype"].AsString)
            {
                case "init":
                    var servers = new Dictionary<string, string>(StringComparer.Ordinal);
                    foreach (JsonValue server in root["mcp_servers"].Items)
                    {
                        string? name = server["name"].AsString;
                        if (!string.IsNullOrEmpty(name))
                        {
                            servers[name!] = server["status"].AsString ?? "unknown";
                        }
                    }

                    return new InitEvent
                    {
                        ClaudeCodeVersion = NonEmpty(root["claude_code_version"].AsString),
                        ApiKeySource = NonEmpty(root["apiKeySource"].AsString),
                        McpServers = servers,
                    };
                case "api_retry":
                    return new ApiRetryEvent
                    {
                        Attempt = ToInt(root["attempt"]) ?? 0,
                        MaxRetries = ToInt(root["max_retries"]) ?? 0,
                        RetryDelayMs = root["retry_delay_ms"].AsInt64,
                        ErrorStatus = ToInt(root["error_status"]),
                        Error = NonEmpty(root["error"].AsString),
                    };
                case "status":
                    return ClaudeCompaction.ParseStatus(root);
                case "compact_boundary":
                    return ClaudeCompaction.Boundary();
                default:
                    // system/informational…: Claude Code còn sống.
                    return new ActivityEvent();
            }
        }

        private static ClaudeEvent? ParseStreamEvent(JsonValue streamEvent)
        {
            switch (streamEvent["type"].AsString)
            {
                case "message_start":
                    JsonValue message = streamEvent["message"];
                    return new MessageStartEvent
                    {
                        MessageId = NonEmpty(message["id"].AsString),
                        Model = NonEmpty(message["model"].AsString),
                        InputTokens = ClaudeUsage.Input(message["usage"]),
                    };
                case "message_delta":
                    // usage của message_delta là số cộng dồn của tin đó (tài liệu streaming).
                    return new ActivityEvent
                    {
                        CallOutputTokens = ClaudeUsage.Count(streamEvent["usage"]["output_tokens"]),
                        CallInputTokens = ClaudeUsage.Input(streamEvent["usage"]),
                    };
                case "content_block_start":
                    JsonValue block = streamEvent["content_block"];
                    if (block["type"].AsString == "tool_use" || block["type"].AsString == "server_tool_use" || block["type"].AsString == "mcp_tool_use")
                    {
                        string? name = NonEmpty(block["name"].AsString);
                        return name == null ? (ClaudeEvent)new ActivityEvent() : new ToolUseEvent { ToolName = name, ToolUseId = NonEmpty(block["id"].AsString) };
                    }

                    return new ActivityEvent();
                case "content_block_delta":
                    JsonValue delta = streamEvent["delta"];
                    if (delta["type"].AsString == "text_delta")
                    {
                        string? text = delta["text"].AsString;
                        return string.IsNullOrEmpty(text) ? (ClaudeEvent)new ActivityEvent() : new TextDeltaEvent { Text = text! };
                    }

                    return new ActivityEvent();
                case null:
                    return null;
                default:
                    return new ActivityEvent();
            }
        }

        private static ClaudeEvent ParseAssistant(JsonValue root)
        {
            JsonValue message = root["message"];
            var text = new StringBuilder();
            var tools = new List<string>();
            var toolIds = new List<string>();
            foreach (JsonValue block in message["content"].Items)
            {
                string? blockType = block["type"].AsString;
                if (blockType == "text")
                {
                    text.Append(block["text"].AsString);
                }
                else if (blockType == "tool_use" || blockType == "server_tool_use" || blockType == "mcp_tool_use")
                {
                    string? name = NonEmpty(block["name"].AsString);
                    if (name != null)
                    {
                        tools.Add(name);
                        toolIds.Add(NonEmpty(block["id"].AsString) ?? string.Empty);
                    }
                }
            }

            if (message["content"].Kind == JsonKind.String)
            {
                text.Append(message["content"].AsString);
            }

            return new AssistantMessageEvent
            {
                MessageId = NonEmpty(message["id"].AsString),
                Text = text.ToString(),
                ToolNames = tools,
                ToolIds = toolIds,
                Error = NonEmpty(root["error"].AsString),
            };
        }

        private static ClaudeEvent ParseRateLimit(JsonValue info)
        {
            return new RateLimitEvent
            {
                Status = NonEmpty(info["status"].AsString),
                ResetsAt = ToTime(info["resetsAt"]),
                ErrorCode = NonEmpty(info["errorCode"].AsString),
                Utilization = info["utilization"].AsDouble,
            };
        }

        private static ClaudeEvent ParseResult(JsonValue root)
        {
            var errors = new List<string>();
            foreach (JsonValue error in root["errors"].Items)
            {
                string? text = error.AsString ?? NonEmpty(error["message"].AsString);
                if (!string.IsNullOrEmpty(text))
                {
                    errors.Add(text!);
                }
            }

            return new ResultEvent
            {
                Subtype = root["subtype"].AsString ?? string.Empty,
                IsError = root["is_error"].AsBoolean ?? false,
                DurationMs = root["duration_ms"].AsInt64,
                TotalCostUsd = root["total_cost_usd"].AsDouble,
                ModelWindows = ClaudeUsage.Windows(root["modelUsage"]),
                ApiErrorStatus = ToInt(root["api_error_status"]),
                ResultText = root["result"].AsString,
                Errors = errors,
                StartupFailureReason = NonEmpty(root["startup_failure_reason"].AsString),
            };
        }

        private static int? ToInt(JsonValue value)
        {
            long? number = value.AsInt64;
            if (number.HasValue && number.Value >= int.MinValue && number.Value <= int.MaxValue)
            {
                return (int)number.Value;
            }

            if (value.Kind == JsonKind.String && int.TryParse(value.AsString, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                return parsed;
            }

            return null;
        }

        /// <summary>Thời điểm: số giây (hoặc mili giây) Unix, hoặc chuỗi ISO 8601.</summary>
        private static DateTimeOffset? ToTime(JsonValue value)
        {
            double? number = value.AsDouble;
            if (number.HasValue && number.Value > 0)
            {
                double seconds = number.Value > 1e11 ? number.Value / 1000 : number.Value;
                if (seconds < 253402300799)
                {
                    return DateTimeOffset.FromUnixTimeMilliseconds((long)(seconds * 1000));
                }

                return null;
            }

            if (value.Kind == JsonKind.String
                && DateTimeOffset.TryParse(value.AsString, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset parsed))
            {
                return parsed;
            }

            return null;
        }

        private static string? NonEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;
    }
}
