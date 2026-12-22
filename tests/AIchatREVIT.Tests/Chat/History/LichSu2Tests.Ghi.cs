using System;
using System.IO;
using AIchatREVIT.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>Bớt tuần tự hoá khi ghi: nội dung file giống từng byte như "cắt cho vừa rồi mới dựng JSON", kể cả sát trần 8 MB.</summary>
    public sealed partial class LichSu2Tests
    {
        [Theory]
        [InlineData(-1000, true)]
        [InlineData(-33, true)]
        [InlineData(-32, true)]
        [InlineData(-17, true)]
        [InlineData(-16, true)]
        [InlineData(0, true)]
        [InlineData(1, true)]
        [InlineData(100_000, true)]
        [InlineData(-1000, false)]
        [InlineData(100_000, false)]
        public void WhatIsWritten_IsByteForByte_TheFittedRecord(int overTheCap, bool addedContent)
        {
            var now = new DateTimeOffset(2026, 12, 22, 8, 0, 0, TimeSpan.Zero);
            ChatHistoryRecord Make(int padding)
            {
                var record = new ChatHistoryRecord { CreationGuid = "g", LastOpened = now, FileId = new string('f', 32) };
                record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "a"));
                record.Messages.Add(new ChatHistoryMessage(HistoryRole.Assistant, new string('y', padding)));
                record.Archived.Add(Archived(1, 2, new string('z', 100 * 1024)));
                record.Archived.Add(Archived(2, 2, new string('w', 100 * 1024)));
                return record;
            }

            int size = HistoryLimits.HistoryMaxFileBytes + overTheCap;
            ChatHistoryRecord given = Make(size - ChatHistoryStore.Serialize(Make(0)).Length);
            Assert.Equal(size, ChatHistoryStore.Serialize(given).Length);
            var store = new ChatHistoryStore(_temp.Path, () => now);

            store.Commit(_a.HistoryCode!, "-", given, addedContent);

            Assert.Equal(ChatHistoryStore.Serialize(ChatHistoryStore.Fit(given, addedContent)), File.ReadAllBytes(PathOf(_a)));
        }
    }
}
