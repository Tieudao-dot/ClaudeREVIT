using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Device;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>
    /// Bước test độc lập của bản sửa mất lịch sử: các chỗ chặn mà cấy lỗi cho thấy <see cref="HistoryLossTests"/> chưa canh.
    /// </summary>
    public sealed class HistoryLossGuardTests : IDisposable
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


        /// <summary>Thay thư mục lịch sử bằng một file: mọi lần ghi đều hụt, kể cả trên Linux.</summary>
        private static void BreakFolder(string folder)
        {
            Directory.Move(folder, folder + ".cat");
            File.WriteAllText(folder, "không phải thư mục");
        }

        private static void RestoreFolder(string folder)
        {
            File.Delete(folder);
            Directory.Move(folder + ".cat", folder);
        }

        [Fact]
        public async Task ADamagedFileThatCannotBeRenamed_IsNeverOverwritten()
        {
            await SeedAsync(_a);
            string path = PathOf(_a);
            Directory.CreateDirectory(path + ".hong"); // chỗ giữ bản hỏng bị một thư mục chiếm
            File.WriteAllText(path, "{cut");
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            Pump(revit);
            await SayAsync(revit, "moi");
            revit.History.Flush();

            Assert.Equal("{cut", File.ReadAllText(path));
        }

        [Fact]
        public async Task TheKeptCopy_CountsItsDaysFromWhenItWasKept()
        {
            await SeedAsync(_a);
            var store = new ChatHistoryStore(_temp.Path, () => _now);
            File.WriteAllText(PathOf(_a), "{cut");
            File.SetLastWriteTimeUtc(PathOf(_a), _now.UtcDateTime.AddDays(-HistoryLimits.DamagedKeepDays - 5));

            Assert.Equal(HistoryLoadStatus.Unreadable, store.Load(_a.HistoryCode!, null).Status);
            store.Prune();

            Assert.True(File.Exists(store.DamagedPathOf(_a.HistoryCode!)));
        }

        [Fact]
        public void Delete_DoesNotGoThroughALinkedFolder()
        {
            string target = Path.Combine(_temp.Path, "noi-khac");
            Directory.CreateDirectory(target);
            string file = Path.Combine(target, _a.HistoryCode + ".json");
            File.WriteAllText(file, "giữ nguyên");
            AdminSkillLinks.MakeDirectoryLink(Path.Combine(_temp.Path, "history"), target);

            new ChatHistoryStore(_temp.Path).Delete(_a.HistoryCode!);

            Assert.Equal("giữ nguyên", File.ReadAllText(file));
        }

        [Fact]
        public async Task DeletingEverythingThatCannotFinish_SaysSo()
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
                revit.History.ClearAllCommand.Execute(null);
                Assert.Contains("S:" + ChatTexts.HistoryClearFailed, revit.Shown);
            }
        }

        [Fact]
        public async Task ClearingTheProjectWhileItIsBusy_LiftsTheBlock()
        {
            byte[] before = await SeedAsync(_a);
            HistoryChat revit = Open();
            bool windows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
            using (Hold(PathOf(_a)))
            {
                revit.History.ActivateDocument(_a);
                Pump(revit);
                revit.History.ClearProjectCommand.Execute(null);
                Pump(revit);
                if (windows)
                {
                    // File còn bị giữ: chưa xoá được, chưa gỡ chặn.
                    Assert.Contains("S:" + ChatTexts.HistoryDeleteBusy, revit.Shown);
                    Assert.Equal(string.Empty, revit.History.StateText);
                }
                else
                {
                    Assert.Equal(ChatTexts.HistoryStateOn("Nha A.rvt"), revit.History.StateText);
                }
            }

            if (windows)
            {
                Assert.Equal(before, File.ReadAllBytes(PathOf(_a)));
            }

            revit.History.ClearProjectCommand.Execute(null);
            Pump(revit);

            Assert.False(File.Exists(PathOf(_a)));
            Assert.Equal(ChatTexts.HistoryStateOn("Nha A.rvt"), revit.History.StateText);
        }

        /// <summary>Như trên, chạy được trên mọi hệ: xoá bị từ chối giả lập qua <see cref="ChatHistoryStore.DeleteFile"/>.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task ClearingTheProjectWhileTheDeleteIsRefused_KeepsTheBlock_UntilItSucceeds(bool unauthorized)
        {
            byte[] before = await SeedAsync(_a);
            HistoryChat revit = Open();
            Action<string> delete = revit.Store.DeleteFile;
            using (Hold(PathOf(_a)))
            {
                revit.History.ActivateDocument(_a);
                Pump(revit);
                revit.Store.DeleteFile = _ => throw (unauthorized ? (Exception)new UnauthorizedAccessException("bi tu choi") : new IOException("dang bi giu"));
                revit.History.ClearProjectCommand.Execute(null);
                Pump(revit);

                Assert.Contains("S:" + ChatTexts.HistoryDeleteBusy, revit.Shown);
                Assert.Equal(string.Empty, revit.History.StateText);
            }

            Assert.Equal(before, File.ReadAllBytes(PathOf(_a)));

            revit.Store.DeleteFile = delete;
            revit.History.ClearProjectCommand.Execute(null);
            Pump(revit);

            Assert.False(File.Exists(PathOf(_a)));
            Assert.Equal(ChatTexts.HistoryStateOn("Nha A.rvt"), revit.History.StateText);
        }

        [Fact]
        public async Task AfterARefusedDelete_TheStillBlockedHistory_IsMergedBack_NotOverwritten()
        {
            await SeedAsync(_a);
            HistoryChat revit = Open();
            Action<string> delete = revit.Store.DeleteFile;
            using (Hold(PathOf(_a)))
            {
                revit.History.ActivateDocument(_a);
                Pump(revit);
                revit.Store.DeleteFile = _ => throw new IOException("dang bi giu");
                revit.History.ClearProjectCommand.Execute(null);
                Pump(revit);
            }

            revit.Store.DeleteFile = delete;
            await SayAsync(revit, "moi"); // còn chặn thì lượt này đọc lại lịch sử cũ rồi gộp, không ghi đè
            revit.History.Flush();

            Assert.Contains("S:" + ChatTexts.HistoryRecovered, revit.Shown);
            Assert.Equal(new[] { "moi", "cu 2", "cu 1" }, OnDisk(_a));
        }

        /// <summary>Nhà A có cuộc chưa lưu được (ghi hụt), rồi file B được Save As đè lên đường dẫn của A.</summary>
        private async Task<HistoryChat> UnsavedChatThenAnotherFileSavedOverItsPathAsync(bool chatInTheSecond = true)
        {
            await SeedAsync(_a);
            HistoryChat revit = Open();
            ProjectIdentity second = Docs.File("doc:2", @"C:\Du an\Nha B.rvt", _b.CreationGuid);
            revit.History.ActivateDocument(second);
            Pump(revit);
            revit.History.ActivateDocument(_a);
            Pump(revit);
            BreakFolder(revit.Store.Directory);
            await SayAsync(revit, "chua luu duoc");
            revit.History.CloseDocument(_a.RuntimeKey);
            Pump(revit);
            revit.History.ActivateDocument(second);
            Pump(revit);
            RestoreFolder(revit.Store.Directory);
            revit.History.DocumentIdentityChanged(Docs.File("doc:2", @"C:\Du an\Nha A.rvt", _b.CreationGuid));
            Pump(revit);
            if (chatInTheSecond)
            {
                await SayAsync(revit, "cua B");
            }

            return revit;
        }

        [Fact]
        public async Task AnUnsavedChat_IsNotWrittenWhileAnotherFileIsOpenAtThatPath()
        {
            HistoryChat revit = await UnsavedChatThenAnotherFileSavedOverItsPathAsync(chatInTheSecond: false);

            revit.History.ActivateDocument(Docs.File("doc:3", @"C:\Du an\Nha C.rvt"));
            Pump(revit);

            Assert.DoesNotContain("chua luu duoc", OnDisk(_a));
        }

        [Fact]
        public async Task ClearingTheProject_AlsoForgetsUnsavedChatsOfThatPath()
        {
            HistoryChat revit = await UnsavedChatThenAnotherFileSavedOverItsPathAsync();

            revit.History.ClearProjectCommand.Execute(null);
            Pump(revit);
            revit.History.CloseDocument("doc:2");
            Pump(revit);
            revit.History.Flush();

            Assert.False(File.Exists(PathOf(_a)));
        }

        [Fact]
        public async Task ClearingEverything_AlsoForgetsUnsavedChats()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            Pump(revit);
            await SayAsync(revit, "mot");
            string folder = revit.Store.Directory;
            BreakFolder(folder);
            await SayAsync(revit, "hai");
            revit.History.CloseDocument(_a.RuntimeKey);
            Pump(revit);

            revit.History.ClearAllCommand.Execute(null);
            Pump(revit);
            RestoreFolder(folder);
            File.Delete(PathOf(_a)); // bản cũ trên đĩa: lúc bấm xoá thư mục đang không tới được
            revit.History.ActivateDocument(_b);
            Pump(revit);
            revit.History.Flush();

            Assert.False(File.Exists(PathOf(_a)));
        }

        [Fact]
        public async Task AnotherFileAtTheSamePath_DoesNotShowTheUnsavedChatOfTheOldOne()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            Pump(revit);
            await SayAsync(revit, "mot");
            string folder = revit.Store.Directory;
            BreakFolder(folder);
            await SayAsync(revit, "rieng cua file cu");
            revit.History.CloseDocument(_a.RuntimeKey);
            Pump(revit);

            revit.History.ActivateDocument(Docs.File("doc:8", @"C:\Du an\Nha A.rvt", _b.CreationGuid));
            Pump(revit);

            Assert.DoesNotContain("U:rieng cua file cu", revit.Shown);
        }

        [Fact]
        public async Task ClosingRevitRightAfterAMissedRead_ReadsOnceMore()
        {
            await SeedAsync(_a);
            HistoryChat revit = Open();
            using (Hold(PathOf(_a)))
            {
                revit.History.ActivateDocument(_a);
                Pump(revit);
                await SayAsync(revit, "moi");
                revit.History.ToggleEnabledCommand.Execute(null);
                revit.History.ToggleEnabledCommand.Execute(null); // đọc hụt, chưa cho luồng giao diện chạy tiếp
            }

            revit.History.Flush();

            Assert.Equal(new[] { "moi", "cu 2", "cu 1" }, OnDisk(_a));
        }

        [Fact]
        public async Task ReadableOnlyAfterThePaneIsClosed_FlushingTwiceKeepsTheHistory()
        {
            await SeedAsync(_a);
            HistoryChat revit = Open();
            using (Hold(PathOf(_a)))
            {
                revit.History.ActivateDocument(_a);
                Pump(revit);
            }

            revit.Chat.Dispose();
            Pump(revit);
            revit.History.Flush();
            Pump(revit);
            revit.History.Flush();

            Assert.Equal(new[] { "cu 2", "cu 1" }, OnDisk(_a));
        }

        [Fact]
        public async Task SavedDuringAnAnswer_AfterAMissedRead_KeepsTheAnswerOnScreen()
        {
            await SeedAsync(_a);
            var queue = new QueuedUiDispatcher();
            var backend = new FakeSessionBackend { Gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously) };
            var revit = new HistoryChat(_temp.Path, backend, queue, () => _now);
            using (Hold(PathOf(_a)))
            {
                revit.History.ActivateDocument(_a);
                queue.Pump();
            }

            revit.Chat.InputText = "moi";
            revit.Chat.Send();
            revit.History.DocumentIdentityChanged(Docs.File("doc:1", @"C:\Du an\NHA A.rvt", _a.CreationGuid));
            queue.Pump();
            backend.Gate.SetResult(true);
            await revit.Chat.CurrentTurn;
            queue.Pump();

            Assert.Contains("A:Đã nghe: moi", revit.Shown);
            revit.History.Flush();
            Assert.Equal(new[] { "moi", "cu 2", "cu 1" }, OnDisk(_a));
        }

        [Fact]
        public async Task FreedWhileAnotherFileIsShown_SwitchingBackReadsItAgain()
        {
            await SeedAsync(_a);
            HistoryChat revit = Open();
            using (Hold(PathOf(_a)))
            {
                revit.History.ActivateDocument(_a);
                Pump(revit);
                revit.History.ActivateDocument(_b);
                Pump(revit);
            }

            revit.History.ActivateDocument(_a);

            Assert.Contains("U:cu 2", revit.Shown);
        }

        // ---------------------------------------------------------------- lượt test độc lập của bản viết lại phần lưu

        [Fact]
        public void ANewerHalfWrittenTemporary_DoesNotWinOverAnOlderCompleteOne()
        {
            var store = new ChatHistoryStore(_temp.Path, () => _now) { Pause = _ => { } };
            var record = new ChatHistoryRecord { LastOpened = _now };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "con nguyen"));
            Directory.CreateDirectory(store.Directory);
            string complete = store.PathOf(_a.HistoryCode!) + ".11111111.tmp";
            string partial = store.PathOf(_a.HistoryCode!) + ".22222222.tmp";
            File.WriteAllBytes(complete, ChatHistoryStore.Serialize(record));
            File.WriteAllText(partial, "{\"format\":1,\"messages\":[");
            File.SetLastWriteTimeUtc(complete, _now.UtcDateTime.AddMinutes(-2));
            File.SetLastWriteTimeUtc(partial, _now.UtcDateTime.AddMinutes(-1));

            HistoryLoadResult result = store.Load(_a.HistoryCode!, null);

            Assert.Equal(HistoryLoadStatus.Loaded, result.Status);
            Assert.Equal("con nguyen", Assert.Single(result.Record!.Messages).Text);
        }

        [Fact]
        public async Task DeletingTheOnlySavedConversation_RemovesItFromDisk()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            Pump(revit);
            await SayAsync(revit, "xoa toi");
            NewConversation(revit);
            revit.History.Conversations.IsOpen = true;
            Assert.Single(revit.History.Conversations.Rows).DeleteCommand.Execute(null);
            Pump(revit);

            Assert.False(File.Exists(PathOf(_a)));
        }

        [Fact]
        public void Pruning_KeepsAFileThatWasBusyInThisSession_EvenAfterItIsFreed()
        {
            var store = new ChatHistoryStore(_temp.Path, () => _now) { Pause = _ => { } };
            var record = new ChatHistoryRecord { LastOpened = _now };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "x"));
            for (int i = 0; i <= HistoryLimits.HistoryMaxProjects; i++)
            {
                string code = i.ToString("x32");
                store.Save(code, record);
                File.SetLastWriteTimeUtc(store.PathOf(code), _now.UtcDateTime.AddMinutes(i - 500));
            }

            string oldest = 0.ToString("x32");
            using (Hold(store.PathOf(oldest)))
            {
                Assert.Equal(HistoryLoadStatus.Busy, store.Load(oldest, null).Status);
            }

            store.Prune();

            Assert.True(File.Exists(store.PathOf(oldest)));
        }

        /// <summary>
        /// Dự án đã đóng còn tin chưa ghi được, trong lúc đó cửa sổ Revit khác ghi thêm vào cùng file: ghi nốt thì không đè mất phần
        /// của cửa sổ kia.
        /// </summary>
        [Fact]
        public async Task AKeptChat_WrittenLater_DoesNotReplaceWhatAnotherWindowAddedMeanwhile()
        {
            await SeedAsync(_a);
            HistoryChat mine = Open();
            mine.History.ActivateDocument(_a);
            Pump(mine);
            await SayAsync(mine, "da ghi"); // đã đọc và ghi file rồi mới hụt
            using (Hold(PathOf(_a)))
            {
                await SayAsync(mine, "cua toi");
                mine.History.CloseDocument(_a.RuntimeKey);
                Pump(mine);
            }

            HistoryChat other = Open();
            other.History.ActivateDocument(_a);
            Pump(other);
            await SayAsync(other, "cua cua so kia");
            other.History.Flush();

            mine.History.Flush();

            List<string> saved = OnDisk(_a);
            Assert.Contains("cua toi", saved);
            Assert.Contains("cua cua so kia", saved);
            // Cuộc trên đĩa giữ nguyên là cuộc đang mở, cuộc của dự án đã đóng vào danh sách.
            ChatHistoryRecord record = new ChatHistoryStore(_temp.Path, () => _now).Load(_a.HistoryCode!, null).Record!;
            Assert.Contains(record.Messages, m => m.Text == "cua cua so kia");
        }

        [Fact]
        public async Task SwitchingProjects_WritesWhatCouldNotBeWrittenBefore()
        {
            await SeedAsync(_a);
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            Pump(revit);
            using (Hold(PathOf(_a)))
            {
                await SayAsync(revit, "moi");
            }

            revit.History.ActivateDocument(_b);
            Pump(revit);

            Assert.Contains("moi", OnDisk(_a));
        }

        /// <summary>Sau nút xoá thì khách coi như chưa thêm gì: gộp ra quá số cuộc cũng không bỏ cuộc nào.</summary>
        [Fact]
        public async Task AfterClearingTheProject_TheLimitWaitsForNewContentAgain()
        {
            HistoryChat seed = Open();
            seed.History.ActivateDocument(_b);
            Pump(seed);
            for (int i = 1; i <= HistoryLimits.MaxConversationsPerFile; i++)
            {
                if (i > 1)
                {
                    NewConversation(seed);
                }

                await SayAsync(seed, "cu " + i);
            }

            seed.History.Flush();

            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            Pump(revit);
            await SayAsync(revit, "se xoa");
            revit.History.ClearProjectCommand.Execute(null);
            Pump(revit);
            var other = new ChatHistoryStore(_temp.Path, () => _now);
            var one = new ChatHistoryRecord { LastOpened = _now, CreationGuid = _a.CreationGuid };
            one.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "cua cua so kia"));
            other.Save(_a.HistoryCode!, one);
            revit.History.DocumentIdentityChanged(Docs.File("doc:1", @"C:\Du an\Nha B.rvt", _a.CreationGuid));
            Pump(revit);
            revit.History.DocumentIdentityChanged(_a);
            Pump(revit);

            Assert.Equal(HistoryLimits.MaxConversationsPerFile + 1, OnDisk(_a).Count);
        }
    }
}
