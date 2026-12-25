using System;
using System.Collections.Generic;
using System.Threading;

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
        /// Lượt làm tiếp việc của lượt này ("Làm thật" sau xem trước, "Tiếp tục việc dở"): file đúng là file việc đang làm thật sự (file của
        /// lệnh ghi được cho phép gần nhất, chưa ghi gì thì file lúc gửi), không phải file đang xem lúc bấm nút. Null khi không biết file
        /// (bên gọi lấy file lúc bấm nút).
        /// </summary>
        public TurnDocument? FollowUp()
        {
            lock (_sync)
            {
                return _latestKey == null ? null : new TurnDocument(_latestKey, _latestTitle);
            }
        }

        /// <summary>Một lệnh ghi được phép vào file này (không hỏi vì đã cho phép): việc đang làm ở file này.</summary>
        internal void Use(string key, string? title)
        {
            lock (_sync)
            {
                _latestKey = key;
                _latestTitle = title;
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
        bool ConfirmFileSwitch(string? currentTitle, string? sentTitle, CancellationToken stop);
    }

    /// <summary>
    /// Khách đổi file SAU khi gửi tin, TRƯỚC khi lệnh ghi tới: lệnh ghi đầu tiên vào file mới phải được khách đồng ý trên thẻ. Thẻ này
    /// cộng thêm vào cổng an toàn (không thay thẻ nào, không đụng bộ đếm). Chốt đổi file lúc lệnh đang chờ vẫn là <see cref="DocumentGuard"/>.
    /// </summary>
    public sealed class FileSwitchGate
    {
        private readonly IFileSwitchConfirmation _confirmation;
        private volatile ChatTurn? _turn;

        public FileSwitchGate(IFileSwitchConfirmation confirmation)
        {
            _confirmation = confirmation ?? throw new ArgumentNullException(nameof(confirmation));
            _misses = (confirmation as ApprovalBroker)?.Misses ?? new CardMissMemory();
            _auto = (confirmation as ApprovalBroker)?.Auto;
        }

        private readonly AutoTurn? _auto;

        private readonly CardMissMemory _misses;

        /// <summary>
        /// Khung chat báo khi một lượt bắt đầu; <paramref name="turn"/> null = không biết file lúc gửi. <paramref name="stop"/> là lệnh Dừng
        /// của lượt đó.
        /// </summary>
        public void StartChatTurn(TurnDocument? turn, CancellationToken stop = default)
        {
            _turn = new ChatTurn(turn, stop);
            _misses.Reset();
        }

        /// <summary>Lượt đang chạy, ToolService lấy lúc lệnh TỚI để lệnh còn sót của lượt cũ không được xét theo lượt mới.</summary>
        internal object? CurrentTurn => _turn;

        /// <summary>
        /// Lượt đang chạy là lượt "Tự động" mà lệnh này tới từ một lượt trước (hay lượt đã Dừng): không chạy, kể cả lệnh đọc, để lệnh còn
        /// sót không được tự đồng ý (vd gửi ảnh view) theo công tắc của lượt mới.
        /// </summary>
        internal bool IsLeftOverInAutomaticTurn(object? arrived)
        {
            ChatTurn? current = _turn;
            return arrived != null && _auto?.IsOn == true && (!ReferenceEquals(arrived, current) || current!.Stop.IsCancellationRequested);
        }

        /// <summary>
        /// Gọi trên luồng chính trước khi ghi. Ném <see cref="SafetyRefusalException"/> nếu lệnh thuộc một lượt trước, hay khách không cho ghi
        /// vào file này.
        /// </summary>
        /// <param name="arrived">Lượt đang chạy lúc lệnh tới (<see cref="CurrentTurn"/>); null = chưa có lượt nào.</param>
        internal void Check(IRevitBackend backend, object? arrived = null, string? tool = null)
        {
            ChatTurn? current = _turn;
            if (arrived != null && !ReferenceEquals(arrived, current))
            {
                throw new SafetyRefusalException(FileSwitchTexts.EarlierTurn, declinedByUser: false);
            }

            TurnDocument? turn = current?.Document;
            string? target = backend.DocumentKey;
            if (turn?.SentKey == null || target == null)
            {
                return;
            }

            if (turn.Allows(target))
            {
                turn.Use(target, backend.DocumentTitle);
                return;
            }

            // Lượt "Tự động" (quyết định tự chọn của luồng chính 25/12): không hỏi và cũng không ghi sang file khác.
            if (_auto?.IsOn == true)
            {
                _auto.NoteFileRefused(backend.DocumentTitle);
                throw new SafetyRefusalException(FileSwitchTexts.AutomaticRefused, declinedByUser: false);
            }

            CancellationToken stop = current!.Stop;
            if (turn.Refused(target) || stop.IsCancellationRequested) // đã Dừng: không mở thêm thẻ, không ghi
            {
                throw new SafetyRefusalException(FileSwitchTexts.Declined, declinedByUser: true);
            }

            string? title = backend.DocumentTitle;
            var cards = new CardLog();
            bool agreed;
            using (CardTrace.Into(cards))
            {
                agreed = _confirmation.ConfirmFileSwitch(title, turn.SentTitle, stop);
            }

            if (!agreed && cards.CouldNotAsk && !stop.IsCancellationRequested)
            {
                // Chưa hỏi được: không ghi nhớ là khách từ chối file này, lần sau hỏi lại.
                throw new SafetyRefusalException(_misses.Miss(tool ?? string.Empty), declinedByUser: false, cardNotAsked: true);
            }

            if (!agreed || stop.IsCancellationRequested)
            {
                turn.Refuse(target);
                throw new SafetyRefusalException(FileSwitchTexts.Declined, declinedByUser: true);
            }

            DocumentGuard.Check(backend, target); // đổi file lúc thẻ đang mở: từ chối, câu đồng ý không dùng cho file khác
            turn.Allow(target, title);
        }

        private sealed class ChatTurn
        {
            public ChatTurn(TurnDocument? document, CancellationToken stop)
            {
                Document = document;
                Stop = stop;
            }

            public TurnDocument? Document { get; }

            public CancellationToken Stop { get; }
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

        public const string AutomaticRefused = "Automatic mode: the user switched to another Revit file after sending the message, and automatic mode "
            + "never writes into a file other than the one the message was sent from. Nothing was changed. Do not retry; say so in your report.";

        public const string EarlierTurn = "This command belongs to an earlier message that was stopped or has finished. Nothing was changed. "
            + "Do not retry it unless the user asks again.";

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
