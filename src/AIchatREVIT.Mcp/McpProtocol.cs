using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;

namespace AIchatREVIT.Mcp
{
    /// <summary>Một yêu cầu HTTP đã qua lớp kiểm của <see cref="McpHttpServer"/> (mã Bearer, Host, Origin, cỡ thân).</summary>
    public sealed class McpRequest
    {
        public McpRequest(string body, string? protocolVersionHeader = null, string? methodHeader = null, string? nameHeader = null, bool onDemand = false)
        {
            OnDemand = onDemand;
            Body = body ?? string.Empty;
            ProtocolVersionHeader = protocolVersionHeader;
            MethodHeader = methodHeader;
            NameHeader = nameHeader;
        }

        public string Body { get; }

        /// <summary>
        /// Yêu cầu tới đường dẫn nạp theo nhu cầu (<see cref="McpServerDefaults.OnDemandQuery"/>): <c>tools/list</c> đánh dấu lệnh lõi
        /// nạp sẵn và dùng schema gọn, lời dặn server là bản liệt kê lệnh theo nhóm việc. Không có thì mọi thứ như cũ.
        /// </summary>
        public bool OnDemand { get; }

        /// <summary>Header <c>MCP-Protocol-Version</c> (null nếu không có).</summary>
        public string? ProtocolVersionHeader { get; }

        /// <summary>Header <c>Mcp-Method</c> (kiểu mới, 2026-07-28).</summary>
        public string? MethodHeader { get; }

        /// <summary>Header <c>Mcp-Name</c> (kiểu mới, cho <c>tools/call</c>).</summary>
        public string? NameHeader { get; }
    }

    /// <summary>Trả lời HTTP: mã trạng thái và thân JSON (null khi 202).</summary>
    public sealed class McpResponse
    {
        public McpResponse(int status, string? body)
        {
            Status = status;
            Body = body;
        }

        public int Status { get; }

        public string? Body { get; }
    }

    /// <summary>
    /// Xử lý JSON-RPC 2.0 của MCP, không dính socket (test gọi thẳng). Hỗ trợ hai thời kỳ của giao thức (đặc tả MCP, đọc
    /// 09/12/2026):
    /// <list type="bullet">
    /// <item>kiểu cũ 2025-03-26 … 2025-11-25: bắt tay <c>initialize</c> / <c>notifications/initialized</c>, <c>ping</c>,
    /// <c>tools/list</c>, <c>tools/call</c>;</item>
    /// <item>kiểu mới 2026-07-28: không bắt tay, mỗi yêu cầu mang phiên bản trong <c>params._meta</c> và các header
    /// <c>MCP-Protocol-Version</c>, <c>Mcp-Method</c>, <c>Mcp-Name</c>; có <c>server/discover</c>; kết quả có
    /// <c>resultType</c>.</item>
    /// </list>
    /// Server không giữ trạng thái phiên (không cấp <c>Mcp-Session-Id</c>): mọi yêu cầu được xử lý độc lập, nên Claude Code
    /// kết nối lại hay chạy song song nhiều lượt đều không sao. Không có lệnh nào chạy mã tuỳ ý.
    /// </summary>
    public sealed class McpProtocol
    {
        public const int ParseError = -32700;
        public const int InvalidRequest = -32600;
        public const int MethodNotFound = -32601;
        public const int InvalidParams = -32602;
        public const int InternalError = -32603;
        public const int HeaderMismatch = -32020;
        public const int UnsupportedProtocolVersion = -32022;

        private const string MetaVersionKey = "io.modelcontextprotocol/protocolVersion";
        private const string MetaServerInfoKey = "io.modelcontextprotocol/serverInfo";

        private readonly IMcpToolProvider _tools;
        private readonly McpServerOptions _options;
        private readonly object _gate = new object();
        private readonly Dictionary<string, CancellationTokenSource> _running = new Dictionary<string, CancellationTokenSource>(StringComparer.Ordinal);

        public McpProtocol(IMcpToolProvider tools, McpServerOptions? options = null)
        {
            _tools = tools ?? throw new ArgumentNullException(nameof(tools));
            _options = options ?? new McpServerOptions();
        }

        /// <summary>Mọi phiên bản server nhận, mới nhất trước.</summary>
        public static IReadOnlyList<string> SupportedVersions { get; } =
            McpServerDefaults.ModernVersions.Concat(McpServerDefaults.LegacyVersions).ToArray();

