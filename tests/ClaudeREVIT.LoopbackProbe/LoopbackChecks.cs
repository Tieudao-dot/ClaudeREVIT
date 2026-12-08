using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ClaudeREVIT.LoopbackProbe
{
    /// <summary>Kết quả một phép thử mở cổng trên 127.0.0.1.</summary>
    public sealed class LoopbackCheckResult
    {
        public LoopbackCheckResult(string name, bool success, string detail)
        {
            Name = name;
            Success = success;
            Detail = detail;
        }

        public string Name { get; }
        public bool Success { get; }
        public string Detail { get; }

        public override string ToString() => Name + ": " + (Success ? "OK" : "LOI") + " - " + Detail;
    }

    /// <summary>
    /// Câu hỏi kỹ thuật (a) của giai đoạn 0: nghe HTTP trên 127.0.0.1 có cần quyền admin không.
    /// Thử hai cách:
    ///  1. TcpListener gắn vào 127.0.0.1, tự trả lời HTTP (cách MCP server tự viết sẽ dùng);
    ///  2. HttpListener (http.sys trên Windows) với tiền tố http://127.0.0.1:port/ và http://localhost:port/.
    /// File này dùng chung cho chương trình thăm dò và cho test (liên kết vào project test).
    /// </summary>
    public static class LoopbackChecks
    {
        private const int TimeoutMs = 10000;
        private const string Body = "ok";

        public static string DescribeEnvironment()
        {
            var sb = new StringBuilder();
            sb.Append("framework=").Append(System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
            sb.Append("; os=").Append(System.Runtime.InteropServices.RuntimeInformation.OSDescription);
            sb.Append("; user=").Append(Environment.UserName);
            sb.Append("; isWindows=").Append(IsWindows);
            sb.Append("; elevatedAdmin=").Append(IsWindows ? IsElevatedAdministrator().ToString() : "n/a");
            return sb.ToString();
        }

        public static bool IsWindows => Environment.OSVersion.Platform == PlatformID.Win32NT;

        /// <summary>
        /// Tiến trình có đang chạy với quyền admin đã nâng (elevated) không.
        /// Với UAC bật, tài khoản admin chưa nâng quyền cũng trả về false.
        /// </summary>
        public static bool IsElevatedAdministrator()
        {
            if (!IsWindows)
            {
                return false;
            }

#pragma warning disable CA1416 // Chỉ gọi trên Windows (đã kiểm ở trên).
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
            {
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
#pragma warning restore CA1416
        }

        /// <summary>Cách 1: TcpListener trên 127.0.0.1, cổng do hệ điều hành chọn, tự trả lời một yêu cầu HTTP.</summary>
        public static LoopbackCheckResult TcpListenerOnLoopback()
        {
            const string name = "TcpListener 127.0.0.1:0";
            TcpListener? listener = null;
            try
            {
                listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                var endpoint = (IPEndPoint)listener.LocalEndpoint;
                if (!IPAddress.IsLoopback(endpoint.Address))
                {
                    return new LoopbackCheckResult(name, false, "dia chi nghe khong phai loopback: " + endpoint);
                }

                TcpListener serverListener = listener;
                Task server = Task.Run(() => ServeOneRawHttpRequest(serverListener));
                string response = SendRawHttpGet("127.0.0.1", endpoint.Port);
                if (!server.Wait(TimeoutMs))
                {
                    return new LoopbackCheckResult(name, false, "phia server khong xong trong thoi gian cho");
                }

                bool ok = response.StartsWith("HTTP/1.1 200", StringComparison.Ordinal) && response.EndsWith(Body, StringComparison.Ordinal);
                return new LoopbackCheckResult(name, ok, "port=" + endpoint.Port + "; response=" + FirstLine(response));
            }
            catch (Exception ex)
            {
                return new LoopbackCheckResult(name, false, Describe(ex));
            }
            finally
            {
                listener?.Stop();
            }
        }

        /// <summary>Cách 2: HttpListener với tiền tố http://{host}:{port}/ (host là "127.0.0.1" hoặc "localhost").</summary>
        public static LoopbackCheckResult HttpListenerPrefix(string host)
        {
            string name = "HttpListener http://" + host + ":<port>/";
            if (!HttpListener.IsSupported)
            {
                return new LoopbackCheckResult(name, false, "HttpListener.IsSupported=false");
            }

            int port = FindFreeLoopbackPort();
            string prefix = "http://" + host + ":" + port + "/";
            HttpListener? listener = null;
            try
            {
                listener = new HttpListener();
                listener.Prefixes.Add(prefix);
                listener.Start();

                HttpListener serverListener = listener;
                Task server = Task.Run(() =>
                {
                    HttpListenerContext context = serverListener.GetContext();
                    byte[] bytes = Encoding.ASCII.GetBytes(Body);
                    context.Response.StatusCode = 200;
                    context.Response.ContentLength64 = bytes.Length;
                    context.Response.OutputStream.Write(bytes, 0, bytes.Length);
                    context.Response.Close();
                });

                string response = SendRawHttpGet(host, port);
                if (!server.Wait(TimeoutMs))
                {
                    return new LoopbackCheckResult(name, false, "phia server khong xong trong thoi gian cho");
                }

                bool ok = response.StartsWith("HTTP/1.1 200", StringComparison.Ordinal) && response.EndsWith(Body, StringComparison.Ordinal);
                return new LoopbackCheckResult(name, ok, "prefix=" + prefix + "; response=" + FirstLine(response));
            }
            catch (HttpListenerException ex)
            {
                return new LoopbackCheckResult(name, false, "prefix=" + prefix + "; HttpListenerException ErrorCode=" + ex.ErrorCode + " (5 = Access denied): " + ex.Message);
            }
            catch (Exception ex)
            {
                return new LoopbackCheckResult(name, false, "prefix=" + prefix + "; " + Describe(ex));
            }
            finally
            {
                try
                {
                    listener?.Close();
                }
                catch (Exception)
                {
                    // Đóng lỗi thì bỏ qua: chỉ là phép thử.
                }
            }
        }

        private static int FindFreeLoopbackPort()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return port;
        }

        private static void ServeOneRawHttpRequest(TcpListener listener)
        {
            using (TcpClient client = listener.AcceptTcpClient())
            using (NetworkStream stream = client.GetStream())
            {
                stream.ReadTimeout = TimeoutMs;
                ReadUntilHeaderEnd(stream);
                string response = "HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: " + Body.Length + "\r\nConnection: close\r\n\r\n" + Body;
                byte[] bytes = Encoding.ASCII.GetBytes(response);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush();
            }
        }

        private static string SendRawHttpGet(string host, int port)
        {
            using (var client = new TcpClient())
            {
                client.ReceiveTimeout = TimeoutMs;
                client.SendTimeout = TimeoutMs;
                // Luôn nối tới 127.0.0.1; host chỉ dùng cho header Host (HttpListener so khớp theo header này).
                client.Connect(IPAddress.Loopback, port);
                using (NetworkStream stream = client.GetStream())
                {
                    string request = "GET / HTTP/1.1\r\nHost: " + host + ":" + port + "\r\nConnection: close\r\n\r\n";
                    byte[] bytes = Encoding.ASCII.GetBytes(request);
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush();

                    using (var memory = new MemoryStream())
                    {
                        stream.CopyTo(memory);
                        return Encoding.ASCII.GetString(memory.ToArray());
                    }
                }
            }
        }

        private static void ReadUntilHeaderEnd(Stream stream)
        {
            var buffer = new byte[1];
            int matched = 0;
            byte[] terminator = { (byte)'\r', (byte)'\n', (byte)'\r', (byte)'\n' };
            int total = 0;
            while (matched < terminator.Length)
            {
                int read = stream.Read(buffer, 0, 1);
                if (read == 0 || ++total > 16 * 1024)
                {
                    return;
                }

                matched = buffer[0] == terminator[matched] ? matched + 1 : (buffer[0] == terminator[0] ? 1 : 0);
            }
        }

        private static string FirstLine(string text)
        {
            int index = text.IndexOf('\r');
            return index >= 0 ? text.Substring(0, index) : text;
        }

        private static string Describe(Exception ex)
        {
            string text = ex.GetType().Name + ": " + ex.Message;
            if (ex is SocketException socketException)
            {
                text += " (SocketErrorCode=" + socketException.SocketErrorCode + ")";
            }

            return text;
        }
    }
}
