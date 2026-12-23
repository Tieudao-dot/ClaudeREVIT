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
using AIchatREVIT.Chat.Diagnostics;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using Xunit;

namespace AIchatREVIT.Tests.Agent
{
    /// <summary>Tự nén, nấc 1: đọc và ghi lại số token của cuộc trò chuyện (chưa nén gì).</summary>
    public sealed class ContextUsageTests : IDisposable
    {
        private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(60);
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        private static string Start(string usage, string model = "claude-x", string session = StreamSamples.SessionId, string parent = "null") =>
            "{\"type\":\"stream_event\",\"event\":{\"type\":\"message_start\",\"message\":{\"id\":\"msg_1\",\"model\":\"" + model + "\",\"usage\":" + usage
            + "}},\"parent_tool_use_id\":" + parent + ",\"session_id\":\"" + session + "\"}";

        private static string Delta(string usage, string session = StreamSamples.SessionId, string parent = "null") =>
            "{\"type\":\"stream_event\",\"event\":{\"type\":\"message_delta\",\"delta\":{},\"usage\":" + usage + "},\"parent_tool_use_id\":" + parent
            + ",\"session_id\":\"" + session + "\"}";

        private static string Result(string modelUsage = "{\"claude-x[1m]\":{\"contextWindow\":1000000},\"claude-small\":{\"contextWindow\":200000}}") =>
            "{\"type\":\"result\",\"subtype\":\"success\",\"is_error\":false,\"result\":\"ok\",\"session_id\":\"" + StreamSamples.SessionId
            + "\",\"usage\":{\"input_tokens\":999999,\"output_tokens\":999999},\"modelUsage\":" + modelUsage + "}";

        private const string Usage = "{\"input_tokens\":100,\"cache_read_input_tokens\":2000,\"cache_creation_input_tokens\":30,\"output_tokens\":1}";

        private readonly List<ContextUsage?> _logged = new List<ContextUsage?>();

        private ClaudeCodeBackend Backend(params string[][] turns)
        {
            int turn = 0;
            var launcher = new FakeLauncher(p =>
            {
                string[] lines = turns[Math.Min(turn++, turns.Length - 1)];
                Task.Run(() =>
                {
                    foreach (string line in lines)
                    {
                        p.WriteLine(line);
                    }

                    p.Exit(0);
                });
            });
            var backend = new ClaudeCodeBackend(new FixedInstallation(new ClaudeVersion(2, 1, 340)), launcher, new ClaudeWorkspace(_temp.Path), new ClaudeCodeOptions());
            backend.ContextMeasured += u => _logged.Add(u);
            return backend;
        }

        private static async Task Run(ClaudeCodeBackend backend)
        {
            Task turn = backend.RunTurnAsync(new ChatTurnRequest("vẽ"), new RecordingTurnSink(), CancellationToken.None);
            Assert.Same(turn, await Task.WhenAny(turn, Task.Delay(TestTimeout)));
            await turn;
        }

        [Fact]
        public async Task Turn_UsesTheLastCall_NotTheResultTotals()
        {
            ClaudeCodeBackend backend = Backend(new[]
            {
                StreamSamples.Init, Start(Usage), Delta("{\"output_tokens\":50}"),
                Start("{\"input_tokens\":10,\"cache_read_input_tokens\":3000,\"cache_creation_input_tokens\":null}"), Delta("{\"output_tokens\":7}"),
                Result(),
            });
            Assert.Null(backend.LastContextUsage);
            await Run(backend);

            ContextUsage usage = backend.LastContextUsage!;
            Assert.Equal(3017, usage.Tokens);
            Assert.Equal(1000000, usage.Window);
            Assert.Equal("context | tokens=3017 | window=1000000", ContextUsage.LogLine(Assert.Single(_logged)));
        }

        [Fact]
        public async Task SubagentEvents_AreIgnored()
        {
            ClaudeCodeBackend backend = Backend(new[]
            {
                StreamSamples.Init, Start(Usage), Delta("{\"output_tokens\":50}"),
                Start("{\"input_tokens\":90000}", parent: "\"toolu_1\""), Delta("{\"output_tokens\":9}", parent: "\"toolu_1\""), Result(),
            });
            await Run(backend);
            Assert.Equal(2180, backend.LastContextUsage!.Tokens);
        }

