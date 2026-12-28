using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Device;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Skills;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Device;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tests.Skills;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tools.Core;
using Xunit;
using static AIchatREVIT.Tests.PoolGuard.SaturatedPool;

namespace AIchatREVIT.Tests.PoolGuard
{
    /// <summary>Đổi trần thread pool của cả tiến trình nên phải chạy một mình.</summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class PoolGuardCollection
    {
        public const string Name = "Canh gác luồng nền";
    }

    /// <summary>
    /// Bộ test mở sẵn 40 luồng nền (<see cref="TestThreadPool"/>), add-in thật thì không. Các bài này làm nghẽn pool có chủ ý
    /// (<see cref="SaturatedPool"/>) để lỗi "add-in chặn luồng nền" vẫn bị bắt: hàm khách bấm phải trả về khi KHÔNG còn luồng nào,
    /// và việc phía sau phải xong khi chỉ còn MỘT luồng. Đỏ ở đây là lỗi của add-in, không phải test chập chờn: đừng tăng hạn.
    /// </summary>
    [Collection(PoolGuardCollection.Name)]
    public sealed class PoolStarvationGuardTests
    {
        [Fact]
        public void StartingAChatTurn_DoesNotBlockAPoolThread()
        {
            using var temp = new TempDirectory();
            var launcher = new FakeLauncher(p => p.WriteLine(StreamSamples.Init));
            using var ui = new GuardUiThread();
            var vm = new ChatViewModel(Backend(launcher, temp), ui);
            using (var pool = new SaturatedPool())
            {
                ui.Run(() =>
                {
                    vm.InputText = "vẽ tường";
                    vm.Send();
                }, "Gửi");
                Assert.True(vm.IsRunning);
                Assert.Empty(launcher.Started);

                pool.FreeOne();
                Until(() => launcher.Started.Count == 1, "Claude Code giả chưa được chạy khi pool còn một luồng");
                pool.AssertStillFree("đang chờ Claude Code trả lời");
                foreach (string line in new[]
                {
                    StreamSamples.MessageStart, StreamSamples.TextBlockStart, StreamSamples.TextDelta("Xin chào!"),
                    StreamSamples.AssistantText, StreamSamples.ResultSuccess,
                })
                {
                    launcher.Last.WriteLine(line);
                }

                launcher.Last.Exit(0);
                Done(vm.CurrentTurn, "lượt chat");
                ui.Run(() => { }, "kết thúc lượt");
                Assert.False(vm.IsRunning);
                Assert.Contains(vm.Messages, m => m.Text.Contains("Xin chào!"));
                ui.Run(vm.Dispose, "đóng khung chat");
            }
        }

        [Fact]
        public void Stop_ReturnsWithNoPoolThread_AndKillsClaudeCodeWithOne()
        {
            using var temp = new TempDirectory();
            var launcher = new FakeLauncher(p => p.WriteLine(StreamSamples.Init)); // không bao giờ tự xong
            using var ui = new GuardUiThread();
            var vm = new ChatViewModel(Backend(launcher, temp), ui);
            ui.Run(() =>
            {
                vm.InputText = "vẽ tường";
                vm.Send();
            }, "Gửi");
            Until(() => launcher.Started.Count == 1, "Claude Code giả chưa được chạy");
            using (var pool = new SaturatedPool())
            {
                ui.Run(vm.Stop, "Dừng");
                Assert.False(vm.IsRunning);
                Assert.Equal(ChatTexts.StatusStopped, vm.StatusText);

                pool.FreeOne();
                Until(() => launcher.Last.KillCount > 0, "Dừng mà Claude Code không bị tắt khi pool chỉ còn một luồng");
                Done(vm.CurrentTurn, "lượt đã Dừng");
                ui.Run(vm.Dispose, "đóng khung chat");
            }
        }

