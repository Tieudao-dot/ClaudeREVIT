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
using AIchatREVIT.Tests.Device;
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

            // Mọi hệ (trên Windows lần bấm lúc file bị giữ chưa xoá được): đã thả file, bấm lại thì thư mục trống.
            (all ? revit.History.ClearAllCommand : revit.History.ClearProjectCommand).Execute(null);
            Pump(revit);
            Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!));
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
            byte[] before = File.ReadAllBytes(PathOf(_a));
            using (Hold(PathOf(_a)))
            {
                revit.History.ClearProjectCommand.Execute(null);
                Pump(revit);
                Assert.Contains("S:" + ChatTexts.HistoryDeleteBusy, revit.Shown);
                Assert.Contains("U:cu 2", revit.Shown); // chưa xoá được thì màn hình giữ nguyên
            }

            Assert.Equal(before, File.ReadAllBytes(PathOf(_a)));
        }

        /// <summary>Như trên, chạy được trên mọi hệ: xoá bị từ chối giả lập qua <see cref="ChatHistoryStore.DeleteFile"/>.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task DeleteThatIsRefused_KeepsScreenMemoryAndFile_AndSaysSo(bool unauthorized)
        {
            await SeedAsync(_a);
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            Pump(revit);
            byte[] before = File.ReadAllBytes(PathOf(_a));
            List<string> shown = revit.Shown;
            Action<string> delete = revit.Store.DeleteFile;
            revit.Store.DeleteFile = _ => throw (unauthorized ? (Exception)new UnauthorizedAccessException("bi tu choi") : new IOException("dang bi giu"));

            revit.History.ClearProjectCommand.Execute(null);
            Pump(revit);

            Assert.Equal(shown.Concat(new[] { "S:" + ChatTexts.HistoryDeleteBusy }), revit.Shown);
            Assert.Equal(before, File.ReadAllBytes(PathOf(_a)));
            revit.History.Flush();
            Assert.Equal(new[] { "cu 2", "cu 1" }, OnDisk(_a)); // bộ nhớ còn đủ cả hai cuộc

            revit.Store.DeleteFile = delete;
            revit.History.ClearProjectCommand.Execute(null);
            Pump(revit);

            Assert.False(File.Exists(PathOf(_a)));
            Assert.DoesNotContain("U:cu 2", revit.Shown);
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
        public async Task MergingPastTheConversationLimit_DropsNothing()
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
            Assert.Equal(HistoryLimits.MaxConversationsPerFile + 2, saved.Count); // chốt 22/12/2026: gộp không cắt theo số cuộc
            Assert.Equal(new[] { "moi 2", "moi 1" }, saved.Take(2));
            Assert.Contains("cu 2", saved); // cuộc cũ nhất còn lại trên đĩa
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

        // ---------------------------------------------------------------- lỗi lượt test độc lập tìm ra (chỉ dùng API sẵn có)

        private void SaveAs(HistoryChat revit, string runtimeKey, string path, string? creation)
        {
            revit.History.DocumentIdentityChanged(Docs.File(runtimeKey, path, creation));
            Pump(revit);
        }

        private void Activate(HistoryChat revit, ProjectIdentity identity)
        {
            revit.History.ActivateDocument(identity);
            Pump(revit);
        }

        private void Close(HistoryChat revit, string runtimeKey)
        {
            revit.History.CloseDocument(runtimeKey);
            Pump(revit);
        }

        private async Task SeedFullAsync(ProjectIdentity identity)
        {
            HistoryChat first = Open();
            Activate(first, identity);
            for (int i = 1; i <= HistoryLimits.MaxConversationsPerFile; i++)
            {
                if (i > 1)
                {
                    NewConversation(first);
                }

                await SayAsync(first, "cu " + i);
            }

            first.History.Flush();
        }

        /// <summary>1a: đóng Revit lưu cả dự án còn mở nhưng không đang xem.</summary>
        [Fact]
        public async Task ClosingRevit_SavesProjectsThatAreOpenButNotShown()
        {
            await SeedAsync(_a);
            HistoryChat revit = Open();
            using (Hold(PathOf(_a)))
            {
                Activate(revit, _a);
                await SayAsync(revit, "moi");
                Activate(revit, _b);
            }

            revit.History.Flush();

            Assert.Equal(new[] { "moi", "cu 2", "cu 1" }, OnDisk(_a));
        }

        /// <summary>
        /// 1b: cuộc kẹt của A (ghi hụt) không đè lịch sử của B vừa Save As lên đường dẫn của A.
        /// </summary>
        [Fact]
        public async Task AChatThatCouldNotBeWritten_NeverReplacesTheProjectSavedOverItsPath()
        {
            await SeedAsync(_a);
            HistoryChat revit = Open();
            Activate(revit, _b);
            Activate(revit, _a);
            string folder = revit.Store.Directory;
            Directory.Move(folder, folder + ".cat");
            File.WriteAllText(folder, "x");
            await SayAsync(revit, "moi A");
            Close(revit, _a.RuntimeKey);
            Activate(revit, _b);
            File.Delete(folder);
            Directory.Move(folder + ".cat", folder);
            SaveAs(revit, "doc:2", @"C:\Du an\Nha A.rvt", _b.CreationGuid);
            await SayAsync(revit, "cua B");
            Close(revit, "doc:2");
            revit.History.Flush();

            AssertBothKept();
        }

        /// <summary>1b, ca đọc hụt: A chưa đọc được suốt; B Save As lên đúng đường dẫn đó rồi file mới hết bận.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task AChatOfAFileNeverRead_NeverReplacesTheProjectSavedOverItsPath(bool closedWhileStillBusy)
        {
            await SeedAsync(_a);
            HistoryChat revit = Open();
            using (FileStream held = Hold(PathOf(_a)))
            {
                Activate(revit, _a);
                await SayAsync(revit, "moi A");
                Close(revit, _a.RuntimeKey);
                Activate(revit, _b);
                SaveAs(revit, "doc:2", @"C:\Du an\Nha A.rvt", _b.CreationGuid);
                await SayAsync(revit, "cua B");
                if (closedWhileStillBusy)
                {
                    Close(revit, "doc:2");
                }
            }

            if (!closedWhileStillBusy)
            {
                await SayAsync(revit, "cua B 2");
                Close(revit, "doc:2");
            }

            revit.History.Flush();

            AssertBothKept();
        }

        private void AssertBothKept()
        {
            foreach (string said in new[] { "cua B", "moi A", "cu 2", "cu 1" })
            {
                Assert.Contains(said, OnDisk(_a));
            }

            HistoryChat next = Open();
            Activate(next, Docs.File("doc:5", @"C:\Du an\Nha A.rvt", _b.CreationGuid));
            Assert.Contains(next.Shown, t => t.StartsWith("U:cua B", StringComparison.Ordinal)); // cuộc đang mở của file vẫn là của B
        }

        /// <summary>1c: Save As đi rồi về đường dẫn cũ, nơi nay có lịch sử dự án khác.</summary>
        [Fact]
        public async Task SavingBackOverAnotherProjectsHistory_Merges()
        {
            HistoryChat revit = Open();
            Activate(revit, _a);
            await SayAsync(revit, "x1");
            SaveAs(revit, "doc:1", @"C:\Du an\Nha C.rvt", _a.CreationGuid);
            Activate(revit, Docs.File("doc:7", @"C:\Du an\Nha A.rvt", _b.CreationGuid));
            await SayAsync(revit, "cua Y");
            Close(revit, "doc:7");
            Activate(revit, Docs.File("doc:1", @"C:\Du an\Nha C.rvt", _a.CreationGuid));
            SaveAs(revit, "doc:1", @"C:\Du an\Nha A.rvt", _a.CreationGuid);
            revit.History.Flush();

            Assert.Contains("cua Y", OnDisk(_a));
            Assert.Contains("x1", OnDisk(_a));
        }

        /// <summary>1d: Save As đè lên dự án đủ 20 cuộc: không bỏ cuộc nào, kể cả sau khi mở lại nhiều lần và chat tiếp.</summary>
        [Fact]
        public async Task SavingOverAFullHistory_DropsNothing_EvenAfterTheCustomerAddsSomething()
        {
            await SeedFullAsync(_b);
            HistoryChat revit = Open();
            Activate(revit, _a);
            SaveAs(revit, "doc:1", @"C:\Du an\Nha B.rvt", _a.CreationGuid);
            revit.History.Flush();
            Assert.Equal(HistoryLimits.MaxConversationsPerFile, OnDisk(_b).Count);

            ProjectIdentity moved = Docs.File("doc:9", @"C:\Du an\Nha B.rvt", _a.CreationGuid);
            for (int i = 0; i < 2; i++)
            {
                HistoryChat again = Open();
                Activate(again, moved);
                again.History.Flush();
                Assert.Equal(HistoryLimits.MaxConversationsPerFile, OnDisk(moved).Count);
            }

            HistoryChat last = Open();
            Activate(last, moved);
            await SayAsync(last, "moi");
            last.History.Flush();
            List<string> saved = OnDisk(moved);
            Assert.Equal(HistoryLimits.MaxConversationsPerFile + 1, saved.Count); // chat tiếp không phải tạo cuộc mới: không cắt
            Assert.Contains("moi", saved);
            Assert.Contains("cu 1", saved);
        }

        /// <summary>2: một cuộc đã cất hỏng: chép giữ cả file trước khi bỏ phần hỏng, báo câu file hỏng.</summary>
        [Fact]
        public async Task APartlyDamagedFile_IsCopiedAside_BeforeTheBadPartIsDropped()
        {
            await SeedAsync(_a);
            string path = PathOf(_a);
            string json = File.ReadAllText(path);
            int at = json.IndexOf("\"archived\"", StringComparison.Ordinal);
            string broken = json.Substring(0, at) + json.Substring(at).Replace("\"role\":\"assistant\"", "\"role\":\"tool\"");
            File.WriteAllText(path, broken);
            HistoryChat revit = Open();
            Activate(revit, _a);
            revit.History.Flush();

            Assert.Equal(broken, File.ReadAllText(path + ".hong"));
            Assert.Contains("S:" + ChatTexts.HistoryDamaged, revit.Shown);
            Assert.Contains("U:cu 2", revit.Shown);
        }

        [Fact]
        public async Task AnEmptyFile_DoesNotReplaceTheCopyAlreadyKept()
        {
            await SeedAsync(_a);
            File.WriteAllText(PathOf(_a), "{cut co noi dung");
            HistoryChat first = Open();
            Activate(first, _a);
            File.WriteAllText(PathOf(_a), string.Empty);
            HistoryChat second = Open();
            Activate(second, _a);

            Assert.Equal("{cut co noi dung", File.ReadAllText(PathOf(_a) + ".hong"));
            Assert.Contains("S:" + ChatTexts.HistoryDamagedOlderCopy, second.Shown);
        }

        /// <summary>4: cuộc trên 200 tin, Save As đi rồi về: không nhân đôi, không báo gộp.</summary>
        [Fact]
        public async Task ALongChat_SavedAsAndBack_IsNotDuplicated()
        {
            HistoryChat revit = Open();
            Activate(revit, _a);
            for (int i = 0; i <= HistoryLimits.HistoryMaxMessages / 2; i++)
            {
                await SayAsync(revit, "m" + i);
            }

            revit.History.Flush();
            SaveAs(revit, "doc:1", @"C:\Du an\Nha C.rvt", _a.CreationGuid);
            SaveAs(revit, "doc:1", @"C:\Du an\Nha A.rvt", _a.CreationGuid);
            revit.History.Flush();

            Assert.Equal(0, revit.History.ArchivedCount);
            Assert.DoesNotContain("S:" + ChatTexts.HistoryRecovered, revit.Shown);
        }

        [Fact]
        public async Task TwoRevitSessions_WritingTheSameFile_KeepBothChats_WithoutSayingAnything()
        {
            HistoryChat one = Open();
            Activate(one, _a);
            await SayAsync(one, "mot 1");
            HistoryChat two = Open();
            Activate(two, _a);
            await SayAsync(one, "mot 2");
            await SayAsync(two, "hai 1");
            await SayAsync(one, "mot 3");
            one.History.Flush();
            two.History.Flush();

            foreach (string said in new[] { "mot 1", "mot 2", "mot 3", "hai 1" })
            {
                Assert.Contains(said, OnDisk(_a));
            }

            Assert.DoesNotContain("S:" + ChatTexts.HistoryRecovered, one.Shown.Concat(two.Shown));
        }

        // ---------------------------------------------------------------- định dạng mới hơn, ghi hụt giữa chừng, câu khách thấy

        private string MakeNewer(ProjectIdentity identity)
        {
            string path = PathOf(identity);
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"format\":1", "\"format\":2"));
            return File.ReadAllText(path);
        }

        /// <summary>3: file của bản add-in mới hơn: không ghi, không xoá, không đổi tên; nút xoá của khách vẫn xoá.</summary>
        [Fact]
        public async Task AFileFromANewerAddin_IsLeftAlone_UntilTheCustomerDeletesIt()
        {
            await SeedAsync(_a);
            string newer = MakeNewer(_a);
            HistoryChat revit = Open();
            Activate(revit, _a);
            Assert.Contains("S:Lịch sử của file này do bản AIchatREVIT mới hơn lưu nên mình chưa mở được. Lịch sử cũ vẫn còn, tin mới chưa được lưu.", revit.Shown);
            await SayAsync(revit, "moi");
            NewConversation(revit);
            revit.History.Conversations.IsOpen = true;
            Assert.Equal(ChatTexts.HistoryNewer, revit.History.Conversations.StateText);
            Assert.Equal(string.Empty, revit.History.StateText);
            revit.History.ToggleEnabledCommand.Execute(null);
            revit.History.ToggleEnabledCommand.Execute(null);
            Activate(revit, _b);
            Activate(revit, _a);
            Close(revit, _a.RuntimeKey);
            revit.History.Flush();

            Assert.Equal(newer, File.ReadAllText(PathOf(_a)));
            Assert.Single(Directory.GetFiles(revit.Store.Directory));

            Activate(revit, _a);
            revit.History.ClearProjectCommand.Execute(null);
            Pump(revit);
            Assert.False(File.Exists(PathOf(_a)));
        }

        /// <summary>3: trần 100 dự án không bỏ file không hiểu được, kể cả khi phiên này chưa mở nó; hạn 30 ngày vẫn áp.</summary>
        [Theory]
        [InlineData("{\"format\":2}")]
        [InlineData("{cut")]
        public void TheProjectCount_NeverDropsAFileItCannotUnderstand(string content)
        {
            var store = new ChatHistoryStore(_temp.Path, () => _now);
            Directory.CreateDirectory(store.Directory);
            string path = store.PathOf(_a.HistoryCode!);
            File.WriteAllText(path, content);
            File.SetLastWriteTimeUtc(path, _now.UtcDateTime.AddDays(-2));
            var record = new ChatHistoryRecord { LastOpened = _now };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "x"));
            for (int i = 0; i <= HistoryLimits.HistoryMaxProjects; i++)
            {
                store.Save(i.ToString("x32"), record);
            }

            store.Prune();
            Assert.True(File.Exists(path));

            _now = _now.AddDays(HistoryLimits.HistoryKeepDays + 1);
            store.Prune();
            Assert.False(File.Exists(path));
        }

        /// <summary>5: thay file hụt giữa chừng làm mất file đích: bản tạm được đưa vào chỗ.</summary>
        [Fact]
        public async Task AReplaceThatLosesTheTarget_StillLeavesTheNewContentInPlace()
        {
            HistoryChat revit = Open();
            Activate(revit, _a);
            await SayAsync(revit, "mot");
            revit.Store.Replace = (temporary, path) =>
            {
                File.Delete(path);
                throw new IOException("1177");
            };

            await SayAsync(revit, "hai");

            Assert.Equal(new[] { "mot", "hai" }, OnDisk(_a));
            Assert.Single(Directory.GetFiles(revit.Store.Directory));
        }

        /// <summary>5: bản tạm là bản duy nhất thì không bị dọn sau một ngày, và lần đọc sau lấy lại.</summary>
        [Fact]
        public async Task TheOnlyFullCopy_InATemporaryFile_IsKeptAndReadBack()
        {
            await SeedAsync(_a);
            string path = PathOf(_a);
            string temporary = path + ".0a1b2c3d.tmp";
            File.Move(path, temporary);
            File.SetLastWriteTimeUtc(temporary, _now.UtcDateTime.AddDays(-2));
            new ChatHistoryStore(_temp.Path, () => _now).Prune();
            Assert.True(File.Exists(temporary));

            HistoryChat revit = Open();
            Activate(revit, _a);

            Assert.Contains("U:cu 2", revit.Shown);
            Assert.True(File.Exists(path));
            Assert.False(File.Exists(temporary));
        }

        [Fact]
        public async Task ALinkedFolder_DoesNotPromiseToTryAgainInTheList()
        {
            string target = Path.Combine(_temp.Path, "noi-khac");
            Directory.CreateDirectory(target);
            AdminSkillLinks.MakeDirectoryLink(Path.Combine(_temp.Path, "history"), target);
            HistoryChat revit = Open();
            Activate(revit, _a);
            await SayAsync(revit, "moi");
            revit.History.Conversations.IsOpen = true;

            Assert.Equal(ChatTexts.HistoryLinked, revit.History.Conversations.StateText);
        }

        [Fact]
        public async Task AfterAWriteThatFailed_TheMenuDoesNotClaimToSave_UntilASaveSucceeds()
        {
            HistoryChat revit = Open();
            Activate(revit, _a);
            await SayAsync(revit, "mot");
            string folder = revit.Store.Directory;
            Directory.Move(folder, folder + ".cat");
            File.WriteAllText(folder, "x");
            await SayAsync(revit, "hai");
            Assert.Equal(string.Empty, revit.History.StateText);

            File.Delete(folder);
            Directory.Move(folder + ".cat", folder);
            await SayAsync(revit, "ba");
            Assert.Equal(ChatTexts.HistoryStateOn("Nha A.rvt"), revit.History.StateText);
        }

        /// <summary>4: mỗi dịp chỉ thử lại một file bận (một đợt 0,2 giây), lúc đóng thử hết.</summary>
        [Fact]
        public async Task StuckChats_CostOneRetryPerOccasion_AndAllAreTriedAtClose()
        {
            HistoryChat revit = Open();
            var holds = new List<FileStream>();
            var files = Enumerable.Range(1, 3).Select(i => Docs.File("doc:" + (10 + i), @"C:\Du an\N" + i + ".rvt")).ToList();
            foreach (ProjectIdentity file in files)
            {
                await SeedAsync(file);
                holds.Add(Hold(PathOf(file)));
                Activate(revit, file);
                await SayAsync(revit, "moi");
                Close(revit, file.RuntimeKey);
            }

            var pauses = new List<TimeSpan>();
            revit.Store.Pause = pauses.Add;
            Activate(revit, _b);
            Assert.Equal(HistoryLimits.ReadAttempts - 1, pauses.Count);
            pauses.Clear();
            revit.History.Flush();
            Assert.Equal(files.Count * (HistoryLimits.ReadAttempts - 1), pauses.Count);
            holds.ForEach(h => h.Dispose());
            revit.History.Flush();
            foreach (ProjectIdentity file in files)
            {
                Assert.Contains("moi", OnDisk(file));
            }
        }

        /// <summary>Đang ghi (giữ khoá theo file) thì cửa sổ Revit khác không đọc / ghi chen vào.</summary>
        [Fact]
        public void WhileOneWindowIsWriting_AnotherTreatsTheFileAsBusy()
        {
            var writer = new ChatHistoryStore(_temp.Path, () => _now);
            var record = new ChatHistoryRecord { LastOpened = _now };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "x"));
            writer.Save(_a.HistoryCode!, record);
            string stamp = writer.Load(_a.HistoryCode!, null).Stamp;
            HistoryLoadStatus? seen = null;
            writer.Replace = (temporary, path) =>
            {
                var other = new System.Threading.Thread(() => seen = new ChatHistoryStore(_temp.Path, () => _now) { Pause = _ => { } }.Load(_a.HistoryCode!, null).Status);
                other.Start();
                other.Join();
                File.Replace(temporary, path, null);
            };

            Assert.False(writer.Commit(_a.HistoryCode!, stamp, record, true).Changed);

            Assert.Equal(HistoryLoadStatus.Busy, seen);
        }

        /// <summary>Trần 100 dự án bỏ cả bản giữ của dự án bị bỏ; không đụng file tạm đang ghi.</summary>
        [Fact]
        public void TheProjectCount_AlsoDropsTheKeptCopyOfADroppedProject()
        {
            var store = new ChatHistoryStore(_temp.Path, () => _now);
            var record = new ChatHistoryRecord { LastOpened = _now };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "x"));
            store.Save(_a.HistoryCode!, record);
            File.SetLastWriteTimeUtc(store.PathOf(_a.HistoryCode!), _now.UtcDateTime.AddDays(-2));
            File.WriteAllText(store.DamagedPathOf(_a.HistoryCode!), "hong");
            for (int i = 0; i < HistoryLimits.HistoryMaxProjects; i++)
            {
                store.Save(i.ToString("x32"), record);
            }

            store.Prune();

            Assert.False(File.Exists(store.PathOf(_a.HistoryCode!)));
            Assert.False(File.Exists(store.DamagedPathOf(_a.HistoryCode!)));
        }

        /// <summary>Lưu cuộc trống xoá cả file tạm sót: nếu không lần đọc sau lấy lại nội dung cũ.</summary>
        [Fact]
        public async Task DeletingAnEmptyHistory_DoesNotLeaveATemporaryThatComesBack()
        {
            await SeedAsync(_a);
            var store = new ChatHistoryStore(_temp.Path, () => _now);
            string path = store.PathOf(_a.HistoryCode!);
            File.Copy(path, path + ".0a1b2c3d.tmp");
            store.Delete(_a.HistoryCode!);

            Assert.Equal(HistoryLoadStatus.NotFound, store.Load(_a.HistoryCode!, null).Status);
        }

        /// <summary>5, ở tầng kho: thay file hụt thì bản tạm được đưa vào ngay; không đưa được thì bản tạm còn nguyên.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void WhenReplaceLosesTheTarget_AFullCopyStaysOnDisk(bool moveAlsoFails)
        {
            var store = new ChatHistoryStore(_temp.Path, () => _now);
            var record = new ChatHistoryRecord { LastOpened = _now };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "cu"));
            store.Save(_a.HistoryCode!, record);
            string path = store.PathOf(_a.HistoryCode!);
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "moi"));
            store.Replace = (temporary, target) =>
            {
                File.Delete(target);
                if (moveAlsoFails)
                {
                    Directory.CreateDirectory(target); // chỗ đích bị chiếm: không đổi tên bản tạm vào được
                }

                throw new IOException("1177");
            };

            if (moveAlsoFails)
            {
                Assert.ThrowsAny<Exception>(() => store.Save(_a.HistoryCode!, record));
                string only = Assert.Single(Directory.GetFiles(store.Directory));
                Assert.EndsWith(".tmp", only, StringComparison.Ordinal);
                Assert.Contains("\"moi\"", File.ReadAllText(only));
                Directory.Delete(path);
            }
            else
            {
                store.Save(_a.HistoryCode!, record);
                Assert.Single(Directory.GetFiles(store.Directory));
            }

            Assert.Equal(2, store.Load(_a.HistoryCode!, null).Record!.Messages.Count);
        }

        /// <summary>1d: sau khi gộp quá 20 cuộc, bấm "Cuộc trò chuyện mới" mà chưa thêm gì thì không bỏ cuộc nào.</summary>
        [Fact]
        public async Task NewConversationWithoutAddingAnything_DropsNothing()
        {
            await SeedFullAsync(_b);
            HistoryChat revit = Open();
            Activate(revit, _a);
            SaveAs(revit, "doc:1", @"C:\Du an\Nha B.rvt", _a.CreationGuid);
            revit.History.Flush();
            HistoryChat again = Open();
            ProjectIdentity moved = Docs.File("doc:9", @"C:\Du an\Nha B.rvt", _a.CreationGuid);
            Activate(again, moved);
            again.History.Conversations.IsOpen = true;
            again.History.Conversations.Rows.First(r => !r.IsCurrent).OpenCommand.Execute(null);
            Pump(again);
            NewConversation(again);
            again.History.Flush();

            Assert.Equal(HistoryLimits.MaxConversationsPerFile, OnDisk(moved).Count);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task TheProjectCount_IsAppliedWhenTheChatPaneStarts_AndWhenANewFileIsWritten(bool afterAttach)
        {
            var store = new ChatHistoryStore(_temp.Path, () => _now);
            var record = new ChatHistoryRecord { LastOpened = _now };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "x"));
            int before = HistoryLimits.HistoryMaxProjects + (afterAttach ? 0 : 1);
            for (int i = 0; i < before; i++)
            {
                store.Save(i.ToString("x32"), record);
                File.SetLastWriteTimeUtc(store.PathOf(i.ToString("x32")), _now.UtcDateTime.AddDays(-1));
            }

            HistoryChat revit = Open();
            if (afterAttach)
            {
                Activate(revit, _a);
                await SayAsync(revit, "moi");
            }

            Assert.Equal(HistoryLimits.HistoryMaxProjects, Directory.GetFiles(store.Directory).Length);
        }

        /// <summary>
        /// Bảng "mọi chỗ ghi / xoá / đổi tên" của docs/ban-giao/ux3.md. Thêm hay đổi một dòng như vậy trong mã lịch sử thì test đỏ:
        /// xét nó theo B1, B2 rồi mới thêm vào đây và vào bảng.
        /// </summary>
        [Fact]
        public void EveryPlaceThatWritesDeletesOrRenames_IsOnTheReviewedList()
        {
            var operation = new Regex(
                @"\bFile\.(Delete|Move|Replace|Copy|Create|WriteAll[A-Za-z]*|AppendAll[A-Za-z]*|SetLastWriteTime[A-Za-z]*|OpenWrite)\b|\bDirectory!?\.(Delete|Move)\b"
                + @"|TryDelete\(|FileAccess\.(Write|ReadWrite)|FileMode\.(Create|CreateNew|Truncate|Append|OpenOrCreate)|StreamWriter|\bReplace\(temporary|_store!?\.(Commit|Save|Delete[A-Za-z]*|Prune|Remove[A-Za-z]*)\(");
            string folder = Path.Combine(RepoLayout.Root, "src", "AIchatREVIT.Chat.Core", "History");
            var found = Directory.GetFiles(folder, "*.cs")
                .SelectMany(file => File.ReadAllLines(file).Select(line => line.Trim())
                    .Where(line => !line.StartsWith("//", StringComparison.Ordinal) && operation.IsMatch(line))
                    .Select(line => Path.GetFileName(file) + " | " + Regex.Replace(line, @"\s*//.*$", string.Empty)))
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToArray();

            Assert.Equal(Reviewed.OrderBy(x => x, StringComparer.Ordinal).ToArray(), found);
        }

        private static readonly string[] Reviewed =
        {
            @"ChatHistoryController.Conversations.cs | File.WriteAllText(path, RenderExport(title, when, messages, markdown), new UTF8Encoding(true));",
            @"ChatHistoryController.Deletion.cs | removal = _store!.RemoveConversation(code!, record => Strip(record, target, listed, asked.Messages));",
            @"ChatHistoryController.Deletion.cs | _store.DeleteProject(code);",
            @"ChatHistoryController.Deletion.cs | _store.DeleteAll();",
            @"ChatHistoryController.Deletion.cs | return _store.DeletedElsewhere(conversation.StampCode, conversation.Stamp, conversation.FileId, conversation.SeenAt.Value, record => StillHolds(record, conversation));",
            @"ChatHistoryController.cs | HistoryCommit commit = _store.Commit(",
            @"ChatHistoryController.cs | _store.Prune();",
            @"ChatHistoryController.cs | _store.Prune(leftoversOnly: !IsEnabled);",
            @"ChatHistorySettings.cs | File.WriteAllText(temporary, JsonValue.NewObject().Add(""enabled"", enabled).ToJson(), new UTF8Encoding(false));",
            @"ChatHistorySettings.cs | File.Replace(temporary, Path, null);",
            @"ChatHistorySettings.cs | File.Move(temporary, Path);",
            @"ChatHistorySettings.cs | File.Delete(temporary);",
            @"ChatHistoryStore.cs | internal Action<string, string> Replace { get; set; } = (temporary, path) => File.Replace(temporary, path, null);",
            @"ChatHistoryStore.cs | internal Action<string> DeleteFile { get; set; } = File.Delete;",
            @"ChatHistoryStore.cs | internal Action<string, string> CopyReplaced { get; set; } = (from, to) => File.Copy(from, to, overwrite: true);",
            @"ChatHistoryStore.cs | File.SetLastWriteTimeUtc(kept, Now.UtcDateTime);",
            @"ChatHistoryStore.cs | File.Move(temporary, path);",
            @"ChatHistoryStore.cs | File.Replace(path, kept, null);",
            @"ChatHistoryStore.cs | File.Move(path, kept);",
            @"ChatHistoryStore.cs | File.SetLastWriteTimeUtc(kept, Now.UtcDateTime);",
            @"ChatHistoryStore.cs | File.Copy(path, kept, overwrite: true);",
            @"ChatHistoryStore.cs | File.SetLastWriteTimeUtc(kept, Now.UtcDateTime);",
            @"ChatHistoryStore.cs | TryDelete(temporary, ref ignored);",
            @"ChatHistoryStore.cs | File.Delete(path);",
            @"ChatHistoryStore.cs | failed |= state == LinkState.Unknown || (state == LinkState.None && !TryDelete(file, ref deleted));",
            @"ChatHistoryStore.cs | failed = !TryDelete(path, ref deleted);",
            @"ChatHistoryStore.cs | failed |= state == LinkState.Unknown || (state == LinkState.None && !TryDelete(file, ref ignored));",
            @"ChatHistoryStore.cs | File.SetLastWriteTimeUtc(path, written);",
            @"ChatHistoryStore.cs | TryDelete(file, ref deleted);",
            @"ChatHistoryStore.cs | if (!held.Taken || !IsUnderstood(old.Key) || !TryDelete(old.Key, ref deleted))",
            @"ChatHistoryStore.cs | TryDelete(copy, ref deleted);",
            @"ChatHistoryStore.cs | File.WriteAllBytes(temporary, bytes);",
            @"ChatHistoryStore.cs | Replace(temporary, path);",
            @"ChatHistoryStore.cs | File.Move(temporary, path);",
            @"ChatHistoryStore.cs | File.Move(temporary, path);",
            @"ChatHistoryStore.cs | TryDelete(temporary, ref ignored);",
            @"ChatHistoryStore.cs | private bool TryDelete(string file, ref int deleted)",
        };
    }
}
