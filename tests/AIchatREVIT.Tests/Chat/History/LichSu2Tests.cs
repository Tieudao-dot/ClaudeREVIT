using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>
    /// Việc riêng "Lịch sử trò chuyện", đợt 2: gộp và ghi không cắt theo số cuộc (H3), cuộc kẹt mang đúng mã tạo file (H4), cuộc trống
    /// không xoá lịch sử chưa hiện, thẻ "Cuộc mới", cắt tin cũ tách khỏi trần số cuộc và cỡ file.
    /// </summary>
    public sealed partial class LichSu2Tests : IDisposable
    {
        private const int Max = HistoryLimits.MaxConversationsPerFile;

        private readonly TempDirectory _temp = new TempDirectory();
        private readonly ProjectIdentity _a = Docs.File("doc:1", @"C:\Du an\Nha A.rvt");
        private readonly ProjectIdentity _b = Docs.File("doc:2", @"C:\Du an\Nha B.rvt", "6f1c2a3b-0000-4000-8000-00000000000b");

        public void Dispose() => _temp.Dispose();

        private sealed class Rig
        {
            public readonly QueuedUiDispatcher Queue = new QueuedUiDispatcher();
            public readonly FakeSessionBackend Backend = new FakeSessionBackend();
            public readonly ChatViewModel Chat;
            public readonly ChatHistoryController History;

            public Rig(string directory, IChatPrompts? prompts = null, Func<DateTimeOffset>? clock = null)
            {
                Chat = new ChatViewModel(Backend, Queue, null, prompts ?? new HistoryPrompts());
                History = new ChatHistoryController(new ChatHistoryStore(directory, clock), new MemoryChatHistorySettings(), Backend);
                Chat.AttachHistory(History);
            }

            public async Task SayAsync(string text)
            {
                Chat.InputText = text;
                Chat.Send();
                await Chat.CurrentTurn;
                Queue.Pump();
            }

            public void Go(ProjectIdentity identity) { History.ActivateDocument(identity); Queue.Pump(); }

            public void New() { Chat.NewConversation(); Queue.Pump(); }

            public void Close(string runtimeKey) { History.CloseDocument(runtimeKey); Queue.Pump(); }

            public List<string> ShownFromUser => Chat.Messages.Where(m => m.Role == ChatRole.User).Select(m => m.Text).ToList();

            public bool Shows(string notice) => Chat.Messages.Any(m => m.Text == notice);
        }

        private ChatHistoryStore Store => new ChatHistoryStore(_temp.Path);

        private string PathOf(ProjectIdentity identity) => Store.PathOf(identity.HistoryCode!);

        private List<string> OnDisk(ProjectIdentity identity)
        {
            HistoryLoadResult result = Store.Load(identity.HistoryCode!, null);
            return result.Record!.Messages.Concat(result.Record.Archived.SelectMany(c => c.Messages))
                .Where(m => m.Role == HistoryRole.User).Select(m => m.Text).ToList();
        }

        private async Task SeedAsync(ProjectIdentity identity, string prefix, int conversations)
        {
            var rig = new Rig(_temp.Path);
            rig.Go(identity);
            for (int i = 1; i <= conversations; i++)
            {
                if (i > 1)
                {
                    rig.New();
                }

                await rig.SayAsync(prefix + i);
            }

            rig.History.Flush();
        }

        /// <summary>Ghi thẳng một file <paramref name="count"/> cuộc (cả cuộc đang mở), không qua phần cắt của kho.</summary>
        private void WriteRaw(ProjectIdentity identity, int count)
        {
            var record = new ChatHistoryRecord { CreationGuid = identity.CreationGuid, LastOpened = DateTimeOffset.UtcNow };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "r1"));
            for (int i = 2; i <= count; i++)
            {
                var archived = new ArchivedConversation(i.ToString("x32"), "r" + i, DateTimeOffset.UtcNow);
                archived.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "r" + i));
                record.Archived.Add(archived);
            }

            Directory.CreateDirectory(Store.Directory);
            File.WriteAllBytes(PathOf(identity), ChatHistoryStore.Serialize(record));
        }

        // ---- H3: không cắt theo số cuộc ngoài lúc khách tạo cuộc mới ----

        [Theory]
        [InlineData(1)]
        [InlineData(20)]
        public async Task SaveAsOverAFullHistory_AfterChatting_KeepsTheTargetsConversations(int mine)
        {
            await SeedAsync(_b, "b", Max);
            var rig = new Rig(_temp.Path);
            rig.Go(_a);
            for (int i = 1; i <= mine; i++)
            {
                if (i > 1)
                {
                    rig.New();
                }

                await rig.SayAsync("a" + i);
            }

            rig.History.DocumentIdentityChanged(Docs.File("doc:1", @"C:\Du an\Nha B.rvt", _a.CreationGuid));
            rig.Queue.Pump();
            Assert.Equal(mine + Max, OnDisk(_b).Count);

            await rig.SayAsync("chat tiep"); // chat tiếp trong cuộc đang mở: không thêm cuộc, không cắt
            rig.History.Flush();
            Assert.Equal(mine + Max + 1, OnDisk(_b).Count);
        }

        [Fact]
        public async Task AnOverFullFile_KeepsItsCount_WhenReopenedRenamedChattedAndClosed()
        {
            WriteRaw(_a, 25);
            var rig = new Rig(_temp.Path);
            rig.Go(_a);
            Assert.Equal(25, OnDisk(_a).Count);

            await rig.SayAsync("them vao cuoc dang mo");
            rig.History.Conversations.IsOpen = true;
            rig.History.Conversations.Rows.Last().OpenCommand.Execute(null);
            rig.Queue.Pump();
            Assert.Equal(26, OnDisk(_a).Count);
            Assert.True(rig.History.RenameConversation("current", "ten moi"));
            await rig.SayAsync("chat trong cuoc mo lai");
            rig.Close("doc:1");
            var next = new Rig(_temp.Path);
            next.Go(_a);
            await next.SayAsync("mo lai Revit");
            next.History.Flush();

            List<string> saved = OnDisk(_a);
            Assert.Equal(25, saved.Except(new[] { "them vao cuoc dang mo", "chat trong cuoc mo lai", "mo lai Revit" }).Count());
            Assert.Equal(24, next.History.ArchivedCount);
        }

        [Theory]
        [InlineData(Max, false)]
        [InlineData(Max, true)]
        [InlineData(25, false)]
        [InlineData(25, true)]
        public async Task CreatingAConversation_DropsExactlyOneOldest_AndSaysSo(int count, bool chattedFirst)
        {
            WriteRaw(_a, count);
            var rig = new Rig(_temp.Path);
            rig.Go(_a);
            if (chattedFirst)
            {
                await rig.SayAsync("truoc khi tao");
            }

            rig.New();
            Assert.Equal(count - 1, rig.History.ArchivedCount);
            Assert.True(rig.Shows(ChatTexts.ConversationFull));
            rig.New(); // cuộc đang mở còn trống: không có cuộc mới nào được tạo, không bỏ thêm
            Assert.Equal(count - 1, rig.History.ArchivedCount);
            await rig.SayAsync("cuoc moi");
            rig.History.Flush();

            List<string> saved = OnDisk(_a);
            Assert.DoesNotContain("r" + count, saved);
            Assert.Contains("r" + (count - 1), saved);
            Assert.Equal(count, saved.Count(t => t != "truoc khi tao")); // giữ mức dư
        }

        [Fact]
        public void TheDroppedConversationNotice_IsTheApprovedSentence() =>
            Assert.Equal("Danh sách đã đầy nên mình bỏ cuộc trò chuyện cũ nhất để nhường chỗ cho cuộc mới.", ChatTexts.ConversationFull);

        [Fact]
        public void CreatingAConversation_BelowTheLimit_DropsNothing()
        {
            WriteRaw(_a, Max - 1);
            var rig = new Rig(_temp.Path);
            rig.Go(_a);
            rig.New();

            Assert.Equal(Max - 1, rig.History.ArchivedCount);
            Assert.False(rig.Shows(ChatTexts.ConversationFull));
            Assert.Equal(Max - 1, OnDisk(_a).Count);
        }

        [Fact]
        public async Task CreatingAConversation_WithTheListOpen_SaysSoInTheList()
        {
            WriteRaw(_a, Max);
            var rig = new Rig(_temp.Path);
            rig.Go(_a);
            rig.History.Conversations.IsOpen = true;
            rig.New();
            await Task.Yield();

            Assert.Equal(ChatTexts.ConversationFull, rig.History.Conversations.Feedback);
        }
    }
}
