using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Agent
{
    /// <summary>
    /// Nối lại phiên Claude Code từ lịch sử đã lưu (đợt N7): <see cref="ClaudeCodeBackend.RestoreConversation"/> đặt đúng mã cho
    /// <c>--resume</c>; <see cref="ClaudeCodeBackend.ResumeCode"/> đổi khi quy tắc gửi Claude đổi; lượt cũ kết thúc muộn không ghi đè.
    /// </summary>
    public sealed class ClaudeCodeBackendResumeTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        private ClaudeCodeBackend Backend(FakeLauncher launcher, string? rules = null, string server = "aichatrevit") =>
            new ClaudeCodeBackend(
                new FixedInstallation(new ClaudeVersion(2, 1, 340)),
                launcher,
                rules == null ? new ClaudeWorkspace(_temp.Path) : new ClaudeWorkspace(_temp.Path, rules),
                new ClaudeCodeOptions
                {
                    McpServerName = server,
                    StartupTimeout = TimeSpan.FromSeconds(10),
                    TextFlushInterval = TimeSpan.FromMilliseconds(40),
                    ExitAfterResultGrace = TimeSpan.FromSeconds(3),
                    WatchInterval = TimeSpan.FromMilliseconds(20),
                });

        private static FakeLauncher Normal() => new FakeLauncher(p => Task.Run(() =>
        {
            p.WriteLine(StreamSamples.Init);
            p.WriteLine(StreamSamples.AssistantText);
            p.WriteLine(StreamSamples.ResultSuccess);
            p.Exit(0);
        }));

        private static async Task Turn(ClaudeCodeBackend backend, string text)
        {
            Task turn = backend.RunTurnAsync(new ChatTurnRequest(text), new RecordingTurnSink(), CancellationToken.None);
            Assert.Same(turn, await Task.WhenAny(turn, Task.Delay(TimeSpan.FromSeconds(20))));
            await turn;
        }

        [Fact]
        public async Task RestoredSession_IsResumedWithExactlyThatId()
        {
            FakeLauncher launcher = Normal();
            ClaudeCodeBackend backend = Backend(launcher);
            backend.RestoreConversation("1d2c3b4a-5e6f-4000-8000-00000000abcd");
            Assert.Equal("1d2c3b4a-5e6f-4000-8000-00000000abcd", backend.CurrentSessionId);

            await Turn(backend, "tiếp tục");

            List<string> arguments = launcher.Last.Spec.Arguments.ToList();
            Assert.Equal("1d2c3b4a-5e6f-4000-8000-00000000abcd", arguments[arguments.IndexOf("--resume") + 1]);
            Assert.Single(arguments, a => a == "--resume");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task RestoringNothing_StartsANewSession(string? id)
        {
            FakeLauncher launcher = Normal();
            ClaudeCodeBackend backend = Backend(launcher);
            await Turn(backend, "1");
            backend.RestoreConversation(id);
            Assert.Null(backend.CurrentSessionId);

            await Turn(backend, "2");
            Assert.DoesNotContain("--resume", launcher.Last.Spec.Arguments);
        }

        [Fact]
        public void ResumeCode_IsStable_AndChangesWithTheRulesOrServerName()
        {
            string code = Backend(Normal()).ResumeCode;
            Assert.Matches("^[0-9a-f]{16}$", code);
            Assert.Equal(code, Backend(Normal()).ResumeCode);
            Assert.Equal(code, Backend(Normal(), RevitRules.Text).ResumeCode);
            Assert.NotEqual(code, Backend(Normal(), RevitRules.Text + "\nThêm một quy tắc.").ResumeCode);
            Assert.NotEqual(code, Backend(Normal(), server: "khac").ResumeCode);
        }

        [Fact]
        public async Task LateSessionFromAnOldTurn_DoesNotOverwriteARestoredSession()
        {
            // Lượt của file A bị Dừng, khung chat chuyển sang file B (mã phiên B được đặt); dòng init của lượt A tới muộn không được
            // ghi đè mã phiên của B.
            var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var started = new TaskCompletionSource<FakeChildProcess>(TaskCreationOptions.RunContinuationsAsynchronously);
            var launcher = new FakeLauncher(p =>
            {
                started.TrySetResult(p);
                Task.Run(async () =>
                {
                    await release.Task.ConfigureAwait(false);
                    p.WriteLine(StreamSamples.Init);
                    p.WriteLine(StreamSamples.ResultSuccess);
                    p.Exit(0);
                });
            });
            ClaudeCodeBackend backend = Backend(launcher);
            Task turn = backend.RunTurnAsync(new ChatTurnRequest("A"), new RecordingTurnSink(), CancellationToken.None);
            await started.Task;

            backend.RestoreConversation("phien-cua-file-b");
            release.SetResult(true);
            Assert.Same(turn, await Task.WhenAny(turn, Task.Delay(TimeSpan.FromSeconds(20))));

            Assert.Equal("phien-cua-file-b", backend.CurrentSessionId);
        }
    }
}
