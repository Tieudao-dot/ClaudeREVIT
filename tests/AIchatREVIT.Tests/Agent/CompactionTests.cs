using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Agent.Processes;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using Xunit;

namespace AIchatREVIT.Tests.Agent
{
    /// <summary>Feedback F6: Claude Code tự nén cuộc trò chuyện dài; add-in chỉ hiện cho khách biết.</summary>
    public sealed class CompactionTests : IDisposable
    {
        private const string Compacting = "{\"type\":\"system\",\"subtype\":\"status\",\"status\":\"compacting\",\"session_id\":\"" + StreamSamples.SessionId + "\"}";
        private const string Succeeded = "{\"type\":\"system\",\"subtype\":\"status\",\"status\":null,\"compact_result\":\"success\"}";
        private const string Failed = "{\"type\":\"system\",\"subtype\":\"status\",\"status\":null,\"compact_result\":\"failed\",\"compact_error\":\"secret english detail\"}";
        private const string Boundary = "{\"type\":\"system\",\"subtype\":\"compact_boundary\",\"compact_metadata\":{\"trigger\":\"auto\",\"pre_tokens\":180000}}";
        private const string Summary = "{\"type\":\"user\",\"isSynthetic\":true,\"message\":{\"role\":\"user\",\"content\":\"FAKE SUMMARY\"}}";
        private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(60);
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        private static CompactionPhase? Phase(string line) => Assert.IsType<ActivityEvent>(ClaudeStreamParser.Parse(line)).Compaction;

        [Fact]
        public void Parser_ReadsTheCompactionEvents()
        {
            Assert.Equal(CompactionPhase.Started, Phase(Compacting));
            Assert.Equal(CompactionPhase.Completed, Phase(Succeeded));
            Assert.Equal(CompactionPhase.Completed, Phase(Boundary));
            Assert.Equal(CompactionPhase.Ended, Phase(Failed));
            Assert.Equal(StreamSamples.SessionId, ClaudeStreamParser.Parse(Compacting)!.SessionId);
        }

        [Theory]
        [InlineData("{\"type\":\"system\",\"subtype\":\"status\"}")]
        [InlineData("{\"type\":\"system\",\"subtype\":\"status\",\"status\":123,\"compact_result\":[]}")]
        [InlineData("{\"type\":\"system\",\"subtype\":\"status\",\"status\":null,\"permissionMode\":\"dontAsk\"}")]
        public void Parser_UnrelatedOrOddStatus_IsNeverACompaction(string line)
        {
            Assert.Equal(CompactionPhase.Ended, Phase(line));
        }

        private async Task<(RecordingTurnSink Sink, FakeLauncher Launcher, ClaudeCodeBackend Backend)> Turn(params string[] lines)
        {
            var launcher = new FakeLauncher(p => Task.Run(() =>
            {
                foreach (string line in lines)
                {
                    p.WriteLine(line);
                }

                p.Exit(0);
            }));
            var backend = new ClaudeCodeBackend(new FixedInstallation(new ClaudeVersion(2, 1, 340)), launcher, new ClaudeWorkspace(_temp.Path), new ClaudeCodeOptions());
            var sink = new RecordingTurnSink();
            Task turn = backend.RunTurnAsync(new ChatTurnRequest("vẽ tiếp"), sink, CancellationToken.None);
            Assert.Same(turn, await Task.WhenAny(turn, Task.Delay(TestTimeout)));
            await turn;
            return (sink, launcher, backend);
        }

