using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.Agent
{
    /// <summary>
    /// Bước khép K3: mã phiên đưa vào <c>--resume</c> qua một quy tắc duy nhất (<see cref="ClaudeSessionId"/>), kiểm ở
    /// <see cref="ClaudeCodeBackend.RestoreConversation"/>, ở dòng lệnh (<see cref="ClaudeCommandLine.ForTurn"/>) và khi đọc file
    /// lịch sử (<c>ChatHistoryRecord.IsSessionId</c>). Trước K3, <c>RestoreConversation</c> nhận mọi chuỗi (bước test N7 ghi lại).
    /// </summary>
    public sealed class ClaudeSessionIdTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        public static IEnumerable<object[]> BadIds() => new[]
        {
            new object[] { "--settings={\"disableAllHooks\":false}" },
            new object[] { "-r" },
            new object[] { "--add-dir=C:\\" },
            new object[] { "phien 1 --add-dir C:\\" },
            new object[] { "phien\"1" },
            new object[] { "..\\..\\x" },
            new object[] { ".an" },
            new object[] { "phien\n1" },
            new object[] { "phiên-1" },
            new object[] { new string('a', ClaudeSessionId.MaxChars + 1) },
        };

        private ClaudeCodeBackend Backend(FakeLauncher launcher) =>
            new ClaudeCodeBackend(
                new FixedInstallation(new ClaudeVersion(2, 1, 340)),
                launcher,
                new ClaudeWorkspace(_temp.Path),
                new ClaudeCodeOptions
                {
                    McpServerName = "aichatrevit",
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

        [Theory]
        [MemberData(nameof(BadIds))]
        public async Task RestoreConversation_WithAStrangeId_StartsANewSession_AndNeverPassesIt(string id)
        {
            FakeLauncher launcher = Normal();
            ClaudeCodeBackend backend = Backend(launcher);
            backend.RestoreConversation("1d2c3b4a-5e6f-4000-8000-00000000abcd");
            backend.RestoreConversation(id);
            Assert.Null(backend.CurrentSessionId); // mã lạ như "Cuộc trò chuyện mới": không giữ mã cũ, không giữ mã lạ

            await Turn(backend, "tiếp tục");

            List<string> arguments = launcher.Last.Spec.Arguments.ToList();
            Assert.DoesNotContain("--resume", arguments);
            Assert.DoesNotContain(id, arguments);
        }

        [Theory]
        [InlineData("1d2c3b4a-5e6f-4000-8000-00000000abcd")]
        [InlineData("phien_1.2")]
        public void RestoreConversation_KeepsAUsualId(string id)
        {
            ClaudeCodeBackend backend = Backend(Normal());
            backend.RestoreConversation(id);
            Assert.Equal(id, backend.CurrentSessionId);
        }

        [Theory]
        [MemberData(nameof(BadIds))]
        public void CommandLine_DropsAStrangeResumeId(string id)
        {
            List<string> args = ClaudeCommandLine.ForTurn("rules.md", null, "aichatrevit", id).ToList();
            Assert.DoesNotContain("--resume", args);
            Assert.DoesNotContain(id, args);
            Assert.Equal(ClaudeCommandLine.ForTurn("rules.md", null, "aichatrevit", null), args);
        }

        [Fact]
        public void HistoryFile_AndBackend_UseTheSameRule()
        {
            var samples = new List<string?>
            {
                null, string.Empty, " ", "a", "-", ".", "_a", "a-b", "a.b", "A9", "phien_1.2", "1d2c3b4a-5e6f-4000-8000-00000000abcd",
                new string('a', ClaudeSessionId.MaxChars), new string('a', ClaudeSessionId.MaxChars + 1), "a b", "a/b", "a\\b", "a=b",
                "ä", "a\u200Bb", "a\0", "--x",
            };
            samples.AddRange(BadIds().Select(row => (string)row[0]));
            foreach (string? sample in samples)
            {
                Assert.Equal(ClaudeSessionId.IsValid(sample), ChatHistoryRecord.IsSessionId(sample));
            }

            Assert.Equal(ClaudeSessionId.MaxChars, ChatHistoryRecord.MaxSessionIdChars);
        }

        [Fact]
        public void Static_TheSessionIdRuleLivesInOnePlace()
        {
            // Ba chỗ dùng gọi cùng một hàm; không chỗ nào tự viết luật ký tự thứ hai (hai luật lệch nhau thì một chỗ lọt mã lạ).
            string backend = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Agent", "ClaudeCode", "ClaudeCodeBackend.cs"));
            string commandLine = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Agent", "ClaudeCode", "ClaudeCommandLine.cs"));
            string record = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "History", "ChatHistoryRecord.cs"));
            Assert.Contains("ClaudeSessionId.IsValid(sessionId)", backend);
            Assert.Contains("ClaudeSessionId.IsValid(resumeSessionId)", commandLine);
            Assert.Contains("internal static bool IsSessionId(string? value) => AIchatREVIT.Agent.ClaudeSessionId.IsValid(value);", record);
            foreach (string source in new[] { backend, commandLine, record })
            {
                Assert.DoesNotContain("c == '_'", source);
            }
        }
    }
}
