using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>
    /// Thẻ hỏi xoá lịch sử còn mở mà khách đổi dự án (lỗi H1, H2): bấm Xoá chỉ được xoá đúng cuộc / file mà thẻ đã hỏi. Dùng thẻ
    /// thật (<see cref="CardPrompts"/>, <see cref="ApprovalCardViewModel"/>); "lúc thẻ đang mở" là trong bộ chờ của thẻ, nơi add-in bơm
    /// tin nhắn của luồng giao diện.
    /// </summary>
    public sealed class HistoryCardTests : IDisposable
    {
        private const string Moved = "Khung chat đã đổi sang cuộc khác nên mình chưa xoá gì. Bạn bấm xoá lại nhé.";

        private readonly TempDirectory _temp = new TempDirectory();
        private readonly ProjectIdentity _a = Docs.File("doc:1", @"C:\Du an\Nha A.rvt");
        private readonly ProjectIdentity _b = Docs.File("doc:2", @"C:\Du an\Nha B.rvt", "6f1c2a3b-0000-4000-8000-00000000000b");

        public void Dispose() => _temp.Dispose();

        private sealed class Waiter : IApprovalWaiter
        {
            public Action WhileOpen = () => { };
            public int Asked;

            public bool Wait(Task task, TimeSpan timeout)
            {
                Asked++;
                WhileOpen();
                return task.IsCompleted;
            }
        }

        private sealed class Rig
        {
            public readonly QueuedUiDispatcher Queue = new QueuedUiDispatcher();
            public readonly Waiter Waiter = new Waiter();
            public readonly FakeSessionBackend Backend = new FakeSessionBackend();
            public readonly ApprovalCardViewModel Card;
            public readonly ChatViewModel Chat;
            public readonly ChatHistoryController History;

            public Rig(string directory)
            {
                var prompts = new CardPrompts(Waiter);
                Chat = new ChatViewModel(Backend, Queue, null, prompts);
                Card = new ApprovalCardViewModel(Queue, TimeSpan.Zero);
                Chat.AttachApproval(Card);
                prompts.Attach(Card);
                History = new ChatHistoryController(new ChatHistoryStore(directory), new MemoryChatHistorySettings(), Backend);
                Chat.AttachHistory(History);
            }

            public async Task SayAsync(string text)
            {
                Chat.InputText = text;
                Chat.Send();
                await Chat.CurrentTurn;
                Queue.Pump();
            }

            public void Go(ProjectIdentity identity)
            {
                History.ActivateDocument(identity);
                Queue.Pump();
            }

            public void Answer(int choice)
            {
                Card.Choose(choice);
                Queue.Pump();
            }

            public IEnumerable<string> Shown => Chat.Messages.Select(m => m.Text);
        }

        private async Task SeedAsync(ProjectIdentity identity, string prefix)
        {
            var rig = new Rig(_temp.Path);
            rig.Go(identity);
            await rig.SayAsync(prefix + "1");
            rig.Chat.NewConversation();
            rig.Queue.Pump();
            await rig.SayAsync(prefix + "2");
            rig.History.Flush();
        }

        private List<string> OnDisk(ProjectIdentity identity)
        {
            HistoryLoadResult result = new ChatHistoryStore(_temp.Path).Load(identity.HistoryCode!, null);
            return result.Record == null
                ? new List<string>()
                : result.Record.Messages.Concat(result.Record.Archived.SelectMany(c => c.Messages))
                    .Where(m => m.Role == HistoryRole.User).Select(m => m.Text).ToList();
        }

        /// <summary>Bấm nút xoá (cả file, hoặc cuộc đã cất đầu danh sách) rồi làm <paramref name="whileOpen"/> lúc thẻ mở.</summary>
        private async Task<Rig> DeleteWhileAsync(bool oneConversation, Action<Rig> whileOpen, int answer = 0)
        {
            await SeedAsync(_a, "a");
            await SeedAsync(_b, "b");
            var rig = new Rig(_temp.Path);
            rig.Go(_a);
            Exception? failed = null;
            rig.Waiter.WhileOpen = () =>
            {
                try
                {
                    rig.Queue.Pump(); // thẻ đã hiện lên khung chat, như khi add-in bơm tin nhắn
                    Assert.True(rig.Card.IsOpen);
                    whileOpen(rig);
                }
                catch (Exception ex)
                {
                    failed = ex; // thẻ nuốt lỗi của bộ chờ (coi như "Không"): giữ lại để báo
                }

                rig.Answer(answer);
            };
            if (oneConversation)
            {
                rig.History.Conversations.IsOpen = true;
                rig.History.Conversations.Rows.First(r => !r.IsCurrent).DeleteCommand.Execute(null);
            }
            else
            {
                rig.History.ClearProjectCommand.Execute(null);
            }

            rig.Queue.Pump();
            Assert.Null(failed);
            Assert.Equal(1, rig.Waiter.Asked);
            rig.History.Flush();
            return rig;
        }

        private void AssertNothingDeleted(Rig rig)
        {
            Assert.Equal(new[] { "a2", "a1" }, OnDisk(_a));
            Assert.Equal(new[] { "b2", "b1" }, OnDisk(_b));
            Assert.Single(rig.Shown, t => t == Moved);
        }

        private void AssertAskedOneDeleted(Rig rig, bool oneConversation)
        {
            Assert.Equal(oneConversation ? new[] { "a2" } : new string[0], OnDisk(_a));
            Assert.Equal(new[] { "b2", "b1" }, OnDisk(_b));
            Assert.DoesNotContain(Moved, rig.Shown);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task SwitchedToAnotherProject_NothingIsDeleted(bool oneConversation)
        {
            Rig rig = await DeleteWhileAsync(oneConversation, r => r.Go(_b));

            AssertNothingDeleted(rig);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task SwitchedAwayAndBack_TheAskedOneIsDeleted(bool oneConversation)
        {
            Rig rig = await DeleteWhileAsync(oneConversation, r =>
            {
                r.Go(_b);
                r.Go(_a);
            });

            AssertAskedOneDeleted(rig, oneConversation);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task TheAskedProjectWasClosed_NothingIsDeleted(bool oneConversation)
        {
            Rig rig = await DeleteWhileAsync(oneConversation, r =>
            {
                r.History.CloseDocument(_a.RuntimeKey);
                r.Queue.Pump();
            });

            AssertNothingDeleted(rig);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task TheAskedProjectWasClosedAndReopened_NothingIsDeleted(bool oneConversation)
        {
            Rig rig = await DeleteWhileAsync(oneConversation, r =>
            {
                r.History.CloseDocument(_a.RuntimeKey);
                r.Queue.Pump();
                r.Go(Docs.File("doc:9", @"C:\Du an\Nha A.rvt"));
            });

            AssertNothingDeleted(rig);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task SavedAsWhileTheCardWasOpen_NothingIsDeleted(bool oneConversation)
        {
            ProjectIdentity saved = Docs.File("doc:1", @"C:\Du an\Nha C.rvt", _a.CreationGuid);

            Rig rig = await DeleteWhileAsync(oneConversation, r =>
            {
                r.History.DocumentIdentityChanged(saved);
                r.Queue.Pump();
            });

            AssertNothingDeleted(rig);
            Assert.Equal(new[] { "a2", "a1" }, OnDisk(saved));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task NoTurnStartsWhileTheCardIsOpen_AndTheAskedOneIsDeleted(bool oneConversation)
        {
            Rig rig = await DeleteWhileAsync(oneConversation, r =>
            {
                r.Chat.InputText = "chen ngang";
                r.Chat.Send();
                r.Queue.Pump();
                Assert.False(r.Chat.IsRunning);
                Assert.Empty(r.Backend.ResumedWith);
            });

            AssertAskedOneDeleted(rig, oneConversation);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task AnsweringNo_DeletesNothing_AndSaysNothing(bool oneConversation)
        {
            Rig rig = await DeleteWhileAsync(oneConversation, r => r.Go(_b), answer: 1);

            Assert.Equal(new[] { "a2", "a1" }, OnDisk(_a));
            Assert.Equal(new[] { "b2", "b1" }, OnDisk(_b));
            Assert.DoesNotContain(Moved, rig.Shown);
        }
    }
}
