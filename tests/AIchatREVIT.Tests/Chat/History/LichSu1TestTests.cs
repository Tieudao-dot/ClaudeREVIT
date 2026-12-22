using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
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
    }
}
