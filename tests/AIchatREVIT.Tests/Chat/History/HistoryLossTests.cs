using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Tests.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>
    /// Không mất lịch sử của khách: file chưa đọc được thì không ghi đè, không xoá; file hỏng thật được giữ lại; đọc lại được thì gộp.
    /// "File đang bận" giả bằng một <see cref="FileStream"/> khác giữ với <see cref="FileShare.None"/>. Trên Linux / Mac khoá đó không
    /// chặn xoá hay đổi tên, nên test "file còn nguyên" bắt được cả đường mã lỡ tay xoá.
    /// </summary>
    public sealed class HistoryLossTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();
        private readonly ProjectIdentity _a = Docs.File("doc:1", @"C:\Du an\Nha A.rvt");
        private readonly ProjectIdentity _b = Docs.File("doc:2", @"C:\Du an\Nha B.rvt", "6f1c2a3b-0000-4000-8000-00000000000b");
        private DateTimeOffset _now = DateTimeOffset.UtcNow;

        public void Dispose() => _temp.Dispose();

        // Dispatcher xếp hàng như luồng giao diện thật (WpfUiDispatcher luôn BeginInvoke): lịch sử ghi và thêm tin sau sự kiện của
        // danh sách tin, không phải bên trong nó.
        private readonly Dictionary<HistoryChat, QueuedUiDispatcher> _queues = new Dictionary<HistoryChat, QueuedUiDispatcher>();

        private HistoryChat Open(IChatHistorySettings? settings = null)
        {
            var queue = new QueuedUiDispatcher();
            var chat = new HistoryChat(_temp.Path, null, queue, () => _now, settings);
            _queues.Add(chat, queue);
            return chat;
        }

        private async Task SayAsync(HistoryChat revit, string text)
        {
            revit.Chat.InputText = text;
            Assert.True(revit.Chat.CanSend, "Không gửi được: " + revit.Chat.StatusText);
            revit.Chat.Send();
            await revit.Chat.CurrentTurn;
            _queues[revit].Pump();
            Assert.False(revit.Chat.IsRunning);
        }

        /// <summary>Giữa hai thao tác của khách, việc đang xếp hàng trên luồng giao diện đã chạy hết.</summary>
        private void Pump(HistoryChat revit) => _queues[revit].Pump();

        private void NewConversation(HistoryChat revit)
        {
            revit.Chat.NewConversation();
            _queues[revit].Pump();
        }

        private string PathOf(ProjectIdentity identity) => new ChatHistoryStore(_temp.Path).PathOf(identity.HistoryCode!);

        private static FileStream Hold(string path) => new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        /// <summary>Lịch sử có sẵn: một cuộc đã cất ("cu 1") và một cuộc đang mở ("cu 2").</summary>
        private async Task<byte[]> SeedAsync(ProjectIdentity identity)
        {
            HistoryChat first = Open();
            first.History.ActivateDocument(identity);
            Pump(first);
            await SayAsync(first, "cu 1");
            NewConversation(first);
            await SayAsync(first, "cu 2");
            first.History.Flush();
            return File.ReadAllBytes(PathOf(identity));
        }

        /// <summary>Mọi câu của khách đang có trên đĩa của một file dự án, ở cuộc đang mở và các cuộc đã cất.</summary>
        private List<string> OnDisk(ProjectIdentity identity)
        {
            HistoryLoadResult result = new ChatHistoryStore(_temp.Path, () => _now).Load(identity.HistoryCode!, null);
            Assert.Equal(HistoryLoadStatus.Loaded, result.Status);
            return result.Record!.Messages.Concat(result.Record.Archived.SelectMany(c => c.Messages))
                .Where(m => m.Role == HistoryRole.User).Select(m => m.Text).ToList();
        }

        [Fact]
        public async Task WhileTheFileIsBusy_NothingWritesOrDeletesIt_ByAnyPath()
        {
            byte[] before = await SeedAsync(_a);
            HistoryChat revit = Open();
            using (Hold(PathOf(_a)))
            {
                revit.History.ActivateDocument(_a);
                Pump(revit);
                Assert.Contains("S:" + ChatTexts.HistoryBusy, revit.Shown);
                revit.History.Flush();                                   // đóng Revit, chưa chat
                revit.History.ActivateDocument(_b);                      // đổi file
                Pump(revit);
                revit.History.ActivateDocument(_a);
                Pump(revit);
                await SayAsync(revit, "moi 1");                           // sau lượt
                NewConversation(revit);                            // cất
                await SayAsync(revit, "moi 2");
                revit.History.ToggleEnabledCommand.Execute(null);        // tắt
                revit.History.ToggleEnabledCommand.Execute(null);        // bật
                revit.History.Conversations.IsOpen = true;
                Assert.Equal(ChatTexts.ConversationsBusy, revit.History.Conversations.StateText);
                Assert.False(revit.History.RenameConversation("current", "ten moi"));
                string archived = revit.History.Conversations.Rows.First(r => !r.IsCurrent).Id;
                revit.History.Conversations.Rows.First(r => r.Id == archived).DeleteCommand.Execute(null);
                revit.History.DocumentIdentityChanged(_a);
                Pump(revit);
                revit.History.CloseDocument(_a.RuntimeKey);              // đóng file
                Pump(revit);
                revit.History.ActivateDocument(_b);                      // thử lại cuộc đã đóng
                Pump(revit);
                revit.History.Flush();
            }

            Assert.Equal(before, File.ReadAllBytes(PathOf(_a)));
        }

        [Fact]
        public async Task ReleasedBeforeTheCustomerChats_TheHistoryShowsAsUsual_AndTheSessionResumes()
        {
            await SeedAsync(_a);
            HistoryChat revit = Open();
            using (Hold(PathOf(_a)))
            {
                revit.History.ActivateDocument(_a);
                Pump(revit);
            }

            revit.History.ActivateDocument(_b);
            Pump(revit);
            revit.History.ActivateDocument(_a);
            Pump(revit);

            Assert.Contains("U:cu 2", revit.Shown);
            Assert.NotNull(revit.Backend.CurrentSessionId); // phiên của cuộc cũ được nối lại
            revit.History.Flush();
            Assert.Equal(new[] { "cu 2", "cu 1" }, OnDisk(_a));
        }

        [Fact]
        public async Task ReleasedAfterTheCustomerChatted_KeepsTheScreen_PutsTheOldOnesInTheList_AndDoesNotResume()
        {
            await SeedAsync(_a);
            HistoryChat revit = Open();
            using (Hold(PathOf(_a)))
            {
                revit.History.ActivateDocument(_a);
                Pump(revit);
            }

            await SayAsync(revit, "moi");

            Assert.Contains("U:moi", revit.Shown);
            Assert.DoesNotContain("U:cu 2", revit.Shown);
            Assert.Single(revit.Shown, t => t == "S:" + ChatTexts.HistoryRecovered);
            Assert.Null(Assert.Single(revit.Backend.ResumedWith)); // lượt mới chạy phiên mới, không nối phiên cũ
            Assert.Equal(new[] { "moi", "cu 2", "cu 1" }, OnDisk(_a));
        }

        [Fact]
        public async Task BusyUntilTheFileIsClosed_ThenFreed_TheNewChatIsKeptAndSavedLater()
        {
            await SeedAsync(_a);
            HistoryChat revit = Open();
            using (Hold(PathOf(_a)))
            {
                revit.History.ActivateDocument(_a);
                Pump(revit);
                await SayAsync(revit, "moi");
                revit.History.CloseDocument(_a.RuntimeKey);
                Pump(revit);
            }

            revit.History.Flush();

            Assert.Equal(new[] { "moi", "cu 2", "cu 1" }, OnDisk(_a));
        }

        [Fact]
        public async Task ReopeningAFileWhoseChatCouldNotBeSaved_ShowsThatChatAgain()
        {
            await SeedAsync(_a);
            HistoryChat revit = Open();
            using (Hold(PathOf(_a)))
            {
                revit.History.ActivateDocument(_a);
                Pump(revit);
                await SayAsync(revit, "moi");
                revit.History.CloseDocument(_a.RuntimeKey);
                Pump(revit);
                revit.History.ActivateDocument(Docs.File("doc:9", @"C:\Du an\Nha A.rvt"));
                Pump(revit);
                Assert.Contains("U:moi", revit.Shown);
                Assert.Contains("S:" + ChatTexts.HistoryBusy, revit.Shown);
            }
        }

        [Fact]
        public async Task ShortlyBusy_IsReadOnARetry_AndAlwaysBusy_CostsOneRoundOfRetriesPerOperation()
        {
            await SeedAsync(_a);
            HistoryChat revit = Open();
            FileStream held = Hold(PathOf(_a));
            var pauses = new List<TimeSpan>();
            revit.Store.Pause = wait =>
            {
                pauses.Add(wait);
                if (pauses.Count == HistoryLimits.ReadAttempts - 1)
                {
                    held.Dispose();
                }
            };
            revit.History.ActivateDocument(_a);
            Pump(revit);
            Assert.Contains("U:cu 2", revit.Shown);
            Assert.Equal(HistoryLimits.ReadAttempts - 1, pauses.Count);

            HistoryChat other = Open();
            using (Hold(PathOf(_a)))
            {
                pauses.Clear();
                other.Store.Pause = pauses.Add;
                other.History.ActivateDocument(_a);
                Pump(other);
                Assert.Equal(4, pauses.Count);
                pauses.Clear();
                other.History.CloseDocument(_a.RuntimeKey); // lưu rồi đổi sang "chưa mở file": một thao tác, một đợt thử
                Pump(other);
                Assert.Equal(4, pauses.Count);
            }

            Assert.Equal(200, pauses.Sum(p => p.TotalMilliseconds));
            Assert.Equal(5, HistoryLimits.ReadAttempts);
            Assert.Equal(30, HistoryLimits.DamagedKeepDays);
            Assert.Equal(1, HistoryLimits.DamagedCopiesPerProject);
        }

        [Fact]
        public async Task ADamagedFile_IsKeptAsOneCopy_ForThirtyDays_AndSurvivesClosingWithoutChatting()
        {
            await SeedAsync(_a);
            var store = new ChatHistoryStore(_temp.Path, () => _now);
            foreach (string damaged in new[] { "{cut 1", "{cut 2" })
            {
                File.WriteAllText(store.PathOf(_a.HistoryCode!), damaged);
                HistoryChat revit = Open();
                revit.History.ActivateDocument(_a);
                Pump(revit);
                Assert.Contains("S:" + ChatTexts.HistoryDamaged, revit.Shown);
                revit.History.Flush();
                revit.History.ActivateDocument(_b);
                Pump(revit);
                Assert.Equal(damaged, File.ReadAllText(store.DamagedPathOf(_a.HistoryCode!)));
            }

            string kept = Assert.Single(Directory.GetFiles(store.Directory));
            Assert.Equal(_a.HistoryCode + ".json.hong", Path.GetFileName(kept));
            Assert.Contains("30 ngày", ChatTexts.HistoryDamaged);
            _now = _now.AddDays(HistoryLimits.DamagedKeepDays - 1);
            store.Prune();
            Assert.True(File.Exists(kept));
            _now = _now.AddDays(2);
            store.Prune();
            Assert.False(File.Exists(kept));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task BothDeleteButtons_AlsoRemoveTheKeptCopyAndTemporaryFiles(bool all)
        {
            await SeedAsync(_a);
            string path = PathOf(_a);
            File.WriteAllText(path + ".hong", "hong");
            File.WriteAllText(path + ".0a1b2c3d.tmp", "tam");
            HistoryChat revit = Open();
            using (Hold(path))
            {
                revit.History.ActivateDocument(_a); // kể cả khi chưa đọc được: khách bấm xoá là xoá
                Pump(revit);
            }

            using (Hold(path))
            {
                (all ? revit.History.ClearAllCommand : revit.History.ClearProjectCommand).Execute(null);
            }

            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!));
            }
        }

        [Fact]
        public async Task DeleteThatCannotFinish_SaysSo()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return; // chỉ Windows chặn xoá file đang giữ
            }

            await SeedAsync(_a);
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            Pump(revit);
            using (Hold(PathOf(_a)))
            {
                revit.History.ClearProjectCommand.Execute(null);
                Assert.Contains("S:" + ChatTexts.HistoryClearFailed, revit.Shown);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task TurningSavingOffAndOnAgain_KeepsTheOldHistory(bool chattedWhileOff)
        {
            await SeedAsync(_a);
            var settings = new MemoryChatHistorySettings();
            settings.SetEnabled(false);
            HistoryChat revit = Open(settings);
            revit.History.ActivateDocument(_a);
            Pump(revit);
            if (chattedWhileOff)
            {
                await SayAsync(revit, "moi");
            }

            revit.History.ToggleEnabledCommand.Execute(null);
            Pump(revit);

            // Báo đúng một lần và chỉ khi có gộp (chưa chat thì lịch sử hiện lại như thường, không gộp).
            Assert.Equal(chattedWhileOff ? 1 : 0, revit.Shown.Count(t => t == "S:" + ChatTexts.HistoryRecovered));
            Assert.Contains(chattedWhileOff ? "U:moi" : "U:cu 2", revit.Shown);
            revit.History.Flush();
            Assert.Equal(chattedWhileOff ? new[] { "moi", "cu 2", "cu 1" } : new[] { "cu 2", "cu 1" }, OnDisk(_a));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task SaveAsOverAFileWithHistory_MergesItIntoTheList(bool chatted)
        {
            await SeedAsync(_b);
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            Pump(revit);
            if (chatted)
            {
                await SayAsync(revit, "cua A");
            }

            revit.History.DocumentIdentityChanged(Docs.File("doc:1", @"C:\Du an\Nha B.rvt", _a.CreationGuid));
            Pump(revit);
            revit.History.Flush();
            Pump(revit);

            Assert.Single(revit.Shown, t => t == "S:" + ChatTexts.HistoryRecovered);
            Assert.Equal(chatted ? new[] { "cua A", "cu 2", "cu 1" } : new[] { "cu 2", "cu 1" }, OnDisk(_b));
            Assert.DoesNotContain("U:cu 2", revit.Shown);
        }

        [Fact]
        public async Task SavingAsAndBack_DoesNotListTheSameConversationTwice()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            Pump(revit);
            await SayAsync(revit, "mot");
            revit.History.DocumentIdentityChanged(Docs.File("doc:1", @"C:\Du an\Nha C.rvt", _a.CreationGuid));
            Pump(revit);
            await SayAsync(revit, "hai");
            revit.History.DocumentIdentityChanged(_a);
            Pump(revit);
            revit.History.Flush();

            Assert.Equal(new[] { "mot", "hai" }, OnDisk(_a));
            Assert.DoesNotContain("S:" + ChatTexts.HistoryRecovered, revit.Shown); // không gộp gì thì không báo
        }

        [Fact]
        public async Task WhileBusy_TheListSaysSo_TheMenuDoesNotClaimToSave_AndBothClearOnceRead()
        {
            await SeedAsync(_a);
            HistoryChat revit = Open();
            var changed = new List<string?>();
            revit.History.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
            using (Hold(PathOf(_a)))
            {
                revit.History.ActivateDocument(_a);
                Pump(revit);
                revit.History.Conversations.IsOpen = true;
                Assert.Equal("Mình chưa mở được lịch sử của file này nên chưa lưu được. Mình sẽ thử lại.", revit.History.Conversations.StateText);
                Assert.Equal(string.Empty, revit.History.StateText);
            }

            changed.Clear();
            await SayAsync(revit, "moi"); // đọc lại được ở dịp này

            Assert.Equal(string.Empty, revit.History.Conversations.StateText);
            Assert.Equal(ChatTexts.HistoryStateOn("Nha A.rvt"), revit.History.StateText);
            Assert.Contains(nameof(ChatHistoryController.StateText), changed);
            Assert.Single(revit.Shown, t => t == "S:" + ChatTexts.HistoryRecovered);
            await SayAsync(revit, "nua");
            Assert.Single(revit.Shown, t => t == "S:" + ChatTexts.HistoryRecovered);

            revit.History.ToggleEnabledCommand.Execute(null);
            Assert.Equal(ChatTexts.ConversationsNotSaved, revit.History.Conversations.StateText); // đang tắt: câu cũ
        }

        [Fact]
        public void TheTwoNewSentences_AreTheApprovedOnes()
        {
            Assert.Equal("Mình chưa ghi nhớ được lựa chọn này. Bạn thử lại sau nhé.", ChatTexts.HistorySettingSaveFailed);
            Assert.Equal("Mình mở được lịch sử cũ rồi. Bạn xem trong danh sách các cuộc trò chuyện nhé.", ChatTexts.HistoryRecovered);
        }

        [Fact]
        public async Task MergingPastTheConversationLimit_DropsTheOldest()
        {
            HistoryChat first = Open();
            first.History.ActivateDocument(_a);
            Pump(first);
            for (int i = 1; i <= HistoryLimits.MaxConversationsPerFile; i++)
            {
                await SayAsync(first, "cu " + i);
                NewConversation(first);
            }

            HistoryChat revit = Open();
            using (Hold(PathOf(_a)))
            {
                revit.History.ActivateDocument(_a);
                Pump(revit);
                await SayAsync(revit, "moi 1");
                NewConversation(revit);
                await SayAsync(revit, "moi 2");
            }

            revit.History.Flush();

            List<string> saved = OnDisk(_a);
            Assert.Equal(HistoryLimits.MaxConversationsPerFile, saved.Count);
            Assert.Equal(new[] { "moi 2", "moi 1" }, saved.Take(2));
            Assert.DoesNotContain("cu 2", saved); // cuộc cũ nhất còn lại trên đĩa
        }

        [Fact]
        public async Task ASaveThatFails_KeepsTheChatInMemory_EvenWhenTheProjectFileCloses()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            Pump(revit);
            await SayAsync(revit, "mot");
            string folder = revit.Store.Directory;
            Directory.Move(folder, folder + ".cat");
            File.WriteAllText(folder, "không phải thư mục");

            await SayAsync(revit, "hai");
            Assert.Contains("S:" + ChatTexts.HistorySaveFailed, revit.Shown);
            revit.History.CloseDocument(_a.RuntimeKey);
            Pump(revit);

            File.Delete(folder);
            Directory.Move(folder + ".cat", folder);
            revit.History.ActivateDocument(_b);
            Pump(revit);

            Assert.Equal(new[] { "mot", "hai" }, OnDisk(_a));
        }

        [Fact]
        public async Task TwoRevitSessions_AMissedReadNeverDeletesTheOthersHistory()
        {
            HistoryChat one = Open();
            one.History.ActivateDocument(_a);
            Pump(one);
            await SayAsync(one, "phien mot");
            byte[] before = File.ReadAllBytes(PathOf(_a));
            HistoryChat two = Open();
            using (Hold(PathOf(_a)))
            {
                two.History.ActivateDocument(_a);
                Pump(two);
                two.History.Flush();
                two.History.CloseDocument(_a.RuntimeKey);
                Pump(two);
            }

            Assert.Equal(before, File.ReadAllBytes(PathOf(_a)));
        }

        [Fact]
        public async Task OneProjectsOldChat_NeverLandsInAnotherProject()
        {
            await SeedAsync(_a);
            HistoryChat revit = Open();
            using (Hold(PathOf(_a)))
            {
                revit.History.ActivateDocument(_a);
                Pump(revit);
                revit.History.ActivateDocument(_b);
                Pump(revit);
                await SayAsync(revit, "cua B");
            }

            revit.History.ActivateDocument(_a);
            Pump(revit);
            revit.History.Flush();

            Assert.Equal(new[] { "cua B" }, OnDisk(_b));
            Assert.Equal(new[] { "cu 2", "cu 1" }, OnDisk(_a));
        }

        [Fact]
        public void Pruning_DoesNotDropAFileThatCouldNotBeReadBecauseOfTheProjectCount()
        {
            var store = new ChatHistoryStore(_temp.Path, () => _now) { Pause = _ => { } };
            Directory.CreateDirectory(store.Directory);
            File.WriteAllText(store.PathOf(_a.HistoryCode!), "{}");
            File.SetLastWriteTimeUtc(store.PathOf(_a.HistoryCode!), _now.UtcDateTime.AddDays(-2));
            for (int i = 0; i < HistoryLimits.HistoryMaxProjects; i++)
            {
                File.WriteAllText(store.PathOf(i.ToString("x32")), "{}");
            }

            using (Hold(store.PathOf(_a.HistoryCode!)))
            {
                Assert.Equal(HistoryLoadStatus.Busy, store.Load(_a.HistoryCode!, null).Status);
                store.Prune();
            }

            Assert.True(File.Exists(store.PathOf(_a.HistoryCode!)));
        }

        [Fact]
        public void ADamagedFile_IsNotRenamedOntoALink()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return; // Tạo symlink tới file trên Windows cần quyền riêng.
            }

