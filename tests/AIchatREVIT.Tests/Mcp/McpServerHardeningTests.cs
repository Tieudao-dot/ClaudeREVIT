using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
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
    /// Bước test giai đoạn 3: thử phá MCP server từ phía một tiến trình lạ trên cùng máy: mã gần đúng, khung HTTP nói dối,
    /// giữ kết nối không gửi gì, gửi dồn hai yêu cầu, đường dẫn lách, tắt rồi bật lại; mã Bearer không lọt ra câu trả lời nào.
    /// </summary>
    public sealed class McpServerHardeningTests : IDisposable
    {
        private readonly McpServerTests.FakeTools _tools = new McpServerTests.FakeTools();
        private readonly McpHttpServer _server;

        public McpServerHardeningTests()
        {
            _server = new McpHttpServer(_tools, McpToken.FromValue(RawHttp.Token), new McpServerOptions
            {
                ReceiveTimeout = TimeSpan.FromSeconds(1),
                DisconnectPollInterval = TimeSpan.FromMilliseconds(50),
                MaxBodyBytes = 64 * 1024,
            });
            _server.Start();
        }

        private int Port => _server.Port;

        public void Dispose() => _server.Dispose();

        [Fact]
        public async Task TokenWithOneWrongCharacter_IsRefused_AtEveryPosition()
        {
            string body = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"echo\"}}";
            foreach (int position in new[] { 0, RawHttp.Token.Length / 2, RawHttp.Token.Length - 1 })
            {
                char[] chars = RawHttp.Token.ToCharArray();
                chars[position] = chars[position] == 'A' ? 'B' : 'A';
                HttpReply reply = await RawHttp.PostAsync(Port, body, new Dictionary<string, string> { ["Authorization"] = "Bearer " + new string(chars) });
                Assert.Equal(401, reply.Status);
            }

            Assert.Equal(0, _tools.Calls);
        }

        [Fact]
        public void TokenComparison_TakesTheSameTimeWhereverTheMismatchIs()
        {
            // So sánh không dừng ở ký tự sai đầu tiên: sai ở đầu hay ở cuối tốn thời gian như nhau (đo thô, nhiều vòng).
            McpToken token = McpToken.Generate();
            string value = token.Value;
            string wrongFirst = (value[0] == 'A' ? "B" : "A") + value.Substring(1);
            string wrongLast = value.Substring(0, value.Length - 1) + (value[value.Length - 1] == 'A' ? "B" : "A");
            for (int i = 0; i < 20000; i++)
            {
                token.Matches(wrongFirst);
                token.Matches(wrongLast);
            }

            // Lấy trung vị 7 lần đo xen kẽ cho đỡ nhiễu; so sánh dừng sớm sẽ chênh hàng chục lần, ngưỡng 3 lần vẫn bắt được.
            var ratios = new List<double>();
            for (int round = 0; round < 7; round++)
            {
                double first = Measure(() => token.Matches(wrongFirst));
                double last = Measure(() => token.Matches(wrongLast));
                ratios.Add(first / last);
            }

            ratios.Sort();
            Assert.InRange(ratios[ratios.Count / 2], 1.0 / 3, 3.0);
        }

        [Fact]
        public async Task TheToken_NeverAppearsInAnyReply()
        {
            string port = Port.ToString(CultureInfo.InvariantCulture);
            var requests = new List<byte[]>
            {
                RawHttp.BuildPost(Port, "{bad json"),
                RawHttp.BuildPost(Port, "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"nope\"}"),
                RawHttp.BuildPost(Port, "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"boom\"}}"),
                RawHttp.BuildPost(Port, "{}", new Dictionary<string, string> { ["Host"] = "evil.example:" + port }),
                RawHttp.BuildPost(Port, "{}", new Dictionary<string, string> { ["Origin"] = "http://evil.example" }),
                RawHttp.BuildPost(Port, "{}", new Dictionary<string, string> { ["Authorization"] = "Bearer " + RawHttp.Token + "x" }),
                RawHttp.BuildPost(Port, "{}", new Dictionary<string, string> { ["Content-Type"] = "text/plain" }),
                RawHttp.BuildPost(Port, "{}", path: "/other"),
                Encoding.ASCII.GetBytes("GET /mcp HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nAuthorization: Bearer " + RawHttp.Token + "\r\n\r\n"),
            };
            foreach (byte[] request in requests)
            {
                HttpReply reply = await RawHttp.SendAsync(Port, request);
                Assert.NotEqual(0, reply.Status);
                Assert.False(reply.ToString().Contains(RawHttp.Token), "lộ mã trong: " + reply.ToString().Replace(RawHttp.Token, "<TOKEN>"));
            }

            // (Tên lệnh lạ do Claude gửi được nhắc lại trong lỗi: đó là chữ Claude tự gửi, nên không thuộc phép thử này.)
            Assert.Equal("McpToken(***)", McpToken.FromValue(RawHttp.Token).ToString());
        }

        [Fact]
        public async Task ContentLengthLargerThanTheBody_TimesOut_ToolNeverRuns()
        {
            string body = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"echo\"}}";
            string request = "POST /mcp HTTP/1.1\r\nHost: 127.0.0.1:" + Port + "\r\nAuthorization: Bearer " + RawHttp.Token
                + "\r\nContent-Type: application/json\r\nContent-Length: " + (body.Length + 50) + "\r\n\r\n" + body;
            var watch = Stopwatch.StartNew();
            HttpReply reply = await RawHttp.SendAsync(Port, Encoding.ASCII.GetBytes(request), TimeSpan.FromSeconds(10));
            Assert.Equal(0, reply.Status); // đóng sau thời gian nhận, không trả lời
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(8));
            Assert.Equal(0, _tools.Calls);
        }

        [Fact]
        public async Task ContentLengthSmallerThanTheBody_IsAParseError_ToolNeverRuns()
        {
            string body = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"echo\"}}";
            string request = "POST /mcp HTTP/1.1\r\nHost: 127.0.0.1:" + Port + "\r\nAuthorization: Bearer " + RawHttp.Token
                + "\r\nContent-Type: application/json\r\nContent-Length: " + (body.Length - 5) + "\r\n\r\n" + body;
            HttpReply reply = await RawHttp.SendAsync(Port, Encoding.ASCII.GetBytes(request));
            Assert.Equal(400, reply.Status);
            Assert.Equal(0, _tools.Calls);
        }

        [Theory]
        [InlineData("Content-Length: 10\r\nContent-Length: 20")]
        [InlineData("Content-Length: +10")]
        [InlineData("Content-Length: -1")]
        [InlineData("Content-Length: 1e3")]
        [InlineData("Content-Length: 99999999999999999999")]
        [InlineData("Content-Length: 10\r\nTransfer-Encoding: chunked")]
        public async Task AmbiguousFraming_IsRefused(string framing)
        {
            string request = "POST /mcp HTTP/1.1\r\nHost: 127.0.0.1:" + Port + "\r\nAuthorization: Bearer " + RawHttp.Token
                + "\r\nContent-Type: application/json\r\n" + framing + "\r\n\r\n{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}";
            Assert.Equal(411, (await RawHttp.SendAsync(Port, Encoding.ASCII.GetBytes(request))).Status);
        }

        [Fact]
        public async Task TwoRequestsInOneConnection_OnlyTheFirstIsServed()
        {
            byte[] one = RawHttp.BuildPost(Port, "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"echo\",\"arguments\":{\"text\":\"a\"}}}");
            byte[] two = RawHttp.BuildPost(Port, "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/call\",\"params\":{\"name\":\"echo\",\"arguments\":{\"text\":\"b\"}}}");
            HttpReply reply = await RawHttp.SendAsync(Port, one.Concat(two).ToArray());
            Assert.Equal(200, reply.Status);
            Assert.Equal(1, reply.Json["id"].AsInt64);
            Assert.Contains("Connection: close", reply.Head);
            await Task.Delay(200);
            Assert.Equal(1, _tools.Calls);
        }

        [Theory]
        [InlineData("http://127.0.0.1:{port}/mcp")]
        [InlineData("/mcp/../mcp")]
        [InlineData("/MCP")]
        [InlineData("//mcp")]
        [InlineData("/mcp/")]
        [InlineData("/mcp%2f")]
        public async Task OtherSpellingsOfThePath_AreNotTheEndpoint(string path)
        {
            byte[] request = RawHttp.BuildPost(Port, "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"echo\"}}",
                path: path.Replace("{port}", Port.ToString(CultureInfo.InvariantCulture)));
            Assert.Equal(404, (await RawHttp.SendAsync(Port, request)).Status);
            Assert.Equal(0, _tools.Calls);
        }

        [Theory]
        [InlineData("Host", "127.0.0.1")]
        [InlineData("Host", "localhost")]
        [InlineData("Host", "127.0.0.1.:{port}")]
        [InlineData("Host", "localhost.evil.example:{port}")]
        [InlineData("Host", "[::1]:{port}")]
        [InlineData("Origin", "https://127.0.0.1:{port}")]
        [InlineData("Origin", "http://127.0.0.1:{port}.evil.example")]
        [InlineData("Origin", "file://")]
        public async Task LookalikeHostOrOrigin_Is403(string header, string value)
        {
            var headers = new Dictionary<string, string> { [header] = value.Replace("{port}", Port.ToString(CultureInfo.InvariantCulture)) };
            HttpReply reply = await RawHttp.PostAsync(Port, "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"echo\"}}", headers);
            Assert.Equal(403, reply.Status);
            Assert.Equal(0, _tools.Calls);
        }

        [Fact]
        public async Task OversizedHead_IsRefused_WithoutReadingForever()
        {
            string request = "POST /mcp HTTP/1.1\r\nHost: 127.0.0.1:" + Port + "\r\nX-Pad: " + new string('a', McpLimits.MaxHeaderBytes + 100) + "\r\n\r\n";
            HttpReply reply = await RawHttp.SendAsync(Port, Encoding.ASCII.GetBytes(request), TimeSpan.FromSeconds(10));
            Assert.Equal(400, reply.Status);
            Assert.True(_server.IsRunning);
        }

        [Fact]
        public async Task IdleConnections_AreCut_AndTheServerRecovers()
        {
            using (var server = new McpHttpServer(_tools, McpToken.FromValue(RawHttp.Token), new McpServerOptions
            {
                MaxConcurrentConnections = 2,
                ReceiveTimeout = TimeSpan.FromSeconds(1),
            }))
            {
                server.Start();
                var idle = new List<TcpClient>();
                try
                {
                    for (int i = 0; i < 2; i++)
                    {
                        var client = new TcpClient();
                        await client.ConnectAsync("127.0.0.1", server.Port);
                        idle.Add(client);
                    }

                    await Task.Delay(200);
                    // Đầy chỗ: bị từ chối (503, hoặc kết nối bị đóng trước khi kịp đọc câu trả lời), lệnh không chạy.
                    HttpReply full = await RawHttp.RpcAsync(server.Port, "tools/call", JsonParser.Parse("{\"name\":\"echo\"}"));
                    Assert.True(full.Status == 503 || full.Status == 0, "lúc đầy chỗ: " + full.Status);
                    Assert.Equal(0, _tools.Calls);

                    // Hết thời gian nhận: hai kết nối im lặng bị cắt, yêu cầu thật lại được phục vụ.
                    var watch = Stopwatch.StartNew();
                    int status = 0;
                    while (status != 200 && watch.Elapsed < TimeSpan.FromSeconds(10))
                    {
                        await Task.Delay(250);
                        status = (await RawHttp.RpcAsync(server.Port, "ping")).Status;
                    }

                    Assert.Equal(200, status);
                    foreach (TcpClient client in idle)
                    {
                        byte[] buffer = new byte[16];
                        Task<int> read = client.GetStream().ReadAsync(buffer, 0, buffer.Length);
                        Assert.True(await Task.WhenAny(read, Task.Delay(5000)) == read, "kết nối im lặng chưa bị đóng");
                    }
                }
                finally
                {
                    foreach (TcpClient client in idle)
                    {
                        client.Dispose();
                    }
                }
            }
        }

        [Fact]
        public async Task StopWithIdleConnectionsOpen_IsQuick()
        {
            var server = new McpHttpServer(_tools, McpToken.FromValue(RawHttp.Token), new McpServerOptions { ReceiveTimeout = TimeSpan.FromSeconds(30) });
            server.Start();
            using (var client = new TcpClient())
            {
                await client.ConnectAsync("127.0.0.1", server.Port);
                await Task.Delay(100);
                var watch = Stopwatch.StartNew();
                server.Dispose();
                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), "tắt server bị kết nối im lặng giữ lại");
            }
        }

        [Fact]
        public async Task RestartedServer_HasNewPortAndToken_OldTokenIsUseless()
        {
            McpToken first = McpToken.Generate();
            McpToken second = McpToken.Generate();
            Assert.NotEqual(first.Value, second.Value);

            int oldPort;
            using (var a = new McpHttpServer(_tools, first))
            {
                a.Start();
                oldPort = a.Port;
                Assert.Equal(200, (await Send(a.Port, first)).Status);
            }

            using (var b = new McpHttpServer(_tools, second))
            {
                b.Start();
                Assert.Equal(401, (await Send(b.Port, first)).Status);
                Assert.Equal(200, (await Send(b.Port, second)).Status);
                if (b.Port != oldPort)
                {
                    await Assert.ThrowsAnyAsync<SocketException>(async () =>
                    {
                        using (var client = new TcpClient())
                        {
                            await client.ConnectAsync("127.0.0.1", oldPort);
                        }
                    });
                }
            }

            Assert.Throws<ObjectDisposedException>(() => new McpHttpServer(_tools, first).Let(s => { s.Dispose(); s.Start(); }));
        }

        [Fact]
        public void ConfigFile_LivesInTheAddinDataFolder_AndHoldsNoOtherSecrets()
        {
            string root = Path.Combine(Path.GetTempPath(), "aichatrevit-mcp-" + Guid.NewGuid().ToString("N"));
            try
            {
                McpToken token = McpToken.Generate();
                using (McpClientConfigFile file = McpClientConfigFile.Write(root, "http://127.0.0.1:5/mcp", token, TimeSpan.FromMinutes(5)))
                {
                    Assert.Equal(Path.Combine(root, McpClientConfigFile.FolderName), Path.GetDirectoryName(file.Path));
                    string text = File.ReadAllText(file.Path);
                    Assert.Contains("Bearer " + token.Value, text);
                    Assert.DoesNotContain(token.Value, file.Path);
                    Assert.Empty(Directory.GetFiles(Path.Combine(root, McpClientConfigFile.FolderName), "*.tmp"));
                    JsonValue server = JsonParser.Parse(text)["mcpServers"]["aichatrevit"];
                    Assert.Equal(new[] { "type", "url", "headers", "timeout", "alwaysLoad" }, server.Properties.Select(p => p.Key));
                }

                Assert.Empty(Directory.GetFiles(Path.Combine(root, McpClientConfigFile.FolderName)));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        private static Task<HttpReply> Send(int port, McpToken token) =>
            RawHttp.PostAsync(port, "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}", new Dictionary<string, string> { ["Authorization"] = "Bearer " + token.Value });

        private static double Measure(Action action)
        {
            const int rounds = 50000;
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < rounds; i++)
            {
                action();
            }

            return watch.Elapsed.TotalMilliseconds;
        }
    }

    internal static class LetExtensions
    {
        public static void Let<T>(this T value, Action<T> action) => action(value);
    }
}
