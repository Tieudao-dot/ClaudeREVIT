using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Agent
{
    public sealed class AuthStatusParserTests
    {
        private static readonly string FakeEmail = "an" + "@" + "example.com";

        [Fact]
        public void LoggedIn_WithSubscription_ShowsMethodAndVersion_NoAccountDetails()
        {
            string output = "{\"loggedIn\":true,\"authMethod\":\"claude.ai\",\"email\":\"" + FakeEmail + "\",\"orgName\":\"Công ty A\",\"subscriptionType\":\"max\"}";
            AccountStatus status = AuthStatusParser.Parse(0, output, new ClaudeVersion(2, 1, 340));

            Assert.Equal(AccountState.LoggedIn, status.State);
            Assert.Equal(AgentTexts.MethodClaudeAi + " · Claude Code 2.1.340", status.Text);
            Assert.True(status.CanLogout);
            Assert.True(status.CanLogin);
            Assert.DoesNotContain(FakeEmail, status.Text);
            Assert.DoesNotContain("Công ty A", status.Text);
            Assert.Null(status.Detail);
        }

        [Theory]
        [InlineData("api_key", AgentTexts.MethodApiKey)]
        [InlineData("api_key_helper", AgentTexts.MethodApiKeyHelper)]
        [InlineData("oauth_token", AgentTexts.MethodOAuthToken)]
        [InlineData("third_party", AgentTexts.MethodThirdParty)]
        public void OtherLoginMethods_AreNotBlocked_JustDescribed(string method, string expected)
        {
            AccountStatus status = AuthStatusParser.Parse(0, "{\"loggedIn\":true,\"authMethod\":\"" + method + "\"}", null);
            Assert.Equal(AccountState.LoggedIn, status.State);
            Assert.Equal(expected, status.Text);
        }

        [Fact]
        public void UnknownMethod_IsShownOnlyIfPlainWord()
        {
            Assert.Equal(AgentTexts.MethodOther("new_method"), AuthStatusParser.Parse(0, "{\"authMethod\":\"new_method\"}", null).Text);
            Assert.Equal(AgentTexts.MethodOther("khác"), AuthStatusParser.Parse(0, "{\"authMethod\":\"" + FakeEmail + "\"}", null).Text);
        }

        [Theory]
        [InlineData(1, "{\"loggedIn\":false,\"authMethod\":\"none\"}")]
        [InlineData(1, "Not logged in")]
        [InlineData(0, "{\"loggedIn\":false}")]
        [InlineData(0, "{\"authMethod\":\"none\"}")]
        [InlineData(1, "")]
        public void LoggedOut(int exitCode, string output)
        {
            AccountStatus status = AuthStatusParser.Parse(exitCode, output, null);
            Assert.Equal(AccountState.LoggedOut, status.State);
            Assert.Equal(AgentTexts.AccountLoggedOut, status.Text);
            Assert.True(status.CanLogin);
            Assert.False(status.CanLogout);
        }

        [Fact]
        public void ExitCodeOnly_WhenOutputIsText()
        {
            Assert.Equal(AccountState.LoggedIn, AuthStatusParser.Parse(0, "Logged in as somebody", null).State);
            Assert.Equal(AccountState.Unknown, AuthStatusParser.Parse(2, "weird", null).State);
        }
    }

    public sealed class ClaudeAccountServiceTests
    {
        private static ClaudeCodeOptions Options() => new ClaudeCodeOptions { CommandTimeout = TimeSpan.FromSeconds(5) };

        [Fact]
        public async Task Status_RunsAuthStatusHidden_AndNeverKeepsRawOutput()
        {
            string email = "an" + "@" + "example.com";
            var launcher = new FakeLauncher(p => Task.Run(() =>
            {
                p.WriteLine("{\"loggedIn\":true,\"authMethod\":\"claude.ai\",\"email\":\"" + email + "\"}");
                p.Exit(0);
            }));
            var service = new ClaudeAccountService(new FixedInstallation(new ClaudeVersion(2, 1, 340)), launcher, Options());

            AccountStatus status = await service.GetStatusAsync(false, CancellationToken.None);

            Assert.Equal(AccountState.LoggedIn, status.State);
            Assert.Equal(new[] { "auth", "status" }, launcher.Last.Spec.Arguments);
            Assert.False(launcher.Last.Spec.Interactive);
            Assert.DoesNotContain(email, status.Text + status.Detail);
            Assert.True(launcher.Last.StdinClosed.IsCompleted);
        }

        [Fact]
        public async Task Status_NotInstalled_GivesInstallHint()
        {
            var service = new ClaudeAccountService(new FixedInstallation(AgentTexts.NotInstalled), new FakeLauncher(p => { }), Options());
            AccountStatus status = await service.GetStatusAsync(true, CancellationToken.None);
            Assert.Equal(AccountState.NotInstalled, status.State);
            Assert.Equal(AgentTexts.InstallHint, status.Detail);
            Assert.False(status.CanLogin);
            Assert.False(status.CanLogout);
        }

        [Fact]
        public async Task Status_TooOld_IsClaudeCodeProblem()
        {
            string tooOld = AgentTexts.VersionTooOld(new ClaudeVersion(2, 0, 1), ClaudeCodeLimits.MinimumVersion);
            var service = new ClaudeAccountService(new FixedInstallation(tooOld), new FakeLauncher(p => { }), Options());
            AccountStatus status = await service.GetStatusAsync(false, CancellationToken.None);
            Assert.Equal(AccountState.ClaudeCodeProblem, status.State);
            Assert.Equal(tooOld, status.Detail);
        }

        [Fact]
        public async Task Status_Timeout_IsUnknown_AndKills()
        {
            var options = new ClaudeCodeOptions { CommandTimeout = TimeSpan.FromMilliseconds(200) };
            var launcher = new FakeLauncher(p => { });
            var service = new ClaudeAccountService(new FixedInstallation(new ClaudeVersion(2, 1, 340)), launcher, options);

            AccountStatus status = await service.GetStatusAsync(false, CancellationToken.None);

            Assert.Equal(AccountState.Unknown, status.State);
            Assert.True(launcher.Last.KillCount >= 1);
        }

        [Fact]
        public async Task Login_RunsHidden_OutsideJob_AndEndsOnceStatusShowsLoggedIn()
        {
            var launcher = new FakeLauncher(p =>
            {
                if (!p.Spec.Arguments.Contains("login"))
                {
                    Task.Run(() =>
                    {
                        p.WriteLine("{\"loggedIn\":true,\"authMethod\":\"claude.ai\"}");
                        p.Exit(0);
                    });
                }
            });
            var service = new ClaudeAccountService(new FixedInstallation(new ClaudeVersion(2, 1, 340)), launcher, Options(), clock: new FakeClock());

            AccountActionResult result = await service.LoginAsync(CancellationToken.None);

            Assert.True(result.Succeeded);
            Assert.Equal(AgentTexts.LoginDone, result.Message);
            FakeChildProcess login = launcher.Started[0];
            Assert.Equal(new[] { "auth", "login" }, login.Spec.Arguments);
            Assert.False(login.Spec.Interactive);
            Assert.False(login.Spec.KillTreeOnClose);
            Assert.True(login.KillCount >= 1);
            Assert.Equal(new[] { "auth", "status" }, launcher.Started[1].Spec.Arguments);
        }

        [Fact]
        public async Task Login_ClosedWithoutLoggingIn_SaysSo()
        {
            var launcher = new FakeLauncher(p => Task.Run(() =>
            {
                if (!p.Spec.Arguments.Contains("login"))
                {
                    p.WriteLine("{\"loggedIn\":false,\"authMethod\":\"none\"}");
                }

                p.Exit(1);
            }));
            var service = new ClaudeAccountService(new FixedInstallation(new ClaudeVersion(2, 1, 340)), launcher, Options(), clock: new FakeClock());

            AccountActionResult result = await service.LoginAsync(CancellationToken.None);

            Assert.False(result.Succeeded);
            Assert.Equal(AgentTexts.LoginNotDone, result.Message);
            Assert.Equal(AccountState.LoggedOut, result.Status.State);
            // Bản ẩn thoát mà chưa đăng nhập: chuyển sang cửa sổ lệnh (rồi cửa sổ đóng mà vẫn chưa đăng nhập).
            Assert.Contains(launcher.Started, p => p.Spec.Arguments.Contains("login") && p.Spec.Interactive);
        }

        [Fact]
        public async Task Login_Cancelled_StopsWaiting_AndKillsTheHiddenLogin()
        {
            var launcher = new FakeLauncher(p => { });
            var clock = new FakeClock { Hold = true };
            var service = new ClaudeAccountService(new FixedInstallation(new ClaudeVersion(2, 1, 340)), launcher, Options(), clock: clock);
            var cts = new CancellationTokenSource();

            Task<AccountActionResult> login = service.LoginAsync(cts.Token);
            await Task.Delay(100);
            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => login);
            Assert.True(launcher.Started[0].KillCount >= 1);
        }

        [Fact]
        public async Task Logout_RunsAuthLogout_ThenStatus()
        {
            var launcher = new FakeLauncher(p => Task.Run(() =>
            {
                if (p.Spec.Arguments.Contains("status"))
                {
                    p.WriteLine("{\"loggedIn\":false,\"authMethod\":\"none\"}");
                    p.Exit(1);
                }
                else
                {
                    p.Exit(0);
                }
            }));
            var service = new ClaudeAccountService(new FixedInstallation(new ClaudeVersion(2, 1, 340)), launcher, Options());

            AccountActionResult result = await service.LogoutAsync(CancellationToken.None);

            Assert.True(result.Succeeded);
            Assert.Equal(AgentTexts.LogoutDone, result.Message);
            Assert.Equal(AccountState.LoggedOut, result.Status.State);
            Assert.Equal(new[] { "auth", "logout" }, launcher.Started[0].Spec.Arguments);
            Assert.False(launcher.Started[0].Spec.Interactive);
        }

        [Fact]
        public async Task Logout_Failure_ReportsExitCode()
        {
            var launcher = new FakeLauncher(p => Task.Run(() => p.Exit(p.Spec.Arguments.Contains("logout") ? 2 : 0)));
            var service = new ClaudeAccountService(new FixedInstallation(new ClaudeVersion(2, 1, 340)), launcher, Options());

            AccountActionResult result = await service.LogoutAsync(CancellationToken.None);

            Assert.False(result.Succeeded);
            Assert.Equal(AgentTexts.LogoutFailed(2), result.Message);
        }
    }

    public sealed class ClaudeInstallationProviderTests
    {
        private static ClaudeCodeOptions Options() => new ClaudeCodeOptions { CommandTimeout = TimeSpan.FromSeconds(5) };

        // Tiến trình giả in phiên bản và thoát ngay trong Start (ống trong bộ nhớ, ghi không chờ). Không đẩy sang Task.Run: nhóm luồng
        // nghẽn quá CommandTimeout thì kịch bản chưa chạy và bộ dò báo "claude --version không trả lời" (CI 22/12/2026).
        private static FakeLauncher VersionLauncher(string output) => new FakeLauncher(p =>
        {
            p.WriteLine(output);
            p.Exit(0);
        });

        [Fact]
        public async Task Detects_AndCaches_UntilRefresh()
        {
            FakeLauncher launcher = VersionLauncher("2.1.340 (Claude Code)");
            var provider = new ClaudeInstallationProvider(() => new ClaudeProgram("claude.exe"), launcher, Options());

            ClaudeInstallation first = await provider.GetAsync(false, CancellationToken.None);
            ClaudeInstallation second = await provider.GetAsync(false, CancellationToken.None);
            await provider.GetAsync(true, CancellationToken.None);

            Assert.Same(first, second);
            Assert.Equal(new ClaudeVersion(2, 1, 340), first.Version);
            Assert.Equal(ClaudeVersionCheck.Verified, first.Check);
            Assert.Equal(2, launcher.Started.Count);
            Assert.Equal(new[] { "--version" }, launcher.Last.Spec.Arguments);
        }

        [Fact]
        public async Task NotFound_IsNotInstalled_AndNotCached()
        {
            ClaudeProgram? program = null;
            FakeLauncher launcher = VersionLauncher("2.1.340 (Claude Code)");
            var provider = new ClaudeInstallationProvider(() => program, launcher, Options());

            var error = await Assert.ThrowsAsync<ChatBackendException>(() => provider.GetAsync(false, CancellationToken.None));
            Assert.Equal(AgentTexts.NotInstalled, error.Message);

            program = new ClaudeProgram("claude.exe");
            Assert.Equal(new ClaudeVersion(2, 1, 340), (await provider.GetAsync(false, CancellationToken.None)).Version);
        }

        [Fact]
        public async Task TooOld_AndUnrecognized_AreReported()
        {
            var old = new ClaudeInstallationProvider(() => new ClaudeProgram("claude.exe"), VersionLauncher("2.0.9 (Claude Code)"), Options());
            var tooOld = await Assert.ThrowsAsync<ChatBackendException>(() => old.GetAsync(false, CancellationToken.None));
            Assert.Equal(AgentTexts.VersionTooOld(new ClaudeVersion(2, 0, 9), ClaudeCodeLimits.MinimumVersion), tooOld.Message);

            var other = new ClaudeInstallationProvider(() => new ClaudeProgram(@"C:\x\claude.exe"), VersionLauncher("Claude 0.10.1"), Options());
            var unrecognized = await Assert.ThrowsAsync<ChatBackendException>(() => other.GetAsync(false, CancellationToken.None));
            Assert.Equal(AgentTexts.VersionUnrecognized(@"C:\x\claude.exe"), unrecognized.Message);
        }

        [Fact]
        public async Task Hanging_VersionCommand_TimesOut()
        {
            var options = new ClaudeCodeOptions { CommandTimeout = TimeSpan.FromMilliseconds(200) };
            var launcher = new FakeLauncher(p => { });
            var provider = new ClaudeInstallationProvider(() => new ClaudeProgram("claude.exe"), launcher, options);

            var error = await Assert.ThrowsAsync<ChatBackendException>(() => provider.GetAsync(false, CancellationToken.None));
            Assert.StartsWith("Không chạy được Claude Code", error.Message);
            Assert.True(launcher.Last.KillCount >= 1);
        }

        [Fact]
        public async Task StartError_IsCannotRun()
        {
            var launcher = new FakeLauncher(p => { }) { StartError = new FileNotFoundException("file missing") };
            var provider = new ClaudeInstallationProvider(() => new ClaudeProgram("claude.exe"), launcher, Options());
            var error = await Assert.ThrowsAsync<ChatBackendException>(() => provider.GetAsync(false, CancellationToken.None));
            Assert.Equal(AgentTexts.CannotRun("file missing"), error.Message);
        }
    }

    public sealed class ClaudeWorkspaceTests
    {
        [Fact]
        public void Prepare_CreatesEmptyWorkDir_AndRulesFile_OnlyRewritingWhenChanged()
        {
            using (var temp = new TempDirectory())
            {
                var workspace = new ClaudeWorkspace(temp.Path);
                workspace.Prepare();

                Assert.True(Directory.Exists(workspace.WorkDirectory));
                Assert.Empty(Directory.GetFileSystemEntries(workspace.WorkDirectory));
                Assert.Equal(RevitRules.Text, File.ReadAllText(workspace.RulesFile));

                File.WriteAllText(workspace.RulesFile, "sửa tay");
                workspace.Prepare();
                Assert.Equal(RevitRules.Text, File.ReadAllText(workspace.RulesFile));
                Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(workspace.RulesFile)!, "*.tmp"));

                DateTime written = File.GetLastWriteTimeUtc(workspace.RulesFile);
                workspace.Prepare();
                Assert.Equal(written, File.GetLastWriteTimeUtc(workspace.RulesFile));
            }
        }

        [Fact]
        public async Task Prepare_TwoAddinVersions_NeverOverwriteEachOthersRules()
        {
            // Lỗi 7 của bước test giai đoạn 2: hai cửa sổ Revit chạy hai bản add-in có quy tắc khác nhau từng ghi đè lẫn nhau
            // cùng một file, nên claude.exe của cửa sổ kia khởi động đúng lúc đó có thể thấy file vắng mặt hoặc quy tắc của
            // bản kia. Trên Windows không có cách ghi đè một bước khi có người đang đọc (CI Windows bắt được cả File.Replace
            // lẫn MoveFileEx), nên tên file đi theo nội dung: mỗi bản một file, không ai ghi đè file của ai.
            using (var temp = new TempDirectory())
            {
                var first = new ClaudeWorkspace(temp.Path, "quy tắc bản 1");
                var second = new ClaudeWorkspace(temp.Path, "quy tắc bản 2");
                Assert.NotEqual(first.RulesFile, second.RulesFile);
                Assert.Equal(first.RulesFile, new ClaudeWorkspace(temp.Path, "quy tắc bản 1").RulesFile);
                first.Prepare();
                second.Prepare();

                int wrong = 0;
                using (var stop = new CancellationTokenSource())
                {
                    Task watcher = Task.Run(() =>
                    {
                        while (!stop.IsCancellationRequested)
                        {
                            if (!File.Exists(first.RulesFile) || File.ReadAllText(first.RulesFile) != "quy tắc bản 1")
                            {
                                Interlocked.Increment(ref wrong);
                            }
                        }
                    });

                    await Task.WhenAll(
                        Task.Run(() => { for (int i = 0; i < 300; i++) first.Prepare(); }),
                        Task.Run(() => { for (int i = 0; i < 300; i++) second.Prepare(); }));

                    stop.Cancel();
                    Assert.Same(watcher, await Task.WhenAny(watcher, Task.Delay(TimeSpan.FromSeconds(10))));
                }

                Assert.Equal(0, Volatile.Read(ref wrong));
                Assert.Equal("quy tắc bản 2", File.ReadAllText(second.RulesFile));
                Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(first.RulesFile)!, "*.tmp"));
            }
        }

        [Fact]
        public async Task Prepare_ManyWindowsStartingTogether_AllSucceed()
        {
            using (var temp = new TempDirectory())
            {
                using (var start = new ManualResetEventSlim(false))
                {
                    Task[] windows = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
                    {
                        start.Wait();
                        new ClaudeWorkspace(temp.Path).Prepare();
                    })).ToArray();
                    start.Set();
                    await Task.WhenAll(windows);
                }

                var workspace = new ClaudeWorkspace(temp.Path);
                Assert.Equal(RevitRules.Text, File.ReadAllText(workspace.RulesFile));
                Assert.Single(Directory.GetFiles(Path.GetDirectoryName(workspace.RulesFile)!));
            }
        }

        [Fact]
        public void Prepare_WhileAnotherWindowHoldsTheRulesFile_UsesItAndDoesNotOverwrite()
        {
            // Bước test tổng thể (Prepare_ManyWindowsStartingTogether_AllSucceed chập chờn trên CI Windows): file quy tắc đang bị
            // giữ (cửa sổ Revit khác, trình diệt virus) thì trước đây "không đọc được" bị coi như "nội dung khác", Prepare ghi đè
            // đúng file đang bị giữ và hỏng cả lượt. Nay dùng file đã có (tên file đi theo nội dung) và không ghi đè.
            using (var temp = new TempDirectory())
            {
                var first = new ClaudeWorkspace(temp.Path);
                first.Prepare();
                var old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                File.SetLastWriteTimeUtc(first.RulesFile, old);
                using (new FileStream(first.RulesFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    new ClaudeWorkspace(temp.Path).Prepare();
                }

                Assert.Equal(old, File.GetLastWriteTimeUtc(first.RulesFile));
                Assert.Equal(RevitRules.Text, File.ReadAllText(first.RulesFile));
                Assert.Single(Directory.GetFiles(Path.GetDirectoryName(first.RulesFile)!));
            }
        }

        [Fact]
        public void Prepare_RulesFileWithOtherContent_IsStillRewritten()
        {
            using (var temp = new TempDirectory())
            {
                var workspace = new ClaudeWorkspace(temp.Path);
                workspace.Prepare();
                File.WriteAllText(workspace.RulesFile, "sửa tay");
                new ClaudeWorkspace(temp.Path).Prepare();
                Assert.Equal(RevitRules.Text, File.ReadAllText(workspace.RulesFile));
            }
        }

        [Fact]
        public void Prepare_ReportsDiskProblem_InVietnamese()
        {
            using (var temp = new TempDirectory())
            {
                string blocker = Path.Combine(temp.Path, "file-not-dir");
                File.WriteAllText(blocker, "x");
                var workspace = new ClaudeWorkspace(blocker);

                var error = Assert.Throws<ChatBackendException>(() => workspace.Prepare());
                Assert.StartsWith("Không tạo được thư mục làm việc", error.Message);
            }
        }

        [Fact]
        public void Rules_CoverThePlannedPoints()
        {
            Assert.Contains("millimetres (mm)", RevitRules.Text);
            Assert.Contains("list the levels", RevitRules.Text);
            Assert.Contains("wall types", RevitRules.Text);
            Assert.Contains("summary", RevitRules.Text);
            Assert.Contains("same language the user writes in", RevitRules.Text);
            Assert.Contains("mcp__aichatrevit__", RevitRules.Text);
        }

        /// <summary>Tên trợ lý (15/12/2026): lời dặn gửi Claude có đúng câu tự xưng AIchatREVIT và không bảo chối hay nói sai.</summary>
        [Fact]
        public void Rules_StateTheAssistantName_AndNeverTellItToDenyAnything()
        {
            const string identity =
                "Identity: inside this add-in your name is AIchatREVIT. Refer to yourself as AIchatREVIT, the drawing assistant of this Revit add-in. "
                + "Do not volunteer the names Claude or Anthropic. If the user asks directly whether you are Claude, or which AI model or company is "
                + "behind you, do not deny anything and do not state anything false: simply say you are AIchatREVIT, the assistant of this add-in, "
                + "without naming the underlying model or company.";
            Assert.Contains(identity, RevitRules.Text);

            // Không có lời bảo chối: bỏ cụm "do not deny" thì không còn chữ nào kiểu chối.
            string withoutAllowedPhrase = RevitRules.Text.Replace("do not deny anything", string.Empty);
            foreach (string denial in new[] { "deny", "you are not Claude", "never admit", "never reveal", "pretend you are not", "say you are not" })
            {
                Assert.DoesNotContain(denial, withoutAllowedPhrase, StringComparison.OrdinalIgnoreCase);
            }
        }

        /// <summary>Cách xưng (15/12/2026): trả lời tiếng Việt thì xưng "mình", gọi khách là "bạn"; chỉ nêu tên AIchatREVIT khi tự giới thiệu.</summary>
        [Fact]
        public void Rules_AskForMinhAndBan_WhenReplyingInVietnamese_WithoutContradictingTheIdentityLine()
        {
            const string selfReference =
                "Vietnamese self-reference: when you reply in Vietnamese, call yourself \"mình\" and address the user as \"bạn\". Use the name AIchatREVIT "
                + "when you introduce yourself or when the user asks who you are, and say \"mình\" after that instead of repeating the name.";
            Assert.Contains(selfReference, RevitRules.Text);
            Assert.True(RevitRules.Text.IndexOf("Identity:", StringComparison.Ordinal) < RevitRules.Text.IndexOf("Vietnamese self-reference:", StringComparison.Ordinal));
            Assert.DoesNotContain("Refer to yourself as Claude", RevitRules.Text);
        }

        /// <summary>Lời dặn đi tới Claude Code bằng file <c>--append-system-prompt-file</c>, nên nội dung file là nội dung có câu tự xưng.</summary>
        [Fact]
        public void Rules_FileSentToClaudeCode_HasTheIdentityLine()
        {
            using (var temp = new TempDirectory())
            {
                var workspace = new ClaudeWorkspace(temp.Path);
                workspace.Prepare();
                string onDisk = File.ReadAllText(workspace.RulesFile);
                Assert.Contains("Identity: inside this add-in your name is AIchatREVIT.", onDisk);
            }
        }

        [Fact]
        public void ForCurrentUser_IsUnderLocalAppData()
        {
            var workspace = ClaudeWorkspace.ForCurrentUser();
            Assert.EndsWith(Path.Combine("AIchatREVIT", "claude-work"), workspace.WorkDirectory);
        }
    }

    public sealed class TextBatcherTests
    {
        [Fact]
        public void FirstPieceGoesImmediately_RestIsBatched_InOrder()
        {
            var flushed = new System.Collections.Generic.List<string>();
            using (var batcher = new TextBatcher(t => { lock (flushed) { flushed.Add(t); } }, TimeSpan.FromSeconds(10)))
            {
                batcher.Add("a");
                batcher.Add("b");
                batcher.Add("c");
                lock (flushed)
                {
                    Assert.Equal(new[] { "a" }, flushed);
                }
            }

            Assert.Equal(new[] { "a", "bc" }, flushed);
        }

        [Fact]
        public void TimerFlushes_WithoutMoreInput()
        {
            var done = new ManualResetEventSlim();
            var flushed = new System.Collections.Generic.List<string>();
            using (var batcher = new TextBatcher(
                t =>
                {
                    lock (flushed)
                    {
                        flushed.Add(t);
                        if (flushed.Count == 2)
                        {
                            done.Set();
                        }
                    }
                },
                TimeSpan.FromMilliseconds(50)))
            {
                batcher.Add("x");
                batcher.Add("y");
                Assert.True(done.Wait(TimeSpan.FromSeconds(30)));
            }

            Assert.Equal(new[] { "x", "y" }, flushed);
        }

        [Fact]
        public void Discard_DropsPending_AndIgnoresLaterText()
        {
            var flushed = new System.Collections.Generic.List<string>();
            var batcher = new TextBatcher(t => flushed.Add(t), TimeSpan.FromSeconds(10));
            batcher.Add("a");
            batcher.Add("b");
            batcher.Discard();
            batcher.Add("c");
            batcher.Flush();
            batcher.Dispose();
            Assert.Equal(new[] { "a" }, flushed);
        }
    }
}
