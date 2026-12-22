using System;
using System.Collections.Generic;

namespace AIchatREVIT.Agent
{
    /// <summary>Những gì đã biết về một lượt khi nó kết thúc, để chọn câu báo lỗi.</summary>
    public sealed class TurnFacts
    {
        public bool SawAnyLine { get; set; }

        public bool SawInit { get; set; }

        public ResultEvent? Result { get; set; }

        /// <summary>Loại lỗi của tin báo lỗi gần nhất (trường <c>error</c> của tin <c>assistant</c>).</summary>
        public string? AssistantError { get; set; }

        public ApiRetryEvent? LastRetry { get; set; }

        public RateLimitEvent? RejectedRateLimit { get; set; }

        public int? ExitCode { get; set; }

        /// <summary>Phần cuối stderr (chỉ trong bộ nhớ).</summary>
        public string? StandardErrorTail { get; set; }

        public bool StartupTimedOut { get; set; }

        public TimeSpan StartupTimeout { get; set; }

        public bool UsedResume { get; set; }

        /// <summary>Đợt UX: lượt này chạy với model do khách chọn trong Cài đặt (có <c>--model</c>).</summary>
        public bool UsedChosenModel { get; set; }

        public ClaudeVersion? InstalledVersion { get; set; }

        public ClaudeVersion VerifiedVersion { get; set; } = ClaudeCodeLimits.VerifiedVersion;
    }

    /// <summary>Kết luận về một lượt: thành công, hay lỗi kèm câu tiếng Việt.</summary>
    public sealed class TurnFailure
    {
        public TurnFailure(string message, bool sessionLost)
            : this(message, sessionLost, ChatFailureKind.Other)
        {
        }

        public TurnFailure(string message, bool sessionLost, ChatFailureKind kind)
        {
            Message = message;
            SessionLost = sessionLost;
            Kind = kind;
        }

        /// <summary>Loại lỗi để khung chat mở đúng phần Cài đặt (gói tài khoản, model).</summary>
        public ChatFailureKind Kind { get; }

        /// <summary>Câu báo lỗi cho khách (tiếng Việt, đã che thông tin nhạy cảm).</summary>
        public string Message { get; }

        /// <summary>true: không mở lại được cuộc trò chuyện cũ; bên trả lời bỏ mã phiên.</summary>
        public bool SessionLost { get; }
    }

    /// <summary>
    /// Đổi tình trạng cuối lượt thành câu tiếng Việt. Thứ tự ưu tiên: lý do lỗi khởi động → loại lỗi API của tin báo lỗi →
    /// mã HTTP trong kết quả → hạn mức bị từ chối → thử lại vì mất mạng → chữ báo lỗi → stderr / mã thoát.
    /// </summary>
    public static class ClaudeErrorMapper
    {
        /// <summary>Null nếu lượt thành công.</summary>
        public static TurnFailure? Map(TurnFacts facts)
        {
            if (facts == null)
            {
                throw new ArgumentNullException(nameof(facts));
            }

            ResultEvent? result = facts.Result;
            if (result != null && result.IsSuccess && facts.AssistantError == null)
            {
                return null;
            }

            if (facts.StartupTimedOut)
            {
                return new TurnFailure(AgentTexts.StartupTimeout(facts.StartupTimeout), false);
            }

            bool sessionLost = facts.UsedResume && (LooksLikeMissingSession(facts) || (!facts.SawInit && result == null && facts.ExitCode != 0));
            string message = MapMessage(facts);
            if (sessionLost)
            {
                message += AgentTexts.ResumeFailed;
            }

            ChatFailureKind kind = ChatFailureKind.Other;
            if (message == AgentTexts.PlanNotUsable)
            {
                kind = ChatFailureKind.PlanNotUsable;
            }
            else if (message == AgentTexts.ModelUnavailable || message == AgentTexts.ModelUnavailableChosen)
            {
                kind = ChatFailureKind.ModelUnavailable;
            }
            else if (message.StartsWith(AgentTexts.UsageLimitPrefix, StringComparison.Ordinal))
            {
                kind = ChatFailureKind.UsageLimit;
            }

            return new TurnFailure(message, sessionLost, kind);
        }

