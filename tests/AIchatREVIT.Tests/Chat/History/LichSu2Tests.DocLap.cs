using System;
using System.IO;
using System.Linq;
using AIchatREVIT.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>
    /// Test độc lập đợt 2: các hàng rào của việc "thay lịch sử file bị chép đè" (bỏ hàng rào nào thì bài tương ứng đỏ), và thẻ "Cuộc
    /// mới" khi khung chat sang một file chưa lưu khác.
    /// </summary>
    public sealed partial class LichSu2Tests
    {
        /// <summary>Lịch sử của Nhà B (file cũ) bận, cuộc chưa lưu được thì không được thay nó.</summary>
        private void AssertOldHistoryKept()
        {
            Assert.Equal(_b.CreationGuid, RecordOnDisk(_b).CreationGuid);
            Assert.Contains("old1", OnDisk(_b));
        }

        [Fact]
        public async System.Threading.Tasks.Task AStuckConversation_OfAFileWithoutACreationGuid_NeverReplacesAHistory()
        {
            await SeedAsync(_b, "old", 1);
            var rig = new Rig(_temp.Path);
            using (Hold(_b))
            {
                rig.Go(Docs.File("doc:5", @"C:\Du an\Nha B.rvt", null)); // Revit không cho đọc mã tạo file
                await rig.SayAsync("new1");
                rig.Close("doc:5");
            }

            rig.History.Flush();

            Assert.Contains("old1", OnDisk(_b)); // không biết file nào thì giữ cả hai
            Assert.Contains("new1", OnDisk(_b));
        }

        [Fact]
        public async System.Threading.Tasks.Task AStuckConversation_NeverReplaces_AfterAnotherFileWasOpenedThere_EvenIfThatOneWroteNothing()
        {
            Rig rig = await StuckAsync();
            using (Hold(_b))
            {
                rig.Go(Copied("doc:6", ThirdGuid));
                rig.Close("doc:6");
            }

            rig.History.Flush();

            AssertOldHistoryKept();
        }

        [Fact]
        public async System.Threading.Tasks.Task AStuckConversation_NeverReplaces_AfterAnotherProjectWasSavedOverThatPath()
        {
            Rig rig = await StuckAsync();
            using (Hold(_b))
            {
                rig.Go(Docs.File("doc:6", @"C:\Du an\Nha A.rvt", ThirdGuid));
                rig.History.DocumentIdentityChanged(Copied("doc:6", ThirdGuid)); // chỉ biết file mới qua Save As
                rig.Queue.Pump();
                rig.Close("doc:6");
            }

            rig.History.Flush();

            AssertOldHistoryKept();
        }

        /// <summary>Giờ để so là giờ của lần đọc hụt ĐẦU: lần thử lại vẫn hụt không được lấy giờ mới.</summary>
        [Fact]
        public async System.Threading.Tasks.Task AStuckConversation_ComparesWithItsFirstMiss_NotALaterRetry()
        {
            Rig rig = await StuckAsync();
            var record = new ChatHistoryRecord { CreationGuid = ThirdGuid, LastOpened = DateTimeOffset.UtcNow };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "third1"));
            File.WriteAllBytes(PathOf(_b), ChatHistoryStore.Serialize(record)); // cửa sổ khác ghi
            File.SetLastWriteTimeUtc(PathOf(_b), DateTime.UtcNow.AddSeconds(2));
            using (Hold(_b))
            {
                rig.History.Flush();
            }

            rig.History.Flush();

            Assert.Equal(ThirdGuid, RecordOnDisk(_b).CreationGuid);
            Assert.Contains("third1", OnDisk(_b));
            Assert.Contains("new1", OnDisk(_b));
        }

        [Fact]
        public async System.Threading.Tasks.Task TheNewConversationCard_DoesNothing_WhenTheChatMovedBetweenTwoUnsavedFiles()
        {
            var prompts = new WhileAsking();
            var rig = new Rig(_temp.Path, prompts);
            rig.Go(Docs.Unsaved("doc:6"));
            await rig.SayAsync("cua file kia");
            rig.Go(Docs.Unsaved("doc:5"));
            Start(rig, "a1");
            rig.Go(Docs.Unsaved("doc:6")); // chờ lượt xong mới đổi
            prompts.Meanwhile = () => Finish(rig);
            Press(rig);

            Assert.Equal(1, prompts.Asked);
            Assert.Equal(new[] { "cua file kia" }, rig.ShownFromUser); // hai file chưa lưu đều không có mã lịch sử
            Assert.Equal(0, rig.History.ArchivedCount);
        }

        /// <summary>Như bài "xoá lại file đã bị xoá" nhưng bằng nút xoá một cuộc: nội dung đã xoá ở cửa sổ kia không quay lại dưới tên mới.</summary>
        [Fact]
        public async System.Threading.Tasks.Task DeletingOneConversationOfAnAlreadyDeletedHistory_DoesNotBringItBackUnderTheNewName()
        {
            await SeedAsync(_b, "b", 1);
            await SeedAsync(_a, "cu", 2);
            var rig = new Rig(_temp.Path);
            rig.Go(_a);
            await rig.SayAsync("bi mat");
            var other = new Rig(_temp.Path);
            other.Go(_a);
            ProjectIdentity again = Docs.File("doc:8", @"C:\Du an\Nha A.rvt", _a.CreationGuid);
            using (Hold(_b))
            {
                rig.History.DocumentIdentityChanged(Docs.File("doc:1", @"C:\Du an\Nha B.rvt", _a.CreationGuid));
                rig.Queue.Pump();
                rig.Go(again);
            }

            other.History.ClearAllCommand.Execute(null);
            other.Queue.Pump();
            rig.History.Conversations.IsOpen = true;
            rig.History.Conversations.Rows.First(r => !r.IsCurrent).DeleteCommand.Execute(null);
            rig.Queue.Pump();
            rig.History.Flush();

            Assert.False(File.Exists(PathOf(_b)) && File.ReadAllText(PathOf(_b)).Contains("bi mat"));
        }

        /// <summary>Gộp mà khách chưa thêm gì vẫn không được ghi file quá cỡ còn đọc được (lần sau sẽ bị coi là hỏng).</summary>
        [Fact]
        public void AMergeTooBigToReadBack_IsStillCut_EvenWhenTheCustomerAddedNothing()
        {
            var record = new ChatHistoryRecord { CreationGuid = "g", LastOpened = DateTimeOffset.UtcNow, FileId = new string('f', 32) };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "a"));
            for (int i = 1; i <= 34; i++)
            {
                record.Archived.Add(Archived(i, 1, new string('z', 500 * 1024)));
            }

            var store = new ChatHistoryStore(_temp.Path);
            store.Commit(_a.HistoryCode!, "-", record, addedContent: false);

            Assert.True(new FileInfo(PathOf(_a)).Length <= HistoryLimits.HistoryMaxFileBytes);
            Assert.Equal(HistoryLoadStatus.Loaded, store.Load(_a.HistoryCode!, "g").Status);
        }

        /// <summary>Đường ghi (không chỉ hàm cắt): cuộc đã cất quá số tin cũng chỉ còn đúng số tin tối đa trên đĩa.</summary>
        [Fact]
        public void ALongArchivedConversation_IsCutOnDisk()
        {
            var record = new ChatHistoryRecord { CreationGuid = "g", LastOpened = DateTimeOffset.UtcNow };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "a"));
            record.Archived.Add(Archived(1, HistoryLimits.HistoryMaxMessages + 3));
            var store = new ChatHistoryStore(_temp.Path);

            store.Commit(_a.HistoryCode!, "-", record, addedContent: true);

            // Đếm trên đĩa (đọc lại qua Load thì lúc đọc đã cắt).
            Assert.Equal(HistoryLimits.HistoryMaxMessages + 1, File.ReadAllText(PathOf(_a)).Split(new[] { "\"text\":" }, StringSplitOptions.None).Length - 1);
        }
    }
}
