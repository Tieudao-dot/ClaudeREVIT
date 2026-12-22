using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Agent.Processes;
using AIchatREVIT.Tests.Device;
using Xunit;

namespace AIchatREVIT.Tests.Agent
{
    /// <summary>Lệnh dọn bản ghi Claude Code tự giữ: đúng một thư mục của add-in, không bao giờ mọi dự án, mọi trục trặc là "chưa xoá".</summary>
    public sealed class ClaudeLocalDataCleanerTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        private ClaudeWorkspace Workspace() => new ClaudeWorkspace(Path.Combine(_temp.Path, "AIchatREVIT"));

        private static FakeLauncher Exits(int code, string output = "") => new FakeLauncher(p =>
        {
            if (output.Length > 0)
            {
                p.WriteLine(output);
            }

            p.Exit(code);
        });

        private ClaudeLocalDataCleaner Cleaner(FakeLauncher launcher, IClaudeInstallationProvider? installation = null, ClaudeWorkspace? workspace = null,
            TimeSpan? timeout = null) =>
            new ClaudeLocalDataCleaner(installation ?? new FixedInstallation(ClaudeCodeLimits.PurgeMinimumVersion), launcher, workspace ?? Workspace(), timeout);

        private static Task<LocalDataCleanup> Run(ClaudeLocalDataCleaner cleaner) => cleaner.CleanAsync(CancellationToken.None);

        [Fact]
        public async Task RunsPurge_ForTheWorkFolderOnly_WithANewlyCheckedVersion()
        {
            FakeLauncher launcher = Exits(0);
            var installation = new FixedInstallation(ClaudeCodeLimits.PurgeMinimumVersion);
            ClaudeWorkspace workspace = Workspace();

            Assert.Equal(LocalDataCleanup.Cleaned, await Run(Cleaner(launcher, installation, workspace)));

            ProcessStartSpec spec = Assert.Single(launcher.Started).Spec;
            Assert.Equal(new[] { "purge", "-y", workspace.WorkDirectory }, spec.Arguments);
            Assert.True(spec.KillTreeOnClose);
            Assert.False(spec.Interactive);
            Assert.Equal(1, installation.Refreshes);
        }

        [Theory]
        [InlineData(0, "", LocalDataCleanup.Cleaned)]
        [InlineData(1, "No Claude Code project data found for C:\\x\\AIchatREVIT\\claude-work", LocalDataCleanup.Cleaned)]
        [InlineData(1, "Couldn't delete x\nNo Claude Code project data found for C:\\x", LocalDataCleanup.Failed)]
        [InlineData(1, "", LocalDataCleanup.Failed)]
        [InlineData(1, "error: unknown option '-y'", LocalDataCleanup.Failed)]
        [InlineData(2, "No Claude Code project data found for C:\\x", LocalDataCleanup.Failed)]
        public async Task ReadsTheResult(int exit, string output, LocalDataCleanup expected)
        {
            Assert.Equal(expected, await Run(Cleaner(Exits(exit, output))));
        }

        [Theory]
        [InlineData(2, 1, 248)]
        [InlineData(2, 1, 340)]
        [InlineData(2, 1, 352)]
        public async Task AnOlderClaudeCode_IsNeverAskedToPurge(int major, int minor, int patch)
        {
            FakeLauncher launcher = Exits(0);

            Assert.Equal(LocalDataCleanup.ClaudeTooOld, await Run(Cleaner(launcher, new FixedInstallation(new ClaudeVersion(major, minor, patch)))));
            Assert.Empty(launcher.Started);
        }

        [Theory]
        [InlineData("2.1.100 (Claude Code)", LocalDataCleanup.ClaudeTooOld)]
        [InlineData("khong phai phien ban", LocalDataCleanup.Failed)]
        public async Task TheRealVersionCheck_DecidesBeforeAnythingElseRuns(string versionOutput, LocalDataCleanup expected)
        {
            FakeLauncher launcher = Exits(0, versionOutput);
            var installation = new ClaudeInstallationProvider(() => new ClaudeProgram("claude"), launcher, new ClaudeCodeOptions());

            Assert.Equal(expected, await Run(Cleaner(launcher, installation)));
            Assert.All(launcher.Started, p => Assert.Equal(new[] { "--version" }, p.Spec.Arguments));
        }

