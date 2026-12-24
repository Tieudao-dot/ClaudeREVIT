using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;

namespace AIchatREVIT.FakeClaude
{
    /// <summary>
    /// Giả làm claude.exe cho test. Cách gọi: <c>FakeClaude --scenario &lt;file&gt; &lt;tham số như claude&gt;</c>.
    /// File kịch bản, mỗi dòng một việc:
    /// <list type="bullet">
    /// <item>dòng bắt đầu bằng <c>{</c>: in nguyên dòng ra stdout (một dòng của luồng stream-json);</item>
    /// <item><c>@version-output &lt;chữ&gt;</c>, <c>@auth-output &lt;json&gt;</c>, <c>@auth-exit &lt;mã&gt;</c>,
    /// <c>@logout-exit &lt;mã&gt;</c>: trả lời cho <c>--version</c>, <c>auth status</c>, <c>auth logout</c>;</item>
    /// <item><c>@echo-args</c>, <c>@echo-stdin</c>, <c>@echo-env &lt;tên&gt;</c>, <c>@echo-cwd</c>: in một tin assistant chứa
    /// tham số (mảng JSON), nội dung stdin, giá trị biến môi trường (hoặc &lt;unset&gt;), thư mục làm việc;</item>
    /// <item><c>@sleep &lt;ms&gt;</c>, <c>@stderr &lt;chữ&gt;</c>, <c>@exit &lt;mã&gt;</c>;</item>
    /// <item><c>@spawn-child &lt;ms&gt; &lt;file&gt;</c>: chạy một tiến trình con ngủ &lt;ms&gt; (kế thừa stdout), ghi PID của
    /// nó và của chính mình vào &lt;file&gt;;</item>
    /// <item>Đợt UX: <c>@control-response &lt;json&gt;</c> trả lời yêu cầu <c>initialize</c> (kiểu SDK, <c>--input-format
    /// stream-json</c>) bằng <c>control_response</c> thành công mang đối tượng &lt;json&gt; (tài khoản, danh sách model).</item>
    /// <item><c>@env-log &lt;tên&gt; &lt;file&gt;</c>: ở MỌI lần chạy (cả <c>--version</c>, <c>auth</c>), ghi thêm một dòng
    /// "giá trị biến nhận được (hoặc &lt;unset&gt;), tab, tham số cách nhau bằng dấu cách" vào file.</item>
    /// <item>Feedback F2: <c>@echo-images</c> in số khối ảnh và loại; <c>@reject-image</c> lượt có ảnh thì trả lỗi.</item>
    /// <item><c>@raw-hex &lt;hex&gt;</c>: in các byte thô (không thêm xuống dòng).</item>
    /// <item>Giai đoạn 7 (test nghiệm thu), gọi lệnh MCP thật qua HTTP theo file <c>--mcp-config</c> add-in đưa:
    /// <c>@mcp-call &lt;lệnh&gt; &lt;json tham số&gt;</c> in tin <c>tool_use</c> rồi tin <c>tool_result</c> như Claude Code;
    /// <c>@mcp-list</c> in tên các lệnh; <c>@record &lt;file&gt;</c> ghi mỗi kết quả lệnh thành một dòng JSON (trí nhớ của
    /// Claude giả, test đọc để soạn lượt sau); <c>@say &lt;chữ&gt;</c> in một câu trả lời; <c>@say-last</c> in chữ kết quả lệnh
    /// vừa gọi.</item>
    /// <item>Feedback F6: <c>@compact</c> in chuỗi sự kiện tự nén như Claude Code (status compacting, compact_boundary, tin
    /// <c>user</c> mang bản tóm tắt); <c>@compact failed</c>: nén hỏng.</item>
    /// <item><c>@usage &lt;input&gt; &lt;cache_read&gt; &lt;cache_creation&gt; &lt;output&gt; &lt;cửa sổ&gt;</c>: một lần gọi model
    /// (message_start, message_delta) rồi tin kết quả có <c>modelUsage.contextWindow</c>.</item>
    /// <item><c>@turn-cost &lt;cumulative|per-turn&gt; &lt;usd&gt; &lt;file&gt;</c>: tin kết quả có <c>total_cost_usd</c>.
    /// <c>cumulative</c> (như Claude Code từ 2.1.277): lượt <c>--resume</c> cộng cả các lượt trước, nhớ ở file; <c>per-turn</c>
    /// (bản cũ hơn): chỉ tiền của lượt. Phiên bản báo ở sự kiện mở đầu theo đó (2.1.340 / 2.1.270).</item>
    /// </list>
    /// </summary>
    internal static class Program
    {
        private static Stream? _stdout;
        private static McpClient? _mcp;
        private static string? _recordFile;
        private static string _lastToolResult = string.Empty;
        private static int _toolUses;

