using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>Thẻ "Cuộc mới" (đang trả lời): sau khi khách đồng ý, khung chat đã sang cuộc / file khác thì không làm gì.</summary>
    public sealed partial class LichSu2Tests
    {
        private sealed class WhileAsking : IChatPrompts
        {
            public Action? Meanwhile { get; set; }

            public int Asked { get; private set; }

            public bool Confirm(string title, string message, string confirmText, string cancelText)
            {
                Asked++;
                Meanwhile?.Invoke();
                return true;
            }
        }

        private static void Finish(Rig rig)
        {
            rig.Backend.Gate!.SetResult(true);
            Assert.True(SpinWait.SpinUntil(
                () =>
                {
                    rig.Queue.Pump();
                    return !rig.Chat.IsRunning && rig.Chat.CurrentTurn.IsCompleted;
                },
                TimeSpan.FromSeconds(20)));
            rig.Queue.Pump();
            rig.Backend.Gate = null;
        }

        private static void Start(Rig rig, string text)
        {
            rig.Backend.Gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            rig.Chat.InputText = text;
            rig.Chat.Send();
            rig.Queue.Pump();
            Assert.True(rig.Chat.IsRunning);
        }

        private void Press(Rig rig)
        {
            rig.Chat.NewConversationCommand.Execute(null);
            rig.Queue.Pump();
        }

        [Fact]
        public async Task TheNewConversationCard_DoesNothing_WhenTheChatMovedToAnotherFile()
        {
            await SeedAsync(_b, "b", Max);
            var prompts = new WhileAsking();
            var rig = new Rig(_temp.Path, prompts);
            rig.Go(_a);
            Start(rig, "a1");
            rig.Go(_b); // chờ lượt xong mới đổi
            prompts.Meanwhile = () => Finish(rig);
            Press(rig);

            Assert.Equal(1, prompts.Asked);
            Assert.Equal(new[] { "b" + Max }, rig.ShownFromUser);
            Assert.Equal(Max - 1, rig.History.ArchivedCount);
            Assert.Equal(Max, OnDisk(_b).Count);
        }

        [Fact]
        public async Task TheNewConversationCard_DoesNothing_WhenAnotherConversationWasOpened()
        {
            var prompts = new WhileAsking();
            var rig = new Rig(_temp.Path, prompts);
            rig.Go(_a);
            await rig.SayAsync("cu");
            rig.New();
            Start(rig, "moi");
            prompts.Meanwhile = () =>
            {
                Finish(rig);
                rig.History.Conversations.IsOpen = true;
                rig.History.Conversations.Rows.First(r => !r.IsCurrent).OpenCommand.Execute(null);
                rig.Queue.Pump();
            };
            Press(rig);

            Assert.Equal(new[] { "cu" }, rig.ShownFromUser);
            Assert.Equal(1, rig.History.ArchivedCount);
        }

        [Fact]
        public void TheNewConversationCard_StillWorks_WhenOnlyTheTurnFinished()
        {
            var prompts = new WhileAsking();
            var rig = new Rig(_temp.Path, prompts);
            rig.Go(_a);
            Start(rig, "a1");
            prompts.Meanwhile = () => Finish(rig);
            Press(rig);

            Assert.Empty(rig.ShownFromUser);
            Assert.Equal(1, rig.History.ArchivedCount);
        }

        [Fact]
        public void TheNewConversationCard_WhileStillRunning_ActsOnThatFile_ThenSwitches()
        {
            var prompts = new WhileAsking();
            var rig = new Rig(_temp.Path, prompts);
            rig.Go(_a);
            Start(rig, "a1");
            rig.Go(_b);
            Press(rig);
            rig.Backend.Gate!.SetResult(true);

            Assert.Contains("a1", OnDisk(_a));
            Assert.Equal(_b.HistoryCode, rig.History.ActiveProject!.HistoryCode);
        }
    }
}
