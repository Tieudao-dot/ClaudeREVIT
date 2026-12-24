using System;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.FbDungThu
{
    /// <summary>
    /// Điều tra lỗi dùng thử S5 (thẻ hỏi tự thành "Không" sau 0,05–0,1 giây). Các bài này ghi lại hành vi HIỆN TẠI: đường nào cho ra
    /// "Không" mà không có cú bấm, và đường nào cũng KHÔNG đồng ý. Không dựng được ở đây: WPF (DispatcherFrame, cửa sổ thẻ) và Revit
    /// (DockablePane.IsShown) — thay bằng bản giả.
    /// </summary>
    public sealed class S5CardWithoutClickTests
    {
        private static WriteIntent Delete() => new WriteIntent(ToolNames.DeleteElements, 2, true, "Xoá 2 phần tử.");

        private static ApprovalCardViewModel FrozenClockCard() =>
            new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.FromMilliseconds(500), () => TimeSpan.FromSeconds(100));

        private sealed class FakeWaiter : IApprovalWaiter
        {
            public Func<Task, bool> OnWait { get; set; } = task => task.IsCompleted;

            public bool Wait(Task task, TimeSpan timeout) => OnWait(task);
        }

        [Fact]
        public void ButtonClick_InTheFirstHalfSecond_IsIgnored_SoItCannotBeTheCause()
        {
            var card = FrozenClockCard();
            Task<ApprovalResponse> answer = card.Present(new ApprovalRequest("t", "i", "c", new string[0], new[] { "a", "b" }, 1), default)!;

            card.Choose(1);
            card.Choices[1].Command.Execute(null);

            Assert.False(answer.IsCompleted);
        }

        [Fact]
        public async Task EscOrWindowClose_DeclinesEvenInTheFirstHalfSecond()
        {
            var card = FrozenClockCard();
            Task<ApprovalResponse> answer = card.Present(new ApprovalRequest("t", "i", "c", new string[0], new[] { "a", "b" }, 1), default)!;

            Assert.True(card.Dismiss());
            Assert.Equal(1, (await answer).Choice);
        }

        [Fact]
        public void PaneNotShownOnce_IsNoWithoutAnyCard_ThenTheNextCallShowsTheCard()
        {
            var card = FrozenClockCard();
            var waiter = new FakeWaiter();
            var broker = new ApprovalBroker(waiter: waiter);
            int asked = 0;
            broker.Attach(card, () => asked++ > 0); // lần đầu "chưa hiện" (như pane.Show() chưa kịp có hiệu lực)
            int shown = 0;
            card.CardShown += (s, e) => shown++;
            var gate = new SafetyPolicyGate(broker);

            SafetyDecision first = gate.Review(Delete());

            Assert.False(first.Allowed);
            Assert.False(first.DeclinedByUser);
            Assert.True(first.CardNotAsked); // chưa có thẻ nào thì không được báo "khách từ chối"
            Assert.Equal(0, shown);

            waiter.OnWait = task => false;
            Assert.False(gate.Review(Delete()).Allowed);
            Assert.Equal(1, shown);
        }

        [Theory]
        [InlineData(true)] // PushFrame ném lỗi (dispatcher đang tạm ngưng xử lý)
        [InlineData(false)] // vòng bơm tin nhắn thoát sớm, chưa ai trả lời
        public void WaiterFailingAtOnce_IsNo_AndTheNextCardWorks(bool throws)
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            var waiter = new FakeWaiter
            {
                OnWait = task => throws ? throw new InvalidOperationException("suspended") : false,
            };
            var broker = new ApprovalBroker(waiter: waiter);
            broker.Attach(card, () => true);

            Assert.False(broker.Confirm(Delete()));
            Assert.False(card.IsOpen);

            waiter.OnWait = task =>
            {
                card.Choose(0);
                return task.IsCompleted;
            };
            Assert.True(broker.Confirm(Delete()));
        }

        [Fact]
        public void CardWindowFailingToOpen_IsNo_AndLeavesALineInTheChat()
        {
            using (var chat = new ChatViewModel(new EchoChatBackend(), new InlineUiDispatcher()))
            {
                var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
                chat.AttachApproval(card);
                EventHandler fail = (s, e) =>
                {
                    if (chat.Desk.Content == CardDeskContent.Card)
                    {
                        chat.Desk.WindowFailed(); // như CardWindows khi window.Show() ném lỗi
                    }
                };
                chat.Desk.ContentChanged += fail;
                var broker = new ApprovalBroker();
                broker.Attach(card, () => true);

                Assert.False(broker.Confirm(Delete()));
                Assert.Contains(chat.Messages, m => m.Text == AIchatREVIT.Chat.ChatTexts.CardWindowFailed);
                Assert.False(card.HasPendingCard);
            }
        }
    }
}
