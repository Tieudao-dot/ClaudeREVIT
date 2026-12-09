using System;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent.Processes;
using AIchatREVIT.Json;

namespace AIchatREVIT.Agent
{
    /// <summary>Tình trạng Claude Code và tài khoản trên máy.</summary>
    public enum AccountState
    {
        Unknown,
        NotInstalled,
        ClaudeCodeProblem,
        LoggedOut,
        LoggedIn,
    }

    /// <summary>Dòng tài khoản hiện trên khung chat. Không chứa email, tên tổ chức hay mã nào của tài khoản.</summary>
    public sealed class AccountStatus
    {
        public AccountStatus(AccountState state, string text, string? detail = null)
        {
            State = state;
            Text = text ?? throw new ArgumentNullException(nameof(text));
            Detail = detail;
        }

        public AccountState State { get; }

        /// <summary>Một dòng ngắn (vd "Đã đăng nhập bằng tài khoản Claude · Claude Code 2.1.340").</summary>
        public string Text { get; }

        /// <summary>Giải thích thêm khi có vấn đề (vd cách cài Claude Code); null nếu không có.</summary>
        public string? Detail { get; }

        /// <summary>Có nên mở nút Đăng nhập (Claude Code đã cài và chạy được).</summary>
        public bool CanLogin => State == AccountState.LoggedOut || State == AccountState.LoggedIn || State == AccountState.Unknown;

        public bool CanLogout => State == AccountState.LoggedIn;
    }

    /// <summary>Kết quả của nút Đăng nhập / Đăng xuất: trạng thái mới và một câu báo cho khung chat.</summary>
    public sealed class AccountActionResult
    {
        public AccountActionResult(AccountStatus status, string message, bool succeeded)
        {
            Status = status;
            Message = message;
            Succeeded = succeeded;
        }

        public AccountStatus Status { get; }

        public string Message { get; }

        public bool Succeeded { get; }
    }

    /// <summary>Đọc trạng thái, đăng nhập, đăng xuất. Chỉ gọi lệnh của chính Claude Code; add-in không giữ tài khoản hay mã nào.</summary>
    public interface IAccountService
    {
        /// <summary>Kiểm lại trạng thái. <paramref name="recheckInstallation"/>: tìm lại claude và kiểm lại phiên bản.</summary>
        Task<AccountStatus> GetStatusAsync(bool recheckInstallation, CancellationToken cancellationToken);

        /// <summary>Mở cửa sổ lệnh chạy <c>claude auth login</c>, chờ người dùng đăng nhập xong rồi kiểm lại trạng thái.</summary>
        Task<AccountActionResult> LoginAsync(CancellationToken cancellationToken);

        /// <summary>Chạy <c>claude auth logout</c> ẩn cửa sổ (đăng xuất Claude Code trên cả máy) rồi kiểm lại trạng thái.</summary>
        Task<AccountActionResult> LogoutAsync(CancellationToken cancellationToken);
    }

    /// <summary>Đọc đầu ra của <c>claude auth status</c>. Chỉ lấy "đã đăng nhập chưa" và "đăng nhập bằng cách nào".</summary>
    public static class AuthStatusParser
    {
        /// <summary>
        /// Mã thoát 0 là đã đăng nhập, 1 là chưa (tài liệu Authentication, đọc 09/12/2026). Nếu đầu ra là JSON có trường
        /// <c>loggedIn</c> thì tin trường đó. <c>authMethod</c>: none, claude.ai, oauth_token, api_key, api_key_helper,
        /// third_party. Không giữ lại chuỗi nào khác của đầu ra (email, tên tổ chức…).
        /// </summary>
        public static AccountStatus Parse(int exitCode, string? output, ClaudeVersion? version)
        {
            bool? loggedIn = exitCode == 0 ? true : exitCode == 1 ? false : (bool?)null;
            string? method = null;
            if (output != null && JsonParser.TryParse(output.Trim(), out JsonValue json) && json.Kind == JsonKind.Object)
            {
                bool? field = json["loggedIn"].AsBoolean;
                if (field.HasValue)
                {
                    loggedIn = field;
                }

                method = json["authMethod"].AsString;
                if (string.Equals(method, "none", StringComparison.Ordinal))
                {
                    loggedIn = false;
                }
            }

            if (loggedIn == true)
            {
                return new AccountStatus(AccountState.LoggedIn, AgentTexts.WithVersion(DescribeMethod(method), version));
            }

            if (loggedIn == false)
            {
                return new AccountStatus(AccountState.LoggedOut, AgentTexts.WithVersion(AgentTexts.AccountLoggedOut, version));
            }

            return new AccountStatus(AccountState.Unknown, AgentTexts.WithVersion(AgentTexts.AccountUnknown, version));
        }

        public static string DescribeMethod(string? method)
        {
            switch (method)
            {
                case null:
                case "":
                case "claude.ai":
                    return AgentTexts.MethodClaudeAi;
                case "api_key":
                    return AgentTexts.MethodApiKey;
                case "api_key_helper":
                    return AgentTexts.MethodApiKeyHelper;
                case "oauth_token":
                    return AgentTexts.MethodOAuthToken;
                case "third_party":
                    return AgentTexts.MethodThirdParty;
                default:
                    // Chỉ hiện tên cách đăng nhập nếu nó là một từ ngắn (không phải chuỗi lạ có thể chứa thông tin tài khoản).
                    return method!.Length <= 24 && IsPlainWord(method) ? AgentTexts.MethodOther(method) : AgentTexts.MethodOther("khác");
            }
        }