        [Theory]
        [InlineData("null", "{\"output_tokens\":5}")]
        [InlineData("{}", "{\"output_tokens\":5}")]
        [InlineData("\"nhiều\"", "{\"output_tokens\":5}")]
        [InlineData("{\"input_tokens\":\"100\"}", "{\"output_tokens\":5}")]
        [InlineData("{\"input_tokens\":-1}", "{\"output_tokens\":5}")]
        [InlineData("{\"input_tokens\":1.5}", "{\"output_tokens\":5}")]
        [InlineData("{\"input_tokens\":1e300}", "{\"output_tokens\":5}")]
        [InlineData("{\"input_tokens\":100000001}", "{\"output_tokens\":5}")]
        [InlineData("{\"input_tokens\":100000000,\"cache_read_input_tokens\":100000000}", "{\"output_tokens\":5}")]
        [InlineData("{\"input_tokens\":10,\"cache_read_input_tokens\":-5}", "{\"output_tokens\":5}")]
        [InlineData("{\"input_tokens\":10,\"cache_creation_input_tokens\":[]}", "{\"output_tokens\":5}")]
        [InlineData("{\"input_tokens\":0}", "{\"output_tokens\":5}")]
        [InlineData("{\"input_tokens\":10}", "{}")]
        [InlineData("{\"input_tokens\":10}", "{\"output_tokens\":-3}")]
        [InlineData("{\"input_tokens\":10}", "null")]
        public async Task BadOrMissingNumbers_ShowNothing_AndNeverFail(string start, string delta)
        {
            ClaudeCodeBackend backend = Backend(new[] { StreamSamples.Init, Start(start), Delta(delta), Result() });
            await Run(backend);
            Assert.Null(backend.LastContextUsage);
            Assert.Equal("context | tokens=? | window=?", ContextUsage.LogLine(Assert.Single(_logged)));
        }

        [Fact]
        public async Task StartWithoutNumbers_TakesInputFromTheDelta()
        {
            ClaudeCodeBackend backend = Backend(new[]
            {
                StreamSamples.Init, Start("{\"input_tokens\":0,\"output_tokens\":0}"), Delta("{\"input_tokens\":400,\"output_tokens\":5}"), Result("{}"),
            });
            await Run(backend);
            Assert.Equal(405, backend.LastContextUsage!.Tokens);
            Assert.Null(backend.LastContextUsage!.Window);
        }

        [Theory]
        [InlineData("{}")]
        [InlineData("{\"claude-x\":{}}")]
        [InlineData("{\"claude-x\":{\"contextWindow\":\"200000\"}}")]
        [InlineData("{\"claude-x\":{\"contextWindow\":-1}}")]
        [InlineData("{\"claude-x\":{\"contextWindow\":100}}")]
        [InlineData("{\"other\":{\"contextWindow\":200000},\"another\":{\"contextWindow\":300000}}")]
        [InlineData("[1]")]
        public async Task UnknownOrNonsenseWindow_ShowsTokensOnly(string modelUsage)
        {
            ClaudeCodeBackend backend = Backend(new[] { StreamSamples.Init, Start(Usage), Delta("{\"output_tokens\":5}"), Result(modelUsage) });
            await Run(backend);
            Assert.Equal(2135, backend.LastContextUsage!.Tokens);
            Assert.Null(backend.LastContextUsage!.Window);
        }

