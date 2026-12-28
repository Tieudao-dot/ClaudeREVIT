using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.Settings;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Chat.History;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>Bước test chế độ "Tự động": lượt tự làm tiếp không đi khi đang "Xem trước"; không thành "câu gần nhất" của khách.</summary>
    public sealed class TuDongReviewViewModelTests
    {
        private sealed class Asking : IChatBackend
        {
            public readonly List<ChatTurnRequest> Requests = new List<ChatTurnRequest>();

            public string ModeDescription => string.Empty;

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                Requests.Add(request);
                sink.AppendText("Làm thật không?");
                return Task.CompletedTask;
            }

            public void ResetConversation()
            {
            }
        }

        private sealed class Yes : IChatPrompts
        {
            public bool Confirm(string title, string message, string confirmText, string cancelText) => true;
        }

        private static (ChatViewModel Chat, Asking Backend, QueuedUiDispatcher Ui) Make()
        {
            var auto = new AutoTurn();
            var ui = new QueuedUiDispatcher();
            var backend = new Asking();
            var chat = new ChatViewModel(new AutoChatBackend(backend, auto), ui, null, new Yes());
            chat.AttachSettings(new MemoryChatPreferencesStore(), _ => { });
            chat.AttachAuto(auto);
            chat.IsAutoMode = true;
            ui.Pump();
            return (chat, backend, ui);
        }

        [Fact]
        public async Task WithPreviewOn_NoFollowUpIsSent()
        {
            var (chat, backend, ui) = Make();
            chat.AttachPreview(new DelegateChatPreviewSession(_ => { }, () => new string[0]));
            chat.TogglePreviewCommand.Execute(null);
            chat.InputText = "vẽ";
            chat.Send();
            await TuDongViewModelTests.RunToIdleAsync(chat, ui);

            ChatTurnRequest only = Assert.Single(backend.Requests);
            Assert.True(only.Auto);
            Assert.True(only.Preview);
        }

        [Fact]
        public async Task TheAddinsOwnMessage_IsNeverTheUsersLastMessage()
        {
            var (chat, backend, ui) = Make();
            chat.InputText = "vẽ tường";
            chat.Send();
            await TuDongViewModelTests.RunToIdleAsync(chat, ui);
            Assert.Equal(2, backend.Requests.Count);
            Assert.Equal(ChatTexts.AutoFollowUpShown, Assert.Single(chat.Messages, m => m.TypedText == ChatTexts.AutoFollowUpShown).Text);
            Assert.Equal("vẽ tường", Assert.Single(chat.Messages, m => m.Role == ChatRole.User).Text);
        }
    }
}