        private static bool IsPlainWord(string value)
        {
            foreach (char c in value)
            {
                if (!(char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.'))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Bản thật của <see cref="IAccountService"/>. Đầu ra của các lệnh tài khoản chỉ đọc trong bộ nhớ để lấy trạng thái,
    /// không ghi ra nhật ký hay file, không hiện nguyên văn.
    /// </summary>
    public sealed class ClaudeAccountService : IAccountService
    {
        private readonly IClaudeInstallationProvider _installation;
        private readonly IProcessLauncher _launcher;
        private readonly ClaudeCodeOptions _options;

        public ClaudeAccountService(IClaudeInstallationProvider installation, IProcessLauncher launcher, ClaudeCodeOptions options)
        {
            _installation = installation ?? throw new ArgumentNullException(nameof(installation));
            _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        public async Task<AccountStatus> GetStatusAsync(bool recheckInstallation, CancellationToken cancellationToken)
        {
            ClaudeInstallation installation;
            try
            {
                installation = await _installation.GetAsync(recheckInstallation, cancellationToken).ConfigureAwait(false);
            }
            catch (ChatBackendException ex)
            {
                return ex.Message == AgentTexts.NotInstalled
                    ? new AccountStatus(AccountState.NotInstalled, AgentTexts.AccountNotInstalled, AgentTexts.InstallHint)
                    : new AccountStatus(AccountState.ClaudeCodeProblem, AgentTexts.AccountUnknown, ex.Message);
            }

            CapturedOutput output;
            try
            {
                output = await RunHiddenAsync(installation, ClaudeCommandLine.AuthStatus, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                return new AccountStatus(AccountState.ClaudeCodeProblem, AgentTexts.AccountUnknown, AgentTexts.CannotRun(SensitiveText.Shorten(SensitiveText.Redact(ex.Message))));
            }

            if (output.TimedOut)
            {
                return new AccountStatus(AccountState.Unknown, AgentTexts.WithVersion(AgentTexts.AccountUnknown, installation.Version), AgentTexts.CommandTimedOut("claude auth status", _options.CommandTimeout));
            }

            return AuthStatusParser.Parse(output.ExitCode, output.StandardOutput, installation.Version);
        }

        public async Task<AccountActionResult> LoginAsync(CancellationToken cancellationToken)
        {
            ClaudeInstallation installation;
            try
            {
                installation = await _installation.GetAsync(false, cancellationToken).ConfigureAwait(false);
            }
            catch (ChatBackendException ex)
            {
                AccountStatus status = await GetStatusAsync(false, cancellationToken).ConfigureAwait(false);
                return new AccountActionResult(status, ex.Message, false);
            }

            // Cửa sổ lệnh thật để người dùng thấy hướng dẫn và dán mã nếu cần. Không gom vào Job Object: trình duyệt mà
            // Claude Code mở có thể là tiến trình con và bị tắt theo.
            var spec = new ProcessStartSpec(installation.Program.FileName, installation.Program.With(ClaudeCommandLine.AuthLogin))
            {
                Environment = ClaudeCommandLine.ChildEnvironment(),
                Interactive = true,
                KillTreeOnClose = false,
            };

            try
            {
                using (IChildProcess process = _launcher.Start(spec))
                {
                    var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    using (cancellationToken.Register(() => cancelled.TrySetResult(true)))
                    {
                        // Chờ người dùng đóng cửa sổ hoặc đăng nhập xong; khung chat đóng thì thôi chờ (không tắt cửa sổ).
                        await Task.WhenAny(process.Exited, cancelled.Task).ConfigureAwait(false);
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                AccountStatus current = await GetStatusAsync(false, cancellationToken).ConfigureAwait(false);
                return new AccountActionResult(current, AgentTexts.CannotRun(SensitiveText.Shorten(SensitiveText.Redact(ex.Message))), false);
            }

            AccountStatus after = await GetStatusAsync(false, cancellationToken).ConfigureAwait(false);
            bool ok = after.State == AccountState.LoggedIn;
            return new AccountActionResult(after, ok ? AgentTexts.LoginDone : AgentTexts.LoginNotDone, ok);
        }

        public async Task<AccountActionResult> LogoutAsync(CancellationToken cancellationToken)
        {
            ClaudeInstallation installation;
            try
            {
                installation = await _installation.GetAsync(false, cancellationToken).ConfigureAwait(false);
            }
            catch (ChatBackendException ex)
            {
                AccountStatus status = await GetStatusAsync(false, cancellationToken).ConfigureAwait(false);
                return new AccountActionResult(status, ex.Message, false);
            }

            string message;
            bool ok;
            try
            {
                CapturedOutput output = await RunHiddenAsync(installation, ClaudeCommandLine.AuthLogout, cancellationToken).ConfigureAwait(false);
                ok = !output.TimedOut && output.ExitCode == 0;
                message = output.TimedOut
                    ? AgentTexts.CommandTimedOut("claude auth logout", _options.CommandTimeout)
                    : ok ? AgentTexts.LogoutDone : AgentTexts.LogoutFailed(output.ExitCode);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                ok = false;
                message = AgentTexts.CannotRun(SensitiveText.Shorten(SensitiveText.Redact(ex.Message)));
            }

            AccountStatus after = await GetStatusAsync(false, cancellationToken).ConfigureAwait(false);
            return new AccountActionResult(after, message, ok);
        }

        private Task<CapturedOutput> RunHiddenAsync(ClaudeInstallation installation, System.Collections.Generic.IReadOnlyList<string> arguments, CancellationToken cancellationToken)
        {
            var spec = new ProcessStartSpec(installation.Program.FileName, installation.Program.With(arguments))
            {
                Environment = ClaudeCommandLine.ChildEnvironment(),
                KillTreeOnClose = true,
            };
            return ProcessCapture.RunAsync(_launcher, spec, _options.CommandTimeout, cancellationToken);
        }
    }
}