        [Theory]
        [InlineData("claude-x", 0L, "{\"claude-x\":{\"contextWindow\":200000},\"claude-x[1m]\":{\"contextWindow\":1000000}}")]
        [InlineData("claude-x", 0L, "{\"a\":{\"canonicalModel\":\"claude-x\",\"contextWindow\":200000},\"b\":{\"canonicalModel\":\"claude-x\",\"contextWindow\":1000000}}")]
        [InlineData("claude-x", 200000L, "{\"claude-x\":{\"contextWindow\":200000},\"b\":{\"canonicalModel\":\"claude-x\",\"contextWindow\":1000000}}")]
        [InlineData("claude-x", 1000000L, "{\"a\":{\"canonicalModel\":\"claude-x\",\"contextWindow\":1000000},\"claude-y\":{\"contextWindow\":200000}}")]
        public async Task AmbiguousWindow_IsNotGuessed(string model, long expected, string modelUsage)
        {
            ClaudeCodeBackend backend = Backend(new[] { StreamSamples.Init, Start(Usage, model), Delta("{\"output_tokens\":5}"), Result(modelUsage) });
            await Run(backend);
            Assert.Equal(expected == 0 ? (long?)null : expected, backend.LastContextUsage!.Window);
        }

        [Fact]
        public async Task NewConversation_Restore_AndSessionChange_GoBackToNotMeasured()
        {
            string[] measured = { StreamSamples.Init, Start(Usage), Delta("{\"output_tokens\":5}"), Result() };
            string[] otherSession = { "{\"type\":\"result\",\"subtype\":\"success\",\"is_error\":false,\"result\":\"ok\",\"session_id\":\"other-session\"}" };
            ClaudeCodeBackend backend = Backend(measured, measured, otherSession);

            await Run(backend);
            Assert.NotNull(backend.LastContextUsage);
            backend.ResetConversation();
            Assert.Null(backend.LastContextUsage);

            await Run(backend);
            Assert.NotNull(backend.LastContextUsage);
            backend.RestoreConversation(backend.CurrentSessionId); // mở lại đúng phiên đó (đổi file rồi quay lại): chưa đo
            Assert.Null(backend.LastContextUsage);

            backend.ResetConversation();
            await Run(backend); // lượt thứ ba: phiên khác, không có số
            Assert.Null(backend.LastContextUsage);
        }

        [Fact]
        public async Task SessionIdChangingWithoutNewNumbers_DropsTheOldNumber()
        {
            ClaudeCodeBackend backend = Backend(
                new[] { StreamSamples.Init, Start(Usage), Delta("{\"output_tokens\":5}"), Result() },
                new[] { "{\"type\":\"result\",\"subtype\":\"success\",\"is_error\":false,\"result\":\"ok\",\"session_id\":\"other-session\"}" });
            await Run(backend);
            await Run(backend);
            Assert.Null(backend.LastContextUsage);
        }

        [Fact]
        public async Task AfterCompaction_TheOldNumberIsDropped_UntilTheNextCall()
        {
            const string boundary = "{\"type\":\"system\",\"subtype\":\"compact_boundary\"}";
            ClaudeCodeBackend backend = Backend(
                new[] { StreamSamples.Init, Start(Usage), Delta("{\"output_tokens\":5}"), boundary, Result() },
                new[] { StreamSamples.Init, boundary, Start("{\"input_tokens\":40}"), Delta("{\"output_tokens\":2}"), Result() });
            await Run(backend);
            Assert.Null(backend.LastContextUsage);
            // Nhật ký vẫn ghi số đã đo của lượt: "tokens=?" chỉ dành cho lượt không đọc được số.
            Assert.Equal("context | tokens=2135 | window=1000000", ContextUsage.LogLine(Assert.Single(_logged)));
            await Run(backend);
            Assert.Equal(42, backend.LastContextUsage!.Tokens);
        }

        [Fact]
        public void SystemCheckText_AndCopy_CarryOneLine()
        {
            using var vm = new ChatViewModel(new EchoChatBackend(), new InlineUiDispatcher());
            var copied = new List<string>();
            vm.ClipboardWriter = copied.Add;
            ContextUsage? usage = null;
            vm.AttachDiagnostics(new FakeHost());
            vm.AttachContextUsage(() => usage);
            SettingsViewModel settings = vm.Settings;
            Assert.Equal("Phiên bản add-in: x\n" + ChatTexts.ContextNotMeasured, settings.AboutText);

            var at = new DateTimeOffset(DateTime.SpecifyKind(new DateTime(2026, 12, 23, 14, 5, 0), DateTimeKind.Local));
            usage = new ContextUsage(45230, 200000, at);
            settings.CopyAboutCommand.Execute(null);
            Assert.Equal("Phiên bản add-in: x\nĐộ dài cuộc trò chuyện: 45.230 token (cửa sổ 200.000), đo lúc 14:05.", Assert.Single(copied));
            Assert.Equal("Độ dài cuộc trò chuyện: 7 token, đo lúc 14:05.", ChatTexts.ContextMeasured(7, null, at));
        }

