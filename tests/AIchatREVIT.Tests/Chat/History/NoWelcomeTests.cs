using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Chat.ViewModels;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>Bỏ tin đầu (L1, chủ dự án chốt (a) 15/12/2026): mô tả chế độ rỗng thì không có tin đầu, không bong bóng rỗng, không dấu chấm đơn.</summary>
    public sealed class NoWelcomeTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();
        private readonly ProjectIdentity _a = Docs.File("doc:1", @"C:\Du an\Nha A.rvt");

        public void Dispose() => _temp.Dispose();

        [Fact]
        public void RealBackend_HasEmptyModeDescription()
        {
            Assert.True(string.IsNullOrEmpty(AgentTexts.ModeDescription));
        }

        [Fact]
        public void NewAndResetConversation_WithEmptyDescription_ShowNoMessage()
        {
            var backend = new FakeSessionBackend { ModeDescription = AgentTexts.ModeDescription };
            var revit = new HistoryChat(_temp.Path, backend);
            AssertNoBlankOrDotMessage(revit);
            Assert.Empty(revit.Chat.Messages);
            Assert.Null(revit.Chat.ModeText);

            revit.Chat.NewConversation();
            Assert.Empty(revit.Chat.Messages);
        }

        [Fact]
        public async Task ReopenedHistory_WithEmptyDescription_ShowsOnlyRealMessages()
        {
            var first = new HistoryChat(_temp.Path, new FakeSessionBackend { ModeDescription = "" });
            first.History.ActivateDocument(_a);
            await first.SayAsync("vẽ 4 tường");
            first.History.Flush();

            var second = new HistoryChat(_temp.Path, new FakeSessionBackend { ModeDescription = "" });
            second.History.ActivateDocument(_a);
            AssertNoBlankOrDotMessage(second);
            Assert.Equal(new[] { "vẽ 4 tường", "Đã nghe: vẽ 4 tường" }, second.Chat.Messages.Where(m => !m.Text.StartsWith("Lịch sử trò chuyện đã lưu", StringComparison.Ordinal)).Select(m => m.Text).ToArray()); // trừ thẻ báo của chính lịch sử

            // Cuộc trò chuyện mới rồi mở lại cuộc cũ: vẫn không có tin lạ.
            second.Chat.NewConversation();
            AssertNoBlankOrDotMessage(second);
        }

        [Fact]
        public void SavedHistoryFile_NeverContainsTheModeDescription_SoOldFilesNeedNoMigration()
        {
            // Tin đầu không bao giờ được lưu (ChatHistoryController.Capture bỏ nó), nên file cũ không có câu cũ.
            var backend = new FakeSessionBackend { ModeDescription = "AIchatREVIT chạy Claude Code đã cài trên máy này; thử" };
            var revit = new HistoryChat(_temp.Path, backend);
            revit.History.ActivateDocument(_a);
            revit.Chat.Messages.Add(new ChatMessageViewModel(ChatRole.User, "xin chào"));
            revit.History.Flush();
            string all = string.Concat(Directory.GetFiles(_temp.Path, "*.json", SearchOption.AllDirectories).Select(File.ReadAllText));
            Assert.Contains("xin chào", all);
            Assert.DoesNotContain("Claude Code", all);
        }

        [Fact]
        public void EchoBackend_KeepsItsWelcome_InNewAndReopenedConversations()
        {
            var echo = new EchoChatBackend();
            Assert.NotEmpty(echo.ModeDescription);
            var chat = new ChatViewModel(echo, new InlineUiDispatcher());
            ChatMessageViewModel first = Assert.Single(chat.Messages);
            Assert.Equal(echo.ModeDescription + ".", first.Text);
            Assert.Equal(echo.ModeDescription, chat.ModeText);
            chat.NewConversation();
            Assert.Equal(echo.ModeDescription + ".", Assert.Single(chat.Messages).Text);
        }

        private static void AssertNoBlankOrDotMessage(HistoryChat revit)
        {
            Assert.DoesNotContain(revit.Chat.Messages, m => string.IsNullOrWhiteSpace(m.Text) || m.Text.Trim() == ".");
        }
    }
}