        [Theory]
        [InlineData("2.1.353 (Claude Code)", 0, LocalDataCleanup.Cleaned, true)]
        [InlineData("2.2.0 (Claude Code)", 0, LocalDataCleanup.Cleaned, true)]
        [InlineData("9.0.1 (Claude Code)", 0, LocalDataCleanup.Cleaned, true)]
        [InlineData("2.1.353-beta (Claude Code)", 0, LocalDataCleanup.Failed, false)]
        [InlineData("2.1.360+build.5 (Claude Code)", 0, LocalDataCleanup.Failed, false)]
        [InlineData("2.1.353.1 (Claude Code)", 0, LocalDataCleanup.Failed, false)]
        [InlineData("2.1.355 (Claude Code)", 1, LocalDataCleanup.Failed, false)]
        [InlineData("2.1.353", 0, LocalDataCleanup.Failed, false)]
        [InlineData("v2.1.353 (Claude Code)", 0, LocalDataCleanup.Failed, false)]
        [InlineData("", 0, LocalDataCleanup.Failed, false)]
        public async Task OnlyAClearlyNewEnoughReleaseVersion_IsAskedToPurge(string versionOutput, int versionExit, LocalDataCleanup expected, bool purges)
        {
            var launcher = new FakeLauncher(p =>
            {
                bool version = p.Spec.Arguments.Contains("--version");
                if (version && versionOutput.Length > 0)
                {
                    p.WriteLine(versionOutput);
                }

                p.Exit(version ? versionExit : 0);
            });
            var installation = new ClaudeInstallationProvider(() => new ClaudeProgram("claude"), launcher, new ClaudeCodeOptions());

            Assert.Equal(expected, await Run(Cleaner(launcher, installation)));
            Assert.Equal(purges, launcher.Started.Any(p => p.Spec.Arguments.Contains("purge")));
        }

        [Fact]
        public async Task WhenTheVersionCommandHangs_NothingIsPurged()
        {
            var launcher = new FakeLauncher(_ => { });
            var installation = new ClaudeInstallationProvider(() => new ClaudeProgram("claude"), launcher,
                new ClaudeCodeOptions { CommandTimeout = TimeSpan.FromMilliseconds(200) });

            Assert.Equal(LocalDataCleanup.Failed, await Run(Cleaner(launcher, installation)));
            Assert.All(launcher.Started, p => Assert.Equal(new[] { "--version" }, p.Spec.Arguments));
        }

        /// <summary>Đã chạy lượt nào mà lệnh dọn lại bảo "không có gì" thì đường dẫn không khớp: không được nói đã xoá.</summary>
        [Fact]
        public async Task NothingFound_AfterATurnRan_IsNotTakenAsCleaned_UntilAPurgeReallyDeletes()
        {
            ClaudeWorkspace workspace = Workspace();
            int exit = 1;
            var launcher = new FakeLauncher(p =>
            {
                if (p.Spec.Arguments.Contains("purge"))
                {
                    if (exit == 1)
                    {
                        p.WriteLine("No Claude Code project data found for x");
                    }

                    p.Exit(exit);
                    return;
                }

                Task.Run(() =>
                {
                    p.WriteLine(StreamSamples.Init);
                    p.WriteLine(StreamSamples.ResultSuccess);
                    p.Exit(0);
                });
            });
            var installation = new FixedInstallation(ClaudeCodeLimits.PurgeMinimumVersion);
            var backend = new ClaudeCodeBackend(installation, launcher, workspace, new ClaudeCodeOptions());
            ClaudeLocalDataCleaner cleaner = Cleaner(launcher, installation, workspace);

            Assert.Equal(LocalDataCleanup.Cleaned, await Run(cleaner)); // chưa chạy lượt nào

            await backend.RunTurnAsync(new ChatTurnRequest("x"), new RecordingTurnSink(), CancellationToken.None);
            Assert.Equal(LocalDataCleanup.Failed, await Run(cleaner));
            Assert.Equal(LocalDataCleanup.Failed, await Run(cleaner));

            exit = 0;
            Assert.Equal(LocalDataCleanup.Cleaned, await Run(cleaner));
            exit = 1;
            Assert.Equal(LocalDataCleanup.Cleaned, await Run(cleaner)); // bấm lần hai, không có lượt mới

            await backend.RunTurnAsync(new ChatTurnRequest("y"), new RecordingTurnSink(), CancellationToken.None);
            Assert.Equal(LocalDataCleanup.Failed, await Run(cleaner));
        }

        [Fact]
        public async Task NoClaudeCode_OrCannotStart_IsNotCleaned_AndNeverThrows()
        {
            Assert.Equal(LocalDataCleanup.Failed, await Run(Cleaner(Exits(0), new FixedInstallation("chua cai"))));
            FakeLauncher broken = Exits(0);
            broken.StartError = new InvalidOperationException("khong chay duoc");
            Assert.Equal(LocalDataCleanup.Failed, await Run(Cleaner(broken)));
        }