        public async Task<McpResponse> HandleAsync(McpRequest request, CancellationToken connectionClosed)
        {
            if (!JsonParser.TryParse(request.Body, request.Body.Length + 1, out JsonValue message))
            {
                return Fail(400, null, ParseError, "Parse error: the request body is not valid JSON.");
            }

            if (message.Kind == JsonKind.Array)
            {
                return Fail(400, null, InvalidRequest, "Invalid request: JSON-RPC batches are not supported.");
            }

            if (message.Kind != JsonKind.Object || message["jsonrpc"].AsString != "2.0")
            {
                return Fail(400, null, InvalidRequest, "Invalid request: expected a JSON-RPC 2.0 object.");
            }

            JsonValue method = message["method"];
            JsonValue id = message["id"];
            if (method.IsMissing)
            {
                // Trả lời (result / error) từ phía Claude Code: server không gửi yêu cầu nào nên chỉ nhận rồi bỏ qua.
                return message.ContainsKey("result") || message.ContainsKey("error")
                    ? Accepted()
                    : Fail(400, null, InvalidRequest, "Invalid request: missing \"method\".");
            }

            if (method.Kind != JsonKind.String)
            {
                return Fail(400, null, InvalidRequest, "Invalid request: \"method\" must be a string.");
            }

            JsonValue parameters = message["params"];
            if (!parameters.IsMissing && parameters.Kind != JsonKind.Object)
            {
                return Fail(400, IdOrNull(id), InvalidRequest, "Invalid request: \"params\" must be an object.");
            }

            if (id.IsMissing)
            {
                return HandleNotification(method.AsString!, parameters);
            }

            if (id.Kind != JsonKind.String && id.Kind != JsonKind.Number)
            {
                return Fail(400, null, InvalidRequest, "Invalid request: \"id\" must be a string or a number.");
            }

            return await HandleRequestAsync(request, method.AsString!, id, parameters, connectionClosed).ConfigureAwait(false);
        }

        private McpResponse HandleNotification(string method, JsonValue parameters)
        {
            if (method == "notifications/cancelled")
            {
                JsonValue requestId = parameters["requestId"];
                string? key = RequestKey(requestId);
                if (key != null)
                {
                    lock (_gate)
                    {
                        if (_running.TryGetValue(key, out CancellationTokenSource? cancel))
                        {
                            cancel.Cancel();
                        }
                    }
                }
            }

            // notifications/initialized và mọi thông báo khác: nhận, không làm gì (server không giữ trạng thái).
            return Accepted();
        }

        private async Task<McpResponse> HandleRequestAsync(McpRequest request, string method, JsonValue id, JsonValue parameters, CancellationToken connectionClosed)
        {
            string? modernVersion = parameters["_meta"][MetaVersionKey].AsString;
            bool modern = !parameters["_meta"][MetaVersionKey].IsMissing;

            if (modern)
            {
                if (modernVersion == null || !McpServerDefaults.ModernVersions.Contains(modernVersion))
                {
                    return UnsupportedVersion(id, modernVersion ?? parameters["_meta"][MetaVersionKey].ToJson());
                }

                string? mismatch = CheckModernHeaders(request, method, parameters, modernVersion);
                if (mismatch != null)
                {
                    return Fail(400, id, HeaderMismatch, "Header mismatch: " + mismatch);
                }
            }
            else if (request.ProtocolVersionHeader != null && method != "initialize")
            {
                if (McpServerDefaults.ModernVersions.Contains(request.ProtocolVersionHeader))
                {
                    return Fail(400, id, HeaderMismatch, "Header mismatch: MCP-Protocol-Version is " + request.ProtocolVersionHeader
                        + " but the request has no io.modelcontextprotocol/protocolVersion in params._meta.");
                }

                if (!McpServerDefaults.LegacyVersions.Contains(request.ProtocolVersionHeader))
                {
                    return UnsupportedVersion(id, request.ProtocolVersionHeader);
                }
            }

            switch (method)
            {
                case "initialize":
                    return Ok(id, Initialize(parameters, request.OnDemand));
                case "ping":
                    return Ok(id, JsonValue.NewObject());
                case "server/discover":
                    return Ok(id, Discover(request.OnDemand), modern);
                case "tools/list":
                    return Ok(id, ListTools(modern, request.OnDemand), modern);
                case "tools/call":
                    return await CallToolAsync(id, parameters, modern, connectionClosed).ConfigureAwait(false);
                default:
                    // Kiểu mới: phương thức không có thì HTTP 404 kèm -32601 (đặc tả 2026-07-28); kiểu cũ: lỗi JSON-RPC, HTTP 200.
                    return Fail(modern ? 404 : 200, id, MethodNotFound, "Method not found: " + method);
            }
        }

