using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>H4 và cuộc trống mở trên lịch sử "của file khác" (hạt 29825, 8996).</summary>
    public sealed partial class LichSu2Tests
    {
        private const string CopyGuid = "6f1c2a3b-0000-4000-8000-0000000000cc";
        private const string ThirdGuid = "6f1c2a3b-0000-4000-8000-0000000000dd";

        /// <summary>File khác chép đè lên đường dẫn của Nhà B.</summary>
        private static ProjectIdentity Copied(string runtimeKey, string guid = CopyGuid) => Docs.File(runtimeKey, @"C:\Du an\Nha B.rvt", guid);

        private FileStream Hold(ProjectIdentity identity) => new FileStream(PathOf(identity), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        private ChatHistoryRecord RecordOnDisk(ProjectIdentity identity) => Store.Load(identity.HistoryCode!, null).Record!;

        /// <summary>Mở file chép đè lúc lịch sử ở đó bận, gõ một tin, đóng file: cuộc chưa lưu được.</summary>
        private async Task<Rig> StuckAsync()
        {
            await SeedAsync(_b, "old", 1);
            var rig = new Rig(_temp.Path);
            using (Hold(_b))
            {
                rig.Go(Copied("doc:5"));
                await rig.SayAsync("new1");
                rig.Close("doc:5");
            }

            return rig;
        }

        [Fact]
        public async Task NewMessagesSurvive_WhenAFileWithAnotherCreationGuidWasBusy()
        {
            Rig rig = await StuckAsync();
            rig.History.Flush();

            var next = new Rig(_temp.Path);
            next.Go(Copied("doc:7"));
            Assert.Equal(new[] { "new1" }, next.ShownFromUser); // lịch sử của file bị chép đè không hiện cho file mới
            Assert.Equal(0, next.History.ArchivedCount);
            await next.SayAsync("after");
            next.History.Flush();

            Assert.Equal(new[] { "new1", "after" }, OnDisk(_b));
            Assert.Equal(CopyGuid, RecordOnDisk(_b).CreationGuid);
        }

        [Fact]
        public async Task ReopeningTheSameFileInTheSession_UsesTheStuckConversationFirst()
        {
            Rig rig = await StuckAsync();
            rig.Go(Copied("doc:6"));
            Assert.Equal(new[] { "new1" }, rig.ShownFromUser);
            Assert.Equal(0, rig.History.ArchivedCount);
            rig.History.Flush();

            var next = new Rig(_temp.Path);
            next.Go(Copied("doc:7"));
            Assert.Equal(new[] { "new1" }, next.ShownFromUser);
            Assert.Equal(CopyGuid, RecordOnDisk(_b).CreationGuid);
        }

        [Fact]
        public async Task ReopeningTheSameFile_WithItsOwnOldHistory_KeepsBoth()
        {
            await SeedAsync(_b, "old", 1);
            var rig = new Rig(_temp.Path);
            using (Hold(_b))
            {
                rig.Go(_b);
                await rig.SayAsync("new1");
                rig.Close("doc:2");
            }

            rig.Go(Docs.File("doc:6", @"C:\Du an\Nha B.rvt", _b.CreationGuid));
            Assert.Equal(new[] { "new1" }, rig.ShownFromUser);
            rig.History.Flush();

            Assert.Equal(new[] { "new1", "old1" }, OnDisk(_b));
        }

        [Fact]
        public async Task AStuckConversation_NeverRelabelsTheHistoryOfAFileSeenAfterIt()
        {
            Rig rig = await StuckAsync();
            rig.Go(Copied("doc:6", ThirdGuid));
            await rig.SayAsync("third1");
            rig.Close("doc:6");
            rig.History.Flush();

            Assert.Equal(ThirdGuid, RecordOnDisk(_b).CreationGuid);
            Assert.Contains("third1", OnDisk(_b));
        }

        [Fact]
        public async Task AStuckConversation_NeverRelabelsAHistoryAnotherWindowWroteLater()
        {
            Rig rig = await StuckAsync();
            var store = new ChatHistoryStore(_temp.Path);
            var record = new ChatHistoryRecord { CreationGuid = ThirdGuid, LastOpened = DateTimeOffset.UtcNow.AddMinutes(5) };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "third1"));
            File.WriteAllBytes(store.PathOf(_b.HistoryCode!), ChatHistoryStore.Serialize(record));
            rig.History.Flush();

            Assert.Equal(ThirdGuid, RecordOnDisk(_b).CreationGuid);
            Assert.Contains("third1", OnDisk(_b));
        }

        /// <summary>
        /// Hạt 921 (hai cửa sổ): cuộc đã ghi được file lịch sử rồi mới bị file khác thay chỗ thì file kia đến sau nó, không được đổi
        /// mã tạo file của lịch sử đó, kể cả khi đồng hồ không nhúc nhích.
        /// </summary>
        [Fact]
        public async Task AStuckConversation_ThatHadWrittenTheHistory_NeverTakesOverTheFileThatReplacedIt()
        {
            var now = DateTimeOffset.UtcNow;
            var rig = new Rig(_temp.Path, clock: () => now);
            rig.Go(Copied("doc:5"));
            await rig.SayAsync("new1");
            using (Hold(_b))
            {
                await rig.SayAsync("new2");
                rig.Close("doc:5");
            }

            var record = new ChatHistoryRecord { CreationGuid = ThirdGuid, LastOpened = now };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "third1"));
            File.WriteAllBytes(PathOf(_b), ChatHistoryStore.Serialize(record));
            rig.History.Flush();

            Assert.Equal(ThirdGuid, RecordOnDisk(_b).CreationGuid);
            Assert.Contains("third1", OnDisk(_b));
            Assert.Contains("new2", OnDisk(_b));
        }

        /// <summary>
        /// Hạt 2013 (hai cửa sổ): cửa sổ kia Save As đè lên rồi gộp trong lúc cuộc này đang kẹt thì file đó không còn là của file bị
        /// chép đè nữa: không thay, kể cả khi đồng hồ không nhúc nhích.
        /// </summary>
        [Fact]
        public async Task AStuckConversation_NeverReplacesAHistoryWrittenWhileItWasStuck_EvenWithAFrozenClock()
        {
            var now = DateTimeOffset.UtcNow;
            await SeedAsync(_b, "old", 1);
            var rig = new Rig(_temp.Path, clock: () => now);
            using (Hold(_b))
            {
                rig.Go(Copied("doc:5"));
                await rig.SayAsync("new1");
                rig.Close("doc:5");
            }

            var record = new ChatHistoryRecord { CreationGuid = ThirdGuid, LastOpened = now };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "third1"));
            File.WriteAllBytes(PathOf(_b), ChatHistoryStore.Serialize(record));
            File.SetLastWriteTimeUtc(PathOf(_b), DateTime.UtcNow.AddSeconds(2)); // ghi sau lúc cuộc kia đọc hụt
            rig.History.Flush();

            Assert.Equal(ThirdGuid, RecordOnDisk(_b).CreationGuid);
            Assert.Contains("third1", OnDisk(_b));
        }

        [Theory]
        [InlineData("close")]
        [InlineData("switch")]
        [InlineData("flush")]
        [InlineData("new")]
        public async Task AnEmptyConversation_NeverDeletesOrReplacesAHistoryItDidNotShow(string leave)
        {
            await SeedAsync(_b, "old", 2);
            byte[] before = File.ReadAllBytes(PathOf(_b));
            var rig = new Rig(_temp.Path);
            rig.Go(Copied("doc:5"));
            Assert.Empty(rig.ShownFromUser);

            if (leave == "switch")
            {
                rig.Go(_a);
                rig.Go(Copied("doc:5"));
            }
            else if (leave == "new")
            {
                rig.New();
            }

            if (leave == "flush")
            {
                rig.History.Flush();
            }
            else
            {
                rig.Close("doc:5");
            }

            Assert.True(File.Exists(PathOf(_b)));
            Assert.Equal(before, File.ReadAllBytes(PathOf(_b)));
        }

        /// <summary>Hành vi giữ nguyên: khách chat ở file chép đè thì lịch sử của file đó bắt đầu lại, lịch sử cũ không hiện.</summary>
        [Fact]
        public async Task ChattingInTheCopiedFile_StartsItsOwnHistory()
        {
            await SeedAsync(_b, "old", 2);
            var rig = new Rig(_temp.Path);
            rig.Go(Copied("doc:5"));
            await rig.SayAsync("new1");
            rig.Close("doc:5");

            Assert.Equal(new[] { "new1" }, OnDisk(_b));
        }
    }
}
