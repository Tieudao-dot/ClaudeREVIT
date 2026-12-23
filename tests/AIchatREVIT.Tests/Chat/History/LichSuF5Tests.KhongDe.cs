using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>
    /// Chốt 23/12/2026 "Không đè": file lịch sử hỏng không đè bản giữ <c>.json.hong</c> còn đọc được (vẫn một bản mỗi file dự án);
    /// file hỏng mới không được cất.
    /// </summary>
    public sealed partial class LichSuF5Tests
    {
        private static readonly string BrokenJson = "{\"format\":1,\"messages\":[{\"role\":\"user\",\"text\":\"do";

        /// <summary>Bản giữ còn đọc được, giờ sửa lùi 10 ngày để thấy được nếu có ai chạm vào.</summary>
        private async Task<(byte[] Bytes, DateTime Written)> AgedCopy()
        {
            await ExistingCopy();
            File.SetLastWriteTimeUtc(Kept, DateTime.UtcNow.AddDays(-10));
            return (File.ReadAllBytes(Kept), File.GetLastWriteTimeUtc(Kept));
        }

        private void AssertUntouched((byte[] Bytes, DateTime Written) copy)
        {
            Assert.Equal(copy.Bytes, File.ReadAllBytes(Kept));
            Assert.Equal(copy.Written, File.GetLastWriteTimeUtc(Kept));
        }

        private void WriteBroken(string kind)
        {
            switch (kind)
            {
                case "junk":
                    WriteJson(BrokenJson);
                    break;
                case "structure":
                    WriteJson("{\"format\":1,\"lastOpened\":\"" + Now + "\"}");
                    break;
                case "bad-message":
                    WriteJson("{\"format\":1,\"lastOpened\":\"" + Now + "\",\"messages\":[" + Message("tool", "cau") + "]}");
                    break;
                case "too-large":
                    WriteJson(new string('x', (int)HistoryLimits.MaxReadBytes + 1));
                    break;
                default:
                    throw new ArgumentException(kind);
            }
        }

        private static bool Shows(HistoryChat window, string text) => window.Chat.Messages.Any(m => m.Text == text);

        [Theory]
        [InlineData("junk")]
        [InlineData("structure")]
        [InlineData("bad-message")]
        [InlineData("too-large")]
        public async Task ABrokenFile_LeavesTheReadableKeptCopyByteForByte_AndChattingStillSaves(string kind)
        {
            (byte[], DateTime) copy = await AgedCopy();
            WriteBroken(kind);

            HistoryChat window = await OpenAndType(New);

            AssertUntouched(copy);
            Assert.True(Shows(window, ChatTexts.HistoryDamagedOlderCopy));
            Assert.False(Shows(window, ChatTexts.HistoryDamaged));
            Assert.False(Shows(window, ChatTexts.HistorySaveFailed));
            Assert.True(Has(Json, "cau sau"));
            Assert.Contains(Store.Load(Code, New).Record!.Messages, m => m.Text == "cau sau");
        }

        [Theory]
        [InlineData("junk")]
        [InlineData("too-large")]
        public async Task ABrokenFile_OpenedAndNotTyped_StaysInPlace(string kind)
        {
            (byte[], DateTime) copy = await AgedCopy();
            WriteBroken(kind);
            long length = new FileInfo(Json).Length;

            await Session(New);

            AssertUntouched(copy);
            Assert.Equal(length, new FileInfo(Json).Length);
        }

        [Theory]
        [InlineData("project")]
        [InlineData("all")]
        public async Task TheDeleteButtons_AlsoRemoveTheBrokenFileLeftInPlace_AndTheKeptCopy(string button)
        {
            await AgedCopy();
            WriteBroken("junk");
            var window = new HistoryChat(_temp.Path);
            Go(window, Doc(New));
            Assert.True(File.Exists(Json));

            (button == "all" ? window.History.ClearAllCommand : window.History.ClearProjectCommand).Execute(null);

            Assert.False(File.Exists(Json));
            Assert.False(File.Exists(Kept));
        }

        [Theory]
        [InlineData("junk")]
        [InlineData("blank")]
        [InlineData("assistant-only")]
        public async Task AKeptCopyWithNothingReadableFromTheCustomer_IsReplacedAsBefore(string kind)
        {
            Directory.CreateDirectory(Store.Directory);
            File.WriteAllText(Kept, kind == "junk" ? "rac" : kind == "blank" ? string.Empty
                : Partly(Old, Message("assistant", "a"), Message("user", "cau khong doc duoc")));
            WriteBroken("junk");

            HistoryChat window = await OpenAndType(New);

            Assert.Equal(BrokenJson, Read(Kept));
            Assert.True(Shows(window, ChatTexts.HistoryDamaged));
            Assert.False(Shows(window, ChatTexts.HistoryDamagedOlderCopy));
        }

        [Theory]
        [InlineData("partly")]
        [InlineData("archived-only")]
        [InlineData("newer")]
        public async Task AKeptCopyPartlyReadable_ArchivedOnly_OrFromANewerAddin_IsNotReplaced(string kind)
        {
            Directory.CreateDirectory(Store.Directory);
            string content = kind == "partly" ? Partly(Old, Message("user", "cau cu"), Message("user", "hong"))
                : kind == "newer" ? "{\"format\":99,\"gi\":\"do\"}"
                : "{\"format\":1,\"lastOpened\":\"" + Now + "\",\"messages\":[],\"archived\":[{\"id\":\"" + Guid.NewGuid().ToString("N")
                    + "\",\"title\":\"t\",\"updated\":\"" + Now + "\",\"messages\":[" + Message("user", "cau cat") + "]}]}";
            File.WriteAllText(Kept, content, new UTF8Encoding(false));
            WriteBroken("junk");

            await OpenAndType(New);

            Assert.Equal(content, Read(Kept));
            Assert.True(Has(Json, "cau sau"));
        }

        [Fact]
        public async Task WhileTheKeptCopyIsHeld_NothingIsOverwritten_AndItIsRetried()
        {
            (byte[], DateTime) copy = await AgedCopy();
            WriteBroken("junk");
            byte[] broken = File.ReadAllBytes(Json);
            HistoryChat window = Window();
            using (new FileStream(Kept, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Go(window, Doc(New));
                await Say(window, "cau luc ban");
                window.History.Flush();

                Assert.Equal(broken, File.ReadAllBytes(Json));
                Assert.True(Shows(window, ChatTexts.HistoryBusy));
            }

            window.History.Flush();

            AssertUntouched(copy);
            Assert.True(Has(Json, "cau luc ban"));
        }

        [Fact]
        public async Task APartlyDamagedFile_KeepsTheReadableCopy_AndStillShowsWhatCanBeRead()
        {
            (byte[], DateTime) copy = await AgedCopy();
            WriteJson(Partly(Old, Message("user", "cau doc duoc"), Message("user", "cau trong phan hong")));

            HistoryChat window = await OpenAndType(Old);

            AssertUntouched(copy);
            Assert.True(Shows(window, "cau doc duoc"));
            Assert.True(Shows(window, ChatTexts.HistoryDamagedOlderCopy));
            Assert.True(Has(Json, "cau doc duoc"));
            Assert.True(Has(Json, "cau sau"));
        }

        /// <summary>
        /// File mã khác, hỏng một phần: lúc đọc không chép đè, nhưng lúc thay thì câu đọc được của file đó (không nằm trong bản mới)
        /// vẫn phải được giữ như trước.
        /// </summary>
        [Fact]
        public async Task ReplacingAnotherFilesPartlyDamagedHistory_StillKeepsItsReadableSentences()
        {
            await ExistingCopy();
            WriteJson(Partly(Third, Message("user", "cau doc duoc cua file kia"), Message("user", "hong")));

            await OpenAndType(Fourth);

            Assert.True(Has(Kept, "cau doc duoc cua file kia"));
            Assert.True(Has(Json, "cau sau"));
        }

        [Fact]
        public async Task ReplacingAnotherFilesPartlyDamagedHistory_WithNothingReadableToLose_KeepsTheReadableCopy()
        {
            (byte[], DateTime) copy = await AgedCopy();
            WriteJson(Partly(Third, Message("assistant", "a"), Message("user", "cau trong phan hong")));

            await OpenAndType(Fourth);

            AssertUntouched(copy);
            Assert.True(Has(Json, "cau sau"));
        }

        [Fact]
        public async Task SaveAsOverAPartlyDamagedHistory_WhoseReadablePartIsMerged_KeepsTheReadableCopy()
        {
            (byte[], DateTime) copy = await AgedCopy();
            WriteJson(Partly(Old, Message("user", "cau cua file bi de"), Message("user", "hong")));
            var window = new HistoryChat(_temp.Path);
            Go(window, Docs.File("doc:2", @"C:\Du an\Nha B.rvt", Third));
            await window.SayAsync("cau b");

            window.History.DocumentIdentityChanged(Doc(Third, "doc:2"));

            AssertUntouched(copy);
            Assert.True(Has(Json, "cau cua file bi de"));
            Assert.True(Has(Json, "cau b"));
        }

        [Theory]
        [InlineData("damaged")]
        [InlineData("partly")]
        public async Task TheJournal_SaysOnceThatABrokenFileWasNotKept(string why)
        {
            await AgedCopy();
            if (why == "damaged")
            {
                WriteBroken("junk");
            }
            else
            {
                WriteJson(Partly(Old, Message("user", "cau bi mat"), Message("user", "hong")));
            }

            var lines = new List<string>();
            var journal = new HistoryJournal(lines.Add);
            for (int open = 0; open < 3; open++)
            {
                var window = new HistoryChat(_temp.Path);
                window.History.AttachJournal(journal);
                Go(window, Doc(Old));
                Go(window, Docs.File("doc:2", @"C:\Du an\Nha B.rvt", New));
                Go(window, Doc(Old));
                if (why == "partly")
                {
                    break; // mở lần đầu đã ghi lại phần đọc được, lần sau file không còn hỏng
                }
            }

            Assert.Equal("keep-skipped | key=" + Code + " | why=" + why, Assert.Single(lines, l => l.StartsWith("keep-skipped", StringComparison.Ordinal)));
            Assert.DoesNotContain(lines, l => l.StartsWith("kept", StringComparison.Ordinal) || l.Contains("bi mat") || l.Contains("Nha A"));
        }

        [Fact]
        public void TheOlderCopySentence_IsTheApprovedOne() =>
            Assert.Equal(
                "Lịch sử cũ của file này bị hỏng nên mình không hiện được. Trên máy bạn vẫn còn một bản cũ hơn.",
                ChatTexts.HistoryDamagedOlderCopy);
    }
}