        private JsonValue Initialize(JsonValue parameters, bool onDemand)
        {
            string? requested = parameters["protocolVersion"].AsString;
            string version = requested != null && McpServerDefaults.LegacyVersions.Contains(requested)
                ? requested
                : McpServerDefaults.LegacyVersions[0];

            JsonValue result = JsonValue.NewObject()
                .Add("protocolVersion", version)
                .Add("capabilities", Capabilities())
                .Add("serverInfo", ServerInfo());
            string? instructions = InstructionsFor(onDemand);
            if (!string.IsNullOrEmpty(instructions))
            {
                result.Add("instructions", instructions);
            }

            return result;
        }

        private JsonValue Discover(bool onDemand)
        {
            JsonValue result = JsonValue.NewObject()
                .Add("supportedVersions", JsonValue.ArrayOf(SupportedVersions))
                .Add("capabilities", Capabilities());
            string? instructions = InstructionsFor(onDemand);
            if (!string.IsNullOrEmpty(instructions))
            {
                result.Add("instructions", instructions);
            }

            AddCacheHints(result);
            return result;
        }

        private string? InstructionsFor(bool onDemand) =>
            onDemand && !string.IsNullOrEmpty(_options.OnDemandInstructions) ? _options.OnDemandInstructions : _options.Instructions;

        private JsonValue ListTools(bool modern, bool onDemand)
        {
            JsonValue tools = JsonValue.NewArray();
            foreach (McpToolDefinition tool in _tools.ListTools())
            {
                tools.Append(onDemand ? tool.ToJson(true, _options.AlwaysLoadTools.Contains(tool.Name)) : tool.ToJson());
            }

            JsonValue result = JsonValue.NewObject().Add("tools", tools);
            if (modern)
            {
                AddCacheHints(result);
            }

            return result;
        }

        private async Task<McpResponse> CallToolAsync(JsonValue id, JsonValue parameters, bool modern, CancellationToken connectionClosed)
        {
            string? name = parameters["name"].AsString;
            if (string.IsNullOrEmpty(name))
            {
                return Fail(200, id, InvalidParams, "Invalid params: tools/call needs a string \"name\".");
            }

            if (!_tools.ListTools().Any(t => t.Name == name))
            {
                string? why = (_tools as IMcpUnlistedToolExplainer)?.ExplainUnlisted(name!);
                if (why != null)
                {
                    return Ok(id, McpToolResult.Error(why).ToJson(), modern);
                }

                string available = string.Join(", ", _tools.ListTools().Select(t => t.Name));
                return Fail(200, id, InvalidParams, "Unknown tool: " + name + ". Available tools: " + available + ".");
            }

            JsonValue arguments = parameters["arguments"];
            if (!arguments.HasValue)
            {
                arguments = JsonValue.NewObject();
            }
            else if (arguments.Kind != JsonKind.Object)
            {
                return Fail(200, id, InvalidParams, "Invalid params: \"arguments\" must be an object.");
            }

            string key = RequestKey(id)!;
            using (var cancel = CancellationTokenSource.CreateLinkedTokenSource(connectionClosed))
            {
                lock (_gate)
                {
                    _running[key] = cancel;
                }

                McpToolResult result;
                try
                {
                    result = await _tools.CallToolAsync(name!, arguments, cancel.Token).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    // Bên cung cấp lệnh phải tự bắt lỗi; đây chỉ là lớp chặn cuối. Không đưa nội dung lỗi (có thể chứa đường dẫn).
                    result = McpToolResult.Error("Internal error in AIchatREVIT while running " + name + " (" + ex.GetType().Name + "). The model was not changed by this call unless a later read shows otherwise.");
                }
                finally
                {
                    lock (_gate)
                    {
                        if (_running.TryGetValue(key, out CancellationTokenSource? current) && ReferenceEquals(current, cancel))
                        {
                            _running.Remove(key);
                        }
                    }
                }

                return Ok(id, result.ToJson(), modern);
            }
        }

