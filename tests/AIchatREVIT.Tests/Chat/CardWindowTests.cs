using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.Settings;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>Feedback cụm 1: thẻ ở cửa sổ riêng (F1), câu hỏi và điều tự chọn (F3).</summary>
    public sealed class CardWindowTests
    {
        private static ApprovalRequest Question(params string[] options) =>
            new ApprovalRequest(string.Empty, "hỏi", string.Empty, new string[0], options.Concat(new[] { "Đóng" }).ToArray(), options.Length);

        private static ApprovalRequest Gate() =>
            new ApprovalRequest("t", "xoá?", "c", new string[0], new[] { "Đồng ý", "Không" }, 1);

        private static ApprovalRequest Notice() =>
            new ApprovalRequest(string.Empty, "tin", "c", new string[0], new[] { "Đóng" }, 0, isNotice: true);

        private sealed class Rig : IDisposable
        {
            public Rig()
            {
                Chat = new ChatViewModel(Backend, new InlineUiDispatcher());
                Card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
                Chat.AttachApproval(Card);
                Chat.Desk.AttachChoices(Choices);
                Chat.Desk.AttentionRequested += sound => Attention.Add(sound);
                Chat.Desk.ReportRequested += (s, e) => Reports++;
                Chat.Desk.ShowWindowRequested += (s, e) => Shows++;
            }

            public ScriptedBackend Backend { get; } = new ScriptedBackend();

            public ChatViewModel Chat { get; }

            public ApprovalCardViewModel Card { get; }

            public ChoiceLog Choices { get; } = new ChoiceLog();

            public List<bool> Attention { get; } = new List<bool>();

            public int Reports { get; private set; }

            public int Shows { get; private set; }

            public void Dispose() => Chat.Dispose();
        }

        private sealed class ScriptedBackend : IChatBackend
        {
            public Func<IChatTurnSink, CancellationToken, Task> Turn { get; set; } = (sink, token) => Task.CompletedTask;

            public string ModeDescription => string.Empty;

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken) => Turn(sink, cancellationToken);

            public void ResetConversation()
            {
            }
        }

        // ---------------------------------------------------------------- F1: cửa sổ thẻ

        [Fact]
        public async Task ClosingTheWindow_IsNo_NeverYes()
        {
            using (var rig = new Rig())
            {
                Task<ApprovalResponse> answer = rig.Card.Present(Gate(), CancellationToken.None)!;
                Assert.Equal(CardDeskContent.Card, rig.Chat.Desk.Content);
                Assert.True(rig.Chat.Desk.IsWaiting);

                rig.Chat.Desk.CloseRequested();

                Assert.Equal(1, (await answer).Choice);
                Assert.Equal(CardDeskContent.None, rig.Chat.Desk.Content);
                Assert.False(rig.Chat.Desk.ShowBar);
            }
        }

        [Fact]
        public async Task ClosingTheWindow_DismissesOnlyTheShownCard_TheNextOneStaysAsking()
        {
            using (var rig = new Rig())
            {
                Task<ApprovalResponse> first = rig.Card.Present(Gate(), CancellationToken.None)!;
                Task<ApprovalResponse> second = rig.Card.Present(Gate(), CancellationToken.None)!;

                rig.Chat.Desk.CloseRequested();

                Assert.Equal(1, (await first).Choice);
                Assert.False(second.IsCompleted);
                Assert.Equal(CardDeskContent.Card, rig.Chat.Desk.Content);
            }
        }

        [Fact]
        public async Task WhenTheWindowCannotBeShown_EveryWaitingCardIsNo()
        {
            using (var rig = new Rig())
            {
                Task<ApprovalResponse> first = rig.Card.Present(Gate(), CancellationToken.None)!;
                Task<ApprovalResponse> second = rig.Card.Present(Gate(), CancellationToken.None)!;

                rig.Chat.Desk.WindowFailed();

                Assert.Equal(-1, (await first).Choice);
                Assert.Equal(-1, (await second).Choice);
            }
        }

        [Fact]
        public async Task TheApprovalBroker_WithAFailingWindow_RefusesTheWrite()
        {
            using (var rig = new Rig())
            {
                rig.Chat.Desk.ContentChanged += (s, e) => rig.Chat.Desk.WindowFailed();
                var broker = new ApprovalBroker(TimeSpan.FromSeconds(10));
                broker.Attach(rig.Card, null);

                ApprovalResponse answer = await Task.Run(() => broker.Ask(Gate()));

                Assert.NotEqual(0, answer.Choice);
            }
        }

        [Fact]
        public void TheSoundAndFlash_ComeForCards_NotForNotices_AndRespectTheSetting()
        {
            using (var rig = new Rig())
            {
                rig.Card.Present(Notice(), CancellationToken.None);
                Assert.Empty(rig.Attention);

                rig.Card.Present(Gate(), CancellationToken.None);
                Assert.Equal(new[] { true }, rig.Attention);

                rig.Chat.Settings.AnswerSoundEnabled = false;
                rig.Card.DeclineAll();
                rig.Card.Present(Gate(), CancellationToken.None);
                Assert.Equal(new[] { true, false }, rig.Attention);
            }
        }

        [Fact]
        public void TryingToSendWhileACardWaits_BringsTheWindowForward()
        {
            using (var rig = new Rig())
            {
                rig.Card.Present(Gate(), CancellationToken.None);
                rig.Chat.InputText = "vẽ tường";

                rig.Chat.Send();

                Assert.Equal(1, rig.Shows);
                Assert.Equal("vẽ tường", rig.Chat.InputText);
            }
        }

        [Fact]
        public void TheMuteSetting_IsSavedOnlyWhenOff_AndDefaultsToSoundOn()
        {
            string folder = Path.Combine(Path.GetTempPath(), "aichat-mute-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new ChatPreferencesFile(folder);
                Assert.False(store.Load().MuteAnswerSound);
                store.Save(ChatPreferences.Default);
                Assert.DoesNotContain("muteAnswerSound", File.ReadAllText(store.Path));
                store.Save(ChatPreferences.Default.WithMuteAnswerSound(true));
                Assert.True(store.Load().MuteAnswerSound);
                Assert.True(store.Load().WithModel("sonnet").WithFontScale(125).MuteAnswerSound);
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
        public void TheWindowPosition_IsRemembered_UnlessItLeftTheScreen()
        {
            var memory = new WindowPlacementMemory();
            Assert.False(memory.TryGet(420, 0, 0, 1920, 1080, out _, out _));

            memory.Remember(100, 200);
            Assert.True(memory.TryGet(420, 0, 0, 1920, 1080, out double left, out double top));
            Assert.Equal((100d, 200d), (left, top));

            memory.Remember(2500, 200); // màn hình phụ đã rút
            Assert.False(memory.TryGet(420, 0, 0, 1920, 1080, out _, out _));
            memory.Remember(double.NaN, 1);
            Assert.False(memory.TryGet(420, 0, 0, 1920, 1080, out _, out _));
        }

        [Fact]
        public void TheWindows_AreModeless_NeverDefaultButton_AndCloseMeansNo()
        {
            string card = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "CardWindow.xaml"));
            string code = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "CardWindow.xaml.cs"));
            string host = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "CardWindows.cs"));
            Assert.DoesNotContain("IsDefault", card);
            Assert.DoesNotContain("Hyperlink", card);
            Assert.Contains("ShowActivated=\"False\"", card);
            Assert.DoesNotContain("ShowDialog", host);
            Assert.Contains("e.Cancel = true", code);
            Assert.Contains("_desk.CloseRequested", code);
            Assert.DoesNotContain(".Choose(", code + host);
            string pane = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml"));
            // Khung chat chỉ hiện thẻ của khung chat (hoàn tác); cửa sổ chỉ hiện thẻ của cửa sổ.
            Assert.Contains("DataContext=\"{Binding Approval}\" Visibility=\"{Binding ShowsInPane,", pane);
            Assert.Contains("Visibility=\"{Binding ShowsInWindow,", card);
            Assert.Contains("views:WaitingBar", pane);
        }

        [Fact]
        public void EveryAttemptToSend_BringsTheWindowForward_NotOnlyTheFirst()
        {
            using (var rig = new Rig())
            {
                rig.Card.Present(Gate(), CancellationToken.None);
                rig.Chat.InputText = "vẽ tường";

                rig.Chat.Send();
                rig.Chat.Send();

                Assert.Equal(2, rig.Shows);
            }
        }

        [Fact]
        public async Task AFailedWindow_SaysSoInTheChat()
        {
            using (var rig = new Rig())
            {
                Task<ApprovalResponse> answer = rig.Card.Present(Gate(), CancellationToken.None)!;

                rig.Chat.Desk.WindowFailed();

                Assert.Equal(-1, (await answer).Choice);
                Assert.Equal(ChatTexts.CardWindowFailed, rig.Chat.Messages.Last().Text);
            }
        }

        [Fact]
        public void AFailedWindowForANotice_PutsTheNoticeInTheChat()
        {
            using (var rig = new Rig())
            {
                rig.Card.Present(Notice(), CancellationToken.None);

                rig.Chat.Desk.WindowFailed();

                Assert.Equal("tin\nc", rig.Chat.Messages.Last().Text);
                Assert.False(rig.Card.IsOpen);
            }
        }

        [Fact]
        public void TheWindowHost_RecoversFromAWindowClosedBehindItsBack()
        {
            // Chỉ CI Windows chạy được WPF; ở đây canh mã nguồn.
            string code = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "CardWindow.xaml.cs"));
            string host = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "CardWindows.cs"));
            Assert.Contains("window.Closed += OnCardClosed", host);
            Assert.Contains("window.Closed -= OnCardClosed", host);
            Assert.True(host.IndexOf("_card = window;", StringComparison.Ordinal) < host.IndexOf("window.Show();", StringComparison.Ordinal));
            Assert.Contains("!_closingByCode && _desk.Content != CardDeskContent.None", code);
            Assert.Contains("desk.ReportCleared += OnReportCleared", host);
        }

        [Fact]
        public async Task NewConversationDuringATurn_OpensNoReportForTheThrownAwayChat()
        {
            using (var rig = new Rig())
            {
                UserDialogTools tools = Tools(rig);
                var recorded = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                rig.Backend.Turn = async (sink, token) =>
                {
                    await tools.CallToolAsync("record_choice", JsonValue.NewObject().Add("choice", "x"), token);
                    recorded.SetResult(true);
                    await Task.Delay(Timeout.Infinite, token);
                };
                rig.Chat.InputText = "tự chọn đi";
                rig.Chat.Send();
                await recorded.Task;
                Task turn = rig.Chat.CurrentTurn;

                rig.Chat.NewConversation();
                await turn;

                Assert.Equal(0, rig.Reports);
                Assert.False(rig.Chat.Desk.HasReport);
            }
        }

        [Fact]
        public async Task AskUser_Stop_RemovesTheQuestion_AndAGateCardQueuedBehindIt()
        {
            using (var rig = new Rig())
            {
                var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                rig.Backend.Turn = async (sink, token) => await release.Task;
                rig.Chat.InputText = "vẽ";
                rig.Chat.Send();
                Task<McpToolResult> call = Tools(rig).CallToolAsync("ask_user", Ask("?", "Đồng ý", "Không"), CancellationToken.None);
                Task<ApprovalResponse> gate = rig.Card.Present(Gate(), CancellationToken.None)!;

                rig.Chat.Stop();

                Assert.Equal(UserDialogTools.NoAnswerText, (await call).Text);
                Assert.Equal(-1, (await gate).Choice);
                Assert.False(rig.Card.IsOpen);
                release.SetResult(true);
            }
        }

        [Fact]
        public async Task AnsweringAQuestionWithAgreeWording_ApprovesNothing()
        {
            using (var rig = new Rig())
            {
                Task<McpToolResult> call = Tools(rig).CallToolAsync("ask_user", Ask("Xoá?", "Đồng ý", "Không"), CancellationToken.None);
                Task<ApprovalResponse> gate = rig.Card.Present(Gate(), CancellationToken.None)!;

                rig.Card.Choose(0); // khách trả lời câu hỏi của trợ lý

                Assert.Contains("Đồng ý", (await call).Text);
                Assert.False(gate.IsCompleted);
                rig.Chat.Desk.CloseRequested();
                Assert.Equal(1, (await gate).Choice);
            }
        }

        [Fact]
        public async Task ClosingThePreviewWindow_IsDismiss_NeverRunsThePlan()
        {
            using (var rig = new Rig())
            {
                int turns = 0;
                rig.Backend.Turn = (sink, token) =>
                {
                    Interlocked.Increment(ref turns);
                    return Task.CompletedTask;
                };
                rig.Chat.AttachPreview(new DelegateChatPreviewSession(preview => { }, () => new[] { "24 tường" }));
                rig.Chat.IsPreviewMode = true;
                rig.Chat.InputText = "vẽ nhà";
                rig.Chat.Send();
                await rig.Chat.CurrentTurn;
                Assert.Equal(CardDeskContent.Preview, rig.Chat.Desk.Content);

                int messages = rig.Chat.Messages.Count;

                rig.Chat.Desk.CloseRequested();

                Assert.False(rig.Chat.HasPreviewCard);
                Assert.False(rig.Chat.IsRunning);
                Assert.Equal(messages, rig.Chat.Messages.Count);
                Assert.Equal(CardDeskContent.None, rig.Chat.Desk.Content);
                Assert.Equal(1, turns);
            }
        }

        [Fact]
        public void TheCardWindow_SwallowsEnterExceptOnTheDeclineButton_AndEscapeMeansNo()
        {
            string code = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "CardWindow.xaml.cs"));
            Assert.Matches(@"Key\.Escape\)\s*\{\s*e\.Handled = true;\s*_desk\.CloseRequested\(\);", code);
            Assert.Matches(@"Key\.Enter && !\(e\.OriginalSource is FrameworkElement \{ DataContext: ApprovalChoiceViewModel \{ IsDecline: true \} \}\)\)\s*\{\s*e\.Handled = true;", code);
            Assert.Contains("PreviewKeyDown += OnPreviewKeys", code);
            Assert.Contains("Plan.IsEnabled = false", code);
        }

        // ---------------------------------------------------------------- Thẻ hoàn tác ở lại khung chat

        private static ApprovalRequest Undo() =>
            new ApprovalRequest(string.Empty, "lùi", "c", new string[0], new[] { "Đồng ý", "Hủy hoàn tác" }, 1, inChatPane: true);

        [Fact]
        public async Task TheUndoCard_StaysInTheChatPane_AndTouchesNoWindow()
        {
            using (var rig = new Rig())
            {
                Task<ApprovalResponse> undo = rig.Card.Present(Undo(), CancellationToken.None)!;

                Assert.True(rig.Card.ShowsInPane);
                Assert.False(rig.Card.ShowsInWindow);
                Assert.Equal(CardDeskContent.None, rig.Chat.Desk.Content);
                Assert.False(rig.Chat.Desk.ShowBar);
                Assert.Empty(rig.Attention);

                rig.Chat.InputText = "vẽ tường";
                rig.Chat.Send();
                Assert.Equal(0, rig.Shows);
                Assert.True(rig.Card.ShowReminder);
                Assert.Equal(ChatTexts.ApprovalFinishFirstInPane, rig.Card.ReminderText);

                rig.Chat.Desk.CloseRequested(); // đóng một cửa sổ không trả lời thẻ của khung chat
                rig.Chat.Desk.WindowFailed();
                Assert.False(undo.IsCompleted);

                Assert.True(rig.Card.Dismiss()); // Esc ở khung chat: như trước, là "Hủy hoàn tác"
                Assert.Equal(1, (await undo).Choice);
                Assert.False(rig.Card.ShowsInPane);
            }
        }

        [Fact]
        public void TheUndoCard_AndAWindowCard_TakeTurns_EachInItsOwnPlace()
        {
            using (var rig = new Rig())
            {
                rig.Card.Present(Notice(), CancellationToken.None);
                Assert.Equal(CardDeskContent.Card, rig.Chat.Desk.Content);

                rig.Card.Present(Undo(), CancellationToken.None); // thẻ hỏi chen lên tin báo: cửa sổ đóng, thẻ hiện ở khung chat
                Assert.True(rig.Card.ShowsInPane);
                Assert.Equal(CardDeskContent.None, rig.Chat.Desk.Content);

                rig.Card.Choose(0); // tin báo quay lại cửa sổ
                Assert.True(rig.Card.ShowsInWindow);
                Assert.False(rig.Card.ShowsInPane);
                Assert.Equal(CardDeskContent.Card, rig.Chat.Desk.Content);
                Assert.Equal(ChatTexts.ApprovalFinishFirst, rig.Card.ReminderText);
            }
        }

        [Fact]
        public async Task AFailedWindow_LeavesAWaitingUndoCardForTheChatPane()
        {
            using (var rig = new Rig())
            {
                Task<ApprovalResponse> gate = rig.Card.Present(Gate(), CancellationToken.None)!;
                Task<ApprovalResponse> undo = rig.Card.Present(Undo(), CancellationToken.None)!;

                rig.Chat.Desk.WindowFailed();

                Assert.Equal(-1, (await gate).Choice);
                Assert.False(undo.IsCompleted);
                Assert.True(rig.Card.ShowsInPane);
            }
        }

        [Fact]
        public void OnlyTheUndoCard_AsksForTheChatPane()
        {
            string[] users = Directory.GetFiles(RepoLayout.PathOf("src"), "*.cs", SearchOption.AllDirectories)
                .Where(f => File.ReadAllText(f).Contains("inChatPane: true"))
                .Select(f => Path.GetFileName(f)!)
                .ToArray();
            Assert.Equal(new[] { "UndoController.cs" }, users);
        }

        // ---------------------------------------------------------------- F3: câu hỏi

        private static UserDialogTools Tools(Rig rig, TimeSpan? timeout = null)
        {
            var broker = new QuestionBroker(ChatTexts.WindowClose, timeout ?? TimeSpan.FromSeconds(10));
            broker.Attach(rig.Card);
            return new UserDialogTools(broker, rig.Choices);
        }

        private static JsonValue Ask(string question, params string[] options) =>
            JsonValue.NewObject().Add("question", question).Add("options", JsonValue.ArrayOf(options));

        [Fact]
        public async Task AskUser_ReturnsTheChosenOption()
        {
            using (var rig = new Rig())
            {
                Task<McpToolResult> call = Tools(rig).CallToolAsync("ask_user", Ask("Loại\ntường nào?", "M_Tường_200", "B"), CancellationToken.None);
                Assert.Equal("Loại tường nào?", rig.Card.Instruction); // một dòng
                Assert.Equal(new[] { "M_Tường_200", "B", "Đóng" }, rig.Card.Choices.Select(c => c.Text).ToArray());

                rig.Card.Choose(0);

                McpToolResult result = await call;
                Assert.False(result.IsError);
                Assert.Contains("M_Tường_200", result.Text);
            }
        }

        [Theory]
        [InlineData("close")]
        [InlineData("decline")]
        [InlineData("window")]
        public async Task AskUser_WithoutAnAnswer_TellsTheAssistantToStop(string how)
        {
            using (var rig = new Rig())
            {
                Task<McpToolResult> call = Tools(rig).CallToolAsync("ask_user", Ask("?", "a", "b"), CancellationToken.None);
                if (how == "close")
                {
                    rig.Chat.Desk.CloseRequested();
                }
                else if (how == "decline")
                {
                    rig.Card.DeclineAll();
                }
                else
                {
                    rig.Chat.Desk.WindowFailed();
                }

                Assert.Equal(UserDialogTools.NoAnswerText, (await call).Text);
            }
        }

        [Fact]
        public async Task AskUser_TimesOut_AndRemovesTheCard()
        {
            using (var rig = new Rig())
            {
                McpToolResult result = await Tools(rig, TimeSpan.FromMilliseconds(100)).CallToolAsync("ask_user", Ask("?", "a", "b"), CancellationToken.None);
                Assert.Equal(UserDialogTools.NoAnswerText, result.Text);
                Assert.False(rig.Card.IsOpen);
            }
        }

        [Fact]
        public void TheDefaultWait_IsTheApprovalTimeout_AndShorterThanClaudeCodesToolTimeout()
        {
            Assert.Equal(TimeSpan.FromSeconds(210), SafetyLimits.ApprovalAnswerTimeout);
            Assert.True(SafetyLimits.ApprovalAnswerTimeout < ToolLimits.ClaudeToolTimeout);
            string broker = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "QuestionBroker.cs"));
            Assert.Contains("timeout ?? SafetyLimits.ApprovalAnswerTimeout", broker);
        }

        [Fact]
        public async Task AskUser_RejectsBadArguments_AndShowsNothing()
        {
            using (var rig = new Rig())
            {
                UserDialogTools tools = Tools(rig);
                foreach (JsonValue bad in new[]
                {
                    Ask("?", "a"), Ask("?", "a", "b", "c", "d", "e"), Ask("?", new string('x', ToolLimits.MaxOptionLength + 1), "b"),
                    Ask(new string('x', ToolLimits.MaxQuestionLength + 1), "a", "b"), Ask("?", "\u200B", "b"), JsonValue.NewObject(),
                })
                {
                    Assert.True((await tools.CallToolAsync("ask_user", bad, CancellationToken.None)).IsError);
                }

                Assert.False(rig.Card.IsOpen);
            }
        }

        [Fact]
        public void TheTools_AreReadOnly_AndAutoChooseNeverAnswersACard()
        {
            using (var rig = new Rig())
            {
                Assert.All(Tools(rig).ListTools(), t => Assert.True(t.ReadOnly && !t.Destructive));
                Assert.Equal(new[] { "ask_user", "record_choice" }, Tools(rig).ListTools().Select(t => t.Name).ToArray());
                Assert.All(Tools(rig).ListTools(), t => Assert.True(ToolNames.DisplayNames.ContainsKey(t.Name)));

                Task<ApprovalResponse> gate = rig.Card.Present(Gate(), CancellationToken.None)!;
                rig.Choices.OpenList();
                rig.Choices.Record("tự chọn Đồng ý");
                Assert.False(gate.IsCompleted);
            }

            Assert.Contains("mcp__aichatrevit__ask_user", RevitRules.Text);
            Assert.Contains("mcp__aichatrevit__record_choice", RevitRules.Text);
            Assert.Contains("only the user answers those", RevitRules.Text);
        }

        // ---------------------------------------------------------------- F3: điều tự chọn và báo cáo

        [Theory]
        [InlineData("done")]
        [InlineData("error")]
        [InlineData("stop")]
        public async Task ChoicesAreReportedWhenTheTurnEnds(string end)
        {
            using (var rig = new Rig())
            {
                UserDialogTools tools = Tools(rig);
                var recorded = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                rig.Backend.Turn = async (sink, token) =>
                {
                    await tools.CallToolAsync("record_choice", JsonValue.NewObject().Add("choice", "Tường cao\n3000 mm"), token);
                    recorded.SetResult(true);
                    if (end == "error")
                    {
                        throw new ChatBackendException("hỏng");
                    }

                    if (end == "stop")
                    {
                        await Task.Delay(Timeout.Infinite, token);
                    }
                };
                rig.Chat.InputText = "tự chọn đi";
                rig.Chat.Send();
                await recorded.Task;
                if (end == "stop")
                {
                    rig.Chat.Stop();
                }

                await rig.Chat.CurrentTurn;

                Assert.Equal(1, rig.Reports);
                Assert.Equal(new[] { "Tường cao 3000 mm" }, rig.Chat.Desk.ReportLines.ToArray());
                Assert.True(rig.Chat.Desk.ShowReportCommand.CanExecute(null));
                rig.Chat.Desk.ShowReportCommand.Execute(null);
                Assert.Equal(2, rig.Reports);

                rig.Chat.NewConversation();
                Assert.False(rig.Chat.Desk.HasReport);
            }
        }

        [Fact]
        public async Task ATurnWithoutChoices_OpensNoReport_AndChoicesOutsideATurnAreRefused()
        {
            using (var rig = new Rig())
            {
                Assert.True((await Tools(rig).CallToolAsync("record_choice", JsonValue.NewObject().Add("choice", "x"), CancellationToken.None)).IsError);
                rig.Chat.InputText = "vẽ";
                rig.Chat.Send();
                await rig.Chat.CurrentTurn;
                Assert.Equal(0, rig.Reports);
                Assert.False(rig.Chat.Desk.HasReport);
            }
        }

        [Fact]
        public void TheChoiceList_IsBounded()
        {
            var log = new ChoiceLog();
            log.OpenList();
            for (int i = 0; i < ToolLimits.MaxChoicesPerTurn; i++)
            {
                Assert.Equal(ChoiceRecordResult.Recorded, log.Record("x"));
            }

            Assert.Equal(ChoiceRecordResult.Full, log.Record("x"));
            Assert.Equal(ToolLimits.MaxChoicesPerTurn, log.CloseList().Count);
        }

        [Fact]
        public void TheApprovedWording_IsUsedExactly()
        {
            Assert.Equal(
                new[]
                {
                    "AIchatREVIT cần bạn trả lời", "Đang chờ bạn trả lời ở cửa sổ riêng.", "Mở cửa sổ", "Những điều mình đã tự chọn",
                    "Đóng", "Xem lại lựa chọn", "Tiếng báo khi chờ trả lời",
                },
                new[]
                {
                    ChatTexts.CardWindowTitle, ChatTexts.WaitingReminder, ChatTexts.OpenCardWindow, ChatTexts.ChoiceReportTitle,
                    ChatTexts.WindowClose, ChatTexts.ShowChoicesAgain, ChatTexts.SettingsAnswerSound,
                });
        }
    }
}
