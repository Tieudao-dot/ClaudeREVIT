using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1Rs
{
    /// <summary>
    /// Đợt LV1 (gộp bước), việc giao thêm từ test LV1-AT: thời gian khách đọc thẻ KHÔNG tính vào hạn chờ lệnh. Hai thẻ liền nhau (tối đa
    /// 2 × 210 giây) dài hơn <see cref="ToolLimits.FinishTimeout"/> (240 giây): trước đây khách đọc chậm thì Claude nhận "chưa rõ kết quả" dù lệnh vẫn
    /// chạy sau khi khách bấm Đồng ý. Thời gian đọc thẻ chỉ được trừ tới <see cref="ToolLimits.ApprovalPauseBudget"/>; hạn Claude Code chờ
    /// (<see cref="ToolLimits.ClaudeToolTimeout"/>) tính từ các hằng số, có cộng phần đó.
    /// </summary>
    public sealed class ApprovalPauseTests : IDisposable
    {
        private readonly FakeMainThread _main = new FakeMainThread();
        private readonly FakeRevit _revit;
        private readonly List<IDisposable> _toDispose = new List<IDisposable>();

        public ApprovalPauseTests()
        {
            _revit = new FakeRevit { MainThread = _main.Thread };
        }

        public void Dispose()
        {
            foreach (IDisposable d in _toDispose)
            {
                d.Dispose();
            }

            _main.Dispose();
        }

        private MainThreadDispatcher<IRevitBackend> Dispatcher(TimeSpan finish, TimeSpan budget, Func<TimeSpan, CancellationToken, Task>? delay = null)
        {
            var dispatcher = new MainThreadDispatcher<IRevitBackend>(_main, TimeSpan.FromSeconds(20), finish, delay, budget);
            _main.OnRaise = () => dispatcher.Drain(_revit);
            return dispatcher;
        }

        /// <summary>
        /// Đồng hồ hạn chạy chỉ bắt đầu đếm sau khi <paramref name="waitingForCustomer"/> xong (việc đã tới chỗ chờ khách). Trước đó máy bận
        /// (biên dịch lần đầu, hết lượt CPU) có thể ăn hết hạn vài trăm ms trước khi thẻ kịp hiện. Nhịp chờ Revit nhận việc không đổi.
        /// </summary>
        private static Func<TimeSpan, CancellationToken, Task> TimeoutStartsWhen(Task waitingForCustomer) => async (span, cancel) =>
        {
            if (span != MainThreadDispatcher<IRevitBackend>.RaiseRetryInterval)
            {
                await Task.WhenAny(waitingForCustomer, Task.Delay(TimeSpan.FromSeconds(30), cancel));
            }

            await Task.Delay(span, cancel);
        };

        // ----- đồng hồ / hàng đợi -----

        // Các test dưới đây không đo "mất bao lâu" (máy CI bận làm số đo nhảy): việc bên trong chờ một cờ do test bật SAU khi bên chờ đã trả lời,
        // nên "bên chờ có thôi chờ khi việc còn chưa xong hay không" quyết định đúng sai, không phụ thuộc tốc độ máy.

        [Fact]
        public async Task TimeSpentWaitingForTheCustomer_IsNotCountedAgainstTheFinishTimeout()
        {
            MainThreadDispatcher<IRevitBackend> dispatcher = Dispatcher(TimeSpan.FromMilliseconds(600), TimeSpan.FromSeconds(10));
            int result = await dispatcher.InvokeAsync(backend =>
            {
                using (CallWaitClock.Pause())
                {
                    Thread.Sleep(1800); // khách đọc thẻ: gấp ba hạn chạy
                }

                return 42;
            }, CancellationToken.None);
            Assert.Equal(42, result);
        }

        [Fact]
        public async Task TimeSpentRunning_StillCounts_EvenAfterTheCustomerAnswered()
        {
            using (var release = new ManualResetEventSlim())
            {
                MainThreadDispatcher<IRevitBackend> dispatcher = Dispatcher(TimeSpan.FromMilliseconds(300), TimeSpan.FromSeconds(10));
                var started = Stopwatch.StartNew();
                await Assert.ThrowsAsync<OutcomeUnknownException>(() => dispatcher.InvokeAsync(backend =>
                {
                    using (CallWaitClock.Pause())
                    {
                        Thread.Sleep(100);
                    }

                    release.Wait(TimeSpan.FromSeconds(30)); // chạy thật quá hạn: bên chờ phải thôi chờ trong lúc việc còn chạy
                    return 1;
                }, CancellationToken.None));
                long elapsed = started.ElapsedMilliseconds;
                release.Set();
                Assert.True(elapsed >= 300, "bên chờ thôi chờ quá sớm: " + elapsed);
            }
        }

        [Fact]
        public async Task WithoutAnyPause_TheFinishTimeoutIsUnchanged()
        {
            using (var release = new ManualResetEventSlim())
            {
                MainThreadDispatcher<IRevitBackend> dispatcher = Dispatcher(TimeSpan.FromMilliseconds(300), TimeSpan.FromSeconds(10));
                var started = Stopwatch.StartNew();
                await Assert.ThrowsAsync<OutcomeUnknownException>(() => dispatcher.InvokeAsync(backend =>
                {
                    release.Wait(TimeSpan.FromSeconds(30));
                    return 1;
                }, CancellationToken.None));
                long elapsed = started.ElapsedMilliseconds;
                release.Set();
                Assert.True(elapsed >= 250, "bên chờ thôi chờ quá sớm: " + elapsed);
            }
        }

        [Fact]
        public async Task WaitingForTheCustomerBeyondTheBudget_CountsAgainstTheTimeout_SoTheWallClockIsBounded()
        {
            // Hạn 300 ms + chỉ được trừ 200 ms thời gian đọc thẻ: lệnh kẹt ở một thẻ không ai bấm thì bên chờ vẫn thôi chờ (sau khoảng 0,5 giây),
            // trong lúc việc còn đang chờ khách (chưa được bật cờ).
            using (var release = new ManualResetEventSlim())
            {
                var waiting = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                MainThreadDispatcher<IRevitBackend> dispatcher = Dispatcher(TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(200),
                    TimeoutStartsWhen(waiting.Task));
                var started = Stopwatch.StartNew();
                await Assert.ThrowsAsync<OutcomeUnknownException>(() => dispatcher.InvokeAsync(backend =>
                {
                    using (CallWaitClock.Pause())
                    {
                        waiting.TrySetResult(true);
                        release.Wait(TimeSpan.FromSeconds(30));
                    }

                    return 1;
                }, CancellationToken.None));
                long elapsed = started.ElapsedMilliseconds;
                release.Set();
                Assert.True(elapsed >= 450, "bên chờ thôi chờ quá sớm: " + elapsed); // 300 + 200 ms (trừ sai số của đồng hồ hệ thống)
            }
        }

        [Fact]
        public async Task ALongerPerCallTimeout_ReplacesTheQueueTimeout_ForThatCallOnly()
        {
            // Ghi lại các hạn mà hàng đợi đặt (bỏ các nhịp 1 giây lúc chờ Revit nhận việc): biết chắc mỗi lệnh dùng hạn nào.
            var finishTimers = new List<TimeSpan>();
            MainThreadDispatcher<IRevitBackend> dispatcher = Dispatcher(TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(1), (span, cancel) =>
            {
                if (span != MainThreadDispatcher<IRevitBackend>.RaiseRetryInterval)
                {
                    lock (finishTimers)
                    {
                        finishTimers.Add(span);
                    }
                }

                return Task.Delay(span, cancel);
            });
            Assert.Equal(7, await dispatcher.InvokeAsync(backend =>
            {
                Thread.Sleep(600);
                return 7;
            }, CancellationToken.None, TimeSpan.FromSeconds(10)));
            // Việc thứ hai chỉ xong sau khi bên chờ đã trả lời. Cho nó ngủ một khoảng cố định thì máy bận (hạn 200 ms đến muộn) thấy việc đã
            // xong và trả kết quả thật, không ném gì.
            using (var release = new ManualResetEventSlim())
            {
                await Assert.ThrowsAsync<OutcomeUnknownException>(() => dispatcher.InvokeAsync(backend =>
                {
                    release.Wait(TimeSpan.FromSeconds(30));
                    return 7;
                }, CancellationToken.None));
                release.Set();
            }

            lock (finishTimers)
            {
                Assert.Equal(new[] { TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(200) }, finishTimers);
            }

            Assert.Throws<ArgumentOutOfRangeException>(() => dispatcher.InvokeAsync(backend => 1, CancellationToken.None, TimeSpan.Zero).GetAwaiter().GetResult());
        }

        [Fact]
        public void ThePauseIsPerCall_ItIsNotLeftOnTheThread_AndNoCallMeansNoPause()
        {
            using (CallWaitClock.Pause())
            {
                // Không có lệnh nào đang chạy trên luồng này (test dựng trực tiếp): không làm gì, không ném.
            }

            var clock = new CallWaitClock(TimeSpan.FromSeconds(5));
            using (CallWaitClock.Enter(clock))
            {
                Assert.False(clock.EverPaused);
                using (CallWaitClock.Pause())
                {
                    Assert.True(clock.IsPaused);
                    using (CallWaitClock.Pause()) // lồng: tính một lần
                    {
                        Assert.True(clock.IsPaused);
                    }

                    Assert.True(clock.IsPaused);
                }

                Assert.False(clock.IsPaused);
                Assert.True(clock.EverPaused);
            }

            using (CallWaitClock.Pause()) // ra khỏi lệnh: không còn đồng hồ
            {
                Assert.False(clock.IsPaused);
            }
        }

        // ----- qua thẻ thật -----

        private sealed class SlowSurface : IApprovalSurface
        {
            private readonly TimeSpan? _delay;
            private readonly TaskCompletionSource<ApprovalResponse> _manual = new TaskCompletionSource<ApprovalResponse>(TaskCreationOptions.RunContinuationsAsynchronously);

            /// <param name="delay">Khách bấm Đồng ý sau chừng này; null = không ai bấm cho tới khi test gọi <see cref="Answer"/>.</param>
            public SlowSurface(TimeSpan? delay)
            {
                _delay = delay;
            }

            public int Shown;

            private readonly TaskCompletionSource<bool> _presented = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            /// <summary>Xong khi thẻ đầu tiên đã hiện.</summary>
            public Task Presented => _presented.Task;

            public void Answer() => _manual.TrySetResult(new ApprovalResponse(0, false));

            public Task<ApprovalResponse>? Present(ApprovalRequest request, CancellationToken cancel)
            {
                Interlocked.Increment(ref Shown);
                _presented.TrySetResult(true);
                return _delay.HasValue
                    ? Task.Delay(_delay.Value).ContinueWith(_ => new ApprovalResponse(0, false), TaskScheduler.Default)
                    : _manual.Task;
            }
        }

        private ToolService Service(MainThreadDispatcher<IRevitBackend> dispatcher, SlowSurface surface)
        {
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(30));
            broker.Attach(surface, () => true);
            return new ToolService(dispatcher, new SafetyPolicyGate(broker));
        }

        [Fact]
        public async Task TwoSlowCardsInOneCall_ClaudeStillGetsTheRealResult_NotAnUnknownOutcome()
        {
            MainThreadDispatcher<IRevitBackend> dispatcher = Dispatcher(TimeSpan.FromMilliseconds(1000), TimeSpan.FromSeconds(10));
            var surface = new SlowSurface(TimeSpan.FromMilliseconds(900)); // mỗi thẻ gần hết hạn; hai thẻ vượt hạn gần gấp đôi
            // Một lệnh thử xin hai thẻ liên tiếp (xoá, rồi xoá nữa).
            ToolSpec twoCards = new ToolSpec("lv1rs_two_cards", "test", new ObjectSchema(), true, true, args => context =>
            {
                context.Gate.Review(new WriteIntent("lv1rs_two_cards", 1, true, "xoá 1"));
                SafetyDecision second = context.Gate.Review(new WriteIntent("lv1rs_two_cards", 1, true, "xoá 2"));
                return JsonValue.NewObject().Add("second_allowed", second.Allowed);
            });
            var tools = ToolCatalog.CreateAll().Concat(new[] { twoCards }).ToList();
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(30));
            broker.Attach(surface, () => true);
            var svc = new ToolService(dispatcher, new SafetyPolicyGate(broker), tools);
            McpToolResult result = await svc.CallToolAsync("lv1rs_two_cards", JsonValue.NewObject(), CancellationToken.None);
            Assert.False(result.IsError, result.Text);
            Assert.Equal(2, surface.Shown);
            Assert.True(JsonParser.Parse(result.Text)["second_allowed"].AsBoolean);
        }

        [Fact]
        public async Task ACardNobodyAnswers_CannotHoldTheCallForever_TheWaitEndsAfterTheBudget()
        {
            var surface = new SlowSurface(null); // không ai bấm cho tới khi test bật
            MainThreadDispatcher<IRevitBackend> dispatcher = Dispatcher(TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(300),
                TimeoutStartsWhen(surface.Presented));
            ToolService service = Service(dispatcher, surface);
            long id = _revit.AddWall(new XY(0, 0), new XY(5000, 0)).Id;
            McpToolResult result = await service.CallToolAsync(ToolNames.DeleteElements, JsonParser.Parse("{\"element_ids\":[" + id + "]}"), CancellationToken.None);
            // Bên chờ đã trả lời "chưa rõ kết quả" trong lúc thẻ còn mở (việc trên luồng chính chưa xong).
            Assert.True(result.IsError);
            Assert.Contains("has not finished", result.Text);
            Assert.Equal(1, surface.Shown);
            surface.Answer(); // cho việc kết thúc để dọn test
        }

        // ----- hạn của Claude Code suy ra từ hằng số -----

        [Fact]
        public void TheClaudeCodeWait_IsDerivedFromTheConstants_AndCoversTheLongestCallPlusTheCardReadingTime()
        {
            TimeSpan longest = ToolLimits.FinishTimeout > ToolLimits.RunStepsTimeout ? ToolLimits.FinishTimeout : ToolLimits.RunStepsTimeout;
            Assert.Equal(ToolLimits.BusyTimeout + longest + ToolLimits.ApprovalPauseBudget + ToolLimits.ClaudeTimeoutMargin, ToolLimits.ClaudeToolTimeout);
            Assert.True(ToolLimits.RunStepsTimeout > ToolLimits.FinishTimeout);
            Assert.Equal(SafetyLimits.ApprovalAnswerTimeout + SafetyLimits.ApprovalAnswerTimeout + SafetyLimits.ApprovalAnswerTimeout, ToolLimits.ApprovalPauseBudget);
            // Hai thẻ liền nhau (xoá rồi kế hoạch) vừa trong khoảng không tính vào hạn: Claude không nhận "chưa rõ kết quả" chỉ vì khách đọc thẻ lâu.
            Assert.True(SafetyLimits.ApprovalAnswerTimeout + SafetyLimits.ApprovalAnswerTimeout <= ToolLimits.ApprovalPauseBudget);
            Assert.True(SafetyLimits.ApprovalAnswerTimeout < ToolLimits.FinishTimeout);
        }

        [Fact]
        public void TheLongerRunStepsTimeout_ReachesTheServiceButNeverLowersTheQueueTimeout()
        {
            // ToolService nâng hạn cho run_steps lên RunStepsTimeout, chỉ khi hạn chung của hàng đợi thấp hơn.
            string code = StaticSources.Of("AIchatREVIT.Tools.Core").Single(s => s.Rel.EndsWith("/ToolService.cs", StringComparison.Ordinal)).Code;
            Assert.Contains("ToolLimits.RunStepsTimeout > _dispatcher.FinishTimeout", code);
            Assert.Contains("FinishFor(spec)", code);
        }
    }
}
