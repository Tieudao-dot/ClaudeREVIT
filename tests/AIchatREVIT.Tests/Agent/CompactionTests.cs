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
