using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using Xunit;

namespace AIchatREVIT.Tests.Mcp
{
    /// <summary>
    /// Giai đoạn 4: vòng nhận kết nối của MCP server không còn chết im lặng. Cổng nghe hỏng thì dựng lại cùng số cổng; không
    /// dựng lại được thì báo ra ngoài đúng một lần (khung chat hiện "Revit đang bận / mất kết nối"). Câu trả lời có hạn giờ ghi.
    /// </summary>
    public sealed class McpServerRecoveryTests
    {
        private static McpHttpServer NewServer(IMcpToolProvider tools, McpServerOptions? options = null)
        {
            options = options ?? new McpServerOptions();
            options.ReceiveTimeout = TimeSpan.FromSeconds(2);
            options.DisconnectPollInterval = TimeSpan.FromMilliseconds(50);
            var server = new McpHttpServer(tools, McpToken.FromValue(RawHttp.Token), options);
            server.Start();
            return server;
        }

        private static JsonValue EchoCall(string text)
        {
            return JsonValue.NewObject().Add("name", "echo").Add("arguments", JsonValue.NewObject().Add("text", text));
        }

        private static async Task<bool> WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
        {
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed < timeout)
            {
                if (condition())
                {
                    return true;
                }

                await Task.Delay(20);
            }

            return condition();
        }

        [Fact]
        public async Task BrokenListener_IsRebuiltOnTheSamePort_AndRequestsStillWork()
        {
            var tools = new McpServerTests.FakeTools();
            using (McpHttpServer server = NewServer(tools, new McpServerOptions { ListenerRestartDelay = TimeSpan.FromMilliseconds(50), ListenerRestartAttempts = 1 + (int)((McpLimits.ListenerRestartAttempts - 1) * McpLimits.ListenerRestartDelay.TotalMilliseconds / 50) }))
            {
                int faults = 0;
                server.Faulted += _ => Interlocked.Increment(ref faults);
                int port = server.Port;

                HttpReply before = await RawHttp.RpcAsync(port, "tools/call", EchoCall("truoc"));
                Assert.Equal(200, before.Status);

                server.BreakListenerForTest();
                Assert.True(await WaitUntilAsync(() => server.ListenerRestarts >= 1, TimeSpan.FromSeconds(20)), "cổng nghe phải được dựng lại");

                Assert.Equal(port, server.Port);
                HttpReply after = await RawHttp.RpcAsync(port, "tools/call", EchoCall("sau"));
                Assert.Equal(200, after.Status);
                Assert.Contains("echo: sau", after.Body);
                Assert.True(server.IsRunning);
                Assert.Null(server.FaultReason);
                Assert.Equal(0, Volatile.Read(ref faults));
            }
        }

        [Fact]
        public async Task ListenerThatCannotBeRebuilt_ReportsFaultExactlyOnce()
        {
            var tools = new McpServerTests.FakeTools();
            using (McpHttpServer server = NewServer(tools, new McpServerOptions
            {
                ListenerRestartAttempts = 2,
                ListenerRestartDelay = TimeSpan.FromMilliseconds(20),
            }))
            {
                var reasons = new List<string>();
                var faulted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                server.Faulted += reason =>
                {
                    lock (reasons)
                    {
                        reasons.Add(reason);
                    }

                    faulted.TrySetResult(true);
                };

                // Bên nghe ném lỗi cũng không làm hỏng server hay chặn bên nghe khác.
                server.Faulted += _ => throw new InvalidOperationException("bên nghe lỗi");

                server.FailListenerRestartsForTest = true;
                server.BreakListenerForTest();

                Task first = await Task.WhenAny(faulted.Task, Task.Delay(TimeSpan.FromSeconds(20)));
                Assert.Same(faulted.Task, first);
                await Task.Delay(200);

                lock (reasons)
                {
                    Assert.Single(reasons);
                    Assert.False(string.IsNullOrWhiteSpace(reasons[0]));
                    Assert.DoesNotContain(RawHttp.Token, reasons[0]);
                }

                Assert.False(server.IsRunning);
                Assert.NotNull(server.FaultReason);
                Assert.Equal(0, server.ListenerRestarts);
            }
        }

