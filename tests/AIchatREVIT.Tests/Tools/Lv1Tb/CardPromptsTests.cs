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
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1Tb
{
    /// <summary>
    /// Đợt LV1-TB (chủ dự án dặn 11/12/2026: mọi thông báo của add-in nằm trong khung chat): thẻ thông báo một nút, thẻ xác nhận của skill /
    /// đăng xuất / lịch sử (<see cref="CardPrompts"/>), hàng đợi giữa các loại thẻ, tin chat chen vào, bấm đúp, khung chat đóng.
    /// </summary>
    public sealed class CardPromptsTests
    {
        private sealed class ManualClock
        {
            private TimeSpan _now = TimeSpan.FromSeconds(100);

            public TimeSpan Now => _now;

            public void Advance(TimeSpan by) => _now += by;
        }

        private static (CardPrompts Prompts, ApprovalCardViewModel Card) Surface(TimeSpan? timeout = null)
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            var prompts = new CardPrompts(timeout: timeout ?? TimeSpan.FromSeconds(30));
            prompts.Attach(card);
            return (prompts, card);
        }

        private static async Task<T> InBackground<T>(Func<T> work) => await Task.Run(work).ConfigureAwait(false);

        private static void WaitFor(Func<bool> condition)
        {
            var until = DateTime.UtcNow + TimeSpan.FromSeconds(30);
            while (!condition())
            {
                Assert.True(DateTime.UtcNow < until, "timed out waiting");
                Thread.Sleep(5);
            }
        }

        // ---------- thẻ thông báo ----------

        [Fact]
        public void Notify_ShowsAOneButtonCard_NamedClose_AndClosingItIsTheOnlyWayOut()
        {
            var (prompts, card) = Surface();
            Assert.True(prompts.Notify("Thư mục xuất", "Không mở được thư mục xuất."));
            Assert.True(card.IsOpen);
            Assert.Equal("Thư mục xuất", card.Instruction);
            Assert.Equal("Không mở được thư mục xuất.", card.Content);
            ApprovalChoiceViewModel only = Assert.Single(card.Choices);
            Assert.Equal(ChatTexts.NoticeClose, only.Text);
            Assert.True(only.IsDecline); // nút duy nhất cũng là nút "an toàn"
            Assert.True(prompts.HasOpenCard);

            only.Command.Execute(null);
            Assert.False(card.IsOpen);
            Assert.False(prompts.HasOpenCard);
        }

        [Fact]
        public void Notify_WithNoChatPaneOrADisposedOne_ReturnsFalse_SoTheCallerCanFallBack()
        {
            var prompts = new CardPrompts();
            Assert.False(prompts.Notify("a", "b"));
            Assert.False(prompts.IsAttached);

            var (attached, card) = Surface();
            card.Dispose();
            Assert.False(attached.Notify("a", "b"));

            var (detached, _) = Surface();
            detached.Attach(null);
            Assert.False(detached.Notify("a", "b"));
            Assert.False(detached.Confirm("t", "m", "Có", "Không"));
        }

        [Fact]
        public void Notices_QueueBehindAnOpenCard_AndShowOneAtATime()
        {
            var (prompts, card) = Surface();
            Task<ApprovalResponse> approval = card.Present(
                new ApprovalRequest("t", "Xoá 3 tường?", "c", new string[0], new[] { "Đồng ý", "Không" }, 1), CancellationToken.None)!;
            Assert.True(prompts.Notify("Một", "Tin một"));
            Assert.True(prompts.Notify("Hai", "Tin hai"));
            Assert.Equal("Xoá 3 tường?", card.Instruction);
            Assert.True(card.HasMorePending);
            Assert.Equal(3, card.PendingCount);

            card.Choose(1);
            Assert.True(approval.IsCompleted);
            Assert.Equal("Một", card.Instruction);
            card.Choose(0);
            Assert.Equal("Hai", card.Instruction);
            card.Choose(0);
            Assert.False(card.IsOpen);
        }

        // ---------- thẻ xác nhận của skill / đăng xuất / lịch sử ----------

        [Fact]
        public async Task Confirm_IsTrueOnlyWhenTheCustomerPressesTheConfirmButton()
        {
            var (prompts, card) = Surface();
            Task<bool> yes = InBackground(() => prompts.Confirm("Xoá skill", "Xoá \"cot-vuong-400\"?", "Xoá", "Huỷ"));
            WaitFor(() => card.IsOpen);
            Assert.Equal("Xoá skill", card.Instruction);
            Assert.Equal(new[] { "Xoá", "Huỷ" }, card.Choices.Select(c => c.Text).ToArray());
            Assert.True(card.Choices[1].IsDecline); // "Huỷ" là nút mặc định
            card.Choices[0].Command.Execute(null);
            Assert.True(await yes);

            Task<bool> no = InBackground(() => prompts.Confirm("Xoá skill", "Xoá?", "Xoá", "Huỷ"));
            WaitFor(() => card.IsOpen);
            card.Choices[1].Command.Execute(null);
            Assert.False(await no);
            Assert.False(card.IsOpen);
        }

        [Fact]
        public async Task Confirm_TimeoutDeclineAllAndDispose_AreNo_AndTheCardGoesAway()
        {
            var (shortPrompts, shortCard) = Surface(TimeSpan.FromMilliseconds(150));
            Assert.False(await InBackground(() => shortPrompts.Confirm("t", "m", "Có", "Không"))); // hết giờ
            Assert.False(shortCard.IsOpen);

            var (prompts, card) = Surface();
            Task<bool> stopped = InBackground(() => prompts.Confirm("t", "m", "Có", "Không"));
            WaitFor(() => card.IsOpen);
            card.DeclineAll(); // Dừng / cuộc trò chuyện mới
            Assert.False(await stopped);

            Task<bool> closed = InBackground(() => prompts.Confirm("t", "m", "Có", "Không"));
            WaitFor(() => card.IsOpen);
            card.Dispose(); // khung chat đóng
            Assert.False(await closed);
        }

        [Fact]
        public void Confirm_WhileAnotherCardIsOpen_IsNo_AndTheOpenCardRemindsTheCustomer()
        {
            var (prompts, card) = Surface();
            card.Present(new ApprovalRequest("t", "Xoá?", "c", new string[0], new[] { "Đồng ý", "Không" }, 1), CancellationToken.None);
            Assert.False(card.ShowReminder);
            Assert.False(prompts.Confirm("Xoá skill", "Xoá?", "Xoá", "Huỷ")); // không chặn, không hiện thẻ thứ hai
            Assert.True(card.ShowReminder);
            Assert.Equal(1, card.PendingCount);
            Assert.Equal("Xoá?", card.Instruction);
        }

        [Fact]
        public void ExceptionInTheWaiter_IsNo()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            var prompts = new CardPrompts(new ThrowingWaiter());
            prompts.Attach(card);
            Assert.False(prompts.Confirm("t", "m", "Có", "Không"));
        }

        private sealed class ThrowingWaiter : IApprovalWaiter
        {
            public bool Wait(Task task, TimeSpan timeout) => throw new InvalidOperationException("hỏng");
        }

        // ---------- tin chat chen vào ----------

        private sealed class CountingBackend : IChatBackend
        {
            public int Turns;

            public string ModeDescription => "Thử";

            public void ResetConversation()
            {
            }

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                Interlocked.Increment(ref Turns);
                sink.ReportCompleted("xong");
                return Task.CompletedTask;
            }
        }

        [Fact]
        public void WhileANoticeIsOpen_TypedMessagesAreNotSent_UntilTheCustomerClosesIt()
        {
            var backend = new CountingBackend();
            var prompts = new CardPrompts();
            var chat = new ChatViewModel(backend, new InlineUiDispatcher(), null, prompts);
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            chat.AttachApproval(card);
            prompts.Attach(card);

            Assert.True(prompts.Notify("Thư mục xuất", "Không mở được."));
            chat.InputText = "Vẽ thêm tường";
            Assert.False(chat.CanSend);
            chat.Send();
            Assert.Equal(0, backend.Turns);
            Assert.Equal("Vẽ thêm tường", chat.InputText); // ô nhập giữ nguyên
            Assert.True(card.ShowReminder);

            card.Choose(0);
            chat.Send();
            chat.CurrentTurn.GetAwaiter().GetResult();
            Assert.Equal(1, backend.Turns);
        }

        [Fact]
        public void LogoutConfirmation_IsACardInTheChat_AndNoAnswerMeansStayLoggedIn()
        {
            // Hỏi đăng xuất đi qua IChatPrompts: khi còn thẻ khác mở thì là "Không".
            var (prompts, card) = Surface();
            card.Present(new ApprovalRequest("t", "i", "c", new string[0], new[] { "Đồng ý", "Không" }, 1), CancellationToken.None);
            Assert.False(((IChatPrompts)prompts).Confirm(ChatTexts.LogoutConfirmTitle, ChatTexts.LogoutConfirmMessage, ChatTexts.LogoutConfirmButton, ChatTexts.CancelButton));
        }

        // ---------- chống bấm đúp ----------

        private static ApprovalRequest YesNo(string text) => new ApprovalRequest("t", text, "c", new string[0], new[] { "Đồng ý", "Không" }, 1);

        [Fact]
        public void ANewCard_IgnoresEveryClickDuringTheFirstHalfSecond_ThenAnswers()
        {
            var clock = new ManualClock();
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), clock: () => clock.Now);
            Task<ApprovalResponse> t = card.Present(YesNo("Một"), CancellationToken.None)!;
            card.Choose(0);
            card.Choices[0].Command.Execute(null);
            Assert.False(t.IsCompleted);
            clock.Advance(TimeSpan.FromMilliseconds(499));
            card.Choose(0);
            Assert.False(t.IsCompleted);
            Assert.True(card.IsOpen);
            clock.Advance(TimeSpan.FromMilliseconds(1));
            card.Choose(0);
            Assert.True(t.IsCompleted);
            Assert.Equal(0, t.Result.Choice);
        }

        [Fact]
        public void DoubleClickOnYes_DoesNotAnswerTheNextCard_AndEachCardGetsItsOwnQuietWindow()
        {
            var clock = new ManualClock();
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), clock: () => clock.Now);
            Task<ApprovalResponse> first = card.Present(YesNo("Một"), CancellationToken.None)!;
            Task<ApprovalResponse> second = card.Present(YesNo("Hai"), CancellationToken.None)!;
            clock.Advance(TimeSpan.FromSeconds(2));
            ApprovalChoiceViewModel yes = card.Choices[0];
            yes.Command.Execute(null); // cú bấm thứ nhất: trả lời thẻ "Một", thẻ "Hai" hiện ra
            Assert.True(first.IsCompleted);
            Assert.Equal("Hai", card.Instruction);
            card.Choices[0].Command.Execute(null); // cú bấm thứ hai của cú bấm đúp: bị bỏ qua
            card.Choose(0);
            Assert.False(second.IsCompleted);
            Assert.True(card.IsOpen);

            clock.Advance(TimeSpan.FromMilliseconds(600));
            card.Choices[1].Command.Execute(null);
            Assert.Equal(1, second.Result.Choice);
        }

        [Fact]
        public void TheQuietWindowAppliesToNoticesToo_AndIsTheOneInTheLimitsFile()
        {
            Assert.Equal(TimeSpan.FromMilliseconds(500), SafetyLimits.ApprovalIgnoreClicksFor);
            var clock = new ManualClock();
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), clock: () => clock.Now);
            var prompts = new CardPrompts();
            prompts.Attach(card);
            prompts.Notify("a", "b");
            card.Choose(0);
            Assert.True(card.IsOpen);
            clock.Advance(SafetyLimits.ApprovalIgnoreClicksFor);
            card.Choose(0);
            Assert.False(card.IsOpen);
        }

        [Fact]
        public void TheRealClock_AlsoIgnoresAnImmediateClick()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher()); // mặc định như add-in dùng
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Task<ApprovalResponse> t = card.Present(YesNo("x"), CancellationToken.None)!;
            card.Choose(0);
            if (watch.Elapsed < TimeSpan.FromMilliseconds(200)) // máy CI đứng hình gần nửa giây giữa hai dòng thì không khẳng định (tránh chập chờn)
            {
                Assert.False(t.IsCompleted);
            }

            card.DeclineAll();
            Assert.True(t.IsCompleted);
        }

        [Fact]
        public void ANegativeQuietWindow_IsRefused()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.FromSeconds(-1)));
        }
    }
}