        private static string MapMessage(TurnFacts facts)
        {
            ResultEvent? result = facts.Result;

            string? startup = result?.StartupFailureReason;
            if (startup != null)
            {
                string? mapped = MapStartupReason(startup);
                if (mapped != null)
                {
                    return mapped;
                }
            }

            string? cause = MapCompactionFailure(facts);
            if (cause != null)
            {
                return cause;
            }

            string? category = MapCategory(facts.AssistantError, facts);
            if (category != null)
            {
                return category;
            }

            if (result?.ApiErrorStatus is int status)
            {
                string? byStatus = MapHttpStatus(status, facts);
                if (byStatus != null)
                {
                    return byStatus;
                }
            }

            if (facts.RejectedRateLimit != null)
            {
                return IsCredits(facts.RejectedRateLimit.ErrorCode) ? AgentTexts.OutOfCredits : AgentTexts.UsageLimit(facts.RejectedRateLimit.ResetsAt);
            }

            if (facts.LastRetry != null && facts.LastRetry.ErrorStatus == null && (result == null || !result.IsSuccess))
            {
                return AgentTexts.Network;
            }

            if (result != null)
            {
                var texts = new List<string>(result.Errors);
                if (!string.IsNullOrEmpty(result.ResultText))
                {
                    texts.Add(result.ResultText!);
                }

                string? byText = MapText(string.Join("\n", texts), facts);
                if (byText != null)
                {
                    return byText;
                }

                string detail = texts.Count > 0
                    ? SensitiveText.Shorten(SensitiveText.Redact(texts[0].Trim()))
                    : startup ?? (string.IsNullOrEmpty(result.Subtype) ? string.Empty : result.Subtype);
                return AgentTexts.Failed(EndSentence(detail));
            }

            string? byStderr = MapText(facts.StandardErrorTail, facts);
            if (byStderr != null)
            {
                return byStderr;
            }

            if (facts.ExitCode.HasValue && facts.ExitCode.Value != 0)
            {
                return AgentTexts.AbnormalExit(facts.ExitCode.Value, SensitiveText.LastLine(facts.StandardErrorTail));
            }

            return AgentTexts.NoResult;
        }

        /// <summary>
        /// Feedback F6: "Prompt is too long · automatic compaction failed: &lt;lỗi gốc&gt;" (tài liệu errors, đọc 22/12/2026). Tự nén
        /// hỏng vì một lỗi khác thì phải gỡ lỗi đó (hết hạn mức, mất mạng, chưa đăng nhập…), mở cuộc trò chuyện mới không giúp.
        /// Null khi không phải dạng này hoặc không nhận ra lỗi gốc: chọn câu như thường (quá dài).
        /// </summary>
        private static string? MapCompactionFailure(TurnFacts facts)
        {
            ResultEvent? result = facts.Result;
            string text = result == null
                ? facts.StandardErrorTail ?? string.Empty
                : result.ResultText + "\n" + string.Join("\n", result.Errors);
            const string marker = "compaction failed:";
            int at = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (at < 0)
            {
                return null;
            }

            if (facts.RejectedRateLimit != null)
            {
                return IsCredits(facts.RejectedRateLimit.ErrorCode) ? AgentTexts.OutOfCredits : AgentTexts.UsageLimit(facts.RejectedRateLimit.ResetsAt);
            }

            return MapText(text.Substring(at + marker.Length), facts);
        }

