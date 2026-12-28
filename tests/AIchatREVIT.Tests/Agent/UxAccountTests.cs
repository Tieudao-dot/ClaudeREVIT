using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Agent.Processes;
using Xunit;

namespace AIchatREVIT.Tests.Agent
{
    /// <summary>Bộ chạy giả cho các kịch bản đăng nhập: trạng thái đăng nhập do test điều khiển, mọi tiến trình đăng nhập được ghi lại.</summary>
    internal sealed class LoginRig
    {
        private readonly FakeClock _clock;
        private int _statusCalls;

        public LoginRig(FakeClock clock)
        {
            _clock = clock;
            Launcher = new FakeLauncher(Handle);
        }

        public FakeLauncher Launcher { get; }

        /// <summary>Số lần đã hỏi trạng thái (tính từ 1) → đã đăng nhập chưa.</summary>
        public Func<int, bool> LoggedIn { get; set; } = n => false;

        public string AuthMethod { get; set; } = "claude.ai";

        /// <summary>Làm gì với một tiến trình đăng nhập mới (null: để nó chạy mãi).</summary>
        public Action<FakeChildProcess>? OnLogin { get; set; }

        public List<(bool Interactive, TimeSpan At)> LoginStarts { get; } = new List<(bool, TimeSpan)>();

        public int StatusCalls => Volatile.Read(ref _statusCalls);

        private void Handle(FakeChildProcess p)
        {
            IReadOnlyList<string> args = p.Spec.Arguments;
            if (args.Contains("login"))
            {
                lock (LoginStarts)
                {
                    LoginStarts.Add((p.Spec.Interactive, _clock.Elapsed));
                }

                OnLogin?.Invoke(p);
            }
            else if (args.Contains("status"))
            {
                int n = Interlocked.Increment(ref _statusCalls);
                bool ok = LoggedIn(n);
                Task.Run(() =>
                {
                    p.WriteLine(ok ? "{\"loggedIn\":true,\"authMethod\":\"" + AuthMethod + "\"}" : "{\"loggedIn\":false,\"authMethod\":\"none\"}");
                    p.Exit(ok ? 0 : 1);
                });
            }
            else
            {
                Task.Run(() => p.Exit(0));
            }
        }
    }

    public sealed class AccountPlanStatusTests
    {
        private static readonly ClaudeVersion Version = new ClaudeVersion(2, 1, 340);

        private static ClaudeCodeOptions Options() => new ClaudeCodeOptions { CommandTimeout = TimeSpan.FromSeconds(5) };

        private static ClaudeAccountInfo Info(AccountPlan plan) => new ClaudeAccountInfo(plan, new[] { new ModelChoice("opus", "Opus", "x") });

        private static ClaudeAccountService Service(LoginRig rig, IAccountInfoSource? source, params object[] extras)
        {
            return new ClaudeAccountService(
                new FixedInstallation(Version),
                rig.Launcher,
                Options(),
                extras.OfType<IClaudeInstaller>().FirstOrDefault(),
                source,
                extras.OfType<IBrowserOpener>().FirstOrDefault(),
                extras.OfType<IAsyncClock>().FirstOrDefault());
        }

        private static LoginRig LoggedInRig() => new LoginRig(new FakeClock()) { LoggedIn = n => true };

        [Theory]
        [InlineData(AccountPlan.Pro, "gói Pro")]
        [InlineData(AccountPlan.Max, "gói Max")]
        [InlineData(AccountPlan.Ultra, "gói Ultra")]
        [InlineData(AccountPlan.Team, "gói Team")]
        public async Task LoggedIn_WithKnownPlan_ShowsPlan_AndIsUsable(AccountPlan plan, string expectedText)
        {
            AccountStatus status = await Service(LoggedInRig(), new FakeInfoSource { Info = Info(plan) }).GetStatusAsync(false, CancellationToken.None);

            Assert.Equal(AccountState.LoggedIn, status.State);
            Assert.Equal(plan, status.Plan);
            Assert.Contains(expectedText, status.Text);
            Assert.False(status.PlanNotUsable);
            Assert.True(status.CanLogout);
        }

        [Fact]
        public async Task FreePlan_IsFlaggedNotUsable_ButStillLoggedIn_AndCanLogout()
        {
            AccountStatus status = await Service(LoggedInRig(), new FakeInfoSource { Info = Info(AccountPlan.Free) }).GetStatusAsync(false, CancellationToken.None);

            Assert.Equal(AccountState.LoggedIn, status.State);
            Assert.True(status.PlanNotUsable);
            Assert.Contains("Free", status.Text);
            Assert.True(status.CanLogout);
        }

        [Fact]
        public async Task NoInfoSource_OrNoAnswer_MeansUnknownPlan_AndUsable()
        {
            AccountStatus without = await Service(LoggedInRig(), null).GetStatusAsync(false, CancellationToken.None);
            AccountStatus noAnswer = await Service(LoggedInRig(), new FakeInfoSource { Info = null }).GetStatusAsync(false, CancellationToken.None);

            Assert.Equal(AccountPlan.Unknown, without.Plan);
            Assert.Equal(AccountPlan.Unknown, noAnswer.Plan);
            Assert.False(without.PlanNotUsable);
            Assert.False(noAnswer.PlanNotUsable);
            Assert.Equal(AccountState.LoggedIn, noAnswer.State);
        }

