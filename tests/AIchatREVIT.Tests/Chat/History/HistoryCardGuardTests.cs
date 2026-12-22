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
    /// Lượt test độc lập của bản sửa thẻ xoá: các tình huống lúc thẻ mở mà <see cref="HistoryCardTests"/> chưa thử.
    /// </summary>
    public sealed class HistoryCardGuardTests : IDisposable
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

        /// <summary>A và B mỗi file ba cuộc (x3 đang mở; x2, x1 đã cất), khung chat mới đang ở A.</summary>
        private async Task<Rig> OpenOnAAsync()
        {
            foreach ((ProjectIdentity identity, string prefix) in new[] { (_a, "a"), (_b, "b") })
            {
                await SeedAsync(identity, prefix);
                var more = new Rig(_temp.Path);
                more.Go(identity);
                more.Chat.NewConversation();
                more.Queue.Pump();
                await more.SayAsync(prefix + "3");
                more.History.Flush();
            }

            var rig = new Rig(_temp.Path);
            rig.Go(_a);
            return rig;
        }

        private static ConversationRowViewModel Row(Rig rig, string text)
        {
            rig.History.Conversations.IsOpen = true;
            return rig.History.Conversations.Rows.First(r => r.Line.Contains(text));
        }

        private static void Press(Rig rig, Action press, Action whileOpen, int answer = 0)
        {
            Exception? failed = null;
            rig.Waiter.WhileOpen = () =>
            {
                try
                {
                    rig.Queue.Pump();
                    Assert.True(rig.Card.IsOpen);
                    whileOpen();
                }
                catch (Exception ex)
                {
                    failed = ex;
                }

                rig.Answer(answer);
            };
            press();
            rig.Queue.Pump();
            Assert.Null(failed);
            Assert.Equal(1, rig.Waiter.Asked);
        }

        private static Action DeleteOne(Rig rig, string text)
        {
            ConversationRowViewModel row = Row(rig, text);
            return () => row.DeleteCommand.Execute(null);
        }

        private static Action ClearProject(Rig rig) => () => rig.History.ClearProjectCommand.Execute(null);

        private static Action ClearAll(Rig rig) => () => rig.History.ClearAllCommand.Execute(null);

        private void AssertDisk(ProjectIdentity identity, params string[] expected) =>
            Assert.Equal(expected.OrderBy(x => x, StringComparer.Ordinal), OnDisk(identity).OrderBy(x => x, StringComparer.Ordinal));

        /// <summary>Mở cuộc khác làm cuộc đang hỏi đổi vị trí trong danh sách (a2: từ đầu xuống thứ hai).</summary>
        [Theory]
        [InlineData("a1", "a2", "a2", "a3")]
        [InlineData("a2", "a1", "a1", "a3")]
        public async Task OpeningAnotherConversationWhileTheCardIsOpen_StillDeletesTheAskedOne(string asked, string opened, string left1, string left2)
        {
            Rig rig = await OpenOnAAsync();

            Press(rig, DeleteOne(rig, asked), () => Row(rig, opened).OpenCommand.Execute(null));
            rig.History.Flush();

            AssertDisk(_a, left1, left2);
            AssertDisk(_b, "b1", "b2", "b3");
        }

        [Fact]
        public async Task OpeningTheAskedConversationWhileTheCardIsOpen_DeletesNothing()
        {
            Rig rig = await OpenOnAAsync();

            Press(rig, DeleteOne(rig, "a2"), () => Row(rig, "a2").OpenCommand.Execute(null));
            rig.History.Flush();

            AssertDisk(_a, "a1", "a2", "a3");
            Assert.Contains("a2", rig.Shown);
        }

        [Fact]
        public async Task TheListReorderedByAnotherWindow_TheAskedOneIsStillTheOneDeleted()
        {
            Rig rig = await OpenOnAAsync();

            Press(rig, DeleteOne(rig, "a2"), () =>
            {
                var other = new Rig(_temp.Path);
                other.Go(_a);
                other.Chat.NewConversation();
                other.Queue.Pump();
                other.SayAsync("cua so kia").GetAwaiter().GetResult();
                other.History.Flush();
                rig.History.ToggleEnabledCommand.Execute(null); // tắt rồi bật: đọc lại file, gộp
                rig.History.ToggleEnabledCommand.Execute(null);
                rig.Queue.Pump();
            });
            rig.History.Flush();

            AssertDisk(_a, "a1", "a3", "cua so kia");
            AssertDisk(_b, "b1", "b2", "b3");
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task SavedAsAwayAndBack_TheAskedOneIsDeleted(bool oneConversation)
        {
            Rig rig = await OpenOnAAsync();

            Press(rig, oneConversation ? DeleteOne(rig, "a1") : ClearProject(rig), () =>
            {
                rig.History.DocumentIdentityChanged(Docs.File("doc:1", @"C:\Du an\Nha C.rvt", _a.CreationGuid));
                rig.Queue.Pump();
                rig.History.DocumentIdentityChanged(_a);
                rig.Queue.Pump();
            });
            rig.History.Flush();

            if (oneConversation)
            {
                AssertDisk(_a, "a2", "a3");
            }
            else
            {
                AssertDisk(_a);
            }

            AssertDisk(_b, "b1", "b2", "b3");
            Assert.DoesNotContain(Moved, rig.Shown);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task ASecondDeletePressedWhileTheCardIsOpen_DoesNothing(bool secondIsClearAll)
        {
            Rig rig = await OpenOnAAsync();

            Press(rig, DeleteOne(rig, "a1"), () =>
            {
                (secondIsClearAll ? ClearAll(rig) : ClearProject(rig))();
                rig.Queue.Pump();
            });
            rig.History.Flush();

            AssertDisk(_a, "a2", "a3");
            AssertDisk(_b, "b1", "b2", "b3");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public async Task ClosingTheChatPaneWhileTheCardIsOpen_DeletesNothing(int which)
        {
            Rig rig = await OpenOnAAsync();

            Press(rig, which == 0 ? DeleteOne(rig, "a1") : which == 1 ? ClearProject(rig) : ClearAll(rig), () => rig.Chat.Dispose());
            rig.History.Flush();

            AssertDisk(_a, "a1", "a2", "a3");
            AssertDisk(_b, "b1", "b2", "b3");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public async Task ClosingRevitWhileTheCardIsOpen_ThenAnsweringNo_DeletesNothing(int which)
        {
            Rig rig = await OpenOnAAsync();

            Press(rig, which == 0 ? DeleteOne(rig, "a1") : which == 1 ? ClearProject(rig) : ClearAll(rig), () => rig.History.Flush(), answer: 1);

            AssertDisk(_a, "a1", "a2", "a3");
            AssertDisk(_b, "b1", "b2", "b3");
        }

        [Fact]
        public async Task ClearAll_AfterSwitchingProjects_ClearsEveryProject_AsAsked()
        {
            Rig rig = await OpenOnAAsync();

            Press(rig, ClearAll(rig), () => rig.Go(_b));
            rig.History.Flush();

            Assert.Empty(Directory.GetFiles(new ChatHistoryStore(_temp.Path).Directory));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task SavingSwitchedOffWhileTheCardIsOpen_ClearProjectStillDeletesOnlyTheAskedFile(bool switchProject)
        {
            Rig rig = await OpenOnAAsync();

            Press(rig, ClearProject(rig), () =>
            {
                rig.History.ToggleEnabledCommand.Execute(null);
                rig.Queue.Pump();
                if (switchProject)
                {
                    rig.Go(_b);
                }
            });
            rig.History.Flush();

            if (switchProject)
            {
                AssertDisk(_a, "a1", "a2", "a3");
            }
            else
            {
                AssertDisk(_a);
            }

            AssertDisk(_b, "b1", "b2", "b3");
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task AnUnsavedProject_SwitchedToAnotherUnsavedOne_KeepsBothChats(bool oneConversation)
        {
            var rig = new Rig(_temp.Path);
            ProjectIdentity first = Docs.Unsaved("doc:5");
            ProjectIdentity second = Docs.Unsaved("doc:6", "Project2");
            foreach ((ProjectIdentity identity, string prefix) in new[] { (second, "hai"), (first, "mot") })
            {
                rig.Go(identity);
                await rig.SayAsync(prefix + "1");
                rig.Chat.NewConversation();
                rig.Queue.Pump();
                await rig.SayAsync(prefix + "2");
            }

            Press(rig, oneConversation ? DeleteOne(rig, "mot1") : ClearProject(rig), () => rig.Go(second));

            Assert.Contains("hai2", rig.Shown);
            Assert.Contains(Moved, rig.Shown);
            Assert.NotNull(Row(rig, "hai1"));
            rig.Go(first);
            Assert.Contains("mot2", rig.Shown);
            Assert.NotNull(Row(rig, "mot1"));
        }
    }
}
