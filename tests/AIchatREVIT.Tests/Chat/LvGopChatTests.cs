using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Device;
using AIchatREVIT.Chat.Diagnostics;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.Settings;
using AIchatREVIT.Chat.Undo;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Device;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Chat.History;
using AIchatREVIT.Tests.Chat.Undo;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>
    /// Bước gộp đợt LV1: đồng bộ cho MỌI thẻ trong khung chat. (a) không có nơi hỏi thì đăng xuất / xoá lịch sử bị từ chối; (b) Esc là "Không" / "Đóng", Enter không
    /// bao giờ là "Đồng ý"; (c) thẻ hỏi của Claude chen lên trước thẻ thông báo (không hạn giờ); (d) câu báo Claude "đã hoàn tác" chỉ mất khi lượt thật sự gửi đi;
    /// (e) cửa sổ Giới thiệu bỏ, thông tin phiên bản nằm trong Kiểm tra hệ thống.
    /// </summary>
    public sealed class LvGopChatTests
    {
        private static readonly AccountStatus LoggedIn = new AccountStatus(AccountState.LoggedIn, "Đã đăng nhập");

        // ---------------------------------------------------------------- (a) không có nơi hỏi thì không làm

        private sealed class CountingAccount : IAccountService
        {
            public int Logouts { get; private set; }

            public Task<AccountStatus> GetStatusAsync(bool recheckInstallation, CancellationToken cancellationToken) => Task.FromResult(LoggedIn);

            public Task<AccountActionResult> LoginAsync(CancellationToken cancellationToken) =>
                Task.FromResult(new AccountActionResult(LoggedIn, AgentTexts.LoginDone, true));

            public Task<AccountActionResult> LogoutAsync(CancellationToken cancellationToken)
            {
                Logouts++;
                return Task.FromResult(new AccountActionResult(LoggedIn, AgentTexts.LogoutDone, true));
            }
        }

        [Fact]
        public async Task Logout_WithoutAPromptSurface_IsRefused_NotDoneUnasked()
        {
            var account = new CountingAccount();
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher(), account); // không có IChatPrompts
            vm.EnsureAccountChecked();
            await vm.CurrentAccountTask;
            Assert.True(vm.LogoutCommand.CanExecute(null));

            vm.LogoutCommand.Execute(null);
            await vm.CurrentAccountTask;
            Assert.Equal(0, account.Logouts);
        }

        [Fact]
        public async Task Logout_WithAPromptSurface_StillWorksWhenAgreed()
        {
            var account = new CountingAccount();
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher(), account, new HistoryPrompts { Answer = true });
            vm.EnsureAccountChecked();
            await vm.CurrentAccountTask;
            vm.LogoutCommand.Execute(null);
            await vm.CurrentAccountTask;
            Assert.Equal(1, account.Logouts);
        }

        [Fact]
        public async Task ClearHistory_WithoutAPromptSurface_DeletesNothing()
        {
            using (var temp = new TempDirectory())
            {
                var backend = new FakeSessionBackend();
                var store = new ChatHistoryStore(temp.Path, null);
                var chat = new ChatViewModel(backend, new InlineUiDispatcher()); // không có IChatPrompts
                var history = new ChatHistoryController(store, new ChatHistorySettingsFile(temp.Path), backend);
                chat.AttachHistory(history);
                ProjectIdentity doc = Docs.File("doc:1", @"C:\Du an\Nha A.rvt");
                history.ActivateDocument(doc);
                chat.InputText = "vẽ tường";
                chat.Send();
                await chat.CurrentTurn; // lượt chạy trên luồng nền: xong rồi mới Flush, không để hai luồng cùng ghi một file
                history.Flush();
                Assert.Equal(HistoryLoadStatus.Loaded, store.Load(doc.HistoryCode!, doc.CreationGuid).Status);

                history.ClearProjectCommand.Execute(null);
                history.ClearAllCommand.Execute(null);
                Assert.Equal(HistoryLoadStatus.Loaded, store.Load(doc.HistoryCode!, doc.CreationGuid).Status); // không hỏi được thì không xoá
            }
        }

        // ---------------------------------------------------------------- (b) Esc / Enter

        private static ApprovalRequest Question(string title = "t") =>
            new ApprovalRequest(string.Empty, title, "c", new string[0], new[] { "Đồng ý", "Không" }, declineIndex: 1);

        private static ApprovalRequest Notice(string title = "n") =>
            new ApprovalRequest(string.Empty, title, "c", new string[0], new[] { "Đóng" }, declineIndex: 0, isNotice: true);

        private static ApprovalCardViewModel NewCard() => new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);

        [Fact]
        public async Task Dismiss_ChoosesTheDeclineButton_NeverTheFirstOne()
        {
            var card = NewCard();
            Task<ApprovalResponse> answer = card.Present(Question(), CancellationToken.None)!;
            Assert.True(card.IsOpen);
            Assert.True(card.Dismiss());
            Assert.Equal(1, (await answer).Choice); // "Không", không phải "Đồng ý" (0)
            Assert.False(card.IsOpen);
        }

        [Fact]
        public async Task Dismiss_OnANoticeCard_ClosesIt_AndOnAnUndoStyleCardPicksItsDeclineButton()
        {
            var card = NewCard();
            Task<ApprovalResponse> notice = card.Present(Notice(), CancellationToken.None)!;
            Assert.True(card.Dismiss());
            Assert.Equal(0, (await notice).Choice);

            // Thẻ hoàn tác: "Đồng ý" ở vị trí 0, "Hủy hoàn tác" (nút mặc định khi đóng thẻ) ở vị trí 1.
            Task<ApprovalResponse> undo = card.Present(new ApprovalRequest(string.Empty, "u", "c", new string[0], new[] { ChatTexts.UndoCardAgree, ChatTexts.UndoCardCancel }, declineIndex: 1), CancellationToken.None)!;
            Assert.True(card.Dismiss());
            Assert.Equal(1, (await undo).Choice);
        }

        [Fact]
        public async Task Dismiss_IgnoresTheCheckBox_SoEscNeverTurnsAnythingOffForGood()
        {
            var card = NewCard();
            var request = new ApprovalRequest(string.Empty, "t", "c", new string[0], new[] { "Cho xem", "Không" }, declineIndex: 1, checkBoxText: "Tắt hẳn");
            Task<ApprovalResponse> answer = card.Present(request, CancellationToken.None)!;
            card.IsChecked = true;
            card.Dismiss();
            ApprovalResponse response = await answer;
            Assert.Equal(1, response.Choice);
            Assert.False(response.Checked);
        }

        [Fact]
        public void Dismiss_WithNoCard_DoesNothing()
        {
            Assert.False(NewCard().Dismiss());
        }

        [Fact]
        public void TheCardAndPaneHaveNoDefaultButton_AndEscapeIsHandledOnThePane()
        {
            string xaml = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ApprovalCard.xaml"));
            Assert.DoesNotContain("IsDefault", xaml);
            string pane = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml.cs"));
            Assert.Contains("Key.Escape", pane);
            Assert.Contains("Approval?.Dismiss()", pane);
            Assert.Contains("!choice.IsDecline", pane); // Enter trên nút khác "Không" không làm gì
            Assert.Contains("PreviewKeyDown=\"OnPanePreviewKeyDown\"", File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml")));
        }

        // ---------------------------------------------------------------- (c) thẻ hỏi chen lên thẻ thông báo

        [Fact]
        public async Task AQuestion_JumpsAheadOfAWaitingNotice_AndTheNoticeComesBackAfterwards()
        {
            var card = NewCard();
            Task<ApprovalResponse> notice1 = card.Present(Notice("tin 1"), CancellationToken.None)!;
            Task<ApprovalResponse> notice2 = card.Present(Notice("tin 2"), CancellationToken.None)!;
            Assert.Equal("tin 1", card.Instruction);

            Task<ApprovalResponse> question = card.Present(Question("hỏi"), CancellationToken.None)!;
            Assert.Equal("hỏi", card.Instruction); // chen lên trước cả thẻ thông báo đang hiện
            Assert.False(notice1.IsCompleted); // thẻ thông báo không bị bỏ: hiện lại sau
            Assert.False(question.IsCompleted);

            card.Choose(0);
            Assert.Equal(0, (await question).Choice);
            Assert.Equal("tin 1", card.Instruction); // đúng thứ tự cũ của các thẻ thông báo
            card.Choose(0);
            await notice1;
            Assert.Equal("tin 2", card.Instruction);
            card.Choose(0);
            await notice2;
            Assert.False(card.IsOpen);
        }

        [Fact]
        public async Task QuestionsKeepTheirOwnOrder_AheadOfNotices()
        {
            var card = NewCard();
            card.Present(Notice("tin"), CancellationToken.None);
            Task<ApprovalResponse> q1 = card.Present(Question("hỏi 1"), CancellationToken.None)!;
            Task<ApprovalResponse> q2 = card.Present(Question("hỏi 2"), CancellationToken.None)!;
            Assert.Equal("hỏi 1", card.Instruction);
            card.Choose(1);
            await q1;
            Assert.Equal("hỏi 2", card.Instruction);
            card.Choose(1);
            await q2;
            Assert.Equal("tin", card.Instruction);
        }

        [Fact]
        public void AStaleClickOnTheNoticeThatWasSwappedOut_DoesNotAnswerTheQuestion()
        {
            var card = NewCard();
            Task<ApprovalResponse> notice = card.Present(Notice("tin"), CancellationToken.None)!;
            ApprovalChoiceViewModel staleButton = card.Choices[0]; // nút "Đóng" của thẻ thông báo đang hiện
            Task<ApprovalResponse> question = card.Present(Question("hỏi"), CancellationToken.None)!;
            staleButton.Command.Execute(null);
            Assert.False(question.IsCompleted); // nút cũ không trả lời thay thẻ hỏi
            Assert.False(notice.IsCompleted);
            Assert.Equal("hỏi", card.Instruction);
        }

        [Fact]
        public void CardPrompts_NotifyMarksTheCardAsANotice_SoAQuestionOutranksIt()
        {
            string prompts = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "Safety", "CardPrompts.cs"));
            Assert.Contains("isNotice: true", prompts);
            var card = NewCard();
            var cardPrompts = new CardPrompts(new ImmediateWaiter());
            cardPrompts.Attach(card);
            Assert.True(cardPrompts.Notify("tin", "nội dung"));
            Task<ApprovalResponse> question = card.Present(Question("hỏi"), CancellationToken.None)!;
            Assert.Equal("hỏi", card.Instruction);
            Assert.False(question.IsCompleted);
        }

        private sealed class ImmediateWaiter : IApprovalWaiter
        {
            public bool Wait(Task task, TimeSpan timeout) => task.Wait(timeout);
        }

        // ---------------------------------------------------------------- (d) câu báo hoàn tác không mất khi lượt bị chặn

        private sealed class RecordingBackend : IChatBackend
        {
            public List<string> Texts { get; } = new List<string>();

            public Action? OnTurn { get; set; }

            public string ModeDescription => "thử";

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                Texts.Add(request.Text);
                OnTurn?.Invoke();
                sink.AppendText("ok");
                return Task.CompletedTask;
            }

            public void ResetConversation()
            {
            }
        }

        private sealed class UndoRig
        {
            public UndoRig(Func<string?> blockReason)
            {
                Backend = new RecordingBackend();
                var dispatcher = new InlineUiDispatcher();
                Vm = new ChatViewModel(new DeviceGuardedChatBackend(Backend, blockReason), dispatcher);
                Card = new ApprovalCardViewModel(dispatcher, TimeSpan.Zero);
                Vm.AttachApproval(Card);
                Revit = new FakeRevitUndo();
                Controller = new UndoController(new UndoLedger(ToolNames.TransactionPrefix, ToolNames.InnerTransactionPrefix), Revit, dispatcher, null, TimeSpan.FromMilliseconds(400));
                Revit.Controller = Controller;
                Vm.AttachSettings(new MemoryChatPreferencesStore(new ChatPreferences(null, ClaudeEffort.Default, false, true)), _ => { });
                Vm.AttachUndo(Controller);
            }

            public RecordingBackend Backend { get; }

            public ChatViewModel Vm { get; }

            public ApprovalCardViewModel Card { get; }

            public FakeRevitUndo Revit { get; }

            public UndoController Controller { get; }

            public async Task SendAsync(string text)
            {
                Vm.InputText = text;
                Vm.Send();
                await Vm.CurrentTurn;
            }
        }

        [Fact]
        public async Task TheUndoNote_SurvivesATurnTheDeviceLayerBlocked_AndGoesWithTheNextSentTurn()
        {
            string? block = null;
            var rig = new UndoRig(() => block);
            // Một lượt có ghi vào mô hình, rồi khách hoàn tác và đồng ý.
            rig.Backend.OnTurn = () => rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 1, 2);
            await rig.SendAsync("vẽ nhà");
            rig.Backend.OnTurn = null;
            rig.Controller.UndoCommand.Execute(null);
            Assert.True(rig.Card.IsOpen);
            rig.Card.Choose(0);
            await rig.Controller.CurrentOperation;

            // Lượt kế tiếp bị chặn (máy hết hạn / bị khoá): không gửi gì cho Claude, câu báo hoàn tác không được mất.
            block = "máy bị khoá";
            int sentBefore = rig.Backend.Texts.Count;
            await rig.SendAsync("câu bị chặn");
            Assert.Equal(sentBefore, rig.Backend.Texts.Count);

            block = null;
            await rig.SendAsync("câu được gửi");
            string sent = rig.Backend.Texts.Last();
            Assert.StartsWith(ChatTexts.UndoNoteForClaude, sent);
            Assert.EndsWith("câu được gửi", sent);

            // Gửi rồi thì câu báo hết: lượt sau không có nữa.
            await rig.SendAsync("lượt sau nữa");
            Assert.DoesNotContain(ChatTexts.UndoNoteForClaude, rig.Backend.Texts.Last());
        }

        [Fact]
        public void TheController_CanGiveBackANoteItHandedOut()
        {
            var revit = new FakeRevitUndo();
            var controller = new UndoController(new UndoLedger(ToolNames.TransactionPrefix, ToolNames.InnerTransactionPrefix), revit, new InlineUiDispatcher(), null, TimeSpan.FromMilliseconds(400));
            Assert.Null(controller.TakeNoteForClaude());
            controller.RestoreNoteForClaude();
            Assert.Equal(ChatTexts.UndoNoteForClaude, controller.TakeNoteForClaude());
            Assert.Null(controller.TakeNoteForClaude());
        }

        // ---------------------------------------------------------------- (e) bỏ cửa sổ Giới thiệu

        private sealed class AboutHost : ISupportBundleHost, ISystemCheckSource
        {
            public ISystemCheckSource CheckSource => this;

            public string Text { get; set; } = "Phiên bản add-in: 1.2.3\nBản build cho Revit: 2025";

            public string DescribeInstallation() => Text;

            public ISupportBundleLogSource? Logs => null;

            public Task<SupportBundleInfo> GetInfoAsync(CancellationToken cancellationToken) => Task.FromResult(new SupportBundleInfo());

            public SupportBundlePrivacy Privacy => new SupportBundlePrivacy(null, null, null);

            public string? DesktopFolder => null;

            public string? ChooseSavePath(string suggestedFileName) => null;

            public Task<ClaudeProbe> ProbeClaudeAsync(CancellationToken cancellationToken) =>
                Task.FromResult(new ClaudeProbe());

            public Task<AccountStatus?> ProbeAccountAsync(CancellationToken cancellationToken) => Task.FromResult<AccountStatus?>(null);

            public McpProbe ProbeMcp() => new McpProbe();

            public RevitProbe ProbeRevit() => new RevitProbe();

            public string? DataDirectory => null;

            public DeviceProbe ProbeDevice() => new DeviceProbe();
        }

        [Fact]
        public void TheVersionInfoOfTheOldAboutWindow_IsInTheSettingsAndCopyable()
        {
            var chat = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());
            var host = new AboutHost();
            chat.AttachDiagnostics(host);
            SettingsViewModel settings = chat.Settings;
            Assert.Contains("Phiên bản add-in: 1.2.3", settings.AboutText);

            string? copied = null;
            chat.ClipboardWriter = text => copied = text;
            Assert.True(settings.CopyAboutCommand.CanExecute(null));
            settings.CopyAboutCommand.Execute(null);
            Assert.Equal(host.Text, copied);
            Assert.Equal(ChatTexts.AboutCopied, settings.AboutFeedback);

            host.Text = "Phiên bản add-in: 9.9.9";
            settings.Open(SettingsSection.Diagnostics); // mở bảng thì đọc lại
            Assert.Contains("9.9.9", settings.AboutText);
        }

        [Fact]
        public void AboutWindowIsGone_TheRibbonButtonOpensTheChatSettings_AndTheFallbackIsTheNoticePath()
        {
            Assert.False(File.Exists(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "AboutWindow.xaml")));
            Assert.False(File.Exists(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "AboutWindow.xaml.cs")));
            string command = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "Commands", "AboutCommand.cs"));
            Assert.Contains("ChatPaneHost.OpenDiagnostics(", command);
            Assert.Contains("ChatNotice.Show(", command);
            Assert.DoesNotContain("ShowDialog", command);
            Assert.DoesNotContain("new AboutWindow", command);
            string host = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "ChatPaneHost.cs"));
            Assert.Contains("SettingsSection.Diagnostics", host);

            // Bảng Cài đặt có khối thông tin phiên bản và nút Chép.
            string xaml = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "SettingsPanel.xaml"));
            Assert.Contains("AboutText", xaml);
            Assert.Contains("CopyAboutCommand", xaml);

            // Mọi thứ cửa sổ cũ có nằm trong nội dung chẩn đoán.
            string info = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "DiagnosticsInfo.cs"));
            foreach (string part in new[] { "Phiên bản add-in", "Bản build cho Revit", "Revit đang chạy", ".NET:", "Hệ điều hành", "Thư mục add-in", "DeviceHost.Describe()", "CẢNH BÁO" })
            {
                Assert.Contains(part, info);
            }
        }
    }
}
