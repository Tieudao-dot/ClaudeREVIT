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
using AIchatREVIT.Chat.Theming;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>
    /// Đợt UX 2, đợt A (15/12/2026): U3 nút "Cho tôi xem" trên thẻ xác nhận, U6 bảng Trợ giúp, U13 phím tắt, U14 cỡ chữ, U15 "Đã dùng skill".
    /// Test view model và luật, không WPF, không Revit, không Claude Code thật.
    /// </summary>
    public sealed class Ux2ATests
    {
        private static ChatViewModel NewChat(IChatBackend? backend = null, IChatPrompts? prompts = null) =>
            new ChatViewModel(backend ?? new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher(), null, prompts);

        // =============================================================== U3: Cho tôi xem

        private sealed class FakeViewer : IElementViewer
        {
            public List<IReadOnlyList<long>> Calls { get; } = new List<IReadOnlyList<long>>();

            public Func<IReadOnlyList<long>, ElementViewResult> Answer { get; set; } = ids => ElementViewResult.Success(ids.Count, ids.Count, 0);

            public string? DocumentKey { get; set; }

            public ElementViewResult Show(IReadOnlyList<long> ids)
            {
                Calls.Add(ids);
                return Answer(ids);
            }
        }

        private static ApprovalCardViewModel NewCard(IElementViewer? viewer) =>
            new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero) { ElementViewer = viewer };

        private static ApprovalRequest Delete(params long[] ids) =>
            new ApprovalRequest(string.Empty, "Xoá?", "c", new string[0], new[] { "Đồng ý", "Không" }, declineIndex: 1, showElementIds: ids);

        [Fact]
        public async Task ShowElements_SelectsTheCardsElements_WithoutAnsweringTheCard()
        {
            var viewer = new FakeViewer();
            ApprovalCardViewModel card = NewCard(viewer);
            Task<ApprovalResponse> answer = card.Present(Delete(5, 6, 7), CancellationToken.None)!;
            Assert.True(card.CanShowElements);

            card.ShowElementsCommand.Execute(null);

            Assert.Equal(new long[] { 5, 6, 7 }, Assert.Single(viewer.Calls));
            Assert.Equal(ChatTexts.ShowElementsResult(ElementViewResult.Success(3, 3, 0), 3), card.ShowFeedback);
            Assert.True(card.HasShowFeedback);
            Assert.False(answer.IsCompleted, "Cho tôi xem không được trả lời thẻ thay khách.");
            Assert.True(card.IsOpen);

            card.Choose(1); // khách vẫn tự bấm Không
            Assert.Equal(1, (await answer).Choice);
        }

        [Fact]
        public void ShowElements_IsHiddenWhenTheCardHasNoElementsOrThereIsNoViewer()
        {
            ApprovalCardViewModel noViewer = NewCard(null);
            noViewer.Present(Delete(1), CancellationToken.None);
            Assert.False(noViewer.CanShowElements);

            var viewer = new FakeViewer();
            ApprovalCardViewModel noIds = NewCard(viewer);
            noIds.Present(Delete(), CancellationToken.None);
            Assert.False(noIds.CanShowElements);
            noIds.ShowElementsCommand.Execute(null);
            Assert.Empty(viewer.Calls);

            // Gắn nơi xem sau khi thẻ đã hiện: nút hiện ra.
            noViewer.ElementViewer = viewer;
            Assert.True(noViewer.CanShowElements);
        }

        [Fact]
        public void ShowElements_CapsAtTheLimit_AndSaysHowManyWereSelected()
        {
            var viewer = new FakeViewer();
            ApprovalCardViewModel card = NewCard(viewer);
            long[] ids = Enumerable.Range(1, ToolLimits.ShowElementsMax + 100).Select(i => (long)i).ToArray();
            card.Present(Delete(ids), CancellationToken.None);

            card.ShowElementsCommand.Execute(null);

            Assert.Equal(ToolLimits.ShowElementsMax, Assert.Single(viewer.Calls).Count);
            Assert.Equal(500, ToolLimits.ShowElementsMax); // chủ dự án chốt 500
            Assert.Contains((ToolLimits.ShowElementsMax + 100).ToString(), card.ShowFeedback);
            Assert.Contains(ToolLimits.ShowElementsMax.ToString(), card.ShowFeedback);
        }

        [Fact]
        public async Task ShowElements_AViewerThatThrowsOrFails_NeverBreaksTheCard_AndNeverApproves()
        {
            var viewer = new FakeViewer { Answer = ids => throw new InvalidOperationException("Revit lỗi") };
            ApprovalCardViewModel card = NewCard(viewer);
            Task<ApprovalResponse> answer = card.Present(Delete(1, 2), CancellationToken.None)!;

            card.ShowElementsCommand.Execute(null);
            Assert.Equal(ChatTexts.ShowElementsResult(ElementViewResult.Failure(), 2), card.ShowFeedback);
            Assert.False(answer.IsCompleted);
            Assert.True(card.IsOpen);

            viewer.Answer = ids => ElementViewResult.Success(0, ids.Count, ids.Count);
            card.ShowElementsCommand.Execute(null);
            Assert.Contains("Không còn", card.ShowFeedback);

            card.Dismiss();
            Assert.Equal(1, (await answer).Choice);
        }

        [Fact]
        public void ShowElements_FeedbackAndButtonResetWhenTheNextCardAppears()
        {
            var viewer = new FakeViewer();
            ApprovalCardViewModel card = NewCard(viewer);
            card.Present(Delete(1), CancellationToken.None);
            card.ShowElementsCommand.Execute(null);
            Assert.True(card.HasShowFeedback);

            card.Present(Delete(), CancellationToken.None);
            card.Choose(1); // thẻ đầu xong, thẻ thứ hai (không có phần tử) hiện
            Assert.False(card.HasShowFeedback);
            Assert.False(card.CanShowElements);
            card.Choose(1);
            Assert.False(card.IsOpen);
        }

        [Fact]
        public void TheBrokersConfirmationCard_CarriesTheIntentsElementIds_AndNothingElse()
        {
            var surface = new CapturingSurface();
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(5));
            broker.Attach(surface, null);
            var intent = new WriteIntent("delete_elements", 3, true, "Xoá 3 phần tử", new[] { "3 Walls" }, new long[] { 11, 12, 13 });
            bool confirmed = broker.Confirm(intent);

            Assert.False(confirmed); // bản giả không trả lời: "Không"
            ApprovalRequest request = Assert.Single(surface.Requests);
            Assert.Equal(new long[] { 11, 12, 13 }, request.ShowElementIds);
            Assert.Equal(2, request.Choices.Count); // vẫn chỉ Đồng ý / Không: nút "Cho tôi xem" không phải lựa chọn của thẻ
        }

        private sealed class CapturingSurface : IApprovalSurface
        {
            public List<ApprovalRequest> Requests { get; } = new List<ApprovalRequest>();

            public Task<ApprovalResponse>? Present(ApprovalRequest request, CancellationToken cancel)
            {
                Requests.Add(request);
                return null; // không hiện được: Không
            }
        }

        [Fact]
        public void TheCardXaml_HasTheShowButton_ThatIsNotAChoiceAndNotTheDefault()
        {
            string xaml = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ApprovalCard.xaml"));
            Assert.Contains("ShowElementsCommand", xaml);
            Assert.DoesNotContain("IsDefault", xaml);
        }

        // =============================================================== U6: Trợ giúp

        [Theory]
        [InlineData("/giup")]
        [InlineData("  /GIUP  ")]
        [InlineData("?")]
        public void TypingTheHelpCommand_OpensHelp_AndSendsNothingToClaude(string typed)
        {
            var backend = new CountingBackend();
            using (ChatViewModel chat = NewChat(backend))
            {
                int before = chat.Messages.Count;
                chat.InputText = typed;
                Assert.True(chat.CanSend);
                chat.Send();

                Assert.True(chat.Help.IsOpen);
                Assert.Equal(string.Empty, chat.InputText);
                Assert.Equal(0, backend.Turns);
                Assert.Equal(before, chat.Messages.Count); // không có tin nào của khách, không lượt nào
                Assert.False(chat.IsRunning);
            }
        }

        [Theory]
        [InlineData("giúp tôi với")]
        [InlineData("/giup tôi")]
        [InlineData("vẽ tường?")]
        public async Task OrdinaryText_StillGoesToClaude(string typed)
        {
            var backend = new CountingBackend();
            using (ChatViewModel chat = NewChat(backend))
            {
                chat.InputText = typed;
                chat.Send();
                await chat.CurrentTurn;
                Assert.False(chat.Help.IsOpen);
                Assert.Equal(1, backend.Turns);
            }
        }

        [Fact]
        public void HelpExamples_OnlyFillTheInputBox_NeverSend_AndCloseThePanel()
        {
            var backend = new CountingBackend();
            using (ChatViewModel chat = NewChat(backend))
            {
                chat.Help.IsOpen = true;
                HelpExampleViewModel example = chat.Help.Examples[0];
                example.FillCommand.Execute(null);

                Assert.Equal(example.Text, chat.InputText);
                Assert.Equal(0, backend.Turns);
                Assert.False(chat.Help.IsOpen);
            }
        }

        [Fact]
        public void HelpContent_IsStaticText_AndMentionsWhatClaudeCannotDo()
        {
            using (ChatViewModel chat = NewChat())
            {
                Assert.Equal(3, chat.Help.Examples.Count);
                string[] titles = chat.Help.Sections.Select(s => s.Title).ToArray();
                Assert.Contains(ChatTexts.HelpCanDoTitle, titles);
                Assert.Contains(ChatTexts.HelpCannotTitle, titles);
                Assert.Contains(ChatTexts.HelpShortcutsTitle, titles);
                Assert.All(chat.Help.Sections, s => Assert.NotEmpty(s.Lines));
                Assert.Contains(ChatTexts.HelpCannotLines, l => l.Contains("macro"));
                Assert.Contains(ChatTexts.HelpCannotLines, l => l.Contains("Cho tôi xem"));
            }
        }

        [Fact]
        public void HelpShortcutLines_ListEveryShortcutTheChatImplements()
        {
            string all = string.Join("\n", ChatTexts.HelpShortcutLines);
            Assert.Contains("Esc", all);
            Assert.Contains("Mũi tên lên", all);
            Assert.Contains("Ctrl+Shift+N", all);
            Assert.Contains("Ctrl + lăn chuột", all);
        }

        // =============================================================== U13: phím tắt

        private static ChatShortcutAction Decide(ChatShortcutKey key, bool shift = false, bool control = false, bool alt = false, bool inputFocused = true,
            bool inputEmpty = true, bool running = false, bool approval = false, bool suggestions = false) =>
            ChatShortcuts.Decide(key, shift, control, alt, inputFocused, inputEmpty, running, approval, suggestions);

        [Fact]
        public void Escape_StopsOnlyARunningTurn_NeverOverAnApprovalCardOrTheSuggestionPopup()
        {
            Assert.Equal(ChatShortcutAction.StopTurn, Decide(ChatShortcutKey.Escape, running: true));
            Assert.Equal(ChatShortcutAction.None, Decide(ChatShortcutKey.Escape, running: false));
            Assert.Equal(ChatShortcutAction.None, Decide(ChatShortcutKey.Escape, running: true, approval: true));
            Assert.Equal(ChatShortcutAction.None, Decide(ChatShortcutKey.Escape, running: true, suggestions: true));
            Assert.Equal(ChatShortcutAction.None, Decide(ChatShortcutKey.Escape, running: true, control: true));
        }

        [Fact]
        public void Up_RecallsOnlyFromAnEmptyFocusedInput_WhenIdle()
        {
            Assert.Equal(ChatShortcutAction.RecallLast, Decide(ChatShortcutKey.Up));
            Assert.Equal(ChatShortcutAction.None, Decide(ChatShortcutKey.Up, inputEmpty: false));
            Assert.Equal(ChatShortcutAction.None, Decide(ChatShortcutKey.Up, inputFocused: false));
            Assert.Equal(ChatShortcutAction.None, Decide(ChatShortcutKey.Up, running: true));
            Assert.Equal(ChatShortcutAction.None, Decide(ChatShortcutKey.Up, approval: true));
            Assert.Equal(ChatShortcutAction.None, Decide(ChatShortcutKey.Up, shift: true));
        }

        [Fact]
        public void CtrlShiftN_IsNewConversation_AndNothingElseIs()
        {
            Assert.Equal(ChatShortcutAction.NewConversation, Decide(ChatShortcutKey.N, shift: true, control: true));
            Assert.Equal(ChatShortcutAction.None, Decide(ChatShortcutKey.N, control: true));
            Assert.Equal(ChatShortcutAction.None, Decide(ChatShortcutKey.N, shift: true));
            Assert.Equal(ChatShortcutAction.None, Decide(ChatShortcutKey.N, shift: true, control: true, alt: true));
            Assert.Equal(ChatShortcutAction.None, Decide(ChatShortcutKey.N));
            Assert.Equal(ChatShortcutAction.None, Decide(ChatShortcutKey.Other, shift: true, control: true));
        }

        [Fact]
        public async Task EscapeShortcut_StopsTheRunningTurn_ThroughTheViewModel()
        {
            var backend = new HeldBackend();
            using (ChatViewModel chat = NewChat(backend))
            {
                chat.InputText = "làm việc dài";
                chat.Send();
                Assert.True(chat.IsRunning);

                Assert.True(chat.HandleShortcut(ChatShortcutKey.Escape, false, false, false, inputFocused: true, suggestionOpen: false));
                Assert.False(chat.IsRunning);
                backend.Release.TrySetResult(true);
                await Task.Delay(10);
                Assert.False(chat.HandleShortcut(ChatShortcutKey.Escape, false, false, false, true, false)); // hết chạy: Esc không làm gì
            }
        }

        [Fact]
        public async Task UpShortcut_FillsThePreviousMessage_ButNeverSendsIt()
        {
            var backend = new CountingBackend();
            using (ChatViewModel chat = NewChat(backend))
            {
                chat.InputText = "vẽ tường 3 m";
                chat.Send();
                await chat.CurrentTurn;
                Assert.Equal(1, backend.Turns);
                Assert.Equal(string.Empty, chat.InputText);

                Assert.True(chat.HandleShortcut(ChatShortcutKey.Up, false, false, false, inputFocused: true, suggestionOpen: false));
                Assert.Equal("vẽ tường 3 m", chat.InputText);
                Assert.Equal(1, backend.Turns);

                // Ô nhập không trống nữa: mũi tên lên là của ô nhập.
                Assert.False(chat.HandleShortcut(ChatShortcutKey.Up, false, false, false, true, false));
            }
        }

        [Fact]
        public void UpShortcut_WithNothingSentYet_DoesNothing()
        {
            using (ChatViewModel chat = NewChat())
            {
                Assert.False(chat.HandleShortcut(ChatShortcutKey.Up, false, false, false, true, false));
                Assert.Equal(string.Empty, chat.InputText);
            }
        }

        [Fact]
        public async Task CtrlShiftN_WhileRunning_AsksFirst_AndOnlyDoesItOnYes()
        {
            var prompts = new ScriptedPrompts { Answer = false };
            var backend = new HeldBackend();
            using (ChatViewModel chat = NewChat(backend, prompts))
            {
                chat.InputText = "làm việc dài";
                chat.Send();
                int messages = chat.Messages.Count;

                Assert.True(chat.HandleShortcut(ChatShortcutKey.N, true, true, false, true, false));
                Assert.Equal(1, prompts.Asked);
                Assert.True(chat.IsRunning); // chọn Huỷ: việc vẫn chạy
                Assert.Equal(messages, chat.Messages.Count);

                prompts.Answer = true;
                chat.HandleShortcut(ChatShortcutKey.N, true, true, false, true, false);
                Assert.Equal(2, prompts.Asked);
                Assert.False(chat.IsRunning);
                Assert.True(chat.Messages.Count < messages); // cuộc trò chuyện làm mới
                backend.Release.TrySetResult(true);
                await Task.Delay(10);
            }
        }

        [Fact]
        public async Task CtrlShiftN_WhenIdle_StartsANewConversationWithoutAsking()
        {
            var prompts = new ScriptedPrompts { Answer = false };
            using (ChatViewModel chat = NewChat(new CountingBackend(), prompts))
            {
                chat.InputText = "xin chào";
                chat.Send();
                await chat.CurrentTurn;
                Assert.True(chat.Messages.Count > 1);
                chat.HandleShortcut(ChatShortcutKey.N, true, true, false, true, false);
                Assert.Equal(0, prompts.Asked);
                Assert.Single(chat.Messages); // chỉ còn lời chào
            }
        }

        [Fact]
        public void CtrlShiftN_WhileRunningWithNoPromptHost_DoesNothing()
        {
            var backend = new HeldBackend();
            using (ChatViewModel chat = NewChat(backend, prompts: null))
            {
                chat.InputText = "làm việc dài";
                chat.Send();
                chat.HandleShortcut(ChatShortcutKey.N, true, true, false, true, false);
                Assert.True(chat.IsRunning);
                backend.Release.TrySetResult(true);
            }
        }

        [Fact]
        public void ThePane_RoutesTheShortcutKeys_ThroughTheViewModelRule()
        {
            string pane = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml.cs"));
            Assert.Contains("ViewModel.HandleShortcut(", pane);
            Assert.Contains("PreviewMouseWheel", File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml")));
        }

        // =============================================================== U14: cỡ chữ

        [Fact]
        public void FontScale_HasTheFiveLevelsTheOwnerChose_AndNormalizesAnythingElse()
        {
            Assert.Equal(new[] { 85, 100, 115, 130, 150 }, ChatFontScale.Levels.ToArray());
            Assert.Equal(100, ChatFontScale.DefaultPercent);
            Assert.Equal(85, ChatFontScale.Normalize(0));
            Assert.Equal(85, ChatFontScale.Normalize(-5000));
            Assert.Equal(150, ChatFontScale.Normalize(int.MaxValue));
            Assert.Equal(115, ChatFontScale.Normalize(116));
            Assert.Equal(130, ChatFontScale.Step(115, +1));
            Assert.Equal(150, ChatFontScale.Step(150, +1));
            Assert.Equal(85, ChatFontScale.Step(85, -1));
            Assert.Equal(100, ChatFontScale.Step(115, -1));
        }

        [Fact]
        public void Theme_ScalesOnlyTheFontSizes_AndKeepsTheSameKeysInBothSets()
        {
            foreach (ThemeKind kind in new[] { ThemeKind.Light, ThemeKind.Dark })
            {
                var normal = RevitTheme.Resources(kind);
                var big = RevitTheme.Resources(kind, 150);
                Assert.Equal(normal.Keys.OrderBy(k => k), big.Keys.OrderBy(k => k));
                Assert.Equal(normal[ThemeKeys.BodyFontSize].Number * 1.5, big[ThemeKeys.BodyFontSize].Number, 6);
                Assert.Equal(normal[ThemeKeys.Heading1FontSize].Number * 1.5, big[ThemeKeys.Heading1FontSize].Number, 6);
                Assert.Equal(normal[ThemeKeys.CodeFontSize].Number * 1.5, big[ThemeKeys.CodeFontSize].Number, 6);
                Assert.Equal(normal[ThemeKeys.InputMinHeight].Number, big[ThemeKeys.InputMinHeight].Number); // khoảng cách không đổi
                Assert.Equal(normal[ThemeKeys.Text].Rgb, big[ThemeKeys.Text].Rgb);
                Assert.Equal(normal[ThemeKeys.BodyFontSize].Number, RevitTheme.Resources(kind, 100)[ThemeKeys.BodyFontSize].Number);
            }
        }

        [Fact]
        public void ThemeState_RaisesChangedWhenTheScaleChanges_AndNotWhenItDoesNot()
        {
            var state = new ThemeState(ThemeKind.Dark);
            var kinds = new List<ThemeKind>();
            state.Changed += (_, kind) => kinds.Add(kind);

            Assert.False(state.SetFontScale(100));
            Assert.True(state.SetFontScale(130));
            Assert.Equal(130, state.FontScalePercent);
            Assert.False(state.SetFontScale(129)); // về mức gần nhất = 130, không đổi
            Assert.True(state.SetFontScale(5));
            Assert.Equal(85, state.FontScalePercent);
            Assert.Equal(new[] { ThemeKind.Dark, ThemeKind.Dark }, kinds);
        }

        [Fact]
        public void Preferences_KeepTheFontScaleInTheFile_OnlyWhenItIsNot100()
        {
            using (var temp = new TempDirectory())
            {
                var file = new ChatPreferencesFile(temp.Path);
                file.Save(new ChatPreferences("sonnet", ClaudeEffort.Medium, fontScalePercent: 130));
                Assert.Equal(130, new ChatPreferencesFile(temp.Path).Load().FontScalePercent);
                Assert.Contains("\"fontScale\":130", File.ReadAllText(file.Path));

                file.Save(new ChatPreferences("sonnet", ClaudeEffort.Medium));
                Assert.DoesNotContain("fontScale", File.ReadAllText(file.Path)); // file của khách không đổi cỡ chữ vẫn như cũ

                File.WriteAllText(file.Path, "{\"effort\":\"default\",\"fontScale\":9999}");
                Assert.Equal(150, file.Load().FontScalePercent);
                File.WriteAllText(file.Path, "{\"effort\":\"default\",\"fontScale\":\"to\"}");
                Assert.Equal(100, file.Load().FontScalePercent);
            }
        }

        [Fact]
        public void Settings_StepFont_SavesAndAnnouncesEachChange_AndStopsAtTheEnds()
        {
            var store = new MemoryChatPreferencesStore();
            using (ChatViewModel chat = NewChat())
            {
                var announced = new List<int>();
                chat.Settings.FontScaleChanged += (_, percent) => announced.Add(percent);
                chat.AttachSettings(store, run => { });

                chat.Settings.IncreaseFontCommand.Execute(null);
                chat.Settings.IncreaseFontCommand.Execute(null);
                Assert.Equal(130, chat.Settings.FontScalePercent);
                Assert.Equal(130, store.Current.FontScalePercent);
                Assert.Equal("130%", chat.Settings.FontScaleText);

                chat.Settings.IncreaseFontCommand.Execute(null);
                Assert.False(chat.Settings.CanIncreaseFont);
                chat.Settings.IncreaseFontCommand.Execute(null); // đã tới mức lớn nhất: không đổi
                Assert.Equal(new[] { 115, 130, 150 }, announced);

                chat.Settings.ResetFont();
                Assert.Equal(100, store.Current.FontScalePercent);
                Assert.Equal(100, announced.Last());

                for (int i = 0; i < 5; i++)
                {
                    chat.Settings.DecreaseFontCommand.Execute(null);
                }

                Assert.Equal(85, chat.Settings.FontScalePercent);
                Assert.False(chat.Settings.CanDecreaseFont);
            }
        }

        [Fact]
        public void Settings_ChangingModelOrEffort_KeepsTheFontScale()
        {
            var store = new MemoryChatPreferencesStore(new ChatPreferences(null, ClaudeEffort.Default, fontScalePercent: 150));
            using (ChatViewModel chat = NewChat())
            {
                var announced = new List<int>();
                chat.Settings.FontScaleChanged += (_, percent) => announced.Add(percent);
                chat.AttachSettings(store, run => { });
                Assert.Equal(new[] { 150 }, announced); // cỡ chữ đã lưu được báo ngay khi gắn

                chat.Settings.Efforts.Single(e => e.Name == "Cao").IsSelected = true;
                Assert.Equal(150, store.Current.FontScalePercent);
                Assert.Equal(ClaudeEffort.High, store.Current.Effort);
                chat.Settings.OnDemandToolsEnabled = true;
                Assert.Equal(150, store.Current.FontScalePercent);
            }
        }

        [Fact]
        public void TheSettingsPanelAndPane_HaveTheFontControls()
        {
            string settings = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "SettingsPanel.xaml"));
            Assert.Contains("IncreaseFontCommand", settings);
            Assert.Contains("DecreaseFontCommand", settings);
            string pane = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml.cs"));
            Assert.Contains("SetFontScale", pane);
            Assert.Contains("StepFont", pane);
        }

        // =============================================================== helpers

        private sealed class ScriptedPrompts : IChatPrompts
        {
            public bool Answer { get; set; }

            public int Asked { get; private set; }

            public bool Confirm(string title, string message, string confirmText, string cancelText)
            {
                Asked++;
                return Answer;
            }
        }

        private sealed class CountingBackend : IChatBackend
        {
            public int Turns { get; private set; }

            public string ModeDescription => "test";

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                Turns++;
                sink.AppendText("ok");
                return Task.CompletedTask;
            }

            public void ResetConversation()
            {
            }
        }

        private sealed class HeldBackend : IChatBackend
        {
            public TaskCompletionSource<bool> Release { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public string ModeDescription => "test";

            public async Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                await Task.WhenAny(Release.Task, Task.Delay(Timeout.Infinite, cancellationToken)).ConfigureAwait(false);
            }

            public void ResetConversation()
            {
            }
        }
    }
}