        [Fact]
        public async Task ApiKey_IsConsolePlan_WithoutAskingClaudeCode()
        {
            var rig = LoggedInRig();
            rig.AuthMethod = "api_key";
            var source = new FakeInfoSource { Info = Info(AccountPlan.Free) };

            AccountStatus status = await Service(rig, source).GetStatusAsync(false, CancellationToken.None);

            Assert.Equal(AccountPlan.Console, status.Plan);
            Assert.False(status.PlanNotUsable);
            Assert.Equal(0, source.Calls);
        }

        [Fact]
        public async Task PlanIsAskedOnce_ThenRememberedUntilRecheckOrLoginOrLogout()
        {
            var source = new FakeInfoSource { Info = Info(AccountPlan.Pro) };
            ClaudeAccountService service = Service(LoggedInRig(), source);

            await service.GetStatusAsync(false, CancellationToken.None);
            await service.GetStatusAsync(false, CancellationToken.None);
            Assert.Equal(1, source.Calls);

            await service.GetStatusAsync(true, CancellationToken.None);
            Assert.Equal(2, source.Calls);

            await service.LogoutAsync(CancellationToken.None);
            await service.GetStatusAsync(false, CancellationToken.None);
            Assert.Equal(3, source.Calls);
        }

        [Fact]
        public async Task FailedAsk_IsNotRepeatedOnEveryStatusCheck()
        {
            var source = new FakeInfoSource { Info = null };
            ClaudeAccountService service = Service(LoggedInRig(), source);

            await service.GetStatusAsync(false, CancellationToken.None);
            await service.GetStatusAsync(false, CancellationToken.None);

            Assert.Equal(1, source.Calls);
        }

        [Fact]
        public async Task NotePlanNotUsable_FlipsTheStatusToFree()
        {
            ClaudeAccountService service = Service(LoggedInRig(), new FakeInfoSource { Info = null });
            Assert.False((await service.GetStatusAsync(false, CancellationToken.None)).PlanNotUsable);

            service.NotePlanNotUsable();

            AccountStatus status = await service.GetStatusAsync(false, CancellationToken.None);
            Assert.True(status.PlanNotUsable);
            Assert.Equal(AccountPlan.Free, status.Plan);
        }

        [Fact]
        public async Task StatusText_NeverContainsAccountDetails()
        {
            string email = "an" + "@" + "example.com";
            var launcher = new FakeLauncher(p => Task.Run(() =>
            {
                p.WriteLine("{\"loggedIn\":true,\"authMethod\":\"claude.ai\",\"email\":\"" + email + "\",\"organization\":\"Cong ty XYZ\"}");
                p.Exit(0);
            }));
            var service = new ClaudeAccountService(new FixedInstallation(Version), launcher, Options(), infoSource: new FakeInfoSource { Info = Info(AccountPlan.Max) });

            AccountStatus status = await service.GetStatusAsync(false, CancellationToken.None);

            string all = status.Text + status.Detail + status.AuthMethod + status.Plan;
            Assert.DoesNotContain(email, all);
            Assert.DoesNotContain("Cong ty", all);
        }

        [Fact]
        public async Task ModelChoices_ComeFromClaudeCode_OrFallBackToTheFixedList()
        {
            var info = new ClaudeAccountInfo(AccountPlan.Pro, new[] { new ModelChoice("sonnet", "Sonnet", "d") });
            IReadOnlyList<ModelChoice> fromClaude = await Service(LoggedInRig(), new FakeInfoSource { Info = info }).GetModelChoicesAsync(CancellationToken.None);
            Assert.Equal(new[] { "sonnet" }, fromClaude.Select(m => m.Id));

            IReadOnlyList<ModelChoice> noAnswer = await Service(LoggedInRig(), new FakeInfoSource { Info = null }).GetModelChoicesAsync(CancellationToken.None);
            Assert.Same(ClaudeModelCatalog.Fallback, noAnswer);

            IReadOnlyList<ModelChoice> noSource = await Service(LoggedInRig(), null).GetModelChoicesAsync(CancellationToken.None);
            Assert.Same(ClaudeModelCatalog.Fallback, noSource);

            IReadOnlyList<ModelChoice> empty = await Service(LoggedInRig(), new FakeInfoSource { Info = new ClaudeAccountInfo(AccountPlan.Pro, new ModelChoice[0]) }).GetModelChoicesAsync(CancellationToken.None);
            Assert.Same(ClaudeModelCatalog.Fallback, empty);
        }

        [Fact]
        public async Task ModelChoices_WhenClaudeCodeIsNotInstalled_UseTheFixedList()
        {
            var service = new ClaudeAccountService(new FixedInstallation(AgentTexts.NotInstalled), new FakeLauncher(p => { }), Options(), infoSource: new FakeInfoSource());
            Assert.Same(ClaudeModelCatalog.Fallback, await service.GetModelChoicesAsync(CancellationToken.None));
        }

