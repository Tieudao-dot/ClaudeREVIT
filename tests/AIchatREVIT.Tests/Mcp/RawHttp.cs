using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tests.Mcp
{
    /// <summary>
    /// Máy khách HTTP thô cho test MCP server: gửi đúng từng byte (kể cả yêu cầu hỏng có chủ ý), đọc trả lời tới khi server
    /// đóng kết nối. Không dùng HttpClient để test được header trùng, thiếu Content-Length, thân hỏng.
    /// </summary>
    internal static class RawHttp
    {
        public const string Token = "test-token-0123456789abcdefghijklmnopqrstuvw";

        public static async Task<HttpReply> SendAsync(int port, byte[] request, TimeSpan? timeout = null)
        {
            using (var client = new TcpClient())
            {
                await client.ConnectAsync("127.0.0.1", port).ConfigureAwait(false);
                NetworkStream stream = client.GetStream();
                await stream.WriteAsync(request, 0, request.Length).ConfigureAwait(false);
                return await ReadReplyAsync(stream, timeout ?? TimeSpan.FromSeconds(20)).ConfigureAwait(false);
            }
        }

        public static Task<HttpReply> PostAsync(int port, string body, IDictionary<string, string>? headers = null, bool auth = true)
        {
            return SendAsync(port, BuildPost(port, body, headers, auth));
        }

        /// <summary>Gửi một yêu cầu JSON-RPC kiểu cũ (không <c>_meta</c>).</summary>
        public static Task<HttpReply> RpcAsync(int port, string method, JsonValue? parameters = null, long id = 1)
        {
            JsonValue message = JsonValue.NewObject().Add("jsonrpc", "2.0").Add("id", id).Add("method", method);
            if (parameters != null)
            {
                message.Add("params", parameters);
            }

            return PostAsync(port, message.ToJson());
        }

        /// <summary>Gửi một yêu cầu kiểu mới 2026-07-28: <c>_meta</c> + đủ header.</summary>
        public static Task<HttpReply> ModernRpcAsync(int port, string method, JsonValue? parameters = null, long id = 1, Action<Dictionary<string, string>>? editHeaders = null)
        {
            parameters = parameters ?? JsonValue.NewObject();
            parameters.Add("_meta", JsonValue.NewObject()
                .Add("io.modelcontextprotocol/protocolVersion", "2026-07-28")
                .Add("io.modelcontextprotocol/clientInfo", JsonValue.NewObject().Add("name", "test").Add("version", "1"))
                .Add("io.modelcontextprotocol/clientCapabilities", JsonValue.NewObject()));
            JsonValue message = JsonValue.NewObject().Add("jsonrpc", "2.0").Add("id", id).Add("method", method).Add("params", parameters);
            var headers = new Dictionary<string, string>
            {
                ["MCP-Protocol-Version"] = "2026-07-28",
                ["Mcp-Method"] = method,
            };
            string? name = parameters["name"].AsString;
            if (name != null)
            {
                headers["Mcp-Name"] = name;
            }

            editHeaders?.Invoke(headers);
            return PostAsync(port, message.ToJson(), headers);
        }

        public static byte[] BuildPost(int port, string body, IDictionary<string, string>? headers = null, bool auth = true, string path = "/mcp")
        {
            byte[] content = Encoding.UTF8.GetBytes(body);
            var sb = new StringBuilder();
            sb.Append("POST ").Append(path).Append(" HTTP/1.1\r\n");
            var all = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Host"] = "127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture),
                ["Content-Type"] = "application/json",
                ["Accept"] = "application/json, text/event-stream",
                ["Content-Length"] = content.Length.ToString(CultureInfo.InvariantCulture),
            };
            if (auth)
            {
                all["Authorization"] = "Bearer " + Token;
            }

            if (headers != null)
            {
                foreach (KeyValuePair<string, string> header in headers)
                {
                    if (header.Value == null)
                    {
                        all.Remove(header.Key);
                    }
                    else
                    {
                        all[header.Key] = header.Value;
                    }
                }
            }

            foreach (KeyValuePair<string, string> header in all)
            {
                sb.Append(header.Key).Append(": ").Append(header.Value).Append("\r\n");
            }

            sb.Append("\r\n");
            byte[] head = Encoding.ASCII.GetBytes(sb.ToString());
            var request = new byte[head.Length + content.Length];
            Buffer.BlockCopy(head, 0, request, 0, head.Length);
            Buffer.BlockCopy(content, 0, request, head.Length, content.Length);
            return request;
        }

        public static async Task<HttpReply> ReadReplyAsync(Stream stream, TimeSpan timeout)
        {
            var all = new MemoryStream();
            var buffer = new byte[8192];
            using (var cancel = new CancellationTokenSource(timeout))
            {
                while (true)
                {
                    Task<int> read = stream.ReadAsync(buffer, 0, buffer.Length);
                    Task done = await Task.WhenAny(read, Task.Delay(Timeout.Infinite, cancel.Token)).ConfigureAwait(false);
                    if (done != read)
                    {
                        throw new TimeoutException("Server không trả lời trong " + timeout);
                    }

                    int n;
                    try
                    {
                        n = await read.ConfigureAwait(false);
                    }
                    catch (IOException)
                    {
                        break;
                    }

                    if (n == 0)
                    {
                        break;
                    }

                    all.Write(buffer, 0, n);
                }
            }

            return HttpReply.Parse(all.ToArray());
        }
    }

    internal sealed class HttpReply
    {
        public int Status { get; private set; }

        public string Head { get; private set; } = string.Empty;

        public string Body { get; private set; } = string.Empty;

        public JsonValue Json => JsonParser.Parse(Body);

        public static HttpReply Parse(byte[] data)
        {
            string text = Encoding.UTF8.GetString(data);
            int end = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            if (end < 0)
            {
                return new HttpReply { Status = 0, Head = text };
            }

            string head = text.Substring(0, end);
            string[] first = head.Split(new[] { "\r\n" }, StringSplitOptions.None)[0].Split(' ');
            return new HttpReply
            {
                Status = int.Parse(first[1], CultureInfo.InvariantCulture),
                Head = head,
                Body = text.Substring(end + 4),
            };
        }

        public override string ToString() => Status + "\n" + Head + "\n\n" + Body;
    }
}
