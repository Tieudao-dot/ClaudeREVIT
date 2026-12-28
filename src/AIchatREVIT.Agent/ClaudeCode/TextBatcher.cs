using System;
using System.Diagnostics;
using System.Text;
using System.Threading;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Gom các mẩu chữ tới dồn dập (Claude Code gửi từng vài ký tự) rồi đẩy vào khung chat nhiều nhất một lần mỗi
    /// <c>interval</c>: khung chat dựng lại định dạng cả tin mỗi lần thêm chữ, đẩy từng mẩu sẽ làm Revit giật (lỗi 8 của
    /// bước test giai đoạn 1). Mẩu đầu tiên đẩy ngay. Thứ tự chữ luôn giữ nguyên.
    /// </summary>
    public sealed class TextBatcher : IDisposable
    {
        private readonly object _gate = new object();
        private readonly Action<string> _flush;
        private readonly TimeSpan _interval;
        private readonly StringBuilder _pending = new StringBuilder();
        private readonly Stopwatch _sinceFlush = new Stopwatch();
        private readonly Timer _timer;
        private bool _timerArmed;
        private bool _disposed;

        public TextBatcher(Action<string> flush, TimeSpan interval)
        {
            _flush = flush ?? throw new ArgumentNullException(nameof(flush));
            _interval = interval;
            _timer = new Timer(_ => Flush(), null, Timeout.Infinite, Timeout.Infinite);
        }

        /// <summary>Số lần đã đẩy chữ (để test).</summary>
        public int FlushCount { get; private set; }

        public void Add(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _pending.Append(text);
                if (!_sinceFlush.IsRunning || _sinceFlush.Elapsed >= _interval)
                {
                    FlushLocked();
                    return;
                }

                if (!_timerArmed)
                {
                    _timerArmed = true;
                    TimeSpan wait = _interval - _sinceFlush.Elapsed;
                    _timer.Change((long)Math.Max(1, wait.TotalMilliseconds), Timeout.Infinite);
                }
            }
        }

        /// <summary>Đẩy ngay phần đang gom (cuối lượt, hoặc trước khi đổi trạng thái).</summary>
        public void Flush()
        {
            lock (_gate)
            {
                if (!_disposed)
                {
                    FlushLocked();
                }
            }
        }

        /// <summary>Đẩy phần còn lại rồi thôi nhận chữ.</summary>
        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                FlushLocked();
                _disposed = true;
                _timer.Dispose();
            }
        }

        /// <summary>Bỏ phần đang gom, thôi nhận chữ (lượt bị huỷ).</summary>
        public void Discard()
        {
            lock (_gate)
            {
                _pending.Clear();
                _disposed = true;
                _timer.Dispose();
            }
        }

        private void FlushLocked()
        {
            _timerArmed = false;
            if (_pending.Length == 0)
            {
                return;
            }

            string text = _pending.ToString();
            _pending.Clear();
            _sinceFlush.Restart();
            FlushCount++;
            _flush(text);
        }
    }
}
