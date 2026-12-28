using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1At
{
    /// <summary>
    /// Đợt LV1: thẻ xác nhận trong khung chat (<see cref="ApprovalCardViewModel"/>) và cách <see cref="ChatViewModel"/> giữ lượt chat khi thẻ còn mở:
    /// tin gõ lúc đó không gửi cho Claude, khung chat nhắc hoàn thành thẻ trước.
    /// </summary>
    public sealed class ApprovalCardTests
    {
        private static ApprovalRequest Card(string text = "Hỏi?", params string[] choices) =>
            new ApprovalRequest("AIchatREVIT", text, "Nội dung", new[] { "24 tường", "3 sàn" }, choices.Length == 0 ? new[] { "Đồng ý", "Không" } : choices, declineIndex: choices.Length == 0 ? 1 : choices.Length - 1);

        [Fact]
        public void Present_ShowsTheCard_ChoosingCompletesTheTask_AndClosesIt()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            Task<ApprovalResponse> task = card.Present(Card(), CancellationToken.None)!;
            Assert.True(card.IsOpen);
            Assert.Equal("Hỏi?", card.Instruction);
            Assert.True(card.HasLines);
            Assert.Equal(new[] { "24 tường", "3 sàn" }, card.Lines.ToArray());
            Assert.Equal(new[] { "Đồng ý", "Không" }, card.Choices.Select(c => c.Text).ToArray());
            Assert.True(card.Choices[1].IsDecline);
            Assert.False(task.IsCompleted);

            card.Choices[0].Command.Execute(null);
            Assert.True(task.IsCompleted);
            Assert.Equal(0, task.Result.Choice);
            Assert.False(card.IsOpen);
            Assert.Empty(card.Choices);
        }

        [Fact]
        public void CheckBox_IsPassedOnlyWhenTheCardHasOne()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            Task<ApprovalResponse> plain = card.Present(Card(), CancellationToken.None)!;
            card.IsChecked = true; // không có ô tích: bị bỏ qua
            card.Choose(0);
            Assert.False(plain.Result.Checked);

            var withBox = new ApprovalRequest("t", "i", "c", new string[0], new[] { "a", "b" }, 1, "Tắt hẳn");
            Task<ApprovalResponse> t = card.Present(withBox, CancellationToken.None)!;
            Assert.True(card.HasCheckBox);
            card.IsChecked = true;
            card.Choose(0);
            Assert.True(t.Result.Checked);
            Assert.False(card.IsChecked); // thẻ sau không thừa hưởng ô tích
        }

        [Fact]
        public void SecondCardWaitsInLine_AndShowsAfterTheFirst()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            Task<ApprovalResponse> a = card.Present(Card("Một"), CancellationToken.None)!;
            Task<ApprovalResponse> b = card.Present(Card("Hai"), CancellationToken.None)!;
            Assert.Equal("Một", card.Instruction);
            Assert.True(card.HasMorePending);
            Assert.Equal(2, card.PendingCount);
            card.Choose(1);
            Assert.Equal(1, a.Result.Choice);
            Assert.False(b.IsCompleted);
            Assert.Equal("Hai", card.Instruction);
            Assert.False(card.HasMorePending);
            card.Choose(0);
            Assert.Equal(0, b.Result.Choice);
            Assert.False(card.IsOpen);
        }

        [Fact]
        public void CancelRemovesTheCard_AndTheAnswerIsNone()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            using (var cts = new CancellationTokenSource())
            {
                Task<ApprovalResponse> t = card.Present(Card(), cts.Token)!;
                Assert.True(card.IsOpen);
                cts.Cancel();
                Assert.Equal(-1, t.Result.Choice);
                Assert.False(card.IsOpen);
            }

            // Thẻ đang xếp hàng bị huỷ thì không bao giờ hiện.
            Task<ApprovalResponse> first = card.Present(Card("Một"), CancellationToken.None)!;
            using (var cts = new CancellationTokenSource())
            {
                Task<ApprovalResponse> queued = card.Present(Card("Hai"), cts.Token)!;
                cts.Cancel();
                Assert.Equal(-1, queued.Result.Choice);
            }

            card.Choose(0);
            Assert.True(first.Result.Choice == 0);
            Assert.False(card.IsOpen);
        }

        [Fact]
        public void DeclineAllAndDispose_AreNo_AndAfterDisposeNothingShows()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            Task<ApprovalResponse> a = card.Present(Card(), CancellationToken.None)!;
            Task<ApprovalResponse> b = card.Present(Card(), CancellationToken.None)!;
            card.DeclineAll();
            Assert.Equal(-1, a.Result.Choice);
            Assert.Equal(-1, b.Result.Choice);
            Assert.False(card.IsOpen);

            Task<ApprovalResponse> c = card.Present(Card(), CancellationToken.None)!;
            card.Dispose();
            Assert.Equal(-1, c.Result.Choice);
            Assert.Null(card.Present(Card(), CancellationToken.None));
        }

        [Fact]
        public void ChoosingTwiceOrOutOfRange_DoesNothingExtra()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            Task<ApprovalResponse> t = card.Present(Card(), CancellationToken.None)!;
            card.Choose(5);
            card.Choose(-1);
            Assert.False(t.IsCompleted);
            card.Choose(0);
            card.Choose(1);
            Assert.Equal(0, t.Result.Choice);
        }

        [Fact]
        public void Nudge_ShowsTheReminderOnlyWhileACardIsOpen()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            card.Nudge();
            Assert.False(card.ShowReminder);
            card.Present(Card(), CancellationToken.None);
            card.Nudge();
            Assert.True(card.ShowReminder);
            card.Choose(0);
            Assert.False(card.ShowReminder);
        }

        // ---------- khung chat ----------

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

        private static (ChatViewModel Chat, ApprovalCardViewModel Card, CountingBackend Backend) Chat()
        {
            var backend = new CountingBackend();
            var chat = new ChatViewModel(backend, new InlineUiDispatcher());
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            chat.AttachApproval(card);
            return (chat, card, backend);
        }

        [Fact]
        public void WhileACardIsOpen_TypedMessagesAreNotSent_TheInputIsKept_AndTheUserIsReminded()
        {
            var (chat, card, backend) = Chat();
            card.Present(Card(), CancellationToken.None);
            Assert.True(chat.IsApprovalPending);

            chat.InputText = "Vẽ thêm một bức tường";
            Assert.False(chat.CanSend);
            Assert.False(chat.SendCommand.CanExecute(null));
            chat.Send();
            Assert.Equal(0, backend.Turns);
            Assert.Equal("Vẽ thêm một bức tường", chat.InputText);
            Assert.DoesNotContain(chat.Messages, m => m.IsUser);
            Assert.True(card.ShowReminder);

            // Mọi đường khác bắt đầu lượt cũng bị chặn.
            Assert.False(chat.SendSkillDraftRequest("x", "y", a => { }));
            Assert.Equal(0, backend.Turns);

            card.Choose(0);
            Assert.False(chat.IsApprovalPending);
            Assert.True(chat.CanSend);
            chat.Send();
            chat.CurrentTurn.GetAwaiter().GetResult();
            Assert.Equal(1, backend.Turns);
            Assert.Contains(chat.Messages, m => m.IsUser && m.Text == "Vẽ thêm một bức tường");
        }

        [Fact]
        public void StopNewConversationAndClose_DeclineTheCard()
        {
            var (chat, card, backend) = Chat();
            Task<ApprovalResponse> a = card.Present(Card(), CancellationToken.None)!;
            chat.NewConversation();
            Assert.Equal(-1, a.Result.Choice);
            Assert.False(chat.IsApprovalPending);

            Task<ApprovalResponse> b = card.Present(Card(), CancellationToken.None)!;
            chat.Dispose();
            Assert.Equal(-1, b.Result.Choice);
            Assert.Null(card.Present(Card(), CancellationToken.None));
        }

        [Fact]
        public void StopWhileRunning_DeclinesThePendingCard()
        {
            var backend = new HangingBackend();
            var chat = new ChatViewModel(backend, new InlineUiDispatcher());
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            chat.AttachApproval(card);
            chat.InputText = "Xoá tường";
            chat.Send();
            Assert.True(chat.IsRunning);
            Task<ApprovalResponse> t = card.Present(Card(), CancellationToken.None)!;
            chat.Stop();
            Assert.Equal(-1, t.Result.Choice);
            Assert.False(card.IsOpen);
        }

        private sealed class HangingBackend : IChatBackend
        {
            public string ModeDescription => "Thử";

            public void ResetConversation()
            {
            }

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken) =>
                Task.Delay(Timeout.Infinite, cancellationToken);
        }
    }
}