        private string? CheckModernHeaders(McpRequest request, string method, JsonValue parameters, string version)
        {
            if (request.ProtocolVersionHeader == null)
            {
                return "missing MCP-Protocol-Version header.";
            }

            if (request.ProtocolVersionHeader != version)
            {
                return "MCP-Protocol-Version header '" + Short(request.ProtocolVersionHeader) + "' does not match params._meta value '" + version + "'.";
            }

            if (request.MethodHeader == null)
            {
                return "missing Mcp-Method header.";
            }

            if (request.MethodHeader != method)
            {
                return "Mcp-Method header '" + Short(request.MethodHeader) + "' does not match body method '" + Short(method) + "'.";
            }

            if (method == "tools/call")
            {
                string? name = parameters["name"].AsString;
                if (request.NameHeader == null)
                {
                    return "missing Mcp-Name header.";
                }

                string? decoded = DecodeHeaderValue(request.NameHeader);
                if (decoded == null || decoded != name)
                {
                    return "Mcp-Name header does not match params.name.";
                }
            }

            return null;
        }

        /// <summary>Giải mã dạng <c>=?base64?…?=</c> của đặc tả 2026-07-28 (giá trị không phải ASCII thường).</summary>
        internal static string? DecodeHeaderValue(string value)
        {
            const string prefix = "=?base64?";
            const string suffix = "?=";
            if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && value.EndsWith(suffix, StringComparison.Ordinal)
                && value.Length >= prefix.Length + suffix.Length)
            {
                try
                {
                    byte[] bytes = Convert.FromBase64String(value.Substring(prefix.Length, value.Length - prefix.Length - suffix.Length));
                    return new UTF8Encoding(false, true).GetString(bytes);
                }
                catch (Exception ex) when (ex is FormatException || ex is ArgumentException)
                {
                    return null;
                }
            }

            return value;
        }

        private JsonValue Capabilities() => JsonValue.NewObject().Add("tools", JsonValue.NewObject());

        private JsonValue ServerInfo() => JsonValue.NewObject()
            .Add("name", McpServerDefaults.ServerName)
            .Add("title", McpServerDefaults.ServerTitle)
            .Add("version", _options.ServerVersion);

        private static void AddCacheHints(JsonValue result)
        {
            // Đặc tả 2026-07-28: kết quả liệt kê có gợi ý lưu tạm. Danh sách lệnh không đổi trong một phiên Revit.
            result.Add("ttlMs", 3600000L).Add("cacheScope", "private");
        }

        private McpResponse UnsupportedVersion(JsonValue id, string requested)
        {
            JsonValue data = JsonValue.NewObject()
                .Add("supported", JsonValue.ArrayOf(SupportedVersions))
                .Add("requested", Short(requested));
            return new McpResponse(400, ErrorJson(id, UnsupportedProtocolVersion, "Unsupported protocol version", data));
        }

        private McpResponse Ok(JsonValue id, JsonValue result, bool modern = false)
        {
            if (modern)
            {
                result.Add("resultType", "complete");
                result.Add("_meta", JsonValue.NewObject().Add(MetaServerInfoKey, ServerInfo()));
            }

            JsonValue response = JsonValue.NewObject().Add("jsonrpc", "2.0").Add("id", id).Add("result", result);
            return new McpResponse(200, response.ToJson());
        }

        private static McpResponse Accepted() => new McpResponse(202, null);

        private static McpResponse Fail(int status, JsonValue? id, int code, string message)
        {
            return new McpResponse(status, ErrorJson(id, code, message, null));
        }

        /// <summary>Lỗi JSON-RPC; không biết id (JSON hỏng…) thì bỏ hẳn khoá id (đặc tả: "error response that has no id").</summary>
        internal static string ErrorJson(JsonValue? id, int code, string message, JsonValue? data)
        {
            JsonValue error = JsonValue.NewObject().Add("code", code).Add("message", message);
            if (data != null)
            {
                error.Add("data", data);
            }

            JsonValue response = JsonValue.NewObject().Add("jsonrpc", "2.0");
            if (id != null && id.HasValue)
            {
                response.Add("id", id);
            }

            return response.Add("error", error).ToJson();
        }

        private static JsonValue? IdOrNull(JsonValue id) =>
            id.Kind == JsonKind.String || id.Kind == JsonKind.Number ? id : null;

        private static string? RequestKey(JsonValue id) =>
            id.Kind == JsonKind.String ? "s:" + id.AsString : id.Kind == JsonKind.Number ? "n:" + id.NumberText : null;

        private static string Short(string text) => text.Length <= 80 ? text : text.Substring(0, 80) + "…";
    }
}