        /// <summary>Tiến trình thật (FakeClaude <c>@usage</c>) qua đúng đường đọc stdout.</summary>
        [Fact]
        public async Task RealProcess_Usage_IsRead()
        {
            ClaudeCodeBackend backend = RealBackend("@usage 5 1000 20 3 200000\n");
            await Run(backend);
            Assert.Equal(1028, backend.LastContextUsage!.Tokens);
            Assert.Equal(200000, backend.LastContextUsage!.Window);
        }

        /// <summary>
        /// HIỆN TRẠNG, chờ chủ dự án quyết (docs/ban-giao/fb-tu-nen-nac-1.md, "Dòng ước tính USD"): dòng "ước tính" in nguyên
        /// <c>total_cost_usd</c>. Claude Code cũ hơn 2.1.277 trả tiền của lượt; từ 2.1.277 trả cộng dồn cả cuộc.
        /// </summary>
        [Theory]
        [InlineData("per-turn", "0,0200")]
        [InlineData("cumulative", "0,0300")]
        public async Task CostLine_ShowsTotalCostUsdAsReceived(string mode, string secondTurn)
        {
            string state = Path.Combine(_temp.Path, "cost.txt");
            ClaudeCodeBackend first = RealBackend("@turn-cost " + mode + " 0.0100 " + state + "\n");
            var one = new RecordingTurnSink();
            await first.RunTurnAsync(new ChatTurnRequest("một"), one, CancellationToken.None);
            Assert.Contains(one.Events, e => e.Contains("0,0100 USD"));

            ClaudeCodeBackend second = RealBackend("@turn-cost " + mode + " 0.0200 " + state + "\n");
            second.RestoreConversation("fake-session");
            var two = new RecordingTurnSink();
            await second.RunTurnAsync(new ChatTurnRequest("hai"), two, CancellationToken.None);
            Assert.Contains(two.Events, e => e.Contains(secondTurn + " USD"));
        }

        private ClaudeCodeBackend RealBackend(string scenarioText)
        {
            var baseDir = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            string output = RepoLayout.PathOf("tests", "AIchatREVIT.FakeClaude", "bin", baseDir.Parent!.Name, baseDir.Name);
            string exe = Path.Combine(output, "AIchatREVIT.FakeClaude.exe");
            string dll = Path.Combine(output, "AIchatREVIT.FakeClaude.dll");
            string scenarioFile = Path.Combine(_temp.Path, Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(scenarioFile, scenarioText, new UTF8Encoding(false));
            var scenario = new[] { "--scenario", scenarioFile };
            ClaudeProgram program = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && File.Exists(exe)
                ? new ClaudeProgram(exe, scenario)
                : new ClaudeProgram("dotnet", new[] { dll }.Concat(scenario).ToArray());
            var options = new ClaudeCodeOptions { StartupTimeout = TimeSpan.FromSeconds(30) };
            var launcher = new SystemProcessLauncher();
            return new ClaudeCodeBackend(new ClaudeInstallationProvider(() => program, launcher, options), launcher, new ClaudeWorkspace(_temp.Path), options);
        }

        private sealed class FakeHost : ISupportBundleHost
        {
            public ISystemCheckSource CheckSource => null!;

            public string DescribeInstallation() => "Phiên bản add-in: x";

            public ISupportBundleLogSource? Logs => null;

            public Task<SupportBundleInfo> GetInfoAsync(CancellationToken cancellationToken) => Task.FromResult(new SupportBundleInfo());

            public SupportBundlePrivacy Privacy => new SupportBundlePrivacy(null, null, null);

            public string? DesktopFolder => null;

            public string? ChooseSavePath(string suggestedFileName) => null;
        }
    }
}