        [Fact]
        public async Task Compaction_ShowsStatus_ThenExactlyOneLine_AndTheSummaryStaysHidden()
        {
            var (sink, _, backend) = await Turn(StreamSamples.Init, Compacting, Succeeded, Boundary, Summary,
                Compacting, Boundary, StreamSamples.MessageStart, StreamSamples.TextDelta("Đã vẽ."), StreamSamples.ResultSuccess);

            Assert.Equal("Đã vẽ.", sink.Text);
            Assert.Equal(new[] { AgentTexts.NoticeCompacted }, sink.Notices);
            List<string> statuses = sink.Statuses;
            int first = statuses.IndexOf(AgentTexts.StatusCompacting);
            Assert.True(first >= 0);
            Assert.Equal(AgentTexts.StatusWaiting, statuses[first + 1]);
            Assert.True(statuses.LastIndexOf(AgentTexts.StatusAnswering) > statuses.LastIndexOf(AgentTexts.StatusCompacting));
            Assert.Equal(StreamSamples.SessionId, backend.CurrentSessionId);
        }

        [Fact]
        public async Task FailedCompaction_ShowsNoLine_AndNoEnglishDetail()
        {
            var (sink, _, _) = await Turn(StreamSamples.Init, Compacting, Failed, StreamSamples.ResultSuccess);

            Assert.Empty(sink.Notices);
            Assert.Equal(AgentTexts.StatusWaiting, sink.Statuses.Last());
            Assert.DoesNotContain(sink.Events, e => e.Contains("secret english detail"));
        }

        [Fact]
        public async Task TooLongAfterFailedCompaction_KeepsTheNewConversationMessage()
        {
            var error = await Assert.ThrowsAsync<ChatBackendException>(() => Turn(StreamSamples.Init, Compacting, Failed,
                "{\"type\":\"result\",\"subtype\":\"success\",\"is_error\":true,\"result\":\"Prompt is too long · automatic compaction failed: something\"}"));

            Assert.Equal(AgentTexts.ConversationTooLong, error.Message);
        }

        private static string TooLong(string cause) =>
            "{\"type\":\"result\",\"subtype\":\"success\",\"is_error\":true,\"result\":\"Prompt is too long · automatic compaction failed: " + cause + "\"}";

        private static TurnFacts Facts(string cause, string? category = null) => new TurnFacts
        {
            Result = new ResultEvent { Subtype = "success", IsError = true, ResultText = "Prompt is too long · automatic compaction failed: " + cause },
            AssistantError = category,
        };

        /// <summary>Tự nén hỏng vì một lỗi khác (tài liệu errors, "Prompt is too long"): phải gỡ lỗi đó, mở cuộc mới không giúp.</summary>
        [Theory]
        [InlineData(null)]
        [InlineData("prompt_too_long")]
        [InlineData("invalid_request")]
        public void FailedCompaction_NamesTheUnderlyingError(string? category)
        {
            TurnFailure limit = ClaudeErrorMapper.Map(Facts("You've hit your session limit · resets 3:45pm", category))!;
            Assert.Equal(AgentTexts.UsageLimit(null), limit.Message);
            Assert.Equal(ChatFailureKind.UsageLimit, limit.Kind);
            Assert.Equal(AgentTexts.NotLoggedIn, ClaudeErrorMapper.Map(Facts("Not logged in · Please run /login", category))!.Message);
            Assert.Equal(AgentTexts.ModelUnavailable, ClaudeErrorMapper.Map(Facts("There's an issue with the selected model (x).", category))!.Message);
            Assert.Equal(AgentTexts.ServerBusy, ClaudeErrorMapper.Map(Facts("API Error: Repeated 529 Overloaded errors", category))!.Message);
            Assert.Equal(AgentTexts.Network, ClaudeErrorMapper.Map(Facts("Connection error.", category))!.Message);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("prompt_too_long")]
        public void FailedCompaction_WithARejectedRateLimit_SaysUsageLimit(string? category)
        {
            TurnFacts facts = Facts("something", category);
            facts.RejectedRateLimit = new RateLimitEvent { Status = "rejected" };

            Assert.Equal(AgentTexts.UsageLimit(null), ClaudeErrorMapper.Map(facts)!.Message);
        }

