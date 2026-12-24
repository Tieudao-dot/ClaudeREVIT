using System;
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
    /// Khách bấm Dừng đúng khe giữa lúc cổng đã kiểm "chưa Dừng" và lúc thẻ được đưa lên: thẻ không được ở lại chờ. Khe được dựng tất định
    /// bằng một bề mặt bọc ngoài thẻ thật, gọi <see cref="ApprovalCardViewModel.DeclineAll"/> ngay trong <c>Present</c>; không ngủ chờ.
    /// </summary>
    public sealed class TheSauDungTests
    {
        private sealed class StoppingSurface : IApprovalSurface, IApprovalDismissals, IApprovalQuestions
        {
            private readonly ApprovalCardViewModel _card;

            public StoppingSurface(ApprovalCardViewModel card) => _card = card;

            public bool StopBeforePresent { get; set; }

            public bool YesThenStopAfterPresent { get; set; }

            public int DeclinedAllCount => _card.DeclinedAllCount;

            public Task? PendingQuestions() => _card.PendingQuestions();

            public Task<ApprovalResponse>? Present(ApprovalRequest request, CancellationToken cancel)
            {
                if (StopBeforePresent)
                {
                    _card.DeclineAll();
                }

                Task<ApprovalResponse>? answer = _card.Present(request, cancel);
                if (YesThenStopAfterPresent)
                {
                    _card.Choose(0);
                    _card.DeclineAll();
                }

                return answer;
            }
        }

        /// <summary>Khi <see cref="Strict"/>: chờ một thẻ chưa ai trả lời thì đếm lại và coi như hết giờ ngay, thay vì chờ thật.</summary>
        private sealed class StrictWaiter : IApprovalWaiter
        {
            private int _unanswered;

            public bool Strict { get; set; } = true;

            public int Unanswered => Volatile.Read(ref _unanswered);

            public bool Wait(Task task, TimeSpan timeout)
            {
                if (Strict && !task.IsCompleted)
                {
                    Interlocked.Increment(ref _unanswered);
                    return false;
                }

                return new BlockingApprovalWaiter().Wait(task, timeout);
            }
        }

        private static ApprovalCardViewModel NewCard() => new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);

        private static bool AskGate(ApprovalBroker broker, char source) => source == 'G'
            ? broker.Confirm(new WriteIntent("delete_elements", 3, destructive: true, summary: "XOA"))
            : new ApprovalProjectReadConsent(broker, () => true).Ask(new ProjectReadQuestion("Nhà A", new[] { "a.docx" }, 0), CancellationToken.None);

        private static async Task<T> Finished<T>(Task<T> task)
        {
            Assert.Same(task, await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(20))));
            return await task;
        }

        [Theory]
        [InlineData('G')]
        [InlineData('R')]
        public async Task StopJustBeforeTheCardGoesUp_IsNoAtOnce_AndTheNextQuestionStillShows(char source)
        {
            ApprovalCardViewModel card = NewCard();
            var surface = new StoppingSurface(card) { StopBeforePresent = true };
            var waiter = new StrictWaiter();
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(60), waiter);
            broker.Attach(surface, () => true);

            Assert.False(AskGate(broker, source));
            Assert.Equal(0, waiter.Unanswered); // không chờ trên thẻ hiện sau khi Dừng
            Assert.False(card.IsOpen);
            Assert.False(card.HasPendingCard);

            surface.StopBeforePresent = false;
            waiter.Strict = false;
            Task<bool> next = Task.Factory.StartNew(() => AskGate(broker, source), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            Assert.True(SpinWait.SpinUntil(() => card.IsOpen, TimeSpan.FromSeconds(20)), "lời hỏi sau không hiện: lượt chưa được trả");
            card.Choose(0);
            Assert.True(await Finished(next));
        }

        [Fact]
        public void YesClickedThenStop_BeforeTheGateResumes_IsNo()
        {
            ApprovalCardViewModel card = NewCard();
            var surface = new StoppingSurface(card) { YesThenStopAfterPresent = true };
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(60), new StrictWaiter());
            broker.Attach(surface, () => true);

            Assert.False(AskGate(broker, 'G'));
            Assert.False(card.HasPendingCard);
        }

        [Fact]
        public async Task StopJustBeforeAnAssistantQuestionGoesUp_HasNoAnswerAtOnce_AndTheNextOneStillShows()
        {
            ApprovalCardViewModel card = NewCard();
            var surface = new StoppingSurface(card) { StopBeforePresent = true };
            var questions = new QuestionBroker("Đóng", TimeSpan.FromSeconds(60));
            questions.Attach(surface);

            Task<int> stopped = questions.AskAsync("HOI?", new[] { "A", "B" }, CancellationToken.None);

            Assert.True(stopped.IsCompleted, "câu hỏi còn chờ sau khi Dừng");
            Assert.Equal(-1, await stopped);
            Assert.False(card.IsOpen);
            Assert.False(card.HasPendingCard);

            surface.StopBeforePresent = false;
            Task<int> next = questions.AskAsync("HOI?", new[] { "A", "B" }, CancellationToken.None);
            Assert.True(card.IsOpen);
            card.Choose(1);
            Assert.Equal(1, await Finished(next));
        }
    }
}
