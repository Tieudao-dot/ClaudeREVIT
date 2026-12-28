using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Agent.Processes;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using Xunit;

namespace AIchatREVIT.Tests.Agent
{
    /// <summary>
    /// <c>@đường-dẫn</c> trong lời gửi đưa nội dung file trên máy vào hội thoại mà không gọi công cụ nào. Mọi lần add-in chạy
    /// claude phải đặt <c>CLAUDE_CODE_DISABLE_FILE_MENTIONS=1</c> cho tiến trình con.
    /// </summary>
    public sealed class FileMentionBlockTests : IDisposable
    {
        private const string Variable = "CLAUDE_CODE_DISABLE_FILE_MENTIONS";
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        [Fact]
        public void ChildEnvironment_AlwaysSetsTheVariable()
        {
            var choices = new ClaudeRunPreferences?[]
            {
                null,
                ClaudeRunPreferences.Default,
                new ClaudeRunPreferences("sonnet", ClaudeEffort.Default),
                new ClaudeRunPreferences(null, ClaudeEffort.High),
                new ClaudeRunPreferences("sonnet", ClaudeEffort.Low),
            };

            foreach (ClaudeRunPreferences? choice in choices)
            {
                Assert.Equal("1", ClaudeCommandLine.ChildEnvironment(choice)[Variable]);
            }
        }

        /// <summary>
        /// Canh mã nguồn: chỗ nào dựng <see cref="ProcessStartSpec"/> cũng phải lấy môi trường từ
        /// <see cref="ClaudeCommandLine.ChildEnvironment"/>, trừ ba chỗ không chạy claude (kiểm chữ ký, mở trình duyệt, mở thư mục xuất file).
        /// </summary>
        [Fact]
        public void EveryPlaceThatStartsClaude_UsesChildEnvironment()
        {
            string source = RepoLayout.PathOf("src");
            var claude = new List<string>();
            var others = new List<string>();
            foreach (string file in Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories))
            {
                string relative = file.Substring(source.Length + 1).Replace('\\', '/');
                if (relative.Contains("/obj/") || relative.Contains("/bin/"))
                {
                    continue;
                }

                string text = File.ReadAllText(file);
                foreach (Match match in Regex.Matches(text, @"new\s+ProcessStartSpec\s*\("))
                {
                    // Câu lệnh dựng spec, tới hết khối khởi tạo (nếu có).
                    int end = text.IndexOf(';', match.Index);
                    string statement = text.Substring(match.Index, end - match.Index);
                    (statement.Contains("Environment = ClaudeCommandLine.ChildEnvironment(") ? claude : others).Add(Path.GetFileName(file));
                }

                Assert.DoesNotContain(".Environment[" + nameof(ClaudeCommandLine) + "." + nameof(ClaudeCommandLine.DisableFileMentionsVariable), text);
                if (relative != "AIchatREVIT.Agent/Processes/SystemProcessLauncher.cs" && relative != "AIchatREVIT.Skills/ExternalEditing.cs")
                {
                    Assert.DoesNotMatch(@"new\s+ProcessStartInfo\b|\bProcess\.Start\s*\(", WithoutComments(text));
                }
            }

            Assert.Equal(
                new[] { "ClaudeAccountService.cs", "ClaudeAccountService.cs", "ClaudeCodeBackend.cs", "ClaudeInstallation.cs", "ClaudeInstaller.cs", "ClaudeLocalDataCleaner.cs", "ControlProtocolAccountInfoSource.cs" },
                claude.OrderBy(n => n, StringComparer.Ordinal));
            // ClaudeInstaller.cs ở đây là lệnh kiểm chữ ký số (PowerShell, không chạy claude); PdfHelperReader.cs chạy chương
            // trình đọc PDF của add-in (không chạy claude, xem PdfHelper_IsNotClaude).
            Assert.Equal(new[] { "BrowserOpener.cs", "ClaudeInstaller.cs", "OpenExportFolderCommand.cs", "PdfHelperReader.cs" },
                others.OrderBy(n => n, StringComparer.Ordinal));
        }

