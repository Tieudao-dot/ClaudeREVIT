using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AIchatREVIT.Device
{
    public enum TransportOutcome
    {
        /// <summary>Có thân trả lời (HTTP 200).</summary>
        Answered,

        /// <summary>Không kết nối được (không có mạng, không phân giải được tên máy chủ…).</summary>
        NoNetwork,

        /// <summary>Kết nối được nhưng máy chủ không trả lời kịp, hoặc trả mã HTTP lỗi / chuyển hướng lạ.</summary>
        ServerNoAnswer,
    }

    public sealed class TransportResult
    {
        public TransportResult(TransportOutcome outcome, string? body = null)
        {
            Outcome = outcome;
            Body = body;
        }

        public TransportOutcome Outcome { get; }

        public string? Body { get; }
    }

    /// <summary>Đường gửi một yêu cầu POST tới web app (test thay bằng bản giả, không gọi mạng).</summary>
    public interface IDeviceTransport
    {
        Task<TransportResult> PostAsync(Uri webApp, string jsonBody, TimeSpan timeout, CancellationToken cancellationToken);
    }

    /// <summary>
    /// Gửi POST bằng <see cref="HttpClient"/>, tự đi theo chuyển hướng của Google (giao-thuc.md mục 3): không để HttpClient tự
    /// đi (mỗi nền đổi POST thành GET khác nhau); chỉ đi tiếp tới <c>https://script.googleusercontent.com</c> hoặc
    /// <c>https://script.google.com</c>, bằng GET không thân, tối đa <see cref="DeviceLimits.MaxRedirects"/> lần. Thân trả lời
    /// dài quá <see cref="DeviceLimits.MaxResponseChars"/> thì bỏ, đọc từng khúc nên máy chủ trả rất dài (không báo độ dài) cũng không
    /// làm đầy bộ nhớ; thời gian chờ tính cả lúc đọc thân (máy chủ gửi nhỏ giọt mãi cũng dừng đúng hạn, kể cả trên .NET Framework
    /// nơi luồng mạng không nghe lệnh huỷ: hết giờ thì đóng luồng).
    /// </summary>
    public sealed class HttpDeviceTransport : IDeviceTransport, IDisposable
    {
        private readonly HttpClient _client;

        public HttpDeviceTransport()
            : this(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
        }

        /// <summary>Test thay đường mạng bằng bản giả (không gọi mạng thật).</summary>
        internal HttpDeviceTransport(HttpMessageHandler handler)
        {
            _client = new HttpClient(handler, true) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
            _client.DefaultRequestHeaders.UserAgent.ParseAdd("AIchatREVIT");
        }

        public async Task<TransportResult> PostAsync(Uri webApp, string jsonBody, TimeSpan timeout, CancellationToken cancellationToken)
        {
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                linked.CancelAfter(timeout);
                bool connected = false;
                try
                {
                    var request = new HttpRequestMessage(HttpMethod.Post, webApp)
                    {
                        Content = new StringContent(jsonBody, Encoding.UTF8, "application/json"),
                    };
                    HttpResponseMessage response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token).ConfigureAwait(false);
                    connected = true;
                    for (int hop = 0; ; hop++)
                    {
                        Uri? next;
                        try
                        {
                            int code = (int)response.StatusCode;
                            if (code == 200)
                            {
                                string? body = await ReadBoundedAsync(response, linked.Token).ConfigureAwait(false);
                                return body == null ? new TransportResult(TransportOutcome.ServerNoAnswer) : new TransportResult(TransportOutcome.Answered, body);
                            }

                            next = (code == 301 || code == 302 || code == 303 || code == 307) ? NextHop(webApp, response.Headers.Location) : null;
                            if (next == null || hop >= DeviceLimits.MaxRedirects)
                            {
                                return new TransportResult(TransportOutcome.ServerNoAnswer);
                            }
                        }
                        finally
                        {
                            response.Dispose();
                        }

                        // Chỉ GET, không thân, không gửi lại dữ liệu máy (giao-thuc.md mục 3).
                        response = await _client.SendAsync(new HttpRequestMessage(HttpMethod.Get, next), HttpCompletionOption.ResponseHeadersRead, linked.Token).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    return new TransportResult(TransportOutcome.ServerNoAnswer);
                }
                catch (HttpRequestException)
                {
                    return new TransportResult(connected ? TransportOutcome.ServerNoAnswer : TransportOutcome.NoNetwork);
                }
                catch (WebException)
                {
                    return new TransportResult(connected ? TransportOutcome.ServerNoAnswer : TransportOutcome.NoNetwork);
                }
                catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException)
                {
                    // Mất kết nối giữa chừng, hoặc luồng bị đóng vì hết giờ (xem ReadBoundedAsync).
                    cancellationToken.ThrowIfCancellationRequested();
                    return new TransportResult(connected ? TransportOutcome.ServerNoAnswer : TransportOutcome.NoNetwork);
                }
            }
        }

        public void Dispose() => _client.Dispose();

        /// <summary>Chỉ đi tiếp tới máy chủ của Google bằng https (giao-thuc.md mục 3 bước 2).</summary>
        internal static Uri? NextHop(Uri origin, Uri? location)
        {
            if (location == null)
            {
                return null;
            }

            Uri target = location.IsAbsoluteUri ? location : new Uri(origin, location);
            if (target.Scheme != Uri.UriSchemeHttps || !target.IsDefaultPort)
            {
                return null;
            }

            string host = target.Host.ToLowerInvariant();
            return host == "script.googleusercontent.com" || host == "script.google.com" ? target : null;
        }

        private static async Task<string?> ReadBoundedAsync(HttpResponseMessage response, CancellationToken token)
        {
            const long maxBytes = DeviceLimits.MaxResponseChars * 4L;
            long? length = response.Content.Headers.ContentLength;
            if (length.HasValue && length.Value > maxBytes)
            {
                return null;
            }

            Stream stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using (stream)
            using (token.Register(() => CloseQuietly(stream, response)))
            using (var memory = new MemoryStream())
            {
                var buffer = new byte[8192];
                while (true)
                {
                    token.ThrowIfCancellationRequested();
                    int read = await stream.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false);
                    if (read <= 0)
                    {
                        break;
                    }

                    if (memory.Length + read > maxBytes)
                    {
                        return null; // Dài quá: dừng đọc ngay, không đọc hết.
                    }

                    memory.Write(buffer, 0, read);
                }

                token.ThrowIfCancellationRequested();
                string text = Encoding.UTF8.GetString(memory.ToArray());
                return text.Length > DeviceLimits.MaxResponseChars ? null : text;
            }
        }

        /// <summary>Hết giờ: đóng luồng để lần đọc đang chờ dừng lại (luồng mạng của .NET Framework không nghe lệnh huỷ).</summary>
        private static void CloseQuietly(Stream stream, HttpResponseMessage response)
        {
            try
            {
                stream.Dispose();
                response.Dispose();
            }
            catch (Exception)
            {
                // Đang đóng: bỏ qua.
            }
        }

    }
}
