using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Agent.Processes;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Projects;
using Xunit;

namespace AIchatREVIT.Tests.Mcp
{
    /// <summary>
    /// Tắt MCP server thì cổng phải đóng thật, kể cả khi tiến trình con do add-in chạy (claude, Notepad) còn sống. Trên .NET
    /// Framework 4.8 socket tạo ra mặc định cho tiến trình con kế thừa, nên bản sao handle trong tiến trình con giữ cổng nghe
    /// mở sau <see cref="McpHttpServer.Stop"/>. Tiến trình con ở đây chạy bằng chính <see cref="SystemProcessLauncher"/> của
    /// add-in. Bài cần tiến trình con chỉ kiểm trên Windows (chỗ Revit chạy), máy khác thoát sớm; các bài còn lại chạy mọi máy.
    /// Chạy một mình (nhóm <see cref="HeavyTests"/>): tiến trình con không được kế thừa socket của test khác đang chạy.
    /// </summary>
    [Collection(HeavyTests.Name)]
    public sealed class McpPortInheritanceTests : IDisposable
    {
        private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        [Fact]
        public async Task Stop_WhileAChildProcessIsAlive_ClosesThePort()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return;
            }

            using (McpHttpServer server = NewServer())
            {
                await AssertPortIsClosedByStopWithALiveChild(server);
            }
        }

        [Fact]
        public async Task Stop_AfterTheListenerWasRebuilt_WhileAChildProcessIsAlive_ClosesThePort()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return;
            }

            using (McpHttpServer server = NewServer())
            {
                server.BreakListenerForTest();
                Assert.True(await WaitUntilAsync(() => server.ListenerRestarts >= 1), "cổng nghe phải được dựng lại (" + server.FaultReason + ")");

                // Tiến trình con chạy sau khi dựng lại: chỉ có thể kế thừa cổng nghe mới.
                await AssertPortIsClosedByStopWithALiveChild(server);
            }
        }

        [Fact]
        public async Task Stop_WithAnOpenConnectionAndALiveChildProcess_ClosesTheConnection()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return;
            }

            using (McpHttpServer server = NewServer())
            using (var client = new TcpClient())
            {
                Task connect = client.ConnectAsync("127.0.0.1", server.Port);
                Assert.Same(connect, await Task.WhenAny(connect, Task.Delay(Limit)));
                await connect;

                // Server phải nhận kết nối xong trước khi chạy tiến trình con, để socket đã nhận có thể bị kế thừa.
                Assert.True(await WaitUntilAsync(() => AcceptedClients(server) == 1), "server chưa nhận kết nối");

                IChildProcess child = await StartChildAsync();
                try
                {
                    server.Stop();

                    var buffer = new byte[1];
                    Task<int> read = client.GetStream().ReadAsync(buffer, 0, 1);
                    Assert.True(read == await Task.WhenAny(read, Task.Delay(Limit)), "đã Stop nhưng máy khách không thấy kết nối đóng");
                    try
                    {
                        Assert.Equal(0, await read);
                    }
                    catch (IOException)
                    {
                        // Đóng kiểu RST cũng là đã đóng.
                    }

                    Assert.False(child.Exited.IsCompleted, "tiến trình con phải còn sống lúc kiểm");
                }
                finally
                {
                    await KillAsync(child);
                }
            }
        }

        [Fact]
        public async Task ListenerBreaking_WhileAChildStartedBefore_IsStillAlive_IsRebuilt_AndStopCloses()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return;
            }

            using (McpHttpServer server = NewServer())
            {
                int port = server.Port;
                IChildProcess child = await StartChildAsync();
                try
                {
                    // Tiến trình con giữ bản sao cổng nghe thì không mở lại được đúng cổng cũ.
                    server.BreakListenerForTest();
                    Assert.True(await WaitUntilAsync(() => server.ListenerRestarts >= 1), "cổng nghe phải được dựng lại (" + server.FaultReason + ")");
                    Assert.Equal(200, (await RawHttp.RpcAsync(port, "ping")).Status);

                    server.Stop();
                    Assert.Equal(SocketError.ConnectionRefused.ToString(), await ConnectOnceAsync(port));
                    Assert.Equal("ok", BindOnce(port));
                    Assert.False(child.Exited.IsCompleted, "tiến trình con phải còn sống lúc kiểm");
                }
                finally
                {
                    await KillAsync(child);
                }
            }
        }

        [Fact]
        public void StartAfterStop_Throws_AndOpensNoPort()
        {
            using (var server = new McpHttpServer(new McpServerTests.FakeTools(), McpToken.FromValue(RawHttp.Token)))
            {
                server.Stop();
                Assert.Throws<InvalidOperationException>(() => server.Start());
                Assert.Equal(0, server.Port);
                Assert.False(server.IsRunning);
            }

            using (McpHttpServer server = NewServer())
            {
                server.Stop();
                Assert.Throws<InvalidOperationException>(() => server.Start());
                Assert.False(server.IsRunning);
            }
        }

        [Fact]
        public async Task EveryListenerAndAcceptedSocket_HasInheritanceDisabled()
        {
            var seen = new List<Socket>();
            using (var server = new McpHttpServer(new McpServerTests.FakeTools(), McpToken.FromValue(RawHttp.Token), new McpServerOptions { ListenerRestartDelay = TimeSpan.FromMilliseconds(50) }))
            {
                server.DisableInheritance = socket =>
                {
                    lock (seen)
                    {
                        seen.Add(socket);
                    }

                    return null;
                };
                server.Start();
                Assert.Single(seen); // cổng nghe

                Assert.Equal(200, (await RawHttp.RpcAsync(server.Port, "ping")).Status);
                Assert.Equal(2, Count(seen)); // + kết nối đã nhận

                server.BreakListenerForTest();
                Assert.True(await WaitUntilAsync(() => server.ListenerRestarts >= 1), "cổng nghe phải được dựng lại (" + server.FaultReason + ")");
                Assert.True(await WaitUntilAsync(() => Count(seen) == 3), "cổng nghe dựng lại chưa được bỏ cờ");

                Assert.Equal(200, (await RawHttp.RpcAsync(server.Port, "ping")).Status);
                Assert.Equal(4, Count(seen));
                lock (seen)
                {
                    Assert.Equal(4, seen.Distinct().Count());
                }

                Assert.Null(server.InheritanceFailureReason);
            }
        }

        [Fact]
        public async Task FailingToDisableInheritance_IsReportedOnce_AndTheServerStillServes()
        {
            var reasons = new List<string>();
            using (var server = new McpHttpServer(new McpServerTests.FakeTools(), McpToken.FromValue(RawHttp.Token)))
            {
                server.DisableInheritance = _ => "lỗi thử";
                server.InheritanceFailed += _ => throw new InvalidOperationException("bên nghe hỏng");
                server.InheritanceFailed += reasons.Add;
                server.Start();

                Assert.Equal(200, (await RawHttp.RpcAsync(server.Port, "ping")).Status);
                Assert.Equal(200, (await RawHttp.RpcAsync(server.Port, "ping")).Status);
                Assert.Equal("lỗi thử", server.InheritanceFailureReason);
                Assert.Equal(new[] { "lỗi thử" }, reasons);
                Assert.True(server.IsRunning);
                Assert.Null(server.FaultReason);
            }
        }

        private static int Count(List<Socket> sockets)
        {
            lock (sockets)
            {
                return sockets.Count;
            }
        }

        private static McpHttpServer NewServer()
        {
            var options = new McpServerOptions
            {
                // Dài hơn mọi hạn chờ của test: kết nối đang mở chỉ được đóng vì Stop, không vì hết giờ nhận.
                ReceiveTimeout = TimeSpan.FromMinutes(5),
                ListenerRestartDelay = TimeSpan.FromMilliseconds(50),
                ListenerRestartAttempts = 1 + (int)((McpLimits.ListenerRestartAttempts - 1) * McpLimits.ListenerRestartDelay.TotalMilliseconds / 50),
            };
            var server = new McpHttpServer(new McpServerTests.FakeTools(), McpToken.FromValue(RawHttp.Token), options);
            server.Start();
            return server;
        }

        private async Task AssertPortIsClosedByStopWithALiveChild(McpHttpServer server)
        {
            int port = server.Port;
            IChildProcess child = await StartChildAsync();
            try
            {
                server.Stop();

                // Mỗi việc đúng một lần, không thử lại.
                string connect = await ConnectOnceAsync(port);
                string bind = BindOnce(port);

                Assert.False(child.Exited.IsCompleted, "tiến trình con phải còn sống lúc kiểm");
                Assert.True(connect == SocketError.ConnectionRefused.ToString() && bind == "ok",
                    "đã Stop, tiến trình con còn sống: nối vào cổng cũ = " + connect + " (cần ConnectionRefused); mở lại cổng = " + bind + " (cần ok)");
            }
            finally
            {
                await KillAsync(child);
            }
        }

        /// <summary>Chạy claude giả bằng bộ chạy thật của add-in (ống stdin / stdout / stderr), chờ nó báo đã chạy rồi để nó ngủ.</summary>
        private async Task<IChildProcess> StartChildAsync()
        {
            string scenario = Path.Combine(_temp.Path, "ngu-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(scenario, "@say san-sang\n@sleep 120000\n", new UTF8Encoding(false));
            ClaudeProgram program = RealProcessTests.FakeClaude(scenario);
            var spec = new ProcessStartSpec(program.FileName, program.With(Array.Empty<string>())) { KillTreeOnClose = true };

            IChildProcess child = new SystemProcessLauncher().Start(spec);
            bool ready = false;
            try
            {
                Task<string?> line = new StreamReader(child.StandardOutput!, new UTF8Encoding(false)).ReadLineAsync();
                Assert.True(line == await Task.WhenAny(line, Task.Delay(Limit)), "tiến trình con không báo đã chạy");
                Assert.Contains("san-sang", await line);
                ready = true;
                return child;
            }
            finally
            {
                if (!ready)
                {
                    await KillAsync(child);
                }
            }
        }

        private static async Task KillAsync(IChildProcess child)
        {
            try
            {
                child.KillTree();
                await Task.WhenAny(child.Exited, Task.Delay(Limit));
            }
            finally
            {
                child.Dispose();
            }
        }

        private static async Task<string> ConnectOnceAsync(int port)
        {
            using (var client = new TcpClient())
            {
                Task connect = client.ConnectAsync(IPAddress.Loopback, port);
                if (connect != await Task.WhenAny(connect, Task.Delay(Limit)))
                {
                    return "quá hạn chờ";
                }

                try
                {
                    await connect;
                    return "nối được";
                }
                catch (SocketException ex)
                {
                    return ex.SocketErrorCode.ToString();
                }
            }
        }

        private static string BindOnce(int port)
        {
            var listener = new TcpListener(IPAddress.Loopback, port) { ExclusiveAddressUse = true };
            try
            {
                listener.Start();
                return "ok";
            }
            catch (SocketException ex)
            {
                return ex.SocketErrorCode.ToString();
            }
            finally
            {
                listener.Stop();
            }
        }

        private static int AcceptedClients(McpHttpServer server)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            object gate = typeof(McpHttpServer).GetField("_gate", flags)!.GetValue(server)!;
            var clients = (IEnumerable)typeof(McpHttpServer).GetField("_clients", flags)!.GetValue(server)!;
            lock (gate)
            {
                int count = 0;
                foreach (object _ in clients)
                {
                    count++;
                }

                return count;
            }
        }

        private static async Task<bool> WaitUntilAsync(Func<bool> condition)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (watch.Elapsed < Limit)
            {
                if (condition())
                {
                    return true;
                }

                await Task.Delay(20);
            }

            return condition();
        }
    }
}