        [Fact]
        public void McpServer_AnswersWhileAnotherCallIsWaiting_WithOnePoolThread()
        {
            var tools = new McpServerTests.FakeTools();
            using var server = new McpHttpServer(tools, McpToken.FromValue(RawHttp.Token), new McpServerOptions());
            using var ui = new GuardUiThread();
            using (var pool = new SaturatedPool())
            {
                ui.Run(server.Start, "bật MCP server");
                pool.FreeOne();

                using Socket slow = Send(server.Port, "slow", "{}");
                Done(tools.SlowStarted.Task, "lệnh chờ tới được add-in");

                // Lệnh trước còn đang chờ (như đang chờ Revit): yêu cầu khác vẫn phải được trả lời.
                Assert.Contains("echo: a", Reply(Send(server.Port, "echo", "{\"text\":\"a\"}")));

                tools.ReleaseSlow.TrySetResult(true);
                Assert.Contains("slow done", Reply(slow));
                ui.Run(server.Dispose, "tắt MCP server");
            }
        }

        [Fact]
        public void McpRequestToARevitCommand_DoesNotBlockAPoolThreadWhileWaitingForRevit()
        {
            using var h = new ToolHarness();
            using var server = new McpHttpServer(h.Service, McpToken.FromValue(RawHttp.Token), new McpServerOptions());
            server.Start();
            h.Main.Busy = true; // Revit đang bận: lệnh đọc phải chờ luồng chính
            using (var pool = new SaturatedPool())
            {
                pool.FreeOne();
                using Socket waiting = Send(server.Port, ToolNames.ListLevels, "{}");
                Until(() => h.Main.Raises > 0, "lệnh chưa được xếp vào hàng chờ Revit");
                Assert.Contains("\"result\"", Reply(Send(server.Port, "khong_co_lenh_nay", "{}", method: "ping")));

                h.Main.Busy = false; // lần Raise kế tiếp (mỗi giây, cần một luồng pool để hẹn giờ) sẽ chạy lệnh
                string reply = Reply(waiting);
                Assert.Contains("\"result\"", reply);
                Assert.DoesNotContain("\"isError\":true", reply);
                server.Dispose();
            }
        }

