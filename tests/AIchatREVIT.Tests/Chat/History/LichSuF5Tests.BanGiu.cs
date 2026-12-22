using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Tests.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>
    /// Lỗi F5 (26.12.4), phần S2: lịch sử sắp bị mã tạo file khác thay hay xoá thì giữ một bản <c>.json.hong</c> trước. Chỉ giữ,
    /// không hiện, không gộp; các nút xoá xoá luôn.
    /// </summary>
    public sealed partial class LichSuF5Tests : IDisposable
    {
        private const string Old = "6f1c2a3b-0000-4000-8000-0000000000a0";
        private const string New = "6f1c2a3b-0000-4000-8000-0000000000a1";
        private const string Third = "6f1c2a3b-0000-4000-8000-0000000000a2";
        private const string Fourth = "6f1c2a3b-0000-4000-8000-0000000000a3";
        private const string FilePath = @"C:\Du an\Nha A.rvt";

        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        private static ProjectIdentity Doc(string guid, string runtimeKey = "doc:1") => Docs.File(runtimeKey, FilePath, guid);

        private ChatHistoryStore Store => new ChatHistoryStore(_temp.Path);

        private string Json => Store.PathOf(Doc(Old).HistoryCode!);

        private string Kept => Store.DamagedPathOf(Doc(Old).HistoryCode!);

        /// <summary>Lần ghi hụt thêm một tin báo: dùng hàng đợi như luồng giao diện thật.</summary>
        private readonly QueuedUiDispatcher _queue = new QueuedUiDispatcher();

        private HistoryChat Window() => new HistoryChat(_temp.Path, dispatcher: _queue);

        private async Task Say(HistoryChat window, string text)
        {
            window.Chat.InputText = text;
            window.Chat.Send();
            await window.Chat.CurrentTurn;
            _queue.Pump();
        }

        private static void Go(HistoryChat window, ProjectIdentity identity)
        {
            window.History.ActivateDocument(identity);
        }

        /// <summary>Một phiên Revit: mở file mang mã <paramref name="guid"/>, gõ các câu, đóng Revit.</summary>
        private async Task<HistoryChat> Session(string guid, params string[] texts)
        {
            var window = new HistoryChat(_temp.Path);
            Go(window, Doc(guid));
            foreach (string text in texts)
            {
                await window.SayAsync(text);
            }

            window.History.Flush();
            return window;
        }

        private static string Read(string path) => File.ReadAllText(path);

        private static bool Has(string path, string text) => File.Exists(path) && Read(path).Contains("\"" + text + "\"");

        [Fact]
        public async Task ReopenedWithAnotherCreationCode_StaysBlank_AndTheOldHistoryIsKeptAfterChatting()
        {
            await Session(Old, "cau cu");

            HistoryChat reopened = await Session(New);
            Assert.DoesNotContain(reopened.Chat.Messages, m => m.Text.Contains("cau cu"));
            await reopened.SayAsync("cau moi");
            reopened.History.Flush();

            Assert.True(Has(Json, "cau moi"));
            Assert.False(Has(Json, "cau cu"));
            Assert.True(Has(Kept, "cau cu"), "bản giữ phải còn câu cũ");
            Assert.Contains(Old, Read(Kept));
            HistoryChat again = await Session(New);
            Assert.DoesNotContain(again.Chat.Messages, m => m.Text.Contains("cau cu")); // chỉ giữ, không hiện
            Assert.True(Has(Kept, "cau cu"));
        }

        [Fact]
        public async Task OpenedWithAnotherCreationCodeAndNotTyped_ChangesNothing()
        {
            await Session(Old, "cau cu");
            byte[] before = File.ReadAllBytes(Json);

            await Session(New);

            Assert.Equal(before, File.ReadAllBytes(Json));
            Assert.False(File.Exists(Kept));
        }

        [Fact]
        public async Task TheSameFile_NeverMakesACopy()
        {
            await Session(Old, "cau 1");
            await Session(Old, "cau 2");

            Assert.False(File.Exists(Kept));
        }

        [Fact]
        public async Task WhileTheCopyCannotBeMade_TheOldHistoryIsNotOverwritten_AndItIsRetried()
        {
            await Session(Old, "cau cu");
            byte[] before = File.ReadAllBytes(Json);
            Directory.CreateDirectory(Kept); // chỗ giữ bị chiếm: không chép được

            HistoryChat window = Window();
            Go(window, Doc(New));
            await Say(window, "cau moi");
            window.History.Flush();

            Assert.Equal(before, File.ReadAllBytes(Json));
            Assert.Contains(window.Chat.Messages, m => m.Text == ChatTexts.HistorySaveFailed);
            Directory.Delete(Kept);
            window.History.Flush();
            Assert.True(Has(Json, "cau moi"));
            Assert.True(Has(Kept, "cau cu"));
        }

        [Fact]
        public async Task SaveAsOverAnotherFilesHistory_WhichIsMergedInFull_NeedsNoCopy()
        {
            var other = new HistoryChat(_temp.Path);
            Go(other, Doc(Old));
            await other.SayAsync("cau cua file bi de");
            other.History.Flush();
            var window = new HistoryChat(_temp.Path);
            Go(window, Docs.File("doc:2", @"C:\Du an\Nha B.rvt", New));
            await window.SayAsync("cau b");

            window.History.DocumentIdentityChanged(Doc(New, "doc:2"));

            Assert.True(Has(Json, "cau cua file bi de"));
            Assert.True(Has(Json, "cau b"));
            Assert.False(File.Exists(Kept));
        }

        [Theory]
        [InlineData("project")]
        [InlineData("all")]
        [InlineData("one")]
        public async Task EveryDeleteButton_AlsoRemovesTheKeptCopy(string button)
        {
            await Session(Old, "cau cu");
            var window = new HistoryChat(_temp.Path);
            Go(window, Doc(New));
            await window.SayAsync("cau 1");
            window.Chat.NewConversation();
            await window.SayAsync("cau 2");
            Assert.True(Has(Kept, "cau cu"));

            if (button == "one")
            {
                window.History.Conversations.IsOpen = true;
                window.History.Conversations.Rows.Single(r => !r.IsCurrent).DeleteCommand.Execute(null);
                Assert.False(Has(Json, "cau 1"));
                Assert.True(Has(Json, "cau 2"));
            }
            else
            {
                (button == "all" ? window.History.ClearAllCommand : window.History.ClearProjectCommand).Execute(null);
                Assert.False(File.Exists(Json));
            }

            Assert.False(File.Exists(Kept));
        }

        /// <summary>
        /// Cửa sổ 2 đã đọc lịch sử; khách xoá ở cửa sổ 1; sau đó hai file khác lần lượt ghi ở đường dẫn (sinh bản giữ): cửa sổ 2 vẫn
        /// phải biết là đã bị xoá, không ghi lại.
        /// </summary>
        [Fact]
        public async Task ACopyMadeAfterADelete_DoesNotBringTheDeletedHistoryBackFromTheOtherWindow()
        {
            await Session(Old, "cau da xoa");
            HistoryChat second = Window();
            Go(second, Doc(Old));
            HistoryChat first = Window();
            Go(first, Doc(Old));
            first.History.ClearProjectCommand.Execute(null);
            await Session(Third, "cau file ba");
            await Session(Fourth, "cau file bon");
            Assert.True(Has(Kept, "cau file ba"));

            second.History.Flush();

            Assert.False(Has(Json, "cau da xoa"), "nội dung đã xoá sống lại");
            Assert.False(Has(Kept, "cau da xoa"), "nội dung đã xoá nằm trong bản giữ");
        }

        /// <summary>Tắt ngang lúc lịch sử bận rồi file khác chép đè (hạt 726089, 729876): bản cũ còn trong bản giữ.</summary>
        [Fact]
        public async Task AnotherFileCopiedOverWhileTheHistoryIsBusy_KeepsTheOldOne()
        {
            await Session(Old, "cau cu");
            HistoryChat window = Window();
            using (new FileStream(Json, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Go(window, Doc(New));
                await Say(window, "cau moi");
            }

            window.History.Flush();

            Assert.True(Has(Json, "cau moi") || Has(Kept, "cau moi"));
            Assert.True(Has(Json, "cau cu") || Has(Kept, "cau cu"));
        }
    }
}
