using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AIchatREVIT.Mcp
{
    /// <summary>
    /// MCP server HTTP tối giản, tự viết trên <see cref="TcpListener"/> (bước test giai đoạn 1 đã thử trên CI Windows: tài
    /// khoản thường mở được cổng 127.0.0.1 bằng cách này, không cần quyền admin). Một bộ mã cho cả ba nền.
    /// <para>
    /// Lớp kiểm, theo thứ tự, trước khi đọc thân yêu cầu: kết nối phải từ loopback; header <c>Host</c> phải là
    /// 127.0.0.1 / localhost đúng cổng (chống DNS rebinding); <c>Origin</c> nếu có cũng vậy (403); mã Bearer đúng (401);
    /// chỉ <c>POST /mcp</c> (GET / DELETE / OPTIONS: 405, đường khác: 404); có <c>Content-Length</c> (411), không quá giới
    /// hạn (413); kiểu nội dung JSON (415); thân là UTF-8 hợp lệ (400). Không có CORS: không trả header
    /// <c>Access-Control-*</c> nào. Mỗi kết nối một yêu cầu (<c>Connection: close</c>).
    /// </para>
    /// </summary>
    public sealed class McpHttpServer : IDisposable
    {
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        private readonly McpProtocol _protocol;
        private readonly McpToken _token;
        private readonly McpServerOptions _options;
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private readonly object _gate = new object();
        private readonly HashSet<TcpClient> _clients = new HashSet<TcpClient>();
        private TcpListener? _listener;
        private Task? _acceptLoop;
        private int _active;
        private bool _disposed;
        private string? _faultReason;
        private int _restarts;
        private string? _inheritanceFailure;

        public McpHttpServer(IMcpToolProvider tools, McpToken token, McpServerOptions? options = null)
        {
            _options = options ?? new McpServerOptions();
            _protocol = new McpProtocol(tools, _options);
            _token = token ?? throw new ArgumentNullException(nameof(token));
        }

        /// <summary>Cổng hệ điều hành đã chọn (0 khi chưa chạy).</summary>
        public int Port { get; private set; }

        /// <summary>Địa chỉ cho Claude Code, vd <c>http://127.0.0.1:52344/mcp</c>.</summary>
        public string Url => "http://127.0.0.1:" + Port.ToString(CultureInfo.InvariantCulture) + McpServerDefaults.EndpointPath;

        /// <summary>URL cho chế độ nạp lệnh theo nhu cầu (cùng cổng, cùng mã Bearer, thêm truy vấn <see cref="McpServerDefaults.OnDemandQuery"/>).</summary>
        public string OnDemandUrl => Url + "?" + McpServerDefaults.OnDemandQuery;

        private static bool IsOnDemandTarget(string target)
        {
            int query = target.IndexOf('?');
            return query >= 0 && string.Equals(target.Substring(query + 1), McpServerDefaults.OnDemandQuery, StringComparison.Ordinal);
        }

        public bool IsRunning => _listener != null && !_stop.IsCancellationRequested && Volatile.Read(ref _faultReason) == null;

        /// <summary>
        /// Giai đoạn 4: lý do server đã thôi nhận kết nối dù chưa ai tắt (cổng nghe hỏng và dựng lại không được), hoặc null.
        /// </summary>
        public string? FaultReason => Volatile.Read(ref _faultReason);

        /// <summary>Số lần đã dựng lại cổng nghe (cùng số cổng, nên file cấu hình MCP của Claude Code vẫn đúng).</summary>
        public int ListenerRestarts => Volatile.Read(ref _restarts);

        /// <summary>
        /// Giai đoạn 4: server thôi nhận kết nối mà không phải do <see cref="Stop"/> (lỗi 10 của bước test giai đoạn 3: trước đây
        /// vòng nhận dừng im lặng). Gọi một lần, trên luồng nền, kèm lý do kỹ thuật ngắn. Add-in báo người dùng trong khung chat.
        /// </summary>
        public event Action<string>? Faulted;

        /// <summary>
        /// Lý do không bỏ được cờ kế thừa của một socket (lần đầu), hoặc null. Server vẫn chạy: mã Bearer vẫn bắt buộc, chỉ có
        /// thể cổng còn mở sau khi tắt nếu lúc đó tiến trình con còn sống.
        /// </summary>
        public string? InheritanceFailureReason => Volatile.Read(ref _inheritanceFailure);

        /// <summary>Báo <see cref="InheritanceFailureReason"/>, nhiều nhất một lần. Add-in ghi vào nhật ký lệnh.</summary>
        public event Action<string>? InheritanceFailed;

        /// <summary>Test: thay lời gọi bỏ cờ kế thừa (nhận từng socket, trả lý do nếu hỏng). Đặt trước <see cref="Start"/>.</summary>
        internal Func<Socket, string?> DisableInheritance { get; set; } = socket => HandleInheritance.TryDisable(() => socket.Handle);

        /// <summary>
        /// Mở cổng trống trên 127.0.0.1 và bắt đầu nhận kết nối. Lỗi mở cổng ném <see cref="SocketException"/>. Server đã
        /// <see cref="Stop"/> thì không chạy lại được: dựng server mới.
        /// </summary>
        public void Start()
        {
            string? inheritance;
            lock (_gate)
            {
                if (_disposed)
                {
                    throw new ObjectDisposedException(nameof(McpHttpServer));
                }

                if (_stop.IsCancellationRequested)
                {
                    // Trước đây Stop → Start → Stop để cổng nghe mở mãi: Stop lần hai thoát sớm.
                    throw new InvalidOperationException("Server đã tắt, không chạy lại được.");
                }

                if (_listener != null)
                {
                    throw new InvalidOperationException("Server đã chạy.");
                }

                var listener = new TcpListener(McpServerDefaults.BindAddress, McpServerDefaults.Port);
                inheritance = Listen(listener);
                _listener = listener;
                Port = ((IPEndPoint)listener.LocalEndpoint).Port;
                _acceptLoop = Task.Run(AcceptLoopAsync);
            }

            ReportInheritance(inheritance);
        }

        /// <summary>Bật nghe trên một cổng vừa tạo; trả lý do nếu không bỏ được cờ kế thừa (vẫn nghe).</summary>
        private string? Listen(TcpListener listener)
        {
            listener.ExclusiveAddressUse = true;

            // Trước Start, ngay sau khi tạo: khoảng hở để một tiến trình con kế thừa socket là ngắn nhất.
            string? failure = DisableInheritance(listener.Server);
            listener.Start();
            return failure;
        }

        /// <summary>Thôi nhận kết nối, đóng các kết nối đang mở, chờ vòng nhận thoát (tối đa vài giây).</summary>
        public void Stop()
        {
            if (_stop.IsCancellationRequested)
            {
                return;
            }

            _stop.Cancel();
            lock (_gate)
            {
                // Trong khoá: vòng nhận đang dựng lại cổng nghe (cũng trong khoá) thì không mở lại sau khi đã tắt.
                try
                {
                    _listener?.Stop();
                }
                catch (SocketException)
                {
                    // Đang đóng: bỏ qua.
                }

                foreach (TcpClient client in _clients)
                {
                    TryClose(client);
                }

                _clients.Clear();
            }

            try
            {
                _acceptLoop?.Wait(TimeSpan.FromSeconds(5));
            }
            catch (AggregateException)
            {
                // Vòng nhận đã kết thúc vì lỗi khi đóng: bỏ qua.
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            Stop();
            _disposed = true;
            _stop.Dispose();
        }

        private async Task AcceptLoopAsync()
        {
            int transientErrors = 0;
            while (!_stop.IsCancellationRequested)
            {
                TcpListener listener;
                lock (_gate)
                {
                    listener = _listener!;
                }

                TcpClient client;
                try
                {
                    client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    transientErrors = 0;
                }
                catch (Exception) when (_stop.IsCancellationRequested)
                {
                    return;
                }
                catch (SocketException) when (++transientErrors <= MaxTransientAcceptErrors)
                {
                    // Lỗi một kết nối (vd bị huỷ giữa chừng): nhận tiếp.
                    continue;
                }
                catch (Exception ex)
                {
                    // Cổng nghe hỏng (bị đóng ngoài ý muốn, lỗi lặp lại liên tục…): trước giai đoạn 4 vòng này dừng im lặng và Claude
                    // mất kết nối tới khi khởi động lại Revit. Nay dựng lại cổng nghe cùng số cổng; không được thì báo ra ngoài.
                    transientErrors = 0;
                    if (ListenerRestarts >= McpLimits.MaxListenerRestarts || !await TryRestartListenerAsync().ConfigureAwait(false))
                    {
                        if (!_stop.IsCancellationRequested)
                        {
                            ReportFault(ex.GetType().Name + ": " + ex.Message);
                        }

                        return;
                    }

                    continue;
                }

                // Ngay sau khi nhận, trước mọi việc khác: tiến trình con chạy sau đó không giữ được kết nối này.
                ReportInheritance(DisableInheritance(client.Client));
                _ = Task.Run(() => ServeClientAsync(client));
            }
        }

        private int MaxTransientAcceptErrors => McpLimits.MaxTransientAcceptErrors;

        /// <summary>Dựng lại cổng nghe trên đúng số cổng cũ, thử vài lần. Trả false nếu không được hoặc server đang tắt.</summary>
        private async Task<bool> TryRestartListenerAsync()
        {
            for (int attempt = 1; attempt <= Math.Max(1, _options.ListenerRestartAttempts); attempt++)
            {
                if (attempt > 1)
                {
                    try
                    {
                        await Task.Delay(_options.ListenerRestartDelay, _stop.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        return false;
                    }
                }

                bool rebuilt = false;
                string? inheritance = null;
                lock (_gate)
                {
                    if (_stop.IsCancellationRequested)
                    {
                        return false;
                    }

                    try
                    {
                        _listener?.Stop();
                    }
                    catch (Exception)
                    {
                        // Cổng cũ đã hỏng: bỏ qua.
                    }

                    try
                    {
                        if (FailListenerRestartsForTest)
                        {
                            throw new SocketException((int)SocketError.AddressAlreadyInUse);
                        }

                        var listener = new TcpListener(McpServerDefaults.BindAddress, Port);
                        inheritance = Listen(listener);
                        _listener = listener;
                        Interlocked.Increment(ref _restarts);
                        rebuilt = true;
                    }
                    catch (Exception)
                    {
                        // Cổng đang bị chương trình khác giữ…: thử lại sau.
                    }
                }

                if (rebuilt)
                {
                    ReportInheritance(inheritance);
                    return true;
                }
            }

            return false;
        }

        private void ReportFault(string reason)
        {
            if (Interlocked.CompareExchange(ref _faultReason, reason, null) != null)
            {
                return;
            }

            Notify(Faulted, reason);
        }

        private void ReportInheritance(string? reason)
        {
            if (reason != null && Interlocked.CompareExchange(ref _inheritanceFailure, reason, null) == null)
            {
                Notify(InheritanceFailed, reason);
            }
        }

        private static void Notify(Action<string>? handlers, string reason)
        {
            if (handlers == null)
            {
                return;
            }

            foreach (Action<string> handler in handlers.GetInvocationList().Cast<Action<string>>())
            {
                try
                {
                    handler(reason);
                }
                catch (Exception)
                {
                    // Bên nghe lỗi không làm hỏng server.
                }
            }
        }

        /// <summary>Test: đóng cổng nghe như khi nó hỏng ngoài ý muốn (không qua <see cref="Stop"/>).</summary>
        internal void BreakListenerForTest()
        {
            lock (_gate)
            {
                _listener?.Stop();
            }
        }

        /// <summary>Test: mọi lần dựng lại cổng nghe đều thất bại.</summary>
        internal bool FailListenerRestartsForTest { get; set; }

        private async Task ServeClientAsync(TcpClient client)
        {
            bool counted = false;
            try
            {
                lock (_gate)
                {
                    if (_stop.IsCancellationRequested)
                    {
                        TryClose(client);
                        return;
                    }

                    _clients.Add(client);
                }

                if (!(client.Client.RemoteEndPoint is IPEndPoint remote) || !IPAddress.IsLoopback(remote.Address))
                {
                    return; // chỉ phục vụ máy này; đóng ngay, không trả lời gì
                }

                NetworkStream stream = client.GetStream();
                if (Interlocked.Increment(ref _active) > _options.MaxConcurrentConnections)
                {
                    counted = true;
                    await WriteWithTimeoutAsync(client, stream, 503, McpProtocol.ErrorJson(null, McpProtocol.InternalError, "Too many concurrent requests; retry shortly.", null)).ConfigureAwait(false);
                    return;
                }

                counted = true;
                await ServeRequestAsync(client, stream).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Mọi lỗi của một kết nối (đóng ngang, quá giờ, server đang tắt) chỉ đóng kết nối đó; không lọt ra ngoài.
            }
            finally
            {
                if (counted)
                {
                    Interlocked.Decrement(ref _active);
                }

                // Đóng êm: báo hết dữ liệu rồi đọc bỏ phần yêu cầu chưa đọc (vd lúc trả 503 / 413 / 401 sớm). Đóng ngay khi
                // còn dữ liệu chưa đọc thì Windows gửi RST, máy khách mất luôn câu trả lời lỗi. Kết nối vẫn trong _clients
                // nên Stop() cắt được.
                if (!_stop.IsCancellationRequested)
                {
                    await DrainAndCloseAsync(client, _options.CloseLinger, _options.ReceiveTimeout, _options.MaxBodyBytes + _options.MaxHeaderBytes).ConfigureAwait(false);
                }

                lock (_gate)
                {
                    _clients.Remove(client);
                }

                TryClose(client);
            }
        }

        private async Task ServeRequestAsync(TcpClient client, NetworkStream stream)
        {
            HttpHead? head;
            byte[] leftover;
            string bodyText;
            using (var receive = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token))
            {
                receive.CancelAfter(_options.ReceiveTimeout);
                using (receive.Token.Register(() => TryClose(client)))
                {
                    (head, leftover) = await ReadHeadAsync(stream, receive.Token).ConfigureAwait(false);
                    if (head == null)
                    {
                        await WriteErrorAsync(stream, 400, "Bad request: malformed HTTP request head.").ConfigureAwait(false);
                        return;
                    }

                    string? refusal = Check(head, out int status);
                    if (refusal != null)
                    {
                        await WriteErrorAsync(stream, status, refusal, status == 401 ? "WWW-Authenticate: Bearer realm=\"aichatrevit\"" : status == 405 ? "Allow: POST" : null).ConfigureAwait(false);
                        return;
                    }

                    string? expect = head.Get("Expect");
                    if (expect != null && expect.Equals("100-continue", StringComparison.OrdinalIgnoreCase))
                    {
                        byte[] cont = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                        await stream.WriteAsync(cont, 0, cont.Length, receive.Token).ConfigureAwait(false);
                    }

                    int length = head.ContentLength;
                    byte[] body = new byte[length];
                    int have = Math.Min(leftover.Length, length);
                    Buffer.BlockCopy(leftover, 0, body, 0, have);
                    while (have < length)
                    {
                        int read = await stream.ReadAsync(body, have, length - have, receive.Token).ConfigureAwait(false);
                        if (read == 0)
                        {
                            return; // đóng giữa chừng
                        }

                        have += read;
                    }

                    string text;
                    try
                    {
                        text = StrictUtf8.GetString(body);
                    }
                    catch (DecoderFallbackException)
                    {
                        await WriteErrorAsync(stream, 400, "Bad request: the body is not valid UTF-8.").ConfigureAwait(false);
                        return;
                    }

                    bodyText = text;
                }
            }

            // Từ đây không còn giới hạn thời gian nhận: lệnh có thể chờ Revit (bộ chuyển lệnh tự có thời gian chờ). Claude Code
            // đóng kết nối thì huỷ lệnh chưa chạy.
            using (var closed = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token))
            {
                Task<McpResponse> handling = _protocol.HandleAsync(
                    new McpRequest(bodyText, head.Get("MCP-Protocol-Version"), head.Get("Mcp-Method"), head.Get("Mcp-Name"), IsOnDemandTarget(head.Target)),
                    closed.Token);
                while (!handling.IsCompleted)
                {
                    Task delay = Task.Delay(_options.DisconnectPollInterval);
                    if (await Task.WhenAny(handling, delay).ConfigureAwait(false) == handling)
                    {
                        break;
                    }

                    if (!closed.IsCancellationRequested && IsDisconnected(client))
                    {
                        closed.Cancel();
                    }
                }

                McpResponse response = await handling.ConfigureAwait(false);
                await WriteWithTimeoutAsync(client, stream, response.Status, response.Body).ConfigureAwait(false);
            }
        }

        /// <summary>Kiểm header; trả lý do từ chối (kèm mã HTTP) hoặc null nếu hợp lệ.</summary>
        private string? Check(HttpHead head, out int status)
        {
            string port = Port.ToString(CultureInfo.InvariantCulture);
            string? host = head.Get("Host");
            if (host == null || head.Count("Host") != 1)
            {
                status = 400;
                return "Bad request: exactly one Host header is required.";
            }

            if (!IsLocalAuthority(host, port))
            {
                status = 403;
                return "Forbidden: unexpected Host header.";
            }

            if (head.Count("Origin") > 1)
            {
                status = 403;
                return "Forbidden: more than one Origin header.";
            }

            string? origin = head.Get("Origin");
            if (origin != null && !IsLocalOrigin(origin, port))
            {
                status = 403;
                return "Forbidden: unexpected Origin header.";
            }

            if (head.Count("Authorization") != 1 || !TryBearer(head.Get("Authorization")!, out string? token) || !_token.Matches(token))
            {
                status = 401;
                return "Unauthorized: missing or wrong bearer token.";
            }

            string path = head.Target;
            int query = path.IndexOf('?');
            if (query >= 0)
            {
                path = path.Substring(0, query);
            }

            if (!string.Equals(path, McpServerDefaults.EndpointPath, StringComparison.Ordinal))
            {
                status = 404;
                return "Not found: the MCP endpoint is " + McpServerDefaults.EndpointPath + ".";
            }

            if (head.Method != "POST")
            {
                status = 405;
                return "Method not allowed: use POST.";
            }

            if (head.Get("Transfer-Encoding") != null || head.Count("Content-Length") != 1 || head.ContentLength < 0)
            {
                status = 411;
                return "Length required: send exactly one valid Content-Length header and no Transfer-Encoding.";
            }

            if (head.ContentLength > _options.MaxBodyBytes)
            {
                status = 413;
                return "Payload too large: the body is limited to " + _options.MaxBodyBytes.ToString(CultureInfo.InvariantCulture) + " bytes.";
            }

            string? contentType = head.Get("Content-Type");
            string mediaType = contentType == null ? string.Empty : contentType.Split(';')[0].Trim();
            if (!mediaType.Equals("application/json", StringComparison.OrdinalIgnoreCase))
            {
                status = 415;
                return "Unsupported media type: use Content-Type: application/json.";
            }

            status = 200;
            return null;
        }

        internal static bool IsLocalAuthority(string authority, string port)
        {
            return authority.Equals("127.0.0.1:" + port, StringComparison.OrdinalIgnoreCase)
                || authority.Equals("localhost:" + port, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsLocalOrigin(string origin, string port)
        {
            return origin.Equals("http://127.0.0.1:" + port, StringComparison.OrdinalIgnoreCase)
                || origin.Equals("http://localhost:" + port, StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryBearer(string value, out string? token)
        {
            token = null;
            const string scheme = "Bearer ";
            if (!value.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            token = value.Substring(scheme.Length).Trim();
            return token.Length > 0;
        }

        private static bool IsDisconnected(TcpClient client)
        {
            try
            {
                Socket socket = client.Client;
                return socket.Poll(0, SelectMode.SelectRead) && socket.Available == 0;
            }
            catch (Exception ex) when (ex is SocketException || ex is ObjectDisposedException)
            {
                return true;
            }
        }

        private async Task<(HttpHead?, byte[])> ReadHeadAsync(NetworkStream stream, CancellationToken cancellation)
        {
            var buffer = new byte[Math.Min(_options.MaxHeaderBytes, 8192)];
            var all = new MemoryStream();
            while (true)
            {
                int read = await stream.ReadAsync(buffer, 0, buffer.Length, cancellation).ConfigureAwait(false);
                if (read == 0)
                {
                    return (null, new byte[0]);
                }

                all.Write(buffer, 0, read);
                byte[] data = all.GetBuffer();
                int length = (int)all.Length;
                int end = IndexOfHeadEnd(data, length);
                if (end >= 0)
                {
                    if (end > _options.MaxHeaderBytes)
                    {
                        return (null, new byte[0]);
                    }

                    HttpHead? head = HttpHead.Parse(Encoding.ASCII.GetString(data, 0, end));
                    var leftover = new byte[length - end - 4];
                    Buffer.BlockCopy(data, end + 4, leftover, 0, leftover.Length);
                    return (head, leftover);
                }

                if (length > _options.MaxHeaderBytes)
                {
                    return (null, new byte[0]);
                }
            }
        }

        private static int IndexOfHeadEnd(byte[] data, int length)
        {
            for (int i = 0; i + 3 < length; i++)
            {
                if (data[i] == '\r' && data[i + 1] == '\n' && data[i + 2] == '\r' && data[i + 3] == '\n')
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// Ghi câu trả lời có hạn giờ (<see cref="McpServerOptions.SendTimeout"/>): bên nhận không đọc thì đóng kết nối, không
        /// giữ một chỗ kết nối mãi (lỗi 11 của bước test giai đoạn 3).
        /// </summary>
        private async Task WriteWithTimeoutAsync(TcpClient client, NetworkStream stream, int status, string? body)
        {
            using (var send = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token))
            {
                send.CancelAfter(_options.SendTimeout);
                using (send.Token.Register(() => TryClose(client)))
                {
                    await WriteAsync(stream, status, body, null).ConfigureAwait(false);
                }
            }
        }

        private static Task WriteErrorAsync(NetworkStream stream, int status, string message, string? extraHeader = null)
        {
            return WriteAsync(stream, status, McpProtocol.ErrorJson(null, McpProtocol.InvalidRequest, message, null), extraHeader);
        }

        private static async Task WriteAsync(NetworkStream stream, int status, string? body, string? extraHeader)
        {
            byte[] content = body == null ? new byte[0] : StrictUtf8.GetBytes(body);
            var head = new StringBuilder();
            head.Append("HTTP/1.1 ").Append(status.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(Reason(status)).Append("\r\n");
            if (body != null)
            {
                head.Append("Content-Type: application/json; charset=utf-8\r\n");
            }

            head.Append("Content-Length: ").Append(content.Length.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
            head.Append("Cache-Control: no-store\r\n");
            head.Append("X-Content-Type-Options: nosniff\r\n");
            head.Append("Connection: close\r\n");
            if (extraHeader != null)
            {
                head.Append(extraHeader).Append("\r\n");
            }

            head.Append("\r\n");
            byte[] headBytes = Encoding.ASCII.GetBytes(head.ToString());
            await stream.WriteAsync(headBytes, 0, headBytes.Length).ConfigureAwait(false);
            if (content.Length > 0)
            {
                await stream.WriteAsync(content, 0, content.Length).ConfigureAwait(false);
            }

            await stream.FlushAsync().ConfigureAwait(false);
        }

        private static string Reason(int status)
        {
            switch (status)
            {
                case 200: return "OK";
                case 202: return "Accepted";
                case 400: return "Bad Request";
                case 401: return "Unauthorized";
                case 403: return "Forbidden";
                case 404: return "Not Found";
                case 405: return "Method Not Allowed";
                case 411: return "Length Required";
                case 413: return "Payload Too Large";
                case 415: return "Unsupported Media Type";
                case 503: return "Service Unavailable";
                default: return "Error";
            }
        }

        /// <summary>
        /// Đọc bỏ phần yêu cầu máy khách còn đang gửi rồi mới để đóng. Dừng khi máy khách im quá <paramref name="idle"/> (tính
        /// lại sau mỗi lần nhận được dữ liệu, không tính từ lúc bắt đầu: máy bận làm máy khách gửi chậm hơn một hạn cố định,
        /// và đóng khi còn dữ liệu tới thì Windows gửi RST, máy khách mất câu trả lời lỗi), khi đã quá
        /// <paramref name="maxTotal"/> kể từ lúc bắt đầu (máy khách nhỏ giọt không giữ chỗ kết nối mãi), hoặc khi đã đọc đủ
        /// <paramref name="maxBytes"/>.
        /// </summary>
        private static async Task DrainAndCloseAsync(TcpClient client, TimeSpan idle, TimeSpan maxTotal, int maxBytes)
        {
            try
            {
                Socket? socket = client.Client;
                if (socket == null || !socket.Connected)
                {
                    return;
                }

                // Lấy stream trước: sau Shutdown, TcpClient coi như đã ngắt và GetStream() ném lỗi.
                NetworkStream stream = client.GetStream();
                socket.Shutdown(SocketShutdown.Send);
                byte[] buffer = new byte[8192];
                DateTime hardDeadline = DateTime.UtcNow + (maxTotal > idle ? maxTotal : idle);
                DateTime deadline = DateTime.UtcNow + idle;
                int total = 0;
                while (total < maxBytes)
                {
                    TimeSpan left = (deadline < hardDeadline ? deadline : hardDeadline) - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero)
                    {
                        return;
                    }

                    Task<int> read = stream.ReadAsync(buffer, 0, buffer.Length);
                    if (await Task.WhenAny(read, Task.Delay(left)).ConfigureAwait(false) != read)
                    {
                        _ = read.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                        return;
                    }

                    int n = await read.ConfigureAwait(false);
                    if (n <= 0)
                    {
                        return;
                    }

                    total += n;
                    deadline = DateTime.UtcNow + idle;
                }
            }
            catch (Exception)
            {
                // Máy khách đã đóng / kết nối đã bị cắt: không còn gì để làm êm.
            }
        }

        private static void TryClose(TcpClient client)
        {
            try
            {
                client.Close();
            }
            catch (Exception)
            {
                // Đã đóng.
            }
        }

        /// <summary>Dòng yêu cầu và header của một yêu cầu HTTP/1.x.</summary>
        private sealed class HttpHead
        {
            private readonly List<KeyValuePair<string, string>> _headers = new List<KeyValuePair<string, string>>();

            private HttpHead(string method, string target)
            {
                Method = method;
                Target = target;
            }

            public string Method { get; }

            public string Target { get; }

            public int ContentLength
            {
                get
                {
                    string? value = Get("Content-Length");
                    return value != null && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : -1;
                }
            }

            public static HttpHead? Parse(string text)
            {
                string[] lines = text.Split(new[] { "\r\n" }, StringSplitOptions.None);
                string[] first = lines[0].Split(' ');
                if (first.Length != 3 || !first[2].StartsWith("HTTP/1.", StringComparison.Ordinal) || first[0].Length == 0 || first[1].Length == 0)
                {
                    return null;
                }

                var head = new HttpHead(first[0], first[1]);
                for (int i = 1; i < lines.Length; i++)
                {
                    string line = lines[i];
                    int colon = line.IndexOf(':');
                    if (colon <= 0 || line[0] == ' ' || line[0] == '\t')
                    {
                        return null; // header hỏng hoặc header gập dòng (đã bỏ trong HTTP/1.1)
                    }

                    string name = line.Substring(0, colon).Trim();
                    string value = line.Substring(colon + 1).Trim();
                    foreach (char c in value)
                    {
                        if (c < ' ' && c != '\t')
                        {
                            return null;
                        }
                    }

                    head._headers.Add(new KeyValuePair<string, string>(name, value));
                }

                return head;
            }

            public string? Get(string name)
            {
                foreach (KeyValuePair<string, string> header in _headers)
                {
                    if (string.Equals(header.Key, name, StringComparison.OrdinalIgnoreCase))
                    {
                        return header.Value;
                    }
                }

                return null;
            }

            public int Count(string name)
            {
                int count = 0;
                foreach (KeyValuePair<string, string> header in _headers)
                {
                    if (string.Equals(header.Key, name, StringComparison.OrdinalIgnoreCase))
                    {
                        count++;
                    }
                }

                return count;
            }
        }
    }
}
