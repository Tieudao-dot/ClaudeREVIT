using System;
using System.Collections.Generic;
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
    /// <summary>Nhóm test chạy một mình, không song song với test khác.</summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class McpSlowClientCollection
    {
        public const string Name = "MCP máy khách chậm";
    }

    /// <summary>
    /// Máy khách gửi dở rồi im: server cắt sau hạn nhận. Test đo bằng thời gian thật nên để lớp riêng, chạy một mình.
    /// </summary>
    [Collection(McpSlowClientCollection.Name)]
    public sealed class McpSlowClientTests
    {
        [Fact]
        public async Task SlowClient_IsDisconnected_AfterReceiveTimeout()
        {
            var options = new McpServerOptions { ReceiveTimeout = TimeSpan.FromSeconds(2) };
            using (var server = new McpHttpServer(new McpServerTests.FakeTools(), McpToken.FromValue(RawHttp.Token), options))
            using (var client = new TcpClient())
            {
                server.Start();
                await client.ConnectAsync("127.0.0.1", server.Port);
                NetworkStream stream = client.GetStream();
                byte[] partial = Encoding.ASCII.GetBytes("POST /mcp HTTP/1.1\r\nHost: 127.0.0.1:" + server.Port + "\r\n");
                await stream.WriteAsync(partial, 0, partial.Length);
                // Máy khách chờ 14 giây, phải NHỎ HƠN hạn nhận mặc định của server (McpLimits.ReceiveTimeout = 15 giây):
                // chờ từ 15 giây trở lên thì server bỏ qua hạn 2 giây ở trên mà test vẫn đạt.
                HttpReply reply = await RawHttp.ReadReplyAsync(stream, TimeSpan.FromSeconds(14));
                Assert.Equal(0, reply.Status); // đóng, không trả lời
            }
        }
    }

    /// <summary>
    /// MCP server đầu-cuối qua HTTP thật trên 127.0.0.1: bắt tay, liệt kê lệnh, gọi lệnh giả, các lớp từ chối (mã Bearer,
    /// Host, Origin, thân hỏng / quá lớn, phương thức), gọi đồng thời, huỷ khi Claude Code đóng kết nối, tắt server.
    /// </summary>
    public sealed class McpServerTests : IDisposable
    {
        private readonly FakeTools _tools = new FakeTools();
        private readonly McpHttpServer _server;

        public McpServerTests()
        {
            _server = new McpHttpServer(_tools, McpToken.FromValue(RawHttp.Token), new McpServerOptions
            {
                Instructions = "Lengths are in millimetres.",
                ServerVersion = "9.9.9",
                ReceiveTimeout = TimeSpan.FromSeconds(2),
                DisconnectPollInterval = TimeSpan.FromMilliseconds(50),
                MaxBodyBytes = 64 * 1024,
            });
            _server.Start();
        }

        private int Port => _server.Port;

        public void Dispose() => _server.Dispose();

        [Fact]
        public void Server_ListensOnLoopback_RandomPort()
        {
            Assert.True(_server.IsRunning);
            Assert.NotEqual(0, Port);
            Assert.Equal("http://127.0.0.1:" + Port + "/mcp", _server.Url);
        }

        [Fact]
        public async Task LegacyHandshake_ListTools_CallTool()
        {
            HttpReply init = await RawHttp.RpcAsync(Port, "initialize", JsonValue.NewObject()
                .Add("protocolVersion", "2025-06-18")
                .Add("capabilities", JsonValue.NewObject())
                .Add("clientInfo", JsonValue.NewObject().Add("name", "claude-code").Add("version", "2.1.340")));
            Assert.Equal(200, init.Status);
            Assert.Contains("Content-Type: application/json", init.Head);
            Assert.DoesNotContain("Mcp-Session-Id", init.Head, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Access-Control", init.Head, StringComparison.OrdinalIgnoreCase);
            JsonValue result = init.Json["result"];
            Assert.Equal(1, init.Json["id"].AsInt64);
            Assert.Equal("2025-06-18", result["protocolVersion"].AsString);
            Assert.Equal("aichatrevit", result["serverInfo"]["name"].AsString);
            Assert.Equal("9.9.9", result["serverInfo"]["version"].AsString);
            Assert.Equal(JsonKind.Object, result["capabilities"]["tools"].Kind);
            Assert.Equal("Lengths are in millimetres.", result["instructions"].AsString);

            HttpReply initialized = await RawHttp.PostAsync(Port, "{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}",
                new Dictionary<string, string> { ["MCP-Protocol-Version"] = "2025-06-18" });
            Assert.Equal(202, initialized.Status);
            Assert.Equal(string.Empty, initialized.Body);

            HttpReply list = await RawHttp.PostAsync(Port, "{\"jsonrpc\":\"2.0\",\"id\":\"a\",\"method\":\"tools/list\"}",
                new Dictionary<string, string> { ["MCP-Protocol-Version"] = "2025-06-18" });
            Assert.Equal(200, list.Status);
            Assert.Equal("a", list.Json["id"].AsString);
            string[] names = list.Json["result"]["tools"].Items.Select(t => t["name"].AsString!).ToArray();
            Assert.Equal(new[] { "echo", "slow", "boom" }, names);
            JsonValue echo = list.Json["result"]["tools"][0];
            Assert.Equal("object", echo["inputSchema"]["type"].AsString);
            Assert.True(echo["annotations"]["readOnlyHint"].AsBoolean);
            Assert.True(list.Json["result"]["resultType"].IsMissing, "kiểu cũ không có resultType");

            HttpReply call = await RawHttp.RpcAsync(Port, "tools/call", JsonValue.NewObject()
                .Add("name", "echo").Add("arguments", JsonValue.NewObject().Add("text", "Xin chào ✓")), id: 7);
            Assert.Equal(200, call.Status);
            JsonValue callResult = call.Json["result"];
            Assert.False(callResult["isError"].AsBoolean);
            Assert.Equal("text", callResult["content"][0]["type"].AsString);
            Assert.Equal("echo: Xin chào ✓", callResult["content"][0]["text"].AsString);
        }

        [Fact]
        public async Task Initialize_UnknownVersion_AnswersLatestLegacy()
        {
            HttpReply init = await RawHttp.RpcAsync(Port, "initialize", JsonValue.NewObject().Add("protocolVersion", "1999-01-01"));
            Assert.Equal("2025-11-25", init.Json["result"]["protocolVersion"].AsString);
        }

        [Fact]
        public async Task Ping_AnswersEmptyObject()
        {
            HttpReply ping = await RawHttp.RpcAsync(Port, "ping");
            Assert.Equal(200, ping.Status);
            Assert.Equal(JsonKind.Object, ping.Json["result"].Kind);
            Assert.Equal(0, ping.Json["result"].Count);
        }

        [Fact]
        public async Task ToolErrors_AreToolResults_UnknownTool_IsProtocolError()
        {
            HttpReply boom = await RawHttp.RpcAsync(Port, "tools/call", JsonValue.NewObject().Add("name", "boom"));
            Assert.Equal(200, boom.Status);
            Assert.True(boom.Json["result"]["isError"].AsBoolean);
            Assert.DoesNotContain("secret", boom.Body);

            HttpReply unknown = await RawHttp.RpcAsync(Port, "tools/call", JsonValue.NewObject().Add("name", "run_python"));
            Assert.Equal(McpProtocol.InvalidParams, unknown.Json["error"]["code"].AsInt64);
            Assert.Contains("echo", unknown.Json["error"]["message"].AsString);

            HttpReply badArgs = await RawHttp.RpcAsync(Port, "tools/call", JsonValue.NewObject().Add("name", "echo").Add("arguments", "x"));
            Assert.Equal(McpProtocol.InvalidParams, badArgs.Json["error"]["code"].AsInt64);

            HttpReply noName = await RawHttp.RpcAsync(Port, "tools/call", JsonValue.NewObject());
            Assert.Equal(McpProtocol.InvalidParams, noName.Json["error"]["code"].AsInt64);

            HttpReply method = await RawHttp.RpcAsync(Port, "resources/list");
            Assert.Equal(200, method.Status);
            Assert.Equal(McpProtocol.MethodNotFound, method.Json["error"]["code"].AsInt64);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("Bearer wrong")]
        [InlineData("Bearer ")]
        [InlineData("Basic dGVzdA==")]
        [InlineData("Bearer test-token-0123456789abcdefghijklmnopqrstuv")] // thiếu ký tự cuối
        [InlineData("Bearer test-token-0123456789abcdefghijklmnopqrstuvwx")] // thừa ký tự
        public async Task MissingOrWrongBearer_Is401_AndToolNeverRuns(string? authorization)
        {
            var headers = new Dictionary<string, string>();
            if (authorization != null)
            {
                headers["Authorization"] = authorization;
            }

            string body = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"echo\"}}";
            HttpReply reply = await RawHttp.PostAsync(Port, body, headers, auth: authorization != null);
            Assert.Equal(401, reply.Status);
            Assert.Contains("WWW-Authenticate: Bearer", reply.Head);
            Assert.DoesNotContain(RawHttp.Token, reply.Body);
            Assert.Equal(0, _tools.Calls);
        }

        [Fact]
        public async Task BearerScheme_IsCaseInsensitive()
        {
            HttpReply reply = await RawHttp.PostAsync(Port, "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}",
                new Dictionary<string, string> { ["Authorization"] = "bearer " + RawHttp.Token });
            Assert.Equal(200, reply.Status);
        }

        [Theory]
        [InlineData("Origin", "http://evil.example")]
        [InlineData("Origin", "null")]
        [InlineData("Origin", "http://127.0.0.1:1")]
        [InlineData("Host", "evil.example")]
        [InlineData("Host", "evil.example:{port}")]
        [InlineData("Host", "127.0.0.1:1")]
        [InlineData("Host", "192.168.1.10:{port}")]
        public async Task ForeignOriginOrHost_Is403(string header, string value)
        {
            var headers = new Dictionary<string, string> { [header] = value.Replace("{port}", Port.ToString(CultureInfo.InvariantCulture)) };
            HttpReply reply = await RawHttp.PostAsync(Port, "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"echo\"}}", headers);
            Assert.Equal(403, reply.Status);
            Assert.Equal(0, _tools.Calls);
        }

        [Theory]
        [InlineData("Origin", "http://127.0.0.1:{port}")]
        [InlineData("Origin", "http://localhost:{port}")]
        [InlineData("Host", "localhost:{port}")]
        public async Task LoopbackOriginOrHost_IsAccepted(string header, string value)
        {
            var headers = new Dictionary<string, string> { [header] = value.Replace("{port}", Port.ToString(CultureInfo.InvariantCulture)) };
            HttpReply reply = await RawHttp.PostAsync(Port, "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}", headers);
            Assert.Equal(200, reply.Status);
        }

        [Fact]
        public async Task DuplicateHostOrAuthorization_IsRefused()
        {
            string body = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}";
            string port = Port.ToString(CultureInfo.InvariantCulture);
            string request = "POST /mcp HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nHost: evil.example\r\nAuthorization: Bearer " + RawHttp.Token
                + "\r\nContent-Type: application/json\r\nContent-Length: " + body.Length + "\r\n\r\n" + body;
            Assert.Equal(400, (await RawHttp.SendAsync(Port, Encoding.ASCII.GetBytes(request))).Status);

            request = "POST /mcp HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nAuthorization: Bearer " + RawHttp.Token + "\r\nAuthorization: Bearer x"
                + "\r\nContent-Type: application/json\r\nContent-Length: " + body.Length + "\r\n\r\n" + body;
            Assert.Equal(401, (await RawHttp.SendAsync(Port, Encoding.ASCII.GetBytes(request))).Status);
        }

        [Theory]
        [InlineData("{not json")]
        [InlineData("")]
        [InlineData("[]")]
        [InlineData("[{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}]")]
        [InlineData("{\"jsonrpc\":\"1.0\",\"id\":1,\"method\":\"ping\"}")]
        [InlineData("{\"jsonrpc\":\"2.0\",\"id\":null,\"method\":\"ping\"}")]
        [InlineData("{\"jsonrpc\":\"2.0\",\"id\":{},\"method\":\"ping\"}")]
        [InlineData("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":5}")]
        [InlineData("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\",\"params\":[1]}")]
        [InlineData("\"just a string\"")]
        public async Task BrokenJsonRpc_Is400_WithJsonRpcError(string body)
        {
            HttpReply reply = await RawHttp.PostAsync(Port, body);
            Assert.Equal(400, reply.Status);
            JsonValue error = reply.Json["error"];
            Assert.True(error["code"].AsInt64 == McpProtocol.ParseError || error["code"].AsInt64 == McpProtocol.InvalidRequest, reply.ToString());
            Assert.Equal(0, _tools.Calls);
        }

        [Fact]
        public async Task DeeplyNestedJson_IsRefused_WithoutCrashing()
        {
            string body = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"echo\",\"arguments\":{\"x\":"
                + new string('[', 5000) + new string(']', 5000) + "}}}";
            HttpReply reply = await RawHttp.PostAsync(Port, body);
            Assert.Equal(400, reply.Status);
            Assert.Equal(McpProtocol.ParseError, reply.Json["error"]["code"].AsInt64);
            Assert.True(_server.IsRunning);
        }

        [Fact]
        public async Task TooLargeBody_Is413_BeforeReadingIt()
        {
            // Báo Content-Length lớn mà không gửi thân: server phải trả 413 ngay chứ không chờ đọc.
            string request = "POST /mcp HTTP/1.1\r\nHost: 127.0.0.1:" + Port + "\r\nAuthorization: Bearer " + RawHttp.Token
                + "\r\nContent-Type: application/json\r\nContent-Length: 99999999\r\n\r\n";
            HttpReply reply = await RawHttp.SendAsync(Port, Encoding.ASCII.GetBytes(request), TimeSpan.FromSeconds(5));
            Assert.Equal(413, reply.Status);

            string big = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\",\"params\":{\"pad\":\"" + new string('x', 70 * 1024) + "\"}}";
            Assert.Equal(413, (await RawHttp.PostAsync(Port, big)).Status);
        }

        [Fact]
        public async Task WrongMethodPathOrFraming_IsRefused()
        {
            string port = Port.ToString(CultureInfo.InvariantCulture);
            string auth = "Authorization: Bearer " + RawHttp.Token + "\r\n";
            foreach (string verb in new[] { "GET", "DELETE", "OPTIONS", "PUT" })
            {
                HttpReply reply = await RawHttp.SendAsync(Port, Encoding.ASCII.GetBytes(verb + " /mcp HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\n" + auth + "\r\n"));
                Assert.Equal(405, reply.Status);
                Assert.Contains("Allow: POST", reply.Head);
                Assert.DoesNotContain("Access-Control", reply.Head, StringComparison.OrdinalIgnoreCase);
            }

            Assert.Equal(404, (await RawHttp.SendAsync(Port, RawHttp.BuildPost(Port, "{}", path: "/other"))).Status);
            Assert.Equal(404, (await RawHttp.SendAsync(Port, RawHttp.BuildPost(Port, "{}", path: "/.well-known/oauth-protected-resource"))).Status);

            var noLength = new Dictionary<string, string> { ["Content-Length"] = null! };
            Assert.Equal(411, (await RawHttp.PostAsync(Port, "{}", noLength)).Status);

            var chunked = new Dictionary<string, string> { ["Transfer-Encoding"] = "chunked" };
            Assert.Equal(411, (await RawHttp.PostAsync(Port, "{}", chunked)).Status);

            var text = new Dictionary<string, string> { ["Content-Type"] = "text/plain" };
            Assert.Equal(415, (await RawHttp.PostAsync(Port, "{}", text)).Status);

            Assert.Equal(400, (await RawHttp.SendAsync(Port, Encoding.ASCII.GetBytes("garbage\r\n\r\n"))).Status);
            Assert.Equal(0, _tools.Calls);
        }

        [Fact]
        public async Task InvalidUtf8Body_Is400()
        {
            // Server riêng với hạn nhận mặc định: server dùng chung của lớp này chỉ cho 2 giây, máy CI Windows
            // bận có lúc chưa kịp đọc yêu cầu trong 2 giây nên server cắt kết nối và máy khách nhận 0 thay vì 400 (CI 10/12/2026).
            // Điều được kiểm vẫn như cũ: thân không phải UTF-8 hợp lệ thì trả 400.
            using (var own = new McpHttpServer(_tools, McpToken.FromValue(RawHttp.Token), new McpServerOptions { MaxBodyBytes = 64 * 1024 }))
            {
                own.Start();
                byte[] head = Encoding.ASCII.GetBytes("POST /mcp HTTP/1.1\r\nHost: 127.0.0.1:" + own.Port + "\r\nAuthorization: Bearer " + RawHttp.Token
                    + "\r\nContent-Type: application/json\r\nContent-Length: 4\r\n\r\n");
                byte[] request = head.Concat(new byte[] { 0x22, 0xC3, 0x28, 0x22 }).ToArray();
                Assert.Equal(400, (await RawHttp.SendAsync(own.Port, request)).Status);
            }
        }

        [Fact]
        public async Task ConcurrentCalls_AllAnswered()
        {
            Task<HttpReply>[] calls = Enumerable.Range(0, 12)
                .Select(i => RawHttp.RpcAsync(Port, "tools/call", JsonValue.NewObject().Add("name", "echo")
                    .Add("arguments", JsonValue.NewObject().Add("text", "n" + i)), id: i))
                .ToArray();
            HttpReply[] replies = await Task.WhenAll(calls);
            for (int i = 0; i < replies.Length; i++)
            {
                Assert.Equal(200, replies[i].Status);
                Assert.Equal(i, replies[i].Json["id"].AsInt64);
                Assert.Equal("echo: n" + i, replies[i].Json["result"]["content"][0]["text"].AsString);
            }
        }

        [Fact]
        public async Task TooManyConnections_Get503()
        {
            using (var server = new McpHttpServer(_tools, McpToken.FromValue(RawHttp.Token), new McpServerOptions { MaxConcurrentConnections = 1 }))
            {
                server.Start();
                Task<HttpReply> slow = RawHttp.RpcAsync(server.Port, "tools/call", JsonValue.NewObject().Add("name", "slow"));
                await _tools.SlowStarted.Task;
                HttpReply busy = await RawHttp.RpcAsync(server.Port, "ping");
                Assert.Equal(503, busy.Status);
                _tools.ReleaseSlow.TrySetResult(true);
                Assert.Equal(200, (await slow).Status);
            }
        }

        [Fact]
        public async Task ClientDisconnect_CancelsTheCall()
        {
            using (var client = new TcpClient())
            {
                await client.ConnectAsync("127.0.0.1", Port);
                byte[] request = RawHttp.BuildPost(Port, "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"slow\"}}");
                await client.GetStream().WriteAsync(request, 0, request.Length);
                await _tools.SlowStarted.Task;
            }

            Assert.True(await Task.WhenAny(_tools.SlowCancelled.Task, Task.Delay(10000)) == _tools.SlowCancelled.Task, "lệnh không thấy bị huỷ");
        }

        [Fact]
        public async Task CancelledNotification_CancelsTheCall()
        {
            Task<HttpReply> call = RawHttp.RpcAsync(Port, "tools/call", JsonValue.NewObject().Add("name", "slow"), id: 42);
            await _tools.SlowStarted.Task;
            HttpReply cancel = await RawHttp.PostAsync(Port, "{\"jsonrpc\":\"2.0\",\"method\":\"notifications/cancelled\",\"params\":{\"requestId\":42}}");
            Assert.Equal(202, cancel.Status);
            Assert.True(await Task.WhenAny(_tools.SlowCancelled.Task, Task.Delay(10000)) == _tools.SlowCancelled.Task);
            HttpReply reply = await call;
            Assert.True(reply.Json["result"]["isError"].AsBoolean);
        }

        [Fact]
        public async Task ModernRequests_CarryResultTypeAndCacheHints()
        {
            HttpReply discover = await RawHttp.ModernRpcAsync(Port, "server/discover");
            Assert.Equal(200, discover.Status);
            JsonValue result = discover.Json["result"];
            Assert.Equal("complete", result["resultType"].AsString);
            Assert.Contains("2026-07-28", result["supportedVersions"].Items.Select(v => v.AsString));
            Assert.Contains("2025-11-25", result["supportedVersions"].Items.Select(v => v.AsString));
            Assert.Equal("aichatrevit", result["_meta"]["io.modelcontextprotocol/serverInfo"]["name"].AsString);
            Assert.NotNull(result["ttlMs"].AsInt64);
            Assert.Equal("private", result["cacheScope"].AsString);

            HttpReply list = await RawHttp.ModernRpcAsync(Port, "tools/list");
            Assert.Equal("complete", list.Json["result"]["resultType"].AsString);
            Assert.Equal(3, list.Json["result"]["tools"].Count);

            HttpReply call = await RawHttp.ModernRpcAsync(Port, "tools/call", JsonValue.NewObject().Add("name", "echo")
                .Add("arguments", JsonValue.NewObject().Add("text", "hi")));
            Assert.Equal(200, call.Status);
            Assert.Equal("complete", call.Json["result"]["resultType"].AsString);
            Assert.Equal("echo: hi", call.Json["result"]["content"][0]["text"].AsString);

            HttpReply unknown = await RawHttp.ModernRpcAsync(Port, "subscriptions/listen");
            Assert.Equal(404, unknown.Status);
            Assert.Equal(McpProtocol.MethodNotFound, unknown.Json["error"]["code"].AsInt64);
        }

        [Fact]
        public async Task ModernHeaderMismatch_Is400_HeaderMismatch()
        {
            HttpReply noMethod = await RawHttp.ModernRpcAsync(Port, "tools/list", editHeaders: h => h.Remove("Mcp-Method"));
            Assert.Equal(400, noMethod.Status);
            Assert.Equal(McpProtocol.HeaderMismatch, noMethod.Json["error"]["code"].AsInt64);

            HttpReply wrongName = await RawHttp.ModernRpcAsync(Port, "tools/call", JsonValue.NewObject().Add("name", "echo"),
                editHeaders: h => h["Mcp-Name"] = "boom");
            Assert.Equal(400, wrongName.Status);
            Assert.Equal(0, _tools.Calls);

            HttpReply encodedName = await RawHttp.ModernRpcAsync(Port, "tools/call", JsonValue.NewObject().Add("name", "echo"),
                editHeaders: h => h["Mcp-Name"] = "=?base64?" + Convert.ToBase64String(Encoding.UTF8.GetBytes("echo")) + "?=");
            Assert.Equal(200, encodedName.Status);

            HttpReply versionHeader = await RawHttp.ModernRpcAsync(Port, "tools/list", editHeaders: h => h["MCP-Protocol-Version"] = "2025-11-25");
            Assert.Equal(400, versionHeader.Status);
            Assert.Equal(McpProtocol.HeaderMismatch, versionHeader.Json["error"]["code"].AsInt64);
        }

        [Fact]
        public async Task UnsupportedVersion_Is400_WithSupportedList()
        {
            JsonValue parameters = JsonValue.NewObject().Add("_meta", JsonValue.NewObject().Add("io.modelcontextprotocol/protocolVersion", "2099-01-01"));
            JsonValue message = JsonValue.NewObject().Add("jsonrpc", "2.0").Add("id", 1L).Add("method", "tools/list").Add("params", parameters);
            HttpReply modern = await RawHttp.PostAsync(Port, message.ToJson(), new Dictionary<string, string>
            {
                ["MCP-Protocol-Version"] = "2099-01-01",
                ["Mcp-Method"] = "tools/list",
            });
            Assert.Equal(400, modern.Status);
            Assert.Equal(McpProtocol.UnsupportedProtocolVersion, modern.Json["error"]["code"].AsInt64);
            Assert.Contains("2026-07-28", modern.Json["error"]["data"]["supported"].Items.Select(v => v.AsString));

            HttpReply legacy = await RawHttp.PostAsync(Port, "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\"}",
                new Dictionary<string, string> { ["MCP-Protocol-Version"] = "1.0" });
            Assert.Equal(400, legacy.Status);
        }

        [Fact]
        public async Task ClientResponses_AreAcceptedAndIgnored()
        {
            HttpReply reply = await RawHttp.PostAsync(Port, "{\"jsonrpc\":\"2.0\",\"id\":5,\"result\":{}}");
            Assert.Equal(202, reply.Status);
        }

        [Fact]
        public async Task Stop_ClosesThePort_AndIsIdempotent()
        {
            var server = new McpHttpServer(_tools, McpToken.FromValue(RawHttp.Token));
            server.Start();
            int port = server.Port;
            Assert.Equal(200, (await RawHttp.RpcAsync(port, "ping")).Status);
            server.Stop();
            server.Stop();
            Assert.False(server.IsRunning);
            await Assert.ThrowsAnyAsync<SocketException>(async () =>
            {
                using (var client = new TcpClient())
                {
                    await client.ConnectAsync("127.0.0.1", port);
                }
            });
            server.Dispose();
            Assert.Throws<ObjectDisposedException>(() => server.Start());
        }

        [Fact]
        public async Task Stop_WhileCallRunning_DoesNotHang()
        {
            var server = new McpHttpServer(_tools, McpToken.FromValue(RawHttp.Token));
            server.Start();
            Task<HttpReply> call = RawHttp.RpcAsync(server.Port, "tools/call", JsonValue.NewObject().Add("name", "slow"));
            await _tools.SlowStarted.Task;
            Task stop = Task.Run(() => server.Dispose());
            Assert.True(await Task.WhenAny(stop, Task.Delay(10000)) == stop, "tắt server bị treo");

            // Lệnh chưa xong khi tắt thì bị huỷ; Claude Code nhận lỗi hoặc kết nối bị đóng, không treo.
            Assert.True(await Task.WhenAny(_tools.SlowCancelled.Task, Task.Delay(10000)) == _tools.SlowCancelled.Task);
            Task finished = await Task.WhenAny(call, Task.Delay(10000));
            Assert.True(finished == call, "máy khách bị treo sau khi tắt server");
        }

        /// <summary>Ba lệnh giả: echo (chỉ đọc), slow (chờ tới khi được thả hoặc bị huỷ), boom (ném lỗi có chữ nhạy cảm).</summary>
        internal sealed class FakeTools : IMcpToolProvider
        {
            private int _calls;

            public int Calls => _calls;

            public TaskCompletionSource<bool> SlowStarted { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public TaskCompletionSource<bool> SlowCancelled { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public TaskCompletionSource<bool> ReleaseSlow { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public IReadOnlyList<McpToolDefinition> ListTools()
            {
                JsonValue schema = JsonValue.NewObject().Add("type", "object").Add("properties",
                    JsonValue.NewObject().Add("text", JsonValue.NewObject().Add("type", "string")));
                return new[]
                {
                    new McpToolDefinition("echo", "Echo", "Echo text", schema, readOnly: true, destructive: false),
                    new McpToolDefinition("slow", "Slow", "Wait", JsonValue.NewObject().Add("type", "object"), readOnly: false, destructive: false),
                    new McpToolDefinition("boom", "Boom", "Throw", JsonValue.NewObject().Add("type", "object"), readOnly: false, destructive: true),
                };
            }

            public async Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation)
            {
                Interlocked.Increment(ref _calls);
                switch (name)
                {
                    case "echo":
                        return McpToolResult.Success("echo: " + arguments["text"].AsString);
                    case "slow":
                        SlowStarted.TrySetResult(true);
                        var cancelled = new TaskCompletionSource<bool>();
                        using (cancellation.Register(() => cancelled.TrySetResult(true)))
                        {
                            Task first = await Task.WhenAny(ReleaseSlow.Task, cancelled.Task);
                            if (first == cancelled.Task)
                            {
                                SlowCancelled.TrySetResult(true);
                                return McpToolResult.Error("cancelled");
                            }
                        }

                        return McpToolResult.Success("slow done");
                    default:
                        throw new InvalidOperationException("secret path C:\\Users\\x");
                }
            }
        }
    }
}
