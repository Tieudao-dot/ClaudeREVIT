using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Chat.History
{
    /// <summary>Loại tin trong file lịch sử (khớp ba loại tin của khung chat).</summary>
    public enum HistoryRole
    {
        User,
        Assistant,
        System,
    }

    /// <summary>Một tin đã lưu: loại, chữ, có phải tin báo lỗi không. Không lưu giờ hay tên tài khoản.</summary>
    public sealed class ChatHistoryMessage
    {
        public ChatHistoryMessage(HistoryRole role, string text, bool isError = false)
        {
            Role = role;
            Text = text ?? string.Empty;
            IsError = isError;
        }

        public HistoryRole Role { get; }

        public string Text { get; }

        public bool IsError { get; }
    }

    /// <summary>
    /// Nội dung một file lịch sử (<c>history\&lt;mã&gt;.json</c>). Không có đường dẫn hay tên file dự án, không có thông tin đăng
    /// nhập; chỉ có: mã tạo file (để nhận ra file khác cùng đường dẫn), lần mở gần nhất, mã phiên Claude kèm mã "nối lại được" và
    /// lúc dùng phiên gần nhất, các tin.
    /// </summary>
    public sealed class ChatHistoryRecord
    {
        /// <summary>Định dạng file; đổi cấu trúc thì tăng số này (file định dạng khác coi như hỏng).</summary>
        public const int CurrentFormat = 1;

        public string? CreationGuid { get; set; }

        public DateTimeOffset LastOpened { get; set; }

        /// <summary>Mã phiên Claude Code của cuộc trò chuyện (null: lượt sau mở phiên mới).</summary>
        public string? SessionId { get; set; }

        /// <summary>Mã "nối lại được" lúc lưu mã phiên (<c>ClaudeCodeBackend.ResumeCode</c>).</summary>
        public string? SessionCode { get; set; }

        /// <summary>Lần cuối phiên Claude được dùng (để không nối lại phiên quá <see cref="HistoryLimits.HistoryKeepDays"/> ngày).</summary>
        public DateTimeOffset? SessionAt { get; set; }

        public List<ChatHistoryMessage> Messages { get; } = new List<ChatHistoryMessage>();

        internal JsonValue ToJson()
        {
            JsonValue messages = JsonValue.NewArray();
            foreach (ChatHistoryMessage message in Messages)
            {
                JsonValue item = JsonValue.NewObject().Add("role", RoleName(message.Role)).Add("text", message.Text);
                if (message.IsError)
                {
                    item.Add("error", true);
                }

                messages.Append(item);
            }

            JsonValue root = JsonValue.NewObject()
                .Add("format", CurrentFormat)
                .Add("creationGuid", CreationGuid)
                .Add("lastOpened", Stamp(LastOpened))
                .Add("sessionId", SessionId)
                .Add("sessionCode", SessionCode)
                .Add("sessionAt", SessionAt.HasValue ? Stamp(SessionAt.Value) : null);
            root.Add("messages", messages);
            return root;
        }

        /// <summary>Đọc từ JSON; sai định dạng thì null (file hỏng).</summary>
        internal static ChatHistoryRecord? FromJson(JsonValue root)
        {
            if (root.Kind != JsonKind.Object || root["format"].AsInt64 != CurrentFormat || root["messages"].Kind != JsonKind.Array)
            {
                return null;
            }

            DateTimeOffset? lastOpened = ParseStamp(root["lastOpened"].AsString);
            if (!lastOpened.HasValue)
            {
                return null;
            }

            var record = new ChatHistoryRecord
            {
                CreationGuid = root["creationGuid"].AsString,
                LastOpened = lastOpened.Value,
                SessionId = IsSessionId(root["sessionId"].AsString) ? root["sessionId"].AsString : null,
                SessionCode = root["sessionCode"].AsString,
                SessionAt = ParseStamp(root["sessionAt"].AsString),
            };

            foreach (JsonValue item in root["messages"].Items)
            {
                string? text = item["text"].AsString;
                HistoryRole? role = ParseRole(item["role"].AsString);
                if (text == null || !role.HasValue)
                {
                    return null;
                }

                record.Messages.Add(new ChatHistoryMessage(role.Value, text, item["error"].AsBoolean == true));
            }

            return record;
        }

        /// <summary>
        /// Mã phiên đọc từ file có dùng được cho <c>--resume &lt;mã&gt;</c> không (bước test N7). Quy tắc nằm ở một chỗ,
        /// <see cref="AIchatREVIT.Agent.ClaudeSessionId.IsValid"/>, dùng chung với <c>ClaudeCodeBackend.RestoreConversation</c> và
        /// dòng lệnh <c>claude</c> (bước khép K3). Mã không hợp lệ thì bỏ mã phiên (Claude bắt đầu phiên mới), vẫn hiện các tin.
        /// </summary>
        internal static bool IsSessionId(string? value) => AIchatREVIT.Agent.ClaudeSessionId.IsValid(value);

        /// <summary>Độ dài tối đa của mã phiên đọc từ file (số kỹ thuật, theo <c>ClaudeSessionId.MaxChars</c>).</summary>
        internal const int MaxSessionIdChars = AIchatREVIT.Agent.ClaudeSessionId.MaxChars;

        internal static string RoleName(HistoryRole role)
        {
            switch (role)
            {
                case HistoryRole.User:
                    return "user";
                case HistoryRole.Assistant:
                    return "assistant";
                default:
                    return "system";
            }
        }

        private static HistoryRole? ParseRole(string? name)
        {
            switch (name)
            {
                case "user":
                    return HistoryRole.User;
                case "assistant":
                    return HistoryRole.Assistant;
                case "system":
                    return HistoryRole.System;
                default:
                    return null;
            }
        }

        private static string Stamp(DateTimeOffset value) =>
            value.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

        private static DateTimeOffset? ParseStamp(string? text)
        {
            if (text != null && DateTimeOffset.TryParseExact(
                text, "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset value))
            {
                return value;
            }

            return null;
        }

        internal ChatHistoryRecord Copy()
        {
            var copy = new ChatHistoryRecord
            {
                CreationGuid = CreationGuid,
                LastOpened = LastOpened,
                SessionId = SessionId,
                SessionCode = SessionCode,
                SessionAt = SessionAt,
            };
            copy.Messages.AddRange(Messages.Select(m => new ChatHistoryMessage(m.Role, m.Text, m.IsError)));
            return copy;
        }
    }
}
