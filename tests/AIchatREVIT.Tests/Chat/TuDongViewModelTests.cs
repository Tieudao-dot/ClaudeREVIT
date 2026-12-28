using System;
using System.Collections.Generic;
using System.IO;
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
    public sealed class TuDongViewModelTests
    {
        private sealed class Backend : IChatBackend
        {
            public readonly List<ChatTurnRequest> Requests = new List<ChatTurnRequest>();
            public TaskCompletionSource<bool>? Hold;
            public string Reply = "Xong.";

            /// <summary>Báo khi một lượt tới nơi (test đặt lại trước lượt cần chờ).</summary>
            public TaskCompletionSource<bool> Arrived = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public string ModeDescription => string.Empty;

            public async Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                TaskCompletionSource<bool>? hold = Hold; // đọc một lần: test đổi Hold ngay khi thấy lượt đã tới
                Requests.Add(request);
                Arrived.TrySetResult(true);
                if (hold != null)
                {
                    using (cancellationToken.Register(() => hold.TrySetResult(true)))
                    {
                        await hold.Task;
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                }

                sink.AppendText(Reply);
            }

            public void ResetConversation()
            {
            }
        }

        private sealed class Prompts : IChatPrompts
        {
            public bool Answer = true;
            public int Asked;

            public bool Confirm(string title, string message, string confirmText, string cancelText)
            {
                Asked++;
                return Answer;
            }
        }

        private static (ChatViewModel Chat, Backend Backend) Make(IChatPrompts? prompts, IChatPreferencesStore store, AutoTurn auto, IUiDispatcher? ui = null)
        {
            var backend = new Backend();
            var chat = new ChatViewModel(new AutoChatBackend(backend, auto), ui ?? new InlineUiDispatcher(), null, prompts);
            chat.AttachSettings(store, _ => { });
            chat.AttachAuto(auto);
            return (chat, backend);
        }

        private static async Task SendAsync(ChatViewModel chat, string text)
        {
            chat.InputText = text;
            chat.Send();
            await chat.CurrentTurn;
        }

        [Fact]
        public async Task OffByDefault_TheRequestIsExactlyWhatTheUserTyped()
        {
            var (chat, backend) = Make(new Prompts(), new MemoryChatPreferencesStore(), new AutoTurn());
            Assert.False(chat.IsAutoMode);
            await SendAsync(chat, "vẽ tường");
            Assert.Equal("vẽ tường", Assert.Single(backend.Requests).Text);
            Assert.False(backend.Requests[0].Auto);
        }

        [Fact]
        public void TheFirstTickAsksOnce_AndARefusalOrNoPlaceToAsk_LeavesItOff()
        {
            var store = new MemoryChatPreferencesStore();
            var refuse = new Prompts { Answer = false };
            var (chat, _) = Make(refuse, store, new AutoTurn());
            chat.IsAutoMode = true;
            Assert.False(chat.IsAutoMode);
            Assert.Equal(1, refuse.Asked);

            var (silent, _) = Make(null, store, new AutoTurn());
            silent.IsAutoMode = true;
            Assert.False(silent.IsAutoMode);

            var yes = new Prompts();
            var (agreed, _) = Make(yes, store, new AutoTurn());
            agreed.IsAutoMode = true;
            agreed.IsAutoMode = false;
            agreed.IsAutoMode = true;
            Assert.True(agreed.IsAutoMode);
            Assert.Equal(1, yes.Asked);

            // Phiên Revit mới: vẫn tắt, nhưng không hỏi lại lời báo.
            var (next, _) = Make(yes, store, new AutoTurn());
            Assert.False(next.IsAutoMode);
            next.IsAutoMode = true;
            Assert.True(next.IsAutoMode);
            Assert.Equal(1, yes.Asked);
        }

        [Fact]
        public void TheTickIsNeverWrittenToDisk_AndAHandWrittenFileCannotTurnItOn()
        {
            string folder = Path.Combine(Path.GetTempPath(), "aichat-auto-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new ChatPreferencesFile(folder);
                var (chat, _) = Make(new Prompts(), store, new AutoTurn());
                chat.IsAutoMode = true;
                Assert.True(chat.IsAutoMode);
                Assert.Equal("{\"effort\":\"default\",\"autoWarningSeen\":true}", File.ReadAllText(store.Path));

                File.WriteAllText(store.Path, "{\"autoMode\":true,\"auto\":true,\"autoWarningSeen\":true}");
                var (next, _) = Make(new Prompts(), new ChatPreferencesFile(folder), new AutoTurn());
                Assert.False(next.IsAutoMode);
            }
            finally
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }

        [Fact]
        public async Task LockedWhileRunning_TheQueuedMessageKeepsTheState_AndStopTurnsTheSwitchOffAtOnce()
        {
            var auto = new AutoTurn();
            var (chat, backend) = Make(new Prompts(), new MemoryChatPreferencesStore(), auto);
            chat.IsAutoMode = true;
            backend.Hold = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            chat.InputText = "một";
            chat.Send();
            Assert.False(chat.CanToggleAutoMode);
            chat.IsAutoMode = false;
            Assert.True(chat.IsAutoMode);
            chat.InputText = "hai";
            chat.QueueCommand.Execute(null);
            while (backend.Requests.Count == 0)
            {
                await Task.Delay(10);
            }

            Assert.True(auto.IsOn);
            Task first = chat.CurrentTurn;
            backend.Hold.SetResult(true);
            await first;
            await chat.CurrentTurn;
            Assert.Equal(2, backend.Requests.Count);
            Assert.True(backend.Requests[1].Auto);

            backend.Hold = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            chat.InputText = "ba";
            chat.Send();
            while (backend.Requests.Count == 2)
            {
                await Task.Delay(10);
            }

            Task third = chat.CurrentTurn;
            chat.Stop();
            Assert.False(auto.IsOn);
            await third;
        }

        /// <summary>
        /// Chạy tới khi khung chat hết việc, kể cả lượt tự nối và tin xếp hàng. Test đóng vai luồng giao diện: việc của khung chat chỉ chạy trong
        /// Pump, như WpfUiDispatcher xếp việc sau khi hàm đang chạy xong. InlineUiDispatcher thì chạy ngay trên luồng nền, có thể mở lượt sau
        /// trước khi StartTurn của lượt trước kịp ghi CurrentTurn.
        /// </summary>
        internal static async Task RunToIdleAsync(ChatViewModel chat, QueuedUiDispatcher ui)
        {
            do
            {
                await chat.CurrentTurn;
                ui.Pump();
            }
            while (chat.IsRunning);
        }

        [Fact]
        public async Task TheFollowUp_IsSentOnce_CarriesTheState_AndAQueuedMessageGoesFirst()
        {
            var ui = new QueuedUiDispatcher();
            var (chat, backend) = Make(new Prompts(), new MemoryChatPreferencesStore(), new AutoTurn(), ui);
            backend.Reply = "Bạn muốn thêm cửa **không?**";
            chat.IsAutoMode = true;
            ui.Pump();
            chat.InputText = "vẽ";
            chat.Send();
            await RunToIdleAsync(chat, ui);
            Assert.Equal(2, backend.Requests.Count);
            Assert.True(backend.Requests[1].Auto);
            Assert.True(backend.Requests[1].ContinuesTurn);
            Assert.False(backend.Requests[0].ContinuesTurn);
            Assert.Single(chat.Messages, m => m.Role == ChatRole.System && m.Text == ChatTexts.AutoFollowUpShown);
            Assert.Single(chat.Messages, m => m.Role == ChatRole.User);

            backend.Requests.Clear();
            backend.Arrived = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var hold = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            backend.Hold = hold;
            chat.InputText = "một";
            chat.Send();
            chat.InputText = "hai";
            chat.QueueCommand.Execute(null);
            await backend.Arrived.Task;
            backend.Reply = "Được chưa?";
            backend.Hold = null;
            hold.SetResult(true);
            await RunToIdleAsync(chat, ui);
            // "một" kết thúc bằng câu hỏi nhưng có tin chờ: tin chờ đi, không tự gửi cho "một". "hai" cũng hỏi lại và hết tin chờ: tự gửi một lần.
            Assert.Equal(3, backend.Requests.Count);
            Assert.False(backend.Requests[1].ContinuesTurn);
            Assert.StartsWith("hai", backend.Requests[1].Text);
            Assert.True(backend.Requests[2].ContinuesTurn);
        }

        [Theory]
        [InlineData("Xong rồi?", true)]
        [InlineData("Đã vẽ.\nBạn muốn thêm gì nữa không? \n", true)]
        [InlineData("(thêm cửa không?)", true)]
        [InlineData("Thêm cửa không？", true)]
        [InlineData("Bạn hỏi vì sao? Vì tường cao 3000 mm.", false)]
        [InlineData("Xong.", false)]
        [InlineData("", false)]
        public void EndsWithQuestion(string text, bool expected) => Assert.Equal(expected, ChatViewModel.EndsWithQuestion(text));
    }
}
