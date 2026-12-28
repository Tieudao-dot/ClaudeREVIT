using System;
using AIchatREVIT.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Agent
{
    public sealed class ClaudeStreamParserTests
    {
        [Fact]
        public void Init_ReadsSessionVersionAndMcpServers()
        {
            var init = Assert.IsType<InitEvent>(ClaudeStreamParser.Parse(StreamSamples.Init));
            Assert.Equal(StreamSamples.SessionId, init.SessionId);
            Assert.Equal("2.1.340", init.ClaudeCodeVersion);
            Assert.Equal("none", init.ApiKeySource);
            Assert.Equal("connected", init.McpServers["aichatrevit"]);
        }

        [Fact]
        public void StreamEvents_GiveMessageStart_TextDelta_ToolUse()
        {
            Assert.Equal("msg_01", Assert.IsType<MessageStartEvent>(ClaudeStreamParser.Parse(StreamSamples.MessageStart)).MessageId);
            Assert.Equal("Chào 😀", Assert.IsType<TextDeltaEvent>(ClaudeStreamParser.Parse(StreamSamples.TextDelta("Chào 😀"))).Text);
            Assert.Equal("mcp__aichatrevit__list_levels", Assert.IsType<ToolUseEvent>(ClaudeStreamParser.Parse(StreamSamples.ToolBlockStart)).ToolName);
            Assert.IsType<ActivityEvent>(ClaudeStreamParser.Parse(StreamSamples.TextBlockStart));
            Assert.IsType<ActivityEvent>(ClaudeStreamParser.Parse(StreamSamples.InputJsonDelta));
        }

        [Fact]
        public void Assistant_JoinsTextBlocks_AndListsTools()
        {
            var text = Assert.IsType<AssistantMessageEvent>(ClaudeStreamParser.Parse(StreamSamples.AssistantText));
            Assert.Equal("msg_01", text.MessageId);
            Assert.Equal("Xin chào! Tôi giúp gì được?", text.Text);
            Assert.Null(text.Error);

            var tool = Assert.IsType<AssistantMessageEvent>(ClaudeStreamParser.Parse(StreamSamples.AssistantToolUse));
            Assert.Equal(new[] { "mcp__aichatrevit__list_levels" }, tool.ToolNames);
            Assert.Equal(string.Empty, tool.Text);

            Assert.Equal("authentication_failed", Assert.IsType<AssistantMessageEvent>(ClaudeStreamParser.Parse(StreamSamples.AssistantNotLoggedIn)).Error);
        }

        [Fact]
        public void Retry_RateLimit_Result()
        {
            var retry = Assert.IsType<ApiRetryEvent>(ClaudeStreamParser.Parse(StreamSamples.ApiRetryNetwork));
            Assert.Equal(1, retry.Attempt);
            Assert.Equal(10, retry.MaxRetries);
            Assert.Null(retry.ErrorStatus);
            Assert.Equal(529, Assert.IsType<ApiRetryEvent>(ClaudeStreamParser.Parse(StreamSamples.ApiRetryOverloaded)).ErrorStatus);

            var limit = Assert.IsType<RateLimitEvent>(ClaudeStreamParser.Parse(StreamSamples.RateLimitRejected));
            Assert.Equal("rejected", limit.Status);
            Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1765296000), limit.ResetsAt);

            var result = Assert.IsType<ResultEvent>(ClaudeStreamParser.Parse(StreamSamples.ResultSuccess));
            Assert.True(result.IsSuccess);
            Assert.Equal(4200, result.DurationMs);
            Assert.Equal(0.0123, result.TotalCostUsd);
            Assert.Equal(StreamSamples.SessionId, result.SessionId);

            var failed = Assert.IsType<ResultEvent>(ClaudeStreamParser.Parse(StreamSamples.ResultStartupFailure));
            Assert.False(failed.IsSuccess);
            Assert.Equal("cli_version_too_old", failed.StartupFailureReason);
            Assert.Equal(new[] { "Claude Code version is too old" }, failed.Errors);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("not json at all")]
        [InlineData("[1,2,3]")]
        [InlineData("\"text\"")]
        [InlineData("{\"type\":\"system\",\"subtype\":\"init\"")]
        [InlineData("{\"type\":\"assistant\",\"message\":{\"content\":[{\"type\":\"text\",\"text\":\"cắt ngang")]
        [InlineData("{\"type\":\"brand_new_event\",\"x\":1}")]
        [InlineData("{\"no_type\":true}")]
        [InlineData("{\"type\":42}")]
        [InlineData("{\"type\":\"stream_event\"}")]
        public void BrokenOrUnknownLines_AreIgnored(string? line)
        {
            Assert.Null(ClaudeStreamParser.Parse(line));
        }

        [Fact]
        public void UnknownFields_AndWrongTypes_DoNotBreakParsing()
        {
            var retry = Assert.IsType<ApiRetryEvent>(ClaudeStreamParser.Parse(
                "{\"type\":\"system\",\"subtype\":\"api_retry\",\"attempt\":\"3\",\"max_retries\":{},\"error_status\":\"oops\",\"new_field\":[1]}"));
            Assert.Equal(3, retry.Attempt);
            Assert.Equal(0, retry.MaxRetries);
            Assert.Null(retry.ErrorStatus);

            var result = Assert.IsType<ResultEvent>(ClaudeStreamParser.Parse("{\"type\":\"result\",\"subtype\":\"success\",\"is_error\":\"no\",\"total_cost_usd\":\"x\"}"));
            Assert.True(result.IsSuccess);
            Assert.Null(result.TotalCostUsd);
        }

        [Fact]
        public void SubagentMessages_AreNotShownAsAnswer()
        {
            string fromSubagent = StreamSamples.TextDelta("bên trong").Replace("\"parent_tool_use_id\":null", "\"parent_tool_use_id\":\"toolu_9\"");
            Assert.Null(ClaudeStreamParser.Parse(fromSubagent));
            string assistant = StreamSamples.AssistantText.Replace("\"parent_tool_use_id\":null", "\"parent_tool_use_id\":\"toolu_9\"");
            Assert.IsType<ActivityEvent>(ClaudeStreamParser.Parse(assistant));
        }

        [Fact]
        public void KeepAliveEvents_AreActivity()
        {
            Assert.IsType<ActivityEvent>(ClaudeStreamParser.Parse(StreamSamples.ToolProgress));
            // Đợt UX 2, đợt B (U11): tin "user" có khối tool_result nay là ToolResultEvent (kết quả lệnh); tin "user" không có khối đó vẫn chỉ là báo còn sống.
            ToolResultEvent result = Assert.IsType<ToolResultEvent>(ClaudeStreamParser.Parse(StreamSamples.UserToolResult));
            Assert.NotEmpty(result.Results);
            Assert.IsType<ActivityEvent>(ClaudeStreamParser.Parse("{\"type\":\"user\",\"message\":{\"role\":\"user\",\"content\":\"xin chào\"},\"parent_tool_use_id\":null}"));
            Assert.IsType<ActivityEvent>(ClaudeStreamParser.Parse("{\"type\":\"system\",\"subtype\":\"status\",\"status\":\"compacting\"}"));
        }

        [Fact]
        public void ResetsAt_AcceptsMillisecondsAndIsoText()
        {
            var ms = Assert.IsType<RateLimitEvent>(ClaudeStreamParser.Parse("{\"type\":\"rate_limit_event\",\"rate_limit_info\":{\"status\":\"rejected\",\"resetsAt\":1765296000000}}"));
            Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1765296000), ms.ResetsAt);
            var iso = Assert.IsType<RateLimitEvent>(ClaudeStreamParser.Parse("{\"type\":\"rate_limit_event\",\"rate_limit_info\":{\"status\":\"rejected\",\"resetsAt\":\"2026-12-09T10:00:00Z\"}}"));
            Assert.Equal(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero), iso.ResetsAt);
        }
    }

    public sealed class ClaudeErrorMapperTests
    {
        private static ResultEvent Result(string line) => Assert.IsType<ResultEvent>(ClaudeStreamParser.Parse(line));

        [Fact]
        public void Success_IsNoFailure()
        {
            Assert.Null(ClaudeErrorMapper.Map(new TurnFacts { Result = Result(StreamSamples.ResultSuccess), ExitCode = 0 }));
        }

        [Fact]
        public void NotLoggedIn_FromAssistantError_OrResultText_OrStderr()
        {
            Assert.Equal(AgentTexts.NotLoggedIn, ClaudeErrorMapper.Map(new TurnFacts { AssistantError = "authentication_failed", Result = Result(StreamSamples.ResultNotLoggedIn) })!.Message);
            Assert.Equal(AgentTexts.NotLoggedIn, ClaudeErrorMapper.Map(new TurnFacts { Result = Result(StreamSamples.ResultNotLoggedIn) })!.Message);
            Assert.Equal(AgentTexts.NotLoggedIn, ClaudeErrorMapper.Map(new TurnFacts { ExitCode = 1, StandardErrorTail = "Invalid API key · Please run /login" })!.Message);
        }

        [Fact]
        public void NotLoggedIn_OnNewerVersion_WarnsAboutBareDefault()
        {
            string message = ClaudeErrorMapper.Map(new TurnFacts
            {
                AssistantError = "authentication_failed",
                InstalledVersion = new ClaudeVersion(2, 1, 400),
            })!.Message;
            Assert.StartsWith(AgentTexts.NotLoggedIn, message);
            Assert.EndsWith(AgentTexts.NotLoggedInMaybeNewVersion, message);

            Assert.Equal(AgentTexts.NotLoggedIn, ClaudeErrorMapper.Map(new TurnFacts { AssistantError = "authentication_failed", InstalledVersion = new ClaudeVersion(2, 1, 340) })!.Message);
        }

        [Theory]
        [InlineData("billing_error")]
        [InlineData("oauth_org_not_allowed")]
        [InlineData("account_on_hold")]
        [InlineData("overloaded")]
        [InlineData("server_error")]
        [InlineData("model_not_found")]
        [InlineData("max_output_tokens")]
        [InlineData("rate_limit")]
        public void AssistantErrorCategories_MapToVietnamese(string category)
        {
            string message = ClaudeErrorMapper.Map(new TurnFacts { AssistantError = category, ExitCode = 1 })!.Message;
            string expected;
            switch (category)
            {
                case "billing_error":
                    expected = AgentTexts.OutOfCredits;
                    break;
                case "oauth_org_not_allowed":
                case "account_on_hold":
                    expected = AgentTexts.AccountBlocked;
                    break;
                case "overloaded":
                case "server_error":
                    expected = AgentTexts.ServerBusy;
                    break;
                case "model_not_found":
                    expected = AgentTexts.ModelUnavailable;
                    break;
                case "max_output_tokens":
                    expected = AgentTexts.AnswerTooLong;
                    break;
                default:
                    expected = AgentTexts.UsageLimit(null);
                    break;
            }

            Assert.Equal(expected, message);
        }

        [Fact]
        public void PlanLimit_ShowsResetTime_FromRateLimitEvent()
        {
            var limit = Assert.IsType<RateLimitEvent>(ClaudeStreamParser.Parse(StreamSamples.RateLimitRejected));
            string message = ClaudeErrorMapper.Map(new TurnFacts { RejectedRateLimit = limit, Result = Result(StreamSamples.ResultErrorDuringExecution) })!.Message;
            Assert.Equal(AgentTexts.UsageLimit(limit.ResetsAt), message);
            Assert.Contains("Hạn mức làm mới lúc", message);

            var credits = Assert.IsType<RateLimitEvent>(ClaudeStreamParser.Parse("{\"type\":\"rate_limit_event\",\"rate_limit_info\":{\"status\":\"rejected\",\"errorCode\":\"credits_required\"}}"));
            Assert.Equal(AgentTexts.OutOfCredits, ClaudeErrorMapper.Map(new TurnFacts { RejectedRateLimit = credits })!.Message);
        }

        [Theory]
        [InlineData(401)]
        [InlineData(403)]
        [InlineData(402)]
        [InlineData(429)]
        [InlineData(500)]
        [InlineData(529)]
        public void ApiErrorStatus_MapsWhenNoCategory(int status)
        {
            string line = "{\"type\":\"result\",\"subtype\":\"error_during_execution\",\"is_error\":true,\"api_error_status\":" + status + "}";
            string message = ClaudeErrorMapper.Map(new TurnFacts { Result = Result(line) })!.Message;
            string expected = status == 401 || status == 403 ? AgentTexts.NotLoggedIn
                : status == 402 ? AgentTexts.OutOfCredits
                : status == 429 ? AgentTexts.UsageLimit(null)
                : AgentTexts.ServerBusy;
            Assert.Equal(expected, message);
        }

        [Fact]
        public void RetriesWithoutResponse_MeanNetworkLost()
        {
            var retry = Assert.IsType<ApiRetryEvent>(ClaudeStreamParser.Parse(StreamSamples.ApiRetryNetwork));
            Assert.Equal(AgentTexts.Network, ClaudeErrorMapper.Map(new TurnFacts { LastRetry = retry, Result = Result(StreamSamples.ResultErrorDuringExecution) })!.Message);
            Assert.Equal(AgentTexts.Network, ClaudeErrorMapper.Map(new TurnFacts { ExitCode = 1, StandardErrorTail = "Error: getaddrinfo ENOTFOUND api.anthropic.com" })!.Message);
        }

        [Fact]
        public void StartupFailureReasons_AreExplained()
        {
            Assert.Equal(AgentTexts.CliTooOldForAnthropic, ClaudeErrorMapper.Map(new TurnFacts { Result = Result(StreamSamples.ResultStartupFailure) })!.Message);

            string config = StreamSamples.ResultStartupFailure.Replace("cli_version_too_old", "config_file_invalid");
            Assert.Equal(AgentTexts.ConfigFileInvalid, ClaudeErrorMapper.Map(new TurnFacts { Result = Result(config) })!.Message);

            string org = StreamSamples.ResultStartupFailure.Replace("cli_version_too_old", "org_policy_blocked");
            Assert.Contains("org_policy_blocked", ClaudeErrorMapper.Map(new TurnFacts { Result = Result(org) })!.Message);

            string unknown = StreamSamples.ResultStartupFailure.Replace("cli_version_too_old", "brand_new_reason")
                .Replace("Claude Code version is too old", "Something new");
            Assert.Equal(AgentTexts.Failed("Something new."), ClaudeErrorMapper.Map(new TurnFacts { Result = Result(unknown) })!.Message);
        }

        [Fact]
        public void UnknownOption_MeansUpdateClaudeCode()
        {
            string message = ClaudeErrorMapper.Map(new TurnFacts
            {
                ExitCode = 1,
                StandardErrorTail = "error: unknown option '--restricted'",
                InstalledVersion = new ClaudeVersion(2, 1, 250),
            })!.Message;
            Assert.Equal(AgentTexts.UnsupportedOption(new ClaudeVersion(2, 1, 250)), message);
        }

        [Fact]
        public void AbnormalExit_ShowsRedactedLastStderrLine()
        {
            string message = ClaudeErrorMapper.Map(new TurnFacts
            {
                ExitCode = 3,
                StandardErrorTail = "first line\nboom for " + "user" + "@" + "example.com with key sk-ant-api03-abcdefghijklmnop\n\n",
            })!.Message;
            Assert.Contains("mã thoát 3", message);
            Assert.Contains("boom for [email] with key [khoá]", message);
            Assert.DoesNotContain("@", message);
            Assert.DoesNotContain("sk-ant", message);
        }

        [Fact]
        public void NoResult_AndCleanExit_IsNoResult()
        {
            Assert.Equal(AgentTexts.NoResult, ClaudeErrorMapper.Map(new TurnFacts { ExitCode = 0 })!.Message);
        }

        [Fact]
        public void StartupTimeout_HasPriority()
        {
            TurnFailure failure = ClaudeErrorMapper.Map(new TurnFacts { StartupTimedOut = true, StartupTimeout = TimeSpan.FromSeconds(60), ExitCode = -1 })!;
            Assert.Equal(AgentTexts.StartupTimeout(TimeSpan.FromSeconds(60)), failure.Message);
            Assert.False(failure.SessionLost);
        }

        [Fact]
        public void ResumeFailure_DropsSession()
        {
            TurnFailure failure = ClaudeErrorMapper.Map(new TurnFacts { UsedResume = true, ExitCode = 1, StandardErrorTail = "No conversation found with session ID: abc" })!;
            Assert.True(failure.SessionLost);
            Assert.EndsWith(AgentTexts.ResumeFailed, failure.Message);

            TurnFailure noInit = ClaudeErrorMapper.Map(new TurnFacts { UsedResume = true, ExitCode = 1 })!;
            Assert.True(noInit.SessionLost);

            TurnFailure notResumed = ClaudeErrorMapper.Map(new TurnFacts { UsedResume = false, ExitCode = 1 })!;
            Assert.False(notResumed.SessionLost);

            TurnFailure resumedButRan = ClaudeErrorMapper.Map(new TurnFacts { UsedResume = true, SawInit = true, AssistantError = "overloaded" })!;
            Assert.False(resumedButRan.SessionLost);
        }

        [Fact]
        public void GenericError_ShowsRedactedDetail()
        {
            string message = ClaudeErrorMapper.Map(new TurnFacts { Result = Result(StreamSamples.ResultErrorDuringExecution) })!.Message;
            Assert.Equal(AgentTexts.Failed("Something unexpected happened."), message);
        }
    }

    public sealed class SensitiveTextTests
    {
        [Theory]
        [InlineData("mail me at an.nguyen" + "@" + "company.vn please", "mail me at [email] please")]
        [InlineData("key sk-ant-oat01-AbC_dEf-123", "key [khoá]")]
        [InlineData("Authorization: Bearer abcdef123456", "Authorization: Bearer [mã]")]
        [InlineData("token=abc123", "token=[mã]")]
        [InlineData("id 0123456789abcdef0123456789abcdef0123", "id [mã]")]
        [InlineData(@"C:\Users\An\AppData\Local\AIchatREVIT\claude-work", @"C:\Users\An\AppData\Local\AIchatREVIT\claude-work")]
        [InlineData("Not logged in · Please run /login", "Not logged in · Please run /login")]
        [InlineData("max_output_tokens exceeded", "max_output_tokens exceeded")]

        // Bước test giai đoạn 2 (lỗi 5): tên kiểu JSON, tên ghép có gạch dưới, Basic, cookie.
        [InlineData("{\"password\":\"hunter2\"}", "{\"password\":\"[mã]\"}")]
        [InlineData("{\"apiKey\": \"abc123\", \"ok\": 1}", "{\"apiKey\": \"[mã]\", \"ok\": 1}")]
        [InlineData("ANTHROPIC_AUTH_TOKEN=abc123 claude", "ANTHROPIC_AUTH_TOKEN=[mã] claude")]
        [InlineData("ANTHROPIC_API_KEY='xyz789'", "ANTHROPIC_API_KEY='[mã]'")]
        [InlineData("access_token=aaa&refresh_token=bbb", "access_token=[mã]")]
        [InlineData("client_secret: s3cr3t", "client_secret: [mã]")]
        [InlineData("x-api-key: k-123", "x-api-key: [mã]")]
        [InlineData("Authorization: Basic dXNlcjpwYXNz", "Authorization: Basic [mã]")]
        [InlineData("'Authorization': 'Basic dXNlcjpwYXNz'", "'Authorization': 'Basic [mã]'")]
        [InlineData("Cookie: sessionKey=abc", "Cookie: [mã]")]
        [InlineData("passwd=p@ss", "passwd=[mã]")]
        [InlineData("This is a basic example of a token limit", "This is a basic example of a token limit")]
        [InlineData("output_tokens: 512", "output_tokens: 512")]
        [InlineData("Lỗi: không đọc được file C:\\Users\\Nguyễn Văn A\\x.txt", "Lỗi: không đọc được file C:\\Users\\Nguyễn Văn A\\x.txt")]
        public void Redact_HidesSecrets_KeepsOrdinaryText(string input, string expected)
        {
            Assert.Equal(expected, SensitiveText.Redact(input));
        }

        [Fact]
        public void LastLine_IsShortened()
        {
            string line = SensitiveText.LastLine("a\n" + new string('x', 10) + " " + new string('y', 20) + " " + string.Join(" ", new string[200]).Replace(" ", "z "))!;
            Assert.True(line.Length <= SensitiveText.MaxDetailLength + 1);
            Assert.Null(SensitiveText.LastLine("\n \n"));
        }
    }
}
