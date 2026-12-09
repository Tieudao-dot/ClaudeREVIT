using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Tools;
using Xunit;

namespace AIchatREVIT.Tests.Mcp
{
    /// <summary>
    /// Bước test giai đoạn 4: thử lách MCP server SAU KHI nó tự dựng lại cổng nghe. Cổng mới vẫn chỉ nghe 127.0.0.1, vẫn đòi
    /// đúng mã Bearer của phiên; kết nối đang chạy lúc dựng lại không mất; tắt giữa lúc dựng lại không để lại cổng nghe; hỏng
    /// liên tục thì dừng sau một số lần (không lặp vô hạn).
    /// </summary>
    public sealed class McpRecoveryAttackTests
    {
        private static McpHttpServer NewServer(IMcpToolProvider tools, McpServerOptions? options = null)
        {
            options = options ?? new McpServerOptions();
            options.ReceiveTimeout = TimeSpan.FromSeconds(5);
            options.DisconnectPollInterval = TimeSpan.FromMilliseconds(50);
            if (options.ListenerRestartDelay == McpLimits.ListenerRestartDelay)
            {
                // Chờ ngắn cho test nhanh, nhưng giữ tổng thời gian thử lại như bản thật (Windows nhả cổng cũ trễ khi máy CI bận:
                // 3 lần x 50 ms không đủ, lần chạy CI đầu của bước gộp giai đoạn 4, 5, 6 đỏ vì vậy).
                options.ListenerRestartDelay = TimeSpan.FromMilliseconds(50);
                if (options.ListenerRestartAttempts == McpLimits.ListenerRestartAttempts)
                {
                    options.ListenerRestartAttempts = 1 + (int)((McpLimits.ListenerRestartAttempts - 1) * McpLimits.ListenerRestartDelay.TotalMilliseconds / 50);
                }
            }
            var server = new McpHttpServer(tools, McpToken.FromValue(RawHttp.Token), options);
            server.Start();
            return server;
        }

        private static JsonValue Call(string name, string text = "x") =>
            JsonValue.NewObject().Add("name", name).Add("arguments", JsonValue.NewObject().Add("text", text));

        private static string Rpc(string name) =>
            JsonValue.NewObject().Add("jsonrpc", "2.0").Add("id", 1).Add("method", "tools/call").Add("params", Call(name)).ToJson();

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

        private static async Task BreakAndWaitForRestart(McpHttpServer server)
        {
            int before = server.ListenerRestarts;
            server.BreakListenerForTest();
            Assert.True(await WaitUntilAsync(() => server.ListenerRestarts > before, TimeSpan.FromSeconds(20)),
                "cổng nghe phải được dựng lại (lần " + (before + 1) + ", lỗi đã báo: " + (server.FaultReason ?? "không có") + ")");
        }

