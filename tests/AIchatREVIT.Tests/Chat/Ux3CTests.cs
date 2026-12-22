using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>Đợt UX 3, đợt C: giờ trên từng tin (ý 11), gập tin dài của khách (ý 12).</summary>
    public sealed class Ux3CTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();
        private readonly ProjectIdentity _a = Docs.File("doc:1", @"C:\Du an\Nha A.rvt");

        /// <summary>Giờ máy (múi giờ của máy chạy test), để chữ "14:32" đúng ở mọi múi giờ.</summary>
        private static DateTimeOffset Local(int day, int hour, int minute) =>
            new DateTimeOffset(new DateTime(2026, 12, day, hour, minute, 0, DateTimeKind.Local));

        private DateTimeOffset _now = Local(22, 14, 32);

        public void Dispose() => _temp.Dispose();

        private HistoryChat Open()
        {
            var revit = new HistoryChat(_temp.Path, null, null, () => _now);
            revit.Chat.MessageClock = () => _now;
            return revit;
        }

        private static ChatMessageViewModel Find(HistoryChat revit, string text) => revit.Chat.Messages.Single(m => m.Text == text);

        // ---------------- ý 11: giờ trên tin ----------------

        [Fact]
        public void MessageTime_AddsTheDate_OnlyForAnotherDay()
        {
            Assert.Equal("14:32", ChatTexts.MessageTime(Local(22, 14, 32), Local(22, 23, 59)));
            Assert.Equal("09:05", ChatTexts.MessageTime(Local(22, 9, 5), Local(22, 14, 0)));
            Assert.Equal("21/12/2026 14:32", ChatTexts.MessageTime(Local(21, 14, 32), Local(22, 0, 1)));
        }

        [Fact]
        public async Task NewMessages_ShowTheTime_AndTheDateAfterMidnight()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("vẽ tường");

            Assert.Equal("14:32", Find(revit, "vẽ tường").TimeText);
            Assert.Equal("14:32", Find(revit, "Đã nghe: vẽ tường").TimeText);

            _now = Local(23, 8, 0);
            revit.Chat.RefreshMessageTimes();
            Assert.Equal("22/12/2026 14:32", Find(revit, "vẽ tường").TimeText);
        }

        [Fact]
        public async Task Times_SurviveReopening_AndClearingTheScreenDoesNotChangeThem()
        {
            HistoryChat first = Open();
            first.History.ActivateDocument(_a);
            await first.SayAsync("vẽ tường");
            first.History.Flush();

            _now = Local(23, 9, 0);
            HistoryChat second = Open();
            second.History.ActivateDocument(_a);

            Assert.Equal("22/12/2026 14:32", Find(second, "vẽ tường").TimeText);
            Assert.Equal(Local(22, 14, 32), Find(second, "vẽ tường").Time);
            Assert.All(second.Record(_a).Messages.Where(m => m.Role != HistoryRole.System), m => Assert.Equal(Local(22, 14, 32), m.Time));
        }

        [Fact]
        public void OldFile_WithoutTime_LoadsWithBlankTime_AndSavingDoesNotInventOne()
        {
            HistoryChat first = Open();
            WriteRaw("{\"format\":1,\"lastOpened\":\"" + Stamp(_now) + "\",\"messages\":[{\"role\":\"user\",\"text\":\"câu cũ\"}],"
                + "\"archived\":[{\"id\":\"0123456789abcdef0123456789abcdef\",\"title\":\"cũ hơn\",\"updated\":\"" + Stamp(_now) + "\","
                + "\"messages\":[{\"role\":\"user\",\"text\":\"cũ hơn\"}]}]}");
            first.History.ActivateDocument(_a);

            Assert.Null(Find(first, "câu cũ").Time);
            Assert.Equal(string.Empty, Find(first, "câu cũ").TimeText);
            ChatHistoryRecord saved = first.Record(_a);
            Assert.Null(Assert.Single(saved.Messages).Time);
            Assert.Null(Assert.Single(Assert.Single(saved.Archived).Messages).Time);
            Assert.DoesNotContain("\"time\"", Encoding.UTF8.GetString(ChatHistoryStore.Serialize(saved)));
        }

        [Theory]
        [InlineData("\"hôm qua\"")]
        [InlineData("\"2026-13-45T99:00:00Z\"")]
        [InlineData("12345")]
        [InlineData("null")]
        [InlineData("{}")]
        [InlineData("[1]")]
        public void BadTime_IsIgnored_AndTheFileStillLoads(string value)
        {
            HistoryChat revit = Open();
            WriteRaw("{\"format\":1,\"lastOpened\":\"" + Stamp(_now) + "\",\"messages\":[{\"role\":\"user\",\"text\":\"a\",\"time\":" + value + "}]}");

            ChatHistoryRecord record = revit.Record(_a);

            Assert.Null(Assert.Single(record.Messages).Time);
        }

        [Theory]
        [InlineData("0001-01-01T00:00:00Z")]
        [InlineData("9999-12-31T23:59:59Z")]
        public void ExtremeTime_DoesNotBreakTheScreen(string value)
        {
            HistoryChat revit = Open();
            WriteRaw("{\"format\":1,\"lastOpened\":\"" + Stamp(_now) + "\",\"messages\":[{\"role\":\"user\",\"text\":\"a\",\"time\":\"" + value + "\"}]}");

            revit.History.ActivateDocument(_a);

            Assert.NotEqual(string.Empty, Find(revit, "a").TimeText);
        }

        [Fact]
        public void SizeLimit_CountsTheTimes_AndKeepsTheTimeOfACutMessage()
        {
            var record = new ChatHistoryRecord();
            for (int i = 0; i < HistoryLimits.HistoryMaxMessages; i++)
            {
                record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, new string('x', 50000), time: _now));
            }

            ChatHistoryRecord fitted = ChatHistoryStore.Fit(record);
            Assert.True(ChatHistoryStore.Serialize(fitted).Length <= HistoryLimits.HistoryMaxFileBytes);
            Assert.All(fitted.Messages, m => Assert.Equal(_now, m.Time));

            var one = new ChatHistoryRecord();
            one.Messages.Add(new ChatHistoryMessage(HistoryRole.User, new string('đ', HistoryLimits.HistoryMaxFileBytes), time: _now));
            ChatHistoryMessage cut = Assert.Single(ChatHistoryStore.Fit(one).Messages);
            Assert.True(cut.Text.Length < HistoryLimits.HistoryMaxFileBytes);
            Assert.Equal(_now, cut.Time);
        }

        [Fact]
        public async Task Time_IsNotSentToClaude_NotCopied_AndNotExported()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("vẽ tường");

            // Bên trả lời giả nhắc lại đúng chữ nó nhận: không có giờ.
            Assert.Equal("vẽ tường", Find(revit, "vẽ tường").Text); // Chép chép đúng Text
            Assert.Equal("Đã nghe: vẽ tường", revit.Chat.Messages.Last().Text);
            string export = ChatHistoryController.RenderExport("t", _now, revit.Record(_a).Messages, markdown: true);
            Assert.DoesNotContain("**" + ChatTexts.RoleUser + " 14:32", export);
            Assert.Contains("**" + ChatTexts.ExportRoleUser + ":**\r\nvẽ tường", export);
        }

        private static string Stamp(DateTimeOffset value) => value.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);

        private void WriteRaw(string json)
        {
            string folder = Path.Combine(_temp.Path, ChatHistoryStore.FolderName);
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, _a.HistoryCode + ".json"), json, new UTF8Encoding(false));
        }

        // ---------------- ý 12: gập tin dài ----------------

        private static FoldBlock Paragraph(int lines, bool last = false) => new FoldBlock(lines * 16 + (last ? 0 : 4), 0, last ? 0 : 4, 16);

        [Fact]
        public void TwelveLines_StayOpen_ThirteenAreFolded()
        {
            Assert.Equal(12, Ux3Limits.MessageCollapseLines);
            Assert.Null(Ux3Layout.CollapsedHeight(new[] { Paragraph(12, last: true) }, 12));
            Assert.Equal(192, Ux3Layout.CollapsedHeight(new[] { Paragraph(13, last: true) }, 12)); // một đoạn dài tự xuống dòng
            Assert.Null(Ux3Layout.CollapsedHeight(new FoldBlock[0], 12));
        }

        [Fact]
        public void BlankSpaceBetweenParagraphs_IsNotCountedAsLines()
        {
            FoldBlock[] twelve = Enumerable.Range(0, 12).Select(i => Paragraph(1, i == 11)).ToArray();
            Assert.Null(Ux3Layout.CollapsedHeight(twelve, 12));

            FoldBlock[] blocks = { Paragraph(5), Paragraph(5), Paragraph(5, last: true) };
            // Hai đoạn đầu trọn (84 + 84), rồi 2 dòng của đoạn ba.
            Assert.Equal(84 + 84 + 32, Ux3Layout.CollapsedHeight(blocks, 12));
            Assert.Equal(84, Ux3Layout.CollapsedHeight(blocks, 5));
        }

        [Fact]
        public void CodeBlockPadding_IsNotCountedAsLines_AndStartsBelowItsTopEdge()
        {
            var code = new FoldBlock(14 * 14 + 10, 5, 5, 14);
            Assert.Equal(14, code.Lines);
            Assert.Equal(5 + 12 * 14, Ux3Layout.CollapsedHeight(new[] { code }, 12));
        }

        [Fact]
        public async Task LongMessage_KeepsItsFullText_AndTogglesMoreAndLess()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            string text = string.Join("\n", Enumerable.Range(1, 500).Select(i => "| " + i + " | 0 |"));
            await revit.SayAsync(text);
            ChatMessageViewModel message = Find(revit, text);

            Assert.False(message.IsExpanded);
            Assert.Equal("Xem thêm", message.ExpandText);
            message.ToggleExpandedCommand.Execute(null);
            Assert.True(message.IsExpanded);
            Assert.Equal("Thu gọn", message.ExpandText);
            Assert.Equal(text, message.Text);
            Assert.Equal(text, revit.Record(_a).Messages.First(m => m.Role == HistoryRole.User).Text);
        }

        [Fact]
        public void Pane_FoldsOnlyUserMessages_WithAButtonBelow()
        {
            XDocument doc = XDocument.Load(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml"));
            XElement fold = doc.Descendants().Single(e => e.Name.LocalName == "FoldingBody");
            Assert.Equal("{Binding IsUser}", (string?)fold.Attribute("IsCollapsible"));
            Assert.Equal("MarkdownView", Assert.Single(fold.Elements()).Name.LocalName);
        }

        [Fact]
        public void Expanding_StopsFollowingUntilTheUserSeesTheEndAgain()
        {
            using (var follower = new ScrollFollower())
            {
                follower.Hold();
                // Tin dài ra: nội dung cao thêm, không kéo khách xuống cuối.
                Assert.False(follower.ScrollChanged(100, 400, 0, 200, 0));
                follower.UserScrolled(100, 400);
                Assert.False(follower.IsFollowing);
                follower.UserScrolled(400, 400);
                Assert.True(follower.IsFollowing);
            }
        }
    }
}
