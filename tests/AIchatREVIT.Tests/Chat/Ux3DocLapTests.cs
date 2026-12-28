using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Markdown;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>Đợt UX 3: bài của lượt test độc lập (bảng độc, chữ về dần, đồng hồ, giờ trong lịch sử, một lúc một bảng).</summary>
    public sealed class Ux3DocLapTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();
        private readonly ProjectIdentity _a = Docs.File("doc:1", @"C:\Du an\Nha A.rvt");

        public void Dispose() => _temp.Dispose();

        private static IReadOnlyList<MarkdownBlock> Parse(string text) => MarkdownParser.Parse(text, tables: true);

        private static string Flat(IReadOnlyList<MarkdownInline> cell) => string.Concat(cell.Select(i => i.Text));

        private static ChatViewModel NewChat() =>
            new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());

        private static async Task SayAsync(ChatViewModel chat, string text)
        {
            chat.InputText = text;
            chat.Send();
            Assert.Same(chat.CurrentTurn, await Task.WhenAny(chat.CurrentTurn, Task.Delay(TimeSpan.FromSeconds(10))));
        }

        // ---------------- bảng độc ----------------

        [Fact]
        public void HostileTables_AreBounded_AndFast()
        {
            var text = new StringBuilder("|" + string.Concat(Enumerable.Repeat("c|", 5000)) + "\n");
            text.Append("|" + string.Concat(Enumerable.Repeat("-|", 5000)) + "\n");
            text.Append("|" + string.Concat(Enumerable.Repeat("x|", 100000)) + "\n"); // một hàng khổng lồ
            for (int i = 0; i < 20000; i++)
            {
                text.Append("| *a `b **c [d | e |\n");
            }

            text.Append("\nhết");
            Stopwatch watch = Stopwatch.StartNew();
            IReadOnlyList<MarkdownBlock> blocks = Parse(text.ToString());
            watch.Stop();

            MarkdownTable table = blocks[0].Table!;
            Assert.Equal(8, table.Header.Count);
            Assert.Equal(4992, table.HiddenColumns);
            Assert.Equal(30, table.Rows.Count);
            Assert.Equal(20001 - 30, table.HiddenRows);
            Assert.All(table.Rows, r => Assert.Equal(8, r.Count));
            Assert.Equal(MarkdownBlockKind.Paragraph, blocks[1].Kind);
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), "Phân tích quá lâu: " + watch.Elapsed);
        }

        [Fact]
        public void HugeCellsAndBackslashRuns_DoNotHang()
        {
            string slashes = new string('\\', 200000);
            string stars = string.Concat(Enumerable.Repeat("*a ", 50000));
            Stopwatch watch = Stopwatch.StartNew();
            MarkdownTable table = Parse("| a | b |\n|---|---|\n| " + slashes + "| " + stars + " |").Single().Table!;
            Parse(string.Concat(Enumerable.Repeat("a|b\n", 20000))); // nhiều dòng có | mà không thành bảng
            watch.Stop();

            Assert.Single(table.Rows);
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), "Phân tích quá lâu: " + watch.Elapsed);
        }

        [Fact]
        public void Table_ArrivingCharacterByCharacter_NeverThrows_AndEndsAsATable()
        {
            const string text = "Đây là bảng:\r\n\r\n| Tầng | Cao độ \\| mm | `a\\|b` |\r\n|:---|---:|---|\r\n| 1 | 0 | x \\\\| y |\r\n\r\nXong.";
            for (int length = 0; length <= text.Length; length++)
            {
                IReadOnlyList<MarkdownBlock> partial = Parse(text.Substring(0, length));
                Assert.All(partial.Where(b => b.Kind == MarkdownBlockKind.Table), b => Assert.All(b.Table!.Rows, r => Assert.Equal(3, r.Count)));
            }

            MarkdownTable table = Parse(text).Single(b => b.Kind == MarkdownBlockKind.Table).Table!;
            Assert.Equal("Cao độ | mm", Flat(table.Header[1]));
            Assert.Equal("a|b", Flat(table.Header[2]));
            // "\\|" (gạch chéo đã thoát rồi tới dấu gạch đứng thật) tách ô; hàng thừa ô nên dồn vào ô cuối.
            Assert.Equal("x \\ | y", Flat(table.Rows[0][2]));
        }

        [Theory]
        [InlineData("| a |\n|---|\n| 1 |\n- mục", MarkdownBlockKind.ListItem)]
        [InlineData("| a |\n|---|\n| 1 |\n# đề", MarkdownBlockKind.Heading)]
        [InlineData("| a |\n|---|\n| 1 |\n```\n| 2 |\n```", MarkdownBlockKind.CodeBlock)]
        [InlineData("| a |\n|---|\n| 1 |\nchữ thường", MarkdownBlockKind.Paragraph)]
        public void Table_EndsBeforeTheNextBlock(string text, MarkdownBlockKind next)
        {
            IReadOnlyList<MarkdownBlock> blocks = Parse(text);
            Assert.Equal(2, blocks.Count);
            Assert.Single(blocks[0].Table!.Rows);
            Assert.Equal(next, blocks[1].Kind);
        }

        [Fact]
        public void StreamedAnswer_BecomesATable_ButCopyTextStaysRaw()
        {
            var answer = new ChatMessageViewModel(ChatRole.Assistant, string.Empty);
            const string text = "| a | b |\n|---|---|\n| 1 | 2 |";
            foreach (char c in text)
            {
                answer.Append(c.ToString());
            }

            Assert.Equal(MarkdownBlockKind.Table, Assert.Single(answer.Blocks).Kind);
            Assert.Equal(text, answer.Text);
            Assert.DoesNotContain(new ChatMessageViewModel(ChatRole.User, text).Blocks, b => b.Kind == MarkdownBlockKind.Table);
            Assert.DoesNotContain(new ChatMessageViewModel(ChatRole.System, text).Blocks, b => b.Kind == MarkdownBlockKind.Table);
        }

        // ---------------- tự cuộn ----------------

        [Fact]
        public void Follower_WatchesEachMessageOnce_AndForgetsRemovedOnes()
        {
            var messages = new ObservableCollection<ChatMessageViewModel>();
            using var follower = new ScrollFollower();
            follower.Watch(messages);
            var first = new ChatMessageViewModel(ChatRole.Assistant, "a");
            messages.Add(first);
            messages.Add(new ChatMessageViewModel(ChatRole.Assistant, "b"));
            messages.Remove(first);
            int changes = 0;
            follower.Changed += (s, e) => changes++;
            follower.UserScrolled(0, 100);

            first.Append("x");
            Assert.False(follower.HasUnseen); // tin đã bỏ không còn được nghe

            messages[0].Append("y");
            Assert.True(follower.HasUnseen);
            Assert.Equal(1, changes);
        }

        [Fact]
        public void Follower_ClearedConversation_FollowsTheEndAgain()
        {
            var messages = new ObservableCollection<ChatMessageViewModel> { new ChatMessageViewModel(ChatRole.System, "a") };
            using var follower = new ScrollFollower();
            follower.Watch(messages);
            follower.UserScrolled(0, 100);
            messages.Add(new ChatMessageViewModel(ChatRole.System, "b"));
            Assert.True(follower.HasUnseen);

            messages.Clear();

            Assert.False(follower.HasUnseen);
            Assert.True(follower.IsFollowing);
        }

        [Fact]
        public void Follower_PositionAndViewportChangingTogether_IsNotAUserScroll()
        {
            var follower = new ScrollFollower();
            // Vùng tin đổi cỡ và vị trí đổi trong cùng một lượt bố cục: không phải khách cuộn, vẫn bám và cuộn xuống cuối.
            Assert.True(follower.ScrollChanged(200, 500, -100, 0, -100));
            Assert.True(follower.IsFollowing);
        }

        [Fact]
        public void Follower_HeldReader_IsNotPulledBackByGrowingContent()
        {
            var follower = new ScrollFollower();
            follower.Hold();
            Assert.False(follower.ScrollChanged(100, 100, 0, 50, 0)); // nội dung dài ra: không coi là đã đọc tới cuối
            Assert.False(follower.IsFollowing);
        }

        // ---------------- phần chỉ có trong WPF: kiểm bằng cách đọc mã ----------------

        private static string ChatSource(params string[] parts) =>
            System.IO.File.ReadAllText(RepoLayout.PathOf(new[] { "src", "AIchatREVIT.Chat" }.Concat(parts).ToArray())).Replace("\r\n", "\n");

        [Fact]
        public void FoldingBody_MeasuresAgainAfterRelayingLines_AndAfterTheFontSizeChanges()
        {
            string code = ChatSource("Controls", "FoldingBody.cs");
            Assert.Contains("child.Measure(unlimited);\n                    blocks = Blocks(out _);", code);
            Assert.Contains("SetResourceReference(ThemeFontSizeProperty, Theming.ThemeKeys.BodyFontSize);", code);
        }

        [Fact]
        public void HelpPanel_IsScrolledToItsTop_AndAnEditableComboBoxShowsItsTextBox()
        {
            Assert.Contains("if (ReferenceEquals(panel, HelpArea) && TopCards.Content", ChatSource("Views", "ChatPane.xaml.cs"));
            XDocument styles = XDocument.Load(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Theming", "Styles", "RevitStyles.xaml"));
            XElement editable = styles.Descendants().Single(e => e.Name.LocalName == "Trigger" && (string?)e.Attribute("Property") == "IsEditable"
                && e.Elements().Any(s => (string?)s.Attribute("TargetName") == "PART_EditableTextBox"));
            Assert.Contains(editable.Elements(), s => (string?)s.Attribute("TargetName") == "PART_EditableTextBox" && (string?)s.Attribute("Value") == "Visible");
        }

        [Fact]
        public void Escape_ActsOnTheOpenDropDownWheneverOneIsFound()
        {
            Assert.Contains("ComboBox? open = OpenComboBox(this);\n            if (open != null)\n            {", ChatSource("Views", "ChatPane.xaml.cs"));
        }

        // ---------------- đồng hồ ----------------

        [Fact]
        public async Task Elapsed_IsCleared_WhenTheTurnEndsNormally_AndOnNewConversation()
        {
            using (ChatViewModel chat = NewChat())
            {
                await SayAsync(chat, "xin chào");
                Assert.False(chat.IsRunning);
                Assert.Equal(string.Empty, chat.ElapsedText);
            }

            using (var chat = new ChatViewModel(new HangingBackend(), new InlineUiDispatcher()))
            {
                chat.InputText = "vẽ";
                chat.Send();
                Assert.NotEqual(string.Empty, chat.ElapsedText);
                chat.NewConversation();
                Assert.Equal(string.Empty, chat.ElapsedText);
            }
        }

        [Fact]
        public async Task Elapsed_IsCleared_WhenTheTurnFails()
        {
            using var chat = new ChatViewModel(new FailingBackend(), new InlineUiDispatcher());
            chat.InputText = "vẽ";
            chat.Send();
            Assert.Same(chat.CurrentTurn, await Task.WhenAny(chat.CurrentTurn, Task.Delay(TimeSpan.FromSeconds(10))));
            Assert.False(chat.IsRunning);
            Assert.Equal(string.Empty, chat.ElapsedText);
        }

        // ---------------- giờ trong lịch sử ----------------

        [Fact]
        public async Task Times_StayWithTheirMessages_ThroughTheConversationList()
        {
            DateTimeOffset now = new DateTimeOffset(2026, 12, 22, 7, 0, 0, TimeSpan.Zero);
            var revit = new HistoryChat(_temp.Path, null, null, () => now);
            revit.Chat.MessageClock = () => now;
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("cuộc một");
            DateTimeOffset first = now;
            revit.Chat.NewConversation();
            now = now.AddHours(1);
            await revit.SayAsync("cuộc hai");
            revit.History.Flush();

            ArchivedConversation archived = Assert.Single(revit.Record(_a).Archived);
            Assert.All(archived.Messages.Where(m => m.Role != HistoryRole.System), m => Assert.Equal(first, m.Time));

            ConversationListViewModel list = revit.History.Conversations;
            list.IsOpen = true;
            list.Rows.Single(r => !r.IsCurrent).OpenCommand.Execute(null);

            Assert.Equal(first, revit.Chat.Messages.Single(m => m.Text == "cuộc một").Time);
            revit.History.Flush();
            Assert.All(revit.Record(_a).Messages.Where(m => m.Role != HistoryRole.System), m => Assert.Equal(first, m.Time));
        }

        [Fact]
        public void MessageTime_UsesTheMachineTimeZone_ForStoredUtcValues()
        {
            DateTimeOffset local = new DateTimeOffset(new DateTime(2026, 12, 22, 14, 32, 0, DateTimeKind.Local));
            Assert.Equal("14:32", ChatTexts.MessageTime(local.ToUniversalTime(), local));
            Assert.Equal("14:32", ChatTexts.MessageTime(local.ToOffset(TimeSpan.FromHours(-11)), local.ToOffset(TimeSpan.FromHours(13))));
        }

        // ---------------- một lúc một bảng ----------------

        [Fact]
        public async Task EveryPanelPath_ClosesTheOthers()
        {
            var revit = new HistoryChat(_temp.Path);
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("vẽ tường");
            ConversationListViewModel list = revit.History.Conversations;

            list.IsOpen = true;
            revit.Chat.IsSkillsPanelOpen = true;
            Assert.False(list.IsOpen);

            list.IsOpen = true;
            Assert.False(revit.Chat.IsSkillsPanelOpen);

            revit.Chat.IsPromptLibraryOpen = true;
            Assert.False(list.IsOpen);

            list.IsOpen = true;
            Assert.False(revit.Chat.IsPromptLibraryOpen);

            revit.Chat.InputText = "/giup";
            revit.Chat.Send();
            Assert.True(revit.Chat.Help.IsOpen);
            Assert.False(list.IsOpen);
        }

        [Fact]
        public async Task KeptRename_IsNotAppliedToAnotherFile()
        {
            var revit = new HistoryChat(_temp.Path);
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("vẽ tường");
            ConversationListViewModel list = revit.History.Conversations;
            list.IsOpen = true;
            list.Rows.Single().RenameCommand.Execute(null);
            list.Rows.Single().EditText = "tên đang gõ";
            revit.Chat.Help.IsOpen = true;

            revit.History.ActivateDocument(Docs.File("doc:2", @"C:\Du an\Nha B.rvt", "6f1c2a3b-0000-4000-8000-00000000000b"));
            await revit.SayAsync("vẽ tường");
            list.IsOpen = true;

            Assert.False(list.Rows.Single().IsRenaming);
        }

        // ---------------- Bắt đầu nhanh, gợi ý ----------------

        [Fact]
        public async Task SuggestionsAndTime_NeverReachTheBackendOrTheSavedHistory()
        {
            var revit = new HistoryChat(_temp.Path);
            revit.History.ActivateDocument(_a);
            string[] suggestions = revit.Chat.PromptSuggestions.Select(s => s.Text).ToArray();
            Assert.Equal(6, Ux3Suggestions);
            Assert.InRange(suggestions.Length, 1, Ux3Suggestions);

            await revit.SayAsync("chỉ câu này");

            Assert.Equal("chỉ câu này", revit.Chat.Messages.Single(m => m.IsUser).Text);
            string saved = Encoding.UTF8.GetString(ChatHistoryStore.Serialize(revit.Record(_a)));
            string export = ChatHistoryController.RenderExport("t", DateTimeOffset.UtcNow, revit.Record(_a).Messages, markdown: false);
            foreach (string suggestion in suggestions.Concat(new[] { ChatTexts.QuickStartTitle }))
            {
                Assert.DoesNotContain(suggestion, saved);
                Assert.DoesNotContain(suggestion, export);
            }
        }

        private const int Ux3Suggestions = AIchatREVIT.Chat.Tables.PromptLimits.MaxPromptSuggestions;

        // ---------------- khung chat (XAML, mã sau) ----------------

        [Fact]
        public void Pane_StopsTheClockAndUnhooks_WhenDisposed()
        {
            string code = System.IO.File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml.cs"));
            string dispose = code.Substring(code.IndexOf("public void Dispose()", StringComparison.Ordinal));
            dispose = dispose.Substring(0, dispose.IndexOf("private void", StringComparison.Ordinal));
            foreach (string line in new[] { "_elapsedTimer.Stop();", "_follower.Dispose();", "MorePopup.IsOpen = false;", "SizeChanged -= OnPaneSizeChanged;" })
            {
                Assert.Contains(line, dispose);
            }
        }

        [Fact]
        public void Pane_CopyButtonAndNewMessagesButton_AreWired()
        {
            XDocument pane = XDocument.Load(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml"));
            XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
            XElement jump = pane.Descendants().Single(e => (string?)e.Attribute(x + "Name") == "NewMessagesButton");
            Assert.Equal("Collapsed", (string?)jump.Attribute("Visibility"));
            Assert.Equal("OnNewMessagesClick", (string?)jump.Attribute("Click"));
            XElement scroller = pane.Descendants().Single(e => (string?)e.Attribute(x + "Name") == "MessageScroller");
            Assert.Equal("OnMessagesScrollChanged", (string?)scroller.Attribute("ScrollChanged"));
            XElement assistant = pane.Descendants().Single(e => e.Name.LocalName == "DataTrigger" && (string?)e.Attribute("Binding") == "{Binding IsAssistant}");
            Assert.Contains(assistant.Elements(), s => (string?)s.Attribute("TargetName") == "CopyButton" && (string?)s.Attribute("Value") == "Visible");
        }

        private sealed class HangingBackend : IChatBackend
        {
            public string ModeDescription => string.Empty;

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken) =>
                Task.Delay(Timeout.Infinite, cancellationToken);

            public void ResetConversation()
            {
            }
        }

        private sealed class FailingBackend : IChatBackend
        {
            public string ModeDescription => string.Empty;

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken) =>
                Task.FromException(new ChatBackendException("hỏng"));

            public void ResetConversation()
            {
            }
        }
    }
}
