using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>
    /// Chủ dự án chốt 23/12/2026: thẻ câu hỏi của trợ lý luôn có nhãn cố định do add-in ghi; thẻ xin phép thật không bao giờ có.
    /// </summary>
    public sealed class QuestionLabelTests
    {
        private static ApprovalCardViewModel NewCard() => new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);

        private static UserDialogTools Tools(ApprovalCardViewModel card)
        {
            var broker = new QuestionBroker(ChatTexts.WindowClose, TimeSpan.FromSeconds(30));
            broker.Attach(card);
            return new UserDialogTools(broker, new ChoiceLog());
        }

        private static Task<McpToolResult> Ask(ApprovalCardViewModel card, string question, params string[] options) =>
            Tools(card).CallToolAsync("ask_user", JsonValue.NewObject().Add("question", question).Add("options", JsonValue.ArrayOf(options)), CancellationToken.None);

        private static ConfirmationText Delete() =>
            SafetyTexts.Confirmation(new WriteIntent(ToolNames.DeleteElements, 12, true, "Xoá 12 tường ở Level 1."));

        private static ApprovalRequest RealDelete()
        {
            ConfirmationText text = Delete();
            return new ApprovalRequest(text.Title, text.Instruction, text.Content, text.Lines, new[] { SafetyTexts.ConfirmYes, SafetyTexts.ConfirmNo }, 1);
        }

        [Fact]
        public async Task AQuestionWithTheWordsOfARealDeleteCard_IsLabelled_AndTheRealCardIsNot()
        {
            ApprovalCardViewModel card = NewCard();
            ConfirmationText text = Delete();

            Task<McpToolResult> question = Ask(card, text.Instruction, SafetyTexts.ConfirmYes, SafetyTexts.ConfirmNo);
            Assert.True(card.ShowsQuestionLabel);
            card.Choose(1);
            await question;
            Assert.False(card.ShowsQuestionLabel);

            Task<ApprovalResponse> real = card.Present(RealDelete(), CancellationToken.None)!;
            Assert.Equal(text.Instruction, card.Instruction);
            Assert.False(card.ShowsQuestionLabel);
            card.Choose(1);
            await real;
        }

        [Theory]
        [InlineData("Đồng ý xoá?\n\n\n\n\n\n\n\n\n\n\n\nBạn có đồng ý xoá không?")]
        [InlineData("\u2028\u2029\u202E\r\nXoá?")]
        [InlineData("long")]
        public async Task NothingInTheQuestionTurnsTheLabelOff(string question)
        {
            ApprovalCardViewModel card = NewCard();
            string text = question == "long" ? new string('x', ToolLimits.MaxQuestionLength) : question;
            string option = new string('W', ToolLimits.MaxOptionLength);

            Task<McpToolResult> call = Ask(card, text, option, option, option, option);

            Assert.True(card.ShowsQuestionLabel);
            Assert.DoesNotContain('\n', card.Instruction);
            card.Dismiss();
            await call;
        }

        [Fact]
        public async Task TheLabelFollowsTheCardThatIsShowing_ThroughTheQueueAndNotices()
        {
            ApprovalCardViewModel card = NewCard();
            var changes = new System.Collections.Generic.List<bool>();
            card.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(ApprovalCardViewModel.ShowsQuestionLabel))
                {
                    changes.Add(card.ShowsQuestionLabel);
                }
            };

            Task<ApprovalResponse> notice = card.Present(
                new ApprovalRequest(string.Empty, "tin", string.Empty, new string[0], new[] { ChatTexts.NoticeClose }, 0, isNotice: true), CancellationToken.None)!;
            Assert.False(card.ShowsQuestionLabel);
            Task<McpToolResult> question = Ask(card, "?", "a", "b"); // chen lên thẻ báo tin
            Task<ApprovalResponse> real = card.Present(RealDelete(), CancellationToken.None)!;
            Assert.True(card.ShowsQuestionLabel);

            card.Choose(0); // câu hỏi xong, thẻ xoá lên thay: nhãn phải tắt
            await question;
            Assert.False(card.ShowsQuestionLabel);
            Assert.True(card.IsOpen);
            Assert.False(changes.Last());

            card.Choose(1);
            await real;
            card.Dismiss();
            await notice;
            Assert.False(card.ShowsQuestionLabel);
        }

        /// <summary>Chiều ngược: thẻ xoá thật đang hiện, câu hỏi xếp sau. Nhãn chỉ bật khi câu hỏi lên thay, và tên khung thẻ đổi theo.</summary>
        [Fact]
        public async Task ARealCardFirst_ThenAQueuedQuestion_TheLabelAndTheCardNameSwitchOnlyWhenTheQuestionShows()
        {
            ApprovalCardViewModel card = NewCard();
            var names = new System.Collections.Generic.List<string>();
            card.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(ApprovalCardViewModel.CardName))
                {
                    names.Add(card.CardName);
                }
            };

            Task<ApprovalResponse> real = card.Present(RealDelete(), CancellationToken.None)!;
            Task<McpToolResult> question = Ask(card, "?", "a", "b");
            Assert.False(card.ShowsQuestionLabel);
            Assert.Equal(ChatTexts.ApprovalCardName, card.CardName);

            card.Choose(1);
            await real;
            Assert.True(card.ShowsQuestionLabel);
            Assert.Equal(ChatTexts.QuestionCardLabel, card.CardName);
            Assert.Equal(ChatTexts.QuestionCardLabel, names.Last());

            card.Dismiss();
            await question;
            Assert.False(card.ShowsQuestionLabel);
            Assert.Equal(ChatTexts.ApprovalCardName, names.Last());
        }

        [Fact]
        public void TheCardFrame_TakesItsScreenReaderNameFromTheViewModel()
        {
            XDocument xaml = XDocument.Load(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ApprovalCard.xaml"));
            XElement frame = Assert.Single(xaml.Descendants(), e => e.Attribute("AutomationProperties.Name")?.Value == "{Binding CardName}");
            Assert.Equal("Border", frame.Name.LocalName);
        }

        [Fact]
        public async Task ThePaneCard_NeverShowsTheLabel()
        {
            ApprovalCardViewModel card = NewCard();
            Task<ApprovalResponse> undo = card.Present(
                new ApprovalRequest(string.Empty, "hoàn tác?", string.Empty, new string[0], new[] { "a", "b" }, 1, inChatPane: true), CancellationToken.None)!;
            Assert.False(card.ShowsQuestionLabel);
            card.Dismiss();
            await undo;
        }

        /// <summary>Chỉ <see cref="QuestionBroker"/> đặt loại "câu hỏi": không thẻ nào khác của add-in mang nhãn được.</summary>
        [Fact]
        public void OnlyTheQuestionBroker_MarksACardAsAQuestion()
        {
            string[] users = Directory.GetFiles(RepoLayout.PathOf("src"), "*.cs", SearchOption.AllDirectories)
                .Where(f => Regex.IsMatch(File.ReadAllText(f), @"isQuestion:\s*true"))
                .Select(f => Path.GetFileName(f)!)
                .ToArray();
            Assert.Equal(new[] { "QuestionBroker.cs" }, users);
        }

        /// <summary>WPF không chạy ở đây: kiểm XAML để nhãn nằm trên đầu cửa sổ thẻ, ngoài vùng cuộn, chữ cố định.</summary>
        [Fact]
        public void TheLabel_SitsOutsideTheScrolledArea_AndItsTextIsFixed()
        {
            XDocument xaml = XDocument.Load(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "CardWindow.xaml"));
            XElement label = Assert.Single(xaml.Descendants(), e => ((string?)e.Attribute("Text"))?.Contains(nameof(ChatTexts.QuestionCardLabel)) == true);
            Assert.Equal("{x:Static chat:ChatTexts.QuestionCardLabel}", (string?)label.Attribute("Text"));
            Assert.DoesNotContain(label.Ancestors(), a => a.Name.LocalName == "ScrollViewer");

            XElement header = label.Parent!;
            Assert.Equal("Top", (string?)header.Attribute("DockPanel.Dock"));
            Assert.Contains("Approval.ShowsQuestionLabel", (string?)header.Attribute("Visibility"));
            Assert.Contains("FallbackValue=Collapsed", (string?)header.Attribute("Visibility"));
            Assert.Equal("DockPanel", header.Parent!.Name.LocalName);
            Assert.Same(header, header.Parent.Elements().First());
            Assert.Equal("Câu hỏi của AIchatREVIT", ChatTexts.QuestionCardLabel);
        }
    }
}
