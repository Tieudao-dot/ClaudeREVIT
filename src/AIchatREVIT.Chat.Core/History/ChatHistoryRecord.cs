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

    /// <summary>
    /// Một tin đã lưu: loại, chữ, có phải tin báo lỗi không, và giờ của tin (đợt UX 3, ý 11; tin lưu từ bản cũ không có giờ).
    /// Không lưu tên tài khoản.
    /// </summary>
    public sealed class ChatHistoryMessage
    {
        public ChatHistoryMessage(HistoryRole role, string text, bool isError = false, DateTimeOffset? time = null)
        {
            Time = time;
            Role = role;
            Text = text ?? string.Empty;
            IsError = isError;
        }

        public HistoryRole Role { get; }

        public string Text { get; }

        public bool IsError { get; }

        /// <summary>Lúc tin xuất hiện trong khung chat; null khi không biết. Không vào lời gửi Claude, nút Chép hay file xuất.</summary>
        public DateTimeOffset? Time { get; }
    }

    /// <summary>
    /// Một cuộc trò chuyện đã cất (đợt UX 2, đợt C, U16): có mã riêng (32 chữ số hex), tên lấy từ câu đầu của khách, lúc dùng gần nhất, các tin
    /// và mã phiên Claude (để nối lại nếu còn). Nằm trong cùng file lịch sử của file dự án nên không thêm đường dẫn hay tên file nào.
    /// </summary>
    public sealed class ArchivedConversation
    {
        public ArchivedConversation(string id, string title, DateTimeOffset updated)
        {
            Id = id;
            Title = title;
            Updated = updated;
        }

        public string Id { get; }

        /// <summary>Tên hiện ra trong danh sách; khách đổi được (đợt UX 2, đợt C).</summary>
        public string Title { get; set; }

        public DateTimeOffset Updated { get; }

        public string? SessionId { get; set; }

        public string? SessionCode { get; set; }

        public DateTimeOffset? SessionAt { get; set; }

        public List<ChatHistoryMessage> Messages { get; } = new List<ChatHistoryMessage>();

        internal static bool IsValidId(string? id) =>
            id != null && id.Length == 32 && id.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));

        internal ArchivedConversation Copy()
        {
            var copy = new ArchivedConversation(Id, Title, Updated) { SessionId = SessionId, SessionCode = SessionCode, SessionAt = SessionAt };
            copy.Messages.AddRange(Messages.Select(m => new ChatHistoryMessage(m.Role, m.Text, m.IsError, m.Time)));
            return copy;
        }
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

        /// <summary>
        /// Mã ngẫu nhiên của chính file lịch sử này (32 chữ số hex), đặt lúc tạo file và giữ qua mọi lần ghi lại. File bị xoá rồi tạo
        /// lại thì mã khác: cửa sổ Revit thứ hai nhận ra khách đã xoá. Khoá tuỳ chọn "file", định dạng số 1 không đổi; bản cũ bỏ qua và
        /// làm mất khoá này khi ghi (khi đó không kết luận gì).
        /// </summary>
        public string? FileId { get; set; }

        public DateTimeOffset LastOpened { get; set; }

        /// <summary>
        /// Tên do khách đặt cho cuộc đang mở (đợt UX 2, đợt C). Null: dùng tên tự đặt từ câu đầu của khách. Khoá tuỳ chọn "title" trong file, định dạng số 1 không đổi.
        /// </summary>
        public string? Title { get; set; }

        /// <summary>Mã phiên Claude Code của cuộc trò chuyện (null: lượt sau mở phiên mới).</summary>
        public string? SessionId { get; set; }

        /// <summary>Mã "nối lại được" lúc lưu mã phiên (<c>ClaudeCodeBackend.ResumeCode</c>).</summary>
        public string? SessionCode { get; set; }

        /// <summary>Lần cuối phiên Claude được dùng (để không nối lại phiên quá <see cref="HistoryLimits.HistoryKeepDays"/> ngày).</summary>
        public DateTimeOffset? SessionAt { get; set; }

        public List<ChatHistoryMessage> Messages { get; } = new List<ChatHistoryMessage>();

        /// <summary>Các cuộc trò chuyện đã cất (đợt UX 2, đợt C, U16), mới nhất đứng đầu. File cũ không có khoá "archived" thì danh sách rỗng.</summary>
        public List<ArchivedConversation> Archived { get; } = new List<ArchivedConversation>();

        private static JsonValue MessagesToJson(IEnumerable<ChatHistoryMessage> list)
        {
            JsonValue messages = JsonValue.NewArray();
            foreach (ChatHistoryMessage message in list)
            {
                JsonValue item = JsonValue.NewObject().Add("role", RoleName(message.Role)).Add("text", message.Text);
                if (message.IsError)
                {
                    item.Add("error", true);
                }

                // Khoá tuỳ chọn (định dạng số 1 không đổi): bản cũ bỏ qua khoá này.
                if (message.Time.HasValue)
                {
                    item.Add("time", Stamp(message.Time.Value));
                }

                messages.Append(item);
            }

            return messages;
        }

        /// <summary>Đọc danh sách tin; một tin sai thì null (cả danh sách coi như hỏng).</summary>
        private static List<ChatHistoryMessage>? ParseMessages(JsonValue array)
        {
            var list = new List<ChatHistoryMessage>();
            foreach (JsonValue item in array.Items)
            {
                string? text = item["text"].AsString;
                HistoryRole? role = ParseRole(item["role"].AsString);
                if (text == null || !role.HasValue)
                {
                    return null;
                }

                // Giờ hỏng (không phải chữ, sai dạng) thì coi như tin không có giờ, không làm hỏng việc nạp.
                list.Add(new ChatHistoryMessage(role.Value, text, item["error"].AsBoolean == true, ParseStamp(item["time"].AsString)));
            }

            return list;
        }

        internal JsonValue ToJson()
        {
            JsonValue messages = MessagesToJson(Messages);

            JsonValue root = JsonValue.NewObject()
                .Add("format", CurrentFormat)
                .Add("creationGuid", CreationGuid)
                .Add("lastOpened", Stamp(LastOpened))
                .Add("sessionId", SessionId)
                .Add("sessionCode", SessionCode)
                .Add("sessionAt", SessionAt.HasValue ? Stamp(SessionAt.Value) : null);
            root.Add("messages", messages);
            if (!string.IsNullOrEmpty(Title))
            {
                root.Add("title", Title);
            }

            if (FileId != null)
            {
                root.Add("file", FileId);
            }

            if (Archived.Count > 0)
            {
                JsonValue archived = JsonValue.NewArray();
                foreach (ArchivedConversation conversation in Archived)
                {
                    JsonValue item = JsonValue.NewObject()
                        .Add("id", conversation.Id)
                        .Add("title", conversation.Title)
                        .Add("updated", Stamp(conversation.Updated))
                        .Add("sessionId", conversation.SessionId)
                        .Add("sessionCode", conversation.SessionCode)
                        .Add("sessionAt", conversation.SessionAt.HasValue ? Stamp(conversation.SessionAt.Value) : null);
                    item.Add("messages", MessagesToJson(conversation.Messages));
                    archived.Append(item);
                }

                root.Add("archived", archived);
            }

            return root;
        }

        /// <summary>Đọc từ JSON; sai định dạng thì null (file hỏng).</summary>
        internal static ChatHistoryRecord? FromJson(JsonValue root) => FromJson(root, out _);

        /// <summary><paramref name="partlyDamaged"/>: có cuộc đã cất hỏng bị bỏ.</summary>
        internal static ChatHistoryRecord? FromJson(JsonValue root, out bool partlyDamaged)
        {
            partlyDamaged = false;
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
                FileId = ArchivedConversation.IsValidId(root["file"].AsString) ? root["file"].AsString : null,
            };

            List<ChatHistoryMessage>? active = ParseMessages(root["messages"]);
            if (active == null)
            {
                return null;
            }

            record.Messages.AddRange(active);
            string? ownTitle = root["title"].AsString;
            if (!string.IsNullOrWhiteSpace(ownTitle) && ownTitle!.Length <= HistoryLimits.TitleMaxChars + 1)
            {
                string cleanOwn = ChatHistoryController.CleanTitle(ownTitle, HistoryLimits.TitleMaxChars + 1);
                record.Title = cleanOwn.Length == 0 ? null : cleanOwn; // file do chương trình khác ghi: gọn thành một dòng
            }

            // Đợt UX 2, đợt C (U16): cuộc đã cất. Một cuộc hỏng thì bỏ riêng cuộc đó, không làm hỏng cuộc đang mở. Số cuộc không cắt lúc đọc hay lúc
            // ghi (chỉ lúc khách gửi tin đầu của cuộc mới).
            JsonValue list = root["archived"];
            partlyDamaged = list.Kind != JsonKind.Array && list.Kind != JsonKind.Missing && list.Kind != JsonKind.Null;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonValue item in list.Items)
            {
                string? id = item["id"].AsString;
                string? title = item["title"].AsString;
                DateTimeOffset? updated = ParseStamp(item["updated"].AsString);
                List<ChatHistoryMessage>? messages = item["messages"].Kind == JsonKind.Array ? ParseMessages(item["messages"]) : null;
                if (!ArchivedConversation.IsValidId(id) || title == null || !updated.HasValue || messages == null || messages.Count == 0 || !seen.Add(id!))
                {
                    partlyDamaged = true;
                    continue;
                }

                string cleanTitle = ChatHistoryController.CleanTitle(title, HistoryLimits.TitleMaxChars + 1); // +1: dấu "…" của tên tự đặt
                var conversation = new ArchivedConversation(id!, cleanTitle.Length == 0 ? ChatTexts.ConversationUntitled : cleanTitle, updated.Value)
                {
                    SessionId = IsSessionId(item["sessionId"].AsString) ? item["sessionId"].AsString : null,
                    SessionCode = item["sessionCode"].AsString,
                    SessionAt = ParseStamp(item["sessionAt"].AsString),
                };
                if (messages.Count > HistoryLimits.HistoryMaxMessages)
                {
                    messages.RemoveRange(0, messages.Count - HistoryLimits.HistoryMaxMessages);
                }

                conversation.Messages.AddRange(messages);
                record.Archived.Add(conversation);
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
                Title = Title,
                FileId = FileId,
            };
            copy.Messages.AddRange(Messages.Select(m => new ChatHistoryMessage(m.Role, m.Text, m.IsError, m.Time)));
            copy.Archived.AddRange(Archived.Select(a => a.Copy()));
            return copy;
        }
    }
}
