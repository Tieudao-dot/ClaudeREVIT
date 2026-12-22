using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>Dòng tài khoản, Đăng nhập / Đăng xuất, tóm tắt cuối lượt của khung chat (giai đoạn 2).</summary>
    public sealed class ChatViewModelAccountTests
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        private static readonly AccountStatus LoggedIn = new AccountStatus(AccountState.LoggedIn, "Đã đăng nhập");
        private static readonly AccountStatus LoggedOut = new AccountStatus(AccountState.LoggedOut, "Chưa đăng nhập");

        private static async Task WaitAsync(Task task)
        {
            Assert.Same(task, await Task.WhenAny(task, Task.Delay(Timeout)));
            await task;
        }

        [Fact]
        public void WithoutAccountService_AccountBarIsHidden_AndCommandsOff()
        {
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());
            Assert.False(vm.HasAccount);
            Assert.False(vm.LoginCommand.CanExecute(null));
            Assert.False(vm.LogoutCommand.CanExecute(null));
            Assert.False(vm.RefreshAccountCommand.CanExecute(null));
            vm.EnsureAccountChecked();
            Assert.Equal(string.Empty, vm.AccountText);
        }

        [Fact]
        public async Task FirstShow_ChecksOnce_AndEnablesRightButtons()
        {
            var account = new FakeAccount { Status = LoggedOut };
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher(), account);
            Assert.True(vm.HasAccount);
            Assert.Equal(AgentTexts.AccountChecking, vm.AccountText);

            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);
            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);

            Assert.Equal(new[] { "status:False" }, account.Calls);
            Assert.Equal("Chưa đăng nhập", vm.AccountText);
            Assert.True(vm.LoginCommand.CanExecute(null));
            Assert.False(vm.LogoutCommand.CanExecute(null));
            Assert.True(vm.RefreshAccountCommand.CanExecute(null));
            Assert.False(vm.IsAccountBusy);
        }

        [Fact]
        public async Task ClaudeCodeProblemAtStartup_StillSaysWhyInTheChat()
        {
            // Feedback F4 bớt tin lúc mở; lỗi (vd bản Claude Code quá cũ) thì không được bớt: không có dòng nhắc nào khác nói lý do.
            string reason = AgentTexts.VersionTooOld(new ClaudeVersion(1, 0, 0), ClaudeCodeLimits.MinimumVersion);
            var account = new FakeAccount { Status = new AccountStatus(AccountState.ClaudeCodeProblem, AgentTexts.AccountUnknown, reason) };
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher(), account);

            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);

            ChatMessageViewModel hint = vm.Messages.Last();
            Assert.Equal(reason, hint.Text);
            Assert.True(hint.IsError);
        }

        [Fact]
        public async Task NotInstalled_ShowsOnlyTheNagAtStartup_InstallHintOnRecheck_AndNoLogin()
        {
            var account = new FakeAccount { Status = new AccountStatus(AccountState.NotInstalled, AgentTexts.AccountNotInstalled, AgentTexts.InstallHint) };
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher(), account);

            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);

            Assert.Equal(AgentTexts.AccountNotInstalled, vm.AccountText);
            Assert.Contains(AgentTexts.InstallHint, vm.AccountToolTip);
            // Feedback F4: mở khung chat lần đầu chỉ có dòng nhắc gọn, không thêm tin; bấm "Kiểm lại" thì có tin hướng dẫn.
            Assert.True(vm.ShowAccountNag);
            Assert.DoesNotContain(vm.Messages, m => m.Text == AgentTexts.InstallHint);
            vm.RefreshAccountCommand.Execute(null);
            await WaitAsync(vm.CurrentAccountTask);
            ChatMessageViewModel hint = vm.Messages.Last();
            Assert.Equal(AgentTexts.InstallHint, hint.Text);
            Assert.True(hint.IsError);
            Assert.False(vm.LoginCommand.CanExecute(null));
        }

        [Fact]
        public async Task Refresh_RechecksInstallation()
        {
            var account = new FakeAccount { Status = LoggedIn };
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher(), account);

            vm.RefreshAccountCommand.Execute(null);
            await WaitAsync(vm.CurrentAccountTask);

            Assert.Equal(new[] { "status:True" }, account.Calls);
            Assert.True(vm.LogoutCommand.CanExecute(null));
        }

        [Fact]
        public async Task Login_ExplainsWindow_ThenReportsResult()
        {
            var account = new FakeAccount { Status = LoggedOut };
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher(), account);
            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);
            account.Status = LoggedIn;

            vm.LoginCommand.Execute(null);
            await WaitAsync(vm.CurrentAccountTask);

            // Đọc danh sách tin sau khi việc đăng nhập (chạy trên luồng nền, InlineUiDispatcher không chuyển luồng) đã xong:
            // đọc giữa chừng thì danh sách có thể bị thêm tin đúng lúc đang duyệt (CI net48 bắt được ở bước test giai đoạn 2).
            List<string> texts = vm.Messages.Select(m => m.Text).ToList();
            int started = texts.IndexOf(AgentTexts.LoginStarted);
            Assert.True(started >= 0 && started < texts.IndexOf(AgentTexts.LoginDone));
            Assert.Equal("login", account.Calls.Last());
            Assert.Equal(AgentTexts.LoginDone, vm.Messages.Last().Text);
            Assert.False(vm.Messages.Last().IsError);
            Assert.Equal("Đã đăng nhập", vm.AccountText);
        }

        [Fact]
        public async Task Logout_AsksFirst_AndDoesNothingWhenDeclined()
        {
            var account = new FakeAccount { Status = LoggedIn };
            var prompts = new FakePrompts { Answer = false };
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher(), account, prompts);
            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);

            vm.LogoutCommand.Execute(null);
            Assert.Equal(1, prompts.Asked);
            Assert.Equal(ChatTexts.LogoutConfirmTitle, prompts.LastTitle);
            Assert.Contains("cả máy", prompts.LastMessage);
            Assert.DoesNotContain("logout", account.Calls);

            prompts.Answer = true;
            account.Status = LoggedOut;
            vm.LogoutCommand.Execute(null);
            await WaitAsync(vm.CurrentAccountTask);

            Assert.Equal("logout", account.Calls.Last());
            Assert.Equal(AgentTexts.LogoutDone, vm.Messages.Last().Text);
            Assert.Equal("Chưa đăng nhập", vm.AccountText);
            Assert.False(vm.LogoutCommand.CanExecute(null));
        }

        [Fact]
        public async Task AccountButtons_AreOff_WhileAnswering()
        {
            var account = new FakeAccount { Status = LoggedIn };
            var backend = new BlockingBackend();
            var vm = new ChatViewModel(backend, new InlineUiDispatcher(), account);
            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);
            Assert.True(vm.LogoutCommand.CanExecute(null));

            vm.InputText = "x";
            vm.Send();
            Assert.False(vm.LoginCommand.CanExecute(null));
            Assert.False(vm.LogoutCommand.CanExecute(null));

            backend.Release();
            await WaitAsync(vm.CurrentTurn);
            Assert.True(vm.LogoutCommand.CanExecute(null));
        }

        [Fact]
        public async Task BackendError_RefreshesAccountSilently()
        {
            var account = new FakeAccount { Status = LoggedOut };
            var vm = new ChatViewModel(new ThrowingBackend(new ChatBackendException(AgentTexts.NotLoggedIn)), new InlineUiDispatcher(), account);

            vm.InputText = "x";
            vm.Send();
            await WaitAsync(vm.CurrentTurn);
            await WaitAsync(vm.CurrentAccountTask);

            Assert.Equal(new[] { "status:False" }, account.Calls);
            Assert.Equal(ChatTexts.NoticeErrorPrefix + AgentTexts.NotLoggedIn, vm.Messages.Last().Text);
            Assert.Equal("Chưa đăng nhập", vm.AccountText);
        }

        [Fact]
        public async Task CompletedSummary_IsShownAfterReady()
        {
            var vm = new ChatViewModel(new SummaryBackend("xong sau 4,2 giây"), new InlineUiDispatcher());
            vm.InputText = "x";
            vm.Send();
            await WaitAsync(vm.CurrentTurn);

            Assert.Equal(ChatTexts.StatusReady + " · xong sau 4,2 giây", vm.StatusText);
        }

        [Fact]
        public async Task AccountFailure_IsShown_NotThrown()
        {
            var account = new FakeAccount { Error = new InvalidOperationException("hỏng") };
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher(), account);

            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);

            Assert.Equal(AgentTexts.AccountUnknown, vm.AccountText);
            Assert.True(vm.Messages.Last().IsError);
            Assert.False(vm.IsAccountBusy);
        }

        [Fact]
        public async Task AccountFailure_Details_AreRedacted()
        {
            var account = new FakeAccount { Error = new InvalidOperationException("auth status said " + "an" + "@" + "example.com sk-ant-oat01-abcdef") };
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher(), account);

            vm.EnsureAccountChecked();
            await WaitAsync(vm.CurrentAccountTask);

            string text = vm.Messages.Last().Text;
            Assert.Contains("[email]", text);
            Assert.Contains("[khoá]", text);
            Assert.DoesNotContain("@", text);
            Assert.DoesNotContain("sk-ant", text);
        }

        [Fact]
        public async Task Dispose_CancelsAccountWork_AndIgnoresLateResult()
        {
            var account = new FakeAccount { Status = LoggedIn, Hang = true };
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher(), account);
            vm.EnsureAccountChecked();
            int before = vm.Messages.Count;

            vm.Dispose();
            await WaitAsync(vm.CurrentAccountTask);

            Assert.Equal(before, vm.Messages.Count);
            Assert.False(vm.RefreshAccountCommand.CanExecute(null));
        }

        private sealed class FakeAccount : IAccountService
        {
            private readonly object _gate = new object();
            private readonly List<string> _calls = new List<string>();

            public AccountStatus Status { get; set; } = LoggedOut;

            public Exception? Error { get; set; }

            public bool Hang { get; set; }

            public List<string> Calls
            {
                get
                {
                    lock (_gate)
                    {
                        return new List<string>(_calls);
                    }
                }
            }

            public async Task<AccountStatus> GetStatusAsync(bool recheckInstallation, CancellationToken cancellationToken)
            {
                Record("status:" + recheckInstallation);
                await Work(cancellationToken);
                return Status;
            }

            public async Task<AccountActionResult> LoginAsync(CancellationToken cancellationToken)
            {
                Record("login");
                await Work(cancellationToken);
                return new AccountActionResult(Status, Status.State == AccountState.LoggedIn ? AgentTexts.LoginDone : AgentTexts.LoginNotDone, Status.State == AccountState.LoggedIn);
            }

            public async Task<AccountActionResult> LogoutAsync(CancellationToken cancellationToken)
            {
                Record("logout");
                await Work(cancellationToken);
                return new AccountActionResult(Status, AgentTexts.LogoutDone, true);
            }

            private void Record(string call)
            {
                lock (_gate)
                {
                    _calls.Add(call);
                }
            }

            private async Task Work(CancellationToken cancellationToken)
            {
                if (Hang)
                {
                    await Task.Delay(System.Threading.Timeout.Infinite, cancellationToken);
                }

                await Task.Yield();
                if (Error != null)
                {
                    throw Error;
                }
            }
        }

        private sealed class FakePrompts : IChatPrompts
        {
            public bool Answer { get; set; }

            public int Asked { get; private set; }

            public string? LastTitle { get; private set; }

            public string LastMessage { get; private set; } = string.Empty;

            public bool Confirm(string title, string message, string confirmText, string cancelText)
            {
                Asked++;
                LastTitle = title;
                LastMessage = message;
                Assert.Equal(ChatTexts.LogoutConfirmButton, confirmText);
                Assert.Equal(ChatTexts.CancelButton, cancelText);
                return Answer;
            }
        }

        private sealed class BlockingBackend : IChatBackend
        {
            private readonly TaskCompletionSource<bool> _release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public string ModeDescription => "Thử";

            public void Release() => _release.TrySetResult(true);

            public void ResetConversation()
            {
            }

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken) => _release.Task;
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

        private sealed class SummaryBackend : IChatBackend
        {
            private readonly string _summary;

            public SummaryBackend(string summary)
            {
                _summary = summary;
            }

            public string ModeDescription => "Thử";

            public void ResetConversation()
            {
            }

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                sink.AppendText("ok");
                sink.ReportCompleted(_summary);
                return Task.CompletedTask;
            }
        }
    }
}
