using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>
    /// Test độc lập đợt 2, mục 1: dùng lại cuộc kẹt không được thay lịch sử của file khác mà người ta ghi sau nó, khi khách chưa gõ gì.
    /// </summary>
    public sealed partial class LichSu2Tests
    {
        /// <summary>Cửa sổ 1: bản chép G kẹt "new1". Cửa sổ 2: ở đường dẫn đó nay là file T, chat "third1", ghi được.</summary>
        private async Task<Rig> StuckThenAnotherWindowWritesAsync()
        {
            Rig rig = await StuckAsync();
            var other = new Rig(_temp.Path);
            other.Go(Copied("doc:9", ThirdGuid));
            await other.SayAsync("third1");
            other.History.Flush();
            Assert.Equal(new[] { "third1" }, OnDisk(_b));
            return rig;
        }

        private static void Leave(Rig rig, string how)
        {
            if (how == "close")
            {
                rig.Close("doc:6");
            }
            else if (how == "switch")
            {
                rig.Go(Docs.File("doc:1", @"C:\Du an\Nha A.rvt"));
            }

            rig.History.Flush(); // đóng Revit
        }

        [Theory]
        [InlineData("flush")]
        [InlineData("close")]
        [InlineData("switch")]
        public async Task OnlyReopeningTheStuckFile_KeepsTheNewerHistoryOfTheOtherFile(string how)
        {
            Rig rig = await StuckThenAnotherWindowWritesAsync();

            rig.Go(Copied("doc:6"));
            Assert.Contains("third1", OnDisk(_b));
            Leave(rig, how);

            Assert.Contains("third1", OnDisk(_b));
            Assert.Contains("new1", OnDisk(_b)); // không mất cả hai
            Assert.Equal(ThirdGuid, RecordOnDisk(_b).CreationGuid);
        }

        [Theory]
        [InlineData("flush")]
        [InlineData("close")]
        [InlineData("switch")]
        public async Task ReopeningWhileTheNewerHistoryIsBusy_NeverReplacesItLater(string how)
        {
            Rig rig = await StuckThenAnotherWindowWritesAsync();

            using (Hold(_b))
            {
                rig.Go(Copied("doc:6"));
                Assert.Equal(new[] { "new1" }, rig.ShownFromUser);
            }

            Leave(rig, how);

            Assert.Contains("third1", OnDisk(_b));
            Assert.Contains("new1", OnDisk(_b));
            Assert.Equal(ThirdGuid, RecordOnDisk(_b).CreationGuid);
        }

        /// <summary>Một cửa sổ, H4: mở lại lúc còn bận rồi nhả ra: lịch sử của file bị chép đè vẫn được thay như cũ.</summary>
        [Fact]
        public async Task ReopeningWhileStillBusy_InOneWindow_StillWritesTheStuckConversationLater()
        {
            Rig rig = await StuckAsync();
            using (Hold(_b))
            {
                rig.Go(Copied("doc:6"));
            }

            rig.History.Flush();

            Assert.Equal(CopyGuid, RecordOnDisk(_b).CreationGuid);
            Assert.Equal(new[] { "new1" }, OnDisk(_b));
        }

        /// <summary>
        /// Khách gõ ở file vừa mở lại: quy tắc đã chốt (file khác chép đè thì lịch sử bắt đầu lại) vẫn như cũ, như ở f0c2f07: "new1" đã
        /// được cất vào lịch sử của file kia nên đi theo nó.
        /// </summary>
        [Fact]
        public async Task ChattingAfterReopening_StartsTheHistoryOfTheFileNowThere()
        {
            Rig rig = await StuckThenAnotherWindowWritesAsync();
            rig.Go(Copied("doc:6"));
            await rig.SayAsync("new2");
            rig.History.Flush();

            Assert.Equal(CopyGuid, RecordOnDisk(_b).CreationGuid);
            Assert.Equal(new[] { "new2" }, OnDisk(_b));
        }

        /// <summary>Thẻ "Cuộc mới" giữ cả mã lịch sử: khung chat vẫn là cuộc đó nhưng file vừa lưu sang tên khác thì không làm gì.</summary>
        [Fact]
        public void TheNewConversationCard_DoesNothing_WhenTheFileWasSavedUnderAnotherName()
        {
            var prompts = new WhileAsking();
            var rig = new Rig(_temp.Path, prompts);
            rig.Go(_a);
            Start(rig, "a1");
            prompts.Meanwhile = () =>
            {
                Finish(rig);
                rig.History.DocumentIdentityChanged(Docs.File("doc:1", @"C:\Du an\Nha B.rvt", _a.CreationGuid));
                rig.Queue.Pump();
            };
            Press(rig);

            Assert.Equal(new[] { "a1" }, rig.ShownFromUser);
            Assert.Equal(0, rig.History.ArchivedCount);
        }
    }
}
