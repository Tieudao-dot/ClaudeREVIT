using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Text;
using AIchatREVIT.Json;

namespace AIchatREVIT.FakeClaude
{
    /// <summary>
    /// Phần "gọi lệnh MCP" của Claude giả (giai đoạn 7): đọc file cấu hình mà add-in đưa qua <c>--mcp-config</c> (đúng như
    /// Claude Code thật), lấy địa chỉ và header Authorization, rồi gửi <c>tools/call</c> / <c>tools/list</c> qua HTTP thật
    /// tới MCP server trên 127.0.0.1. Không dùng HttpClient để chạy giống nhau trên net48, net8.0, net10.0.
    /// </summary>
    internal sealed class McpClient
    {
        private readonly string _host;
        private readonly int _port;
        private readonly string _path;
        private readonly string? _authorization;
        private long _nextId = 1;

        private McpClient(string host, int port, string path, string? authorization)
        {
            _host = host;
            _port = port;
            _path = path;
            _authorization = authorization;
        }

        /// <summary>Dựng từ tham số dòng lệnh: tìm <c>--mcp-config &lt;file&gt;</c> và server <paramref name="serverName"/>.</summary>
        public static McpClient FromArguments(IList<string> args, string serverName)
        {
            int index = args.IndexOf("--mcp-config");
            if (index < 0 || index + 1 >= args.Count)
            {
                throw new InvalidOperationException("no --mcp-config argument");
            }

            JsonValue config = JsonParser.Parse(File.ReadAllText(args[index + 1], new UTF8Encoding(false)));
            JsonValue server = config["mcpServers"][serverName];
            if (!server.HasValue)
            {
                throw new InvalidOperationException("server '" + serverName + "' is not in the MCP config");
            }

            var url = new Uri(server["url"].AsString ?? throw new InvalidOperationException("no url"));
            if (server["type"].AsString != "http")
            {
                throw new InvalidOperationException("server type is not http");
            }

            return new McpClient(url.Host, url.Port, url.AbsolutePath, server["headers"]["Authorization"].AsString);
        }

        /// <summary>Gọi một lệnh; trả (chữ kết quả, có phải lỗi không).</summary>
        public (string Text, bool IsError) CallTool(string name, JsonValue arguments)
        {
            JsonValue reply = Rpc("tools/call", JsonValue.NewObject().Add("name", name).Add("arguments", arguments));
            if (reply["error"].HasValue)
            {
                return ("JSON-RPC error " + reply["error"]["code"].NumberText + ": " + reply["error"]["message"].AsString, true);
            }

            JsonValue result = reply["result"];
            var text = new StringBuilder();
            foreach (JsonValue block in result["content"].Items)
            {
                text.Append(block["text"].AsString);
            }

            return (text.ToString(), result["isError"].AsBoolean ?? false);
        }

        /// <summary>Tên các lệnh server khai báo.</summary>
        public List<string> ListTools()
        {
            var names = new List<string>();
            foreach (JsonValue tool in Rpc("tools/list", JsonValue.NewObject())["result"]["tools"].Items)
            {
                names.Add(tool["name"].AsString ?? string.Empty);
            }

            return names;
        }

        private JsonValue Rpc(string method, JsonValue parameters)
        {
            JsonValue message = JsonValue.NewObject().Add("jsonrpc", "2.0").Add("id", _nextId++).Add("method", method).Add("params", parameters);
            byte[] body = new UTF8Encoding(false).GetBytes(message.ToJson());
            var head = new StringBuilder();
            head.Append("POST ").Append(_path).Append(" HTTP/1.1\r\n");
            head.Append("Host: ").Append(_host).Append(':').Append(_port.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
            head.Append("Content-Type: application/json\r\n");
            head.Append("Accept: application/json, text/event-stream\r\n");
            if (_authorization != null)
            {
                head.Append("Authorization: ").Append(_authorization).Append("\r\n");
            }

            head.Append("Content-Length: ").Append(body.Length.ToString(CultureInfo.InvariantCulture)).Append("\r\n\r\n");
            byte[] headBytes = Encoding.ASCII.GetBytes(head.ToString());

            using (var client = new TcpClient())
            {
                client.Connect(_host, _port);
                NetworkStream stream = client.GetStream();
                stream.Write(headBytes, 0, headBytes.Length);
                stream.Write(body, 0, body.Length);
                stream.Flush();

                // Server trả lời rồi đóng kết nối: đọc tới hết (không đóng chiều gửi trước, để server không tưởng mình bỏ đi).
                var all = new MemoryStream();
                var buffer = new byte[8192];
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    all.Write(buffer, 0, read);
                }

                string text = new UTF8Encoding(false).GetString(all.ToArray());
                int end = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                if (end < 0)
                {
                    throw new IOException("no HTTP reply");
                }

                string status = text.Substring(0, text.IndexOf("\r\n", StringComparison.Ordinal));
                string replyBody = text.Substring(end + 4);
                if (!status.Contains(" 200 "))
                {
                    throw new IOException("HTTP " + status + ": " + replyBody);
                }

                return JsonParser.Parse(replyBody);
            }
        }
    }
}
