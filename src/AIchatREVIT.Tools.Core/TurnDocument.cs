using System;
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// File khách đang xem lúc BẤM GỬI một tin, và những file khách đã trả lời trên thẻ trong lượt đó (chủ dự án chốt 24/12/2026:
    /// "Thêm thẻ hỏi"). <see cref="SentKey"/> null = lúc gửi không biết file (chưa mở file nào, Revit chưa sẵn sàng): không hỏi.
    /// Chỉ khung chat dựng; câu trả lời chỉ đến từ nút trên thẻ. Không lệnh hay tham số nào chạm tới.
    /// </summary>
    public sealed class TurnDocument
    {
        private readonly object _sync = new object();
        private readonly HashSet<string> _allowed = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _refused = new HashSet<string>(StringComparer.Ordinal);
        private string? _latestKey;
        private string? _latestTitle;

        public TurnDocument(string? key, string? title)
        {
            SentKey = key;
            SentTitle = title;
            _latestKey = key;
            _latestTitle = title;
            if (key != null)
            {
                _allowed.Add(key);
            }
        }

        public string? SentKey { get; }

        public string? SentTitle { get; }

        /// <summary>
        /// Lượt làm tiếp việc của lượt này ("Làm thật" sau xem trước, "Tiếp tục việc dở"): file đúng là file của lượt này (file khách
        /// đã đồng ý gần nhất, không có thì file lúc gửi), không phải file đang xem lúc bấm nút.
        /// </summary>
        public TurnDocument FollowUp()
        {
            lock (_sync)
            {
                return new TurnDocument(_latestKey, _latestTitle);
            }
        }

        internal bool Allows(string key)
        {
            lock (_sync)
            {
                return _allowed.Contains(key);
            }
        }

        internal bool Refused(string key)
        {
            lock (_sync)
            {
                return _refused.Contains(key);
            }
        }

        internal void Allow(string key, string? title)
        {
            lock (_sync)
            {
                _allowed.Add(key);
                _refused.Remove(key);
                _latestKey = key;
                _latestTitle = title;
            }
        }

        internal void Refuse(string key)
        {
            lock (_sync)
            {
                _refused.Add(key);
            }
        }
    }

    /// <summary>Nơi hỏi khách "ghi vào file này?" (<see cref="ApprovalBroker"/>). Mọi chuyện bất thường là false.</summary>
    public interface IFileSwitchConfirmation
    {
        bool ConfirmFileSwitch(string? currentTitle, string? sentTitle);
    }

    /// <summary>
    /// Khách đổi file SAU khi gửi tin, TRƯỚC khi lệnh ghi tới: lệnh ghi đầu tiên vào file mới phải được khách đồng ý trên thẻ. Thẻ này
    /// cộng thêm vào cổng an toàn (không thay thẻ nào, không đụng bộ đếm). Chốt đổi file lúc lệnh đang chờ vẫn là <see cref="DocumentGuard"/>.
    /// </summary>
    public sealed class FileSwitchGate
    {
        private readonly IFileSwitchConfirmation _confirmation;
        private volatile TurnDocument? _turn;

        public FileSwitchGate(IFileSwitchConfirmation confirmation)
        {
            _confirmation = confirmation ?? throw new ArgumentNullException(nameof(confirmation));
        }

        /// <summary>Khung chat báo khi một lượt bắt đầu; null = không biết file lúc gửi.</summary>
        public void StartChatTurn(TurnDocument? turn) => _turn = turn;

        /// <summary>Gọi trên luồng chính trước khi ghi. Ném <see cref="SafetyRefusalException"/> nếu khách không cho ghi vào file này.</summary>
        internal void Check(IRevitBackend backend)
        {
            TurnDocument? turn = _turn;
            string? target = backend.DocumentKey;
            if (turn?.SentKey == null || target == null || turn.Allows(target))
            {
                return;
            }

            if (turn.Refused(target))
            {
                throw new SafetyRefusalException(FileSwitchTexts.Declined, declinedByUser: true);
            }

            string? title = backend.DocumentTitle;
            if (!_confirmation.ConfirmFileSwitch(title, turn.SentTitle))
            {
                turn.Refuse(target);
                throw new SafetyRefusalException(FileSwitchTexts.Declined, declinedByUser: true);
            }

            DocumentGuard.Check(backend, target); // đổi file lúc thẻ đang mở: từ chối, câu đồng ý không dùng cho file khác
            turn.Allow(target, title);
        }
    }

    /// <summary>Chữ của thẻ "ghi vào file này?" (đề xuất, chờ chủ dự án duyệt) và câu trả cho trợ lý.</summary>
    public static class FileSwitchTexts
    {
        public const string Yes = "Ghi vào file này";

        public const string No = "Không";

        public const string Question = "Ghi vào file này không?";

        public const string Declined = "The user did not allow writing into the Revit file they are viewing now (they switched files after sending "
            + "the message). Nothing was changed. Do not retry; ask the user which file to work in.";

        public static string Switched(string? currentTitle) => "Bạn đã đổi sang file " + Name(currentTitle) + " sau khi gửi tin.";

        /// <summary>Phần giải thích của thẻ; không biết tên file lúc gửi thì chỉ còn câu hỏi.</summary>
        public static string Content(string? sentTitle) =>
            string.IsNullOrWhiteSpace(sentTitle) ? Question : "Lúc gửi tin bạn đang ở file " + Name(sentTitle) + ".\n" + Question;

        private static string Name(string? title)
        {
            string name = OneLineText.Flatten(title).Trim();
            if (name.Length == 0)
            {
                return "khác";
            }

            if (name.Length > ToolLimits.MaxRevitNameChars)
            {
                name = name.Substring(0, ToolLimits.MaxRevitNameChars) + "…";
            }

            return "\u00AB" + name + "\u00BB";
        }
    }
}
