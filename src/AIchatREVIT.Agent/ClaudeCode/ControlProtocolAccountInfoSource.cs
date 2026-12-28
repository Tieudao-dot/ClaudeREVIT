using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent.Processes;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Hỏi Claude Code gói tài khoản và danh sách model theo cách Agent SDK chính thức hỏi: mở <c>claude -p</c> ở chế độ
    /// <c>--input-format stream-json</c>, gửi một yêu cầu điều khiển <c>initialize</c> qua stdin, đọc <c>control_response</c> trên
    /// stdout rồi tắt. Không gửi tin nhắn nào cho Claude nên không tốn lượt dùng; không đọc file của Claude Code.
    /// </summary>
    /// <remarks>
    /// Tài liệu Agent SDK (TypeScript, đọc 10/12/2026) mô tả kết quả (<c>SDKControlInitializeResponse</c>: <c>account</c> có
    /// <c>subscriptionType</c>, <c>models</c>) và nói SDK nói chuyện với <c>claude</c> bằng yêu cầu <c>control_request</c> (khung
    /// <c>{type, request_id, request}</c>) qua <c>--input-format stream-json</c>; tài liệu KHÔNG mô tả riêng khung của yêu cầu
    /// <c>initialize</c>. Khung dùng ở đây (<c>request.subtype = "initialize"</c>) theo cách SDK làm, chưa kiểm với Claude Code thật:
    /// mọi lệch (không nhận ra, quá hạn, lỗi) đều trả null và add-in dùng đường dự phòng. Câu trả lời chỉ lấy gói và model; email,
    /// tên tổ chức không được giữ lại.
    /// </remarks>
    public sealed class ControlProtocolAccountInfoSource : IAccountInfoSource
    {
        /// <summary>Mã của yêu cầu (chỉ để khớp với câu trả lời).</summary>
        public const string RequestId = "aichatrevit-init";

        private readonly IProcessLauncher _launcher;
        private readonly ClaudeCodeOptions _options;

        public ControlProtocolAccountInfoSource(IProcessLauncher launcher, ClaudeCodeOptions options)
        {
            _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        /// <summary>Dòng lệnh: như lượt chat (không công cụ, không MCP, không hook) nhưng nhận yêu cầu qua stdin.</summary>
        public static System.Collections.Generic.IReadOnlyList<string> CommandLine { get; } = new[]
        {
            "-p",
            "--input-format", "stream-json",
            "--output-format", "stream-json",
            "--verbose",
            "--tools", string.Empty,
            "--strict-mcp-config",
            "--permission-mode", "dontAsk",
            "--settings", ClaudeCommandLine.SessionSettings,
            "--disable-slash-commands",
        };

        public static string RequestLine => "{\"type\":\"control_request\",\"request_id\":\"" + RequestId + "\",\"request\":{\"subtype\":\"initialize\"}}\n";

        public async Task<ClaudeAccountInfo?> GetAsync(ClaudeInstallation installation, CancellationToken cancellationToken)
        {
            try
            {
                var spec = new ProcessStartSpec(installation.Program.FileName, installation.Program.With(CommandLine))
                {
                    Environment = ClaudeCommandLine.ChildEnvironment(),
                    KillTreeOnClose = true,
                };

                using (IChildProcess process = _launcher.Start(spec))
                {
                    try
                    {
                        Stream? stdin = process.StandardInput;
                        if (stdin == null || process.StandardOutput == null)
                        {
                            return null;
                        }

                        byte[] request = new UTF8Encoding(false).GetBytes(RequestLine);
                        stdin.Write(request, 0, request.Length);
                        stdin.Flush();

                        Task<ClaudeAccountInfo?> read = Task.Factory.StartNew(
                            () => ReadResponse(process.StandardOutput),
                            CancellationToken.None,
                            TaskCreationOptions.LongRunning,
                            TaskScheduler.Default);
                        _ = ProcessCapture.ReadTailAsync(process.StandardError, 16);

                        using (var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                        {
                            Task timer = Task.Delay(_options.AccountInfoTimeout, stop.Token);
                            Task first = await Task.WhenAny(read, timer).ConfigureAwait(false);
                            stop.Cancel();
                            cancellationToken.ThrowIfCancellationRequested();
                            return first == read ? await read.ConfigureAwait(false) : null;
                        }
                    }
                    finally
                    {
                        // Đã có câu trả lời (hoặc hết giờ): đóng stdin rồi tắt; không để tiến trình chờ tin nhắn mãi.
                        ProcessCapture.TryClose(process.StandardInput);
                        process.KillTree();
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static ClaudeAccountInfo? ReadResponse(Stream stdout)
        {
            try
            {
                var lines = new Utf8LineReader(stdout, 1024 * 1024);
                string? line;
                while ((line = lines.ReadLine()) != null)
                {
                    ClaudeAccountInfo? info = ControlResponseParser.TryParse(line, RequestId);
                    if (info != null)
                    {
                        return info;
                    }
                }
            }
            catch (Exception)
            {
                // Ống bị đóng khi tắt tiến trình: coi như không có câu trả lời.
            }

            return null;
        }
    }
}