        [Theory]
        [InlineData("something", null)]
        [InlineData("prompt is too long: 250000 tokens > 200000 maximum", null)]
        [InlineData("", "prompt_too_long")]
        public void FailedCompaction_UnknownCause_StillSaysTooLong(string cause, string? category)
        {
            Assert.Equal(AgentTexts.ConversationTooLong, ClaudeErrorMapper.Map(Facts(cause, category))!.Message);
        }

        [Fact]
        public async Task TooLongBecauseOfAUsageLimit_EndToEnd_SaysUsageLimit()
        {
            var error = await Assert.ThrowsAsync<ChatBackendException>(() =>
                Turn(StreamSamples.Init, Compacting, Failed, TooLong("You've hit your weekly limit")));

            Assert.Equal(AgentTexts.UsageLimit(null), error.Message);
        }

        /// <summary>Bản tóm tắt tới dạng tin user (chuỗi hay khối chữ) không bao giờ thành câu trả lời, kể cả khi lượt không có chữ.</summary>
        [Fact]
        public async Task Summary_AsTextBlocks_IsNeverShown_EvenWhenTheTurnHasNoText()
        {
            string blocks = "{\"type\":\"user\",\"message\":{\"role\":\"user\",\"content\":[{\"type\":\"text\",\"text\":\"FAKE SUMMARY\"}]}}";
            var (sink, _, _) = await Turn(StreamSamples.Init, Compacting, Boundary, Summary, blocks, StreamSamples.ResultSuccess);

            Assert.DoesNotContain(sink.Events, e => e.Contains("FAKE SUMMARY"));
        }

        /// <summary>Đang nén mà bấm Dừng, hay claude thoát / báo lỗi: dòng trạng thái không kẹt ở "đang tóm tắt".</summary>
        [Theory]
        [InlineData("stop", ChatTexts.StatusStopped)]
        [InlineData("exit", ChatTexts.StatusError)]
        [InlineData("error", ChatTexts.StatusError)]
        public async Task StatusLine_DoesNotStayOnCompacting(string ending, string expected)
        {
            var launcher = new FakeLauncher(p => Task.Run(() =>
            {
                p.WriteLine(StreamSamples.Init);
                p.WriteLine(Compacting);
                if (ending == "error")
                {
                    p.WriteLine(TooLong("something"));
                }

                if (ending != "stop")
                {
                    p.Exit(ending == "exit" ? 1 : 0);
                }
            }));
            var backend = new ClaudeCodeBackend(new FixedInstallation(new ClaudeVersion(2, 1, 340)), launcher, new ClaudeWorkspace(_temp.Path), new ClaudeCodeOptions());
            using var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            var seen = new List<string>();
            var compacting = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(vm.StatusText))
                {
                    seen.Add(vm.StatusText);
                    if (vm.StatusText == AgentTexts.StatusCompacting)
                    {
                        compacting.TrySetResult(true);
                    }
                }
            };

            vm.InputText = "vẽ tiếp";
            vm.SendCommand.Execute(null);
            Task turn = vm.CurrentTurn;
            Assert.Same(compacting.Task, await Task.WhenAny(compacting.Task, Task.Delay(TestTimeout)));
            if (ending == "stop")
            {
                vm.Stop();
            }

            Assert.Same(turn, await Task.WhenAny(turn, Task.Delay(TestTimeout)));

