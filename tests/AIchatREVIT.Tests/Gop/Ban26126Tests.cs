using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Chat;
using AIchatREVIT.Tests.Chat.History;
using AIchatREVIT.Tests.Projects;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tests.Tools.M0;
using AIchatREVIT.Tests.Tools.M2;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Gop
{
    /// <summary>
    /// Bản thử 26.12.6: chỗ giao nhau giữa các nhánh gộp. Khe tráo file (nạp family, xuất file) với cổng an toàn, xem trước,
    /// run_steps; số đo độ dài và dòng USD với cuộc mới, cuộc mở lại, xoá lịch sử, mở lại Revit; thứ tự tắt add-in.
    /// Cổng MCP khi tắt / dựng lại đã có ở <c>McpPortInheritanceTests</c>.
    /// </summary>
    public sealed class Ban26126Tests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();
        private readonly ProjectIdentity _file = Docs.File("doc:1", @"C:\Du an\Nha A.rvt");

        public void Dispose() => _temp.Dispose();

        // ---- Khe tráo với cổng an toàn ----

        /// <summary>Cổng làm một việc trong lúc "thẻ đang mở" rồi đồng ý.</summary>
        private sealed class MeanwhileGate : ISafetyGate
        {
            public Action Meanwhile = () => { };
            public int Asked;

            public SafetyDecision Review(WriteIntent intent)
            {
                Asked++;
                Meanwhile();
                return SafetyDecision.Allow;
            }
        }

        private sealed class GatedRevit : IDisposable
        {
            private readonly ToolHarness _h = new ToolHarness();
            private readonly ToolService _service;

            public GatedRevit(ISafetyGate gate) => _service = new ToolService(_h.Dispatcher, gate, log: _h.Log);

            public FakeRevit Revit => _h.Revit;

            public AIchatREVIT.Mcp.McpToolResult Call(string tool, string arguments) =>
                _service.CallToolAsync(tool, JsonParser.Parse(arguments), CancellationToken.None).GetAwaiter().GetResult();

            public void Dispose() => _h.Dispose();
        }

        private static string Load(string name) => "{\"library\":\"Metric Library\",\"rfa\":\"Furniture/" + name + ".rfa\"}";

        /// <summary>
        /// Khách đang đọc thẻ "Nạp family" thì file bị tráo thành lối tắt ra ngoài thư viện: khách đồng ý vẫn không nạp gì, và lượt
        /// nạp hụt không bị tính vào số lần nạp của tin nhắn.
        /// </summary>
        [Fact]
        public void FamilySwappedWhileTheCardIsOpen_IsRefused_AndTheLoadIsNotCounted()
        {
            var gate = new MeanwhileGate();
            using var h = new GatedRevit(gate);
            using var lib = new M5Library();
            using var outside = new M0TempFolder();
            lib.On(h.Revit);
            string desk = lib.Add("Furniture/M_Desk.rfa", types: "Trong");
            string secret = Path.Combine(outside.Path, "M_Desk.rfa");
            File.WriteAllText(secret, "format=2024\ncategory=Furniture\nplacement=one_level\ntypes=BIMAT\n");
            string probe = Path.Combine(outside.Path, "thu");
            if (!ProjectSandbox.TryLinkFile(probe, secret)) return; // máy không cho tạo lối tắt file
            var names = Enumerable.Range(0, ToolLimits.MaxFamilyLoadsPerTurn).Select(i => "F" + i).ToList();
            foreach (string name in names.Append("M_Desk"))
            {
                if (name != "M_Desk") lib.Add("Furniture/" + name + ".rfa");
                h.Revit.FamilyLibrary.Remember("Metric Library", "Furniture/" + name + ".rfa");
            }

            gate.Meanwhile = () =>
            {
                File.Delete(desk);
                Assert.True(ProjectSandbox.TryLinkFile(desk, secret));
            };
            var refused = h.Call("load_family", Load("M_Desk"));

            Assert.True(refused.IsError, refused.Text);
            Assert.Equal(1, gate.Asked);
            Assert.DoesNotContain("BIMAT", refused.Text);
            Assert.Empty(h.Revit.Committed);

            gate.Meanwhile = () => { };
            foreach (string name in names)
            {
                var ok = h.Call("load_family", Load(name));
                Assert.False(ok.IsError, ok.Text);
            }
        }

        /// <summary>Khách đang đọc thẻ xuất thì thư mục dự án bị tráo thành lối tắt: đồng ý vẫn không ghi gì ra ngoài.</summary>
        [Theory]
        [InlineData("export_sheets", "{\"format\":\"pdf\",\"sheets\":[\"A101\"]}")]
        [InlineData("export_sheets", "{\"format\":\"dwg\",\"sheets\":[\"A101\"]}")]
        [InlineData("export_ifc", "{}")]
        public void ExportFolderSwappedWhileTheCardIsOpen_WritesNothingOutside(string tool, string arguments)
        {
            var gate = new MeanwhileGate();
            using var h = new GatedRevit(gate);
            using var outside = new M0TempFolder();
            M2TestModel.Sheets(h.Revit, 1);
            bool linked = false;
            string project = M2TestModel.ProjectFolder(h.Revit);
            gate.Meanwhile = () =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(project)!);
                linked = M0TempFolder.TryDirectoryLink(project, outside.Path);
            };

            Exception? cleanup = null;
            try
            {
                var result = h.Call(tool, arguments);

                Assert.Equal(1, gate.Asked);
                if (!linked)
                {
                    // Windows: junction không cần quyền nên bắt buộc tạo được. Chỉ máy khác không cho tạo mới bỏ qua.
                    Assert.False(RuntimeInformation.IsOSPlatform(OSPlatform.Windows), "Windows phải tạo được junction: " + result.Text);
                    return;
                }

                Assert.Empty(Directory.GetFileSystemEntries(outside.Path));
                Assert.True(result.IsError, result.Text);
                // Đúng là bị chặn vì lối tắt, không phải lỗi khác khiến lệnh chưa tới bước ghi.
                Assert.Contains("junction or symbolic link", result.Text);
            }
            finally
            {
                // Gỡ riêng lối tắt trước khi dọn thư mục (net48 xoá đệ quy gặp junction thì ném lỗi). Không ném ở đây: ném
                // trong finally sẽ che mất câu Assert.
                cleanup = Record.Exception(() => RemoveDirectoryLink(project));
            }

            Assert.Null(cleanup);
            h.Revit.DeleteExportBaseFolder();
            Assert.True(Directory.Exists(outside.Path));
            Assert.Empty(Directory.GetFileSystemEntries(outside.Path));
        }

        /// <summary>Gỡ đúng lối tắt thư mục (không đệ quy, không đụng đích); không phải lối tắt thì để nguyên.</summary>
        private static void RemoveDirectoryLink(string path)
        {
            if (Directory.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            {
                Directory.Delete(path, recursive: false);
            }
        }

        /// <summary>Đang xem trước: nạp family và xuất bị từ chối trước thẻ hỏi, không tạo thư mục, không tính lượt nạp.</summary>
        [Fact]
        public void Preview_BlocksLoadAndExport_BeforeAsking_AndCreatesNothing()
        {
            var inner = new MeanwhileGate();
            var preview = new PreviewGate(inner);
            using var h = new GatedRevit(preview);
            using var lib = new M5Library();
            lib.On(h.Revit);
            M2TestModel.Sheets(h.Revit, 1);
            var names = Enumerable.Range(0, ToolLimits.MaxFamilyLoadsPerTurn).Select(i => "F" + i).ToList();
            foreach (string name in names)
            {
                lib.Add("Furniture/" + name + ".rfa");
                h.Revit.FamilyLibrary.Remember("Metric Library", "Furniture/" + name + ".rfa");
            }

            preview.StartChatTurn(preview: true);
            for (int i = 0; i <= ToolLimits.MaxFamilyLoadsPerTurn; i++)
            {
                Assert.True(h.Call("load_family", Load("F0")).IsError);
            }

            Assert.True(h.Call("export_sheets", "{\"format\":\"pdf\",\"sheets\":[\"A101\"]}").IsError);
            Assert.True(h.Call("export_ifc", "{}").IsError);
            Assert.Equal(0, inner.Asked);
            Assert.Empty(h.Revit.Committed);
            Assert.Empty(M2TestModel.AllFiles(h.Revit));

            preview.StartChatTurn(preview: false);
            foreach (string name in names)
            {
                var ok = h.Call("load_family", Load(name));
                Assert.False(ok.IsError, ok.Text);
            }
        }

        /// <summary>run_steps không nạp family, không xuất file: không có đường vòng qua thẻ của hai lệnh đó.</summary>
        [Theory]
        [InlineData("load_family", "{\"library\":\"Metric Library\",\"rfa\":\"a.rfa\"}")]
        [InlineData("export_sheets", "{\"format\":\"pdf\",\"sheets\":[\"A101\"]}")]
        [InlineData("export_ifc", "{}")]
        [InlineData("export_schedules", "{}")]
        public void RunSteps_DoesNotAcceptLoadOrExport(string tool, string arguments)
        {
            var gate = new MeanwhileGate();
            using var h = new GatedRevit(gate);
            var result = h.Call("run_steps",
                "{\"steps\":[{\"tool\":\"create_level\",\"args\":{\"levels\":[{\"name\":\"L9\",\"elevation_mm\":9000}]}},{\"tool\":\"" + tool + "\",\"args\":" + arguments + "}]}");

            Assert.True(result.IsError, result.Text);
            Assert.Contains(tool, result.Text);
            Assert.Equal(0, gate.Asked);
            Assert.Empty(h.Revit.Committed);
        }

        // ---- Thứ tự tắt add-in ----

        /// <summary>Đóng Revit: ghi lịch sử trước, rồi huỷ khung chat (dừng Claude Code đang chạy), rồi mới đóng cổng MCP.</summary>
        [Fact]
        public void Shutdown_WritesHistory_ThenClosesTheChat_ThenThePort()
        {
            string app = File.ReadAllText(Path.Combine(RepoLayout.Root, "src", "AIchatREVIT.Addin", "App.cs"));
            string body = app.Substring(app.IndexOf("public Result OnShutdown", StringComparison.Ordinal));
            int history = body.IndexOf("HistoryHost.Shutdown", StringComparison.Ordinal);
            int chat = body.IndexOf("ChatPane?.Dispose()", StringComparison.Ordinal);
            int mcp = body.IndexOf("Mcp?.Dispose()", StringComparison.Ordinal);
            Assert.True(history > 0 && history < chat && chat < mcp);
        }

        // ---- Số đo độ dài, dòng USD với lịch sử ----

        private const string Sid = StreamSamples.SessionId;

        private static string[] Turn(long input, long output, string totalUsd) => new[]
        {
            StreamSamples.Init,
            "{\"type\":\"stream_event\",\"session_id\":\"" + Sid + "\",\"parent_tool_use_id\":null,\"event\":{\"type\":\"message_start\",\"message\":{\"id\":\"m\","
                + "\"model\":\"some-model\",\"usage\":{\"input_tokens\":" + input + "}}}}",
            StreamSamples.TextDelta("Trả lời bí mật."),
            "{\"type\":\"stream_event\",\"session_id\":\"" + Sid + "\",\"parent_tool_use_id\":null,\"event\":{\"type\":\"message_delta\",\"usage\":{\"output_tokens\":" + output + "}}}",
            "{\"type\":\"result\",\"subtype\":\"success\",\"is_error\":false,\"result\":\"ok\",\"session_id\":\"" + Sid + "\",\"total_cost_usd\":" + totalUsd
                + ",\"modelUsage\":{\"some-model\":{\"contextWindow\":200000}}}",
        };

        private sealed class Session : IDisposable
        {
            public readonly Queue<string[]> Turns = new Queue<string[]>();
            public readonly FakeLauncher Launcher;
            public readonly ClaudeCodeBackend Backend;
            public readonly ChatViewModel Chat;
            public readonly ChatHistoryController History;

            public Session(string root, ProjectIdentity file)
            {
                Launcher = new FakeLauncher(p =>
                {
                    string[] lines = Turns.Dequeue();
                    Task.Run(() =>
                    {
                        foreach (string line in lines) p.WriteLine(line);
                        p.Exit(0);
                    });
                });
                Backend = new ClaudeCodeBackend(new FixedInstallation(new ClaudeVersion(2, 1, 340)), Launcher,
                    new ClaudeWorkspace(Path.Combine(root, "claude")), new ClaudeCodeOptions { StartupTimeout = TimeSpan.FromSeconds(30) });
                Chat = new ChatViewModel(Backend, new InlineUiDispatcher(), null, new Yes());
                History = new ChatHistoryController(new ChatHistoryStore(Path.Combine(root, "data")),
                    new ChatHistorySettingsFile(Path.Combine(root, "data")), new ClaudeSessionMemory(Backend));
                Chat.AttachHistory(History);
                History.ActivateDocument(file);
            }

            /// <summary>Gửi một tin; trả dòng "xong sau …" của lượt.</summary>
            public async Task<string> Send(string text, string totalUsd, long input = 1000)
            {
                Turns.Enqueue(Turn(input, 234, totalUsd));
                Chat.InputText = text;
                Assert.True(Chat.CanSend, Chat.StatusText);
                Chat.Send();
                Task turn = Chat.CurrentTurn;
                Assert.Same(turn, await Task.WhenAny(turn, Task.Delay(TimeSpan.FromSeconds(60))));
                await turn;
                return Chat.StatusText;
            }

            public bool Resumed => Launcher.Last.Spec.Arguments.Contains("--resume");

            public void Dispose() => Chat.Dispose();
        }

        [Fact]
        public async Task ContextAndCost_FollowTheConversation_AcrossNewOldAndReopened()
        {
            using (var s = new Session(_temp.Path, _file))
            {
                Assert.Null(s.Backend.LastContextUsage);
                Assert.Contains("0,0100 USD", await s.Send("câu một", "0.01"));
                Assert.Equal(1234, s.Backend.LastContextUsage!.Tokens);
                Assert.Equal(200000, s.Backend.LastContextUsage!.Window);

                s.Chat.NewConversation();
                Assert.Null(s.Backend.LastContextUsage);
                Assert.Contains("0,0300 USD", await s.Send("câu hai", "0.03", input: 2000));
                Assert.False(s.Resumed);

                // Mở lại cuộc cũ từ danh sách: chưa đo; lượt đầu không chắc tiền nên không hiện, lượt sau trừ đúng.
                s.History.Conversations.IsOpen = true;
                s.History.Conversations.Rows.First(r => !r.IsCurrent).OpenCommand.Execute(null);
                Assert.Contains(s.Chat.Messages, m => m.Text == "câu một");
                Assert.Null(s.Backend.LastContextUsage);
                Assert.DoesNotContain("USD", await s.Send("câu ba", "0.05"));
                Assert.True(s.Resumed);
                Assert.Contains("0,0200 USD", await s.Send("câu bốn", "0.07"));
                s.History.Flush();
            }

            // Mở lại Revit: nối phiên cũ, chưa đo, lượt đầu không hiện tiền cộng dồn.
            using (var s = new Session(_temp.Path, _file))
            {
                Assert.Contains(s.Chat.Messages, m => m.Text == "câu bốn");
                Assert.Null(s.Backend.LastContextUsage);
                Assert.DoesNotContain("USD", await s.Send("câu năm", "0.09"));
                Assert.True(s.Resumed);
                Assert.NotNull(s.Backend.LastContextUsage);

                // Số đo và tiền không vào file lịch sử.
                s.History.Flush();
                string saved = string.Join("\n", Directory.GetFiles(Path.Combine(_temp.Path, "data", "history")).Select(File.ReadAllText));
                Assert.Contains("câu năm", saved);
                Assert.DoesNotContain("USD", saved);
                Assert.DoesNotContain("token", saved);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task DeletingHistory_DropsTheMeasurement_AndTheNextTurnStartsFresh(bool all)
        {
            using var s = new Session(_temp.Path, _file);
            await s.Send("câu một", "0.01");
            Assert.NotNull(s.Backend.LastContextUsage);

            (all ? s.History.ClearAllCommand : s.History.ClearProjectCommand).Execute(null);
            await s.History.CleanupTask;

            Assert.DoesNotContain(s.Chat.Messages, m => m.Text == "câu một");
            Assert.Null(s.Backend.LastContextUsage);
            Assert.Contains("0,0200 USD", await s.Send("câu hai", "0.02"));
            Assert.False(s.Resumed);
        }

        private sealed class Yes : IChatPrompts
        {
            public bool Confirm(string title, string message, string confirmText, string cancelText) => true;
        }

        // ---- Nhật ký context.log, gói báo lỗi ----

        /// <summary>Dòng nhật ký số đo đi qua bộ che vẫn còn số, vào file riêng, không lẫn vào commands.log (thứ gói báo lỗi đọc).</summary>
        [Fact]
        public void ContextLog_IsItsOwnFile_WithNumbersOnly()
        {
            string dir = Path.Combine(_temp.Path, "logs");
            var commands = new CommandLogFile(dir, SensitiveText.Redact);
            commands.Record(new CommandLogEntry(DateTimeOffset.Now, "list_levels", "{}", CommandOutcome.Success, null, "", TimeSpan.Zero));
            var context = new CommandLogFile(dir, SensitiveText.Redact, filePrefix: "context", header: "# context");
            string line = ContextUsage.LogLine(new ContextUsage(99_999_999, 100_000_000, DateTimeOffset.Now));
            context.AppendLine(line);

            Assert.Contains("context | tokens=99999999 | window=100000000", File.ReadAllText(Path.Combine(dir, "context.log")));
            Assert.DoesNotContain("tokens=", File.ReadAllText(Path.Combine(dir, CommandLogFile.CurrentFileName)));
        }
    }
}