        [Fact]
        public async Task NotInstalled_WithInstaller_OffersLogin_WithoutInstaller_DoesNot()
        {
            var launcher = new FakeLauncher(p => { });
            var withInstaller = new ClaudeAccountService(new FixedInstallation(AgentTexts.NotInstalled), launcher, Options(), new FakeInstaller(ClaudeInstallResult.Success()));
            AccountStatus offered = await withInstaller.GetStatusAsync(false, CancellationToken.None);
            Assert.Equal(AccountState.NotInstalled, offered.State);
            Assert.True(offered.CanLogin);
            Assert.Equal(AgentTexts.AccountNotInstalledWillInstall, offered.Text);

            var without = new ClaudeAccountService(new FixedInstallation(AgentTexts.NotInstalled), launcher, Options());
            Assert.False((await without.GetStatusAsync(false, CancellationToken.None)).CanLogin);
        }

        [Fact]
        public void TheService_ImplementsBothInterfaces_SoOldCallersKeepWorking()
        {
            var service = new ClaudeAccountService(new FixedInstallation(Version), new FakeLauncher(p => { }), Options());
            Assert.IsAssignableFrom<IAccountService>(service);
            Assert.IsAssignableFrom<IAccountSetupService>(service);
        }
    }

    public sealed class HiddenLoginTests
    {
        private static readonly ClaudeVersion Version = new ClaudeVersion(2, 1, 340);

        private static ClaudeCodeOptions Options() => new ClaudeCodeOptions { CommandTimeout = TimeSpan.FromSeconds(5) };

        private static ClaudeAccountService Service(LoginRig rig, FakeClock clock, IAccountInfoSource? source = null, IClaudeInstallationProvider? installation = null, IClaudeInstaller? installer = null) =>
            new ClaudeAccountService(installation ?? new FixedInstallation(Version), rig.Launcher, Options(), installer, source, null, clock);

        [Fact]
        public async Task BrowserLogin_FinishesAsSoonAsStatusShowsLoggedIn_AndReportsWaitingForBrowser()
        {
            var clock = new FakeClock();
            var rig = new LoginRig(clock) { LoggedIn = n => n >= 4 };
            var progress = new ListProgress<AccountPhase>();

            AccountActionResult result = await Service(rig, clock).LoginAsync(progress, CancellationToken.None);

            Assert.True(result.Succeeded);
            Assert.Equal(AgentTexts.LoginDone, result.Message);
            Assert.Equal(new[] { AccountPhase.WaitingForBrowser }, progress.Items);
            (bool Interactive, TimeSpan At) only = Assert.Single(rig.LoginStarts);
            Assert.False(only.Interactive);
            Assert.True(clock.Elapsed < ClaudeCodeLimits.LoginWindowRevealAfter);
            Assert.True(rig.Launcher.Started.First(p => p.Spec.Arguments.Contains("login")).KillCount >= 1);
        }

        [Fact]
        public async Task LoginCommand_IsTheClaudeCodeOne_WithTheUsualEnvironment_AndNoJobObject()
        {
            var clock = new FakeClock();
            var rig = new LoginRig(clock) { LoggedIn = n => n >= 2 };

            await Service(rig, clock).LoginAsync(CancellationToken.None);

            FakeChildProcess login = rig.Launcher.Started.First(p => p.Spec.Arguments.Contains("login"));
            Assert.Equal(new[] { "auth", "login" }, login.Spec.Arguments);
            Assert.False(login.Spec.KillTreeOnClose);
            Assert.True(login.Spec.Environment.ContainsKey("CLAUDE_CODE_SIMPLE"));
        }

        [Fact]
        public async Task PollsEveryThreeSeconds_UntilItIsDone()
        {
            var clock = new FakeClock();
            var rig = new LoginRig(clock) { LoggedIn = n => n >= 6 };

            await Service(rig, clock).LoginAsync(CancellationToken.None);

            // 5 lần hỏi chưa xong (mỗi 3 giây), lần thứ 6 thấy đã đăng nhập: 18 giây ảo.
            Assert.Equal(TimeSpan.FromSeconds(18), clock.Elapsed);
            Assert.Equal(ClaudeCodeLimits.LoginPollInterval, TimeSpan.FromSeconds(3));
        }

        [Fact]
        public async Task StillWaitingAfterSixtySeconds_ShowsTheCommandWindow_ForPastingTheCode()
        {
            var clock = new FakeClock();
            var rig = new LoginRig(clock);
            rig.LoggedIn = n => rig.LoginStarts.Any(s => s.Interactive);
            var progress = new ListProgress<AccountPhase>();

            AccountActionResult result = await Service(rig, clock).LoginAsync(progress, CancellationToken.None);

            Assert.True(result.Succeeded);
            Assert.Equal(new[] { AccountPhase.WaitingForBrowser, AccountPhase.NeedsCodePaste }, progress.Items);
            Assert.Equal(2, rig.LoginStarts.Count);
            Assert.False(rig.LoginStarts[0].Interactive);
            Assert.True(rig.LoginStarts[1].Interactive);
            Assert.True(rig.LoginStarts[1].At >= ClaudeCodeLimits.LoginWindowRevealAfter);
            Assert.True(rig.LoginStarts[1].At < ClaudeCodeLimits.LoginWindowRevealAfter + TimeSpan.FromSeconds(10));
            FakeChildProcess hidden = rig.Launcher.Started.First(p => p.Spec.Arguments.Contains("login"));
            Assert.True(hidden.KillCount >= 1);
        }