        private static int Main(string[] argv)
        {
            var args = new List<string>(argv);
            string? scenarioPath = null;
            if (args.Count >= 2 && args[0] == "--scenario")
            {
                scenarioPath = args[1];
                args.RemoveRange(0, 2);
            }

            if (args.Count >= 2 && args[0] == "--sleep-child")
            {
                Thread.Sleep(int.Parse(args[1], CultureInfo.InvariantCulture));
                return 0;
            }

            string[] scenario = scenarioPath != null ? File.ReadAllLines(scenarioPath, new UTF8Encoding(false)) : new string[0];
            _stdout = Console.OpenStandardOutput();

            string? envLog = Directive(scenario, "@env-log");
            if (envLog != null)
            {
                int space = envLog.IndexOf(' ');
                string value = Environment.GetEnvironmentVariable(envLog.Substring(0, space)) ?? "<unset>";
                File.AppendAllText(envLog.Substring(space + 1), value + "\t" + string.Join(" ", args) + "\n", new UTF8Encoding(false));
            }

            if (args.Contains("--version") || args.Contains("-v"))
            {
                WriteLine(Directive(scenario, "@version-output") ?? "2.1.340 (Claude Code)");
                return 0;
            }

            if (args.Count >= 1 && args[0] == "purge")
            {
                // Lệnh dọn giả: chỉ ghi lại tham số (@purge-record <file>), in @purge-output và trả @purge-exit. Không xoá gì.
                string? record = Directive(scenario, "@purge-record");
                if (record != null)
                {
                    File.WriteAllLines(record, args);
                }

                WriteLine(Directive(scenario, "@purge-output") ?? "Deleted.");
                return ParseInt(Directive(scenario, "@purge-exit"), 0);
            }

            if (args.Count >= 2 && args[0] == "auth")
            {
                switch (args[1])
                {
                    case "status":
                        // Địa chỉ email giả ghép lúc chạy (không để nguyên dạng email trong mã nguồn): test kiểm nó không lọt ra khung chat.
                        string fakeEmail = "someone" + "@" + "example.com";
                        WriteLine(Directive(scenario, "@auth-output") ?? "{\"loggedIn\":true,\"authMethod\":\"claude.ai\",\"email\":\"" + fakeEmail + "\"}");
                        return ParseInt(Directive(scenario, "@auth-exit"), 0);
                    case "logout":
                        return ParseInt(Directive(scenario, "@logout-exit"), 0);
                    default:
                        return ParseInt(Directive(scenario, "@login-exit"), 0);
                }
            }

            string stdin = string.Empty;
            if (args.Contains("-p") && args.Contains("--input-format"))
            {
                // Đợt UX: kiểu SDK (--input-format stream-json): bên chạy giữ stdin mở sau khi gửi yêu cầu điều khiển, nên chỉ đọc
                // dòng đầu (không chờ hết luồng như lượt chat thường).
                stdin = ReadFirstLine(Console.OpenStandardInput());
            }
            else if (args.Contains("-p"))
            {
                using (Stream input = Console.OpenStandardInput())
                using (var buffer = new MemoryStream())
                {
                    input.CopyTo(buffer);
                    stdin = new UTF8Encoding(false).GetString(buffer.ToArray());
                }
            }

            foreach (string raw in scenario)
            {
                string line = raw.TrimEnd('\r');
                if (line.StartsWith("{", StringComparison.Ordinal))
                {
                    WriteLine(line);
                    continue;
                }

                string command = line;
                string rest = string.Empty;
                int space = line.IndexOf(' ');
                if (space > 0)
                {
                    command = line.Substring(0, space);
                    rest = line.Substring(space + 1);
                }

                switch (command)
                {
                    case "@echo-args":
                        Assistant(JsonArray(args));
                        break;
                    case "@echo-stdin":
                        Assistant(stdin);
                        break;
                    case "@echo-images":
                        // Feedback F2: số khối ảnh và loại của chúng trong dòng stream-json nhận được.
                        System.Text.RegularExpressions.MatchCollection images = System.Text.RegularExpressions.Regex.Matches(stdin, "\"media_type\":\"([^\"]*)\"");
                        var types = new List<string>();
                        foreach (System.Text.RegularExpressions.Match image in images)
                        {
                            types.Add(image.Groups[1].Value);
                        }

                        Assistant(images.Count.ToString(CultureInfo.InvariantCulture) + " " + string.Join(",", types));
                        break;
                    case "@reject-image":
                        // Feedback F2: giả việc từ chối ảnh: lượt có khối ảnh thì trả kết quả lỗi và thoát; lượt chỉ có chữ chạy tiếp.
                        if (stdin.Contains("\"type\":\"image\""))
                        {
                            WriteLine("{\"type\":\"result\",\"subtype\":\"error_during_execution\",\"is_error\":true,\"result\":\"API Error: 400 Could not process image\",\"session_id\":\"fake-forked\"}");
                            _stdout.Flush();
                            return 1;
                        }

                        break;
                    case "@echo-env":
                        Assistant(Environment.GetEnvironmentVariable(rest) ?? "<unset>");
                        break;
                    case "@control-response":
                        // Đợt UX: trả lời yêu cầu điều khiển đầu tiên trên stdin bằng control_response thành công; phần sau lệnh là
                        // đối tượng JSON của "response" (account, models…).
                        WriteLine("{\"type\":\"control_response\",\"response\":{\"subtype\":\"success\",\"request_id\":" + Quote(RequestIdOf(stdin))
                            + ",\"response\":" + rest + "}}");
                        break;
                    case "@echo-cwd":
                        Assistant(Directory.GetCurrentDirectory());
                        break;
                    case "@sleep":
                        Thread.Sleep(int.Parse(rest, CultureInfo.InvariantCulture));
                        break;
                    case "@stderr":
                        byte[] error = new UTF8Encoding(false).GetBytes(rest + "\n");
                        using (Stream stderr = Console.OpenStandardError())
                        {
                            stderr.Write(error, 0, error.Length);
                        }

                        break;
                    case "@exit":
                        _stdout.Flush();
                        return int.Parse(rest, CultureInfo.InvariantCulture);
                    case "@spawn-child":
                        string[] parts = rest.Split(' ');
                        int childPid = SpawnChild(parts[0]);
                        File.WriteAllText(parts[1], Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture) + " " + childPid.ToString(CultureInfo.InvariantCulture));
                        break;
                    case "@record":
                        _recordFile = rest;
                        break;
                    case "@say":
                        Assistant(rest);
                        break;
                    case "@compact":
                        Compact(rest);
                        break;
                    case "@usage":
                        Usage(rest.Split(' '));
                        break;
                    case "@turn-cost":
                        TurnCost(args, rest.Split(new[] { ' ' }, 3));
                        break;
                    case "@say-last":
                        Assistant(_lastToolResult);
                        break;
                    case "@mcp-list":
                        Assistant(string.Join(",", Mcp(args).ListTools()));
                        break;
                    case "@mcp-call":
                        CallTool(args, rest);
                        break;
                    case "@raw-hex":
                        byte[] bytes = new byte[rest.Length / 2];
                        for (int i = 0; i < bytes.Length; i++)
                        {
                            bytes[i] = byte.Parse(rest.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                        }

                        _stdout.Write(bytes, 0, bytes.Length);
                        _stdout.Flush();
                        break;
                }
            }

            _stdout.Flush();
            return 0;
        }

