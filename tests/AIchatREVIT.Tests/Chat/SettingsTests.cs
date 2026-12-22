using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Settings;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>
    /// Đợt cải thiện UX (bước 2, nhóm A): bảng Cài đặt (tài khoản, model, mức suy nghĩ, công tắc), dòng nhắc đăng nhập, lỗi do gói hoặc
    /// model mở đúng phần Cài đặt. Test view model, không WPF, không chạy Claude Code thật.
    /// </summary>
    public sealed class SettingsTests
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        private static async Task WaitAsync(Task task)
        {
            Assert.Same(task, await Task.WhenAny(task, Task.Delay(Timeout)));
            await task;
        }

        private static ChatViewModel NewChat(FakeSetupAccount? account = null, IChatBackend? backend = null, IChatPrompts? prompts = null) =>
            new ChatViewModel(backend ?? new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher(), account, prompts);

        // ---- Lưu lựa chọn ----

        [Fact]
        public void Preferences_RoundTripThroughTheFile_AndOnlyHoldModelAndEffort()
        {
            using (var temp = new TempDirectory())
            {
                var file = new ChatPreferencesFile(temp.Path);
                Assert.Same(ChatPreferences.Default, file.Load());

                file.Save(new ChatPreferences("sonnet", ClaudeEffort.High));
                ChatPreferences loaded = new ChatPreferencesFile(temp.Path).Load();
                Assert.Equal("sonnet", loaded.Model);
                Assert.Equal(ClaudeEffort.High, loaded.Effort);
                Assert.Equal("{\"model\":\"sonnet\",\"effort\":\"high\"}", File.ReadAllText(file.Path));
                Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(file.Path)!, "*.tmp"));

                file.Save(ChatPreferences.Default);
                Assert.Equal("{\"effort\":\"default\"}", File.ReadAllText(file.Path));
            }
        }

        [Theory]
        [InlineData("khong phai json")]
        [InlineData("[1,2]")]
        [InlineData("{\"model\":\"--dangerously-skip-permissions\",\"effort\":\"ultra\"}")]
        [InlineData("{\"model\":\"a b\",\"effort\":5}")]
        [InlineData("{\"model\":\"-x\"}")]
        public void BrokenOrHostileFile_FallsBackToFollowClaudeCode(string content)
        {
            using (var temp = new TempDirectory())
            {
                var file = new ChatPreferencesFile(temp.Path);
                Directory.CreateDirectory(Path.GetDirectoryName(file.Path)!);
                File.WriteAllText(file.Path, content);
                ChatPreferences loaded = file.Load();
                Assert.Null(loaded.Model);
                Assert.Equal(ClaudeEffort.Default, loaded.Effort);
                Assert.True(loaded.ToRunPreferences().IsDefault);
            }
        }

        [Fact]
        public void OversizedFile_IsIgnored_AndUnknownFieldsAreNeverWrittenBack()
        {
            using (var temp = new TempDirectory())
            {
                var file = new ChatPreferencesFile(temp.Path);
                Directory.CreateDirectory(Path.GetDirectoryName(file.Path)!);
                File.WriteAllText(file.Path, "{\"model\":\"opus\",\"pad\":\"" + new string('x', ChatPreferencesFile.MaxChars * 5) + "\"}");
                Assert.Null(file.Load().Model);

                File.WriteAllText(file.Path, "{\"model\":\"opus\",\"email\":\"a@b.c\",\"effort\":\"low\"}");
                ChatPreferences loaded = file.Load();
                file.Save(loaded);
                string written = File.ReadAllText(file.Path);
                Assert.DoesNotContain("email", written);
                Assert.Equal("{\"model\":\"opus\",\"effort\":\"low\"}", written);
            }
        }

        // ---- Chọn model và mức suy nghĩ ----

        [Fact]
        public void Defaults_FollowClaudeCode_AndAddNoFlags()
        {
            ChatViewModel vm = NewChat();
            SettingsViewModel settings = vm.Settings;
            Assert.True(settings.Models[0].IsSelected);
            Assert.Null(settings.Models[0].Key);
            Assert.Equal(ChatTexts.SettingsFollowClaudeCode, settings.Models[0].Name);
            Assert.True(settings.Efforts[0].IsSelected);
            Assert.Equal(new[] { ChatTexts.SettingsFollowClaudeCode, "Thấp", "Vừa", "Cao" }, settings.Efforts.Select(e => e.Name).ToArray());
            Assert.All(settings.Efforts.Concat(settings.Models), c => Assert.True(c.HasDescription));
            Assert.All(new[] { "opus", "sonnet", "haiku", "fable" }, id => Assert.Contains(settings.Models, m => m.Key == id));
        }

        [Fact]
        public void PickingAModelAndEffort_AppliesToTheNextTurnAndIsSaved()
        {
            var store = new MemoryChatPreferencesStore();
            var applied = new List<ClaudeRunPreferences>();
            ChatViewModel vm = NewChat();
            vm.AttachSettings(store, applied.Add);
            Assert.True(Assert.Single(applied).IsDefault); // đọc lựa chọn đã lưu và áp ngay lúc gắn

            SettingsChoiceViewModel sonnet = vm.Settings.Models.Single(m => m.Key == "sonnet");
            sonnet.IsSelected = true;
            Assert.Equal("sonnet", applied.Last().Model);
            Assert.Equal(ClaudeEffort.Default, applied.Last().Effort);
            Assert.Equal("sonnet", store.Current.Model);
            Assert.True(sonnet.IsSelected);
            Assert.Single(vm.Settings.Models, m => m.IsSelected);

            vm.Settings.Efforts.Single(e => e.Name == "Cao").IsSelected = true;
            Assert.Equal("sonnet", applied.Last().Model);
            Assert.Equal(ClaudeEffort.High, applied.Last().Effort);
            Assert.Equal(ClaudeEffort.High, store.Current.Effort);
            Assert.Equal("high", applied.Last().EffortFlagValue);

            // Bấm lại dòng đang chọn thì vẫn là đang chọn (không bỏ chọn).
            sonnet.IsSelected = false;
            Assert.True(sonnet.IsSelected);

            // Quay về "Theo Claude Code": không còn cờ nào.
            vm.Settings.Models[0].IsSelected = true;
            vm.Settings.Efforts[0].IsSelected = true;
            Assert.True(applied.Last().IsDefault);
            Assert.True(store.Current.ToRunPreferences().IsDefault);
        }

        [Fact]
        public void SavedChoice_IsAppliedWhenTheSettingsAreAttached_EvenIfTheListDoesNotHaveIt()
        {
            var store = new MemoryChatPreferencesStore(new ChatPreferences("claude-sonnet-5-5", ClaudeEffort.Low));
            var applied = new List<ClaudeRunPreferences>();
            ChatViewModel vm = NewChat();
            vm.AttachSettings(store, applied.Add);

            Assert.Equal("claude-sonnet-5-5", Assert.Single(applied).Model);
            Assert.Equal(ClaudeEffort.Low, applied[0].Effort);
            SettingsChoiceViewModel selected = Assert.Single(vm.Settings.Models, m => m.IsSelected);
            Assert.Equal("claude-sonnet-5-5", selected.Name);
            Assert.Equal(ChatTexts.SettingsCustomModelDescription, selected.Description);
            Assert.Equal("Thấp", Assert.Single(vm.Settings.Efforts, e => e.IsSelected).Name);
        }

        [Fact]
        public void AFailedSave_StillAppliesTheChoice_AndShowsOneLine()
        {
            var store = new MemoryChatPreferencesStore { FailOnSave = true };
            var applied = new List<ClaudeRunPreferences>();
            ChatViewModel vm = NewChat();
            vm.AttachSettings(store, applied.Add);

            vm.Settings.Models.Single(m => m.Key == "haiku").IsSelected = true;
            Assert.Equal("haiku", applied.Last().Model);
            Assert.True(vm.Settings.SaveFailed);
            Assert.Equal(ChatTexts.SettingsSaveFailed, vm.Settings.SaveFailedText);

            store.FailOnSave = false;
            vm.Settings.Efforts.Single(e => e.Name == "Vừa").IsSelected = true;
            Assert.False(vm.Settings.SaveFailed);
        }

        [Fact]
        public async Task OpeningTheSettings_AsksClaudeCodeForTheModelList_OncePerLogin()
        {
            var account = new FakeSetupAccount { Status = new AccountStatus(AccountState.LoggedIn, "Đã đăng nhập", plan: AccountPlan.Pro) };
            account.Models = new[] { new ModelChoice("claude-opus-4-7", "Opus 4.7", "Mạnh nhất."), new ModelChoice("claude-haiku-4-5", "Haiku 4.5", string.Empty) };
            var store = new MemoryChatPreferencesStore(new ChatPreferences("claude-haiku-4-5", ClaudeEffort.Default));
            ChatViewModel vm = NewChat(account);
            vm.AttachSettings(store, p => { });
            // Giữ câu trả lời lại cho tới khi đã thấy "đang tải": không thì luồng nền có thể xong trước câu Assert.
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            account.ModelsGate = gate.Task;

            vm.Settings.IsOpen = true;
            Assert.True(vm.Settings.ModelsLoading);
            gate.SetResult(true);
            await WaitAsync(vm.Settings.ModelsTask);
            Assert.False(vm.Settings.ModelsLoading);
            Assert.Equal(new[] { null, "claude-opus-4-7", "claude-haiku-4-5" }, vm.Settings.Models.Select(m => m.Key).ToArray());
            Assert.Equal("claude-haiku-4-5", Assert.Single(vm.Settings.Models, m => m.IsSelected).Key);

            vm.Settings.IsOpen = false;
            vm.Settings.IsOpen = true;
            await WaitAsync(vm.Settings.ModelsTask);
            Assert.Equal(1, account.ModelCalls);
        }

        [Fact]
        public async Task ModelListThatCannotBeRead_KeepsTheFixedList()
        {
            var account = new FakeSetupAccount { ModelsError = new InvalidOperationException("hỏng") };
            ChatViewModel vm = NewChat(account);
            vm.Settings.IsOpen = true;
            await WaitAsync(vm.Settings.ModelsTask);
            Assert.False(vm.Settings.ModelsLoading);
            Assert.Contains(vm.Settings.Models, m => m.Key == "opus");
        }

        // ---- Tài khoản trong Cài đặt và dòng nhắc ----

        [Fact]
        public async Task NotLoggedIn_ShowsOneLineWithALoginButton_ThatOpensTheAccountSection()
        {
            var account = new FakeSetupAccount { Status = new AccountStatus(AccountState.LoggedOut, AgentTexts.AccountLoggedOut) };
            ChatViewModel vm = NewChat(account);
            Assert.False(vm.ShowAccountNag); // đang kiểm: chưa nhắc
            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);

            Assert.True(vm.ShowAccountNag);
            Assert.True(vm.ShowAccountNagButton);
            Assert.Equal(ChatTexts.NagLoggedOut, vm.AccountNagText);
            Assert.Equal(ChatTexts.Login, vm.AccountNagButtonText);

            var requested = new List<SettingsSection>();
            vm.Settings.SectionRequested += (s, section) => requested.Add(section);
            Assert.False(vm.Settings.IsOpen);
            vm.OpenAccountSettingsCommand.Execute(null);
            Assert.True(vm.Settings.IsOpen);
            Assert.Equal(new[] { SettingsSection.Account }, requested);
        }

        [Fact]
        public async Task NotInstalled_NagOffersToInstall_WhenThereIsAnInstaller_AndPointsToSettingsWhenThereIsNot()
        {
            var withInstaller = new FakeSetupAccount { Status = new AccountStatus(AccountState.NotInstalled, AgentTexts.AccountNotInstalledWillInstall, canLogin: true) };
            ChatViewModel vm = NewChat(withInstaller);
            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);
            Assert.Equal(ChatTexts.NagNotInstalled, vm.AccountNagText);
            Assert.Equal(ChatTexts.Login, vm.AccountNagButtonText);

            var manual = new FakeSetupAccount { Status = new AccountStatus(AccountState.NotInstalled, AgentTexts.AccountNotInstalled, canLogin: false) };
            vm = NewChat(manual);
            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);
            Assert.True(vm.ShowAccountNag);
            Assert.Equal(ChatTexts.NagOpenSettings, vm.AccountNagButtonText);
        }

        [Fact]
        public async Task LoggedInOnAUsablePlan_ShowsNoNag_AndTheSettingsShowThePlanNotTheEmail()
        {
            var account = new FakeSetupAccount { Status = new AccountStatus(AccountState.LoggedIn, AgentTexts.LoggedInWithPlan(AccountPlan.Max), plan: AccountPlan.Max, authMethod: "claude.ai") };
            ChatViewModel vm = NewChat(account);
            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);

            Assert.False(vm.ShowAccountNag);
            Assert.Equal("Gói tài khoản: Max", vm.Settings.PlanLine);
            Assert.True(vm.Settings.HasPlanLine);
            Assert.False(vm.Settings.HasPlanWarning);
            Assert.Contains("Max", vm.Settings.StatusText);
            Assert.True(vm.LogoutCommand.CanExecute(null));
        }

        [Fact]
        public async Task FreePlan_IsReportedWithALogoutHint_AndDoesNotBlockSending()
        {
            var account = new FakeSetupAccount { Status = new AccountStatus(AccountState.LoggedIn, AgentTexts.LoggedInWithPlan(AccountPlan.Free), plan: AccountPlan.Free) };
            ChatViewModel vm = NewChat(account);
            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);

            Assert.True(vm.ShowAccountNag);
            Assert.Equal(ChatTexts.NagPlanNotUsable, vm.AccountNagText);
            Assert.Contains("Pro, Max hoặc Ultra", vm.AccountNagText);
            Assert.Equal(ChatTexts.NagOpenSettings, vm.AccountNagButtonText);
            Assert.True(vm.Settings.HasPlanWarning);
            Assert.Contains("Pro, Max hoặc Ultra", vm.Settings.PlanWarning);
            Assert.Contains("Đăng xuất", vm.Settings.PlanWarning);
            Assert.True(vm.LogoutCommand.CanExecute(null));

            // Quyết định tự chọn: không tự chặn Gửi theo gói đọc được (đọc sai thì chặn oan người trả phí); Claude Code từ chối thì báo.
            vm.InputText = "chào";
            Assert.True(vm.CanSend);
        }

        [Fact]
        public async Task Login_ReportsEachPhase_ThenStopsShowingTheNag()
        {
            var account = new FakeSetupAccount { Status = new AccountStatus(AccountState.LoggedOut, AgentTexts.AccountLoggedOut) };
            account.LoginSteps = new[] { AccountPhase.Preparing, AccountPhase.WaitingForBrowser, AccountPhase.NeedsCodePaste };
            account.LoginResult = new AccountStatus(AccountState.LoggedIn, AgentTexts.LoggedInWithPlan(AccountPlan.Pro), plan: AccountPlan.Pro);
            var dispatcher = new QueuedDispatcher();
            ChatViewModel vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), dispatcher, account);
            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);
            dispatcher.Pump();

            var texts = new List<string>();
            account.AfterPhase = () => { dispatcher.Pump(); texts.Add(vm.AccountNagText); };
            vm.LoginCommand.Execute(null);
            await WaitAsync(vm.CurrentAccountTask);
            dispatcher.Pump();

            Assert.Equal(new[] { AgentTexts.StatusPreparing, AgentTexts.StatusLoginBrowser, AgentTexts.StatusLoginPasteCode }, texts);
            Assert.False(vm.ShowAccountNag);
            Assert.Contains(vm.Messages, m => m.Text == ChatTexts.LoginPasteCodeNotice);
            Assert.DoesNotContain(vm.Messages, m => m.Text == AgentTexts.LoginStarted); // đăng nhập ẩn: không còn lời "cửa sổ lệnh sẽ mở"
            Assert.Contains("Pro", vm.AccountText);
        }

        [Fact]
        public async Task WhileLoggingIn_TheNagShowsProgressWithoutAButton()
        {
            var account = new FakeSetupAccount { Status = new AccountStatus(AccountState.LoggedOut, AgentTexts.AccountLoggedOut), Hang = true };
            ChatViewModel vm = NewChat(account);
            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);

            vm.LoginCommand.Execute(null);
            Assert.True(vm.ShowAccountNag);
            Assert.False(vm.ShowAccountNagButton);
            Assert.False(vm.LoginCommand.CanExecute(null));
            Assert.False(vm.Settings.LoginCommand.CanExecute(null));
            vm.Dispose();
        }

        [Fact]
        public async Task FailedInstall_OffersTheCommandToCopy_AndTheCopyButtonWritesItToTheClipboard()
        {
            var account = new FakeSetupAccount { Status = new AccountStatus(AccountState.NotInstalled, AgentTexts.AccountNotInstalledWillInstall, canLogin: true) };
            account.LoginResult = account.Status;
            account.LoginCommandToCopy = AgentTexts.InstallCommand;
            account.LoginSucceeds = false;
            account.LoginMessage = AgentTexts.InstallBlocked;
            ChatViewModel vm = NewChat(account);
            string? clipboard = null;
            vm.ClipboardWriter = text => clipboard = text;
            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);
            Assert.False(vm.Settings.HasCopyableCommand);
            Assert.False(vm.Settings.CopyCommand.CanExecute(null));

            vm.LoginCommand.Execute(null);
            await WaitAsync(vm.CurrentAccountTask);

            Assert.True(vm.Settings.HasCopyableCommand);
            Assert.Equal(AgentTexts.InstallCommand, vm.Settings.CopyableCommand);
            Assert.Contains(vm.Messages, m => m.Text == AgentTexts.InstallBlocked && m.IsError);
            vm.Settings.CopyCommand.Execute(null);
            Assert.Equal(AgentTexts.InstallCommand, clipboard);
            Assert.Equal(ChatTexts.SettingsCopied, vm.Settings.CopyFeedback);

            // Làm lại một việc tài khoản khác thì lệnh cũ biến mất.
            account.LoginCommandToCopy = null;
            vm.RefreshAccountCommand.Execute(null);
            await WaitAsync(vm.CurrentAccountTask);
            Assert.False(vm.Settings.HasCopyableCommand);
            Assert.Null(vm.Settings.CopyFeedback);
        }

        [Fact]
        public async Task Logout_StaysInSettings_AsksFirst_AndPutsTheBrowserHintInTheChat()
        {
            var account = new FakeSetupAccount { Status = new AccountStatus(AccountState.LoggedIn, "Đã đăng nhập", plan: AccountPlan.Pro) };
            account.LogoutMessage = "Đã đăng xuất. Bấm Đăng xuất ở trang vừa mở để đổi tài khoản.";
            var prompts = new FakePromptsAnswering { Answer = true };
            ChatViewModel vm = NewChat(account, prompts: prompts);
            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);
            account.Status = new AccountStatus(AccountState.LoggedOut, AgentTexts.AccountLoggedOut);

            Assert.True(vm.Settings.LogoutCommand.CanExecute(null));
            vm.Settings.LogoutCommand.Execute(null);
            await WaitAsync(vm.CurrentAccountTask);

            Assert.Equal(1, prompts.Asked);
            Assert.Equal(account.LogoutMessage, vm.Messages.Last().Text);
            Assert.True(vm.ShowAccountNag); // đã đăng xuất: nhắc đăng nhập lại
        }

        [Fact]
        public async Task PlanNotUsableFromAChatTurn_RemembersFree_AndOpensTheAccountSection()
        {
            var account = new FakeSetupAccount { Status = new AccountStatus(AccountState.LoggedIn, "Đã đăng nhập", plan: AccountPlan.Unknown) };
            var backend = new ThrowingBackend(new ChatBackendException(AgentTexts.PlanNotUsable, ChatFailureKind.PlanNotUsable));
            ChatViewModel vm = NewChat(account, backend);
            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);
            var requested = new List<SettingsSection>();
            vm.Settings.SectionRequested += (s, section) => requested.Add(section);

            vm.InputText = "chào";
            vm.Send();
            await WaitAsync(vm.CurrentTurn);

            Assert.True(account.NotedPlanNotUsable);
            Assert.True(vm.Settings.IsOpen);
            Assert.Equal(new[] { SettingsSection.Account }, requested);
            Assert.Equal(AgentTexts.PlanNotUsable, vm.Messages.Last().Text.Replace(ChatTexts.NoticeErrorPrefix, string.Empty));
        }

        [Fact]
        public async Task ModelUnavailableFromAChatTurn_OpensTheModelSection()
        {
            var backend = new ThrowingBackend(new ChatBackendException(AgentTexts.ModelUnavailableChosen, ChatFailureKind.ModelUnavailable));
            ChatViewModel vm = NewChat(backend: backend);
            var requested = new List<SettingsSection>();
            vm.Settings.SectionRequested += (s, section) => requested.Add(section);

            vm.InputText = "chào";
            vm.Send();
            await WaitAsync(vm.CurrentTurn);

            Assert.True(vm.Settings.IsOpen);
            Assert.Equal(new[] { SettingsSection.Model }, requested);
        }

        [Fact]
        public async Task OtherErrors_DoNotOpenTheSettings()
        {
            ChatViewModel vm = NewChat(backend: new ThrowingBackend(new ChatBackendException("lỗi mạng")));
            vm.InputText = "chào";
            vm.Send();
            await WaitAsync(vm.CurrentTurn);
            Assert.False(vm.Settings.IsOpen);
        }

        [Fact]
        public void WithoutAnAccountService_TheSettingsStillOpen_AndTheAccountPartHasNoButtons()
        {
            // Không có dịch vụ tài khoản (chế độ thử): bảng vẫn mở được, phần Tài khoản báo chế độ thử và không có nút.
            ChatViewModel vm = NewChat();
            Assert.False(vm.Settings.HasAccount);
            Assert.Equal(ChatTexts.SettingsNoAccount, vm.Settings.StatusText);
            vm.Settings.Open();
            Assert.True(vm.Settings.IsOpen);
            Assert.False(vm.Settings.LoginCommand.CanExecute(null));
            Assert.False(vm.ShowAccountNag);
        }

        // ---- Công tắc lịch sử ----

        [Fact]
        public void HistoryToggle_InSettings_IsTheSameSwitchAsTheHistoryMenu()
        {
            using (var temp = new TempDirectory())
            {
                var settingsFile = new MemoryChatHistorySettings(enabled: true);
                var backend = new EchoChatBackend(EchoChatBackendOptions.Immediate);
                ChatViewModel vm = NewChat(backend: backend);
                Assert.False(vm.Settings.HasHistoryToggle);

                var history = new ChatHistoryController(new ChatHistoryStore(temp.Path), settingsFile, null);
                vm.AttachHistory(history);
                Assert.True(vm.Settings.HasHistoryToggle);
                Assert.True(vm.Settings.CanChangeHistory);
                Assert.True(vm.Settings.HistoryEnabled);

                vm.Settings.HistoryEnabled = false;
                Assert.False(settingsFile.Enabled);
                Assert.False(history.IsEnabled);
                Assert.False(vm.Settings.HistoryEnabled);

                history.ToggleEnabledCommand.Execute(null); // lối tắt trong menu Lịch sử
                Assert.True(vm.Settings.HistoryEnabled);
                Assert.Equal(history.StateText, vm.Settings.HistoryStateText);
            }
        }

        // ---- Chỗ giao nhau ----

        [Fact]
        public void TheSettingsCode_NeverBuildsAClaudeRequest_AndHoldsNoAccountDetails()
        {
            foreach (string file in new[]
            {
                RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "ViewModels", "SettingsViewModel.cs"),
                RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "Settings", "ChatPreferences.cs"),
            })
            {
                string text = File.ReadAllText(file);
                Assert.DoesNotContain("new ChatTurnRequest", text);
                Assert.DoesNotContain("email", text, StringComparison.OrdinalIgnoreCase);
            }
        }

        // ---- Bản giả ----

        private sealed class QueuedDispatcher : IUiDispatcher
        {
            private readonly Queue<Action> _queue = new Queue<Action>();

            public void Post(Action action)
            {
                lock (_queue)
                {
                    _queue.Enqueue(action);
                }
            }

            public void Pump()
            {
                while (true)
                {
                    Action? next;
                    lock (_queue)
                    {
                        next = _queue.Count > 0 ? _queue.Dequeue() : null;
                    }

                    if (next == null)
                    {
                        return;
                    }

                    next();
                }
            }
        }

        private sealed class FakePromptsAnswering : IChatPrompts
        {
            public bool Answer { get; set; }

            public int Asked { get; private set; }

            public bool Confirm(string title, string message, string confirmText, string cancelText)
            {
                Asked++;
                return Answer;
            }
        }

        private sealed class ThrowingBackend : IChatBackend
        {
            private readonly Exception _error;

            public ThrowingBackend(Exception error)
            {
                _error = error;
            }

            public string ModeDescription => "Thử";

            public void ResetConversation()
            {
            }

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken) => throw _error;
        }

        private sealed class FakeSetupAccount : IAccountSetupService
        {
            public AccountStatus Status { get; set; } = new AccountStatus(AccountState.LoggedOut, AgentTexts.AccountLoggedOut);

            public IReadOnlyList<ModelChoice> Models { get; set; } = ClaudeModelCatalog.Fallback;

            public Exception? ModelsError { get; set; }

            public int ModelCalls { get; private set; }

            /// <summary>Có thì danh sách model chỉ được trả sau khi việc này xong (test mở cổng).</summary>
            public Task? ModelsGate { get; set; }

            public AccountPhase[] LoginSteps { get; set; } = new AccountPhase[0];

            public AccountStatus? LoginResult { get; set; }

            public bool LoginSucceeds { get; set; } = true;

            public string LoginMessage { get; set; } = AgentTexts.LoginDone;

            public string? LoginCommandToCopy { get; set; }

            public string LogoutMessage { get; set; } = AgentTexts.LogoutDone;

            public bool Hang { get; set; }

            public bool NotedPlanNotUsable { get; private set; }

            /// <summary>Chạy sau mỗi lần báo giai đoạn (test bơm hàng đợi giao diện rồi đọc chữ).</summary>
            public Action? AfterPhase { get; set; }

            public Task<AccountStatus> GetStatusAsync(bool recheckInstallation, CancellationToken cancellationToken) => Task.FromResult(Status);

            public Task<AccountActionResult> LoginAsync(CancellationToken cancellationToken) => LoginAsync(null, cancellationToken);

            public async Task<AccountActionResult> LoginAsync(IProgress<AccountPhase>? progress, CancellationToken cancellationToken)
            {
                foreach (AccountPhase phase in LoginSteps)
                {
                    progress?.Report(phase);
                    AfterPhase?.Invoke();
                }

                if (Hang)
                {
                    await Task.Delay(System.Threading.Timeout.Infinite, cancellationToken);
                }

                await Task.Yield();
                AccountStatus status = LoginResult ?? Status;
                Status = status;
                return new AccountActionResult(status, LoginMessage, LoginSucceeds, LoginCommandToCopy);
            }

            public async Task<AccountActionResult> LogoutAsync(CancellationToken cancellationToken)
            {
                await Task.Yield();
                return new AccountActionResult(Status, LogoutMessage, true);
            }

            public async Task<IReadOnlyList<ModelChoice>> GetModelChoicesAsync(CancellationToken cancellationToken)
            {
                ModelCalls++;
                if (ModelsGate != null)
                {
                    // Hạn dự phòng: add-in mà chặn luồng gọi để chờ danh sách thì cổng không được mở; hết hạn thì trả lời để test đỏ, không treo.
                    await Task.WhenAny(ModelsGate, Task.Delay(TimeSpan.FromSeconds(30))).ConfigureAwait(false);
                }

                if (ModelsError != null)
                {
                    throw ModelsError;
                }

                return Models;
            }

            public void NotePlanNotUsable() => NotedPlanNotUsable = true;
        }
    }
}
