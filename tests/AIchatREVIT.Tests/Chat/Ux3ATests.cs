using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Markdown;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>Đợt UX 3, đợt A: bảng trong câu trả lời, chép, "Có tin mới", đồng hồ, nhãn "Trợ lý".</summary>
    public sealed class Ux3ATests
    {
        private static IReadOnlyList<MarkdownBlock> Parse(string text) => MarkdownParser.Parse(text, tables: true);

        private static string CellText(IReadOnlyList<MarkdownInline> cell) => string.Concat(cell.Select(i => i.Text));

        private static string Rows(int count) => string.Join("\n", Enumerable.Range(1, count).Select(i => "| " + i + " | x |"));

        // ---------------- ý 1: bảng ----------------

        [Fact]
        public void Table_IsReadWithHeaderRowsAndSurroundingText()
        {
            IReadOnlyList<MarkdownBlock> blocks = Parse("Các tầng:\n| Tầng | Cao độ |\n|:---|---:|\n| **L1** | 0 |\nL2 | `3600`\nHết.");

            Assert.Equal(new[] { MarkdownBlockKind.Paragraph, MarkdownBlockKind.Table, MarkdownBlockKind.Paragraph }, blocks.Select(b => b.Kind));
            MarkdownTable table = blocks[1].Table!;
            Assert.Equal(new[] { "Tầng", "Cao độ" }, table.Header.Select(CellText));
            Assert.Equal(2, table.Rows.Count);
            Assert.True(table.Rows[0][0][0].Bold);
            Assert.Equal(MarkdownInlineKind.Code, table.Rows[1][1][0].Kind);
            Assert.Equal(0, table.HiddenRows);
            Assert.Equal(0, table.HiddenColumns);
        }

        [Fact]
        public void Table_IsOffByDefault_SoOtherUsersOfTheParserAreUnchanged()
        {
            Assert.All(MarkdownParser.Parse("| a |\n|---|\n| 1 |"), b => Assert.Equal(MarkdownBlockKind.Paragraph, b.Kind));
        }

        [Theory]
        [InlineData("| a | b |\n|---|")] // lệch số cột
        [InlineData("| a |\n|---|---|")]
        [InlineData("a | b\n---")] // dòng gạch không có |
        [InlineData("| a | b |\n| c | d |")] // không có dòng gạch
        [InlineData("| a | b |\n|--x|---|")]
        [InlineData("| a | b |")] // đang về dần
        [InlineData("```\n| a |\n|---|\n```")] // trong khối mã
        public void Table_BrokenOrFenced_StaysAsText(string text)
        {
            Assert.DoesNotContain(Parse(text), b => b.Kind == MarkdownBlockKind.Table);
        }

        [Fact]
        public void Table_UnevenRows_ArePadded_AndExtraCellsAreKept()
        {
            MarkdownTable table = Parse("| a | b |\n|---|---|\n| 1 |\n| 1 | 2 | 3 | 4 |\n|")[0].Table!;

            Assert.All(table.Rows, r => Assert.Equal(2, r.Count));
            Assert.Equal(string.Empty, CellText(table.Rows[0][1]));
            Assert.Equal("2 | 3 | 4", CellText(table.Rows[1][1]));
        }

        [Fact]
        public void Table_EscapedPipe_StaysInsideItsCell()
        {
            MarkdownTable table = Parse("| a | b |\n|---|---|\n| x \\| y | `p\\|q` |")[0].Table!;

            Assert.Equal("x | y", CellText(table.Rows[0][0]));
            Assert.Equal("p|q", CellText(table.Rows[0][1]));
        }

        [Fact]
        public void Table_AtTheLimit_IsNotCut_AndOverTheLimit_CountsTheRest()
        {
            Assert.Equal(30, Ux3Limits.TableMaxRows);
            Assert.Equal(8, Ux3Limits.TableMaxColumns);
            MarkdownTable exact = Parse("| a | b |\n|---|---|\n" + Rows(30))[0].Table!;
            Assert.Equal(30, exact.Rows.Count);
            Assert.Equal(0, exact.HiddenRows);

            IReadOnlyList<MarkdownBlock> blocks = Parse("| a | b |\n|---|---|\n" + Rows(100000) + "\n\nsau bảng");
            Assert.Equal(30, blocks[0].Table!.Rows.Count);
            Assert.Equal(99970, blocks[0].Table!.HiddenRows);
            Assert.Equal(MarkdownBlockKind.Paragraph, blocks[1].Kind);

            string wide = "|" + string.Concat(Enumerable.Repeat("h|", 5000)) + "\n|" + string.Concat(Enumerable.Repeat("-|", 5000))
                + "\n|" + string.Concat(Enumerable.Repeat("v|", 6000));
            MarkdownTable table = Parse(wide)[0].Table!;
            Assert.Equal(8, table.Header.Count);
            Assert.Equal(8, table.Rows[0].Count);
            Assert.Equal(4992, table.HiddenColumns);
            Assert.Equal("v", CellText(table.Rows[0][7]));
        }

        [Fact]
        public void Table_OnlyInAnswers_AndCopyTextStaysTheOriginal()
        {
            string text = "| a | b |\n|---|---|\n" + Rows(40);
            var answer = new ChatMessageViewModel(ChatRole.Assistant, text);

            Assert.Equal(MarkdownBlockKind.Table, answer.Blocks[0].Kind);
            Assert.Equal(text, answer.Text);
            Assert.DoesNotContain(new ChatMessageViewModel(ChatRole.User, text).Blocks, b => b.Kind == MarkdownBlockKind.Table);
        }

        [Fact]
        public void TableMore_SaysWhatIsLeftOut()
        {
            Assert.Equal("Còn 12 hàng, bấm Chép để lấy cả bảng.", ChatTexts.TableMore(12, 0));
            Assert.Equal("Còn 3 cột, bấm Chép để lấy cả bảng.", ChatTexts.TableMore(0, 3));
            Assert.Equal("Còn 12 hàng và 3 cột, bấm Chép để lấy cả bảng.", ChatTexts.TableMore(12, 3));
        }

        // ---------------- ý 2 ----------------

        [Fact]
        public void Copy_FeedbackLastsTwoSeconds_AndThePaneShowsCopyOnAnswers()
        {
            Assert.Equal(TimeSpan.FromSeconds(2), Ux3Limits.CopiedFeedback);
            string pane = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml"));
            Assert.Contains("ShowCodeCopy=\"{Binding IsAssistant}\"", pane);
            Assert.Contains("CR.FadedOpacity", pane);
        }

        // ---------------- ý 4 ----------------

        [Fact]
        public void NewMessages_ShowOnlyWhenScrolledUp_AndSomethingArrives()
        {
            var messages = new ObservableCollection<ChatMessageViewModel>();
            var answer = new ChatMessageViewModel(ChatRole.Assistant, "a");
            messages.Add(answer);
            using var follower = new ScrollFollower();
            follower.Watch(messages);

            answer.Append("b");
            Assert.False(follower.HasUnseen); // đang ở cuối

            follower.UserScrolled(10, 500);
            Assert.False(follower.HasUnseen); // cuộn lên mà chưa có gì mới
            answer.Append("c");
            Assert.True(follower.HasUnseen);

            follower.JumpToEnd();
            Assert.False(follower.HasUnseen);
            Assert.True(follower.IsFollowing);

            follower.UserScrolled(10, 500);
            var added = new ChatMessageViewModel(ChatRole.System, "x");
            messages.Add(added);
            Assert.True(follower.HasUnseen);
            follower.UserScrolled(500, 500);
            Assert.False(follower.HasUnseen); // khách tự cuộn về cuối

            follower.UserScrolled(10, 500);
            messages.Remove(added);
            Assert.False(follower.HasUnseen); // bớt tin không phải tin mới
            messages.Clear();
            Assert.True(follower.IsFollowing);
        }

        [Fact]
        public void NewMessages_StopListeningWhenDisposed()
        {
            var messages = new ObservableCollection<ChatMessageViewModel>();
            var follower = new ScrollFollower();
            follower.Watch(messages);
            follower.UserScrolled(0, 100);
            follower.Dispose();

            messages.Add(new ChatMessageViewModel(ChatRole.System, "x"));
            Assert.False(follower.HasUnseen);
        }

        // ---------------- ý 5 ----------------

        [Theory]
        [InlineData(0, " · 0:00")]
        [InlineData(42, " · 0:42")]
        [InlineData(605, " · 10:05")]
        [InlineData(3723, " · 1:02:03")]
        [InlineData(-5, " · 0:00")]
        public void Elapsed_IsFormatted(int seconds, string expected)
        {
            Assert.Equal(expected, ChatTexts.Elapsed(TimeSpan.FromSeconds(seconds)));
        }

        [Fact]
        public void Elapsed_ShowsFromTheStartOfATurn_AndIsClearedWhenItStops()
        {
            var now = new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
            using var chat = new ChatViewModel(new NeverEndingBackend(), new ImmediateDispatcher()) { ElapsedClock = () => now };
            Assert.Equal(string.Empty, chat.ElapsedText);

            chat.InputText = "vẽ tường";
            chat.Send();
            Assert.Equal(" · 0:00", chat.ElapsedText);

            now = now.AddSeconds(42);
            chat.RefreshElapsed();
            Assert.Equal(" · 0:42", chat.ElapsedText);

            chat.Stop();
            Assert.Equal(string.Empty, chat.ElapsedText);
            now = now.AddSeconds(5);
            chat.RefreshElapsed();
            Assert.Equal(string.Empty, chat.ElapsedText);

            chat.InputText = "lượt nữa";
            chat.Send();
            Assert.Equal(" · 0:00", chat.ElapsedText); // lượt mới đếm lại
        }

        // ---------------- ý 6 ----------------

        [Fact]
        public void TheAnswerIsLabelledTroLy_OnScreenAndInTheExportedFile()
        {
            Assert.Equal("Trợ lý", new ChatMessageViewModel(ChatRole.Assistant, "a").RoleLabel);
            Assert.Equal("Trợ lý", ChatTexts.ExportRoleAssistant);
        }

        private sealed class ImmediateDispatcher : IUiDispatcher
        {
            public void Post(Action action) => action();
        }

        private sealed class NeverEndingBackend : IChatBackend
        {
            public string ModeDescription => string.Empty;

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken) =>
                Task.Delay(Timeout.Infinite, cancellationToken);

            public void ResetConversation()
            {
            }
        }
    }
}
