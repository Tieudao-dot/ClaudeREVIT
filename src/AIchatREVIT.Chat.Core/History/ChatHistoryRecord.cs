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
        /// Mã phiên đọc từ file có dùng được cho <c>--resume &lt;mã&gt;</c> không: 1–128 ký tự chữ cái Latin, chữ số, <c>-</c>,
        /// <c>_</c>, <c>.</c>, không bắt đầu bằng <c>-</c>. Claude Code dùng mã dạng UUID. File lịch sử nằm ngoài add-in (người
        /// khác hay phần mềm khác sửa được): mã lạ như <c>--settings=…</c> mà đưa nguyên vào dòng lệnh thì Claude Code (giá trị của
        /// <c>--resume</c> là tuỳ chọn) sẽ hiểu thành một cờ riêng. Mã không hợp lệ thì bỏ mã phiên (Claude bắt đầu phiên mới), vẫn
        /// hiện các tin (bước test N7).
        /// </summary>
        internal static bool IsSessionId(string? value)
        {
            if (string.IsNullOrEmpty(value) || value!.Length > MaxSessionIdChars || value[0] == '-' || value[0] == '.')
            {
                return false;
            }

            foreach (char c in value)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_' || c == '.';
                if (!ok)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Độ dài tối đa của mã phiên đọc từ file (số kỹ thuật; mã UUID dài 36 ký tự).</summary>
        internal const int MaxSessionIdChars = 128;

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
