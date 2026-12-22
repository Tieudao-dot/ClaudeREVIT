using System;
using System.IO;
using System.Linq;
using System.Text;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Device;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>Thư mục lịch sử (đợt N7): đọc / ghi, cắt tin cũ, cắt theo dung lượng, xoá theo ngày, file hỏng, lối tắt.</summary>
    public sealed class ChatHistoryStoreTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();
        private DateTimeOffset _now = new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero);

        public void Dispose() => _temp.Dispose();

        private ChatHistoryStore Store() => new ChatHistoryStore(_temp.Path, () => _now);

        private static string CodeOf(string path) => Docs.File("doc:1", path).HistoryCode!;

        private static ChatHistoryRecord Record(int messages, string? creation = null)
        {
            var record = new ChatHistoryRecord { CreationGuid = creation, SessionId = "phien-1", SessionCode = "ma", SessionAt = DateTimeOffset.UtcNow };
            for (int i = 1; i <= messages; i++)
            {
                record.Messages.Add(new ChatHistoryMessage(i % 2 == 1 ? HistoryRole.User : HistoryRole.Assistant, "tin " + i));
            }

            return record;
        }

        [Fact]
        public void SaveThenLoad_RoundTrips_AndFileHasNoProjectNameOrPath()
        {
            ChatHistoryStore store = Store();
            string code = CodeOf(@"C:\Du an\Benh vien.rvt");
            ChatHistoryRecord record = Record(3, "6f1c2a3b-0000-4000-8000-00000000000a");
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.System, "Lỗi: \"ngoặc\"\nxuống dòng", isError: true));

            Assert.True(store.Save(code, record));
            Assert.False(store.Save(code, record));

            HistoryLoadResult result = store.Load(code, "6F1C2A3B-0000-4000-8000-00000000000A");
            Assert.Equal(HistoryLoadStatus.Loaded, result.Status);
            ChatHistoryRecord loaded = result.Record!;
            Assert.Equal(4, loaded.Messages.Count);
            Assert.Equal("Lỗi: \"ngoặc\"\nxuống dòng", loaded.Messages[3].Text);
            Assert.True(loaded.Messages[3].IsError);
            Assert.Equal(HistoryRole.System, loaded.Messages[3].Role);
            Assert.Equal("phien-1", loaded.SessionId);
            Assert.Equal("ma", loaded.SessionCode);
            Assert.Equal(_now, loaded.LastOpened);

            string file = Path.Combine(_temp.Path, "history", code + ".json");
            Assert.True(File.Exists(file));
            string text = File.ReadAllText(file, Encoding.UTF8);
            Assert.DoesNotContain("Benh vien", text);
            Assert.DoesNotContain("Du an", text);
            Assert.Empty(Directory.GetFiles(Path.Combine(_temp.Path, "history"), "*.tmp"));
        }

        [Fact]
        public void Save_KeepsOnlyTheNewestMessages()
        {
            ChatHistoryStore store = Store();
            string code = CodeOf(@"C:\a.rvt");
            store.Save(code, Record(HistoryLimits.HistoryMaxMessages + 37));

            ChatHistoryRecord loaded = store.Load(code, null).Record!;
            Assert.Equal(HistoryLimits.HistoryMaxMessages, loaded.Messages.Count);
            Assert.Equal("tin 38", loaded.Messages[0].Text);
            Assert.Equal("tin " + (HistoryLimits.HistoryMaxMessages + 37), loaded.Messages.Last().Text);
        }

        [Fact]
        public void Save_DropsOldestMessages_ToStayUnderTheSizeLimit()
        {
            ChatHistoryStore store = Store();
            string code = CodeOf(@"C:\a.rvt");
            var record = new ChatHistoryRecord();
            string big = new string('ệ', 100_000); // 300 KB mỗi tin khi ghi UTF-8
            for (int i = 0; i < 40; i++) // 40 x 300 KB = 12 MB, trên giới hạn 8 MB
            {
                record.Messages.Add(new ChatHistoryMessage(HistoryRole.Assistant, i.ToString() + big));
            }

            store.Save(code, record);

            Assert.True(new FileInfo(store.PathOf(code)).Length <= HistoryLimits.HistoryMaxFileBytes);
            ChatHistoryRecord loaded = store.Load(code, null).Record!;
            Assert.InRange(loaded.Messages.Count, 1, 39);
            Assert.StartsWith("39", loaded.Messages.Last().Text);
        }

        [Fact]
        public void Save_TruncatesASingleHugeMessage()
        {
            ChatHistoryStore store = Store();
            string code = CodeOf(@"C:\a.rvt");
            var record = new ChatHistoryRecord();
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, new string('\u0001', HistoryLimits.HistoryMaxFileBytes)));

            store.Save(code, record);

            Assert.True(new FileInfo(store.PathOf(code)).Length <= HistoryLimits.HistoryMaxFileBytes);
            ChatHistoryMessage only = Assert.Single(store.Load(code, null).Record!.Messages);
            Assert.EndsWith("[…]", only.Text);
        }

        [Fact]
        public void SavingNoMessages_DeletesTheFile()
        {
            ChatHistoryStore store = Store();
            string code = CodeOf(@"C:\a.rvt");
            store.Save(code, Record(2));
            store.Save(code, new ChatHistoryRecord());
            Assert.False(File.Exists(store.PathOf(code)));
            Assert.Equal(HistoryLoadStatus.NotFound, store.Load(code, null).Status);
        }

        [Fact]
        public void HistoryNotOpenedForTooLong_IsDeletedOnLoad_AndOnPrune()
        {
            ChatHistoryStore store = Store();
            string a = CodeOf(@"C:\a.rvt");
            string b = CodeOf(@"C:\b.rvt");
            store.Save(a, Record(2));
            store.Save(b, Record(2));
            File.SetLastWriteTimeUtc(store.PathOf(b), _now.UtcDateTime.AddDays(-(HistoryLimits.HistoryKeepDays + 1)));

            _now = _now.AddDays(HistoryLimits.HistoryKeepDays + 1);
            Assert.Equal(HistoryLoadStatus.Expired, store.Load(a, null).Status);
            Assert.False(File.Exists(store.PathOf(a)));

            Assert.Equal(1, store.Prune());
            Assert.False(File.Exists(store.PathOf(b)));
        }

        [Fact]
        public void Prune_KeepsOnlyTheMostRecentlyUsedProjects()
        {
            ChatHistoryStore store = Store();
            int count = HistoryLimits.HistoryMaxProjects + 3;
            for (int i = 0; i < count; i++)
            {
                string code = CodeOf(@"C:\du-an-" + i + ".rvt");
                store.Save(code, Record(1));
                File.SetLastWriteTimeUtc(store.PathOf(code), _now.UtcDateTime.AddMinutes(-count + i));
            }

            Assert.Equal(3, store.Prune());
            for (int i = 0; i < count; i++)
            {
                Assert.Equal(i >= 3, File.Exists(store.PathOf(CodeOf(@"C:\du-an-" + i + ".rvt"))));
            }
        }

        [Theory]
        [InlineData("{ không phải json")]
        [InlineData("{\"format\":1,\"messages\":[]}")]
        [InlineData("{\"format\":1,\"lastOpened\":\"2026-12-09T08:00:00Z\",\"messages\":[{\"role\":\"admin\",\"text\":\"x\"}]}")]
        [InlineData("{\"format\":1,\"lastOpened\":\"2026-12-09T08:00:00Z\",\"messages\":[{\"role\":\"user\"}]}")]
        [InlineData("[]")]
        public void BrokenFile_IsUnreadable_NotAnException(string content)
        {
            ChatHistoryStore store = Store();
            string code = CodeOf(@"C:\a.rvt");
            Directory.CreateDirectory(store.Directory);
            File.WriteAllText(store.PathOf(code), content);

            Assert.Equal(HistoryLoadStatus.Unreadable, store.Load(code, null).Status);

            // Lần lưu sau ghi đè.
            store.Save(code, Record(1));
            Assert.Equal(HistoryLoadStatus.Loaded, store.Load(code, null).Status);
        }

        [Fact]
        public void OversizedFile_IsNotRead()
        {
            ChatHistoryStore store = Store();
            string code = CodeOf(@"C:\a.rvt");
            Directory.CreateDirectory(store.Directory);
            using (FileStream stream = File.Create(store.PathOf(code)))
            {
                stream.SetLength(HistoryLimits.MaxReadBytes + 1);
            }

            Assert.Equal(HistoryLoadStatus.Unreadable, store.Load(code, null).Status);
        }

        [Fact]
        public void SamePathButOtherCreationGuid_IsAnotherFile()
        {
            ChatHistoryStore store = Store();
            string code = CodeOf(@"C:\a.rvt");
            store.Save(code, Record(2, "6f1c2a3b-0000-4000-8000-00000000000a"));

            Assert.Equal(HistoryLoadStatus.OtherFile, store.Load(code, "6f1c2a3b-0000-4000-8000-00000000000b").Status);
            Assert.Equal(HistoryLoadStatus.Loaded, store.Load(code, null).Status);
        }

        [Fact]
        public void DeleteAll_RemovesOnlyHistoryFiles()
        {
            ChatHistoryStore store = Store();
            store.Save(CodeOf(@"C:\a.rvt"), Record(1));
            store.Save(CodeOf(@"C:\b.rvt"), Record(1));
            string stranger = Path.Combine(store.Directory, "ghi-chu-cua-toi.txt");
            File.WriteAllText(stranger, "giữ lại");

            Assert.Equal(2, store.DeleteAll());
            Assert.True(File.Exists(stranger));
        }

        [Fact]
        public void BadCode_IsRejected()
        {
            ChatHistoryStore store = Store();
            Assert.Throws<ArgumentException>(() => store.Load(@"..\..\settings\first-run", null));
            Assert.Throws<ArgumentException>(() => store.Save("ABC", Record(1)));
        }

        [Fact]
        public void HistoryFolderBehindALink_IsNeitherReadNorWritten()
        {
            // Thư mục history\ là lối tắt (junction trên Windows, symlink trên Linux / Mac) trỏ ra chỗ khác: không đọc, không ghi,
            // không xoá gì ở đích.
            string target = Path.Combine(_temp.Path, "cho-khac");
            Directory.CreateDirectory(target);
            string code = CodeOf(@"C:\a.rvt");
            File.WriteAllText(Path.Combine(target, code + ".json"), "{}");
            AdminSkillLinks.MakeDirectoryLink(Path.Combine(_temp.Path, "history"), target);

            ChatHistoryStore store = Store();
            Assert.Equal(HistoryLoadStatus.Linked, store.Load(code, null).Status);
            Assert.Throws<IOException>(() => store.Save(code, Record(1)));
            Assert.True(Assert.Throws<HistoryDeleteException>(() => store.DeleteAll()).Linked); // chốt 22/12/2026: lối tắt thì báo, không nói đã xoá
            Assert.Equal(0, store.Prune());
            Assert.Equal("{}", File.ReadAllText(Path.Combine(target, code + ".json")));
        }
    }
}