        [Fact]
        public async Task ItIsKilled_WhenItDoesNotFinishInTime()
        {
            var launcher = new FakeLauncher(_ => { });

            Assert.Equal(LocalDataCleanup.Failed, await Run(Cleaner(launcher, timeout: TimeSpan.FromMilliseconds(200))));
            Assert.True(Assert.Single(launcher.Started).KillCount > 0);
        }

        [Theory]
        [InlineData("khac", null)]
        [InlineData("AIchatREVIT", "claude-work")]
        [InlineData("AIchatREVIT", "data")]
        public async Task AnythingButTheAddinsOwnUnlinkedFolder_IsNeverPurged(string dataName, string? linked)
        {
            string data = Path.Combine(_temp.Path, dataName);
            string elsewhere = Path.Combine(_temp.Path, "du-an-khac");
            Directory.CreateDirectory(elsewhere);
            if (linked == "claude-work")
            {
                Directory.CreateDirectory(data);
                AdminSkillLinks.MakeDirectoryLink(Path.Combine(data, "claude-work"), elsewhere);
            }
            else if (linked == "data")
            {
                AdminSkillLinks.MakeDirectoryLink(data, elsewhere);
            }

            FakeLauncher launcher = Exits(0);

            Assert.Equal(LocalDataCleanup.Failed, await Run(Cleaner(launcher, workspace: new ClaudeWorkspace(data))));
            Assert.Empty(launcher.Started);
        }

        [Theory]
        [InlineData("")]
        [InlineData("AIchatREVIT")]
        public async Task ARelativeDataFolder_IsNeverPurged(string data)
        {
            FakeLauncher launcher = Exits(0);
            if (data.Length == 0)
            {
                Assert.False(ClaudeLocalDataCleaner.IsAddinWorkDirectory(data, data));
                return;
            }

            Assert.Equal(LocalDataCleanup.Failed, await Run(Cleaner(launcher, workspace: new ClaudeWorkspace(data))));
            Assert.Empty(launcher.Started);
        }

        [Theory]
        [InlineData("x")]
        [InlineData("..")]
        public void APathWithDotSegments_IsRefused(string segment)
        {
            string data = Path.Combine(_temp.Path, "AIchatREVIT");
            string odd = Path.Combine(_temp.Path, segment, "AIchatREVIT");

            Assert.True(ClaudeLocalDataCleaner.IsAddinWorkDirectory(data, Path.Combine(data, "claude-work")));
            Assert.Equal(segment != "..", ClaudeLocalDataCleaner.IsAddinWorkDirectory(odd, Path.Combine(odd, "claude-work")));
        }

        [Fact]
        public void OnlyOnePlaceInTheSource_BuildsPurgeArguments_AndNeverForEveryProject()
        {
            List<string> files = Directory.GetFiles(Path.Combine(RepoLayout.Root, "src"), "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar))
                .ToList();
            var builders = files.Where(f => Regex.IsMatch(File.ReadAllText(f), "\"purge\"|\"purge |claude purge\"")).Select(Path.GetFileName).ToList();

            Assert.Equal(new[] { "ClaudeLocalDataCleaner.cs" }, builders);
            Assert.DoesNotContain("--all", File.ReadAllText(files.Single(f => Path.GetFileName(f) == "ClaudeLocalDataCleaner.cs")));
        }

        [Fact]
        public async Task ThroughARealProcess_WithTheFakeClaude()
        {
            string record = Path.Combine(_temp.Path, "purge-args.txt");
            string scenario = Path.Combine(_temp.Path, "kich-ban.txt");
            File.WriteAllLines(scenario, new[]
            {
                "@version-output " + ClaudeCodeLimits.PurgeMinimumVersion + " (Claude Code)",
                "@purge-record " + record,
                "@purge-output No Claude Code project data found for x",
                "@purge-exit 1",
            });
            ClaudeProgram program = RealProcessTests.FakeClaude(scenario);
            var launcher = new SystemProcessLauncher();
            var installation = new ClaudeInstallationProvider(() => program, launcher, new ClaudeCodeOptions());
            ClaudeWorkspace workspace = Workspace();

            Assert.Equal(LocalDataCleanup.Cleaned, await Run(new ClaudeLocalDataCleaner(installation, launcher, workspace)));

            Assert.Equal(new[] { "purge", "-y", workspace.WorkDirectory }, File.ReadAllLines(record));
        }
    }
}
