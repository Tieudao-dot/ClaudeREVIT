using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Tests.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>Test độc lập đợt 1 "Lịch sử trò chuyện": sống lại sau khi xoá, kết luận "đã xoá" nhầm, đi và về với bản cũ.</summary>
    public sealed class LichSu1TestTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();
        private readonly ProjectIdentity _a = Docs.File("doc:1", @"C:\Du an\Nha A.rvt");
        private readonly Dictionary<HistoryChat, QueuedUiDispatcher> _queues = new Dictionary<HistoryChat, QueuedUiDispatcher>();

        public void Dispose() => _temp.Dispose();

        private HistoryChat Window(ProjectIdentity? identity = null)
        {
            var queue = new QueuedUiDispatcher();
            var window = new HistoryChat(_temp.Path, dispatcher: queue);
            _queues[window] = queue;
            window.History.ActivateDocument(identity ?? _a);
            queue.Pump();
            return window;
        }

        private async Task Say(HistoryChat window, string text)
        {
            window.Chat.InputText = text;
            Assert.True(window.Chat.CanSend);
            window.Chat.Send();
            await window.Chat.CurrentTurn;
            _queues[window].Pump();
        }

        private void New(HistoryChat window)
        {
            window.Chat.NewConversation();
            _queues[window].Pump();
        }

        private string Disk()
        {
            string directory = new ChatHistoryStore(_temp.Path).Directory;
            return !Directory.Exists(directory) ? string.Empty : string.Join("\n", Directory.GetFiles(directory).Select(File.ReadAllText));
        }

        /// <summary>
        /// Đúng dạng file mà bản 26.12.3 (commit 69168e8) ghi lại sau khi mở một file của bản này và chat thêm "cu ba" (chụp từ mã thật
        /// của bản đó): không có khoá "file", các tin không có "time".
        /// </summary>
        private const string WrittenBy26123 =
            "{\"format\":1,\"creationGuid\":\"6f1c2a3b-0000-4000-8000-00000000000a\",\"lastOpened\":\"{NOW}\",\"sessionId\":\"phien-2\",\"sessionCode\":\"ma-noi-lai-1\",\"sessionAt\":\"{NOW}\","
            + "\"messages\":[{\"role\":\"user\",\"text\":\"moi hai\"},{\"role\":\"assistant\",\"text\":\"Đã nghe: moi hai\"},{\"role\":\"user\",\"text\":\"cu ba\"},{\"role\":\"assistant\",\"text\":\"Đã nghe: cu ba\"}],"
            + "\"archived\":[{\"id\":\"8becadb89d7149619d085ff71dc43d04\",\"title\":\"moi mot\",\"updated\":\"{NOW}\",\"sessionId\":\"phien-1\",\"sessionCode\":\"ma-noi-lai-1\",\"sessionAt\":\"{NOW}\","
            + "\"messages\":[{\"role\":\"user\",\"text\":\"moi mot\"},{\"role\":\"assistant\",\"text\":\"Đã nghe: moi mot\"}]}]}";

        private void OldVersionRewrites(bool keepTimes)
        {
            string path = new ChatHistoryStore(_temp.Path).PathOf(_a.HistoryCode!);
            if (keepTimes)
            {
                // Bản 26.12.4 (commit 90d2c6c) giữ "time", chỉ bỏ khoá "file".
                File.WriteAllText(path, Regex.Replace(File.ReadAllText(path), ",\"file\":\"[0-9a-f]{32}\"", string.Empty));
                return;
            }

            File.WriteAllText(path, WrittenBy26123.Replace("{NOW}", DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task AnOlderAddinRewritingTheFile_IsNotTakenForADeletion_ByAnotherWindow(bool keepTimes)
        {
            HistoryChat stale = Window();
            await Say(stale, "moi mot");
            New(stale);
            await Say(stale, "moi hai");

            OldVersionRewrites(keepTimes);
            Window(); // cửa sổ bản mới mở sau đó: cấp mã file mới
            string? session = stale.Backend.CurrentSessionId;

            await Say(stale, "moi bon");

            Assert.Equal(session, stale.Backend.ResumedWith.Last()); // vẫn nối phiên cũ
            Assert.Contains("U:moi hai", stale.Shown); // màn hình không bị dọn
            Assert.Contains("moi mot", Disk());
            Assert.Contains("moi bon", Disk());
            if (!keepTimes)
            {
                Assert.Contains("cu ba", Disk());
            }
        }

        [Fact]
        public async Task AFileFromAnOlderAddin_OpensWithEverything_AndKeepsItWhenWrittenAgain()
        {
            Directory.CreateDirectory(new ChatHistoryStore(_temp.Path).Directory);
            OldVersionRewrites(keepTimes: false);

            HistoryChat window = Window();
            await Say(window, "moi nam");

            Assert.All(new[] { "moi mot", "moi hai", "cu ba", "moi nam" }, text => Assert.Contains(text, Disk()));
            Assert.NotNull(window.Record(_a).FileId);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task AfterADelete_SavingTheOtherWindowsProjectUnderANewName_DoesNotBringItBack(bool all)
        {
            HistoryChat first = Window();
            await Say(first, "cau bi mat");
            HistoryChat second = Window();
            (all ? first.History.ClearAllCommand : first.History.ClearProjectCommand).Execute(null);
            _queues[first].Pump();

            second.History.DocumentIdentityChanged(Docs.File("doc:1", @"C:\Du an\Nha A moi.rvt"));
            _queues[second].Pump();
            second.History.Flush();

            Assert.DoesNotContain("cau bi mat", Disk());
        }

        [Fact]
        public async Task SavingUnderANewName_WhenNothingWasDeleted_CarriesTheConversationAlong()
        {
            HistoryChat window = Window();
            await Say(window, "cau giu lai");

            window.History.DocumentIdentityChanged(Docs.File("doc:1", @"C:\Du an\Nha A moi.rvt"));
            _queues[window].Pump();

            Assert.Equal(2, Regex.Matches(Disk(), "\"text\":\"cau giu lai\"").Count);
        }

        private HistoryChat Window(MemoryChatHistorySettings settings)
        {
            var queue = new QueuedUiDispatcher();
            var window = new HistoryChat(_temp.Path, dispatcher: queue, settings: settings);
            _queues[window] = queue;
            window.History.ActivateDocument(_a);
            queue.Pump();
            return window;
        }

        private void Activate(HistoryChat window, ProjectIdentity identity)
        {
            window.History.ActivateDocument(identity);
            _queues[window].Pump();
        }

        private void Rename(HistoryChat window, ProjectIdentity identity)
        {
            window.History.DocumentIdentityChanged(identity);
            _queues[window].Pump();
        }

        private void Delete(HistoryChat window, string title)
        {
            window.History.Conversations.IsOpen = true;
            window.History.Conversations.Rows.Single(r => r.Title == title).DeleteCommand.Execute(null);
            _queues[window].Pump();
        }

        private void ClearProject(HistoryChat window)
        {
            window.History.ClearProjectCommand.Execute(null);
            _queues[window].Pump();
        }

        private string PathOf(ProjectIdentity identity) => new ChatHistoryStore(_temp.Path).PathOf(identity.HistoryCode!);

        private IDisposable Hold(ProjectIdentity identity) => new HeldMutex(new ChatHistoryStore(_temp.Path).LockName(identity.HistoryCode!));

        private sealed class HeldMutex : IDisposable
        {
            private readonly ManualResetEventSlim _taken = new ManualResetEventSlim();
            private readonly ManualResetEventSlim _release = new ManualResetEventSlim();
            private readonly Thread _thread;

            public HeldMutex(string name)
            {
                _thread = new Thread(() =>
                {
                    using var mutex = new Mutex(false, name);
                    mutex.WaitOne();
                    _taken.Set();
                    _release.Wait();
                    mutex.ReleaseMutex();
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

        [Fact]
        public async Task DeleteOne_WhileOff_ThenOn_KeepsTheSessionOfWhatIsOnScreen()
        {
            var settings = new MemoryChatHistorySettings();
            HistoryChat window = Window(settings);
            await Say(window, "cau bi mat");
            settings.SetEnabled(false);
            New(window);
            await Say(window, "cau sau");
            Delete(window, "cau bi mat"); // file trên đĩa hết cuộc nên bị xoá

            window.History.ToggleEnabledCommand.Execute(null);
            _queues[window].Pump();
            await Say(window, "noi tiep");

            Assert.NotNull(window.Backend.ResumedWith.Last()); // không tự coi là "xoá ở nơi khác"
            Assert.Contains("cau sau", Disk());
            Assert.DoesNotContain("cau bi mat", Disk());
        }

        [Fact]
        public async Task DeleteOne_AnotherOpenDocumentOfTheSameFile_DoesNotWriteItBack()
        {
            ProjectIdentity twin = Docs.File("doc:2", @"C:\Du an\Nha A.rvt");
            HistoryChat window = Window();
            await Say(window, "cau bi mat");
            Activate(window, twin);
            New(window);
            await Say(window, "cau giu lai");

            Delete(window, "cau bi mat");
            Activate(window, _a);
            window.History.Flush();

            Assert.DoesNotContain("cau bi mat", Disk());
            Assert.Contains("cau giu lai", Disk());
        }

        [Fact]
        public async Task DeleteOne_DoesNotTakeAShorterConversationThatIsStillListed()
        {
            // File do bản không ghi giờ tin: cuộc ngắn là đúng phần đầu của cuộc dài.
            string now = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
            string Turn(string text) => "{\"role\":\"user\",\"text\":\"" + text + "\"},{\"role\":\"assistant\",\"text\":\"da\"}";
            string Entry(string id, string title, string messages) =>
                "{\"id\":\"" + id + "\",\"title\":\"" + title + "\",\"updated\":\"" + now + "\",\"messages\":[" + messages + "]}";
            Directory.CreateDirectory(new ChatHistoryStore(_temp.Path).Directory);
            File.WriteAllText(PathOf(_a), "{\"format\":1,\"creationGuid\":\"6f1c2a3b-0000-4000-8000-00000000000a\",\"lastOpened\":\"" + now + "\",\"messages\":["
                + Turn("dang mo") + "],\"archived\":[" + Entry(new string('1', 32), "dai", Turn("chung") + "," + Turn("rieng")) + "," + Entry(new string('2', 32), "ngan", Turn("chung")) + "]}");
            var settings = new MemoryChatHistorySettings();
            HistoryChat window = Window(settings);
            settings.SetEnabled(false);

            Delete(window, "dai");

            Assert.DoesNotContain("rieng", Disk());
            Assert.Contains("chung", Disk());
        }

        [Fact]
        public async Task DeleteOne_AlsoRemovesAnOlderCopyThatLostItsFirstMessages()
        {
            HistoryChat window = Window();
            await Say(window, "cau mot");
            await Say(window, "cau bi mat");
            New(window);
            await Say(window, "cau giu lai");
            var store = new ChatHistoryStore(_temp.Path);
            ChatHistoryRecord record = store.Load(_a.HistoryCode!, null).Record!;
            ArchivedConversation whole = Assert.Single(record.Archived);
            var trimmed = new ArchivedConversation(new string('3', 32), "cu", whole.Updated);
            trimmed.Messages.AddRange(whole.Messages.Skip(2)); // bản cũ đã cắt bớt tin đầu, mang mã khác
            record.Archived.Clear();
            record.Archived.Add(trimmed);
            store.Save(_a.HistoryCode!, record);

            Delete(window, "cau mot");

            Assert.DoesNotContain("cau bi mat", Disk());
            Assert.Contains("cau giu lai", Disk());
        }

        [Fact]
        public async Task TheSameWordsTypedAfterADeleteElsewhere_AreKept()
        {
            HistoryChat first = Window();
            await Say(first, "tiep tuc");
            HistoryChat second = Window();
            ClearProject(first);
            await Task.Delay(1100); // tin sau mang giờ khác

            await Say(second, "tiep tuc");

            Assert.Contains("tiep tuc", Disk());
            Assert.Contains("U:tiep tuc", second.Shown);
        }

        [Fact]
        public async Task DeletingASingleConversationElsewhere_IsNotTakenForDeletingTheWholeHistory()
        {
            HistoryChat first = Window();
            await Say(first, "cuoc mot");
            HistoryChat second = Window();
            New(first);
            await Say(first, "cuoc hai");
            Delete(first, "cuoc mot");

            second.History.Flush();

            Assert.Contains("U:cuoc mot", second.Shown); // xoá lẻ giữa hai cửa sổ: đợt 3
            Assert.Contains("cuoc hai", Disk());
        }

        [Fact]
        public async Task ADeleteElsewhereNoticedDuringATurn_DoesNotWriteTheOldMessagesAfterwards()
        {
            HistoryChat first = Window();
            await Say(first, "cau bi mat");
            HistoryChat second = Window();
            ClearProject(first);
            second.Backend.Gate = new TaskCompletionSource<bool>();
            second.Chat.InputText = "cau moi";
            second.Chat.Send();

            Rename(second, Docs.File("doc:1", @"C:\Du an\Nha A moi.rvt"));
            second.Backend.Gate.SetResult(true);
            await second.Chat.CurrentTurn;
            _queues[second].Pump();

            Assert.DoesNotContain("cau bi mat", Disk());
            Assert.Contains("cau moi", Disk());
        }

        [Fact]
        public async Task ADamagedFileRewrittenByAThirdWindow_IsNotTakenForADeletion()
        {
            HistoryChat first = Window();
            await Say(first, "cau giu lai");
            File.WriteAllText(PathOf(_a), "{ hong");
            HistoryChat third = Window(); // đổi file hỏng thành .hong
            await Say(third, "cuoc moi");

            first.History.Flush();

            Assert.Contains("cau giu lai", Disk());
        }

        [Fact]
        public async Task AMissingFileWithAHalfWrittenTemporaryCopy_IsNotTakenForADeletion()
        {
            HistoryChat window = Window();
            await Say(window, "cau giu lai");
            File.Delete(PathOf(_a));
            File.WriteAllText(PathOf(_a) + ".0a1b2c3d.tmp", "{\"format\":1,");

            window.History.Flush();

            Assert.Contains("cau giu lai", File.ReadAllText(PathOf(_a)));
        }

        /// <summary>Save As mà tên mới đang bận, rồi chính cửa sổ này xoá lịch sử dưới tên cũ: phần của tên mới không mất theo.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task DeletingUnderTheOldName_KeepsTheUnwrittenCopyUnderTheNewName(bool oneConversation)
        {
            ProjectIdentity renamed = Docs.File("doc:1", @"C:\Du an\Nha A moi.rvt");
            ProjectIdentity old = Docs.File("doc:2", @"C:\Du an\Nha A.rvt");
            HistoryChat window = Window();
            await Say(window, "cua ten moi");
            using (Hold(renamed))
            {
                Rename(window, renamed);
                Activate(window, old);
            }

            if (oneConversation)
            {
                New(window);
                Delete(window, "cua ten moi");
                Assert.False(File.Exists(PathOf(old)));
            }
            else
            {
                ClearProject(window);
            }

            Activate(window, renamed);
            window.History.Flush();

            Assert.Contains("cua ten moi", File.ReadAllText(PathOf(renamed)));
        }

        [Fact]
        public async Task ALinkedKeptCopy_IsReported_AndTheHistoryStays()
        {
#if NET6_0_OR_GREATER
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return; // tạo symlink tới file cần quyền riêng trên Windows
            }

            HistoryChat window = Window();
            await Say(window, "cau giu lai");
            string target = Path.Combine(_temp.Path, "noi-khac.txt");
            File.WriteAllText(target, "x");
            File.CreateSymbolicLink(PathOf(_a) + ".hong", target);

            ClearProject(window);

            Assert.True(File.Exists(PathOf(_a)));
            Assert.Contains(window.Chat.Messages, m => m.Text == ChatTexts.HistoryDeleteLinked);
#else
            await Task.CompletedTask;
#endif
        }
    }
}
