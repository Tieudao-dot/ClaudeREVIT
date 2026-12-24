using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Agent.Processes;
using AIchatREVIT.Json;
using Xunit;

namespace AIchatREVIT.Tests.Agent
{
    /// <summary>
    /// Chạy tiến trình thật (chương trình giả AIchatREVIT.FakeClaude) qua <see cref="SystemProcessLauncher"/>: dấu nháy của
    /// tham số, stdin UTF-8, biến môi trường, thư mục làm việc, tắt cả cây tiến trình. Trên Windows (CI) chạy trên cả ba nền.
    /// Các test trong lớp này chạy lần lượt (cùng một lớp), vì một test đặt biến môi trường của chính tiến trình test.
    /// </summary>
    public sealed class RealProcessTests : IDisposable
    {
        private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(60);
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        /// <summary>Thư mục dữ liệu có dấu cách và chữ có dấu, để kiểm dấu nháy của đường dẫn.</summary>
        private string DataDirectory => Path.Combine(_temp.Path, "Dữ liệu có dấu cách");

        internal static ClaudeProgram FakeClaude(string scenarioFile)
        {
            var baseDir = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            string framework = baseDir.Name;
            string configuration = baseDir.Parent!.Name;
            string output = RepoLayout.PathOf("tests", "AIchatREVIT.FakeClaude", "bin", configuration, framework);
            string exe = Path.Combine(output, "AIchatREVIT.FakeClaude.exe");
            string dll = Path.Combine(output, "AIchatREVIT.FakeClaude.dll");
            var scenario = new[] { "--scenario", scenarioFile };

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && File.Exists(exe))
            {
                return new ClaudeProgram(exe, scenario);
            }

            Assert.True(File.Exists(dll), "Chưa build chương trình giả: " + dll);
            return new ClaudeProgram("dotnet", new[] { dll }.Concat(scenario).ToArray());
        }