        [Fact]
        public async Task HiddenLoginThatExitsEarly_SwitchesToTheWindowImmediately()
        {
            var clock = new FakeClock();
            var rig = new LoginRig(clock) { OnLogin = p => Task.Run(() => p.Exit(1)) };
            rig.LoggedIn = n => rig.LoginStarts.Any(s => s.Interactive);

            AccountActionResult result = await Service(rig, clock).LoginAsync(CancellationToken.None);

            Assert.True(result.Succeeded);
            Assert.True(rig.LoginStarts[1].Interactive);
            Assert.True(rig.LoginStarts[1].At < ClaudeCodeLimits.LoginWindowRevealAfter);
        }

        [Fact]
        public async Task NeverLoggingIn_GivesUpAfterFiveMinutes_ThenCanBeTriedAgain()
        {
            var clock = new FakeClock();
            var rig = new LoginRig(clock);
            ClaudeAccountService service = Service(rig, clock);

            AccountActionResult result = await service.LoginAsync(CancellationToken.None);

            Assert.False(result.Succeeded);
            Assert.Equal(AgentTexts.LoginTimedOut(ClaudeCodeLimits.LoginTimeout), result.Message);
            Assert.Equal(AccountState.LoggedOut, result.Status.State);
            Assert.True(clock.Elapsed >= ClaudeCodeLimits.LoginTimeout);
            Assert.True(clock.Elapsed < ClaudeCodeLimits.LoginTimeout + TimeSpan.FromSeconds(5));
            Assert.InRange(rig.StatusCalls, 95, 110);
            // Cửa sổ lệnh của khách không bị tắt; bản ẩn thì tắt.
            FakeChildProcess hidden = rig.Launcher.Started.First(p => p.Spec.Arguments.Contains("login"));
            FakeChildProcess window = rig.Launcher.Started.Last(p => p.Spec.Arguments.Contains("login"));
            Assert.True(hidden.KillCount >= 1);
            Assert.True(window.Spec.Interactive);
            Assert.Equal(0, window.KillCount);

            // Bấm lại được: lượt mới chạy bình thường.
            rig.LoggedIn = n => true;
            AccountActionResult again = await service.LoginAsync(CancellationToken.None);
            Assert.True(again.Succeeded);
        }

        [Fact]
        public async Task Cancel_WhileWaitingInTheWindow_DoesNotKillTheCustomersWindow()
        {
            var clock = new FakeClock();
            var rig = new LoginRig(clock) { OnLogin = p => { if (!p.Spec.Interactive) { Task.Run(() => p.Exit(1)); } } };
            var cts = new CancellationTokenSource();
            var progress = new Progress<AccountPhase>();
            var seenWindow = new TaskCompletionSource<bool>();
            progress.ProgressChanged += (s, phase) =>
            {
                if (phase == AccountPhase.NeedsCodePaste)
                {
                    seenWindow.TrySetResult(true);
                }
            };

            Task<AccountActionResult> login = Service(rig, clock).LoginAsync(progress, cts.Token);
            Assert.Same(seenWindow.Task, await Task.WhenAny(seenWindow.Task, Task.Delay(TimeSpan.FromSeconds(20))));
            clock.Hold = true;
            await Task.Delay(100);
            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => login);
            FakeChildProcess window = rig.Launcher.Started.Last(p => p.Spec.Arguments.Contains("login"));
            Assert.True(window.Spec.Interactive);
            Assert.Equal(0, window.KillCount);
        }

        [Fact]
        public async Task LoginWithFreePlan_ReportsNotUsable_AndSuggestsLoggingOut()
        {
            var clock = new FakeClock();
            var rig = new LoginRig(clock) { LoggedIn = n => n >= 2 };
            var source = new FakeInfoSource { Info = new ClaudeAccountInfo(AccountPlan.Free, new ModelChoice[0]) };

            AccountActionResult result = await Service(rig, clock, source).LoginAsync(CancellationToken.None);

            Assert.False(result.Succeeded);
            Assert.Equal(AgentTexts.LoginPlanNotUsable, result.Message);
            Assert.True(result.Status.PlanNotUsable);
            Assert.Equal(AccountState.LoggedIn, result.Status.State);
            Assert.True(result.Status.CanLogout);
            Assert.Contains("Pro, Max hoặc Ultra", result.Message);
            Assert.Contains("Đăng xuất", result.Message);
        }

