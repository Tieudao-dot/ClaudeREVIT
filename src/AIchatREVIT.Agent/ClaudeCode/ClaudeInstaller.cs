using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent.Processes;

namespace AIchatREVIT.Agent
{
    /// <summary>Kết quả cài Claude Code ngầm.</summary>
    public sealed class ClaudeInstallResult
    {
        private ClaudeInstallResult(bool succeeded, string message, bool offerManualCommand)
        {
            Succeeded = succeeded;
            Message = message;
            OfferManualCommand = offerManualCommand;
        }

        public bool Succeeded { get; }

        /// <summary>Câu tiếng Việt cho khách (khi lỗi: nói rõ vì sao và cách tự cài).</summary>
        public string Message { get; }

        /// <summary>true: khung chat hiện nút "Chép lệnh" (<see cref="AgentTexts.InstallCommand"/>) để khách tự cài.</summary>
        public bool OfferManualCommand { get; }

        public static ClaudeInstallResult Success() => new ClaudeInstallResult(true, AgentTexts.InstallDone, false);

        public static ClaudeInstallResult Failure(string message, bool offerManualCommand = true) => new ClaudeInstallResult(false, message, offerManualCommand);
    }

    /// <summary>Cài Claude Code cho người dùng hiện tại (không cần quyền admin) và tìm lại file chạy.</summary>
    public interface IClaudeInstaller
    {
        Task<ClaudeInstallResult> InstallAsync(CancellationToken cancellationToken);
    }

    /// <summary>Kết quả kiểm chữ ký số của một file chạy.</summary>
    public sealed class SignatureCheck
    {
        public SignatureCheck(bool trusted, string? status)
        {
            Trusted = trusted;
            Status = status;
        }

        /// <summary>Chữ ký hợp lệ và của "Anthropic, PBC".</summary>
        public bool Trusted { get; }

        /// <summary>Trạng thái chữ ký (Valid, NotSigned, HashMismatch…), chỉ để ghi bàn giao / test; không hiện cho khách.</summary>
        public string? Status { get; }
    }

    /// <summary>Kiểm chữ ký số của file chạy (claude.exe) trước khi dùng sau khi cài.</summary>
    public interface IClaudeSignatureVerifier
    {
        Task<SignatureCheck> VerifyAsync(string executablePath, CancellationToken cancellationToken);
    }

    /// <summary>Luật nhận chữ ký: trạng thái <c>Valid</c> và chủ thể chứng thư là Anthropic, PBC.</summary>
    public static class ClaudeSignaturePolicy
    {
        public const string RequiredPublisher = "Anthropic, PBC";

        // Chủ thể X.500 như "CN=Anthropic, PBC, O=Anthropic, PBC, L=San Francisco, S=California, C=US" hoặc có ngoặc kép quanh
        // giá trị chứa dấu phẩy (CN="Anthropic, PBC"). Chỉ nhận khi CN hoặc O đúng bằng tên nhà phát hành.
        private static readonly Regex PublisherRdn = new Regex(
            "(?:^|,\\s*)(?:CN|O)=\"?Anthropic, PBC\"?(?=,\\s*[A-Za-z]+=|$)",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        public static bool IsTrusted(string? status, string? subject) =>
            string.Equals(status?.Trim(), "Valid", StringComparison.OrdinalIgnoreCase) && IsAnthropicSubject(subject);

        public static bool IsAnthropicSubject(string? subject) => !string.IsNullOrEmpty(subject) && PublisherRdn.IsMatch(subject!.Trim());
    }

    /// <summary>
    /// Kiểm chữ ký số bằng <c>Get-AuthenticodeSignature</c> của PowerShell (Windows), chạy ẩn. Đường dẫn file đi qua biến môi
    /// trường của tiến trình con, không ghép vào chữ lệnh (không phải lo dấu nháy), nên không cần P/Invoke <c>WinVerifyTrust</c>.
    /// </summary>
    public sealed class PowerShellSignatureVerifier : IClaudeSignatureVerifier
    {
        public const string PathVariable = "AICHAT_VERIFY_PATH";

        /// <summary>Chữ lệnh cố định. In một dòng <c>Trạng-thái|Chủ-thể</c>.</summary>
        public const string Script =
            "$s = Get-AuthenticodeSignature -LiteralPath $env:" + PathVariable + "; "
            + "$subject = ''; if ($s.SignerCertificate) { $subject = $s.SignerCertificate.Subject }; "
            + "[Console]::Out.WriteLine($s.Status.ToString() + '|' + $subject)";

        private readonly IProcessLauncher _launcher;
        private readonly ISystemEnvironment _environment;
        private readonly TimeSpan _timeout;

        public PowerShellSignatureVerifier(IProcessLauncher launcher, TimeSpan timeout, ISystemEnvironment? environment = null)
        {
            _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
            _timeout = timeout;
            _environment = environment ?? SystemEnvironment.Instance;
        }

        public static IReadOnlyList<string> Arguments { get; } = new[] { "-NoProfile", "-NonInteractive", "-Command", Script };

        public async Task<SignatureCheck> VerifyAsync(string executablePath, CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(executablePath) || HasControl(executablePath) || !_environment.IsWindows)
            {
                return new SignatureCheck(false, "not-checked");
            }