        private static IPEndPoint ListenerEndpoint(McpHttpServer server)
        {
            FieldInfo field = typeof(McpHttpServer).GetField("_listener", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var listener = (TcpListener)field.GetValue(server)!;
            return (IPEndPoint)listener.LocalEndpoint;
        }

        [Fact]
        public async Task AfterRestart_TheBearerTokenIsStillRequired_AndOnlyTheSessionTokenWorks()
        {
            var tools = new McpServerTests.FakeTools();
            using (McpHttpServer server = NewServer(tools))
            {
                await BreakAndWaitForRestart(server);
                int port = server.Port;

                HttpReply none = await RawHttp.PostAsync(port, Rpc("echo"), auth: false);
                Assert.Equal(401, none.Status);
                HttpReply wrong = await RawHttp.PostAsync(port, Rpc("echo"), new Dictionary<string, string> { ["Authorization"] = "Bearer " + RawHttp.Token + "x" });
                Assert.Equal(401, wrong.Status);
                HttpReply foreignHost = await RawHttp.PostAsync(port, Rpc("echo"), new Dictionary<string, string> { ["Host"] = "evil.example:" + port });
                Assert.Equal(403, foreignHost.Status);
                HttpReply foreignOrigin = await RawHttp.PostAsync(port, Rpc("echo"), new Dictionary<string, string> { ["Origin"] = "http://evil.example" });
                Assert.Equal(403, foreignOrigin.Status);
                Assert.Equal(0, tools.Calls);

                HttpReply ok = await RawHttp.PostAsync(port, Rpc("echo"));
                Assert.Equal(200, ok.Status);
                Assert.Equal(1, tools.Calls);
            }
        }

        [Fact]
        public async Task AfterRestart_TheListenerIsStillBoundToLoopbackOnly()
        {
            var tools = new McpServerTests.FakeTools();
            using (McpHttpServer server = NewServer(tools))
            {
                Assert.Equal(IPAddress.Loopback, ListenerEndpoint(server).Address);
                for (int i = 0; i < 3; i++)
                {
                    await BreakAndWaitForRestart(server);
                    IPEndPoint bound = ListenerEndpoint(server);
                    Assert.Equal(IPAddress.Loopback, bound.Address);
                    Assert.Equal(server.Port, bound.Port);
                }

                // Có địa chỉ mạng thật trên máy thì thử nối vào cổng qua địa chỉ đó: phải không nối được.
                foreach (IPAddress address in OtherLocalAddresses())
                {
                    using (var client = new TcpClient(address.AddressFamily))
                    {
                        Task connect = client.ConnectAsync(address, server.Port);
                        Task first = await Task.WhenAny(connect, Task.Delay(TimeSpan.FromSeconds(2)));
                        bool connected = first == connect && !connect.IsFaulted && !connect.IsCanceled && client.Connected;
                        Assert.False(connected, "MCP server không được nhận kết nối qua " + address);
                        _ = connect.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                    }
                }
            }
        }

        [Fact]
        public async Task RequestInFlightDuringRestart_StillGetsItsAnswer_AndNewRequestsWork()
        {
            var tools = new McpServerTests.FakeTools();
            using (McpHttpServer server = NewServer(tools))
            {
                int port = server.Port;
                Task<HttpReply> slow = RawHttp.PostAsync(port, Rpc("slow"));
                Assert.True(await WaitUntilAsync(() => tools.SlowStarted.Task.IsCompleted, TimeSpan.FromSeconds(20)), "lệnh chậm phải bắt đầu");

                await BreakAndWaitForRestart(server);
                HttpReply during = await RawHttp.PostAsync(port, Rpc("echo"));
                Assert.Equal(200, during.Status);

                tools.ReleaseSlow.TrySetResult(true);
                HttpReply slowReply = await slow;
                Assert.Equal(200, slowReply.Status);
                Assert.Contains("slow done", slowReply.Body);
            }
        }

        [Fact]
        public async Task DisposeWhileRebuilding_LeavesNoListener_AndReportsNoFault()
        {
            var tools = new McpServerTests.FakeTools();
            McpHttpServer server = NewServer(tools, new McpServerOptions
            {
                ListenerRestartAttempts = 50,
                ListenerRestartDelay = TimeSpan.FromMilliseconds(200),
            });
            int faults = 0;
            server.Faulted += _ => Interlocked.Increment(ref faults);
            int port = server.Port;
            server.FailListenerRestartsForTest = true;
            server.BreakListenerForTest();
            await Task.Delay(500); // đang trong vòng thử dựng lại

            var watch = Stopwatch.StartNew();
            server.Dispose();
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), "tắt phải nhanh, mất " + watch.Elapsed);
            await Task.Delay(300);
            Assert.Equal(0, Volatile.Read(ref faults));
            Assert.False(server.IsRunning);

            // Không còn ai nghe ở cổng cũ: mở lại được chính cổng đó.
            var again = new TcpListener(IPAddress.Loopback, port);
            again.Start();
            again.Stop();
        }

        [Fact]
        public async Task ListenerThatKeepsBreaking_StopsRebuildingAfterTheLimit_AndReportsOnce()
        {
            var tools = new McpServerTests.FakeTools();
            using (McpHttpServer server = NewServer(tools))
            {
                var reasons = new List<string>();
                server.Faulted += r =>
                {
                    lock (reasons)
                    {
                        reasons.Add(r);
                    }
                };

                for (int i = 0; i < McpLimits.MaxListenerRestarts; i++)
                {
                    await BreakAndWaitForRestart(server);
                }

                Assert.Equal(McpLimits.MaxListenerRestarts, server.ListenerRestarts);
                server.BreakListenerForTest();
                Assert.True(await WaitUntilAsync(() => server.FaultReason != null, TimeSpan.FromSeconds(20)), "phải báo dừng sau giới hạn");
                await Task.Delay(300);
                Assert.Equal(McpLimits.MaxListenerRestarts, server.ListenerRestarts);
                lock (reasons)
                {
                    Assert.Single(reasons);
                }

                Assert.False(server.IsRunning);
            }
        }

        [Fact]
        public void Static_EveryListenerIsBoundToTheLoopbackAddress()
        {
            // Làm hỏng mã "dựng lại trên IPAddress.Any" thì test này đỏ (cả khi máy test không có địa chỉ mạng thật).
            List<(string Rel, string Code)> sources = StaticSources.Of(StaticSources.AllProjects).ToList();
            var listeners = sources.SelectMany(s => Regex.Matches(s.Code, @"new\s+(?:System\.Net\.Sockets\.)?TcpListener\s*\(([^,]+),").Cast<Match>()
                .Select(m => (s.Rel, Address: m.Groups[1].Value.Trim()))).ToList();
            Assert.Equal(2, listeners.Count);
            Assert.All(listeners, l => Assert.Equal("McpServerDefaults.BindAddress", l.Address));
            Assert.DoesNotContain(sources, s => Regex.IsMatch(s.Code, @"IPAddress\.(Any|IPv6Any)\b|HttpListener|\bSocket\s*\(\s*AddressFamily"));
            Assert.Equal(IPAddress.Loopback, McpServerDefaults.BindAddress);
        }

        private static IEnumerable<IPAddress> OtherLocalAddresses()
        {
            try
            {
                return NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up)
                    .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                    .Select(a => a.Address)
                    .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
                    .Take(2)
                    .ToList();
            }
            catch (Exception)
            {
                return new IPAddress[0];
            }
        }
    }
}