        [Fact]
        public void DeviceServerCheck_DoesNotBlockTheClick_NorAPoolThread()
        {
            using var key = new TestKey();
            var clock = new Device.FakeClock(new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc));
            var fake = new FakeDeviceServer(key, clock)
            {
                Machine = FakeDeviceServer.Active(),
                Hold = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously), // máy chủ chậm
            };
            using var transport = new HttpDeviceTransport(new YieldingHandler(fake)); // đường mạng thật, máy chủ giả
            int delays = 0;
            var options = new DeviceServiceOptions(key.Config(), new MemoryDeviceStateStore(), transport, DeviceTestKit.Machine())
            {
                ClockUtc = () => clock.Now,
                Delay = (span, token) => Interlocked.Increment(ref delays) == 1 ? Task.CompletedTask : Task.Delay(Timeout.Infinite, token),
                ClaudeCodeVersion = token => Task.FromResult<string?>("2.1.340"),
            };
            using var ui = new GuardUiThread();
            using var service = new DeviceService(options);
            using (var pool = new SaturatedPool())
            {
                Task<DeviceActionResult>? check = null;
                ui.Run(service.Start, "bật quản lý thiết bị");
                ui.Run(() => check = service.CheckNowAsync(), "nút Kiểm tra lại");
                ui.Run(() => service.CheckBeforeTurn(), "kiểm trước khi Gửi");
                Assert.False(check!.IsCompleted);

                pool.FreeOne();
                Until(() => fake.Calls == 1, "lời hỏi không tới được máy chủ khi pool còn một luồng");
                pool.AssertStillFree("đang chờ máy chủ quản lý thiết bị");
                fake.Hold.SetResult(true);
                Assert.Equal(DeviceActionOutcome.Done, Done(check, "hỏi máy chủ quản lý thiết bị").Outcome);
                Assert.Equal(DeviceStatusKind.Active, service.Status.Kind);
                ui.Run(service.Dispose, "tắt quản lý thiết bị");
            }
        }

        [Fact]
        public void PdfTimeout_FiresWithOnePoolThread_AndTheClickReturnsAtOnce()
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("mau-pdf", "Mẫu.", "Nội dung.");
            var renderer = new HungRenderer();
            var dialogs = new Messages();
            using var ui = new GuardUiThread();
            SkillsPanelViewModel? panel = null;
            ui.Run(() => panel = new SkillsPanelViewModel(sandbox.Library(), ui, dialogs, new NoOpener(), renderer,
                TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(200)), "mở mục Skill vẽ");
            ui.Run(() => panel!.SelectedOpenWith = panel.OpenWithOptions.Single(o => o.Kind == SkillOpenWith.Pdf), "chọn PDF");
            using (var pool = new SaturatedPool())
            {
                ui.Run(() => panel!.Items.Single().OpenCommand.Execute(null), "Mở bằng PDF");
                Assert.True(panel!.IsMakingPdf);

                pool.FreeOne();
                Until(() => dialogs.Last == SkillTexts.PdfTimedOut, "máy in treo mà quá hạn không được báo khi pool chỉ còn một luồng");
                Assert.False(panel.IsMakingPdf);
                pool.AssertStillFree("đã báo quá hạn tạo PDF");
                Assert.True(renderer.Token.IsCancellationRequested);
                ui.Run(panel.Dispose, "đóng mục Skill vẽ");
            }
        }

        private static ClaudeCodeBackend Backend(FakeLauncher launcher, TempDirectory temp) =>
            new ClaudeCodeBackend(
                new FixedInstallation(new ClaudeVersion(2, 1, 340)),
                launcher,
                new ClaudeWorkspace(temp.Path),
                new ClaudeCodeOptions { WatchInterval = TimeSpan.FromMilliseconds(20) });

        /// <summary>Máy khách đồng bộ: không dùng luồng pool nào của tiến trình test.</summary>
        private static Socket Send(int port, string tool, string arguments, string method = "tools/call")
        {
            string message = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"" + method + "\""
                + (method == "tools/call" ? ",\"params\":{\"name\":\"" + tool + "\",\"arguments\":" + arguments + "}" : string.Empty) + "}";
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)
            {
                ReceiveTimeout = (int)Limit.TotalMilliseconds,
                SendTimeout = (int)Limit.TotalMilliseconds,
            };
            socket.Connect(IPAddress.Loopback, port);
            socket.Send(RawHttp.BuildPost(port, message));
            return socket;
        }

        private static string Reply(Socket socket)
        {
            using (socket)
            using (var all = new MemoryStream())
            {
                var buffer = new byte[8192];
                try
                {
                    int read;
                    while ((read = socket.Receive(buffer)) > 0)
                    {
                        all.Write(buffer, 0, read);
                    }
                }
                catch (SocketException ex)
                {
                    Assert.Fail("MCP server không trả lời khi pool chỉ còn một luồng: " + ex.SocketErrorCode);
                }

                return Encoding.UTF8.GetString(all.ToArray());
            }
        }

        /// <summary>Trả lời qua một lượt pool, như mạng thật: câu trả lời không bao giờ có sẵn ngay.</summary>
        private sealed class YieldingHandler : HttpMessageHandler
        {
            private readonly FakeDeviceServer _server;

            public YieldingHandler(FakeDeviceServer server)
            {
                _server = server;
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                await Task.Yield();
                string body = await request.Content!.ReadAsStringAsync().ConfigureAwait(false);
                TransportResult result = await _server.PostAsync(request.RequestUri!, body, Limit, cancellationToken).ConfigureAwait(false);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(result.Body!) };
            }
        }

        /// <summary>Máy in treo: không bao giờ xong, không nghe lệnh huỷ.</summary>
        private sealed class HungRenderer : ISkillPdfRenderer
        {
            public CancellationToken Token { get; private set; }

            public bool IsAvailable(out string reason)
            {
                reason = string.Empty;
                return true;
            }

            public Task RenderAsync(SkillDocument document, string pdfPath, CancellationToken cancellation)
            {
                Token = cancellation;
                return new TaskCompletionSource<bool>().Task;
            }
        }

        private sealed class NoOpener : ISkillFileOpener
        {
            public bool CanOpen(string extension, out string reason)
            {
                reason = string.Empty;
                return true;
            }

            public void Open(string path)
            {
            }
        }

        private sealed class Messages : ISkillDialogs
        {
            private volatile string? _last;

            public string? Last => _last;

            public string? PickImportFile() => null;

            public string? PickExportPath(string suggestedFileName, SkillExportFormat format) => null;

            public SkillEditorResult? ShowEditor(SkillEditorRequest request) => null;

            public bool Confirm(string title, string message, string confirmText, string cancelText) => false;

            public void ShowMessage(string title, string message) => _last = message;
        }
    }
}
