using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Chat;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Gop
{
    /// <summary>
    /// Rà riêng bản sửa "thẻ xác nhận xếp sau câu hỏi của trợ lý": tổng thời gian chờ có trần, huỷ vẫn là "Không", câu hỏi đến sau không
    /// kéo dài. Phần trần không chờ thật: cách chờ giả ghi lại hạn mà cổng xin, tính trên hằng số thật.
    /// </summary>
    public sealed class GopRaCongHoiTests
    {
        private const string Question = "HOI?";

        private static readonly TimeSpan Guard = TimeSpan.FromSeconds(30);

        private static void Until(Func<bool> done) => Assert.True(SpinWait.SpinUntil(done, Guard), "chờ quá lâu");

        private static WriteIntent Delete() => new WriteIntent("delete_elements", 3, destructive: true, summary: "XOA");

        private static Task<T> OnOwnThread<T>(Func<T> work) =>
            Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

        private static T Result<T>(Task<T> task)
        {
            Assert.True(task.Wait(Guard), "lời hỏi không kết thúc");
            return task.Result;
        }

        private sealed class ScriptedWaiter : IApprovalWaiter
        {
            private readonly Func<int, Task, TimeSpan, bool> _wait;
            private readonly List<TimeSpan> _asked = new List<TimeSpan>();

            public ScriptedWaiter(Func<int, Task, TimeSpan, bool> wait)
            {
                _wait = wait;
            }

            public IReadOnlyList<TimeSpan> Asked
            {
                get
                {
                    lock (_asked)
                    {
                        return _asked.ToList();
                    }
                }
            }

            public bool Wait(Task task, TimeSpan timeout)
            {
                int call;
                lock (_asked)
                {
                    _asked.Add(timeout);
                    call = _asked.Count;
                }

                return _wait(call, task, timeout);
            }
        }

        private sealed class FakeSurface : IApprovalSurface, IApprovalQuestions
        {
            private int _snapshots;

            public Func<int, Task?> Questions { get; set; } = _ => null;

            public List<TaskCompletionSource<ApprovalResponse>> Cards { get; } = new List<TaskCompletionSource<ApprovalResponse>>();

            public Action<TaskCompletionSource<ApprovalResponse>> OnPresent { get; set; } = _ => { };

            public int Snapshots => Volatile.Read(ref _snapshots);

            public Task? PendingQuestions() => Questions(Interlocked.Increment(ref _snapshots));

            public Task<ApprovalResponse>? Present(ApprovalRequest request, CancellationToken cancel)
            {
                var answer = new TaskCompletionSource<ApprovalResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
                lock (Cards)
                {
                    Cards.Add(answer);
                }

                OnPresent(answer);
                return answer.Task;
            }
        }

        private static Task Never() => new TaskCompletionSource<bool>().Task;

        private static ApprovalBroker Broker(IApprovalSurface surface, IApprovalWaiter? waiter = null, TimeSpan? timeout = null)
        {
            var broker = new ApprovalBroker(timeout, waiter);
            broker.Attach(surface, () => true);
            return broker;
        }

        // ---------------- (a) trần ----------------

        /// <summary>
        /// Trường hợp tệ nhất của một thẻ trên hằng số thật: chờ lượt, rồi chờ câu hỏi không bao giờ xong, rồi chờ khách bỏ đi. Tổng hạn
        /// cổng xin không được vượt phần trừ khỏi hạn lệnh, và cả chuỗi vẫn ngắn hơn hạn Claude Code chờ. Đổi hằng số làm vượt thì đỏ.
        /// </summary>
        [Fact]
        public void WorstCaseOfOneCard_FitsThePauseBudget_AndTheClaudeToolTimeout()
        {
            var surface = new FakeSurface { Questions = _ => Never() };
            using (var holderMayFinish = new ManualResetEventSlim())
            {
                Task<bool>? holder = null;
                int holderThread = 0;
                int measuredCalls = 0;
                var measured = new List<TimeSpan>();
                var waiter = new ScriptedWaiter((_, task, timeout) =>
                {
                    if (Thread.CurrentThread.ManagedThreadId == Volatile.Read(ref holderThread))
                    {
                        holderMayFinish.Wait(Guard);
                        return false; // thẻ đầu: khách bỏ đi
                    }

                    measured.Add(timeout);
                    if (++measuredCalls == 1)
                    {
                        holderMayFinish.Set(); // thẻ đầu nhả lượt ở giây cuối cùng
                        return task.Wait(Guard);
                    }

                    return false; // câu hỏi không xong, khách không bấm
                });
                ApprovalBroker broker = Broker(surface, waiter);
                holder = OnOwnThread(() =>
                {
                    Volatile.Write(ref holderThread, Thread.CurrentThread.ManagedThreadId);
                    return broker.Confirm(Delete());
                });
                Until(() => { lock (surface.Cards) { return surface.Cards.Count == 1; } });

                Assert.False(broker.Confirm(Delete()));
                Assert.False(Result(holder));

                Assert.Equal(3, measured.Count);
                Assert.All(measured, t => Assert.Equal(SafetyLimits.ApprovalAnswerTimeout, t));
                var total = TimeSpan.FromTicks(measured.Sum(t => t.Ticks));
                Assert.True(total <= ToolLimits.ApprovalPauseBudget, total.ToString());
                TimeSpan longest = ToolLimits.FinishTimeout > ToolLimits.RunStepsTimeout ? ToolLimits.FinishTimeout : ToolLimits.RunStepsTimeout;
                Assert.True(ToolLimits.BusyTimeout + longest + total < ToolLimits.ClaudeToolTimeout);
                Assert.True(total < ToolLimits.ClaudeToolTimeout); // đọc thư mục dự án (luồng nền, không qua hàng đợi)
                Assert.True(SafetyLimits.ApprovalAnswerTimeout < ToolLimits.ClaudeToolTimeout); // ask_user
            }
        }

        [Fact]
        public void ThreeCardsInARow_TheOnesWaitingForATurnWaitOneTimeoutOnly_AndTheTurnIsNotOverReleased()
        {
            var surface = new FakeSurface { Questions = _ => Never() };
            using (var holderMayFinish = new ManualResetEventSlim())
            {
                int holderThread = 0;
                var others = new List<TimeSpan>();
                var waiter = new ScriptedWaiter((_, task, timeout) =>
                {
                    if (Thread.CurrentThread.ManagedThreadId == Volatile.Read(ref holderThread))
                    {
                        holderMayFinish.Wait(Guard);
                        return false;
                    }

                    lock (others)
                    {
                        others.Add(timeout);
                    }

                    return false; // không tới lượt
                });
                ApprovalBroker broker = Broker(surface, waiter);
                Task<bool> first = OnOwnThread(() =>
                {
                    Volatile.Write(ref holderThread, Thread.CurrentThread.ManagedThreadId);
                    return broker.Confirm(Delete());
                });
                Until(() => { lock (surface.Cards) { return surface.Cards.Count == 1; } });

                Assert.False(Result(OnOwnThread(() => broker.Confirm(Delete()))));
                Assert.False(Result(OnOwnThread(() => broker.Confirm(Delete()))));
                Assert.Equal(new[] { SafetyLimits.ApprovalAnswerTimeout, SafetyLimits.ApprovalAnswerTimeout }, others);
                Assert.Single(surface.Cards); // thẻ không tới lượt thì không hiện

                holderMayFinish.Set();
                Assert.False(Result(first));

                // Lượt đã được nhả đúng một lần: thẻ kế hiện được và trả lời được.
                var next = new FakeSurface { OnPresent = a => a.TrySetResult(new ApprovalResponse(0, false)) };
                broker.UseWaiter(new BlockingApprovalWaiter());
                broker.Attach(next, () => true);
                Assert.True(Result(OnOwnThread(() => broker.Confirm(Delete()))));
            }
        }

        [Fact]
        public void AQuestionThatNeverEnds_AndAnAbsentCustomer_EndAsNo_AndFreeTheTurn()
        {
            var surface = new FakeSurface { Questions = _ => Never() };
            var waiter = new ScriptedWaiter((_, task, timeout) => new BlockingApprovalWaiter().Wait(task, timeout));
            ApprovalBroker broker = Broker(surface, waiter, TimeSpan.FromMilliseconds(100));

            Assert.False(Result(OnOwnThread(() => broker.Confirm(Delete()))));
            Assert.Equal(2, waiter.Asked.Count);
            Assert.All(waiter.Asked, t => Assert.Equal(TimeSpan.FromMilliseconds(100), t));

            Assert.False(Result(OnOwnThread(() => broker.Confirm(Delete()))));
            Assert.Equal(2, surface.Cards.Count); // thẻ thứ hai tới được lượt
        }

        [Fact]
        public void ManyQuestionsAhead_ShareOneWait_AndTheAbandonedCardEndsAsNo()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            var questions = new QuestionBroker("Đóng", TimeSpan.FromSeconds(60));
            questions.Attach(card);
            var asked = Enumerable.Range(0, 5).Select(_ => questions.AskAsync(Question, new[] { "a" }, CancellationToken.None)).ToList();
            var waiter = new ScriptedWaiter((_, task, timeout) => new BlockingApprovalWaiter().Wait(task, timeout));
            ApprovalBroker broker = Broker(card, waiter, TimeSpan.FromMilliseconds(100));

            Assert.False(Result(OnOwnThread(() => broker.Confirm(Delete()))));

            Assert.Equal(2, waiter.Asked.Count);
            Assert.Equal(5, card.PendingCount); // chỉ còn các câu hỏi; thẻ xác nhận đã bị gỡ
            card.DeclineAll();
            Assert.All(asked, t => Assert.Equal(-1, Result(t)));
        }

        [Fact]
        public void QuestionsThatArriveLater_DoNotExtendTheWait()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            var questions = new QuestionBroker("Đóng", TimeSpan.FromSeconds(60));
            questions.Attach(card);
            Task<int> before = questions.AskAsync(Question, new[] { "a" }, CancellationToken.None);
            Task snapshot = card.PendingQuestions()!;
            var waiter = new ScriptedWaiter((_, task, timeout) => new BlockingApprovalWaiter().Wait(task, timeout));
            ApprovalBroker broker = Broker(card, waiter);
            Task<bool> confirm = OnOwnThread(() => broker.Confirm(Delete()));
            Until(() => waiter.Asked.Count == 1);
            var later = Enumerable.Range(0, 3).Select(_ => questions.AskAsync(Question, new[] { "a" }, CancellationToken.None)).ToList();

            card.Choose(0); // trả lời câu hỏi đứng trước

            Assert.Equal(0, Result(before));
            Assert.True(snapshot.Wait(Guard), "ảnh chụp câu hỏi phải xong dù còn câu đến sau");
            Until(() => waiter.Asked.Count == 2 && card.IsOpen && card.Instruction != Question); // thẻ xác nhận đứng trước câu đến sau
            card.Choose(0);
            Assert.True(Result(confirm));
            Assert.Equal(2, waiter.Asked.Count);
            card.DeclineAll();
            Assert.All(later, t => Assert.Equal(-1, Result(t)));
        }

        [Fact]
        public void TheQuestionsAreReadOnce_BeforeTheCardIsPresented()
        {
            var order = new List<string>();
            var surface = new FakeSurface
            {
                Questions = n =>
                {
                    order.Add("questions");
                    return n == 1 ? Task.CompletedTask : Never();
                },
            };
            surface.OnPresent = a => order.Add("present");
            var waiter = new ScriptedWaiter((call, task, timeout) =>
            {
                return call == 1 && task.IsCompleted; // lần một: câu hỏi đã xong; lần hai: khách bỏ đi
            });

            Assert.False(Broker(surface, waiter).Confirm(Delete()));

            Assert.Equal(new[] { "questions", "present" }, order);
            Assert.Equal(2, waiter.Asked.Count);
        }

        [Theory]
        [InlineData("done-in-present")]
        [InlineData("faulted")]
        [InlineData("cancelled")]
        public void AQuestionTaskThatEndsOddly_StillLeavesTheAnswerToTheCustomer(string how)
        {
            var question = new TaskCompletionSource<bool>();
            Task questions = how == "faulted" ? Task.FromException(new InvalidOperationException("x"))
                : how == "cancelled" ? Task.FromCanceled(new CancellationToken(true))
                : question.Task;
            var surface = new FakeSurface { Questions = _ => questions };
            surface.OnPresent = a => question.TrySetResult(true);
            var waiter = new ScriptedWaiter((call, task, timeout) =>
            {
                if (call == 2)
                {
                    surface.Cards[0].TrySetResult(new ApprovalResponse(0, false));
                }

                return new BlockingApprovalWaiter().Wait(task, timeout);
            });

            Assert.True(Result(OnOwnThread(() => Broker(surface, waiter).Confirm(Delete()))));
            Assert.Equal(2, waiter.Asked.Count);
        }

        [Fact]
        public void BothWaits_ArePausedOnTheCommandClock()
        {
            var clock = new CallWaitClock(ToolLimits.ApprovalPauseBudget);
            var paused = new List<bool>();
            var surface = new FakeSurface { Questions = _ => Never() };
            var waiter = new ScriptedWaiter((_, task, timeout) =>
            {
                paused.Add(clock.IsPaused);
                return false;
            });
            using (CallWaitClock.Enter(clock))
            {
                Assert.False(Broker(surface, waiter).Confirm(Delete()));
            }

            Assert.Equal(new[] { true, true }, paused);
            Assert.False(clock.IsPaused);
        }

        // ---------------- (b) huỷ trong lúc chờ câu hỏi đứng trước ----------------

        [Fact]
        public void AYesThatArrivesAfterCancel_IsStillNo()
        {
            var surface = new FakeSurface { Questions = _ => Never() }; // nơi hiện thẻ này bỏ qua mã huỷ
            var waiter = new ScriptedWaiter((_, task, timeout) => new BlockingApprovalWaiter().Wait(task, timeout));
            ApprovalBroker broker = Broker(surface, waiter);
            using (var stop = new CancellationTokenSource())
            {
                Task<ApprovalResponse> ask = OnOwnThread(() => broker.Ask(
                    new ApprovalRequest("t", "i", "c", new string[0], new[] { "Có", "Không" }, 1), null, stop.Token));
                Until(() => waiter.Asked.Count == 1);

                stop.Cancel();
                surface.Cards[0].SetResult(new ApprovalResponse(0, false));

                Assert.Equal(-1, Result(ask).Choice);
            }
        }

        [Theory]
        [InlineData("window-failed")]
        [InlineData("new-conversation")]
        [InlineData("stop-button")]
        public void GettingRidOfCards_WhileAConfirmationWaitsForAQuestion_IsNo_AndNothingAppearsAfter(string how)
        {
            using (var chat = new ChatViewModel(new EchoChatBackend(), new InlineUiDispatcher()))
            {
                var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
                chat.AttachApproval(card);
                var shown = new List<string>();
                card.CardShown += (s, r) => shown.Add(r.Instruction);
                var questions = new QuestionBroker("Đóng", TimeSpan.FromSeconds(60));
                questions.Attach(card);
                Task<int> ask = questions.AskAsync(Question, new[] { "a" }, CancellationToken.None);
                var waiter = new ScriptedWaiter((_, task, timeout) => new BlockingApprovalWaiter().Wait(task, timeout));
                ApprovalBroker broker = Broker(card, waiter);
                Task<bool> confirm = OnOwnThread(() => broker.Confirm(Delete()));
                Until(() => waiter.Asked.Count == 1);

                switch (how)
                {
                    case "window-failed":
                        chat.Desk.WindowFailed();
                        break;
                    case "new-conversation":
                        Assert.True(chat.NewConversationCommand.CanExecute(null));
                        chat.NewConversationCommand.Execute(null);
                        break;
                    default:
                        chat.StopCommand.Execute(null);
                        if (card.HasPendingCard)
                        {
                            card.DeclineAll(); // không có lượt đang chạy thì nút Dừng không làm gì
                        }

                        break;
                }

                Assert.False(Result(confirm));
                Assert.Equal(-1, Result(ask));
                Assert.Equal(new[] { Question }, shown);
                Assert.False(card.HasPendingCard);
            }
        }

        [Fact]
        public void ACardThatArrivesAfterTheWindowFailed_CanStillBeGottenRidOf()
        {
            using (var chat = new ChatViewModel(new EchoChatBackend(), new InlineUiDispatcher()))
            {
                var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
                chat.AttachApproval(card);
                var waiter = new ScriptedWaiter((_, task, timeout) => new BlockingApprovalWaiter().Wait(task, timeout));
                ApprovalBroker broker = Broker(card, waiter);
                Task<bool> first = OnOwnThread(() => broker.Confirm(Delete()));
                Until(() => waiter.Asked.Count == 1);
                Task<bool> second = OnOwnThread(() => broker.Confirm(Delete()));
                Until(() => waiter.Asked.Count == 2); // đang chờ lượt

                chat.Desk.WindowFailed();

                Assert.False(Result(first));
                Until(() => card.IsOpen && chat.Desk.Content == CardDeskContent.Card);
                chat.Desk.WindowFailed();
                Assert.False(Result(second));
                Assert.False(card.IsOpen);
                Assert.False(card.HasPendingCard);
                Assert.Equal(CardDeskContent.None, chat.Desk.Content);
            }
        }

        [Fact]
        public void ClosingTheQuestionWindow_OnlyClosesTheQuestion_ThenTheConfirmationAsksAsUsual()
        {
            using (var chat = new ChatViewModel(new EchoChatBackend(), new InlineUiDispatcher()))
            {
                var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
                chat.AttachApproval(card);
                var questions = new QuestionBroker("Đóng", TimeSpan.FromSeconds(60));
                questions.Attach(card);
                Task<int> ask = questions.AskAsync(Question, new[] { "a" }, CancellationToken.None);
                var waiter = new ScriptedWaiter((_, task, timeout) => new BlockingApprovalWaiter().Wait(task, timeout));
                ApprovalBroker broker = Broker(card, waiter);
                Task<bool> confirm = OnOwnThread(() => broker.Confirm(Delete()));
                Until(() => waiter.Asked.Count == 1);

                chat.Desk.CloseRequested();

                Assert.Equal(-1, Result(ask));
                Until(() => waiter.Asked.Count == 2 && card.IsOpen && chat.Desk.Content == CardDeskContent.Card);
                Assert.False(confirm.IsCompleted);
                chat.Desk.CloseRequested();
                Assert.False(Result(confirm));
            }
        }
    }
}