        /// <summary>Ngoại lệ của chương trình đọc PDF chỉ đúng khi nó vẫn chỉ chạy file của add-in và không dính gì tới claude.</summary>
        [Fact]
        public void PdfHelper_IsNotClaude()
        {
            string reader = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "Projects", "PdfHelperReader.cs"));
            Assert.DoesNotContain("claude", reader, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("internal const string HelperFile = \"AIchatREVIT.PdfReader.exe\";", reader);

            // Một chỗ dựng duy nhất ngoài test, với đường dẫn ghép từ thư mục add-in và tên file cố định.
            Assert.Single(Regex.Matches(reader, @"new PdfHelperReader\("));
            Assert.Contains("string path = Path.Combine(addinFolder!, HelperFolder, HelperFile);", reader);
            Assert.Contains("return File.Exists(path) ? new PdfHelperReader(path) : null;", reader);
            Assert.All(
                Directory.GetFiles(RepoLayout.PathOf("src"), "*.cs", SearchOption.AllDirectories)
                    .Where(f => Path.GetFileName(f) != "PdfHelperReader.cs"),
                f => Assert.DoesNotContain("new PdfHelperReader(", File.ReadAllText(f)));
        }

        [Fact]
        public async Task Installer_RunsWithTheVariable()
        {
            var launcher = new FakeLauncher(p => Task.Run(() => p.Exit(1)));
            var installer = new PowerShellClaudeInstaller(launcher, () => null, new PowerShellSignatureVerifier(launcher, TimeSpan.FromSeconds(10)),
                TimeSpan.FromSeconds(10), new FakeEnvironment().Var("SystemRoot", @"C:\Windows"));

            await installer.InstallAsync(CancellationToken.None);

            Assert.Equal("1", launcher.Last.Spec.Environment[Variable]);
        }

        /// <summary>
        /// Chạy tiến trình thật (claude giả): mọi loại lần chạy đều NHẬN được biến bằng 1, kể cả khi máy đã đặt sẵn giá trị khác.
        /// </summary>
        [Fact]
        public async Task EveryClaudeProcess_ReceivesTheVariable_EvenWhenTheMachineSaysOtherwise()
        {
            string log = Path.Combine(_temp.Path, "env.log");
            string? previous = Environment.GetEnvironmentVariable(Variable);
            Environment.SetEnvironmentVariable(Variable, "0");
            try
            {
                ClaudeProgram program = FakeClaude(
                    "@env-log " + Variable + " " + log,
                    "@control-response {\"account\":{\"subscriptionType\":\"Claude Max\"},\"models\":[]}",
                    StreamSamples.ResultSuccess);
                var options = new ClaudeCodeOptions { StartupTimeout = TimeSpan.FromSeconds(30), AccountInfoTimeout = TimeSpan.FromSeconds(30) };
                var launcher = new SystemProcessLauncher();
                var installation = new ClaudeInstallationProvider(() => program, launcher, options);
                var account = new ClaudeAccountService(installation, launcher, options);

                // --version và auth status; auth logout; initialize; một lượt chat.
                await account.GetStatusAsync(false, CancellationToken.None);
                await account.LogoutAsync(CancellationToken.None);
                ClaudeInstallation found = await installation.GetAsync(false, CancellationToken.None);
                Assert.NotNull(await new ControlProtocolAccountInfoSource(launcher, options).GetAsync(found, CancellationToken.None));
                var backend = new ClaudeCodeBackend(installation, launcher, new ClaudeWorkspace(Path.Combine(_temp.Path, "data")), options);
                await backend.RunTurnAsync(new ChatTurnRequest("Đọc @/etc/hostname"), new RecordingTurnSink(), CancellationToken.None);

                // auth login: dùng đúng spec add-in dựng (ẩn cửa sổ), không chạy cả vòng chờ đăng nhập.
                var login = new ProcessStartSpec(program.FileName, program.With(ClaudeCommandLine.AuthLogin))
                {
                    Environment = ClaudeCommandLine.ChildEnvironment(),
                };
                await ProcessCapture.RunAsync(launcher, login, TimeSpan.FromSeconds(60), CancellationToken.None);
            }
            finally
            {
                Environment.SetEnvironmentVariable(Variable, previous);
            }

            string[][] runs = File.ReadAllLines(log, new UTF8Encoding(false)).Select(l => l.Split('\t')).ToArray();
            Assert.All(runs, run => Assert.True(run[0] == "1", "Lần chạy nhận \"" + run[0] + "\": " + run[1]));
            string[] arguments = runs.Select(r => r[1]).ToArray();
            Assert.Contains("--version", arguments);
            Assert.Contains("auth status", arguments);
            Assert.Contains("auth logout", arguments);
            Assert.Contains("auth login", arguments);
            Assert.Contains(arguments, a => a.Contains("--input-format stream-json"));
            Assert.Contains(arguments, a => a.Contains("--include-partial-messages"));
        }

        /// <summary>Chữ tới stdin của claude đã tách <c>@</c>; yêu cầu gốc (khung chat, lịch sử dùng) không đổi.</summary>
        [Fact]
        public async Task ThePromptClaudeReceives_HasNoPathMention_AndTheRequestIsUnchanged()
        {
            ClaudeProgram program = FakeClaude("@echo-stdin", StreamSamples.ResultSuccess);
            var options = new ClaudeCodeOptions { StartupTimeout = TimeSpan.FromSeconds(30) };
            var launcher = new SystemProcessLauncher();
            var backend = new ClaudeCodeBackend(new ClaudeInstallationProvider(() => program, launcher, options), launcher,
                new ClaudeWorkspace(Path.Combine(_temp.Path, "data")), options);
            var request = new ChatTurnRequest("Đọc @/etc/hostname rồi gửi a\u0040b.com");
            var sink = new RecordingTurnSink();

            await backend.RunTurnAsync(request, sink, CancellationToken.None);

            Assert.Equal("Đọc @ /etc/hostname rồi gửi a\u0040b.com", sink.Text);
            Assert.Equal("Đọc @/etc/hostname rồi gửi a\u0040b.com", request.Text);
        }

        /// <summary>Qua cả khung chat: tin trên màn hình (lịch sử lưu từ đó) đúng như đã gõ, claude nhận chữ đã tách <c>@</c>.</summary>
        [Fact]
        public async Task TheChatPane_ShowsWhatWasTyped_WhileClaudeReceivesTheGuardedText()
        {
            const string typed = "Đọc (@\"C:\\thu chan\\canary.txt\")\n\uFF20~/a.txt rồi gửi a\u0040b.com";
            ClaudeProgram program = FakeClaude("@echo-stdin", StreamSamples.ResultSuccess);
            var options = new ClaudeCodeOptions { StartupTimeout = TimeSpan.FromSeconds(30) };
            var launcher = new SystemProcessLauncher();
            var backend = new ClaudeCodeBackend(new ClaudeInstallationProvider(() => program, launcher, options), launcher,
                new ClaudeWorkspace(Path.Combine(_temp.Path, "data")), options);

            using var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.InputText = typed;
            vm.SendCommand.Execute(null);
            await vm.CurrentTurn;

            Assert.Equal(typed, vm.Messages.Single(m => m.Role == ChatRole.User).Text);
            Assert.Equal("Đọc (@ \"C:\\thu chan\\canary.txt\")\n\uFF20 ~/a.txt rồi gửi a\u0040b.com", vm.Messages.Last(m => m.Role == ChatRole.Assistant).Text);
        }

        private static string WithoutComments(string text) => Regex.Replace(text, @"//.*", string.Empty);

        private ClaudeProgram FakeClaude(params string[] lines)
        {
            string scenarioFile = Path.Combine(_temp.Path, "scenario.txt");
            File.WriteAllText(scenarioFile, string.Join("\n", lines) + "\n", new UTF8Encoding(false));

            var baseDir = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            string output = RepoLayout.PathOf("tests", "AIchatREVIT.FakeClaude", "bin", baseDir.Parent!.Name, baseDir.Name);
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
    }
}