            Assert.Equal(expected, vm.StatusText);
            Assert.DoesNotContain(vm.Messages, m => m.Text.Contains("FAKE SUMMARY"));
        }

        /// <summary>Nén giữa câu trả lời: chữ tiếp theo đưa dòng trạng thái về "đang trả lời".</summary>
        [Fact]
        public async Task CompactionInTheMiddleOfAnAnswer_ReportsAnsweringAgain()
        {
            var (sink, _, _) = await Turn(StreamSamples.Init, StreamSamples.MessageStart, StreamSamples.TextDelta("Một."), Compacting, Boundary,
                StreamSamples.TextDelta("Hai."), StreamSamples.ResultSuccess);

            Assert.Equal("Một.Hai.", sink.Text);
            // Không xét trạng thái cuối: "đang chờ" lúc mở lượt báo từ luồng khác, có thể tới sau khi claude giả đã in xong.
            Assert.True(sink.Statuses.LastIndexOf(AgentTexts.StatusAnswering) > sink.Statuses.LastIndexOf(AgentTexts.StatusCompacting));
        }

        [Fact]
        public async Task EveryTurn_AlsoAfterCompaction_PassesTheRulesFileAgain()
        {
            var launcher = new FakeLauncher(p => Task.Run(() =>
            {
                p.WriteLine(StreamSamples.Init);
                p.WriteLine(Boundary);
                p.WriteLine(StreamSamples.ResultSuccess);
                p.Exit(0);
            }));
            var workspace = new ClaudeWorkspace(_temp.Path);
            var backend = new ClaudeCodeBackend(new FixedInstallation(new ClaudeVersion(2, 1, 340)), launcher, workspace, new ClaudeCodeOptions());

            await backend.RunTurnAsync(new ChatTurnRequest("một"), new RecordingTurnSink(), CancellationToken.None);
            await backend.RunTurnAsync(new ChatTurnRequest("hai"), new RecordingTurnSink(), CancellationToken.None);

            foreach (FakeChildProcess process in launcher.Started)
            {
                List<string> args = process.Spec.Arguments.ToList();
                Assert.Equal(workspace.RulesFile, args[args.IndexOf("--append-system-prompt-file") + 1]);
            }

            Assert.Contains("--resume", launcher.Last.Spec.Arguments);
        }

        /// <summary>Biến tắt tự nén đặt sẵn trên máy không được truyền xuống claude của khung chat.</summary>
        [Fact]
        public void ChildEnvironment_DoesNotPassOnTheSwitchesThatTurnCompactionOff()
        {
            IReadOnlyDictionary<string, string?> environment = ClaudeCommandLine.ChildEnvironment();

            Assert.Null(environment["DISABLE_AUTO_COMPACT"]);
            Assert.Null(environment["DISABLE_COMPACT"]);
        }

        /// <summary>Chạy tiến trình thật (FakeClaude <c>@compact</c>) qua đúng đường đọc stdout.</summary>
        [Fact]
        public async Task RealProcess_Compaction_IsReportedOnce()
        {
            var baseDir = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            string output = RepoLayout.PathOf("tests", "AIchatREVIT.FakeClaude", "bin", baseDir.Parent!.Name, baseDir.Name);
            string exe = Path.Combine(output, "AIchatREVIT.FakeClaude.exe");
            string dll = Path.Combine(output, "AIchatREVIT.FakeClaude.dll");
            string scenarioFile = Path.Combine(_temp.Path, "compact.txt");
            File.WriteAllText(scenarioFile, "@compact\n@say xong\n" + StreamSamples.ResultSuccess + "\n", new UTF8Encoding(false));
            var scenario = new[] { "--scenario", scenarioFile };
            ClaudeProgram program = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && File.Exists(exe)
                ? new ClaudeProgram(exe, scenario)
                : new ClaudeProgram("dotnet", new[] { dll }.Concat(scenario).ToArray());
            var options = new ClaudeCodeOptions { StartupTimeout = TimeSpan.FromSeconds(30) };
            var launcher = new SystemProcessLauncher();
            var backend = new ClaudeCodeBackend(new ClaudeInstallationProvider(() => program, launcher, options), launcher, new ClaudeWorkspace(_temp.Path), options);
            var sink = new RecordingTurnSink();

            Task turn = backend.RunTurnAsync(new ChatTurnRequest("chào"), sink, CancellationToken.None);
            Assert.Same(turn, await Task.WhenAny(turn, Task.Delay(TestTimeout)));
            await turn;

            Assert.Equal("xong", sink.Text);
            Assert.Equal(new[] { AgentTexts.NoticeCompacted }, sink.Notices);
        }
    }
}
