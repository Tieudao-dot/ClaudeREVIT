using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>Hàng đợi chuyển lệnh sang luồng chính: thứ tự, thời gian chờ (đồng hồ giả), "đã hết giờ thì không chạy muộn".</summary>
    public class DispatcherTests
    {
        private static readonly TimeSpan Start = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan Finish = TimeSpan.FromSeconds(240);

        [Fact]
        public async Task Work_RunsOnMainThread_AndReturnsResult()
        {
            using (var main = new FakeMainThread())
            {
                var dispatcher = new MainThreadDispatcher<string>(main, Start, Finish);
                main.OnRaise = () => dispatcher.Drain("ctx");
                Thread? ranOn = null;
                string result = await dispatcher.InvokeAsync(ctx =>
                {
                    ranOn = Thread.CurrentThread;
                    return ctx + "-ok";
                }, CancellationToken.None);
                Assert.Equal("ctx-ok", result);
                Assert.Same(main.Thread, ranOn);
            }
        }

        [Fact]
        public async Task Busy_TimesOut_AndTheWorkNeverRunsLater()
        {
            var clock = new FakeClock();
            var signal = new CountingSignal();
            var dispatcher = new MainThreadDispatcher<int>(signal, Start, Finish, clock.Delay);
            int ran = 0;
            Task<int> call = dispatcher.InvokeAsync(ctx => Interlocked.Increment(ref ran), CancellationToken.None);

            // Revit bận: không ai gọi Drain. Đồng hồ chạy hết 60 giây (từng bước 1 giây, mỗi bước Raise lại).
            for (int i = 0; i < 60; i++)
            {
                clock.WaitForTimers();
                clock.Advance(TimeSpan.FromSeconds(1));
            }

            RevitBusyException busy = await Assert.ThrowsAsync<RevitBusyException>(() => call);
            Assert.Contains("Revit is busy", busy.Message);
            Assert.Contains("will not run later", busy.Message);
            Assert.True(signal.Raises >= 2, "Phải gọi Raise lại trong lúc chờ");

            // Revit rảnh lại: việc đã bỏ không được chạy.
            Assert.Equal(0, dispatcher.Drain(0));
            Assert.Equal(0, ran);
            Assert.Equal(0, dispatcher.PendingCount);
        }

        [Fact]
        public async Task StartedJustBeforeTimeout_IsAwaitedNormally()
        {
            var clock = new FakeClock();
            var signal = new CountingSignal();
            var dispatcher = new MainThreadDispatcher<int>(signal, Start, Finish, clock.Delay);
            using (var release = new ManualResetEventSlim())
            using (var started = new ManualResetEventSlim())
            {
                Task<int> call = dispatcher.InvokeAsync(ctx =>
                {
                    started.Set();
                    release.Wait(TimeSpan.FromSeconds(10));
                    return 42;
                }, CancellationToken.None);

                for (int i = 0; i < 59; i++)
                {
                    clock.WaitForTimers();
                    clock.Advance(TimeSpan.FromSeconds(1));
                }

                // Giây cuối: Revit nhận việc (đang chạy) rồi đồng hồ mới hết. Việc đã chạy thì bên chờ chờ nó xong.
                clock.WaitForTimers();
                Task drain = Task.Run(() => dispatcher.Drain(0));
                Assert.True(started.Wait(TimeSpan.FromSeconds(5)));
                clock.Advance(TimeSpan.FromSeconds(1));
                release.Set();
                await drain;
                Assert.Equal(42, await call);
            }
        }

        [Fact]
        public async Task CancelledBeforeStart_NeverRuns()
        {
            var clock = new FakeClock();
            var dispatcher = new MainThreadDispatcher<int>(new CountingSignal(), Start, Finish, clock.Delay);
            using (var cancel = new CancellationTokenSource())
            {
                int ran = 0;
                Task<int> call = dispatcher.InvokeAsync(ctx => Interlocked.Increment(ref ran), cancel.Token);
                clock.WaitForTimers();
                cancel.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
                Assert.Equal(0, dispatcher.Drain(0));
                Assert.Equal(0, ran);
            }
        }

        [Fact]
        public async Task ExceptionInWork_GoesToCaller_AndDrainDoesNotThrow()
        {
            var signal = new CountingSignal();
            var dispatcher = new MainThreadDispatcher<int>(signal, Start, Finish);
            Task<int> call = dispatcher.InvokeAsync<int>(ctx => throw new ToolException("hỏng"), CancellationToken.None);
            SpinWait.SpinUntil(() => dispatcher.PendingCount == 1, 5000);
            Assert.Equal(1, dispatcher.Drain(0));
            ToolException error = await Assert.ThrowsAsync<ToolException>(() => call);
            Assert.Equal("hỏng", error.Message);
        }

        [Fact]
        public async Task StillRunningAfterFinishTimeout_ReportsUnknownOutcome()
        {
            var clock = new FakeClock();
            var dispatcher = new MainThreadDispatcher<int>(new CountingSignal(), Start, Finish, clock.Delay);
            using (var release = new ManualResetEventSlim())
            using (var started = new ManualResetEventSlim())
            {
                // Các hạn chờ thật dưới đây chỉ để test không treo, đặt rộng cho máy CI bận; điều được kiểm chạy theo đồng hồ giả.
                Task<int> call = dispatcher.InvokeAsync(ctx =>
                {
                    started.Set();
                    release.Wait(TimeSpan.FromSeconds(60));
                    return 1;
                }, CancellationToken.None);
                SpinWait.SpinUntil(() => dispatcher.PendingCount == 1, 5000);
                // Luồng riêng (đóng vai luồng chính của Revit): không phải xếp hàng chờ thread pool.
                Task drain = Task.Factory.StartNew(() => dispatcher.Drain(0), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                try
                {
                    // Bên chờ chuyển sang chờ xong (đồng hồ 240 giây) rồi mới đẩy đồng hồ.
                    Assert.True(started.Wait(TimeSpan.FromSeconds(30)));
                    clock.WaitForTimerDueAfter(Finish);
                    clock.Advance(Finish);
                    ToolException error = await Assert.ThrowsAsync<OutcomeUnknownException>(() => call);
                    Assert.Contains("outcome is unknown", error.Message);
                }
                finally
                {
                    release.Set();
                    await drain;
                }
            }
        }

        [Fact]
        public async Task Shutdown_FailsPendingWork_AndRejectsNewWork()
        {
            var clock = new FakeClock();
            var dispatcher = new MainThreadDispatcher<int>(new CountingSignal(), Start, Finish, clock.Delay);
            int ran = 0;
            Task<int> call = dispatcher.InvokeAsync(ctx => Interlocked.Increment(ref ran), CancellationToken.None);
            clock.WaitForTimers();
            dispatcher.Shutdown();
            // Đồng hồ giả không tự chạy: nếu Shutdown quên huỷ việc đang chờ, lời gọi treo mãi. Báo đỏ thay vì treo.
            Assert.True(await Task.WhenAny(call, Task.Delay(TimeSpan.FromSeconds(10))) == call, "Shutdown không huỷ việc đang chờ");
            ToolException error = await Assert.ThrowsAsync<ToolException>(() => call);
            Assert.Equal(ToolErrors.Closing, error.Message);
            await Assert.ThrowsAsync<ToolException>(() => dispatcher.InvokeAsync(ctx => 1, CancellationToken.None));
            Assert.Equal(0, dispatcher.Drain(0));
            Assert.Equal(0, ran);
            Assert.True(dispatcher.IsClosed);
        }

        [Fact]
        public async Task ManyCallers_RunInOrder_OneAtATime()
        {
            using (var main = new FakeMainThread())
            {
                var dispatcher = new MainThreadDispatcher<int>(main, Start, Finish);
                main.Busy = true;
                main.OnRaise = () => dispatcher.Drain(0);
                var order = new List<int>();
                int running = 0;
                int maxRunning = 0;
                var calls = new List<Task<int>>();
                for (int i = 0; i < 20; i++)
                {
                    int n = i;
                    calls.Add(dispatcher.InvokeAsync(ctx =>
                    {
                        int now = Interlocked.Increment(ref running);
                        maxRunning = Math.Max(maxRunning, now);
                        order.Add(n);
                        Interlocked.Decrement(ref running);
                        return n;
                    }, CancellationToken.None));
                    SpinWait.SpinUntil(() => dispatcher.PendingCount == n + 1, 5000);
                }

                main.Busy = false;
                main.Raise();
                int[] results = await Task.WhenAll(calls);
                Assert.Equal(Enumerable.Range(0, 20), results);
                Assert.Equal(Enumerable.Range(0, 20), order);
                Assert.Equal(1, maxRunning);
            }
        }

        [Fact]
        public void Drain_NeverThrows_EvenIfWorkThrowsNonToolException()
        {
            var dispatcher = new MainThreadDispatcher<int>(new CountingSignal(), Start, Finish);
            Task<int> call = dispatcher.InvokeAsync<int>(ctx => throw new InvalidOperationException("x"), CancellationToken.None);
            SpinWait.SpinUntil(() => dispatcher.PendingCount == 1, 5000);
            Assert.Equal(1, dispatcher.Drain(0));
            Assert.Throws<AggregateException>(() => call.Wait(TimeSpan.FromSeconds(5)));
        }

        [Fact]
        public void Timeouts_ComeFromOnePlace()
        {
            // Con số khách gặp ("Revit đang bận" sau 60 giây) nằm ở ToolLimits; FinishTimeout phải nhỏ hơn thời gian Claude Code chờ.
            Assert.Equal(TimeSpan.FromSeconds(60), ToolLimits.BusyTimeout);
            Assert.True(ToolLimits.BusyTimeout + ToolLimits.FinishTimeout <= ToolLimits.ClaudeToolTimeout);
        }

        private sealed class CountingSignal : IMainThreadSignal
        {
            private int _raises;

            public int Raises => Volatile.Read(ref _raises);

            public void Raise() => Interlocked.Increment(ref _raises);
        }
    }
}
