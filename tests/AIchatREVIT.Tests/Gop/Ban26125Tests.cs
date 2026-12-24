using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Chat;
using AIchatREVIT.Tests.Chat.History;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Gop
{
    /// <summary>
    /// Bản thử 26.12.5: chỗ giao nhau giữa lịch sử trò chuyện (thư mục dự án + "không đè") và nhãn thẻ câu hỏi, tự nén.
    /// </summary>
    public sealed class Ban26125Tests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();
        private readonly ProjectIdentity _file = Docs.File("doc:1", @"C:\Du an\Nha A.rvt");

        public void Dispose() => _temp.Dispose();

        private string Data => Path.Combine(_temp.Path, "data");

        private static string Line(string type, string subtype, string rest) =>
            "{\"type\":\"" + type + "\",\"subtype\":\"" + subtype + "\"," + rest + "}";

        private (ChatViewModel Chat, ChatHistoryController History, FakeLauncher Launcher) Revit(params string[] lines)
        {
            var launcher = new FakeLauncher(p => Task.Run(() =>
            {
                foreach (string line in lines)
                {
                    p.WriteLine(line);
                }

                p.Exit(0);
            }));
            var backend = new ClaudeCodeBackend(new FixedInstallation(new ClaudeVersion(2, 1, 340)), launcher,
                new ClaudeWorkspace(Path.Combine(_temp.Path, "claude")), new ClaudeCodeOptions { StartupTimeout = TimeSpan.FromSeconds(30) });
            var chat = new ChatViewModel(backend, new InlineUiDispatcher());
            var history = new ChatHistoryController(new ChatHistoryStore(Data), new ChatHistorySettingsFile(Data), new ClaudeSessionMemory(backend));
            chat.AttachHistory(history);
            history.ActivateDocument(_file);
            return (chat, history, launcher);
        }

        private static async Task SendAsync(ChatViewModel chat, string text)
        {
            chat.InputText = text;
            Assert.True(chat.CanSend, chat.StatusText);
            chat.Send();
            Task turn = chat.CurrentTurn;
            Assert.Same(turn, await Task.WhenAny(turn, Task.Delay(TimeSpan.FromSeconds(60))));
            await turn;
        }

        /// <summary>Lượt có tự nén được lưu; mở lại Revit thì hiện lại và nối đúng phiên, vẫn với cài đặt bật tự nén.</summary>
        [Fact]
        public async Task ACompactedChat_IsSaved_AndResumesTheSameSessionWithCompactionStillOn()
        {
            var first = Revit(StreamSamples.Init,
                Line("system", "status", "\"status\":\"compacting\""),
                Line("system", "status", "\"status\":null,\"compact_result\":\"success\""),
                Line("system", "compact_boundary", "\"compact_metadata\":{\"trigger\":\"auto\",\"pre_tokens\":180000}"),
                "{\"type\":\"user\",\"isSynthetic\":true,\"message\":{\"role\":\"user\",\"content\":\"FAKE SUMMARY\"}}",
                StreamSamples.MessageStart, StreamSamples.TextDelta("Đã vẽ."), StreamSamples.ResultSuccess);
            await SendAsync(first.Chat, "vẽ tiếp");
            first.History.Flush();
            first.Chat.Dispose();

            var second = Revit(StreamSamples.Init, StreamSamples.ResultSuccess);
            string[] shown = second.Chat.Messages.Select(m => m.Text).ToArray();
            Assert.Contains("vẽ tiếp", shown);
            Assert.Contains("Đã vẽ.", shown);
            Assert.Single(shown, t => t == AgentTexts.NoticeCompacted);
            Assert.DoesNotContain(shown, t => t.Contains("FAKE SUMMARY"));

            await SendAsync(second.Chat, "nữa");
            var args = second.Launcher.Last.Spec.Arguments.ToList();
            Assert.Equal(StreamSamples.SessionId, args[args.IndexOf("--resume") + 1]);
            Assert.Equal(ClaudeCommandLine.ChatSettings, args[args.IndexOf("--settings") + 1]);
            second.Chat.Dispose();
        }

        private sealed class Waiter : IApprovalWaiter
        {
            public Action WhileOpen = () => { };

            public bool Wait(Task task, TimeSpan timeout)
            {
                WhileOpen();
                return task.IsCompleted;
            }
        }

        /// <summary>
        /// File lịch sử hỏng khi mở, rồi trợ lý đang hỏi: nút xoá lịch sử không xoá gì; thẻ xoá thật sau đó không mang nhãn câu hỏi
        /// và xoá cả bản giữ.
        /// </summary>
        [Fact]
        public async Task DamagedHistory_ThenAQuestionCard_ThenTheRealDeleteCard()
        {
            var seed = new ChatHistoryStore(Data);
            string code = _file.HistoryCode!;
            var record = new ChatHistoryRecord { CreationGuid = _file.CreationGuid };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "cau cu", false));
            seed.Save(code, record);
            File.Move(seed.PathOf(code), seed.DamagedPathOf(code));
            File.WriteAllText(seed.PathOf(code), "{cut", new UTF8Encoding(false));
            byte[] kept = File.ReadAllBytes(seed.DamagedPathOf(code));

            var waiter = new Waiter();
            var prompts = new CardPrompts(waiter);
            var chat = new ChatViewModel(new FakeSessionBackend(), new InlineUiDispatcher(), null, prompts);
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            chat.AttachApproval(card);
            prompts.Attach(card);
            var history = new ChatHistoryController(new ChatHistoryStore(Data), new MemoryChatHistorySettings(), null);
            chat.AttachHistory(history);
            history.ActivateDocument(_file);
            Assert.Contains(chat.Messages, m => m.Text == ChatTexts.HistoryDamagedOlderCopy);

            var broker = new QuestionBroker(ChatTexts.WindowClose, TimeSpan.FromSeconds(30));
            broker.Attach(card);
            var tools = new UserDialogTools(broker, new ChoiceLog());
            Task<AIchatREVIT.Mcp.McpToolResult> question = tools.CallToolAsync("ask_user",
                JsonValue.NewObject().Add("question", "Xoá lịch sử?").Add("options", JsonValue.ArrayOf(new[] { "Đồng ý", "Không" })),
                CancellationToken.None);
            Assert.True(card.ShowsQuestionLabel);

            history.ClearProjectCommand.Execute(null);

            Assert.True(card.ShowsQuestionLabel);
            Assert.Equal(kept, File.ReadAllBytes(seed.DamagedPathOf(code)));
            Assert.True(File.Exists(seed.PathOf(code)));
            card.Choose(0); // "Đồng ý" của câu hỏi chỉ trả chữ cho trợ lý
            await question;
            Assert.True(File.Exists(seed.DamagedPathOf(code)));

            bool sawCard = false;
            waiter.WhileOpen = () =>
            {
                sawCard = true;
                Assert.False(card.ShowsQuestionLabel);
                Assert.Equal(ChatTexts.ApprovalCardName, card.CardName);
                card.Choose(0);
            };
            history.ClearProjectCommand.Execute(null);

            Assert.True(sawCard);
            Assert.False(File.Exists(seed.PathOf(code)));
            Assert.False(File.Exists(seed.DamagedPathOf(code)));
            chat.Dispose();
        }
    }
}