#if NET6_0_OR_GREATER
            var store = new ChatHistoryStore(_temp.Path, () => _now) { Pause = _ => { } };
            Directory.CreateDirectory(store.Directory);
            string target = Path.Combine(_temp.Path, "tai-lieu.txt");
            File.WriteAllText(target, "giữ nguyên");
            File.CreateSymbolicLink(store.DamagedPathOf(_a.HistoryCode!), target);
            File.WriteAllText(store.PathOf(_a.HistoryCode!), "{cut");

            Assert.Equal(HistoryLoadStatus.Busy, store.Load(_a.HistoryCode!, null).Status); // không đổi tên được thì coi như bận
            Assert.Equal("{cut", File.ReadAllText(store.PathOf(_a.HistoryCode!)));
            Assert.Equal("giữ nguyên", File.ReadAllText(target));
#endif
        }

        [Fact]
        public void OnlyOnePlaceWritesHistory_AndOnlyTheDeleteButtonsDeleteIt()
        {
            string folder = Path.Combine(RepoLayout.Root, "src", "AIchatREVIT.Chat.Core", "History");
            string code = string.Concat(Directory.GetFiles(folder, "ChatHistoryController*.cs").Select(File.ReadAllText));
            Assert.Single(Regex.Matches(code, @"_store!?\.Save\(").Cast<Match>());
            Assert.Single(Regex.Matches(code, @"_store!?\.DeleteProject\(").Cast<Match>());
            Assert.Single(Regex.Matches(code, @"_store!?\.DeleteAll\(").Cast<Match>());
            Assert.Empty(Regex.Matches(code, @"_store!?\.Delete\(").Cast<Match>());
        }
    }
}