        private static void Compact(string rest)
        {
            WriteLine("{\"type\":\"system\",\"subtype\":\"status\",\"status\":\"compacting\"}");
            if (rest == "failed")
            {
                WriteLine("{\"type\":\"system\",\"subtype\":\"status\",\"status\":null,\"compact_result\":\"failed\",\"compact_error\":\"fake compaction error\"}");
                return;
            }

            WriteLine("{\"type\":\"system\",\"subtype\":\"status\",\"status\":null,\"compact_result\":\"success\"}");
            WriteLine("{\"type\":\"system\",\"subtype\":\"compact_boundary\",\"compact_metadata\":{\"trigger\":\"auto\",\"pre_tokens\":180000}}");
            WriteLine("{\"type\":\"user\",\"isSynthetic\":true,\"message\":{\"role\":\"user\",\"content\":\"FAKE SUMMARY of the earlier conversation\"}}");
        }

        private static void Usage(string[] p)
        {
            WriteLine("{\"type\":\"stream_event\",\"event\":{\"type\":\"message_start\",\"message\":{\"id\":\"msg_usage\",\"model\":\"claude-fake\",\"usage\":{\"input_tokens\":"
                + p[0] + ",\"cache_read_input_tokens\":" + p[1] + ",\"cache_creation_input_tokens\":" + p[2]
                + ",\"output_tokens\":1}}},\"parent_tool_use_id\":null,\"session_id\":\"fake-session\"}");
            WriteLine("{\"type\":\"stream_event\",\"event\":{\"type\":\"message_delta\",\"delta\":{\"stop_reason\":\"end_turn\"},\"usage\":{\"output_tokens\":"
                + p[3] + "}},\"parent_tool_use_id\":null,\"session_id\":\"fake-session\"}");
            WriteLine("{\"type\":\"result\",\"subtype\":\"success\",\"is_error\":false,\"result\":\"ok\",\"session_id\":\"fake-session\",\"modelUsage\":{\"claude-fake\":{\"contextWindow\":"
                + p[4] + "}}}");
        }

