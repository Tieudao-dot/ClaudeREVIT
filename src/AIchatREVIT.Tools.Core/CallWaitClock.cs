using System;
using System.Diagnostics;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt LV1 (gộp bước): đồng hồ của MỘT lệnh đang chạy trên luồng chính, để thời gian khách đọc thẻ xác nhận trong khung chat KHÔNG tính
    /// vào hạn chờ lệnh (<see cref="ToolLimits.FinishTimeout"/>, <see cref="ToolLimits.RunStepsTimeout"/>). Trước đây hai thẻ liền nhau
    /// (tối đa 2 × 210 giây) dài hơn hạn 240 giây, nên khách đọc chậm thì Claude nhận "chưa rõ kết quả" dù lệnh vẫn chạy sau khi khách bấm.
    /// <para>
    /// <see cref="MainThreadDispatcher{TContext}"/> tạo đồng hồ khi bắt đầu chạy lệnh và đặt nó làm đồng hồ hiện tại của luồng;
    /// <see cref="ApprovalBroker"/> gọi <see cref="Pause"/> quanh lúc chờ khách. Thời gian dừng được trừ khỏi hạn tối đa
    /// <see cref="ToolLimits.ApprovalPauseBudget"/> (ba thẻ): đọc thẻ quá lâu hơn mức đó thì phần dư tính vào hạn như thường, nên tổng thời
    /// gian tường của một lệnh vẫn bị chặn (<see cref="ToolLimits.ClaudeToolTimeout"/> đã cộng sẵn khoảng này).
    /// </para>
    /// </summary>
    internal sealed class CallWaitClock
    {
        [ThreadStatic]
        private static CallWaitClock? _current;

        private readonly object _gate = new object();
        private readonly Stopwatch _clock = new Stopwatch();
        private readonly TimeSpan _budget;
        private TimeSpan _paused;
        private TimeSpan _pauseStarted;
        private int _depth;
        private bool _ever;

        public CallWaitClock(TimeSpan budget)
        {
            _budget = budget < TimeSpan.Zero ? TimeSpan.Zero : budget;
        }

        /// <summary>Đã từng dừng (có khách đọc thẻ) trong lệnh này.</summary>
        public bool EverPaused
        {
            get
            {
                lock (_gate)
                {
                    return _ever;
                }
            }
        }

        /// <summary>Lệnh đang chờ khách ngay lúc này.</summary>
        public bool IsPaused
        {
            get
            {
                lock (_gate)
                {
                    return _depth > 0;
                }
            }
        }

        /// <summary>Thời gian lệnh đã chạy, không tính thời gian khách đọc thẻ (tối đa <see cref="ToolLimits.ApprovalPauseBudget"/>).</summary>
        public TimeSpan ActiveElapsed
        {
            get
            {
                lock (_gate)
                {
                    TimeSpan paused = _paused + (_depth > 0 ? _clock.Elapsed - _pauseStarted : TimeSpan.Zero);
                    if (paused > _budget)
                    {
                        paused = _budget;
                    }

                    return _clock.Elapsed - paused;
                }
            }
        }

        /// <summary>Đặt <paramref name="clock"/> làm đồng hồ hiện tại của luồng này tới khi <see cref="IDisposable.Dispose"/>.</summary>
        public static IDisposable Enter(CallWaitClock clock) => new Scope(clock);

        /// <summary>
        /// Bắt đầu thời gian chờ khách (lệnh đang chạy trên luồng này, nếu có); <see cref="IDisposable.Dispose"/> khi khách đã trả lời hay thẻ hết giờ.
        /// Không có lệnh nào đang chạy (test dựng trực tiếp) thì không làm gì.
        /// </summary>
        public static IDisposable Pause()
        {
            CallWaitClock? clock = _current;
            if (clock == null)
            {
                return NoPause.Instance;
            }

            lock (clock._gate)
            {
                if (clock._depth++ == 0)
                {
                    clock._pauseStarted = clock._clock.Elapsed;
                }

                clock._ever = true;
            }

            return new PauseToken(clock);
        }

        private void Resume()
        {
            lock (_gate)
            {
                if (_depth > 0 && --_depth == 0)
                {
                    _paused += _clock.Elapsed - _pauseStarted;
                }
            }
        }

        private sealed class Scope : IDisposable
        {
            private readonly CallWaitClock? _previous;

            public Scope(CallWaitClock clock)
            {
                // Đồng hồ chỉ chạy từ lúc luồng chính bắt đầu việc (thời gian chờ Revit rảnh đã có hạn riêng, BusyTimeout).
                lock (clock._gate)
                {
                    clock._clock.Restart();
                }

                _previous = _current;
                _current = clock;
            }

            public void Dispose() => _current = _previous;
        }

        private sealed class PauseToken : IDisposable
        {
            private CallWaitClock? _clock;

            public PauseToken(CallWaitClock clock)
            {
                _clock = clock;
            }

            public void Dispose()
            {
                CallWaitClock? clock = System.Threading.Interlocked.Exchange(ref _clock, null);
                clock?.Resume();
            }
        }

        private sealed class NoPause : IDisposable
        {
            public static readonly NoPause Instance = new NoPause();

            public void Dispose()
            {
            }
        }
    }
}