        private static string? MapStartupReason(string reason)
        {
            switch (reason)
            {
                case "cli_version_too_old":
                    return AgentTexts.CliTooOldForAnthropic;
                case "config_file_invalid":
                    return AgentTexts.ConfigFileInvalid;
            }

            if (reason.StartsWith("org_", StringComparison.Ordinal) || reason.IndexOf("policy", StringComparison.OrdinalIgnoreCase) >= 0
                || reason.IndexOf("managed", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return AgentTexts.OrganizationPolicy(SensitiveText.Shorten(SensitiveText.Redact(reason)));
            }

            // Lý do khác (vd chưa đăng nhập): xem tiếp các dấu hiệu khác.
            return null;
        }

        private static string? MapCategory(string? category, TurnFacts facts)
        {
            switch (category)
            {
                case null:
                    return null;
                case "authentication_failed":
                    return NotLoggedIn(facts);
                case "oauth_org_not_allowed":
                case "account_on_hold":
                    return AgentTexts.AccountBlocked;
                case "billing_error":
                    return AgentTexts.OutOfCredits;
                case "rate_limit":
                    return facts.RejectedRateLimit != null && IsCredits(facts.RejectedRateLimit.ErrorCode)
                        ? AgentTexts.OutOfCredits
                        : AgentTexts.UsageLimit(facts.RejectedRateLimit?.ResetsAt);
                case "overloaded":
                case "server_error":
                    return AgentTexts.ServerBusy;
                case "model_not_found":
                    return ModelUnavailable(facts);
                case "max_output_tokens":
                    return AgentTexts.AnswerTooLong;
                case "prompt_too_long":
                    return AgentTexts.ConversationTooLong;
                default:
                    // invalid_request, cloud_credential_error, unknown, loại mới: xem tiếp các dấu hiệu khác.
                    return null;
            }
        }

        private static string? MapHttpStatus(int status, TurnFacts facts)
        {
            if (status == 401 || status == 403)
            {
                return NotLoggedIn(facts);
            }

            if (status == 402)
            {
                return AgentTexts.OutOfCredits;
            }

            if (status == 429)
            {
                return AgentTexts.UsageLimit(facts.RejectedRateLimit?.ResetsAt);
            }

            if (status == 404)
            {
                return ModelUnavailable(facts);
            }

            if (status >= 500)
            {
                return AgentTexts.ServerBusy;
            }

            return null;
        }

        /// <summary>Nhận ra lỗi qua chữ tiếng Anh (kết quả hoặc stderr). Chỉ dùng khi không có dấu hiệu rõ hơn.</summary>
        private static string? MapText(string? text, TurnFacts facts)
        {
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }

            string t = text!;

            // Đợt UX: tên model sai / không có quyền dùng. Claude Code báo "There's an issue with the selected model (<tên>). It may
            // not exist or you may not have access to it. Run --model to pick a different model." (tài liệu model-config, đọc 10/12/2026).
            if (Has(t, "issue with the selected model") || Has(t, "selected model") || Has(t, "model_not_found")
                || Has(t, "may not exist or you may not have access") || Has(t, "invalid model") || Has(t, "unknown model"))
            {
                return ModelUnavailable(facts);
            }

            // Đợt UX: gói không dùng được Claude Code (vd gói Free). Chữ đối chiếu: "Claude Code requires a Pro, Max, Ultra, Team,
            // Enterprise, or Console account. The free claude.ai plan does not include Claude Code access." (tài liệu authentication).
            if (Has(t, "does not include claude code") || Has(t, "free claude.ai plan") || Has(t, "requires a pro, max"))
            {
                return AgentTexts.PlanNotUsable;
            }

            if (Has(t, "not logged in") || Has(t, "/login") || Has(t, "invalid api key") || Has(t, "please log in")
                || Has(t, "oauth token has expired") || Has(t, "authentication_error"))
            {
                return NotLoggedIn(facts);
            }

            if (Has(t, "credit balance") || Has(t, "billing"))
            {
                return AgentTexts.OutOfCredits;
            }

            // Bước test tổng thể: quá cửa sổ ngữ cảnh. Phải xét trước hạn mức: "Context limit reached" có chữ "limit reached"
            // và trước đây bị báo nhầm thành hết hạn mức. Chữ đối chiếu trong bản cài Claude Code 2.1.340 (không chạy lệnh):
            // "Context limit reached", "Prompt is too long", "prompt is too long: N tokens > M maximum", "Conversation too long".
            if (Has(t, "context limit") || Has(t, "prompt is too long") || Has(t, "prompt too long") || Has(t, "conversation too long"))
            {
                return AgentTexts.ConversationTooLong;
            }

            // Hạn mức của gói (trang lỗi của Claude Code, đọc 09/12/2026): "You've hit your session limit · resets 3:45pm",
            // "You've hit your weekly limit", "You've hit your monthly spend limit" và hạn mức riêng của từng mô hình…
            if (Has(t, "usage limit") || Has(t, "limit reached") || Has(t, "rate_limit") || Has(t, "rate limit")
                || (Has(t, "hit your") && Has(t, "limit")) || Has(t, "spend limit") || Has(t, "session limit") || Has(t, "weekly limit"))
            {
                return AgentTexts.UsageLimit(facts.RejectedRateLimit?.ResetsAt);
            }

            if (Has(t, "overloaded"))
            {
                return AgentTexts.ServerBusy;
            }

            if (Has(t, "unknown option") || Has(t, "unknown argument") || Has(t, "unknown command") || Has(t, "error: option")
                || Has(t, "too many arguments"))
            {
                return AgentTexts.UnsupportedOption(facts.InstalledVersion);
            }

            // Mất mạng. Từ Claude Code 2.1.227 câu báo nói rõ loại lỗi, mã để trong ngoặc (trang lỗi, mục "Unable to connect to
            // API", đọc 09/12/2026): "Connection refused — … (ConnectionRefused)", "No internet route — … (EHOSTUNREACH)",
            // "Couldn't connect through your proxy (ERR_PROXY_TUNNEL)", "Request timed out. Check your internet connection…",
            // "API Error: No response from API (waited …)", "Can't reach the API server — … (FailedToOpenSocket)".
            if (Has(t, "enotfound") || Has(t, "econnrefused") || Has(t, "econnreset") || Has(t, "etimedout") || Has(t, "getaddrinfo")
                || Has(t, "connection error") || Has(t, "fetch failed") || Has(t, "network error") || Has(t, "unable to connect")
                || Has(t, "connectionrefused") || Has(t, "connection refused") || Has(t, "connection dropped") || Has(t, "ehostunreach")
                || Has(t, "enetunreach") || Has(t, "no internet route") || Has(t, "err_proxy") || Has(t, "through your proxy")
                || Has(t, "can't reach the api") || Has(t, "failedtoopensocket") || Has(t, "request timed out")
                || Has(t, "no response from api") || Has(t, "internet connection")
                // Bước test giai đoạn 7: máy ngủ (gập laptop) giữa lượt. Claude Code 2.1.340 có câu "Connection lost while your
                // computer was asleep" (đối chiếu chữ trong bản cài, không chạy lệnh), không kèm mã lỗi nào ở trên.
                || Has(t, "connection lost"))
            {
                return AgentTexts.Network;
            }

            return null;
        }

