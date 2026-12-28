using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>Thử phá phần sửa "dùng lại cuộc kẹt không thay lịch sử của file khác khi khách chưa gõ".</summary>
    public sealed partial class LichSu2Tests
    {
        private static readonly ProjectIdentity Other = Docs.File("doc:3", @"C:\Du an\Nha C.rvt", "6f1c2a3b-0000-4000-8000-0000000000ee");

        private void BothKept()
        {
            Assert.Contains("third1", OnDisk(_b));
            Assert.Contains("new1", OnDisk(_b));
            Assert.Equal(ThirdGuid, RecordOnDisk(_b).CreationGuid);
        }

        /// <summary>Lần thử lại của cuộc kẹt khác (file còn bận) đứng đầu hàng nên cuộc này được dùng lại muộn, chưa được cất.</summary>
        [Fact]
        public async Task LateRevive_BehindAnotherBusyStuckConversation_KeepsBoth()
        {
            await SeedAsync(_a, "a", 1);
            await SeedAsync(_b, "old", 1);
            var rig = new Rig(_temp.Path);
            using (Hold(_a))
            {
                rig.Go(_a);
                await rig.SayAsync("kA");
                rig.Close("doc:1");
                using (Hold(_b))
                {
                    rig.Go(Copied("doc:5"));
                    await rig.SayAsync("new1");
                    rig.Close("doc:5");
                    rig.Go(Docs.File("doc:4", @"C:\Du an\Nha D.rvt")); // xoay hàng: cuộc của file A lên đầu
                }

                var other = new Rig(_temp.Path);
                other.Go(Copied("doc:9", ThirdGuid));
                await other.SayAsync("third1");
                other.History.Flush();
                rig.Go(Copied("doc:6"));
                Assert.Equal(new[] { "new1" }, rig.ShownFromUser);
                BothKept();
                rig.History.Flush();
            }

            BothKept();
        }

        private async Task<Rig> ReopenedOntoNewerAsync()
        {
            Rig rig = await StuckThenAnotherWindowWritesAsync();
            using (Hold(_b))
            {
                rig.Go(Copied("doc:6"));
            }

            return rig;
        }

        [Fact]
        public async Task Reopened_TurningHistoryOffAndOn_KeepsBoth()
        {
            Rig rig = await ReopenedOntoNewerAsync();
            rig.History.ToggleEnabledCommand.Execute(null);
            rig.Queue.Pump();
            rig.History.ToggleEnabledCommand.Execute(null);
            rig.Queue.Pump();
            rig.History.Flush();

            BothKept();
        }

        [Fact]
        public async Task Reopened_SavedUnderAnotherName_LeavesTheNewerHistory_AndCarriesTheStuckOne()
        {
            Rig rig = await ReopenedOntoNewerAsync();
            rig.History.DocumentIdentityChanged(Docs.File("doc:6", @"C:\Du an\Nha C.rvt", CopyGuid));
            rig.Queue.Pump();
            rig.History.Flush();

            Assert.Equal(new[] { "third1" }, OnDisk(_b));
            Assert.Equal(new[] { "new1" }, OnDisk(Other));
        }

        [Fact]
        public async Task Reopened_NewConversationWithoutTyping_KeepsBoth()
        {
            Rig rig = await ReopenedOntoNewerAsync();
            rig.New();
            rig.Close("doc:6");
            rig.History.Flush();

            BothKept();
        }

        [Fact]
        public async Task Reopened_DeletingTheStuckConversation_KeepsTheNewerHistory_AndDoesNotBringItBack()
        {
            Rig rig = await ReopenedOntoNewerAsync();
            rig.New(); // cuộc kẹt vào danh sách
            rig.History.Conversations.IsOpen = true;
            rig.History.Conversations.Rows.Single().DeleteCommand.Execute(null);
            rig.Queue.Pump();
            rig.Close("doc:6");
            rig.History.Flush();

            Assert.Equal(new[] { "third1" }, OnDisk(_b));
        }

        /// <summary>Gõ rồi thì theo quy tắc đã chốt: lịch sử là của file đang mở, gồm cả câu kẹt lẫn câu mới.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Reopened_AfterTyping_HasTheStuckAndTheNewMessage(bool busyWhileTyping)
        {
            Rig rig = await ReopenedOntoNewerAsync();
            if (busyWhileTyping)
            {
                using (Hold(_b))
                {
                    await rig.SayAsync("new2");
                }
            }
            else
            {
                await rig.SayAsync("new2");
            }

            Assert.Equal(new[] { "new1", "new2" }, rig.ShownFromUser); // cuộc dùng lại không còn bị coi là đã đóng
            rig.History.Flush();

            Assert.Equal(new[] { "new1", "new2" }, OnDisk(_b));
            Assert.Equal(CopyGuid, RecordOnDisk(_b).CreationGuid);
        }

        /// <summary>Gõ lúc bận rồi đóng file: thành cuộc đã đóng, hàng rào lại giữ lịch sử kia.</summary>
        [Fact]
        public async Task Reopened_TypedWhileBusy_ThenClosed_KeepsEverything()
        {
            Rig rig = await ReopenedOntoNewerAsync();
            using (Hold(_b))
            {
                await rig.SayAsync("new2");
                rig.Close("doc:6");
            }

            rig.History.Flush();

            BothKept();
            Assert.Contains("new2", OnDisk(_b));
        }

        /// <summary>Đóng lại khi còn bận, mở lại lần nữa mà không gõ: vẫn là cuộc "chưa gõ", hàng rào còn nguyên.</summary>
        [Fact]
        public async Task ReopenedTwice_WithoutTyping_KeepsBoth()
        {
            Rig rig = await StuckThenAnotherWindowWritesAsync();
            using (Hold(_b))
            {
                rig.Go(Copied("doc:6"));
                rig.Close("doc:6");
                rig.Go(Copied("doc:7"));
                Assert.Equal(new[] { "new1" }, rig.ShownFromUser);
            }

            rig.History.Flush();

            BothKept();
        }
    }
}
