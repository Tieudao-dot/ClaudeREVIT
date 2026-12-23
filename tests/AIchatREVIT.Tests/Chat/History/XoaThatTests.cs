using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Device;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>Việc riêng "Lịch sử trò chuyện", đợt 1 (riêng tư): khách bấm xoá thì xoá thật, và nói đúng.</summary>
    public sealed class XoaThatTests : IDisposable
    {
        private const string Busy = "Mình chưa xoá được vì lịch sử đang bận. Bạn thử lại sau nhé.";
        private const string Linked = "Thư mục lịch sử là lối tắt nên mình chưa xoá được. Bạn mở thư mục đó để xoá nhé.";

        private readonly TempDirectory _temp = new TempDirectory();
        private readonly ProjectIdentity _a = Docs.File("doc:1", @"C:\Du an\Nha A.rvt");
        private readonly ProjectIdentity _b = Docs.File("doc:2", @"C:\Du an\Nha B.rvt", "6f1c2a3b-0000-4000-8000-00000000000b");

        private readonly Dictionary<HistoryChat, QueuedUiDispatcher> _queues = new Dictionary<HistoryChat, QueuedUiDispatcher>();

        public void Dispose() => _temp.Dispose();

        private async Task Say(HistoryChat window, string text)
        {
            window.Chat.InputText = text;
            Assert.True(window.Chat.CanSend);
            window.Chat.Send();
            await window.Chat.CurrentTurn;
            _queues[window].Pump();
            Assert.False(window.Chat.IsRunning);
        }

        private void New(HistoryChat window)
        {
            window.Chat.NewConversation();
            _queues[window].Pump();
        }

        private HistoryChat Window(ProjectIdentity? identity = null, IChatHistorySettings? settings = null, Func<DateTimeOffset>? clock = null)
        {
            var queue = new QueuedUiDispatcher(); // như luồng giao diện thật: việc gửi vào chạy sau, không chen giữa sự kiện
            var window = new HistoryChat(_temp.Path, dispatcher: queue, settings: settings, clock: clock);
            _queues[window] = queue;
            window.History.ActivateDocument(identity ?? _a);
            queue.Pump();
            return window;
        }

        private async Task TwoConversations(HistoryChat window)
        {
            await Say(window, "cau bi mat");
            New(window);
            await Say(window, "cau giu lai");
        }

        private static ConversationRowViewModel Row(HistoryChat window, string title)
        {
            window.History.Conversations.IsOpen = true;
            return window.History.Conversations.Rows.Single(r => r.Title == title);
        }

        private void Delete(HistoryChat window, string title)
        {
            Row(window, title).DeleteCommand.Execute(null);
            _queues[window].Pump();
        }

        private string HistoryDirectory => new ChatHistoryStore(_temp.Path).Directory;

        private string JsonPath(ProjectIdentity identity) => new ChatHistoryStore(_temp.Path).PathOf(identity.HistoryCode!);

        /// <summary>Mọi byte của thư mục lịch sử (json, hong, tmp) gộp lại.</summary>
        private string Disk() =>
            !Directory.Exists(HistoryDirectory) ? string.Empty
                : string.Join("\n", Directory.GetFiles(HistoryDirectory).Select(File.ReadAllText));

        private static List<string> Notices(HistoryChat window) =>
            window.Chat.Messages.Where(m => m.Role == ChatRole.System).Select(m => m.Text).ToList();

        // ---- 1. Xoá một cuộc ----

        [Fact]
        public async Task DeleteOne_WhileSavingIsOff_RemovesItFromDisk_AndWritesNothingNew()
        {
            var settings = new MemoryChatHistorySettings();
            HistoryChat window = Window(settings: settings);
            await TwoConversations(window);
            settings.SetEnabled(false);
            await Say(window, "cau sau khi tat");

            Delete(window, "cau bi mat");

            Assert.DoesNotContain("cau bi mat", Disk());
            Assert.Contains("cau giu lai", Disk());
            Assert.DoesNotContain("cau sau khi tat", Disk());
        }

        [Fact]
        public async Task DeleteOne_WhileOff_FindsItEvenWhenTheFileStillHasItAsTheOpenConversation()
        {
            var settings = new MemoryChatHistorySettings();
            HistoryChat window = Window(settings: settings);
            await Say(window, "cau bi mat");
            settings.SetEnabled(false);
            await Say(window, "noi tiep");
            New(window);

            Delete(window, "cau bi mat");

            Assert.DoesNotContain("cau bi mat", Disk());
        }

        [Fact]
        public async Task DeleteOne_LeavesAnotherConversationThatStartsWithTheSameWords()
        {
            HistoryChat window = Window();
            await Say(window, "ve tuong");
            New(window);
            await Task.Delay(1100);
            await Say(window, "ve tuong");
            await Say(window, "cau bi mat");
            New(window);
            window.History.Conversations.IsOpen = true;
            Assert.Equal(2, window.History.Conversations.Rows.Count);

            window.History.Conversations.Rows[0].DeleteCommand.Execute(null); // cuộc mới nhất
            _queues[window].Pump();

            Assert.DoesNotContain("cau bi mat", Disk());
            Assert.Contains("ve tuong", Disk());
        }

        [Fact]
        public async Task DeleteOne_WhileTheFileIsBusy_KeepsTheRow_AndSaysSo()
        {
            HistoryChat window = Window();
            await TwoConversations(window);
            using (HoldLock(_a))
            {
                Delete(window, "cau bi mat");

                Assert.Contains(window.History.Conversations.Rows, r => r.Title == "cau bi mat");
                Assert.Equal(Busy, window.History.Conversations.Feedback);
            }

            Assert.Contains("cau bi mat", Disk());
        }

        [Fact]
        public async Task DeleteOne_AlsoRemovesTheKeptDamagedCopyAndTemporaryFiles()
        {
            HistoryChat window = Window();
            await TwoConversations(window);
            File.WriteAllText(JsonPath(_a) + ".hong", "cau bi mat");
            File.WriteAllText(JsonPath(_a) + ".0a1b2c3d.tmp", "cau bi mat");

            Delete(window, "cau bi mat");

            Assert.DoesNotContain("cau bi mat", Disk());
            Assert.Contains("cau giu lai", Disk());
        }

        [Fact]
        public async Task DeleteOne_ThroughALinkedFolder_KeepsTheRow_AndSaysSo()
        {
            HistoryChat window = Window();
            await TwoConversations(window);
            LinkHistoryFolder();

            Delete(window, "cau bi mat");

            Assert.Contains(window.History.Conversations.Rows, r => r.Title == "cau bi mat");
            Assert.Equal(Linked, window.History.Conversations.Feedback);
        }

        // ---- 2. Hai nút xoá lớn ----

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task BigButtons_WhileBusy_DoNotPretendToHaveDeleted(bool all)
        {
            HistoryChat window = Window();
            await TwoConversations(window);
            using (HoldLock(_a))
            {
                (all ? window.History.ClearAllCommand : window.History.ClearProjectCommand).Execute(null);
                _queues[window].Pump();
            }

            Assert.Contains("U:cau giu lai", window.Shown);
            Assert.Contains("cau giu lai", Disk());
            Assert.Contains("cau bi mat", Disk());
            Assert.DoesNotContain(ChatTexts.HistoryAllCleared, Notices(window));
            Assert.Contains(all ? ChatTexts.HistoryClearFailed : Busy, Notices(window));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task BigButtons_ThroughALinkedFolder_SayNothingWasDeleted(bool all)
        {
            HistoryChat window = Window();
            await TwoConversations(window);
            LinkHistoryFolder();

            (all ? window.History.ClearAllCommand : window.History.ClearProjectCommand).Execute(null);
            _queues[window].Pump();

            Assert.DoesNotContain(ChatTexts.HistoryAllCleared, Notices(window));
            Assert.Contains(Linked, Notices(window));
            Assert.Contains("U:cau giu lai", window.Shown);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public async Task OnWindows_AFileHeldByAnotherProgram_IsNotReportedAsDeleted(int button)
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return; // chỉ Windows chặn xoá / đổi tên file đang mở
            }

            HistoryChat window = Window();
            await TwoConversations(window);
            using (new FileStream(JsonPath(_a), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                if (button == 0)
                {
                    Delete(window, "cau bi mat");
                    Assert.Equal(Busy, window.History.Conversations.Feedback);
                    Assert.Contains(window.History.Conversations.Rows, r => r.Title == "cau bi mat");
                }
                else
                {
                    (button == 1 ? window.History.ClearProjectCommand : window.History.ClearAllCommand).Execute(null);
                    _queues[window].Pump();
                    Assert.Contains(button == 1 ? Busy : ChatTexts.HistoryClearFailed, Notices(window));
                    Assert.DoesNotContain(ChatTexts.HistoryAllCleared, Notices(window));
                    Assert.Contains("U:cau giu lai", window.Shown);
                }
            }

            Assert.Contains("cau bi mat", Disk());
            Assert.Contains("cau giu lai", Disk());
        }

        // ---- 3. Cửa sổ Revit thứ hai ----

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public async Task SecondWindow_DoesNotBringBackWhatWasDeleted(bool all, bool firstKeepsChatting)
        {
            HistoryChat first = Window();
            await TwoConversations(first);
            HistoryChat second = Window();

            (all ? first.History.ClearAllCommand : first.History.ClearProjectCommand).Execute(null);
            _queues[first].Pump();
            if (firstKeepsChatting)
            {
                await Say(first, "cau moi cua so mot");
            }

            second.History.Flush();

            Assert.DoesNotContain("cau bi mat", Disk());
            Assert.DoesNotContain("cau giu lai", Disk());
            if (firstKeepsChatting)
            {
                Assert.Contains("cau moi cua so mot", Disk());
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task SecondWindow_KeepsOnlyWhatIsTypedAfterwards_InAFreshAssistantSession(bool firstKeepsChatting)
        {
            HistoryChat first = Window();
            await TwoConversations(first);
            HistoryChat second = Window();

            first.History.ClearProjectCommand.Execute(null);
            _queues[first].Pump();
            if (firstKeepsChatting)
            {
                await Say(first, "cau moi cua so mot");
            }

            await Say(second, "go sau khi xoa");

            Assert.Null(second.Backend.ResumedWith.Last());
            Assert.Contains("go sau khi xoa", Disk());
            Assert.DoesNotContain("cau bi mat", Disk());
            Assert.DoesNotContain("cau giu lai", Disk());
            Assert.DoesNotContain("U:cau giu lai", second.Shown);
            Assert.Contains("U:go sau khi xoa", second.Shown);

            await Say(second, "cau thu hai");
            Assert.NotNull(second.Backend.ResumedWith.Last());
            Assert.Contains("go sau khi xoa", Disk());
        }

        [Fact]
        public async Task SecondWindow_WithAKeptDamagedCopy_DoesNotTakeItForADeletion()
        {
            HistoryChat first = Window();
            await TwoConversations(first);
            HistoryChat second = Window();
            File.Move(JsonPath(_a), JsonPath(_a) + ".hong");

            second.History.Flush();

            Assert.Contains("cau giu lai", File.ReadAllText(JsonPath(_a)));
        }

        [Fact]
        public async Task SecondWindow_AfterTheProjectLimitPrunedTheFile_DoesNotTakeItForADeletion()
        {
            HistoryChat window = Window();
            await TwoConversations(window);
            File.Delete(JsonPath(_a)); // như Prune bỏ vì quá số dự án
            var store = new ChatHistoryStore(_temp.Path);
            for (int i = 0; i < HistoryLimits.HistoryMaxProjects; i++)
            {
                File.WriteAllText(store.PathOf(i.ToString("x32")), "{}");
            }

            window.History.Flush();

            Assert.Contains("cau giu lai", File.ReadAllText(JsonPath(_a)));
        }

        [Fact]
        public async Task AfterTheKeepPeriod_AMissingFileIsNotTakenForADeletion()
        {
            // Đồng hồ bắt đầu lùi về quá khứ để Prune (so với giờ ghi thật của file) không dọn file vừa ghi.
            DateTimeOffset now = DateTimeOffset.UtcNow - HistoryLimits.KeepPeriod - TimeSpan.FromDays(1);
            HistoryChat window = Window(clock: () => now);
            await TwoConversations(window);
            File.Delete(JsonPath(_a)); // như Prune bỏ vì quá hạn
            now = DateTimeOffset.UtcNow;

            window.History.Flush();

            Assert.Contains("cau giu lai", File.ReadAllText(JsonPath(_a)));
        }

        // ---- 4. Đang tắt lưu vẫn dọn bản giữ và file tạm quá hạn ----

        [Fact]
        public async Task WhileOff_OldDamagedCopiesAndTemporaryFilesAreStillCleared_JsonIsNot()
        {
            HistoryChat first = Window();
            await Say(first, "cau giu lai");
            string hong = JsonPath(_b) + ".hong";
            string tmp = JsonPath(_b) + ".0a1b2c3d.tmp";
            File.WriteAllText(hong, "x");
            File.WriteAllText(tmp, "x");
            DateTime old = DateTime.UtcNow - TimeSpan.FromDays(90);
            File.SetLastWriteTimeUtc(hong, old);
            File.SetLastWriteTimeUtc(tmp, old);
            File.SetLastWriteTimeUtc(JsonPath(_a), old);
            var off = new MemoryChatHistorySettings();
            off.SetEnabled(false);

            Window(settings: off);

            Assert.False(File.Exists(hong));
            Assert.False(File.Exists(tmp));
            Assert.True(File.Exists(JsonPath(_a)));
        }

        // ---- 5. Câu chữ đã duyệt ----

        [Fact]
        public void TheApprovedWording()
        {
            Assert.EndsWith(" Mô hình Revit không đổi. Nếu bạn từng lưu file này thành tên khác, lịch sử dưới tên cũ vẫn còn.",
                ChatTexts.HistoryClearProjectMessage);
            Assert.Equal("Khung chat đã đổi sang cuộc khác nên mình chưa xoá gì. Bạn bấm xoá lại nhé.", ChatTexts.HistoryDeleteMoved);
        }

        // ---- 3b. Phần dọn bản ghi Claude Code tự giữ ("Xoá toàn bộ") ----

        private sealed class FakeCleaner : IAssistantDataCleaner
        {
            public TaskCompletionSource<LocalDataCleanup> Result { get; } = new TaskCompletionSource<LocalDataCleanup>();

            public int Runs { get; private set; }

            public Task<LocalDataCleanup> CleanAsync(CancellationToken cancellationToken)
            {
                Runs++;
                return Result.Task;
            }
        }

        private async Task Finish(HistoryChat window, FakeCleaner cleaner, LocalDataCleanup result)
        {
            cleaner.Result.SetResult(result);
            await window.History.CleanupTask;
            _queues[window].Pump();
        }

        [Theory]
        [InlineData(LocalDataCleanup.Cleaned, ChatTexts.HistoryAllCleared)]
        [InlineData(LocalDataCleanup.Failed, "Mình đã xoá lịch sử trong khung chat, nhưng một bản ghi trên máy vẫn còn. Bạn thử lại sau nhé.")]
        [InlineData(LocalDataCleanup.ClaudeTooOld, "Mình đã xoá lịch sử trong khung chat, nhưng một bản ghi trên máy vẫn còn. Bạn cập nhật Claude Code rồi xoá lại nhé.")]
        public async Task ClearAll_SaysDoneOnlyWhenTheAssistantsCopyIsGoneToo(LocalDataCleanup result, string expected)
        {
            HistoryChat window = Window();
            await TwoConversations(window);
            var cleaner = new FakeCleaner();
            window.History.AttachAssistantData(cleaner);

            window.History.ClearAllCommand.Execute(null);
            _queues[window].Pump();

            Assert.False(window.History.ClearAllCommand.CanExecute(null)); // đang dọn
            Assert.DoesNotContain(ChatTexts.HistoryAllCleared, Notices(window));
            await Finish(window, cleaner, result);
            Assert.Equal(expected, Notices(window).Last());
            Assert.Single(Notices(window), n => n.StartsWith("Đã xoá toàn bộ", StringComparison.Ordinal) || n.StartsWith("Mình đã xoá", StringComparison.Ordinal));
            Assert.True(window.History.ClearAllCommand.CanExecute(null));
        }

        [Fact]
        public async Task ClearAll_StartsAFreshAssistantSession_AlsoForATurnSentWhileCleaning()
        {
            HistoryChat window = Window();
            await Say(window, "cau cu");
            var cleaner = new FakeCleaner();
            window.History.AttachAssistantData(cleaner);
            window.History.ClearAllCommand.Execute(null);
            _queues[window].Pump();
            await Say(window, "gui luc dang don");
            Assert.Null(window.Backend.ResumedWith.Last());

            await Finish(window, cleaner, LocalDataCleanup.Cleaned);
            await Say(window, "sau khi don");

            Assert.Null(window.Backend.ResumedWith.Last());
        }

        [Fact]
        public async Task ClearAll_WhenOurOwnFilesCouldNotBeDeleted_DoesNotClaimTheChatHistoryWasDeleted()
        {
            HistoryChat window = Window();
            await TwoConversations(window);
            var cleaner = new FakeCleaner();
            window.History.AttachAssistantData(cleaner);
            using (HoldLock(_a))
            {
                window.History.ClearAllCommand.Execute(null);
                _queues[window].Pump();
            }

            await Finish(window, cleaner, LocalDataCleanup.Failed);

            Assert.Equal(1, cleaner.Runs);
            Assert.DoesNotContain(Notices(window), n => n.StartsWith("Mình đã xoá", StringComparison.Ordinal));
            Assert.Contains(ChatTexts.HistoryClearFailed, Notices(window));
            Assert.Contains("U:cau giu lai", window.Shown);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task SingleAndProjectDelete_DoNotRunTheCleanup(bool project)
        {
            HistoryChat window = Window();
            await TwoConversations(window);
            var cleaner = new FakeCleaner();
            window.History.AttachAssistantData(cleaner);

            if (project)
            {
                window.History.ClearProjectCommand.Execute(null);
            }
            else
            {
                Delete(window, "cau bi mat");
            }

            Assert.Equal(0, cleaner.Runs);
        }

        // ---- Ca biên của xoá ----

        [Fact]
        public async Task DeleteProject_WhenATemporaryFileCannotBeDeleted_KeepsTheHistoryFile_AndSaysSo()
        {
            HistoryChat window = Window();
            await TwoConversations(window);
            string tmp = JsonPath(_a) + ".0a1b2c3d.tmp";
            File.WriteAllText(tmp, "cau bi mat");
            window.Store.DeleteFile = file =>
            {
                if (file == tmp)
                {
                    throw new IOException("dang bi giu");
                }

                File.Delete(file);
            };

            window.History.ClearProjectCommand.Execute(null);
            _queues[window].Pump();

            Assert.True(File.Exists(JsonPath(_a)));
            Assert.Contains(Busy, Notices(window));
            Assert.Contains("U:cau giu lai", window.Shown);

            Delete(window, "cau bi mat");
            Assert.Equal(Busy, window.History.Conversations.Feedback);
            Assert.Contains("cau bi mat", File.ReadAllText(JsonPath(_a)));
        }

        [Fact]
        public async Task DeleteOne_OfTheLastStoredConversation_WhileOff_RemovesTheFile()
        {
            var settings = new MemoryChatHistorySettings();
            HistoryChat window = Window(settings: settings);
            await Say(window, "cau bi mat");
            settings.SetEnabled(false);
            New(window);

            Delete(window, "cau bi mat");

            Assert.False(File.Exists(JsonPath(_a)));
        }

        [Fact]
        public async Task DeleteOne_DoesNotExtendHowLongTheRestIsKept()
        {
            HistoryChat window = Window();
            await TwoConversations(window);
            var settings = new MemoryChatHistorySettings();
            settings.SetEnabled(false);
            HistoryChat off = Window(settings: new MemoryChatHistorySettings());
            DateTime written = DateTime.UtcNow - TimeSpan.FromDays(20);
            File.SetLastWriteTimeUtc(JsonPath(_a), written);

            new ChatHistoryStore(_temp.Path).RemoveConversation(_a.HistoryCode!, r => r.Archived.RemoveAll(_ => true) > 0, r => false);

            Assert.True((File.GetLastWriteTimeUtc(JsonPath(_a)) - written).Duration() < TimeSpan.FromMinutes(1));
        }

        [Fact]
        public async Task DeleteOne_InAFileFromANewerVersion_DoesNotTouchIt()
        {
            HistoryChat window = Window();
            await TwoConversations(window);
            const string newer = "{\"format\":2,\"x\":\"cau bi mat\"}";
            File.WriteAllText(JsonPath(_a), newer);

            Delete(window, "cau bi mat");

            Assert.Equal(newer, File.ReadAllText(JsonPath(_a)));
            Assert.Equal(Busy, window.History.Conversations.Feedback);
            Assert.Contains(window.History.Conversations.Rows, r => r.Title == "cau bi mat");
        }

        [Fact]
        public async Task DeleteOne_WhenOnlyATemporaryCopyIsLeft_KeepsTheOtherConversations()
        {
            HistoryChat window = Window();
            await TwoConversations(window);
            File.Move(JsonPath(_a), JsonPath(_a) + ".0a1b2c3d.tmp"); // ghi hụt giữa chừng: chỉ còn bản tạm

            Delete(window, "cau bi mat");

            Assert.DoesNotContain("cau bi mat", Disk());
            Assert.Contains("cau giu lai", Disk());
        }

        [Fact]
        public async Task DeleteOne_WhenTheWholeFileIsDamaged_DestroysNothing_AndDoesNotClaimIt()
        {
            HistoryChat window = Window();
            await TwoConversations(window);
            File.WriteAllText(JsonPath(_a), "{ hong cau bi mat, cau giu lai");

            Delete(window, "cau bi mat");

            Assert.Contains("cau giu lai", Disk());
            Assert.Equal(Busy, window.History.Conversations.Feedback);
        }

        // ---- 4. Đang hoàn tác thì ba nút xoá tắt ----

        private sealed class UndoingSurface : IHistoryChatSurface
        {
            private bool _undoing;

            public System.Collections.ObjectModel.ObservableCollection<ChatMessageViewModel> Messages { get; } =
                new System.Collections.ObjectModel.ObservableCollection<ChatMessageViewModel>();

            public bool IsRunning => false;

            public DateTimeOffset MessageNow => DateTimeOffset.UtcNow;

            public bool IsClosed => false;

            public event EventHandler? RunningChanged { add { } remove { } }

            public event EventHandler? UndoingChanged;

            public bool IsUndoing
            {
                get => _undoing;
                set
                {
                    _undoing = value;
                    UndoingChanged?.Invoke(this, EventArgs.Empty);
                }
            }

            public string WelcomeText => "chao";

            /// <summary>Hoàn tác bắt đầu lúc thẻ hỏi còn mở.</summary>
            public bool UndoStartsWhileAsking { get; set; }

            public void ShowConversation(IReadOnlyList<ChatMessageViewModel> messages)
            {
                Messages.Clear();
                foreach (ChatMessageViewModel message in messages)
                {
                    Messages.Add(message);
                }
            }

            public void NewConversation() => Messages.Clear();

            public bool Confirm(string title, string message, string confirmText, string cancelText)
            {
                if (UndoStartsWhileAsking)
                {
                    IsUndoing = true;
                }

                return true;
            }

            public void Post(Action action) => action();
        }

        [Fact]
        public async Task WhileUndoing_TheThreeDeleteButtonsAreOff()
        {
            HistoryChat seed = Window();
            await TwoConversations(seed);
            var surface = new UndoingSurface();
            var history = new ChatHistoryController(new ChatHistoryStore(_temp.Path), new MemoryChatHistorySettings(), new FakeSessionBackend());
            history.Attach(surface);
            history.ActivateDocument(_a);
            history.Conversations.IsOpen = true;
            Assert.True(history.ClearAllCommand.CanExecute(null));

            surface.IsUndoing = true;

            Assert.False(history.ClearAllCommand.CanExecute(null));
            Assert.False(history.ClearProjectCommand.CanExecute(null));
            Assert.All(history.Conversations.Rows, r => Assert.False(r.DeleteCommand.CanExecute(null)));

            surface.IsUndoing = false;
            surface.UndoStartsWhileAsking = true;
            history.ClearProjectCommand.Execute(null);

            Assert.Contains("cau giu lai", Disk());
        }

        [Fact]
        public async Task DeleteOne_WhenUndoStartsWhileTheCardIsOpen_DeletesNothing()
        {
            HistoryChat seed = Window();
            await TwoConversations(seed);
            var surface = new UndoingSurface();
            var history = new ChatHistoryController(new ChatHistoryStore(_temp.Path), new MemoryChatHistorySettings(), new FakeSessionBackend());
            history.Attach(surface);
            history.ActivateDocument(_a);
            history.Conversations.IsOpen = true;
            ConversationRowViewModel row = history.Conversations.Rows.Single(r => r.Title == "cau bi mat");
            surface.UndoStartsWhileAsking = true;

            row.DeleteCommand.Execute(null);

            Assert.Contains("cau bi mat", Disk());
        }

        /// <summary>Giữ khoá theo file từ một luồng khác, như cửa sổ Revit kia đang ghi.</summary>
        private IDisposable HoldLock(ProjectIdentity identity) => new HeldLock(new ChatHistoryStore(_temp.Path), identity.HistoryCode!);

        private void LinkHistoryFolder()
        {
            string real = HistoryDirectory + "-that";
            Directory.Move(HistoryDirectory, real);
            AdminSkillLinks.MakeDirectoryLink(HistoryDirectory, real);
        }

        private sealed class HeldLock : IDisposable
        {
            private readonly ManualResetEventSlim _taken = new ManualResetEventSlim();
            private readonly ManualResetEventSlim _release = new ManualResetEventSlim();
            private readonly Thread _thread;

            public HeldLock(ChatHistoryStore store, string code)
            {
                _thread = new Thread(() =>
                {
                    using (var mutex = new Mutex(false, store.LockName(code)))
                    {
                        mutex.WaitOne();
                        _taken.Set();
                        _release.Wait();
                        mutex.ReleaseMutex();
                    }
                });
                _thread.Start();
                _taken.Wait();
            }

            public void Dispose()
            {
                _release.Set();
                _thread.Join();
            }
        }
    }
}