        [Fact]
        public async Task LoginWithProPlan_Succeeds_AndShowsThePlan()
        {
            var clock = new FakeClock();
            var rig = new LoginRig(clock) { LoggedIn = n => n >= 2 };
            var source = new FakeInfoSource { Info = new ClaudeAccountInfo(AccountPlan.Pro, new ModelChoice[0]) };

            AccountActionResult result = await Service(rig, clock, source).LoginAsync(CancellationToken.None);

            Assert.True(result.Succeeded);
            Assert.Equal(AccountPlan.Pro, result.Status.Plan);
        }

        [Fact]
        public async Task CannotStartAnyLoginProcess_ReportsIt()
        {
            var clock = new FakeClock();
            var rig = new LoginRig(clock);
            rig.Launcher.StartError = new System.ComponentModel.Win32Exception("khong chay duoc");

            AccountActionResult result = await Service(rig, clock).LoginAsync(CancellationToken.None);

            Assert.False(result.Succeeded);
            Assert.Contains(AgentTexts.LoginStartFailed, result.Message);
        }

        // ---- Máy chưa có Claude Code ----

        [Fact]
        public async Task NotInstalled_LoginInstallsFirst_ThenLogsIn()
        {
            var clock = new FakeClock();
            var rig = new LoginRig(clock) { LoggedIn = n => n >= 3 };
            var installation = new SwitchableInstallation();
            var installer = new FakeInstaller(ClaudeInstallResult.Success(), () => installation.Installed = true);
            var progress = new ListProgress<AccountPhase>();

            AccountActionResult result = await Service(rig, clock, null, installation, installer).LoginAsync(progress, CancellationToken.None);

            Assert.True(result.Succeeded);
            Assert.Equal(1, installer.Calls);
            Assert.True(installation.Refreshes >= 1);
            Assert.Equal(new[] { AccountPhase.Preparing, AccountPhase.WaitingForBrowser }, progress.Items);
        }

        [Fact]
        public async Task NotInstalled_InstallFails_GivesTheReasonAndTheCommandToCopy_AndDoesNotStartLogin()
        {
            var clock = new FakeClock();
            var rig = new LoginRig(clock);
            var installer = new FakeInstaller(ClaudeInstallResult.Failure(AgentTexts.InstallBlocked));

            AccountActionResult result = await Service(rig, clock, null, new SwitchableInstallation(), installer).LoginAsync(CancellationToken.None);

            Assert.False(result.Succeeded);
            Assert.Equal(AgentTexts.InstallBlocked, result.Message);
            Assert.Equal(AgentTexts.InstallCommand, result.CopyableCommand);
            Assert.DoesNotContain(rig.Launcher.Started, p => p.Spec.Arguments.Contains("login"));
        }

        [Fact]
        public async Task NotInstalled_WithoutInstaller_BehavesAsBefore_WithTheCommandToCopy()
        {
            var clock = new FakeClock();
            var rig = new LoginRig(clock);

            AccountActionResult result = await Service(rig, clock, null, new SwitchableInstallation()).LoginAsync(CancellationToken.None);

            Assert.False(result.Succeeded);
            Assert.Equal(AgentTexts.NotInstalled, result.Message);
            Assert.Equal(AccountState.NotInstalled, result.Status.State);
            Assert.Empty(rig.Launcher.Started.Where(p => p.Spec.Arguments.Contains("login")));
        }

        [Fact]
        public async Task InstalledButStillNotFound_IsReported()
        {
            var clock = new FakeClock();
            var rig = new LoginRig(clock);
            var installer = new FakeInstaller(ClaudeInstallResult.Success()); // Báo xong nhưng máy vẫn không thấy claude.

            AccountActionResult result = await Service(rig, clock, null, new SwitchableInstallation(), installer).LoginAsync(CancellationToken.None);

            Assert.False(result.Succeeded);
            Assert.Equal(AgentTexts.NotInstalled, result.Message);
            Assert.Equal(AgentTexts.InstallCommand, result.CopyableCommand);
        }

        // ---- Đăng xuất ----

        [Fact]
        public async Task Logout_ClearsTheLogin_ThenOpensTheClaudePage_WithAHint()
        {
            var clock = new FakeClock();
            var rig = new LoginRig(clock);
            var browser = new FakeBrowser();
            var service = new ClaudeAccountService(new FixedInstallation(Version), rig.Launcher, Options(), null, null, browser, clock);

            AccountActionResult result = await service.LogoutAsync(CancellationToken.None);

            Assert.True(result.Succeeded);
            Assert.Equal(new[] { "https://claude.ai" }, browser.Opened);
            Assert.Contains(AgentTexts.LogoutDone, result.Message);
            Assert.Contains(AgentTexts.LogoutBrowserHint, result.Message);
            Assert.Equal(new[] { "auth", "logout" }, rig.Launcher.Started[0].Spec.Arguments);
            Assert.Equal(AccountState.LoggedOut, result.Status.State);
        }

        [Fact]
        public async Task Logout_ThatFails_DoesNotOpenTheBrowser()
        {
            var clock = new FakeClock();
            var launcher = new FakeLauncher(p => Task.Run(() => p.Exit(p.Spec.Arguments.Contains("logout") ? 2 : 0)));
            var browser = new FakeBrowser();
            var service = new ClaudeAccountService(new FixedInstallation(Version), launcher, Options(), null, null, browser, clock);

            AccountActionResult result = await service.LogoutAsync(CancellationToken.None);

            Assert.False(result.Succeeded);
            Assert.Empty(browser.Opened);
        }

