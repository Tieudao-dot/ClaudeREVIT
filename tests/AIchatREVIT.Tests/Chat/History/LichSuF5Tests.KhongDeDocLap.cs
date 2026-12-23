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
    /// <summary>Test độc lập chốt "Không đè": câu "vẫn còn một bản cũ hơn" chỉ hiện khi bản giữ thật sự còn quý.</summary>
    public sealed partial class LichSuF5Tests
    {
        private void WriteKeptRubbish(string kind)
        {
            Directory.CreateDirectory(Store.Directory);
            File.WriteAllText(Kept, kind == "junk" ? "rac" : kind == "blank" ? string.Empty
                : "{\"format\":1,\"lastOpened\":\"" + Now + "\",\"messages\":[" + Message("assistant", "a") + "]}", new UTF8Encoding(false));
        }

        [Theory]
        [InlineData("junk", "")]
        [InlineData("blank", "   ")]
        [InlineData("assistant-only", "")]
        public async Task ABlankFile_BesideARubbishKeptCopy_DoesNotPromiseAnOlderCopy(string kept, string current)
        {
            WriteKeptRubbish(kept);
            WriteJson(current);

            HistoryChat window = await OpenAndType(New);

            Assert.False(Shows(window, ChatTexts.HistoryDamagedOlderCopy));
            Assert.True(Shows(window, ChatTexts.HistoryDamaged));
            Assert.True(Has(Json, "cau sau"));
        }

        [Theory]
        [InlineData("junk")]
        [InlineData("assistant-only")]
        public async Task APartlyDamagedFileWithNoCustomerText_BesideARubbishKeptCopy_DoesNotPromiseAnOlderCopy(string kept)
        {
            WriteKeptRubbish(kept);
            WriteJson(Partly(Old, Message("assistant", "a"), Message("assistant", "b")));

            HistoryChat window = await OpenAndType(Old);

            Assert.False(Shows(window, ChatTexts.HistoryDamagedOlderCopy));
        }

        [Fact]
        public async Task ABlankFile_BesideAReadableKeptCopy_SaysSo_AndIsClearedWithoutTyping()
        {
            (byte[], DateTime) copy = await AgedCopy();
            WriteJson(string.Empty);

            var window = new HistoryChat(_temp.Path);
            Go(window, Doc(New));
            window.History.Flush();
            window.History.Flush();

            AssertUntouched(copy);
            Assert.True(Shows(window, ChatTexts.HistoryDamagedOlderCopy));

            // File rỗng được dọn như trước chốt này, không báo "bị hỏng" lại ở mỗi lần mở.
            Assert.False(Shows(await Session(New), ChatTexts.HistoryDamagedOlderCopy));
            AssertUntouched(copy);
        }

        [Fact]
        public async Task ABlankFile_WhileTheKeptCopyIsHeld_UsesTheOldSentence_AndStillSaves()
        {
            (byte[], DateTime) copy = await AgedCopy();
            WriteJson(string.Empty);
            HistoryChat window = Window();
            using (new FileStream(Kept, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Go(window, Doc(New));
                await Say(window, "cau luc ban");
                window.History.Flush();

                Assert.False(Shows(window, ChatTexts.HistoryDamagedOlderCopy));
                Assert.True(Has(Json, "cau luc ban"));
            }

            AssertUntouched(copy);
        }

        /// <summary>File mã khác hỏng một phần còn câu của khách: chat tiếp thì nó được cất đè bản cũ, nên không được hứa còn bản cũ.</summary>
        [Fact]
        public async Task AnotherFilesPartlyDamagedHistoryWithCustomerText_DoesNotPromiseTheOlderCopy()
        {
            await ExistingCopy();
            WriteJson(Partly(Third, Message("user", "cau doc duoc cua file kia"), Message("user", "hong")));

            HistoryChat window = await OpenAndType(Fourth);

            Assert.False(Shows(window, ChatTexts.HistoryDamagedOlderCopy));
            Assert.True(Has(Kept, "cau doc duoc cua file kia"));
        }

        public static IEnumerable<object[]> BrokenShapes() => new[]
        {
            "junk", "cut", "zero", "blank", "nul", "too-large", "structure", "partly-none", "partly-other-none",
        }.Select(s => new object[] { s });

        private void WriteShape(string shape)
        {
            switch (shape)
            {
                case "cut": WriteJson("{\"format\":1,\"creationGuid\":\"" + Third + "\",\"messages\":[{\"ro"); break;
                case "zero": WriteJson(string.Empty); break;
                case "blank": WriteJson(" \r\n\t "); break;
                case "nul": WriteJson(new string('\0', 64)); break;
                case "partly-none": WriteJson(Partly(New, Message("assistant", "a"), Message("tool", "x"))); break;
                case "partly-other-none": WriteJson(Partly(Third, Message("assistant", "a"), Message("tool", "x"))); break;
                default: WriteBroken(shape); break;
            }
        }

        /// <summary>Mọi dạng file hỏng, qua mở, gõ, đổi file, hai cửa sổ, tắt / bật lưu, đóng, thoát: bản giữ y nguyên.</summary>
        [Theory]
        [MemberData(nameof(BrokenShapes))]
        public async Task EveryBrokenShape_ThroughAWholeSession_NeverTouchesTheReadableKeptCopy(string shape)
        {
            (byte[], DateTime) copy = await AgedCopy();
            WriteShape(shape);

            var first = new HistoryChat(_temp.Path);
            var second = new HistoryChat(_temp.Path);
            Go(first, Doc(New));
            Go(second, Doc(New));
            AssertUntouched(copy);
            await first.SayAsync("cua so mot");
            await second.SayAsync("cua so hai");
            Go(first, Docs.File("doc:2", @"C:\Du an\Nha B.rvt", Third));
            await first.SayAsync("file b");
            first.History.ToggleEnabledCommand.Execute(null);
            first.History.ToggleEnabledCommand.Execute(null);
            Go(first, Doc(New));
            first.History.CloseDocument("doc:1");
            first.History.Flush();
            second.History.Flush();
            first.History.Flush();
            second.History.Flush();
            await Session(New);

            AssertUntouched(copy);
            Assert.True(Has(Json, "cua so mot"));
            Assert.True(Has(Json, "cua so hai"));
        }

        [Theory]
        [InlineData("junk")]
        [InlineData("too-large")]
        public async Task SaveAsOverABrokenHistory_KeepsTheReadableCopy_AndTheMovedChat(string shape)
        {
            (byte[], DateTime) copy = await AgedCopy();
            WriteShape(shape);
            var window = new HistoryChat(_temp.Path);
            Go(window, Docs.File("doc:2", @"C:\Du an\Nha B.rvt", Third));
            await window.SayAsync("cau b");

            window.History.DocumentIdentityChanged(Doc(Third, "doc:2"));
            window.History.Flush();

            AssertUntouched(copy);
            Assert.True(Has(Json, "cau b"));
        }

        /// <summary>Bản giữ quá 30 ngày được dọn như cũ; sau đó file hỏng mới lại được cất.</summary>
        [Fact]
        public async Task OnceTheKeptCopyIsPruned_ABrokenFileIsKeptAgain()
        {
            await AgedCopy();
            File.SetLastWriteTimeUtc(Kept, DateTime.UtcNow.AddDays(-HistoryLimits.DamagedKeepDays - 1));
            Store.Prune();
            Assert.False(File.Exists(Kept));
            WriteShape("junk");

            HistoryChat window = await OpenAndType(New);

            Assert.Equal(BrokenJson, Read(Kept));
            Assert.True(Shows(window, ChatTexts.HistoryDamaged));
        }
    }
}