            try
            {
                var spec = new ProcessStartSpec(PowerShellLocation.Path(_environment), Arguments)
                {
                    Environment = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase) { [PathVariable] = executablePath },
                    KillTreeOnClose = true,
                };
                CapturedOutput output = await ProcessCapture.RunAsync(_launcher, spec, _timeout, cancellationToken).ConfigureAwait(false);
                if (output.TimedOut || output.ExitCode != 0)
                {
                    return new SignatureCheck(false, "error");
                }

                string text = output.StandardOutput.Length > ClaudeCodeLimits.MaxSignatureOutputBytes
                    ? output.StandardOutput.Substring(0, ClaudeCodeLimits.MaxSignatureOutputBytes)
                    : output.StandardOutput;
                foreach (string raw in text.Split('\n'))
                {
                    string line = raw.Trim();
                    int bar = line.IndexOf('|');
                    if (bar <= 0)
                    {
                        continue;
                    }

                    string status = line.Substring(0, bar);
                    string subject = line.Substring(bar + 1);
                    return new SignatureCheck(ClaudeSignaturePolicy.IsTrusted(status, subject), status);
                }

                return new SignatureCheck(false, "unreadable");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                return new SignatureCheck(false, "error");
            }
        }

        private static bool HasControl(string text)
        {
            foreach (char c in text)
            {
                if (char.IsControl(c))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Chỗ của powershell.exe: thư mục hệ thống cố định (không dựa vào PATH).</summary>
    internal static class PowerShellLocation
    {
        public static string Path(ISystemEnvironment environment)
        {
            string? root = environment.GetVariable("SystemRoot", EnvironmentScope.Process);
            return string.IsNullOrWhiteSpace(root)
                ? "powershell.exe"
                : root!.TrimEnd('\\', '/') + @"\System32\WindowsPowerShell\v1.0\powershell.exe";
        }
    }

    /// <summary>
    /// Cài Claude Code bằng trình cài chính thức của Anthropic, chạy ẩn trong PowerShell theo người dùng, không cần quyền admin:
    /// <c>irm https://claude.ai/install.ps1 | iex</c> (tài liệu Claude Code "Set up", đọc 10/12/2026: "You do not need to run as
    /// Administrator", cài vào <c>%USERPROFILE%\.local\bin\claude.exe</c>). Chỉ tải từ claude.ai qua HTTPS. Cài xong tìm lại
    /// <c>claude.exe</c>, kiểm chữ ký số "Anthropic, PBC", rồi mới báo xong.
    /// </summary>
    public sealed class PowerShellClaudeInstaller : IClaudeInstaller
    {
        /// <summary>Chữ lệnh cố định, không chứa dữ liệu từ ngoài.</summary>
        public const string Script = AgentTexts.InstallCommand;

        public static IReadOnlyList<string> Arguments { get; } = new[] { "-NoProfile", "-NonInteractive", "-Command", Script };

        private readonly IProcessLauncher _launcher;
        private readonly Func<ClaudeLocation?> _locate;
        private readonly IClaudeSignatureVerifier _verifier;
        private readonly TimeSpan _timeout;
        private readonly ISystemEnvironment _environment;

        public PowerShellClaudeInstaller(IProcessLauncher launcher, Func<ClaudeLocation?> locate, IClaudeSignatureVerifier verifier, TimeSpan timeout, ISystemEnvironment? environment = null)
        {
            _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
            _locate = locate ?? throw new ArgumentNullException(nameof(locate));
            _verifier = verifier ?? throw new ArgumentNullException(nameof(verifier));
            _timeout = timeout;
            _environment = environment ?? SystemEnvironment.Instance;
        }

        public async Task<ClaudeInstallResult> InstallAsync(CancellationToken cancellationToken)
        {
            if (!_environment.IsWindows)
            {
                return ClaudeInstallResult.Failure(AgentTexts.InstallWindowsOnly);
            }

            CapturedOutput output;
            try
            {
                // Không gom vào Job Object: bản cài có thể để lại tiến trình nền (cập nhật) cần sống sau khi trình cài xong.
                var spec = new ProcessStartSpec(PowerShellLocation.Path(_environment), Arguments) { KillTreeOnClose = false };
                output = await ProcessCapture.RunAsync(_launcher, spec, _timeout, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                return ClaudeInstallResult.Failure(AgentTexts.InstallBlocked);
            }

            if (output.TimedOut)
            {
                return ClaudeInstallResult.Failure(AgentTexts.InstallTimedOut(_timeout));
            }

            if (output.ExitCode != 0)
            {
                return ClaudeInstallResult.Failure(AgentTexts.InstallExited(output.ExitCode));
            }

            ClaudeLocation? location = _locate();
            if (location == null)
            {
                return ClaudeInstallResult.Failure(AgentTexts.InstallNotFoundAfter);
            }

            SignatureCheck signature = await _verifier.VerifyAsync(location.Path, cancellationToken).ConfigureAwait(false);
            return signature.Trusted ? ClaudeInstallResult.Success() : ClaudeInstallResult.Failure(AgentTexts.InstallSignatureBad);
        }
    }
}
