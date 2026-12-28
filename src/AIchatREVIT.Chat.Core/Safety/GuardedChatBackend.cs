using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;

namespace AIchatREVIT.Chat.Safety
{
    /// <summary>Nguồn thông báo cho khung chat từ phần an toàn (giai đoạn 4): "Revit đang bận", "kết nối đã dừng"…</summary>
    public interface IChatNoticeSource
    {
        /// <summary>Thông báo cần hiện ở đầu lượt mới (thông báo đến lúc không có lượt nào, và tình trạng còn kéo dài).</summary>
        IReadOnlyList<string> TakeTurnStartNotices();

        /// <summary>Nghe thông báo trong lúc một lượt đang chạy. Dispose để thôi nghe.</summary>
        IDisposable Subscribe(Action<string> onNotice);
    }

    /// <summary>
    /// Chỗ gom thông báo (add-in gửi vào từ luồng nền: nhật ký lệnh, MCP server). Có lượt đang chạy thì chuyển ngay cho khung
    /// chat; không có thì giữ lại (tối đa <see cref="MaxPending"/>) để hiện ở đầu lượt sau. Tình trạng kéo dài (vd kết nối với
    /// Claude đã dừng) đặt bằng <see cref="SetCondition"/>: hiện ở đầu mọi lượt tới khi gỡ.
    /// </summary>
    public sealed class ChatNoticeHub : IChatNoticeSource
    {
        /// <summary>Số thông báo giữ chờ lượt sau (số kỹ thuật).</summary>
        public const int MaxPending = 5;

        private readonly object _gate = new object();
        private readonly List<string> _pending = new List<string>();
        private readonly Dictionary<string, string> _conditions = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly List<Action<string>> _listeners = new List<Action<string>>();

        public void Post(string notice)
        {
            if (string.IsNullOrWhiteSpace(notice))
            {
                return;
            }

            Action<string>[] listeners;
            lock (_gate)
            {
                listeners = _listeners.ToArray();
                if (listeners.Length == 0)
                {
                    if (!_pending.Contains(notice))
                    {
                        _pending.Add(notice);
                        if (_pending.Count > MaxPending)
                        {
                            _pending.RemoveAt(0);
                        }
                    }

                    return;
                }
            }

            foreach (Action<string> listener in listeners)
            {
                try
                {
                    listener(notice);
                }
                catch (Exception)
                {
                    // Khung chat lỗi không làm hỏng nơi gửi.
                }
            }
        }

        /// <summary>Đặt (hoặc gỡ, khi <paramref name="notice"/> null) một tình trạng kéo dài, hiện ở đầu mọi lượt.</summary>
        public void SetCondition(string key, string? notice)
        {
            lock (_gate)
            {
                if (notice == null)
                {
                    _conditions.Remove(key);
                }
                else
                {
                    _conditions[key] = notice;
                }
            }
        }

        public IReadOnlyList<string> TakeTurnStartNotices()
        {
            lock (_gate)
            {
                var result = new List<string>(_conditions.Values);
                foreach (string notice in _pending)
                {
                    if (!result.Contains(notice))
                    {
                        result.Add(notice);
                    }
                }

                _pending.Clear();
                return result;
            }
        }

        public IDisposable Subscribe(Action<string> onNotice)
        {
            if (onNotice == null)
            {
                throw new ArgumentNullException(nameof(onNotice));
            }

            lock (_gate)
            {
                _listeners.Add(onNotice);
            }

            return new Subscription(this, onNotice);
        }

        private void Unsubscribe(Action<string> onNotice)
        {
            lock (_gate)
            {
                _listeners.Remove(onNotice);
            }
        }

        private sealed class Subscription : IDisposable
        {
            private ChatNoticeHub? _hub;
            private readonly Action<string> _listener;

            public Subscription(ChatNoticeHub hub, Action<string> listener)
            {
                _hub = hub;
                _listener = listener;
            }

            public void Dispose()
            {
                Interlocked.Exchange(ref _hub, null)?.Unsubscribe(_listener);
            }
        }
    }

    /// <summary>
    /// Bọc bên trả lời thật (Claude Code) bằng hai luật của giai đoạn 4, không phải sửa khung chat:
    /// <list type="bullet">
    /// <item>người dùng chưa đồng ý màn hình lần chạy đầu thì không lượt nào được chạy (không gì được gửi tới Claude);</item>
    /// <item>thông báo của phần an toàn ("Revit đang bận", "kết nối với Claude đã dừng") hiện trong khung chat;</item>
    /// <item>bước test tổng thể: báo cổng an toàn lúc một lượt bắt đầu (<paramref name="turnStarted"/>), để cổng cộng dồn số phần
    /// tử các lệnh ghi trong một lượt.</item>
    /// </list>
    /// </summary>
    public sealed class GuardedChatBackend : IChatBackend
    {
        private readonly IChatBackend _inner;
        private readonly Func<bool> _accepted;
        private readonly IChatNoticeSource? _notices;
        private readonly Action? _turnStarted;

        /// <param name="accepted">Người dùng đã đồng ý hết các bước của màn hình lần chạy đầu chưa (đọc mỗi lượt).</param>
        /// <param name="turnStarted">Gọi khi một lượt được phép chạy, trước khi gửi gì tới Claude (add-in: cổng an toàn đếm lại từ 0).</param>
        public GuardedChatBackend(IChatBackend inner, Func<bool> accepted, IChatNoticeSource? notices = null, Action? turnStarted = null)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _accepted = accepted ?? throw new ArgumentNullException(nameof(accepted));
            _notices = notices;
            _turnStarted = turnStarted;
        }

        public string ModeDescription => _inner.ModeDescription;

        public async Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (sink == null)
            {
                throw new ArgumentNullException(nameof(sink));
            }

            bool accepted;
            try
            {
                accepted = _accepted();
            }
            catch (Exception)
            {
                accepted = false;
            }

            if (!accepted)
            {
                throw new ChatBackendException(FirstRunTexts.MustAcceptFirst);
            }

            // Lượt mới: cổng an toàn đếm lại số phần tử cộng dồn. Lỗi ở đây để lọt ra: không chạy lượt khi không chắc cổng đã
            // biết lượt mới (cổng chưa biết thì vẫn cộng dồn tiếp, tức chặt hơn chứ không lỏng hơn).
            // Lượt add-in tự gửi để làm tiếp (chế độ "Tự động") vẫn là việc của tin trước: không đặt lại bộ đếm (chặt hơn).
            if (!request.ContinuesTurn)
            {
                _turnStarted?.Invoke();
            }

            if (_notices == null)
            {
                await _inner.RunTurnAsync(request, sink, cancellationToken).ConfigureAwait(false);
                return;
            }

            // Mỗi thông báo hiện một lần trong một lượt: Claude gọi nhiều lệnh cùng gặp "Revit đang bận" hay "chưa mở dự án" thì
            // khung chat không lặp cùng một câu (giai đoạn 7).
            var shown = new HashSet<string>(StringComparer.Ordinal);
            Action<string> report = notice =>
            {
                lock (shown)
                {
                    if (!shown.Add(notice))
                    {
                        return;
                    }
                }

                sink.ReportNotice(notice);
            };

            foreach (string notice in _notices.TakeTurnStartNotices())
            {
                report(notice);
            }

            using (_notices.Subscribe(report))
            {
                await _inner.RunTurnAsync(request, sink, cancellationToken).ConfigureAwait(false);
            }
        }

        public void ResetConversation() => _inner.ResetConversation();
    }
}