        private string Scenario(params string[] lines)
        {
            string path = Path.Combine(_temp.Path, "scenario-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
        }

        private ClaudeCodeBackend Backend(ClaudeProgram program, ClaudeCodeOptions? options = null)
        {
            options = options ?? new ClaudeCodeOptions { StartupTimeout = TimeSpan.FromSeconds(30), ExitAfterResultGrace = TimeSpan.FromSeconds(10) };
            var launcher = new SystemProcessLauncher();
            var installation = new ClaudeInstallationProvider(() => program, launcher, options);
            return new ClaudeCodeBackend(installation, launcher, new ClaudeWorkspace(DataDirectory), options);
        }

        private static async Task<string> RunTurn(ClaudeCodeBackend backend, string prompt)
        {
            var sink = new RecordingTurnSink();
            Task turn = backend.RunTurnAsync(new ChatTurnRequest(prompt), sink, CancellationToken.None);
            Assert.Same(turn, await Task.WhenAny(turn, Task.Delay(TestTimeout)));
            await turn;
            return sink.Text;
        }

        /// <summary>
        /// JSON của <c>--settings</c> (dấu nháy kép, ngoặc lồng nhau) phải tới tiến trình con nguyên vẹn qua dòng lệnh thật: trên CI
        /// Windows chạy cả net48, net8.0 và net10.0 (chương trình giả, không phải Claude Code thật).
        /// </summary>
        [Fact]
        public async Task ChatSettingsJson_ReachesTheChildProcess_AsOneUnchangedArgument()
        {
            ClaudeProgram program = FakeClaude(Scenario(StreamSamples.Init, "@echo-args", StreamSamples.ResultSuccess));

            string echoed = await RunTurn(Backend(program), "Vẽ tường");

            List<string?> args = JsonParser.Parse(echoed).Items.Select(item => item.AsString).ToList();
            Assert.Equal(1, args.Count(a => a == "--settings"));
            int at = args.IndexOf("--settings");
            Assert.Equal(ClaudeCommandLine.ChatSettings, args[at + 1]);
            Assert.Equal("--disable-slash-commands", args[at + 2]);
        }

        [Fact]
        public async Task AccountInfo_IsAskedThroughTheControlProtocol_OfTheRealProcess()
        {
            // Đợt UX: chương trình giả đọc đúng một dòng yêu cầu điều khiển từ stdin (stdin vẫn mở, như SDK) rồi trả control_response.
            ClaudeProgram program = FakeClaude(Scenario(
                StreamSamples.Init,
                "@control-response {\"account\":{\"email\":\"an" + "@" + "example.invalid\",\"subscriptionType\":\"max\"},\"models\":[{\"value\":\"sonnet\",\"displayName\":\"Sonnet\"}]}"));
            var options = new ClaudeCodeOptions { AccountInfoTimeout = TimeSpan.FromSeconds(30) };
            var installation = new ClaudeInstallation(program, new ClaudeVersion(2, 1, 340), ClaudeVersionCheck.Verified);
            var source = new ControlProtocolAccountInfoSource(new SystemProcessLauncher(), options);

            Task<ClaudeAccountInfo?> task = source.GetAsync(installation, CancellationToken.None);
            Assert.Same(task, await Task.WhenAny(task, Task.Delay(TestTimeout)));
            ClaudeAccountInfo? info = await task;

            Assert.NotNull(info);
            Assert.Equal(AccountPlan.Max, info!.Plan);
            Assert.Equal("sonnet", Assert.Single(info.Models).Id);
        }

        [Fact]
        public async Task Arguments_ArriveExactly_AsBuilt()
        {
            ClaudeProgram program = FakeClaude(Scenario("@echo-args", StreamSamples.ResultSuccess));
            ClaudeCodeBackend backend = Backend(program);

            string answer = await RunTurn(backend, "x");

            string[] received = JsonParser.Parse(answer).Items.Select(i => i.AsString!).ToArray();
            string rules = new ClaudeWorkspace(DataDirectory).RulesFile;
            Assert.Equal(ClaudeCommandLine.ForTurn(rules, null, "aichatrevit", null), received);
            Assert.Contains(string.Empty, received);
        }

        [Fact]
        public async Task Prompt_GoesThroughStdin_AsUtf8_Unchanged()
        {
            ClaudeProgram program = FakeClaude(Scenario("@echo-stdin", StreamSamples.ResultSuccess));
            string prompt = "Vẽ 4 tường quanh trục A–D, cao 3000 mm; \"dấu nháy\" và \\ gạch chéo\nDòng 2 😀\r\n" + new string('đ', 30000);

            string answer = await RunTurn(Backend(program), prompt);

            Assert.Equal(prompt, answer);
        }

        [Fact]
        public async Task ChildEnvironment_AndWorkingDirectory_AreApplied()
        {
            string? previous = Environment.GetEnvironmentVariable("CLAUDE_CODE_SIMPLE");
            Environment.SetEnvironmentVariable("CLAUDE_CODE_SIMPLE", "1");
            try
            {
                ClaudeProgram program = FakeClaude(Scenario(
                    "@echo-env CLAUDE_CODE_SIMPLE",
                    "@echo-env CLAUDE_CODE_DISABLE_CLAUDE_MDS",
                    "@echo-env CLAUDE_CODE_STARTUP_FAILURE_RESULTS",
                    "@echo-cwd",
                    StreamSamples.ResultSuccess));

                string answer = await RunTurn(Backend(program), "x");

                string[] parts = answer.Split(new[] { "\n\n" }, StringSplitOptions.None);
                Assert.Equal("<unset>", parts[0]);
                Assert.Equal("1", parts[1]);
                Assert.Equal("1", parts[2]);
                Assert.Equal(
                    Path.GetFullPath(new ClaudeWorkspace(DataDirectory).WorkDirectory).TrimEnd(Path.DirectorySeparatorChar),
                    Path.GetFullPath(parts[3]).TrimEnd(Path.DirectorySeparatorChar));
            }
            finally
            {
                Environment.SetEnvironmentVariable("CLAUDE_CODE_SIMPLE", previous);
            }
        }

        [Fact]
        [Trait("Category", "Flaky")]
        public async Task Stop_KillsWholeProcessTree()
        {
            string pidFile = Path.Combine(_temp.Path, "pids.txt");
            ClaudeProgram program = FakeClaude(Scenario(StreamSamples.Init, "@spawn-child 120000 " + pidFile, "@sleep 120000"));
            ClaudeCodeBackend backend = Backend(program);
            var cts = new CancellationTokenSource();

            Task turn = backend.RunTurnAsync(new ChatTurnRequest("x"), new RecordingTurnSink(), cts.Token);
            int[] pids = await WaitForPids(pidFile);
            Assert.All(pids, pid => Assert.True(IsAlive(pid), "Tiến trình " + pid + " phải đang chạy trước khi Dừng"));

            var watch = Stopwatch.StartNew();
            cts.Cancel();
            Assert.True(watch.ElapsedMilliseconds < 1000, "Hàm huỷ phải trả về ngay");
            Assert.Same(turn, await Task.WhenAny(turn, Task.Delay(TestTimeout)));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => turn);

            var deadline = Stopwatch.StartNew();
            while (pids.Any(IsAlive) && deadline.Elapsed < TimeSpan.FromSeconds(20))
            {
                await Task.Delay(100);
            }

            Assert.All(pids, pid => Assert.False(IsAlive(pid), "Tiến trình " + pid + " vẫn chạy sau khi Dừng"));
            Assert.Equal(StreamSamples.SessionId, backend.CurrentSessionId);
        }

