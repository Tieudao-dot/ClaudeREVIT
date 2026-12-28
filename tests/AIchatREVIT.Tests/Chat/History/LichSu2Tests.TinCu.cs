using System;
using System.Linq;
using AIchatREVIT.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>Cuộc dài hơn 200 tin: chỉ cắt tin cũ của đúng cuộc đó, không kéo theo trần số cuộc hay cỡ file.</summary>
    public sealed partial class LichSu2Tests
    {
        private static ArchivedConversation Archived(int number, int messages, string text = "t")
        {
            var conversation = new ArchivedConversation(number.ToString("x32"), "c" + number, DateTimeOffset.UtcNow);
            for (int i = 0; i < messages; i++)
            {
                conversation.Messages.Add(new ChatHistoryMessage(HistoryRole.User, text + i));
            }

            return conversation;
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ALongConversation_LosesOnlyItsOwnOldestMessages(bool active)
        {
            const int over = HistoryLimits.HistoryMaxMessages + 3;
            var record = new ChatHistoryRecord { CreationGuid = "g", LastOpened = DateTimeOffset.UtcNow };
            for (int i = 0; i < (active ? over : 1); i++)
            {
                record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "a" + i));
            }

            record.Archived.Add(Archived(1, active ? 2 : over));
            // Phần còn lại của file đã quá 8 MB (đọc được tới 16 MB): khách chưa thêm gì thì không cắt theo cỡ.
            string big = new string('x', 500 * 1024);
            for (int i = 2; i <= 25; i++)
            {
                record.Archived.Add(Archived(i, 1, big));
            }

            ChatHistoryRecord fitted = ChatHistoryStore.Fit(record, addedContent: false);

            Assert.Equal(25, fitted.Archived.Count);
            ChatHistoryMessage first = active ? fitted.Messages[0] : fitted.Archived[0].Messages[0];
            Assert.Equal(active ? "a3" : "t3", first.Text);
            Assert.Equal(HistoryLimits.HistoryMaxMessages, active ? fitted.Messages.Count : fitted.Archived[0].Messages.Count);
            Assert.Equal(active ? 2 : 1, active ? fitted.Archived[0].Messages.Count : fitted.Messages.Count);
            Assert.Equal(over, active ? record.Messages.Count : record.Archived[0].Messages.Count); // bản gốc không đổi
        }
    }
}
