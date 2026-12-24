using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Cách đánh thức luồng chính của Revit. Bản thật (add-in) gọi <c>ExternalEvent.Raise()</c>; Revit gọi lại
    /// <see cref="MainThreadDispatcher{TContext}.Drain"/> trên luồng chính khi rảnh.
    /// </summary>
    public interface IMainThreadSignal
    {
        void Raise();
    }

    /// <summary>
    /// Luồng chính đang chạy dở một việc của hàng đợi nào đó. Lệnh chờ khách bấm thẻ thì bơm tin nhắn, Revit có thể gọi một
    /// ExternalEvent khác chen vào: hàng đợi mở file (việc A4) xem cờ này để không mở tài liệu giữa một lệnh đang chạy.
    /// </summary>
    public static class MainThreadDrain
    {
        [ThreadStatic]
        private static int _depth;

        public static bool Active => _depth > 0;

        internal static void Enter() => _depth++;

        internal static void Leave() => _depth--;
    }

    /// <summary>
    /// Hàng đợi chuyển lệnh từ luồng nền (MCP server) sang luồng chính của Revit. Luật:
    /// <list type="bullet">
    /// <item>Luồng nền chỉ xếp việc và chờ; không gọi Revit API. Việc chỉ chạy bên trong <see cref="Drain"/>, do Revit gọi
    /// trên luồng chính (ExternalEvent).</item>
    /// <item>Revit không nhận việc trong <see cref="StartTimeout"/> thì việc bị huỷ hẳn: trạng thái chuyển sang "bỏ" bằng một
    /// phép so-và-đổi nguyên tử, nên dù Revit rảnh ngay sau đó, việc đã bỏ không bao giờ chạy muộn.</item>
    /// <item>Việc đã bắt đầu thì không huỷ được giữa chừng (Revit API không cho); quá <see cref="FinishTimeout"/> thì thôi chờ
    /// và báo "chưa rõ kết quả".</item>
    /// <item><see cref="Drain"/> không bao giờ ném exception ra Revit.</item>
    /// </list>
    /// </summary>
    public sealed class MainThreadDispatcher<TContext>
    {
        /// <summary>Khoảng gọi lại Raise khi còn chờ (số kỹ thuật, khách không thấy): phòng lần Raise trước bị Revit bỏ qua.</summary>
        public static readonly TimeSpan RaiseRetryInterval = TimeSpan.FromSeconds(1);

        private readonly object _gate = new object();
        private readonly Queue<WorkItem> _queue = new Queue<WorkItem>();
        private readonly IMainThreadSignal _signal;
        private readonly Func<TimeSpan, CancellationToken, Task> _delay;
        private readonly ThreadLocal<bool> _draining = new ThreadLocal<bool>();
        private readonly TimeSpan _approvalPauseBudget;
        private bool _closed;

        public MainThreadDispatcher(IMainThreadSignal signal, TimeSpan startTimeout, TimeSpan finishTimeout, Func<TimeSpan, CancellationToken, Task>? delay = null,
            TimeSpan? approvalPauseBudget = null)
        {
            _signal = signal ?? throw new ArgumentNullException(nameof(signal));
            if (startTimeout <= TimeSpan.Zero || finishTimeout <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(startTimeout));
            }

            StartTimeout = startTimeout;
            FinishTimeout = finishTimeout;
            _delay = delay ?? Task.Delay;
            _approvalPauseBudget = approvalPauseBudget ?? ToolLimits.ApprovalPauseBudget;
        }

        public TimeSpan StartTimeout { get; }

        public TimeSpan FinishTimeout { get; }

        /// <summary>Số việc đang nằm trong hàng đợi (kể cả việc đã bỏ chưa dọn).</summary>
        public int PendingCount
        {
            get
            {
                lock (_gate)
                {
                    return _queue.Count;
                }
            }
        }

        public bool IsClosed
        {
            get
            {
                lock (_gate)
                {
                    return _closed;
                }
            }
        }

        /// <summary>
        /// Xếp một việc cho luồng chính và chờ kết quả. Lỗi trả về luôn là <see cref="ToolException"/> (hoặc huỷ).
        /// <paramref name="finishTimeout"/> (đợt LV1, gộp bước): hạn chạy riêng của việc này thay cho <see cref="FinishTimeout"/> (lệnh dài như
        /// <c>run_steps</c>). Thời gian khách đọc thẻ xác nhận (<see cref="CallWaitClock"/>) không tính vào hạn, tới mức tối đa ghi ở đồng hồ.
        /// </summary>
        public async Task<T> InvokeAsync<T>(Func<TContext, T> work, CancellationToken cancellation, TimeSpan? finishTimeout = null)
        {
            if (work == null)
            {
                throw new ArgumentNullException(nameof(work));
            }

            TimeSpan finish = finishTimeout ?? FinishTimeout;
            if (finish <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(finishTimeout));
            }

            var item = new WorkItem<T>(work, _approvalPauseBudget);
            lock (_gate)
            {
                if (_closed)
                {
                    throw new ToolException(ToolErrors.Closing);
                }

                _queue.Enqueue(item);
            }

            RaiseSafely();

            // 1. Chờ Revit nhận việc, gọi lại Raise mỗi RaiseRetryInterval.
            TimeSpan waited = TimeSpan.Zero;
            while (!item.HasStarted)
            {
                if (cancellation.IsCancellationRequested || waited >= StartTimeout || item.IsAbandoned)
                {
                    if (item.TryAbandon())
                    {
                        if (item.ClosedReason != null)
                        {
                            throw new ToolException(item.ClosedReason);
                        }

                        if (cancellation.IsCancellationRequested)
                        {
                            throw new OperationCanceledException(ToolErrors.Cancelled, cancellation);
                        }

                        throw new RevitBusyException(ToolErrors.Busy(StartTimeout));
                    }

                    if (!item.HasStarted)
                    {
                        // Đã bị bỏ trước đó (Shutdown): kết quả nằm trong Completion.
                        break;
                    }

                    // Thua cuộc đua: Revit vừa nhận việc đúng lúc hết giờ. Việc đang chạy, chờ nó xong như bình thường.
                    break;
                }

                TimeSpan step = StartTimeout - waited;
                if (step > RaiseRetryInterval)
                {
                    step = RaiseRetryInterval;
                }

                using (var stepCancel = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
                {
                    Task timer = _delay(step, stepCancel.Token);
                    Task first = await Task.WhenAny(item.Started, item.Completion, timer).ConfigureAwait(false);
                    stepCancel.Cancel();
                    if (first == timer)
                    {
                        waited += step;
                        if (!item.HasStarted && waited < StartTimeout && !cancellation.IsCancellationRequested)
                        {
                            RaiseSafely();
                        }
                    }
                }
            }

            // 2. Việc đã chạy (hoặc đã bị bỏ vì Revit đóng): chờ xong.
            using (var finishCancel = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            {
                Task timer = _delay(finish, finishCancel.Token);
                Task first = await Task.WhenAny(item.Completion, timer).ConfigureAwait(false);

                // Đợt LV1 (gộp bước): lệnh từng chờ khách đọc thẻ thì thời gian đó không tính vào hạn. Hết hạn mà còn đang chờ khách, hoặc đã
                // chờ khách một lúc, thì tính lại hạn còn lại theo đồng hồ của lệnh. Lệnh chưa từng chờ khách: không đổi gì so với trước.
                while (first != item.Completion && !item.Completion.IsCompleted && item.Clock.EverPaused && !cancellation.IsCancellationRequested)
                {
                    TimeSpan left = finish - item.Clock.ActiveElapsed;
                    if (left <= TimeSpan.Zero)
                    {
                        // Hết hạn, kể cả khi còn thẻ đang mở: thời gian đọc thẻ chỉ được trừ tới ApprovalPauseBudget.
                        break;
                    }

                    TimeSpan slice = left > RaiseRetryInterval ? RaiseRetryInterval : left;
                    using (var sliceCancel = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
                    {
                        Task sliceTimer = _delay(slice, sliceCancel.Token);
                        first = await Task.WhenAny(item.Completion, sliceTimer).ConfigureAwait(false);
                        sliceCancel.Cancel();
                    }
                }

                finishCancel.Cancel();
                if (first != item.Completion && !item.Completion.IsCompleted)
                {
                    if (cancellation.IsCancellationRequested && item.HasStarted)
                    {
                        // Revit đã bắt đầu chạy (vd hộp xác nhận xoá đang mở) thì không huỷ được nữa: không được báo "chưa chạy,
                        // không đổi gì" như khi huỷ trước lúc chạy.
                        throw new OutcomeUnknownException(ToolErrors.CancelledWhileRunning);
                    }

                    cancellation.ThrowIfCancellationRequested();
                    throw new OutcomeUnknownException(ToolErrors.StillRunning(finish));
                }
            }

            return await item.Result.ConfigureAwait(false);
        }

        /// <summary>
        /// Chạy mọi việc đang chờ. Chỉ gọi trên luồng chính của Revit (từ <c>IExternalEventHandler.Execute</c>). Không ném
        /// exception: lỗi của từng việc được trả về cho bên đang chờ việc đó.
        /// </summary>
        public int Drain(TContext context)
        {
            if (_draining.Value)
            {
                // Vào lại trên cùng luồng (một việc đang chờ khách bấm thẻ bằng cách bơm tin nhắn, Revit gọi lại ExternalEvent): không chạy
                // việc khác chen vào giữa. Việc còn nằm trong hàng đợi, vòng ngoài sẽ lấy khi việc đang chờ xong.
                return 0;
            }

            _draining.Value = true;
            MainThreadDrain.Enter();
            try
            {
                return DrainCore(context);
            }
            finally
            {
                MainThreadDrain.Leave();
                _draining.Value = false;
            }
        }

        private int DrainCore(TContext context)
        {
            int ran = 0;
            while (true)
            {
                WorkItem? item;
                lock (_gate)
                {
                    item = _queue.Count > 0 ? _queue.Dequeue() : null;
                }

                if (item == null)
                {
                    return ran;
                }

                try
                {
                    if (item.TryStart())
                    {
                        ran++;
                        item.Run(context);
                    }
                }
                catch (Exception ex)
                {
                    // Run đã tự bắt lỗi của việc; đây chỉ là lưới an toàn cuối cùng để không ném gì ra Revit.
                    item.Fail(ex);
                }
            }
        }

        /// <summary>Revit đóng: không nhận việc mới, việc chưa chạy nhận lỗi "Revit đang đóng".</summary>
        public void Shutdown()
        {
            List<WorkItem> pending;
            lock (_gate)
            {
                _closed = true;
                pending = new List<WorkItem>(_queue);
                _queue.Clear();
            }

            foreach (WorkItem item in pending)
            {
                item.Close(ToolErrors.Closing);
            }
        }

        private void RaiseSafely()
        {
            try
            {
                _signal.Raise();
            }
            catch (Exception)
            {
                // Raise lỗi (Revit đang đóng…): việc sẽ hết giờ và báo "Revit đang bận" như bình thường.
            }
        }

        private abstract class WorkItem
        {
            private const int Pending = 0;
            private const int Running = 1;
            private const int Abandoned = 2;

            private readonly TaskCompletionSource<bool> _started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            private int _state;

            public Task Started => _started.Task;

            public bool HasStarted => Volatile.Read(ref _state) == Running;

            public bool IsAbandoned => Volatile.Read(ref _state) == Abandoned;

            public string? ClosedReason { get; private set; }

            /// <summary>Đồng hồ của lệnh: thời gian khách đọc thẻ không tính vào hạn chạy.</summary>
            public abstract CallWaitClock Clock { get; }

            public abstract Task Completion { get; }

            /// <summary>Luồng chính giành quyền chạy. Thành công đúng một lần, và chỉ khi việc chưa bị bỏ.</summary>
            public bool TryStart()
            {
                if (Interlocked.CompareExchange(ref _state, Running, Pending) != Pending)
                {
                    return false;
                }

                _started.TrySetResult(true);
                return true;
            }

            /// <summary>Bên chờ bỏ việc. Thành công đúng một lần, và chỉ khi việc chưa chạy: việc đã bỏ không bao giờ chạy.</summary>
            public bool TryAbandon() => Interlocked.CompareExchange(ref _state, Abandoned, Pending) == Pending;

            public void Close(string reason)
            {
                ClosedReason = reason;
                if (TryAbandon())
                {
                    Fail(new ToolException(reason));
                }
            }

            public abstract void Run(TContext context);

            public abstract void Fail(Exception ex);
        }

        private sealed class WorkItem<T> : WorkItem
        {
            private readonly Func<TContext, T> _work;
            private readonly TaskCompletionSource<T> _done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly CallWaitClock _clock;

            public WorkItem(Func<TContext, T> work, TimeSpan approvalPauseBudget)
            {
                _work = work;
                _clock = new CallWaitClock(approvalPauseBudget);
            }

            public override CallWaitClock Clock => _clock;

            public override Task Completion => _done.Task;

            public Task<T> Result => _done.Task;

            public override void Run(TContext context)
            {
                try
                {
                    using (CallWaitClock.Enter(_clock))
                    {
                        _done.TrySetResult(_work(context));
                    }
                }
                catch (Exception ex)
                {
                    _done.TrySetException(ex);
                }
            }

            public override void Fail(Exception ex) => _done.TrySetException(ex);
        }
    }
}