        [Fact]
        public async Task AbnormalExit_IsReported_WithExitCode()
        {
            ClaudeProgram program = FakeClaude(Scenario("@stderr Something broke badly", "@exit 7"));

            var error = await Assert.ThrowsAsync<ChatBackendException>(() => RunTurn(Backend(program), "x"));

            Assert.Contains("mã thoát 7", error.Message);
            Assert.Contains("Something broke badly", error.Message);
        }

        [Fact]
        public async Task VersionAndAccountStatus_ThroughRealProcesses_DoNotLeakEmail()
        {
            ClaudeProgram program = FakeClaude(Scenario("@version-output 2.1.341 (Claude Code)"));
            var options = new ClaudeCodeOptions();
            var launcher = new SystemProcessLauncher();
            var installation = new ClaudeInstallationProvider(() => program, launcher, options);

            ClaudeInstallation found = await installation.GetAsync(false, CancellationToken.None);
            Assert.Equal(new ClaudeVersion(2, 1, 341), found.Version);

            AccountStatus status = await new ClaudeAccountService(installation, launcher, options).GetStatusAsync(false, CancellationToken.None);
            Assert.Equal(AccountState.LoggedIn, status.State);
            Assert.DoesNotContain("@", status.Text);
            Assert.EndsWith("Claude Code 2.1.341", status.Text);
        }

        private static async Task<int[]> WaitForPids(string pidFile)
        {
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed < TestTimeout)
            {
                if (File.Exists(pidFile))
                {
                    string text;
                    try
                    {
                        text = File.ReadAllText(pidFile).Trim();
                    }
                    catch (IOException)
                    {
                        text = string.Empty; // chương trình giả đang ghi file: chờ rồi đọc lại (CI 51181724099)
                    }

                    string[] parts = text.Split(' ');
                    if (parts.Length == 2)
                    {
                        return parts.Select(p => int.Parse(p, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                    }
                }

                await Task.Delay(50);
            }

            throw new TimeoutException("Chương trình giả không ghi PID.");
        }

        private static bool IsAlive(int pid)
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                // Tiến trình đã chết nhưng chưa được dọn (zombie) vẫn còn trong /proc: coi là đã tắt.
                string stat = "/proc/" + pid.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/stat";
                if (!File.Exists(stat))
                {
                    return false;
                }

                try
                {
                    string content = File.ReadAllText(stat);
                    int close = content.LastIndexOf(')');
                    char state = close >= 0 && close + 2 < content.Length ? content[close + 2] : '?';
                    return state != 'Z' && state != 'X';
                }
                catch (IOException)
                {
                    return false;
                }
            }

            try
            {
                using (Process process = Process.GetProcessById(pid))
                {
                    return !process.HasExited;
                }
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }
}