        [Fact]
        public async Task Logout_WhenTheBrowserCannotOpen_TellsTheCustomerWhereToGo()
        {
            var clock = new FakeClock();
            var rig = new LoginRig(clock);
            var browser = new FakeBrowser { Result = false };
            var service = new ClaudeAccountService(new FixedInstallation(Version), rig.Launcher, Options(), null, null, browser, clock);

            AccountActionResult result = await service.LogoutAsync(CancellationToken.None);

            Assert.True(result.Succeeded);
            Assert.Contains("https://claude.ai", result.Message);
            Assert.DoesNotContain(AgentTexts.LogoutBrowserHint, result.Message);
        }

        [Fact]
        public void LoginNumbers_AreTheOnesInTheApprovedPlan()
        {
            Assert.Equal(TimeSpan.FromMinutes(5), ClaudeCodeLimits.LoginTimeout);
            Assert.Equal(TimeSpan.FromSeconds(3), ClaudeCodeLimits.LoginPollInterval);
            Assert.Equal(TimeSpan.FromSeconds(60), ClaudeCodeLimits.LoginWindowRevealAfter);
            Assert.Equal(TimeSpan.FromMinutes(10), ClaudeCodeLimits.InstallTimeout);
            var options = new ClaudeCodeOptions();
            Assert.Equal(ClaudeCodeLimits.LoginTimeout, options.LoginTimeout);
            Assert.Equal(ClaudeCodeLimits.InstallTimeout, options.InstallTimeout);
        }
    }

    public sealed class ClaudeInstallerTests
    {
        private static FakeEnvironment Windows() => new FakeEnvironment().Var("SystemRoot", @"C:\Windows");

        private static PowerShellClaudeInstaller Installer(FakeLauncher launcher, Func<ClaudeLocation?> locate, IClaudeSignatureVerifier verifier, TimeSpan? timeout = null, FakeEnvironment? env = null) =>
            new PowerShellClaudeInstaller(launcher, locate, verifier, timeout ?? TimeSpan.FromSeconds(10), env ?? Windows());

        private static ClaudeLocation Found() => new ClaudeLocation(@"C:\Users\An\.local\bin\claude.exe", "native");

        [Fact]
        public async Task Success_RunsTheOfficialInstallerHidden_ThenChecksTheSignatureOfTheFoundFile()
        {
            var launcher = new FakeLauncher(p => Task.Run(() => p.Exit(0)));
            var verifier = new FakeVerifier();

            ClaudeInstallResult result = await Installer(launcher, Found, verifier).InstallAsync(CancellationToken.None);

            Assert.True(result.Succeeded);
            FakeChildProcess process = launcher.Last;
            Assert.Equal(@"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe", process.Spec.FileName);
            Assert.Equal(new[] { "-NoProfile", "-NonInteractive", "-Command", "irm https://claude.ai/install.ps1 | iex" }, process.Spec.Arguments);
            Assert.False(process.Spec.Interactive);
            Assert.False(process.Spec.KillTreeOnClose);
            Assert.Equal(new[] { @"C:\Users\An\.local\bin\claude.exe" }, verifier.Paths);
        }

        [Fact]
        public void TheInstallScript_TouchesOnlyClaudeAiOverHttps()
        {
            string script = PowerShellClaudeInstaller.Script;
            MatchCollection urls = Regex.Matches(script, @"[a-z]+://[^\s|]+");
            Assert.Single(urls);
            Assert.Equal("https://claude.ai/install.ps1", urls[0].Value);
            Assert.Equal(AgentTexts.InstallCommand, script);
            Assert.DoesNotContain("-ExecutionPolicy", string.Join(" ", PowerShellClaudeInstaller.Arguments));
            Assert.DoesNotContain("RunAs", script);
        }

        [Fact]
        public async Task NonZeroExit_IsAnError_WithTheCommandOffered()
        {
            var launcher = new FakeLauncher(p => Task.Run(() => p.Exit(1)));
            var verifier = new FakeVerifier();

            ClaudeInstallResult result = await Installer(launcher, Found, verifier).InstallAsync(CancellationToken.None);

            Assert.False(result.Succeeded);
            Assert.Equal(AgentTexts.InstallExited(1), result.Message);
            Assert.True(result.OfferManualCommand);
            Assert.Empty(verifier.Paths);
        }

        [Fact]
        public async Task PowerShellBlocked_IsAnError()
        {
            var launcher = new FakeLauncher(p => { }) { StartError = new System.ComponentModel.Win32Exception("bi chan") };

            ClaudeInstallResult result = await Installer(launcher, Found, new FakeVerifier()).InstallAsync(CancellationToken.None);

            Assert.False(result.Succeeded);
            Assert.Equal(AgentTexts.InstallBlocked, result.Message);
        }

        [Fact]
        public async Task TakingTooLong_IsAnError_AndStopsTheInstaller()
        {
            var launcher = new FakeLauncher(p => { });

            ClaudeInstallResult result = await Installer(launcher, Found, new FakeVerifier(), TimeSpan.FromMilliseconds(150)).InstallAsync(CancellationToken.None);

            Assert.False(result.Succeeded);
            Assert.Equal(AgentTexts.InstallTimedOut(TimeSpan.FromMilliseconds(150)), result.Message);
            Assert.True(launcher.Last.KillCount >= 1);
        }

        [Fact]
        public async Task FileNotFoundAfterwards_IsAnError()
        {
            var launcher = new FakeLauncher(p => Task.Run(() => p.Exit(0)));

            ClaudeInstallResult result = await Installer(launcher, () => null, new FakeVerifier()).InstallAsync(CancellationToken.None);

            Assert.False(result.Succeeded);
            Assert.Equal(AgentTexts.InstallNotFoundAfter, result.Message);
        }

        [Fact]
        public async Task WrongSignature_IsRejected_NeverUsed()
        {
            var launcher = new FakeLauncher(p => Task.Run(() => p.Exit(0)));

            ClaudeInstallResult result = await Installer(launcher, Found, new FakeVerifier { Trusted = false }).InstallAsync(CancellationToken.None);

            Assert.False(result.Succeeded);
            Assert.Equal(AgentTexts.InstallSignatureBad, result.Message);
        }

        [Fact]
        public async Task NotWindows_DoesNotRunAnything()
        {
            var launcher = new FakeLauncher(p => { });
            var env = new FakeEnvironment { IsWindows = false };

            ClaudeInstallResult result = await Installer(launcher, Found, new FakeVerifier(), null, env).InstallAsync(CancellationToken.None);

            Assert.False(result.Succeeded);
            Assert.Empty(launcher.Started);
            Assert.Equal(AgentTexts.InstallWindowsOnly, result.Message);
        }

        [Fact]
        public async Task Cancel_IsNotSwallowed()
        {
            var launcher = new FakeLauncher(p => { });
            var cts = new CancellationTokenSource();
            Task<ClaudeInstallResult> task = Installer(launcher, Found, new FakeVerifier(), TimeSpan.FromSeconds(30)).InstallAsync(cts.Token);
            await Task.Delay(50);
            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        }
    }

    public sealed class SignatureTests
    {
        [Theory]
        [InlineData("Valid", "CN=Anthropic, PBC, O=Anthropic, PBC, L=San Francisco, S=California, C=US", true)]
        [InlineData("Valid", "CN=\"Anthropic, PBC\", O=\"Anthropic, PBC\", L=San Francisco, S=California, C=US", true)]
        [InlineData("Valid", "O=Anthropic, PBC, C=US", true)]
        [InlineData("valid", "CN=Anthropic, PBC", true)]
        [InlineData("NotSigned", "", false)]
        [InlineData("NotSigned", "CN=Anthropic, PBC", false)]
        [InlineData("HashMismatch", "CN=Anthropic, PBC", false)]
        [InlineData("UnknownError", "CN=Anthropic, PBC", false)]
        [InlineData("Valid", "", false)]
        [InlineData("Valid", "CN=Evil Corp", false)]
        [InlineData("Valid", "CN=Fake Anthropic, PBC", false)]
        [InlineData("Valid", "CN=Anthropic, PBC Ltd", false)]
        [InlineData("Valid", "CN=Someone, OU=Anthropic, PBC", false)]
        [InlineData("Valid", "CN=Anthropic PBC", false)]
        [InlineData(null, "CN=Anthropic, PBC", false)]
        public void Policy_NeedsValidStatus_AndAnthropicPbcAsPublisher(string? status, string? subject, bool trusted)
        {
            Assert.Equal(trusted, ClaudeSignaturePolicy.IsTrusted(status, subject));
        }

        private static async Task<SignatureCheck> Verify(string output, int exitCode = 0, string path = @"C:\Users\O'Brien\.local\bin\claude.exe", FakeEnvironment? env = null)
        {
            var launcher = new FakeLauncher(p => Task.Run(() =>
            {
                p.WriteLine(output);
                p.Exit(exitCode);
            }));
            var verifier = new PowerShellSignatureVerifier(launcher, TimeSpan.FromSeconds(5), env ?? new FakeEnvironment().Var("SystemRoot", @"C:\Windows"));
            SignatureCheck result = await verifier.VerifyAsync(path, CancellationToken.None);
            LastLauncher = launcher;
            return result;
        }

        private static FakeLauncher? LastLauncher;

        [Fact]
        public async Task Verifier_PassesThePathThroughTheEnvironment_NotTheScript()
        {
            SignatureCheck result = await Verify("Valid|CN=Anthropic, PBC, O=Anthropic, PBC");

            Assert.True(result.Trusted);
            ProcessStartSpec spec = LastLauncher!.Last.Spec;
            Assert.Equal(@"C:\Users\O'Brien\.local\bin\claude.exe", spec.Environment[PowerShellSignatureVerifier.PathVariable]);
            Assert.DoesNotContain("Brien", string.Join(" ", spec.Arguments));
            Assert.Equal(PowerShellSignatureVerifier.Arguments, spec.Arguments);
            Assert.False(spec.Interactive);
        }

        [Theory]
        [InlineData("NotSigned|", 0)]
        [InlineData("Valid|CN=Evil", 0)]
        [InlineData("garbage", 0)]
        [InlineData("", 0)]
        [InlineData("Valid|CN=Anthropic, PBC", 1)]
        public async Task Verifier_RejectsEverythingElse(string output, int exitCode)
        {
            Assert.False((await Verify(output, exitCode)).Trusted);
        }

        [Fact]
        public async Task Verifier_RefusesPathsWithControlCharacters_WithoutRunningAnything()
        {
            var launcher = new FakeLauncher(p => { });
            var verifier = new PowerShellSignatureVerifier(launcher, TimeSpan.FromSeconds(5), new FakeEnvironment().Var("SystemRoot", @"C:\Windows"));

            Assert.False((await verifier.VerifyAsync("C:\\x\\a\nb.exe", CancellationToken.None)).Trusted);
            Assert.False((await verifier.VerifyAsync(string.Empty, CancellationToken.None)).Trusted);
            Assert.Empty(launcher.Started);
        }

        [Fact]
        public async Task Verifier_LaunchFailureOrTimeout_IsNotTrusted()
        {
            var env = new FakeEnvironment().Var("SystemRoot", @"C:\Windows");
            var broken = new FakeLauncher(p => { }) { StartError = new InvalidOperationException("x") };
            Assert.False((await new PowerShellSignatureVerifier(broken, TimeSpan.FromSeconds(5), env).VerifyAsync(@"C:\a.exe", CancellationToken.None)).Trusted);

            var silent = new FakeLauncher(p => { });
            Assert.False((await new PowerShellSignatureVerifier(silent, TimeSpan.FromMilliseconds(100), env).VerifyAsync(@"C:\a.exe", CancellationToken.None)).Trusted);
        }

        [Fact]
        public void Verifier_ScriptIsFixed_AndReadsThePathFromTheVariable()
        {
            Assert.Contains("Get-AuthenticodeSignature -LiteralPath $env:" + PowerShellSignatureVerifier.PathVariable, PowerShellSignatureVerifier.Script);
            Assert.Equal("Anthropic, PBC", ClaudeSignaturePolicy.RequiredPublisher);
        }
    }

    public sealed class BrowserOpenerTests
    {
        [Theory]
        [InlineData("https://claude.ai", true)]
        [InlineData("https://claude.ai/", true)]
        [InlineData("https://www.claude.ai/login", true)]
        [InlineData("http://claude.ai", false)]
        [InlineData("https://claude.ai.evil.example/", false)]
        [InlineData("https://evilclaude.ai", false)]
        [InlineData("file:///C:/Windows/System32/cmd.exe", false)]
        [InlineData("javascript:alert(1)", false)]
        [InlineData("claude.ai", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void OnlyHttpsClaudeAi_IsAllowed(string? url, bool allowed)
        {
            Assert.Equal(allowed, SystemBrowserOpener.IsAllowedUrl(url));
        }

        [Fact]
        public void AddressWithUserInfo_IsRefused()
        {
            Assert.False(SystemBrowserOpener.IsAllowedUrl("https://name" + "@" + "claude.ai"));
        }

        [Fact]
        public void Opens_ThroughRundll32_WithoutShell_AndWithoutWaiting()
        {
            var launcher = new FakeLauncher(p => { });
            var opener = new SystemBrowserOpener(launcher, new FakeEnvironment().Var("SystemRoot", @"C:\Windows"));

            Assert.True(opener.TryOpen(SystemBrowserOpener.ClaudeHomeUrl));

            ProcessStartSpec spec = launcher.Last.Spec;
            Assert.Equal(@"C:\Windows\System32\rundll32.exe", spec.FileName);
            Assert.Equal(new[] { "url.dll,FileProtocolHandler", "https://claude.ai" }, spec.Arguments);
            Assert.True(launcher.Last.Disposed);
        }

        [Fact]
        public void RefusesOtherAddresses_NonWindows_AndLaunchFailures()
        {
            var launcher = new FakeLauncher(p => { });
            var windows = new FakeEnvironment().Var("SystemRoot", @"C:\Windows");
            Assert.False(new SystemBrowserOpener(launcher, windows).TryOpen("https://example.com"));
            Assert.False(new SystemBrowserOpener(launcher, new FakeEnvironment { IsWindows = false }).TryOpen("https://claude.ai"));
            Assert.Empty(launcher.Started);

            launcher.StartError = new System.ComponentModel.Win32Exception("x");
            Assert.False(new SystemBrowserOpener(launcher, windows).TryOpen("https://claude.ai"));
        }

        [Fact]
        public void LogoutPage_IsTheClaudeHome_BecauseTheDocsHaveNoDirectLogoutLink()
        {
            Assert.Equal("https://claude.ai", SystemBrowserOpener.ClaudeHomeUrl);
        }
    }
}