        private static void TurnCost(List<string> args, string[] p)
        {
            double cost = double.Parse(p[1], CultureInfo.InvariantCulture);
            if (p[0] == "cumulative")
            {
                if (args.Contains("--resume") && File.Exists(p[2]))
                {
                    cost += double.Parse(File.ReadAllText(p[2]), CultureInfo.InvariantCulture);
                }

                File.WriteAllText(p[2], cost.ToString("R", CultureInfo.InvariantCulture));
            }

            WriteLine("{\"type\":\"system\",\"subtype\":\"init\",\"claude_code_version\":\"" + (p[0] == "cumulative" ? "2.1.340" : "2.1.270")
                + "\",\"session_id\":\"fake-session\"}");
            WriteLine("{\"type\":\"result\",\"subtype\":\"success\",\"is_error\":false,\"result\":\"ok\",\"duration_ms\":1000,\"session_id\":\"fake-session\",\"total_cost_usd\":"
                + cost.ToString("0.0000", CultureInfo.InvariantCulture) + "}");
        }

        private static string ReadFirstLine(Stream input)
        {
            var bytes = new List<byte>();
            int b;
            while ((b = input.ReadByte()) >= 0 && b != '\n')
            {
                bytes.Add((byte)b);
            }

            return new UTF8Encoding(false).GetString(bytes.ToArray());
        }

        private static string RequestIdOf(string stdin)
        {
            System.Text.RegularExpressions.Match match = System.Text.RegularExpressions.Regex.Match(stdin, "\"request_id\"\\s*:\\s*\"([^\"]*)\"");
            return match.Success ? match.Groups[1].Value : string.Empty;
        }

        private static McpClient Mcp(List<string> args) => _mcp ?? (_mcp = McpClient.FromArguments(args, "aichatrevit"));

