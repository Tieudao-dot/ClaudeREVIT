using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Tables;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Chat.History;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>Đợt UX 3, đợt B: một lúc một bảng, thanh nút một dòng, khối "Bắt đầu nhanh", gợi ý một dòng.</summary>
    public sealed class Ux3BTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        private static ChatViewModel NewChat() =>
            new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());

        private static async Task SayAsync(ChatViewModel chat, string text)
        {
            chat.InputText = text;
            chat.Send();
            Assert.Same(chat.CurrentTurn, await Task.WhenAny(chat.CurrentTurn, Task.Delay(TimeSpan.FromSeconds(10))));
        }

        // ---------------- phép tính bố cục ----------------

        [Theory]
        [InlineData(300, new double[] { 100, 100, 100 }, 30, 3)] // vừa khít: không cần "+N"
        [InlineData(299, new double[] { 100, 100, 100 }, 30, 2)]
        [InlineData(229, new double[] { 100, 100, 100 }, 30, 1)]
        [InlineData(50, new double[] { 100, 100 }, 30, 1)] // câu đầu quá dài: vẫn hiện, khung chat cắt bằng "…"
        [InlineData(50, new double[] { 100 }, 30, 1)]
        [InlineData(500, new double[0], 30, 0)]
        public void OneLineCount_KeepsTheFirstSentences_AndRoomForTheMoreButton(double available, double[] widths, double more, int expected)
        {
            Assert.Equal(expected, Ux3Layout.OneLineCount(available, widths, more));
        }

        [Fact]
        public void LayoutNumbers()
        {
            Assert.Equal(70, Ux3Layout.FirstItemWidth(240, 170));
            Assert.Equal(0, Ux3Layout.FirstItemWidth(100, 170));
            Assert.Equal(240, Ux3Layout.TopCardsMaxHeight(600));
            Assert.Equal(double.PositiveInfinity, Ux3Layout.TopCardsMaxHeight(0));
            Assert.False(Ux3Layout.CanScroll(0, 100, 120)); // đã ở đầu, lăn lên
            Assert.True(Ux3Layout.CanScroll(0, 100, -120));
            Assert.False(Ux3Layout.CanScroll(100, 100, -120)); // đã ở cuối, lăn xuống
            Assert.True(Ux3Layout.CanScroll(100, 100, 120));
            Assert.False(Ux3Layout.CanScroll(0, 0, -120));
        }

        [Fact]
        public void SkillsSection_SharesTheFortyPercentScrollArea_WithTheCards()
        {
            // Chốt 22/12/2026: mục Skill vẽ và vùng thẻ cộng lại không quá 40 % khung chat, nên nằm chung một khung cuộn có trần.
            XDocument doc = XDocument.Load(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml"));
            XNamespace xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
            XElement top = doc.Descendants().Single(e => (string?)e.Attribute(xaml + "Name") == "TopCards");
            Assert.Equal("ScrollViewer", top.Name.LocalName);
            XElement content = Assert.Single(top.Elements());
            foreach (string name in new[] { "SkillsPanel", "StartArea", "ConversationsArea", "HelpArea", "GreetingArea", "DeviceArea", "AdminSkillArea" })
            {
                Assert.Same(content, content.Elements().Single(e => (string?)e.Attribute(xaml + "Name") == name).Parent);
            }

            Assert.Equal("SkillsPanel", (string?)content.Elements().First().Attribute(xaml + "Name"));
            Assert.Equal(0.4, Ux3Limits.TopCardsMaxHeightRatio);
        }

        // ---------------- ý 3: một lúc một bảng ----------------

        [Fact]
        public async Task OpeningOnePanel_ClosesTheOthers_AndKeepsTheTypedText()
        {
            using (ChatViewModel chat = NewChat())
            {
                await SayAsync(chat, "xin chào");
                chat.InputText = "đang gõ dở";

                chat.Help.IsOpen = true;
                chat.IsSkillsPanelOpen = true;
                Assert.False(chat.Help.IsOpen);

                chat.IsPromptLibraryOpen = true;
                Assert.False(chat.IsSkillsPanelOpen);

                chat.Help.IsOpen = true;
                Assert.False(chat.IsPromptLibraryOpen);
                Assert.True(chat.Help.IsOpen);
                Assert.Equal("đang gõ dở", chat.InputText);
            }
        }

        [Fact]
        public async Task TemplateForm_AndItsTypedNumbers_SurviveOpeningAnotherPanel()
        {
            var tracker = new PromptModelTracker(ToolNames.TransactionPrefix);
            tracker.SetSnapshot(PromptModelSnapshot.FromCounts(0, 0, new[] { "Tầng 1" }));
            using (ChatViewModel chat = NewChat())
            {
                chat.AttachPromptTools(tracker, null);
                await SayAsync(chat, "xin chào");
                chat.IsPromptLibraryOpen = true;
                chat.PromptTemplates[0].OpenCommand.Execute(null);
                chat.TemplateForm!.Fields[0].Value = "12,5";

                chat.Help.IsOpen = true;

                Assert.True(chat.HasTemplateForm);
                Assert.Equal("12,5", chat.TemplateForm!.Fields[0].Value);
            }
        }

        [Fact]
        public async Task ConversationList_ClosedByAnotherPanel_KeepsSearchAndTheNameBeingTyped()
        {
            var revit = new HistoryChat(_temp.Path, null, null, () => DateTimeOffset.UtcNow, null);
            revit.History.ActivateDocument(Docs.File("doc:1", "C:\\du-an\\a.rvt"));
            await revit.SayAsync("vẽ tường");
            revit.Chat.NewConversation();
            ConversationListViewModel list = revit.History.Conversations;
            list.IsOpen = true;
            list.Query = "tuong";
            list.Rows.Single().RenameCommand.Execute(null);
            list.Rows.Single().EditText = "Phương án đang gõ";

            revit.Chat.Help.IsOpen = true;
            Assert.False(list.IsOpen);

            list.IsOpen = true;
            Assert.False(revit.Chat.Help.IsOpen);
            Assert.Equal("tuong", list.Query);
            Assert.True(list.Rows.Single().IsRenaming);
            Assert.Equal("Phương án đang gõ", list.Rows.Single().EditText);

            // Khách tự bấm Đóng thì như cũ: mở lại không còn ô đổi tên.
            list.CloseCommand.Execute(null);
            list.IsOpen = true;
            Assert.False(list.Rows.Single().IsRenaming);
        }

        // ---------------- ý 9 và 16 ----------------

        [Fact]
        public async Task EmptyChat_ShowsQuickStart_AfterAMessageShowsTheOneLineInstead()
        {
            using (ChatViewModel chat = NewChat())
            {
                Assert.True(chat.ShowQuickStart);
                Assert.False(chat.ShowSuggestionLine);
                Assert.InRange(chat.PromptSuggestions.Count, 1, 6);
                int messages = chat.Messages.Count;

                chat.PromptSuggestions[0].UseCommand.Execute(null);
                Assert.False(chat.ShowQuickStart); // ô nhập có chữ
                Assert.Equal(messages, chat.Messages.Count); // khối không phải tin nhắn

                await SayAsync(chat, chat.InputText);
                Assert.False(chat.ShowQuickStart);
                Assert.True(chat.ShowSuggestionLine);

                chat.InputText = "x";
                Assert.False(chat.ShowSuggestionLine);
                chat.InputText = string.Empty;
                Assert.True(chat.ShowSuggestionLine);

                chat.NewConversation();
                Assert.True(chat.ShowQuickStart);
                Assert.False(chat.ShowSuggestionLine);
            }
        }

        [Fact]
        public async Task PromptLibraryButton_PointsToQuickStartWhenEmpty_AndOpensTheListAfterwards()
        {
            using (ChatViewModel chat = NewChat())
            {
                int asked = 0;
                chat.QuickStartRequested += (s, e) => asked++;
                chat.Help.IsOpen = true;

                chat.IsPromptLibraryOpen = true;
                Assert.False(chat.IsPromptLibraryOpen);
                Assert.Equal(1, asked);
                Assert.False(chat.Help.IsOpen);
                Assert.True(chat.ShowQuickStartTemplates);
                Assert.False(chat.ShowPromptTemplatesInBar);

                await SayAsync(chat, "xin chào");
                chat.IsPromptLibraryOpen = true;
                Assert.True(chat.IsPromptLibraryOpen);
                Assert.True(chat.ShowPromptTemplatesInBar);
                Assert.Equal(1, asked);

                chat.NewConversation(); // khối hiện lại: danh sách trên ô nhập thôi, không hiện hai nơi
                Assert.False(chat.IsPromptLibraryOpen);
                Assert.False(chat.ShowPromptTemplatesInBar);
            }
        }

        [Fact]
        public async Task Help_PointsToQuickStartOnlyWhileItIsShown()
        {
            using (ChatViewModel chat = NewChat())
            {
                int asked = 0;
                chat.QuickStartRequested += (s, e) => asked++;
                chat.OpenHelpCommand.Execute(null);
                Assert.True(chat.Help.IsOpen);
                Assert.True(chat.Help.PointsToQuickStart);
                Assert.False(chat.Help.ShowExamples);

                chat.Help.ShowQuickStartCommand.Execute(null);
                Assert.False(chat.Help.IsOpen);
                Assert.Equal(1, asked);

                await SayAsync(chat, "xin chào");
                Assert.True(chat.Help.ShowExamples);
            }
        }

        // ---------------- khung chat (XAML) ----------------

        [Fact]
        public void Toolbar_HasTheThreeAlwaysVisibleButtons_AndMoreHasTheOtherThree()
        {
            XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
            XDocument pane = XDocument.Load(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml"));
            XElement toolbar = pane.Descendants().Single(e => (string?)e.Attribute(x + "Name") == "Toolbar");
            Assert.Equal(
                new[] { "Button", "SettingsBar", "ToggleButton", "HistoryBar", "ToggleButton", "Popup" },
                toolbar.Elements().Select(e => e.Name.LocalName));
            Assert.Equal(
                new[] { "{Binding IsSkillsPanelOpen, Mode=TwoWay}", null, "{Binding IsPromptLibraryOpen, Mode=TwoWay}" },
                pane.Descendants().Single(e => (string?)e.Attribute(x + "Name") == "MoreItems").Elements().Select(e => (string?)e.Attribute("IsChecked")));
            Assert.Equal("Thêm ▾", ChatTexts.MoreMenu);
            Assert.Equal("Bắt đầu nhanh", ChatTexts.QuickStartTitle);
            Assert.Equal("+4", ChatTexts.HiddenSuggestions(4));
        }
    }
}