        private static string ModelUnavailable(TurnFacts facts) =>
            facts.UsedChosenModel ? AgentTexts.ModelUnavailableChosen : AgentTexts.ModelUnavailable;

        private static string NotLoggedIn(TurnFacts facts)
        {
            // Bản trên máy mới hơn bản đã đối chiếu (kể cả chỉ khác số vá): có thể --bare đã thành mặc định của -p, nên
            // đăng nhập bằng gói không còn được dùng. Nhắc thêm để khách báo người hỗ trợ thay vì đăng nhập lại mãi.
            if (facts.InstalledVersion.HasValue && facts.InstalledVersion.Value > facts.VerifiedVersion)
            {
                return AgentTexts.NotLoggedIn + AgentTexts.NotLoggedInMaybeNewVersion;
            }

            return AgentTexts.NotLoggedIn;
        }

        private static bool LooksLikeMissingSession(TurnFacts facts)
        {
            string text = (facts.Result?.ResultText ?? string.Empty) + "\n" + string.Join("\n", facts.Result?.Errors ?? Array.Empty<string>())
                + "\n" + (facts.StandardErrorTail ?? string.Empty);
            return Has(text, "no conversation found") || Has(text, "session not found") || Has(text, "could not find session");
        }

        private static bool IsCredits(string? errorCode) =>
            errorCode != null && errorCode.IndexOf("credit", StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool Has(string text, string fragment) => text.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0;

        private static string EndSentence(string detail)
        {
            detail = detail.TrimEnd();
            if (detail.Length == 0)
            {
                return "(không có chi tiết).";
            }

            char last = detail[detail.Length - 1];
            return last == '.' || last == '!' || last == '?' || last == '…' ? detail : detail + ".";
        }
    }
}
