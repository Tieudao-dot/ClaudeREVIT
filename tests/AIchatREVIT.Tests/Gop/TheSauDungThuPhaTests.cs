using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Tests.Chat;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Gop
{
    /// <summary>
    /// Test độc lập của bản sửa "thẻ hiện sau khi Dừng": chạy một việc phá (Dừng, khung chat đóng, cửa sổ thẻ lỗi, huỷ token, hết giờ) ở
    /// MỌI điểm mà cổng gọi ra ngoài, ghép với một cú bấm "Đồng ý" ở mọi điểm có thẻ. Tất định: một luồng, không ngủ chờ.
    /// </summary>
    public sealed class TheSauDungThuPhaTests
    {
        public enum Point
        {
            ReadStopCount1,
            EnsureVisible,
            ReadStopCount2,
            PendingQuestions,
            BeforePresent,
            AfterPresent,
            ReadStopCount3,
            BeforeWait,
            AfterWait,
            Never,
        }

        public enum Act
        {
            None,
            Stop,
            CloseChat,
            WindowFailed,
            CancelToken,
            Timeout,
        }

        private sealed class Rig : IApprovalSurface, IApprovalDismissals, IApprovalQuestions, IApprovalWaiter
        {
            private int _reads;
            private readonly CancellationTokenSource _token = new CancellationTokenSource();

            public Rig()
            {
                Card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
                Broker = new ApprovalBroker(TimeSpan.FromSeconds(60), this);
                Broker.Attach(this, () =>
                {
                    Hit(Point.EnsureVisible);
                    return true;
                });
                Questions = new QuestionBroker("Đóng", TimeSpan.FromSeconds(60));
                Questions.Attach(this);
            }

            public ApprovalCardViewModel Card { get; }

            public ApprovalBroker Broker { get; }

            public QuestionBroker Questions { get; }

            public CancellationToken Token => _token.Token;

            public Point ActAt { get; set; } = Point.Never;

            public Act Action { get; set; }

            public Point ClickAt { get; set; } = Point.Never;

            public bool Probing { get; set; } = true;

            /// <summary>Đã Dừng (hay đóng khung chat) rồi mà cổng vẫn ngồi chờ một thẻ chưa ai trả lời: chính là lỗi được sửa.</summary>
            public bool WaitedAfterStop { get; private set; }

            public void CheckStillWaiting(bool completed)
            {
                if (!completed && Log.Contains("act") && (Action == Act.Stop || Action == Act.CloseChat))
                {
                    WaitedAfterStop = true;
                }
            }

            /// <summary>Thứ tự các việc đã xảy ra: "act" và "click" (cú bấm rơi vào thẻ đang mở).</summary>
            public List<string> Log { get; } = new List<string>();

            public void Hit(Point point)
            {
                if (!Probing)
                {
                    return;
                }

                if (point == ActAt)
                {
                    ActAt = Point.Never;
                    Log.Add("act");
                    switch (Action)
                    {
                        case Act.Stop:
                            Card.DeclineAll();
                            break;
                        case Act.CloseChat:
                            Card.Dispose();
                            break;
                        case Act.WindowFailed:
                            Card.DeclineWindowCards();
                            break;
                        case Act.CancelToken:
                            _token.Cancel();
                            break;
                    }
                }

                if (point == ClickAt && Card.IsOpen)
                {
                    ClickAt = Point.Never;
                    Log.Add("click");
                    Card.Choose(0);
                }
            }

            // Đọc số TRƯỚC rồi mới phá: cổng nhận số cũ, là thứ tự bất lợi nhất.
            public int DeclinedAllCount
            {
                get
                {
                    int value = Card.DeclinedAllCount;
                    _reads++;
                    if (_reads <= 3)
                    {
                        Hit(_reads == 1 ? Point.ReadStopCount1 : _reads == 2 ? Point.ReadStopCount2 : Point.ReadStopCount3);
                    }

                    return value;
                }
            }

            public Task? PendingQuestions()
            {
                Task? pending = Card.PendingQuestions();
                Hit(Point.PendingQuestions);
                return pending;
            }

            public Task<ApprovalResponse>? Present(ApprovalRequest request, CancellationToken cancel)
            {
                Hit(Point.BeforePresent);
                Task<ApprovalResponse>? answer = Card.Present(request, cancel);
                Hit(Point.AfterPresent);
                return answer;
            }

            public bool Wait(Task task, TimeSpan timeout)
            {
                if (!Probing)
                {
                    Card.Choose(0); // lời hỏi kiểm lại: khách bấm Đồng ý
                    return task.IsCompleted;
                }

                Hit(Point.BeforeWait);
                CheckStillWaiting(task.IsCompleted);
                if (Action == Act.Timeout && Log.Contains("act"))
                {
                    return task.IsCompleted;
                }

                Hit(Point.AfterWait);
                return task.IsCompleted; // chưa ai trả lời: coi như hết giờ, không chờ thật
            }
        }

        private static bool Ask(Rig rig, char source)
        {
            switch (source)
            {
                case 'G':
                    return rig.Broker.Confirm(new WriteIntent("delete_elements", 3, destructive: true, summary: "XOA"));
                case 'I':
                    ImageConsentAnswer answer = rig.Broker.Ask(new ImageConsentRequest("Level 1", 1000));
                    return answer == ImageConsentAnswer.ThisTime || answer == ImageConsentAnswer.UntilRevitCloses;
                case 'R':
                    return new ApprovalProjectReadConsent(rig.Broker, () => true)
                        .Ask(new ProjectReadQuestion("Nhà A", new[] { "a.docx" }, 0), rig.Token);
                default:
                    Task<int> choice = rig.Questions.AskAsync("HOI?", new[] { "A", "B" }, rig.Token);
                    if (!choice.IsCompleted && rig.Probing)
                    {
                        rig.Hit(Point.BeforeWait);
                        rig.CheckStillWaiting(!rig.Card.HasPendingCard); // Task của câu hỏi hoàn tất trễ một nhịp; hàng thẻ thì ngay
                        rig.Hit(Point.AfterWait);
                        if (!choice.IsCompleted)
                        {
                            rig.Card.DeclineAll(); // kết thúc kịch bản: thay cho hết giờ của câu hỏi
                        }
                    }
                    else if (!choice.IsCompleted)
                    {
                        rig.Card.Choose(0);
                    }

                    Assert.True(choice.Wait(TimeSpan.FromSeconds(20)), "câu hỏi treo");
                    return choice.Result >= 0;
            }
        }

        private static IEnumerable<(Point, Act, Point)> Cases()
        {
            foreach (Point at in (Point[])Enum.GetValues(typeof(Point)))
            {
                foreach (Act act in (Act[])Enum.GetValues(typeof(Act)))
                {
                    if ((at == Point.Never) != (act == Act.None))
                    {
                        continue;
                    }

                    foreach (Point click in new[] { Point.Never, Point.AfterPresent, Point.ReadStopCount3, Point.BeforeWait, Point.AfterWait })
                    {
                        yield return (at, act, click);
                    }
                }
            }
        }

        [Theory]
        [InlineData('G')]
        [InlineData('I')]
        [InlineData('R')]
        [InlineData('Q')]
        public void EveryDisruptionAtEveryPoint_NeverYesWithoutAClickThatCameFirst(char source)
        {
            var bad = new List<string>();
            int yes = 0;
            foreach ((Point at, Act act, Point click) in Cases())
            {
                string name = $"{source} {act}@{at} click@{click}";
                var rig = new Rig { ActAt = at, Action = act, ClickAt = click };
                var clock = new CallWaitClock(TimeSpan.FromMinutes(10));
                bool result;
                using (CallWaitClock.Enter(clock))
                {
                    try
                    {
                        result = Ask(rig, source);
                    }
                    catch (Exception error)
                    {
                        bad.Add(name + ": ngoại lệ " + error.GetType().Name);
                        continue;
                    }
                }

                int clickIndex = rig.Log.IndexOf("click");
                int actIndex = rig.Log.IndexOf("act");
                if (result)
                {
                    yes++;
                    if (clickIndex < 0)
                    {
                        bad.Add(name + ": Có mà không ai bấm");
                    }
                    else if (actIndex >= 0 && actIndex < clickIndex && (act == Act.Stop || act == Act.CloseChat
                        || (act == Act.CancelToken && (source == 'R' || source == 'Q'))))
                    {
                        bad.Add(name + ": Dừng / huỷ trước cú bấm mà vẫn Có");
                    }
                }

                // Đọc file dự án có token của lượt: huỷ ở bất kỳ điểm nào trước khi cổng trả kết quả thì là Không, kể cả đã bấm.
                if (result && source == 'R' && act == Act.CancelToken && actIndex >= 0)
                {
                    bad.Add(name + ": đã huỷ mà vẫn Có");
                }

                if (rig.WaitedAfterStop)
                {
                    bad.Add(name + ": còn chờ thẻ sau khi đã Dừng");
                }

                if (clock.IsPaused)
                {
                    bad.Add(name + ": đồng hồ lệnh còn dừng");
                }

                if (rig.Card.HasPendingCard || rig.Card.IsOpen)
                {
                    bad.Add(name + ": thẻ còn lại");
                }

                if (act != Act.CloseChat)
                {
                    // Lời hỏi của lượt sau (token mới) phải hiện và nhận "Có": lượt đã được trả, bộ đếm cũ không dính.
                    rig.Probing = false;
                    bool next = source == 'R'
                        ? new ApprovalProjectReadConsent(rig.Broker, () => true)
                            .Ask(new ProjectReadQuestion("Nhà A", new[] { "a.docx" }, 0), CancellationToken.None)
                        : source == 'Q' ? rig.Broker.Confirm(new WriteIntent("delete_elements", 1, destructive: true, summary: "XOA")) : Ask(rig, source);
                    if (!next)
                    {
                        bad.Add(name + ": lời hỏi sau bị tính là Không");
                    }
                }
            }

            Assert.True(bad.Count == 0, string.Join("\n", bad));
            Assert.True(yes > 0, "ma trận không bao giờ ra Có: giàn test hỏng");
        }

        /// <summary>Gọi lồng trên cùng luồng (cách chờ bơm tin nhắn): lời hỏi chen vào là Không ngay, không treo, không lấy mất lượt.</summary>
        [Fact]
        public void NestedAskFromInsideTheWait_IsNo_AndStopThenEndsTheOuterOne()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            ApprovalBroker? broker = null;
            var inner = new List<bool>();
            var waiter = new Callback(task =>
            {
                inner.Add(broker!.Confirm(new WriteIntent("delete_elements", 1, destructive: true, summary: "XOA")));
                card.DeclineAll();
                card.Choose(0);
                return task.Wait(TimeSpan.FromSeconds(20));
            });
            broker = new ApprovalBroker(TimeSpan.FromSeconds(60), waiter);
            broker.Attach(card, () => true);

            Assert.False(broker.Confirm(new WriteIntent("delete_elements", 2, destructive: true, summary: "XOA")));
            Assert.Equal(new[] { false }, inner);
            Assert.False(card.HasPendingCard);
        }

        /// <summary>
        /// Một thẻ đang mở, hai lời hỏi (cổng, đọc file) xếp hàng, thêm một câu của trợ lý và một thẻ báo tin: Dừng thì cả bốn là Không,
        /// không lời nào đang xếp hàng được hiện lên sau đó; lời hỏi của lượt sau vẫn hỏi bình thường.
        /// </summary>
        [Fact]
        public async Task StopWithQueuedQuestions_AllNo_AndNothingFromThemShowsUpLater()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            var readers = new CountingSurface(card);
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(60));
            broker.Attach(readers, () => true);
            var questions = new QuestionBroker("Đóng", TimeSpan.FromSeconds(60));
            questions.Attach(card);
            var shown = new List<string>();
            card.CardShown += (_, r) =>
            {
                lock (shown)
                {
                    shown.Add(r.Instruction);
                }
            };

            Task<bool> Start() => Task.Factory.StartNew(
                () => broker.Confirm(new WriteIntent("delete_elements", 3, destructive: true, summary: "XOA")),
                CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

            Task<bool> first = Start();
            Assert.True(SpinWait.SpinUntil(() => card.IsOpen, TimeSpan.FromSeconds(20)));
            var waiting = new List<Thread>();
            var results = new List<bool>();
            for (int i = 0; i < 2; i++)
            {
                var thread = new Thread(() =>
                {
                    bool yes = broker.Confirm(new WriteIntent("delete_elements", 3, destructive: true, summary: "XOA"));
                    lock (results)
                    {
                        results.Add(yes);
                    }
                }) { IsBackground = true };
                thread.Start();
                waiting.Add(thread);
            }

            // Cả hai đã đọc bộ đếm (rồi mới chờ lượt): từ đây Dừng nằm sau lần đọc đó, dù luồng đã kịp ngủ chờ hay chưa.
            Assert.True(SpinWait.SpinUntil(() => waiting.All(t => readers.HasRead(t.ManagedThreadId)), TimeSpan.FromSeconds(20)));
            Task<int> ask = questions.AskAsync("HOI?", new[] { "A", "B" }, CancellationToken.None);
            var prompts = new CardPrompts();
            prompts.Attach(card);
            Assert.True(prompts.Notify("BAO", "tin"));

            card.DeclineAll();

            foreach (Thread thread in waiting)
            {
                Assert.True(thread.Join(TimeSpan.FromSeconds(20)), "lời hỏi xếp hàng bị treo");
            }

            Assert.False(await first);
            Assert.Equal(new[] { false, false }, results);
            Assert.Equal(-1, await ask);
            Assert.False(card.HasPendingCard);
            Assert.False(card.IsOpen);
            Assert.Single(shown); // chỉ thẻ đầu từng được hiện

            Task<bool> next = Start();
            Assert.True(SpinWait.SpinUntil(() => card.IsOpen, TimeSpan.FromSeconds(20)));
            card.Choose(0);
            Assert.True(await next);
        }

        private sealed class CountingSurface : IApprovalSurface, IApprovalDismissals
        {
            private readonly ApprovalCardViewModel _card;
            private readonly HashSet<int> _readers = new HashSet<int>();

            public CountingSurface(ApprovalCardViewModel card) => _card = card;

            public int DeclinedAllCount
            {
                get
                {
                    int value = _card.DeclinedAllCount;
                    lock (_readers)
                    {
                        _readers.Add(Environment.CurrentManagedThreadId);
                    }

                    return value;
                }
            }

            public bool HasRead(int thread)
            {
                lock (_readers)
                {
                    return _readers.Contains(thread);
                }
            }

            public Task<ApprovalResponse>? Present(ApprovalRequest request, CancellationToken cancel) => _card.Present(request, cancel);
        }

        private sealed class Callback : IApprovalWaiter
        {
            private readonly Func<Task, bool> _wait;

            public Callback(Func<Task, bool> wait) => _wait = wait;

            public bool Wait(Task task, TimeSpan timeout) => _wait(task);
        }
    }
}