        /// <summary>Như Claude Code: in tin assistant có khối tool_use, gọi lệnh, in tin user có khối tool_result.</summary>
        private static void CallTool(List<string> args, string rest)
        {
            int space = rest.IndexOf(' ');
            string tool = space > 0 ? rest.Substring(0, space) : rest;
            string json = space > 0 ? rest.Substring(space + 1) : "{}";
            AIchatREVIT.Json.JsonValue input = AIchatREVIT.Json.JsonParser.Parse(json);
            string id = "toolu_fake_" + (++_toolUses).ToString(CultureInfo.InvariantCulture);
            WriteLine("{\"type\":\"assistant\",\"message\":{\"id\":\"msg_tool_" + Guid.NewGuid().ToString("N") + "\",\"role\":\"assistant\",\"content\":[{\"type\":\"tool_use\",\"id\":\""
                + id + "\",\"name\":\"mcp__aichatrevit__" + tool + "\",\"input\":" + input.ToJson() + "}]},\"parent_tool_use_id\":null,\"session_id\":\"fake-session\"}");

            (string text, bool isError) = Mcp(args).CallTool(tool, input);
            _lastToolResult = (isError ? "[lỗi] " : string.Empty) + text;
            WriteLine("{\"type\":\"user\",\"message\":{\"role\":\"user\",\"content\":[{\"type\":\"tool_result\",\"tool_use_id\":\"" + id
                + "\",\"is_error\":" + (isError ? "true" : "false") + ",\"content\":" + Quote(text) + "}]},\"parent_tool_use_id\":null,\"session_id\":\"fake-session\"}");

            if (_recordFile != null)
            {
                string line = AIchatREVIT.Json.JsonValue.NewObject().Add("tool", tool).Add("isError", isError).Add("text", text).ToJson();
                File.AppendAllText(_recordFile, line + "\n", new UTF8Encoding(false));
            }
        }

        private static int SpawnChild(string milliseconds)
        {
            string self = Assembly.GetExecutingAssembly().Location;
            string host = Process.GetCurrentProcess().MainModule!.FileName!;
            bool viaHost = !string.Equals(Path.GetFileNameWithoutExtension(host), "AIchatREVIT.FakeClaude", StringComparison.OrdinalIgnoreCase);
            var info = new ProcessStartInfo(host)
            {
                Arguments = (viaHost ? "\"" + self + "\" " : string.Empty) + "--sleep-child " + milliseconds,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using (Process child = Process.Start(info)!)
            {
                return child.Id;
            }
        }

        private static string? Directive(string[] scenario, string name)
        {
            foreach (string line in scenario)
            {
                if (line.StartsWith(name + " ", StringComparison.Ordinal))
                {
                    return line.Substring(name.Length + 1).TrimEnd('\r');
                }
            }

            return null;
        }

        private static int ParseInt(string? text, int fallback) =>
            text != null && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : fallback;

        private static void Assistant(string text)
        {
            WriteLine("{\"type\":\"assistant\",\"message\":{\"id\":\"msg_echo_" + Guid.NewGuid().ToString("N") + "\",\"content\":[{\"type\":\"text\",\"text\":"
                + Quote(text) + "}]},\"parent_tool_use_id\":null,\"session_id\":\"fake-session\"}");
        }

        private static void WriteLine(string line)
        {
            byte[] bytes = new UTF8Encoding(false).GetBytes(line + "\n");
            _stdout!.Write(bytes, 0, bytes.Length);
            _stdout.Flush();
        }

        private static string JsonArray(List<string> values)
        {
            var sb = new StringBuilder("[");
            for (int i = 0; i < values.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(',');
                }

                sb.Append(Quote(values[i]));
            }

            return sb.Append(']').ToString();
        }

        private static string Quote(string value)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"':
                        sb.Append("\\\"");
                        break;
                    case '\\':
                        sb.Append("\\\\");
                        break;
                    case '\n':
                        sb.Append("\\n");
                        break;
                    case '\r':
                        sb.Append("\\r");
                        break;
                    case '\t':
                        sb.Append("\\t");
                        break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }

                        break;
                }
            }

            return sb.Append('"').ToString();
        }
    }
}
