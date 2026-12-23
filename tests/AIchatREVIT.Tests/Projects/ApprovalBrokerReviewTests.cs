using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>
    /// Test độc lập TM3 cho cổng hỏi dùng chung (<see cref="ApprovalBroker"/>): TM3 thêm người hỏi từ luồng nền (đọc thư mục dự án), nên
    /// lần đầu có hai thẻ tranh lượt. (a) thẻ cũ không đổi hành vi so với bản 2f2f941; (b) bơm tin nhắn lúc chờ lượt không cho lệnh ghi
    /// khác chen vào; (c) hai thẻ chồng nhau không treo; (d) token huỷ không bao giờ thành "Có".
    /// </summary>
    [Collection(HeavyTests.Name)]
    public sealed class ApprovalBrokerReviewTests
    {
        private static readonly TimeSpan Long = TimeSpan.FromSeconds(30);

        private static ApprovalRequest Card(string name = "thẻ") =>
            new ApprovalRequest("t", name, string.Empty, new string[0], new[] { "Có", "Không" }, declineIndex: 1);

        // ================================================================ (a) so với bản cũ

        public enum SurfaceKind
        {
            Yes,
            No,
            NeverAnswers,
            NoSurface,
            PresentReturnsNull,
            PresentThrows,
            AnswerFaults,
            AnswerIsNull,
            ChoiceOutOfRange,
            ChoiceNegative,
            Checked,
            SecondButton,
            PaneClosed,
            PaneThrows,
            WaiterThrows,
            Reentrant,
        }

        public static IEnumerable<object[]> Kinds() => Enum.GetValues(typeof(SurfaceKind)).Cast<SurfaceKind>().Select(k => new object[] { k });

        [Theory]
        [MemberData(nameof(Kinds))]
        public void OldCards_BehaveExactlyAsBefore(SurfaceKind kind)
        {
            Assert.Equal(Observe(kind, legacy: true), Observe(kind, legacy: false));
        }

        /// <summary>Chạy ba loại câu hỏi cũ (thẻ thường, thẻ xác nhận ghi, thẻ xem ảnh) và ghi lại mọi điều nhìn thấy được.</summary>
        private static string Observe(SurfaceKind kind, bool legacy)
        {
            var trace = new List<string>();
            IUserConfirmation confirm;
            IImageConsent image;
            Func<ApprovalRequest, ApprovalResponse> ask;
            var surface = new ScriptedSurface(kind, trace);
            var waiter = new ScriptedWaiter(kind);
            var timeout = TimeSpan.FromMilliseconds(120);
            IApprovalSurface? attached = kind == SurfaceKind.NoSurface ? null : surface;
            Func<bool> pane = () =>
            {
                trace.Add("kiểm khung");
                if (kind == SurfaceKind.PaneThrows)
                {
                    throw new InvalidOperationException();
                }

                return kind != SurfaceKind.PaneClosed;
            };
            if (legacy)
            {
                var broker = new LegacyApprovalBroker(timeout, waiter);
                broker.Attach(attached, pane);
                confirm = broker;
                image = broker;
                ask = broker.Ask;
            }
            else
            {
                var broker = new ApprovalBroker(timeout, waiter);
                broker.Attach(attached, pane);
                confirm = broker;
                image = broker;
                ask = r => broker.Ask(r);
            }

            surface.Reenter = () => trace.Add("lồng: " + ask(Card("lồng")).Choice);
            for (int round = 0; round < 3; round++) // vòng sau lộ lượt bị rò
            {
                ApprovalResponse answer = ask(Card());
                trace.Add("thẻ: " + answer.Choice + " " + answer.Checked);
                trace.Add("ghi: " + confirm.Confirm(new WriteIntent("delete_elements", 3, true, "Xoá 3 tường")));
                trace.Add("ảnh: " + image.Ask(new ImageConsentRequest("Mặt bằng", 1)));
            }

            return string.Join("\n", trace);
        }

        private sealed class ScriptedSurface : IApprovalSurface
        {
            private readonly SurfaceKind _kind;
            private readonly List<string> _trace;

            public ScriptedSurface(SurfaceKind kind, List<string> trace)
            {
                _kind = kind;
                _trace = trace;
            }

            public Action Reenter { get; set; } = () => { };

            private bool _inside;

            public Task<ApprovalResponse>? Present(ApprovalRequest request, CancellationToken cancel)
            {
                _trace.Add("hiện: " + request.Instruction + " [" + string.Join("|", request.Choices) + "]");
                cancel.Register(() => _trace.Add("gỡ thẻ"));
                if (_kind == SurfaceKind.Reentrant && !_inside)
                {
                    _inside = true;
                    Reenter();
                    _inside = false;
                }

                switch (_kind)
                {
                    case SurfaceKind.PresentReturnsNull:
                        return null;
                    case SurfaceKind.PresentThrows:
                        throw new InvalidOperationException();
                    case SurfaceKind.NeverAnswers:
                        return new TaskCompletionSource<ApprovalResponse>().Task;
                    case SurfaceKind.AnswerFaults:
                        return Task.FromException<ApprovalResponse>(new InvalidOperationException());
                    case SurfaceKind.AnswerIsNull:
                        return Task.FromResult<ApprovalResponse>(null!);
                    case SurfaceKind.ChoiceOutOfRange:
                        return Task.FromResult(new ApprovalResponse(7, false));
                    case SurfaceKind.ChoiceNegative:
                        return Task.FromResult(ApprovalResponse.None);
                    case SurfaceKind.No:
                        return Task.FromResult(new ApprovalResponse(request.DeclineIndex, false));
                    case SurfaceKind.Checked:
                        return Task.FromResult(new ApprovalResponse(0, true));
                    case SurfaceKind.SecondButton:
                        return Task.FromResult(new ApprovalResponse(1, false));
                    default:
                        return Task.FromResult(new ApprovalResponse(0, false));
                }
            }
        }

        private sealed class ScriptedWaiter : IApprovalWaiter
        {
            private readonly SurfaceKind _kind;

            public ScriptedWaiter(SurfaceKind kind) => _kind = kind;

            public bool Wait(Task task, TimeSpan timeout)
            {
                if (_kind == SurfaceKind.WaiterThrows)
                {
                    throw new InvalidOperationException();
                }

                return new BlockingApprovalWaiter().Wait(task, timeout);
            }
        }

        // ================================================================ (b)(c) luồng chính có bơm tin nhắn

        /// <summary>
        /// Giả luồng chính của Revit sát nhất có thể trên Linux: một luồng, một hàng tin nhắn. Chờ trên luồng này là bơm tin nhắn (như
        /// DispatcherFrame), và trong lúc bơm ExternalEvent (Drain) vẫn được gọi lại.
        /// </summary>
        private sealed class MainLoop : IUiDispatcher, IApprovalWaiter, IMainThreadSignal, IDisposable
        {
            private readonly BlockingCollection<Action> _messages = new BlockingCollection<Action>();
            private readonly Thread _thread;

            public MainLoop()
            {
                Dispatcher = new MainThreadDispatcher<string>(this, Long, Long);
                _thread = new Thread(() =>
                {
                    foreach (Action message in _messages.GetConsumingEnumerable())
                    {
                        message();
                    }
                })
                { IsBackground = true };
                _thread.Start();
            }

            public MainThreadDispatcher<string> Dispatcher { get; }

            /// <summary>Số lần đang lồng trong vòng bơm; đọc được từ test.</summary>
            public volatile int Pumping;

            public void Post(Action action)
            {
                if (!_messages.IsAddingCompleted)
                {
                    _messages.Add(action);
                }
            }

            public void Raise() => Post(() => Dispatcher.Drain("revit"));

            public void Run(Action action)
            {
                using (var done = new ManualResetEventSlim())
                {
                    Post(() =>
                    {
                        action();
                        done.Set();
                    });
                    Assert.True(done.Wait(Long), "luồng chính bị treo");
                }
            }

            public bool Wait(Task task, TimeSpan timeout)
            {
                if (Thread.CurrentThread != _thread)
                {
                    return new BlockingApprovalWaiter().Wait(task, timeout);
                }

                Pumping++;
                try
                {
                    var watch = Stopwatch.StartNew();
                    while (!task.IsCompleted && watch.Elapsed < timeout)
                    {
                        if (_messages.TryTake(out Action? message, 2))
                        {
                            message();
                        }
                    }

                    return task.IsCompleted;
                }
                finally
                {
                    Pumping--;
                }
            }

            public void Dispose() => _messages.CompleteAdding();
        }

        private sealed class Stack : IDisposable
        {
            public readonly MainLoop Main = new MainLoop();
            public readonly ApprovalCardViewModel Card;
            public readonly ApprovalBroker Broker;
            public readonly ConcurrentQueue<string> Events = new ConcurrentQueue<string>();
            private int _open;

            public Stack(TimeSpan? timeout = null)
            {
                Card = new ApprovalCardViewModel(Main, TimeSpan.Zero);
                Broker = new ApprovalBroker(timeout ?? Long, Main);
                Broker.Attach(Card, () => true);
            }

            public int DeepestWrite;

            /// <summary>Một lệnh ghi như thật: xếp hàng qua dispatcher, hỏi thẻ, rồi "Transaction".</summary>
            public Task<bool> Write(string name) => Main.Dispatcher.InvokeAsync(
                _ =>
                {
                    int depth = Interlocked.Increment(ref _open);
                    DeepestWrite = Math.Max(DeepestWrite, depth);
                    Events.Enqueue("bắt đầu " + name);
                    bool yes = Broker.Ask(ApprovalBrokerReviewTests.Card(name)).Choice == 0;
                    Events.Enqueue("xong " + name + (yes ? " có" : " không"));
                    Interlocked.Decrement(ref _open);
                    return yes;
                },
                CancellationToken.None);

            /// <summary>Thẻ đọc thư mục dự án: hỏi từ luồng nền.</summary>
            public Task<int> Read(CancellationToken cancel = default) =>
                Task.Factory.StartNew(() => Broker.Ask(ApprovalBrokerReviewTests.Card("đọc"), () => true, cancel).Choice, TaskCreationOptions.LongRunning);

            public void WaitFor(Func<bool> condition)
            {
                var watch = Stopwatch.StartNew();
                while (true)
                {
                    bool met = false;
                    Main.Run(() => met = condition());
                    if (met)
                    {
                        return;
                    }

                    Assert.True(watch.Elapsed < Long, "không tới trạng thái chờ: " + string.Join(", ", Events));
                    Thread.Sleep(2);
                }
            }

            public void Click(string instruction, int button)
            {
                WaitFor(() => Card.IsOpen && Card.Instruction == instruction);
                Main.Run(() => Card.Choose(button));
            }

            public void Dispose() => Main.Dispose();
        }

        private static T Done<T>(Task<T> task)
        {
            Assert.True(task.Wait(Long), "không trả về");
            return task.Result;
        }

        private static int Permits(ApprovalBroker broker) =>
            ((SemaphoreSlim)typeof(ApprovalBroker).GetField("_oneAtATime", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(broker)!).CurrentCount;

        [Fact]
        public void WhileAWriteWaitsBehindTheReadCard_NoOtherWriteRuns_AndTheOrderIsKept()
        {
            using (var s = new Stack())
            {
                Task<int> read = s.Read();
                s.WaitFor(() => s.Card.IsOpen);
                Task<bool> first = s.Write("một");
                s.WaitFor(() => s.Main.Pumping > 0); // lệnh một đang chờ tới lượt, luồng chính đang bơm
                Task<bool> second = s.Write("hai");
                for (int i = 0; i < 20; i++)
                {
                    s.Main.Raise(); // Revit gọi lại ExternalEvent giữa lúc bơm
                }

                s.Main.Run(() => { });
                Assert.Equal(new[] { "bắt đầu một" }, s.Events.ToArray());

                s.Click("đọc", 0);
                Assert.Equal(0, Done(read));
                s.Click("một", 0);
                Assert.True(Done(first));
                s.Click("hai", 1);
                Assert.False(Done(second));

                Assert.Equal(new[] { "bắt đầu một", "xong một có", "bắt đầu hai", "xong hai không" }, s.Events.ToArray());
                Assert.Equal(1, s.DeepestWrite);
                Assert.Equal(1, Permits(s.Broker));
            }
        }

        /// <summary>
        /// Khách bấm Dừng (hay mở cuộc trò chuyện mới: khung chat gọi DeclineAll) lúc lệnh ghi đang xếp hàng sau thẻ đọc: thẻ của lệnh
        /// ghi không được hiện ra sau đó, kẻo khách bấm "Đồng ý" và lệnh chạy sau khi đã Dừng.
        /// </summary>
        [Fact]
        public void StopWhileAWriteCardIsQueuedBehindTheReadCard_TheWriteCardNeverAppears()
        {
            using (var s = new Stack(TimeSpan.FromSeconds(3)))
            {
                var shown = new List<string>();
                s.Card.PropertyChanged += (sender, e) =>
                {
                    if (e.PropertyName == nameof(ApprovalCardViewModel.Instruction))
                    {
                        shown.Add(s.Card.Instruction);
                    }
                };
                Task<int> read = s.Read();
                s.WaitFor(() => s.Card.IsOpen);
                Task<bool> write = s.Write("xoá");
                s.WaitFor(() => s.Main.Pumping > 0);
                s.Main.Run(() => s.Card.DeclineAll());

                Assert.False(Done(write));
                Assert.Equal(-1, Done(read));
                Assert.DoesNotContain("xoá", shown);
                Assert.Equal(1, Permits(s.Broker));

                // Lệnh sau Dừng (cuộc mới) hỏi lại bình thường.
                Task<bool> later = s.Write("sau");
                s.Click("sau", 0);
                Assert.True(Done(later));
            }
        }

        [Fact]
        public void TheReadCardCancelled_TheWriteCardTakesItsPlace_AndAnOldClickDoesNotAnswerIt()
        {
            using (var s = new Stack())
            using (var stop = new CancellationTokenSource())
            {
                Task<int> read = s.Read(stop.Token);
                s.WaitFor(() => s.Card.IsOpen);
                ApprovalChoiceViewModel oldYes = s.Card.Choices[0];
                Task<bool> write = s.Write("xoá");
                s.WaitFor(() => s.Main.Pumping > 0);
                stop.Cancel();
                Assert.Equal(-1, Done(read));
                s.WaitFor(() => s.Card.IsOpen && s.Card.Instruction == "xoá");
                s.Main.Run(() => oldYes.Command.Execute(null)); // cú bấm muộn trên nút của thẻ cũ
                s.Main.Run(() => { });
                Assert.False(write.IsCompleted);
                s.Click("xoá", 1);
                Assert.False(Done(write));
            }
        }

        [Fact]
        public void ASwappedCard_IgnoresTheSecondClickOfADoubleClick()
        {
            TimeSpan now = TimeSpan.FromSeconds(100);
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), SafetyLimits.ApprovalIgnoreClicksFor, () => now);
            Task<ApprovalResponse> first = card.Present(Card("đọc"), CancellationToken.None)!;
            Task<ApprovalResponse> second = card.Present(Card("xoá"), CancellationToken.None)!;
            now += TimeSpan.FromSeconds(2);
            card.Choose(0);
            card.Choose(0); // bấm đúp: thẻ xoá vừa hiện
            Assert.True(first.IsCompleted);
            Assert.False(second.IsCompleted);
        }

        [Fact]
        public void TwoStackedCards_BothIgnored_BothEndAsNo_AndTheMainThreadIsFree()
        {
            using (var s = new Stack(TimeSpan.FromMilliseconds(400)))
            {
                Task<int> read = s.Read();
                s.WaitFor(() => s.Card.IsOpen);
                var watch = Stopwatch.StartNew();
                Task<bool> write = s.Write("xoá");
                Assert.False(Done(write));
                Assert.Equal(-1, Done(read));
                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20));
                s.Main.Run(() => { });
                Assert.Equal(0, s.Main.Pumping);
                Assert.Equal(1, Permits(s.Broker));
            }
        }

        [Fact]
        public void TheTurnNeverComes_TheWaiterGivesUpWithNo_AndThePermitIsNotLost()
        {
            using (var hold = new ManualResetEventSlim())
            {
                var waiter = new HoldingWaiter(hold);
                var broker = new ApprovalBroker(TimeSpan.FromMilliseconds(200), waiter);
                var surface = new CountingSurface();
                broker.Attach(surface, () => true);
                Task<int> holder = Task.Factory.StartNew(() => broker.Ask(Card("giữ")).Choice, TaskCreationOptions.LongRunning);
                // Đợi luồng "giữ" vào tới Wait: thẻ được đếm TRƯỚC đó, hỏi sớm thì luồng test thành người giữ.
                Assert.True(waiter.Holding.Wait(Long));
                Assert.Equal(1, surface.Count);
                Assert.Equal(-1, broker.Ask(Card("đợi")).Choice);
                Assert.Equal(1, surface.Count); // thẻ sau không bao giờ hiện
                hold.Set();
                Assert.Equal(-1, Done(holder));
                Assert.Equal(1, Permits(broker));
            }
        }

        /// <summary>Luồng "giu" chờ tới khi được thả; luồng khác chờ đúng hạn.</summary>
        private sealed class HoldingWaiter : IApprovalWaiter
        {
            private readonly ManualResetEventSlim _hold;
            private int _holder;

            public HoldingWaiter(ManualResetEventSlim hold) => _hold = hold;

            /// <summary>Bật khi người giữ đã vào Wait.</summary>
            public ManualResetEventSlim Holding { get; } = new ManualResetEventSlim();

            public bool Wait(Task task, TimeSpan timeout)
            {
                if (Interlocked.CompareExchange(ref _holder, Environment.CurrentManagedThreadId, 0) == 0)
                {
                    Holding.Set();
                    _hold.Wait(Long);
                    return false;
                }

                return new BlockingApprovalWaiter().Wait(task, timeout);
            }
        }

        private sealed class CountingSurface : IApprovalSurface
        {
            public volatile int Count;

            public Task<ApprovalResponse>? Present(ApprovalRequest request, CancellationToken cancel)
            {
                Interlocked.Increment(ref Count);
                return new TaskCompletionSource<ApprovalResponse>().Task;
            }
        }

        /// <summary>Câu hỏi lồng trên cùng luồng (đang hiện thẻ) là "Không" NGAY, không ngồi chờ lượt của chính mình.</summary>
        [Fact]
        public void ANestedQuestion_OnTheSameThread_IsRefusedAtOnce()
        {
            var broker = new ApprovalBroker(Long);
            var surface = new Nesting { Broker = broker };
            broker.Attach(surface, () => true);
            var watch = Stopwatch.StartNew();
            Assert.Equal(0, broker.Ask(Card()).Choice);
            Assert.Equal(-1, surface.Nested);
            Assert.Equal(1, surface.Count);
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), "câu hỏi lồng đã chờ: " + watch.Elapsed);
        }

        private sealed class Nesting : IApprovalSurface
        {
            public ApprovalBroker Broker = null!;
            public int Count;
            public int Nested;

            public Task<ApprovalResponse>? Present(ApprovalRequest request, CancellationToken cancel)
            {
                if (++Count == 1)
                {
                    Nested = Broker.Ask(Card("lồng")).Choice;
                }

                return Task.FromResult(new ApprovalResponse(0, false));
            }
        }

        // ================================================================ (d) huỷ không bao giờ thành "Có"

        [Fact]
        public void Cancelled_IsNeverYes_EvenWhenTheClickAlreadyArrived()
        {
            var broker = new ApprovalBroker(Long);
            using (var stop = new CancellationTokenSource())
            {
                var surface = new CancelThenYes(stop);
                broker.Attach(surface, () => true);
                Assert.Equal(-1, broker.Ask(Card(), null, stop.Token).Choice); // huỷ đúng lúc khách bấm "Có"
                Assert.Equal(-1, broker.Ask(Card(), null, stop.Token).Choice); // đã huỷ từ trước: không hiện thẻ
                Assert.Equal(1, surface.Count);
                Assert.Equal(1, Permits(broker));
            }
        }

        private sealed class CancelThenYes : IApprovalSurface
        {
            private readonly CancellationTokenSource _stop;
            public int Count;

            public CancelThenYes(CancellationTokenSource stop) => _stop = stop;

            public Task<ApprovalResponse>? Present(ApprovalRequest request, CancellationToken cancel)
            {
                Count++;
                _stop.Cancel();
                return Task.FromResult(new ApprovalResponse(0, false));
            }
        }

        [Fact]
        public void ThousandsOfRandomRounds_NoYesWithoutAClick_AndThePermitIsNeitherLostNorDoubled()
        {
            var broker = new ApprovalBroker(TimeSpan.FromMilliseconds(3));
            var surface = new RandomSurface();
            broker.Attach(surface, () => true);
            int wrong = 0;
            var threads = Enumerable.Range(0, 4).Select(t => new Thread(() =>
            {
                var random = new Random(t + 1);
                for (int i = 0; i < 600; i++)
                {
                    using (var stop = new CancellationTokenSource())
                    {
                        if (random.Next(4) == 0)
                        {
                            stop.Cancel();
                        }
                        else if (random.Next(3) == 0)
                        {
                            stop.CancelAfter(random.Next(1, 4));
                        }

                        var card = Card(i + "/" + t);
                        if (broker.Ask(card, null, stop.Token).Choice == 0 && !surface.Clicked.ContainsKey(card))
                        {
                            Interlocked.Increment(ref wrong);
                        }
                    }
                }
            })).ToList();
            threads.ForEach(t => t.Start());
            threads.ForEach(t => Assert.True(t.Join(TimeSpan.FromMinutes(2)), "treo"));
            Assert.Equal(0, wrong);
            Assert.Equal(1, Permits(broker));
        }

        private sealed class RandomSurface : IApprovalSurface
        {
            public readonly ConcurrentDictionary<ApprovalRequest, bool> Clicked = new ConcurrentDictionary<ApprovalRequest, bool>();
            private readonly Random _random = new Random(7);

            public Task<ApprovalResponse>? Present(ApprovalRequest request, CancellationToken cancel)
            {
                lock (_random)
                {
                    var answer = new TaskCompletionSource<ApprovalResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
                    int what = _random.Next(3);
                    if (what == 0)
                    {
                        Clicked[request] = true;
                        answer.SetResult(new ApprovalResponse(0, false));
                    }
                    else if (what == 1)
                    {
                        Task.Delay(1).ContinueWith(_ =>
                        {
                            Clicked[request] = true;
                            answer.TrySetResult(new ApprovalResponse(0, false));
                        });
                    }

                    return answer.Task;
                }
            }
        }
    }
}
