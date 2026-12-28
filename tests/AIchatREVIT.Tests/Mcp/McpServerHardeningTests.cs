using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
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
        public void TokenComparison_DoesNotStopAtTheFirstWrongCharacter()
        {
            // So mã phải đi hết mọi byte dù sai ở đâu, để thời gian trả lời không lộ mã đúng tới ký tự nào. Đo thời gian trên
            // máy CI dùng chung quá nhiễu (đã thử, chập chờn), nên kiểm cấu trúc của vòng so: không return / break bên
            // trong, chạy theo độ dài mã đúng, so độ dài bằng phép XOR chứ không trả sớm.
            string code = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Mcp", "McpToken.cs"));
            int method = code.IndexOf("public bool Matches(", StringComparison.Ordinal);
            Assert.True(method > 0);
            int loop = code.IndexOf("for (", method, StringComparison.Ordinal);
            int after = code.IndexOf("return difference == 0;", loop, StringComparison.Ordinal);
            Assert.True(loop > 0 && after > loop, "Matches phải so trong một vòng rồi mới trả kết quả");
            string body = code.Substring(loop, after - loop);
            Assert.DoesNotContain("return", body);
            Assert.DoesNotContain("break", body);
            Assert.Contains("i < _bytes.Length", body);
            Assert.Contains("difference |=", body);
            string beforeLoop = code.Substring(method, loop - method);
            Assert.Contains("other.Length ^ _bytes.Length", beforeLoop);
            Assert.Single(Regex.Matches(beforeLoop, @"\breturn\b")); // chỉ "candidate == null"

            // Và vẫn đúng về chức năng: sai ở đầu, giữa, cuối, thiếu, thừa một ký tự đều không khớp.
            McpToken token = McpToken.Generate();
            string value = token.Value;
            Assert.True(token.Matches(value));
            foreach (int position in new[] { 0, value.Length / 2, value.Length - 1 })
            {
                char[] chars = value.ToCharArray();
                chars[position] = chars[position] == 'A' ? 'B' : 'A';
                Assert.False(token.Matches(new string(chars)));
            }

            Assert.False(token.Matches(value.Substring(1)));
            Assert.False(token.Matches(value + "A"));
            Assert.False(token.Matches(string.Empty));
            Assert.False(token.Matches(null));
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
        public async Task EarlyRefusal_IsStillReadable_WhileTheClientIsStillSendingTheBody()
        {
            // Server từ chối ngay sau header (401) khi thân chưa gửi xong. Đóng thẳng thì hệ điều hành gửi RST vì còn dữ
            // liệu chưa đọc, máy khách mất câu trả lời (gặp trên CI Windows). Server phải đọc bỏ phần còn lại rồi mới đóng.
            //
            // Bước test tổng thể (test này chập chờn trên CI Windows: "connection aborted" ở đợt gửi thứ hai): server chung của
            // lớp test đặt ReceiveTimeout 1 giây cho các test máy khách chậm, mà thời gian đọc bỏ bị chặn bởi đúng hạn đó; máy
            // CI bận thì máy khách (chờ bằng Task.Delay trên thread pool đang đầy) gửi chậm quá 1 giây và server đóng giữa
            // chừng. Test này dùng server riêng với số thật của add-in (ReceiveTimeout, CloseLinger mặc định), và phía máy
            // khách chờ / gửi bằng lời gọi đồng bộ trên socket, không phụ thuộc thread pool.
            var server = new McpHttpServer(_tools, McpToken.FromValue(RawHttp.Token), new McpServerOptions { MaxBodyBytes = 64 * 1024 });
            server.Start();
            try
            {
                string head = "POST /mcp HTTP/1.1\r\nHost: 127.0.0.1:" + server.Port + "\r\nAuthorization: Bearer wrong"
                    + "\r\nContent-Type: application/json\r\nContent-Length: 60000\r\n\r\n";
                using (var client = new TcpClient())
                {
                    await client.ConnectAsync("127.0.0.1", server.Port);
                    NetworkStream stream = client.GetStream();
                    byte[] first = Encoding.ASCII.GetBytes(head + new string(' ', 100));
                    stream.Write(first, 0, first.Length);

                    // Chờ tới khi câu trả lời 401 đã tới (server đã trả lời và đang đọc bỏ), chờ ngay trên socket.
                    Assert.True(client.Client.Poll((int)TimeSpan.FromSeconds(10).TotalMilliseconds * 1000, SelectMode.SelectRead), "server phải trả lời 401 ngay sau header");
                    Assert.True(client.Available > 0, "server phải trả lời 401 ngay sau header");

                    // Gửi phần còn lại thành hai đợt: server đã đóng hẳn thì đợt đầu nhận RST, đợt sau ném lỗi (cả trên Linux).
                    byte[] rest = Encoding.ASCII.GetBytes(new string(' ', 30000 - 50));
                    stream.Write(rest, 0, rest.Length);
                    Thread.Sleep(50);
                    stream.Write(rest, 0, rest.Length);
                    HttpReply reply = await RawHttp.ReadReplyAsync(stream, TimeSpan.FromSeconds(5));
                    Assert.Equal(401, reply.Status);
                }
            }
            finally
            {
                server.Dispose();
            }

            Assert.Equal(0, _tools.Calls);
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
                // 8 giây (không phải 3): kiểm "đầy chỗ thì 503" xảy ra sau khi dò thấy 503, máy CI Windows bận có lúc chậm quá hạn
                // nhận nên hai kết nối im lặng bị cắt giữa hai lần kiểm và yêu cầu lại được phục vụ (CI 10/12/2026). Vẫn kiểm đủ
                // việc cắt kết nối im lặng sau hạn này.
                ReceiveTimeout = TimeSpan.FromSeconds(8),
            }))
            {
                server.Start();
                var idle = new List<TcpClient>();
                try
                {
                    var sinceConnect = Stopwatch.StartNew();
                    for (int i = 0; i < 2; i++)
                    {
                        var client = new TcpClient();
                        await client.ConnectAsync("127.0.0.1", server.Port);
                        idle.Add(client);
                    }

                    // Chờ server nhận đủ hai kết nối im lặng (dò bằng ping, không chạy lệnh), không chờ một khoảng cố định:
                    // máy CI bận có lúc server chưa nhận xong sau 200 ms nên yêu cầu được phục vụ (CI 09/12/2026, net8.0).
                    int probe = 0;
                    while (probe != 503 && sinceConnect.Elapsed < TimeSpan.FromSeconds(6))
                    {
                        await Task.Delay(50);
                        probe = (await RawHttp.RpcAsync(server.Port, "ping")).Status;
                    }

                    Assert.Equal(503, probe);
                    // Đầy chỗ: 503 (server đọc bỏ yêu cầu rồi mới đóng, nên Windows không xoá câu trả lời bằng RST), lệnh không chạy.
                    HttpReply full = await RawHttp.RpcAsync(server.Port, "tools/call", JsonParser.Parse("{\"name\":\"echo\"}"));
                    Assert.Equal(503, full.Status);
                    Assert.Equal(0, _tools.Calls);

                    // Hết thời gian nhận: hai kết nối im lặng bị cắt, yêu cầu thật lại được phục vụ.
                    // Trần tính từ lúc bắt đầu kết nối, ngắn hơn hạn nhận mặc định 1 giây: server bỏ qua ReceiveTimeout ở trên thì không
                    // thể cắt kịp trước trần, test đỏ. Không lấy 10 giây tính từ đây: chỉ còn dư khoảng 2 giây so với hạn 8 giây, nhóm
                    // luồng nghẽn vài giây là hết giờ trước khi server kịp cắt (CI 22/12/2026, nhận 503).
                    TimeSpan limit = McpLimits.ReceiveTimeout - TimeSpan.FromSeconds(1);
                    int status = 0;
                    while (status != 200 && sinceConnect.Elapsed < limit)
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
                    // Cổng cũ không còn dùng được cho mã cũ. Không dựa may rủi: test khác chạy song song có thể vừa mở server đúng cổng
                    // này (hệ điều hành cấp lại cổng). Khi đó ai trả lời cũng phải từ chối mã cũ (401), tuyệt đối không 200.
                    bool connected;
                    try
                    {
                        using (var client = new TcpClient())
                        {
                            await client.ConnectAsync("127.0.0.1", oldPort);
                        }

                        connected = true;
                    }
                    catch (SocketException)
                    {
                        connected = false; // bị từ chối kết nối: đúng như mong đợi
                    }

                    if (connected)
                    {
                        try
                        {
                            Assert.Equal(401, (await Send(oldPort, first)).Status);
                        }
                        catch (Exception ex) when (ex is SocketException || ex is IOException)
                        {
                            // Server lạ đóng cổng giữa chừng: cũng là mã cũ không dùng được.
                        }
                    }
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
    }

    /// <summary>
    /// Đo thời gian tắt server nên chạy một mình: <see cref="McpHttpServer.Stop"/> chờ vòng nhận tối đa 5 giây, mà vòng nhận cần
    /// một luồng của thread pool để thoát. Chạy song song, test khác giữ hết luồng pool thì phép đo dưới 5 giây đỏ oan.
    /// </summary>
    [Collection(McpSlowClientCollection.Name)]
    public sealed class McpServerStopTests
    {
        [Fact]
        public async Task StopWithIdleConnectionsOpen_IsQuick()
        {
            var server = new McpHttpServer(new McpServerTests.FakeTools(), McpToken.FromValue(RawHttp.Token), new McpServerOptions { ReceiveTimeout = TimeSpan.FromSeconds(30) });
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
    }

    internal static class LetExtensions
    {
        public static void Let<T>(this T value, Action<T> action) => action(value);
    }
}