        [Fact]
        public async Task NormalStop_DoesNotReportAFault()
        {
            var tools = new McpServerTests.FakeTools();
            McpHttpServer server = NewServer(tools);
            int faults = 0;
            server.Faulted += _ => Interlocked.Increment(ref faults);

            HttpReply reply = await RawHttp.RpcAsync(server.Port, "tools/call", EchoCall("x"));
            Assert.Equal(200, reply.Status);

            server.Stop();
            await Task.Delay(300);
            server.Dispose();

            Assert.Equal(0, Volatile.Read(ref faults));
            Assert.Null(server.FaultReason);
            Assert.Equal(0, server.ListenerRestarts);
            Assert.False(server.IsRunning);
        }

        [Fact]
        public async Task ClientThatNeverReadsTheReply_LosesItsConnectionAfterTheSendTimeout()
        {
            // Một chỗ kết nối duy nhất; máy khách gửi yêu cầu có câu trả lời rất lớn rồi không đọc. Trước giai đoạn 4 lần ghi chờ
            // mãi và giữ chỗ kết nối; nay quá hạn giờ ghi thì đóng, yêu cầu kế tiếp được phục vụ.
            var tools = new BigReplyTools(24 * 1024 * 1024);
            using (McpHttpServer server = NewServer(tools, new McpServerOptions
            {
                MaxConcurrentConnections = 1,
                SendTimeout = TimeSpan.FromSeconds(1),
            }))
            {
                int port = server.Port;
                using (var stuck = new TcpClient())
                {
                    stuck.ReceiveBufferSize = 4096;
                    await stuck.ConnectAsync("127.0.0.1", port);
                    string body = JsonValue.NewObject().Add("jsonrpc", "2.0").Add("id", 1).Add("method", "tools/call")
                        .Add("params", JsonValue.NewObject().Add("name", "big").Add("arguments", JsonValue.NewObject())).ToJson();
                    byte[] request = RawHttp.BuildPost(port, body);
                    await stuck.GetStream().WriteAsync(request, 0, request.Length);
                    Assert.True(await WaitUntilAsync(() => tools.Calls >= 1, TimeSpan.FromSeconds(20)), "lệnh lớn phải được gọi");

                    // Không đọc gì từ "stuck". Chờ hạn giờ ghi rồi gửi một yêu cầu khác: phải nhận 200, không phải 503.
                    HttpReply next = await RawHttp.RpcAsync(port, "tools/call", EchoCall("tiep"));
                    var watch = Stopwatch.StartNew();
                    while (next.Status != 200 && watch.Elapsed < TimeSpan.FromSeconds(20))
                    {
                        await Task.Delay(100);
                        next = await RawHttp.RpcAsync(port, "tools/call", EchoCall("tiep"));
                    }

                    Assert.True(next.Status == 200, "chỗ kết nối phải được nhả sau hạn giờ ghi (lần cuối: " + next.Status + ")");
                    Assert.Contains("echo: tiep", next.Body);
                }
            }
        }

        private sealed class BigReplyTools : IMcpToolProvider
        {
            private readonly int _size;
            private int _calls;

            public BigReplyTools(int size)
            {
                _size = size;
            }

            public int Calls => Volatile.Read(ref _calls);

            public IReadOnlyList<McpToolDefinition> ListTools()
            {
                JsonValue schema = JsonValue.NewObject().Add("type", "object").Add("properties",
                    JsonValue.NewObject().Add("text", JsonValue.NewObject().Add("type", "string")));
                return new[]
                {
                    new McpToolDefinition("big", "Big", "Large reply", JsonValue.NewObject().Add("type", "object"), readOnly: true, destructive: false),
                    new McpToolDefinition("echo", "Echo", "Echo text", schema, readOnly: true, destructive: false),
                };
            }

            public Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation)
            {
                if (name == "echo")
                {
                    return Task.FromResult(McpToolResult.Success("echo: " + arguments["text"].AsString));
                }

                Interlocked.Increment(ref _calls);
                return Task.FromResult(McpToolResult.Success(new string('a', _size)));
            }
        }
    }
}
