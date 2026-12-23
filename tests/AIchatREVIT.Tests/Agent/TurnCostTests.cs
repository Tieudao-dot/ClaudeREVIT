using System;
using System.Collections.Generic;
using System.Globalization;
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
    /// <summary>Dòng "ước tính … USD" chỉ hiện khi chắc là tiền của riêng lượt (chủ dự án chốt 23/12/2026).</summary>
    public sealed class TurnCostTests : IDisposable
    {
        private const string S = "sess-1";
        private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(60);
        private static readonly ClaudeVersion New = new ClaudeVersion(2, 1, 277);
        private static readonly ClaudeVersion Old = new ClaudeVersion(2, 1, 276);
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        [Fact]
        public void Rule()
        {
            var baseline = new CostBaseline(S, 0.01, New);
            Assert.Equal(0.03, TurnCost.Own(0.03, null, false, null, S, null));
            Assert.Equal(0.03, TurnCost.Own(0.03, S, false, Old, S, null));
            Assert.Equal(0.02, TurnCost.Own(0.03, S, false, New, S, baseline)!.Value, 10);
            Assert.Null(TurnCost.Own(0.03, S, false, New, S, null)); // add-in mở lại, lượt trước hỏng
            Assert.Null(TurnCost.Own(0.03, S, true, Old, S, baseline)); // fork
            Assert.Null(TurnCost.Own(0.03, S, false, null, S, baseline)); // không biết phiên bản
            Assert.Null(TurnCost.Own(0.03, S, false, New, "sess-2", baseline)); // mã phiên đổi
            Assert.Null(TurnCost.Own(0.03, "sess-2", false, New, "sess-2", baseline));
            Assert.Null(TurnCost.Own(0.005, S, false, New, S, baseline)); // hiệu âm
            Assert.Null(TurnCost.Own(0.03, S, false, New, S, new CostBaseline(S, 0.01, Old))); // bản cũ không lưu tổng
            Assert.Null(TurnCost.Own(double.NaN, null, false, New, S, null));
            Assert.Null(TurnCost.Own(double.PositiveInfinity, S, false, New, S, baseline));
            Assert.Null(TurnCost.Own(-1, null, false, New, S, null));
            Assert.Null(TurnCost.Own(null, null, false, New, S, null));
        }

        /// <summary>Một lượt giả: tổng tiền, cách kết thúc.</summary>
        private sealed class Turn
        {
            public string? Total = "0.01";
            public string? Version = "2.1.340";
            public string Session = S;
            public int Exit;
            public bool Stop;
            public bool Error;
            public bool NoResult;
            public bool Hang;
            public bool Image;
        }

        private readonly Queue<Turn> _turns = new Queue<Turn>();
        private ClaudeCodeBackend? _backend;
        private FakeLauncher? _launcher;

        private ClaudeCodeBackend Backend()
        {
            if (_backend != null)
            {
                return _backend;
            }

            _launcher = new FakeLauncher(p =>
            {
                Turn t = _turns.Dequeue();
                Task.Run(() =>
                {
                    if (t.Version != null)
                    {
                        p.WriteLine("{\"type\":\"system\",\"subtype\":\"init\",\"claude_code_version\":\"" + t.Version + "\",\"session_id\":\"" + t.Session + "\"}");
                    }

                    if (t.Stop)
                    {
                        p.WriteLine("{\"type\":\"stream_event\",\"event\":{\"type\":\"content_block_delta\",\"delta\":{\"type\":\"text_delta\",\"text\":\"đang\"}},\"session_id\":\"" + t.Session + "\"}");
                        return;
                    }

                    if (!t.NoResult)
                    {
                        p.WriteLine("{\"type\":\"result\",\"subtype\":\"" + (t.Error ? "error_during_execution" : "success") + "\",\"is_error\":" + (t.Error ? "true" : "false")
                            + ",\"result\":\"ok\",\"session_id\":\"" + t.Session + "\",\"total_cost_usd\":" + (t.Total ?? "null") + "}");
                    }

                    if (!t.Hang)
                    {
                        p.Exit(t.Exit);
                    }
                });
            });
            var options = new ClaudeCodeOptions { ExitAfterResultGrace = TimeSpan.FromMilliseconds(200), WatchInterval = TimeSpan.FromMilliseconds(20) };
            return _backend = new ClaudeCodeBackend(new FixedInstallation(new ClaudeVersion(2, 1, 340)), _launcher, new ClaudeWorkspace(_temp.Path), options);
        }

        /// <returns>Phần "… USD" của dòng xong lượt, hoặc null nếu dòng không có tiền; "hỏng" nếu lượt không xong.</returns>
        private async Task<string?> Send(Turn t)
        {
            _turns.Enqueue(t);
            ClaudeCodeBackend backend = Backend();
            var sink = new RecordingTurnSink();
            var request = new ChatTurnRequest("vẽ");
            if (t.Image)
            {
                request.Attachments = new[] { TurnAttachment.Image("a.png", new byte[] { 1, 2, 3 }, "image/png") };
            }

            using var stop = new CancellationTokenSource();
            Task turn = backend.RunTurnAsync(request, sink, stop.Token);
            if (t.Stop)
            {
                await Until(() => sink.Text.Length > 0 || turn.IsCompleted);
                stop.Cancel();
            }

            Assert.Same(turn, await Task.WhenAny(turn, Task.Delay(TestTimeout)));
            if (turn.IsFaulted || turn.IsCanceled)
            {
                return "hỏng";
            }

            string line = Assert.Single(sink.Events, e => e.Contains("xong sau"));
            int at = line.IndexOf("ước tính ", StringComparison.Ordinal);
            if (at < 0)
            {
                Assert.DoesNotContain("USD", line);
                return null;
            }

            return line.Substring(at + 9, line.IndexOf(" USD", StringComparison.Ordinal) - at - 9);
        }

        private static async Task Until(Func<bool> condition)
        {
            for (int i = 0; i < 2000 && !condition(); i++)
            {
                await Task.Delay(10);
            }

            Assert.True(condition());
        }

        [Fact]
        public async Task NewVersion_ThreeTurns_ShowEachTurnsOwnCost()
        {
            Assert.Equal("0,0100", await Send(new Turn { Total = "0.01" }));
            Assert.Equal("0,0200", await Send(new Turn { Total = "0.03" }));
            Assert.Equal("0,0300", await Send(new Turn { Total = "0.06" }));
            Assert.Contains("--resume", _launcher!.Last.Spec.Arguments);
        }

        [Fact]
        public async Task OldVersion_ShowsTheNumberAsReceived()
        {
            Assert.Equal("0,0100", await Send(new Turn { Version = "2.1.270", Total = "0.01" }));
            Assert.Equal("0,0200", await Send(new Turn { Version = "2.1.270", Total = "0.02" }));
        }

        /// <summary>Claude Code cập nhật hay hạ bản giữa hai lượt: không bao giờ trừ với tổng của bản không lưu tổng.</summary>
        [Fact]
        public async Task VersionChangingBetweenTurns_NeverShowsACumulativeNumber()
        {
            await Send(new Turn { Version = "2.1.270", Total = "0.01" });
            Assert.Null(await Send(new Turn { Total = "0.03" })); // vừa lên bản cộng dồn
            Assert.Equal("0,0100", await Send(new Turn { Total = "0.04" }));
            Assert.Equal("0,0200", await Send(new Turn { Version = "2.1.270", Total = "0.02" })); // hạ bản: số của riêng lượt
            Assert.Null(await Send(new Turn { Total = "0.07" }));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("2.1.340-beta.1")]
        [InlineData("mới")]
        public async Task UnknownVersion_OnAResumedTurn_HidesTheMoney(string? version)
        {
            Assert.Equal("0,0100", await Send(new Turn { Version = version }));
            Assert.Null(await Send(new Turn { Version = version, Total = "0.03" }));
        }

        [Fact]
        public async Task AfterRestartingTheAddin_FirstTurnIsHidden_ThenShownAgain()
        {
            Backend().RestoreConversation(S);
            Assert.Null(await Send(new Turn { Total = "0.50" }));
            Assert.Equal("0,0200", await Send(new Turn { Total = "0.52" }));
        }

        [Theory]
        [InlineData("stop")]
        [InlineData("error")]
        [InlineData("noResult")]
        public async Task AfterAFailedTurn_TheNextOneIsHidden_ThenShownAgain(string how)
        {
            await Send(new Turn { Total = "0.01" });
            var broken = new Turn { Total = "0.02", Stop = how == "stop", Error = how == "error", NoResult = how == "noResult", Exit = how == "stop" ? 0 : 1 };
            Assert.Equal("hỏng", await Send(broken));
            Assert.Null(await Send(new Turn { Total = "0.04" }));
            Assert.Equal("0,0100", await Send(new Turn { Total = "0.05" }));
        }

        /// <summary>Có kết quả nhưng Claude Code không thoát sạch: tổng có thể chưa được lưu.</summary>
        [Theory]
        [InlineData("killed")]
        [InlineData("exitCode")]
        public async Task AfterATurnThatDidNotExitCleanly_TheNextOneIsHidden(string how)
        {
            await Send(new Turn { Total = "0.01" });
            Assert.Equal("0,0100", await Send(new Turn { Total = "0.02", Hang = how == "killed", Exit = how == "exitCode" ? 1 : 0 }));
            Assert.Null(await Send(new Turn { Total = "0.04" }));
        }

        [Fact]
        public async Task SessionChange_NegativeDifference_AndNewConversation()
        {
            await Send(new Turn { Total = "0.05" });
            Assert.Null(await Send(new Turn { Total = "0.04" })); // tổng nhỏ đi
            Assert.Null(await Send(new Turn { Total = "0.06", Session = "sess-2" })); // mã phiên đổi
            Assert.Equal("0,0100", await Send(new Turn { Total = "0.07", Session = "sess-2" }));
            Backend().ResetConversation();
            Assert.Equal("0,0200", await Send(new Turn { Total = "0.02", Session = "sess-3" }));
            Backend().RestoreConversation("sess-3"); // đổi file rồi quay lại
            Assert.Null(await Send(new Turn { Total = "0.03", Session = "sess-3" }));
        }

        [Fact]
        public async Task ImageTurns_WithoutResume_Show_ForkedOnes_Hide()
        {
            Assert.Equal("0,0100", await Send(new Turn { Image = true, Total = "0.01" }));
            Assert.DoesNotContain("--fork-session", _launcher!.Last.Spec.Arguments);
            Assert.Null(await Send(new Turn { Image = true, Total = "0.03", Session = "fork-1" }));
            Assert.Contains("--fork-session", _launcher.Last.Spec.Arguments);
            Assert.Contains("--input-format", _launcher.Last.Spec.Arguments);
            Assert.Null(await Send(new Turn { Total = "0.04", Session = "fork-1" })); // lượt fork không để lại tổng
            Assert.Equal("0,0100", await Send(new Turn { Total = "0.05", Session = "fork-1" }));
        }

        /// <summary>Hai kiểu Claude Code giả qua tiến trình thật (FakeClaude <c>@turn-cost</c>): cả hai hiện tiền của riêng lượt 2.</summary>
        [Theory]
        [InlineData("per-turn")]
        [InlineData("cumulative")]
        public async Task RealProcess_BothBehaviours_ShowTheTurnsOwnCost(string mode)
        {
            var baseDir = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            string output = RepoLayout.PathOf("tests", "AIchatREVIT.FakeClaude", "bin", baseDir.Parent!.Name, baseDir.Name);
            string exe = Path.Combine(output, "AIchatREVIT.FakeClaude.exe");
            string dll = Path.Combine(output, "AIchatREVIT.FakeClaude.dll");
            string scenarioFile = Path.Combine(_temp.Path, "cost-scenario.txt");
            var scenario = new[] { "--scenario", scenarioFile };
            ClaudeProgram program = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && File.Exists(exe)
                ? new ClaudeProgram(exe, scenario)
                : new ClaudeProgram("dotnet", new[] { dll }.Concat(scenario).ToArray());
            var options = new ClaudeCodeOptions { StartupTimeout = TimeSpan.FromSeconds(30) };
            var launcher = new SystemProcessLauncher();
            var backend = new ClaudeCodeBackend(new ClaudeInstallationProvider(() => program, launcher, options), launcher, new ClaudeWorkspace(_temp.Path), options);
            string state = Path.Combine(_temp.Path, "cost.txt");

            foreach ((string cost, string shown) in new[] { ("0.0100", "0,0100"), ("0.0200", "0,0200"), ("0.0300", "0,0300") })
            {
                File.WriteAllText(scenarioFile, "@turn-cost " + mode + " " + cost + " " + state + "\n", new UTF8Encoding(false));
                var sink = new RecordingTurnSink();
                await backend.RunTurnAsync(new ChatTurnRequest("vẽ"), sink, CancellationToken.None);
                Assert.Contains(sink.Events, e => e.Contains(shown + " USD"));
            }
        }
    }
}
