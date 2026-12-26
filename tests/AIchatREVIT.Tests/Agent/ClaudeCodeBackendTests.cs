using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Agent
{
    public sealed class ClaudeCodeBackendTests : IDisposable
    {
        private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(20);
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        private static ClaudeCodeOptions FastOptions() => new ClaudeCodeOptions
        {
            StartupTimeout = TimeSpan.FromSeconds(10),
            SilenceNotice = TimeSpan.FromSeconds(30),
            TextFlushInterval = TimeSpan.FromMilliseconds(40),
            ExitAfterResultGrace = TimeSpan.FromSeconds(3),
            WatchInterval = TimeSpan.FromMilliseconds(20),
        };

        private ClaudeCodeBackend Backend(FakeLauncher launcher, ClaudeCodeOptions? options = null, IClaudeInstallationProvider? installation = null) =>
            new ClaudeCodeBackend(
                installation ?? new FixedInstallation(new ClaudeVersion(2, 1, 340)),
                launcher,
                new ClaudeWorkspace(_temp.Path),
                options ?? FastOptions());

        private static void Normal(FakeChildProcess p, params string[] lines)
        {
            Task.Run(() =>
            {
                foreach (string line in lines)
                {
                    p.WriteLine(line);
                }

                p.Exit(0);
            });
        }

        private static async Task<T> WithTimeout<T>(Task<T> task)
        {
            Assert.Same(task, await Task.WhenAny(task, Task.Delay(TestTimeout)));
            return await task;
        }

        private static async Task WithTimeout(Task task)
        {
            Assert.Same(task, await Task.WhenAny(task, Task.Delay(TestTimeout)));
            await task;
        }

        [Fact]
        public async Task Turn_StreamsText_Once_StoresSession_AndReportsCompletion()
        {
            var launcher = new FakeLauncher(p => Normal(
                p,
                StreamSamples.Init,
                StreamSamples.MessageStart,
                StreamSamples.TextBlockStart,
                StreamSamples.TextDelta("Xin chào! "),
                StreamSamples.TextDelta("Tôi giúp gì được?"),
                StreamSamples.AssistantText,
                StreamSamples.ResultSuccess));
            ClaudeCodeBackend backend = Backend(launcher);
            var sink = new RecordingTurnSink();

            await WithTimeout(backend.RunTurnAsync(new ChatTurnRequest("Chào \"Claude\"\nvẽ tường 200 mm"), sink, CancellationToken.None));

            Assert.Equal("Xin chào! Tôi giúp gì được?", sink.Text);
            Assert.Equal(StreamSamples.SessionId, backend.CurrentSessionId);
            Assert.Equal(AgentTexts.Completed(TimeSpan.FromMilliseconds(4200), 0.0123), sink.Completed);
            Assert.Contains(AgentTexts.StatusAnswering, sink.Statuses);

            FakeChildProcess process = launcher.Last;
            Assert.Equal("Chào \"Claude\"\nvẽ tường 200 mm", process.ReadStdinText());
            Assert.DoesNotContain(process.Spec.Arguments, a => a.Contains("vẽ tường"));
            Assert.DoesNotContain("--resume", process.Spec.Arguments);
            Assert.DoesNotContain("--bare", process.Spec.Arguments);
            Assert.True(process.Spec.KillTreeOnClose);
            Assert.False(process.Spec.Interactive);
            Assert.Equal(Path.Combine(_temp.Path, "claude-work"), process.Spec.WorkingDirectory);
            Assert.True(Directory.Exists(process.Spec.WorkingDirectory));
            string rulesFile = process.Spec.Arguments[process.Spec.Arguments.ToList().IndexOf("--append-system-prompt-file") + 1];
            Assert.Equal(Path.Combine(_temp.Path, "claude"), Path.GetDirectoryName(rulesFile));
            Assert.StartsWith(ClaudeWorkspace.RulesFilePrefix, Path.GetFileName(rulesFile));
            Assert.Equal(RevitRules.Text, File.ReadAllText(rulesFile));
            Assert.Null(process.Spec.Environment["CLAUDE_CODE_SIMPLE"]);
            Assert.True(process.Disposed);
        }

        [Fact]
        public async Task SecondTurn_Resumes_AndNewConversationForgets()
        {
            var launcher = new FakeLauncher(p => Normal(p, StreamSamples.Init, StreamSamples.AssistantText, StreamSamples.ResultSuccess));
            ClaudeCodeBackend backend = Backend(launcher);

            await WithTimeout(backend.RunTurnAsync(new ChatTurnRequest("1"), new RecordingTurnSink(), CancellationToken.None));
            await WithTimeout(backend.RunTurnAsync(new ChatTurnRequest("2"), new RecordingTurnSink(), CancellationToken.None));
            List<string> second = launcher.Last.Spec.Arguments.ToList();
            Assert.Equal(StreamSamples.SessionId, second[second.IndexOf("--resume") + 1]);

            backend.ResetConversation();
            Assert.Null(backend.CurrentSessionId);
            await WithTimeout(backend.RunTurnAsync(new ChatTurnRequest("3"), new RecordingTurnSink(), CancellationToken.None));
            Assert.DoesNotContain("--resume", launcher.Last.Spec.Arguments);
        }

        [Fact]
        public async Task Stop_KillsTree_ReturnsQuickly_AndKeepsSession()
        {
            var started = new TaskCompletionSource<FakeChildProcess>(TaskCreationOptions.RunContinuationsAsynchronously);
            var launcher = new FakeLauncher(p =>
            {
                p.WriteLine(StreamSamples.Init);
                p.WriteLine(StreamSamples.TextDelta("Đang vẽ"));
                started.TrySetResult(p);
            });
            ClaudeCodeBackend backend = Backend(launcher);
            var sink = new RecordingTurnSink();
            var cts = new CancellationTokenSource();

            Task turn = backend.RunTurnAsync(new ChatTurnRequest("vẽ"), sink, cts.Token);
            FakeChildProcess process = await WithTimeout(started.Task);
            await WaitUntil(() => backend.CurrentSessionId != null);

            var watch = Stopwatch.StartNew();
            cts.Cancel();
            Assert.True(watch.ElapsedMilliseconds < 500, "Hàm huỷ chạy trên luồng giao diện phải trả về ngay");

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => WithTimeout(turn));
            Assert.True(process.KillCount >= 1);
            Assert.Equal(StreamSamples.SessionId, backend.CurrentSessionId);
        }

        [Fact]
        public async Task CancelCallback_DoesNotWaitForSlowKill()
        {
            var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var launcher = new FakeLauncher(p => started.TrySetResult(true));
            var slow = new SlowKillLauncher(launcher, TimeSpan.FromSeconds(2));
            var backend = new ClaudeCodeBackend(new FixedInstallation(new ClaudeVersion(2, 1, 340)), slow, new ClaudeWorkspace(_temp.Path), FastOptions());
            var cts = new CancellationTokenSource();

            Task turn = backend.RunTurnAsync(new ChatTurnRequest("x"), new RecordingTurnSink(), cts.Token);
            await WithTimeout(started.Task);
            var watch = Stopwatch.StartNew();
            cts.Cancel();
            Assert.True(watch.ElapsedMilliseconds < 500);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => WithTimeout(turn));
        }

        [Fact]
        public async Task StopThenNewConversation_LateSessionIdIsIgnored()
        {
            var started = new TaskCompletionSource<FakeChildProcess>(TaskCreationOptions.RunContinuationsAsynchronously);
            var launcher = new FakeLauncher(p =>
            {
                // Giả một tiến trình cháu còn giữ ống stdout sau khi bị tắt: dòng tới muộn vẫn được đọc.
                p.CloseOutputOnKill = false;
                started.TrySetResult(p);
            });
            ClaudeCodeBackend backend = Backend(launcher);
            var cts = new CancellationTokenSource();

            Task turn = backend.RunTurnAsync(new ChatTurnRequest("x"), new RecordingTurnSink(), cts.Token);
            FakeChildProcess process = await WithTimeout(started.Task);
            cts.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => WithTimeout(turn));

            backend.ResetConversation();
            process.WriteLine(StreamSamples.Init);
            await Task.Delay(200);
            process.Exit(0);
            await Task.Delay(100);

            Assert.Null(backend.CurrentSessionId);
        }

        [Fact]
        public async Task NotLoggedIn_ShowsVietnamese_NotEnglishText()
        {
            var launcher = new FakeLauncher(p => Normal(p, StreamSamples.Init, StreamSamples.AssistantNotLoggedIn, StreamSamples.ResultNotLoggedIn));
            var sink = new RecordingTurnSink();

            var error = await Assert.ThrowsAsync<ChatBackendException>(() => WithTimeout(Backend(launcher).RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None)));

            Assert.Equal(AgentTexts.NotLoggedIn, error.Message);
            Assert.Equal(string.Empty, sink.Text);
            Assert.Null(sink.Completed);
        }

        [Fact]
        public async Task NoOutput_TimesOutAtStartup_AndKills()
        {
            ClaudeCodeOptions options = FastOptions();
            options.StartupTimeout = TimeSpan.FromMilliseconds(300);
            var launcher = new FakeLauncher(p => { });

            var error = await Assert.ThrowsAsync<ChatBackendException>(() => WithTimeout(Backend(launcher, options).RunTurnAsync(new ChatTurnRequest("x"), new RecordingTurnSink(), CancellationToken.None)));

            Assert.Equal(AgentTexts.StartupTimeout(options.StartupTimeout), error.Message);
            Assert.True(launcher.Last.KillCount >= 1);
        }

        [Fact]
        public async Task StartupTimeout_DoesNotHang_WhenPipeStaysOpen()
        {
            ClaudeCodeOptions options = FastOptions();
            options.StartupTimeout = TimeSpan.FromMilliseconds(300);
            var launcher = new FakeLauncher(p =>
            {
                p.CloseOutputOnKill = false;
                p.ExitOnKill = false;
            });

            await Assert.ThrowsAsync<ChatBackendException>(() => WithTimeout(Backend(launcher, options).RunTurnAsync(new ChatTurnRequest("x"), new RecordingTurnSink(), CancellationToken.None)));

            // Bước test tổng thể (test này chập chờn trên CI Windows, quá 20 giây): sau khi tắt vì khởi động quá lâu, lượt trước
            // đây còn chờ thêm ExitAfterResultGrace rồi tắt lần hai và chờ thêm 5 giây (tổng khoảng 15 giây với số của test,
            // khoảng 80 giây với số thật). Nay chỉ tắt một lần và chờ chung một hạn AfterKillWait.
            Assert.Equal(1, launcher.Last.KillCount);
            launcher.Last.Exit(0);
        }

        [Fact]
        public async Task ExitWithoutResult_WhilePipeHeldOpen_DoesNotHang()
        {
            // Lỗi 6 của bước test giai đoạn 2: claude.exe thoát (không có kết quả) mà một tiến trình cháu còn giữ stdout, trước
            // đây lượt chờ mãi. Nay sau khoảng chờ thì tắt cả cây (ống đóng theo) và báo lỗi.
            ClaudeCodeOptions options = FastOptions();
            options.ExitAfterResultGrace = TimeSpan.FromMilliseconds(200);
            var launcher = new FakeLauncher(p => Task.Run(() =>
            {
                p.WriteLine(StreamSamples.Init);
                p.WriteLine(StreamSamples.TextDelta("Đang"));
                p.ExitKeepingOutputOpen(1);
            }));
            var sink = new RecordingTurnSink();

            var error = await Assert.ThrowsAsync<ChatBackendException>(() => WithTimeout(Backend(launcher, options).RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None)));

            Assert.True(launcher.Last.KillCount >= 1);
            Assert.Contains("mã thoát 1", error.Message);
        }

        [Fact]
        public async Task ResultWithoutExit_IsKilledAfterGrace_AndStillSucceeds()
        {
            ClaudeCodeOptions options = FastOptions();
            options.ExitAfterResultGrace = TimeSpan.FromMilliseconds(200);
            var launcher = new FakeLauncher(p => Task.Run(() =>
            {
                p.WriteLine(StreamSamples.Init);
                p.WriteLine(StreamSamples.AssistantText);
                p.WriteLine(StreamSamples.ResultSuccess);
            }));
            var sink = new RecordingTurnSink();

            await WithTimeout(Backend(launcher, options).RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None));

            Assert.True(launcher.Last.KillCount >= 1);
            Assert.Equal("Xin chào! Tôi giúp gì được?", sink.Text);
            Assert.NotNull(sink.Completed);
        }

        [Fact]
        public async Task Retries_ShowNoticeOnce_AndStatus()
        {
            var launcher = new FakeLauncher(p => Normal(p, StreamSamples.Init, StreamSamples.ApiRetryNetwork, StreamSamples.ApiRetryOverloaded, StreamSamples.AssistantText, StreamSamples.ResultSuccess));
            var sink = new RecordingTurnSink();

            await WithTimeout(Backend(launcher).RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None));

            Assert.Equal(new[] { AgentTexts.NoticeRetrying }, sink.Notices);
            Assert.Contains(AgentTexts.StatusRetrying(2, 10), sink.Statuses);
        }

        [Fact]
        public async Task NetworkLost_AfterRetries_IsNetworkError()
        {
            var launcher = new FakeLauncher(p => Normal(p, StreamSamples.Init, StreamSamples.ApiRetryNetwork, StreamSamples.ResultErrorDuringExecution));

            var error = await Assert.ThrowsAsync<ChatBackendException>(() => WithTimeout(Backend(launcher).RunTurnAsync(new ChatTurnRequest("x"), new RecordingTurnSink(), CancellationToken.None)));
            Assert.Equal(AgentTexts.Network, error.Message);
        }

        [Fact]
        public async Task PlanLimit_IsReported()
        {
            var launcher = new FakeLauncher(p => Normal(p, StreamSamples.Init, StreamSamples.RateLimitRejected,
                "{\"type\":\"assistant\",\"error\":\"rate_limit\",\"message\":{\"id\":\"m\",\"content\":[{\"type\":\"text\",\"text\":\"Claude usage limit reached\"}]}}",
                StreamSamples.ResultNotLoggedIn.Replace("Not logged in · Please run /login", "Claude usage limit reached")));

            var error = await Assert.ThrowsAsync<ChatBackendException>(() => WithTimeout(Backend(launcher).RunTurnAsync(new ChatTurnRequest("x"), new RecordingTurnSink(), CancellationToken.None)));
            Assert.Equal(AgentTexts.UsageLimit(DateTimeOffset.FromUnixTimeSeconds(1765296000)), error.Message);
        }

        [Fact]
        public async Task ToolUse_ShowsShortToolName_InStatus()
        {
            var launcher = new FakeLauncher(p => Normal(p, StreamSamples.Init, StreamSamples.MessageStart, StreamSamples.ToolBlockStart, StreamSamples.AssistantToolUse, StreamSamples.UserToolResult, StreamSamples.ResultSuccess));
            var sink = new RecordingTurnSink();

            await WithTimeout(Backend(launcher).RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None));

            Assert.Contains(AgentTexts.StatusUsingTool("list_levels"), sink.Statuses);
        }

        [Fact]
        public async Task ToolUse_ShowsVietnameseToolName_WhenGiven()
        {
            // Giai đoạn 3: add-in truyền tên tiếng Việt của 13 lệnh; dòng trạng thái hiện "Claude đang dùng lệnh Xem danh sách tầng…".
            ClaudeCodeOptions options = FastOptions();
            options.ToolDisplayNames = AIchatREVIT.Tools.Core.ToolNames.DisplayNames;
            var launcher = new FakeLauncher(p => Normal(p, StreamSamples.Init, StreamSamples.MessageStart, StreamSamples.ToolBlockStart, StreamSamples.AssistantToolUse, StreamSamples.UserToolResult, StreamSamples.ResultSuccess));
            var sink = new RecordingTurnSink();

            await WithTimeout(Backend(launcher, options).RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None));

            Assert.Contains(AgentTexts.StatusUsingTool("Xem danh sách tầng"), sink.Statuses);
            Assert.DoesNotContain(AgentTexts.StatusUsingTool("list_levels"), sink.Statuses);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)] // hỏi lỗi cũng coi như ẩn
        public async Task HiddenTool_IsNotNamedInTheStatusOrTheStepList(bool answers)
        {
            // Quyền theo máy: trợ lý vẫn gọi lệnh đã ẩn (vd nhớ từ lượt trước) thì khung chat không được nêu tên tính năng.
            ClaudeCodeOptions options = FastOptions();
            options.ToolDisplayNames = AIchatREVIT.Tools.Core.ToolNames.DisplayNames;
            options.ToolHidden = name => answers ? name == "list_levels" : throw new InvalidOperationException();
            var launcher = new FakeLauncher(p => Normal(p, StreamSamples.Init, StreamSamples.MessageStart, StreamSamples.ToolBlockStart, StreamSamples.AssistantToolUse, StreamSamples.UserToolResult, StreamSamples.ResultSuccess));
            var sink = new StepSink();
            var statuses = new RecordingTurnSink();

            await WithTimeout(Backend(launcher, options).RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None));
            await WithTimeout(Backend(launcher, options).RunTurnAsync(new ChatTurnRequest("x"), statuses, CancellationToken.None));

            Assert.Empty(sink.Steps);
            Assert.DoesNotContain(statuses.Statuses, s => s.Contains("list_levels") || s.Contains("Xem danh sách tầng"));
        }

        /// <summary>Đợt UX 2, đợt B (U11): bên nhận nhận cả danh sách bước.</summary>
        private sealed class StepSink : IChatTurnSink, IToolStepSink
        {
            public List<string> Steps { get; } = new List<string>();

            public void AppendText(string delta)
            {
            }

            public void ReportStatus(string status)
            {
            }

            public void ReportNotice(string text)
            {
            }

            public void ReportCompleted(string summary)
            {
            }

            public void ReportToolStarted(string id, string displayName) => Steps.Add("start:" + id + ":" + displayName);

            public void ReportToolFinished(string id, bool failed) => Steps.Add("finish:" + id + ":" + failed);
        }

        [Fact]
        public async Task ToolSteps_ReportedOnce_EvenWhenTheStreamAndTheFullMessageBothMentionTheTool()
        {
            ClaudeCodeOptions options = FastOptions();
            options.ToolDisplayNames = AIchatREVIT.Tools.Core.ToolNames.DisplayNames;
            var launcher = new FakeLauncher(p => Normal(p, StreamSamples.Init, StreamSamples.MessageStart, StreamSamples.ToolBlockStart, StreamSamples.AssistantToolUse, StreamSamples.UserToolResult, StreamSamples.ResultSuccess));
            var sink = new StepSink();

            await WithTimeout(Backend(launcher, options).RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None));

            Assert.Equal(new[] { "start:toolu_1:Xem danh sách tầng", "finish:toolu_1:False" }, sink.Steps.ToArray());
        }

        [Fact]
        [Trait("Category", "Flaky")]
        public async Task ToolSteps_AFailedResultIsMarkedFailed_AndNonAddinToolsAreNotSteps()
        {
            string failed = StreamSamples.UserToolResult.Replace("\"content\":\"Level 1, Level 2\"", "\"is_error\":true,\"content\":\"lỗi\"");
            string internalTool = StreamSamples.ToolBlockStart.Replace("mcp__aichatrevit__list_levels", "ToolSearch").Replace("toolu_1", "toolu_2");
            var launcher = new FakeLauncher(p => Normal(p, StreamSamples.Init, StreamSamples.MessageStart, internalTool, StreamSamples.ToolBlockStart, failed, StreamSamples.ResultSuccess));
            var sink = new StepSink();

            await WithTimeout(Backend(launcher).RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None));

            Assert.Equal(new[] { "start:toolu_1:list_levels", "finish:toolu_1:True" }, sink.Steps.ToArray());
        }

        [Fact]
        public async Task McpServerFailedToStart_IsNoticedEveryTurn()
        {
            ClaudeCodeOptions options = FastOptions();
            options.McpUnavailableReason = "SocketException: cổng bị chặn";
            var launcher = new FakeLauncher(p => Normal(p, StreamSamples.Init, StreamSamples.ResultSuccess));
            ClaudeCodeBackend backend = Backend(launcher, options);
            var first = new RecordingTurnSink();
            var second = new RecordingTurnSink();

            await WithTimeout(backend.RunTurnAsync(new ChatTurnRequest("1"), first, CancellationToken.None));
            await WithTimeout(backend.RunTurnAsync(new ChatTurnRequest("2"), second, CancellationToken.None));

            string notice = AgentTexts.NoticeMcpStartFailed("SocketException: cổng bị chặn");
            Assert.Equal(new[] { notice }, first.Notices);
            Assert.Equal(new[] { notice }, second.Notices);
            Assert.Contains("chưa thao tác được mô hình", notice);
            Assert.DoesNotContain("--mcp-config", launcher.Last.Spec.Arguments);
        }

        [Fact]
        public async Task TwoMessages_AreSeparatedByBlankLine()
        {
            var launcher = new FakeLauncher(p => Normal(
                p,
                StreamSamples.Init,
                StreamSamples.MessageStart,
                StreamSamples.TextDelta("Đọc tầng."),
                StreamSamples.ToolBlockStart,
                StreamSamples.MessageStart2,
                StreamSamples.TextDelta("Có 2 tầng."),
                StreamSamples.ResultSuccess));
            var sink = new RecordingTurnSink();

            await WithTimeout(Backend(launcher).RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None));

            Assert.Equal("Đọc tầng.\n\nCó 2 tầng.", sink.Text);
        }

        [Fact]
        public async Task ResultText_IsShown_WhenNoStreamedText()
        {
            var launcher = new FakeLauncher(p => Normal(p, StreamSamples.Init, StreamSamples.ResultSuccess));
            var sink = new RecordingTurnSink();

            await WithTimeout(Backend(launcher).RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None));

            Assert.Equal("Xin chào! Tôi giúp gì được?", sink.Text);
        }

        [Fact]
        public async Task ManyTinyDeltas_AreBatched_AndKeptInOrder()
        {
            const int count = 2000;
            var launcher = new FakeLauncher(p => Task.Run(() =>
            {
                p.WriteLine(StreamSamples.Init);
                p.WriteLine(StreamSamples.MessageStart);
                for (int i = 0; i < count; i++)
                {
                    p.WriteLine(StreamSamples.TextDelta((i % 10).ToString(System.Globalization.CultureInfo.InvariantCulture)));
                }

                p.WriteLine(StreamSamples.ResultSuccess);
                p.Exit(0);
            }));
            var sink = new RecordingTurnSink();

            await WithTimeout(Backend(launcher).RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None));

            string expected = string.Concat(Enumerable.Range(0, count).Select(i => (i % 10).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            Assert.Equal(expected, sink.Text);
            Assert.True(sink.AppendCount < count / 4, "Chữ phải được gom, số lần đẩy: " + sink.AppendCount);
        }

        [Fact]
        public async Task BrokenAndUnknownLines_DoNotBreakTheTurn()
        {
            var launcher = new FakeLauncher(p => Task.Run(() =>
            {
                p.WriteRaw(new byte[] { 0xEF, 0xBB, 0xBF });
                p.WriteLine(StreamSamples.Init);
                p.WriteLine(string.Empty);
                p.WriteLine("{\"type\":\"brand_new\"}");
                p.WriteLine("garbage {{{");
                p.WriteLine("{\"type\":\"assistant\",\"message\":{\"content\":[{\"type\":\"text\",\"text\":\"cắt");
                p.WriteRaw(System.Text.Encoding.UTF8.GetBytes(StreamSamples.AssistantText.Replace("\n", string.Empty) + "\r\n"));
                p.WriteLine(StreamSamples.ResultSuccess);
                p.Exit(0);
            }));
            var sink = new RecordingTurnSink();

            await WithTimeout(Backend(launcher).RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None));

            Assert.Equal("Xin chào! Tôi giúp gì được?", sink.Text);
        }

        [Fact]
        public async Task ResumeFailure_ForgetsSession()
        {
            int run = 0;
            var launcher = new FakeLauncher(p =>
            {
                if (Interlocked.Increment(ref run) == 1)
                {
                    Normal(p, StreamSamples.Init, StreamSamples.ResultSuccess);
                }
                else
                {
                    Task.Run(() =>
                    {
                        p.WriteError("No conversation found with session ID: " + StreamSamples.SessionId + "\n");
                        p.Exit(1);
                    });
                }
            });
            ClaudeCodeBackend backend = Backend(launcher);
            await WithTimeout(backend.RunTurnAsync(new ChatTurnRequest("1"), new RecordingTurnSink(), CancellationToken.None));

            var error = await Assert.ThrowsAsync<ChatBackendException>(() => WithTimeout(backend.RunTurnAsync(new ChatTurnRequest("2"), new RecordingTurnSink(), CancellationToken.None)));

            Assert.EndsWith(AgentTexts.ResumeFailed, error.Message);
            Assert.Null(backend.CurrentSessionId);
        }

        [Fact]
        public async Task AbnormalExit_ReportsCode_WithoutSecrets()
        {
            var launcher = new FakeLauncher(p => Task.Run(() =>
            {
                p.WriteError("fatal: token=abcdef for " + "an" + "@" + "example.com\n");
                p.Exit(9);
            }));

            var error = await Assert.ThrowsAsync<ChatBackendException>(() => WithTimeout(Backend(launcher).RunTurnAsync(new ChatTurnRequest("x"), new RecordingTurnSink(), CancellationToken.None)));

            Assert.Contains("mã thoát 9", error.Message);
            Assert.DoesNotContain("abcdef", error.Message);
            Assert.DoesNotContain("@", error.Message);
        }

        [Fact]
        public async Task PromptTooLong_IsRejected_BeforeStarting()
        {
            var launcher = new FakeLauncher(p => Normal(p));
            ClaudeCodeOptions options = FastOptions();
            options.MaxPromptLength = 10;

            var error = await Assert.ThrowsAsync<ChatBackendException>(() => Backend(launcher, options).RunTurnAsync(new ChatTurnRequest(new string('a', 11)), new RecordingTurnSink(), CancellationToken.None));

            Assert.Equal(AgentTexts.PromptTooLong(11, 10), error.Message);
            Assert.Empty(launcher.Started);
        }

        [Fact]
        public async Task NotInstalled_IsReported_WithoutStarting()
        {
            var launcher = new FakeLauncher(p => Normal(p));
            var error = await Assert.ThrowsAsync<ChatBackendException>(() => Backend(launcher, installation: new FixedInstallation(AgentTexts.NotInstalled))
                .RunTurnAsync(new ChatTurnRequest("x"), new RecordingTurnSink(), CancellationToken.None));

            Assert.Equal(AgentTexts.NotInstalled, error.Message);
            Assert.Contains("install.ps1", error.Message);
            Assert.Empty(launcher.Started);
        }

        [Fact]
        public async Task StartFailure_IsCannotRun()
        {
            var launcher = new FakeLauncher(p => { }) { StartError = new System.ComponentModel.Win32Exception("Access is denied") };
            var error = await Assert.ThrowsAsync<ChatBackendException>(() => Backend(launcher).RunTurnAsync(new ChatTurnRequest("x"), new RecordingTurnSink(), CancellationToken.None));
            Assert.Equal(AgentTexts.CannotRun("Access is denied"), error.Message);
        }

        [Fact]
        public async Task NewerVersion_AddsNoNoticeInTheChat()
        {
            var launcher = new FakeLauncher(p => Normal(p, StreamSamples.Init, StreamSamples.ResultSuccess));
            ClaudeCodeBackend backend = Backend(launcher, installation: new FixedInstallation(new ClaudeVersion(2, 2, 0)));
            var first = new RecordingTurnSink();
            var second = new RecordingTurnSink();

            await WithTimeout(backend.RunTurnAsync(new ChatTurnRequest("1"), first, CancellationToken.None));
            await WithTimeout(backend.RunTurnAsync(new ChatTurnRequest("2"), second, CancellationToken.None));

            // Feedback F4: tin "bản mới hơn" đã bỏ khỏi khung chat (vẫn xem được ở Cài đặt > Kiểm tra hệ thống).
            Assert.Empty(first.Notices);
            Assert.Empty(second.Notices);
        }

        [Fact]
        public async Task McpServerNotConnected_IsNoticed_WhenConfigured()
        {
            ClaudeCodeOptions options = FastOptions();
            options.McpConfigPath = Path.Combine(_temp.Path, "mcp.json");
            var launcher = new FakeLauncher(p => Normal(p, StreamSamples.Init.Replace("\"status\":\"connected\"", "\"status\":\"failed\""), StreamSamples.ResultSuccess));
            var sink = new RecordingTurnSink();

            await WithTimeout(Backend(launcher, options).RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None));

            Assert.Equal(new[] { AgentTexts.NoticeMcpNotConnected("failed") }, sink.Notices);
            List<string> args = launcher.Last.Spec.Arguments.ToList();
            Assert.Equal(options.McpConfigPath, args[args.IndexOf("--mcp-config") + 1]);
        }

        [Fact]
        public async Task LongSilence_ShowsStillWaitingNotice()
        {
            ClaudeCodeOptions options = FastOptions();
            options.SilenceNotice = TimeSpan.FromMilliseconds(200);
            var sink = new RecordingTurnSink();
            var launcher = new FakeLauncher(p => Task.Run(async () =>
            {
                p.WriteLine(StreamSamples.Init);
                // Im lặng cho tới khi thông báo hiện (tối đa 10 giây), không chờ một khoảng cố định: máy CI bận có lúc chạy
                // vòng theo dõi chậm hơn 600 ms và test đỏ oan (CI 09/12/2026, net8.0). Không hiện thì test vẫn đỏ.
                var waited = System.Diagnostics.Stopwatch.StartNew();
                while (sink.Notices.Count == 0 && waited.Elapsed < TimeSpan.FromSeconds(10))
                {
                    await Task.Delay(50);
                }

                p.WriteLine(StreamSamples.ResultSuccess);
                p.Exit(0);
            }));

            await WithTimeout(Backend(launcher, options).RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None));

            Assert.Single(sink.Notices);
            Assert.StartsWith("AIchatREVIT đã", sink.Notices[0]);
        }

        [Fact]
        public void ModeDescription_DoesNotPresentClaudeCodeAsTheProduct()
        {
            var backend = Backend(new FakeLauncher(p => { }));
            Assert.Equal(string.Empty, backend.ModeDescription);
        }

        private static async Task WaitUntil(Func<bool> condition)
        {
            var watch = Stopwatch.StartNew();
            while (!condition())
            {
                Assert.True(watch.Elapsed < TestTimeout, "Hết giờ chờ");
                await Task.Delay(10);
            }
        }

        /// <summary>Bọc bộ chạy giả: lệnh tắt chạy chậm (giả Windows tắt cây tiến trình lâu).</summary>
        private sealed class SlowKillLauncher : AIchatREVIT.Agent.Processes.IProcessLauncher
        {
            private readonly FakeLauncher _inner;
            private readonly TimeSpan _delay;

            public SlowKillLauncher(FakeLauncher inner, TimeSpan delay)
            {
                _inner = inner;
                _delay = delay;
            }

            public AIchatREVIT.Agent.Processes.IChildProcess Start(AIchatREVIT.Agent.Processes.ProcessStartSpec spec) =>
                new SlowKill((FakeChildProcess)_inner.Start(spec), _delay);

            private sealed class SlowKill : AIchatREVIT.Agent.Processes.IChildProcess
            {
                private readonly FakeChildProcess _inner;
                private readonly TimeSpan _delay;

                public SlowKill(FakeChildProcess inner, TimeSpan delay)
                {
                    _inner = inner;
                    _delay = delay;
                }

                public int Id => _inner.Id;

                public Stream? StandardInput => _inner.StandardInput;

                public Stream? StandardOutput => _inner.StandardOutput;

                public Stream? StandardError => _inner.StandardError;

                public Task<int> Exited => _inner.Exited;

                public void KillTree()
                {
                    Thread.Sleep(_delay);
                    _inner.KillTree();
                }

                public void Dispose() => _inner.Dispose();
            }
        }
    }
}
