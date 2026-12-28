using System;
using System.Collections.Generic;
using AIchatREVIT.Json;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Gói tài khoản Claude (đợt UX, nhóm A). Chỉ giữ loại gói, không giữ email hay tên tổ chức. Nguồn: trường
    /// <c>subscriptionType</c> của <c>AccountInfo</c> trong Agent SDK (tài liệu TypeScript SDK, đọc 10/12/2026), hoặc
    /// <c>authMethod</c> của <c>claude auth status</c> (API key thì <see cref="Console"/>).
    /// </summary>
    public enum AccountPlan
    {
        Unknown = 0,
        Free,
        Pro,
        Max,
        Ultra,
        Team,
        Enterprise,
        Console,
        Other,
    }

    public static class AccountPlanParser
    {
        /// <summary>Đổi chữ <c>subscriptionType</c> của Claude Code thành gói. Chữ lạ thành <see cref="AccountPlan.Other"/>, thiếu thành <see cref="AccountPlan.Unknown"/>.</summary>
        public static AccountPlan FromSubscriptionType(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return AccountPlan.Unknown;
            }

            string v = value!.Trim().ToLowerInvariant();
            if (v == "free" || v == "none")
            {
                return AccountPlan.Free;
            }

            if (v == "pro" || v.StartsWith("pro_", StringComparison.Ordinal) || v.StartsWith("pro-", StringComparison.Ordinal))
            {
                return AccountPlan.Pro;
            }

            if (v.StartsWith("max", StringComparison.Ordinal))
            {
                return AccountPlan.Max;
            }

            if (v.StartsWith("ultra", StringComparison.Ordinal))
            {
                return AccountPlan.Ultra;
            }

            if (v.StartsWith("team", StringComparison.Ordinal))
            {
                return AccountPlan.Team;
            }

            if (v.StartsWith("enterprise", StringComparison.Ordinal))
            {
                return AccountPlan.Enterprise;
            }

            if (v == "console" || v == "api")
            {
                return AccountPlan.Console;
            }

            return AccountPlan.Other;
        }

        /// <summary>Gói không dùng được Claude Code (chỉ gói Free).</summary>
        public static bool IsUsable(AccountPlan plan) => plan != AccountPlan.Free;
    }

    /// <summary>Một dòng trong danh sách chọn model ở Cài đặt.</summary>
    public sealed class ModelChoice
    {
        public ModelChoice(string id, string displayName, string description)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
            Description = description ?? string.Empty;
        }

        /// <summary>Giá trị truyền cho <c>--model</c>; đã qua <see cref="ClaudeRunPreferences.IsValidModelName"/>.</summary>
        public string Id { get; }

        public string DisplayName { get; }

        /// <summary>Một câu giải thích ngắn tiếng Việt; rỗng nếu chưa có.</summary>
        public string Description { get; }
    }

    /// <summary>Danh sách model cố định (dự phòng khi không hỏi được Claude Code) và câu giải thích tiếng Việt.</summary>
    public static class ClaudeModelCatalog
    {
        /// <summary>
        /// Tên tắt theo tài liệu model-config (đọc 10/12/2026): <c>opus</c>, <c>sonnet</c>, <c>haiku</c>, <c>fable</c>. Không có
        /// <c>default</c> (đó là "Theo Claude Code"), <c>best</c> và <c>opusplan</c> (không hợp cách chạy nền của add-in).
        /// </summary>
        public static IReadOnlyList<ModelChoice> Fallback { get; } = new[]
        {
            new ModelChoice("opus", "Opus", Describe("opus")),
            new ModelChoice("sonnet", "Sonnet", Describe("sonnet")),
            new ModelChoice("haiku", "Haiku", Describe("haiku")),
            new ModelChoice("fable", "Fable", Describe("fable")),
        };

        /// <summary>Câu giải thích tiếng Việt cho tên tắt đã biết; rỗng nếu chưa biết.</summary>
        public static string Describe(string id)
        {
            switch ((id ?? string.Empty).ToLowerInvariant())
            {
                case "opus":
                    return "Mạnh nhất, hợp việc vẽ phức tạp nhiều bước; chậm hơn và tốn hạn mức hơn.";
                case "sonnet":
                    return "Cân bằng giữa chất lượng và tốc độ, hợp phần lớn việc hằng ngày.";
                case "haiku":
                    return "Nhanh và nhẹ, hợp việc đơn giản; có thể kém hơn ở yêu cầu phức tạp.";
                case "fable":
                    return "Mô hình Fable của Anthropic; chỉ dùng được nếu gói tài khoản của bạn có.";
                default:
                    return string.Empty;
            }
        }
    }

    /// <summary>Gói tài khoản và danh sách model mà Claude Code báo. Không có email hay tên tổ chức.</summary>
    public sealed class ClaudeAccountInfo
    {
        public ClaudeAccountInfo(AccountPlan plan, IReadOnlyList<ModelChoice> models)
        {
            Plan = plan;
            Models = models ?? Array.Empty<ModelChoice>();
        }

        public AccountPlan Plan { get; }

        /// <summary>Danh sách model Claude Code báo (đã lọc tên lạ); rỗng nếu không báo.</summary>
        public IReadOnlyList<ModelChoice> Models { get; }
    }

    /// <summary>
    /// Hỏi Claude Code gói tài khoản và danh sách model. Mọi lỗi hoặc câu trả lời không nhận ra trả null ("chưa biết"), không
    /// ném lỗi, để add-in dùng cách dự phòng (danh sách model cố định, nhận ra gói Free lúc gửi tin).
    /// </summary>
    public interface IAccountInfoSource
    {
        System.Threading.Tasks.Task<ClaudeAccountInfo?> GetAsync(ClaudeInstallation installation, System.Threading.CancellationToken cancellationToken);
    }

    /// <summary>Đọc câu trả lời <c>initialize</c> của giao thức điều khiển (<c>control_response</c>). Chỉ lấy gói và model.</summary>
    public static class ControlResponseParser
    {
        /// <summary>
        /// <paramref name="line"/> là một dòng JSON từ stdout. Trả null nếu không phải <c>control_response</c> thành công khớp
        /// <paramref name="requestId"/>. Không giữ <c>email</c>, <c>organization</c> hay trường nào khác của <c>account</c>.
        /// </summary>
        public static ClaudeAccountInfo? TryParse(string? line, string requestId)
        {
            if (line == null)
            {
                return null;
            }

            string trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed[0] != '{' || !JsonParser.TryParse(trimmed, out JsonValue root) || root.Kind != JsonKind.Object)
            {
                return null;
            }

            if (root["type"].AsString != "control_response")
            {
                return null;
            }

            JsonValue envelope = root["response"];
            if (envelope["subtype"].AsString != "success" || envelope["request_id"].AsString != requestId)
            {
                return null;
            }

            JsonValue payload = envelope["response"];
            if (payload.Kind != JsonKind.Object)
            {
                return null;
            }

            AccountPlan plan = AccountPlanParser.FromSubscriptionType(payload["account"]["subscriptionType"].AsString);
            var models = new List<ModelChoice>();
            foreach (JsonValue model in payload["models"].Items)
            {
                string? value = model["value"].AsString;
                if (string.IsNullOrEmpty(value) || string.Equals(value, "default", StringComparison.OrdinalIgnoreCase)
                    || !ClaudeRunPreferences.IsValidModelName(value))
                {
                    continue;
                }

                if (models.Count >= ClaudeCodeLimits.MaxModelChoices)
                {
                    break;
                }

                string display = model["displayName"].AsString ?? string.Empty;
                display = display.Length == 0 || display.Length > 48 || HasControl(display) ? value! : display;
                models.Add(new ModelChoice(value!, display, ClaudeModelCatalog.Describe(value!)));
            }

            return new ClaudeAccountInfo(plan, models);
        }

        private static bool HasControl(string text)
        {
            foreach (char c in text)
            {
                if (char.IsControl(c))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
