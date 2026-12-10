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
        private readonly bool? _canLogin;

        public AccountStatus(AccountState state, string text, string? detail = null, AccountPlan plan = AccountPlan.Unknown, string? authMethod = null, bool? canLogin = null)
        {
            State = state;
            Text = text ?? throw new ArgumentNullException(nameof(text));
            Detail = detail;
            Plan = plan;
            AuthMethod = authMethod;
            _canLogin = canLogin;
        }

        public AccountState State { get; }

        /// <summary>Một dòng ngắn (vd "Đã đăng nhập bằng tài khoản Claude · Claude Code 2.1.340").</summary>
        public string Text { get; }

        /// <summary>Giải thích thêm khi có vấn đề (vd cách cài Claude Code); null nếu không có.</summary>
        public string? Detail { get; }

        /// <summary>Gói tài khoản (đợt UX); <see cref="AccountPlan.Unknown"/> khi chưa biết hoặc chưa đăng nhập.</summary>
        public AccountPlan Plan { get; }

        /// <summary>Cách đăng nhập Claude Code báo (<c>claude.ai</c>, <c>api_key</c>…); chỉ loại cách, không có thông tin tài khoản.</summary>
        public string? AuthMethod { get; }

        /// <summary>Đã đăng nhập nhưng gói không dùng được Claude Code (gói Free): khung chat chặn gửi và gợi ý Đăng xuất.</summary>
        public bool PlanNotUsable => State == AccountState.LoggedIn && !AccountPlanParser.IsUsable(Plan);

        /// <summary>
        /// Có nên mở nút Đăng nhập: Claude Code đã cài và chạy được, hoặc chưa cài mà add-in có trình cài (bấm Đăng nhập = đồng
        /// ý cài, đợt UX).
        /// </summary>
        public bool CanLogin => _canLogin ?? (State == AccountState.LoggedOut || State == AccountState.LoggedIn || State == AccountState.Unknown);

        public bool CanLogout => State == AccountState.LoggedIn;

        /// <summary>Bản sao có gói và dòng chữ theo gói.</summary>
        public AccountStatus WithPlan(AccountPlan plan, string? text = null) =>
            new AccountStatus(State, text ?? Text, Detail, plan, AuthMethod, _canLogin);
    }

    /// <summary>Kết quả của nút Đăng nhập / Đăng xuất: trạng thái mới và một câu báo cho khung chat.</summary>
    public sealed class AccountActionResult
    {
        public AccountActionResult(AccountStatus status, string message, bool succeeded, string? copyableCommand = null)
        {
            Status = status;
            Message = message;
            Succeeded = succeeded;
            CopyableCommand = copyableCommand;
        }

        /// <summary>
        /// Có thì khung chat hiện nút "Chép lệnh" cho lệnh này (khi cài ngầm không được: <see cref="AgentTexts.InstallCommand"/>);
        /// null nếu không có.
        /// </summary>
        public string? CopyableCommand { get; }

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

    /// <summary>Giai đoạn của việc đăng nhập, để khung chat báo cho khách (đợt UX).</summary>
    public enum AccountPhase
    {
        None = 0,

        /// <summary>Đang cài Claude Code (máy chưa có).</summary>
        Preparing,

        /// <summary>Claude Code đã mở trình duyệt; chờ khách đăng nhập ở đó.</summary>
        WaitingForBrowser,

        /// <summary>Đã hiện cửa sổ lệnh vì trang đăng nhập có thể cần dán mã.</summary>
        NeedsCodePaste,
    }

    /// <summary>
    /// Phần mở rộng của <see cref="IAccountService"/> (đợt UX, nhóm A): đăng nhập báo giai đoạn, danh sách model, nhận ra gói
    /// Free lúc gửi tin. Là giao diện riêng để không làm hỏng các bên cài đặt <see cref="IAccountService"/> có sẵn.
    /// </summary>
    public interface IAccountSetupService : IAccountService
    {
        /// <summary>
        /// Như <see cref="IAccountService.LoginAsync"/> nhưng báo giai đoạn qua <paramref name="progress"/>. Máy chưa có Claude Code
        /// thì cài trước (bấm Đăng nhập = đồng ý cài). Chạy ẩn; sau <see cref="ClaudeCodeLimits.LoginWindowRevealAfter"/> chưa xong thì
        /// hiện cửa sổ lệnh. Hỏi lại trạng thái mỗi <see cref="ClaudeCodeLimits.LoginPollInterval"/>, tối đa
        /// <see cref="ClaudeCodeLimits.LoginTimeout"/>. Hủy được bằng <paramref name="cancellationToken"/>.
        /// </summary>
        Task<AccountActionResult> LoginAsync(IProgress<AccountPhase>? progress, CancellationToken cancellationToken);

        /// <summary>Danh sách model để chọn: do Claude Code báo nếu hỏi được, không thì danh sách cố định. Không bao giờ rỗng.</summary>
        Task<System.Collections.Generic.IReadOnlyList<ModelChoice>> GetModelChoicesAsync(CancellationToken cancellationToken);

        /// <summary>Claude Code từ chối vì gói (<see cref="ChatFailureKind.PlanNotUsable"/>): từ nay báo gói Free cho tới khi đăng nhập lại.</summary>
        void NotePlanNotUsable();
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
                return new AccountStatus(AccountState.LoggedIn, AgentTexts.WithVersion(DescribeMethod(method), version), null, AccountPlan.Unknown, SafeMethod(method));
            }

            if (loggedIn == false)
            {
                return new AccountStatus(AccountState.LoggedOut, AgentTexts.WithVersion(AgentTexts.AccountLoggedOut, version));
            }

            return new AccountStatus(AccountState.Unknown, AgentTexts.WithVersion(AgentTexts.AccountUnknown, version));
        }

        private static string? SafeMethod(string? method) => string.IsNullOrEmpty(method) ? "claude.ai" : method!.Length <= 24 && IsPlainWord(method) ? method : "other";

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
    /// <remarks>
    /// Đợt UX (nhóm A): các phần phụ đều tuỳ chọn. Không có <see cref="IClaudeInstaller"/> thì máy chưa có Claude Code chỉ báo
    /// hướng dẫn cài như trước; không có <see cref="IAccountInfoSource"/> thì không biết gói (dùng danh sách model cố định);
    /// không có <see cref="IBrowserOpener"/> thì Đăng xuất không mở trang Claude.
    /// </remarks>
    public sealed class ClaudeAccountService : IAccountSetupService
    {
        private readonly IClaudeInstallationProvider _installation;
        private readonly IProcessLauncher _launcher;
        private readonly ClaudeCodeOptions _options;
        private readonly IClaudeInstaller? _installer;
        private readonly IAccountInfoSource? _infoSource;
        private readonly IBrowserOpener? _browser;
        private readonly IAsyncClock _clock;
        private readonly object _infoGate = new object();
        private ClaudeAccountInfo? _info;
        private bool _infoTried;

        public ClaudeAccountService(
            IClaudeInstallationProvider installation,
            IProcessLauncher launcher,
            ClaudeCodeOptions options,
            IClaudeInstaller? installer = null,
            IAccountInfoSource? infoSource = null,
            IBrowserOpener? browser = null,
            IAsyncClock? clock = null)
        {
            _installation = installation ?? throw new ArgumentNullException(nameof(installation));
            _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _installer = installer;
            _infoSource = infoSource;
            _browser = browser;
            _clock = clock ?? SystemAsyncClock.Instance;
        }

        public async Task<AccountStatus> GetStatusAsync(bool recheckInstallation, CancellationToken cancellationToken)
        {
            if (recheckInstallation)
            {
                ForgetInfo();
            }

            ClaudeInstallation installation;
            try
            {
                installation = await _installation.GetAsync(recheckInstallation, cancellationToken).ConfigureAwait(false);
            }
            catch (ChatBackendException ex)
            {
                if (ex.Message == AgentTexts.NotInstalled)
                {
                    return _installer != null
                        ? new AccountStatus(AccountState.NotInstalled, AgentTexts.AccountNotInstalledWillInstall, AgentTexts.InstallHint, canLogin: true)
                        : new AccountStatus(AccountState.NotInstalled, AgentTexts.AccountNotInstalled, AgentTexts.InstallHint);
                }

                return new AccountStatus(AccountState.ClaudeCodeProblem, AgentTexts.AccountUnknown, ex.Message);
            }

            AccountStatus status = await ReadAuthStatusAsync(installation, cancellationToken).ConfigureAwait(false);
            if (status.State == AccountState.LoggedIn)
            {
                return await ApplyPlanAsync(status, installation, cancellationToken).ConfigureAwait(false);
            }

            if (status.State == AccountState.LoggedOut)
            {
                ForgetInfo();
            }

            return status;
        }

        public Task<AccountActionResult> LoginAsync(CancellationToken cancellationToken) => LoginAsync(null, cancellationToken);

        public async Task<AccountActionResult> LoginAsync(IProgress<AccountPhase>? progress, CancellationToken cancellationToken)
        {
            ForgetInfo();
            ClaudeInstallation installation;
            try
            {
                installation = await _installation.GetAsync(false, cancellationToken).ConfigureAwait(false);
            }
            catch (ChatBackendException ex)
            {
                if (ex.Message != AgentTexts.NotInstalled)
                {
                    AccountStatus problem = await GetStatusAsync(false, cancellationToken).ConfigureAwait(false);
                    return new AccountActionResult(problem, ex.Message, false);
                }

                if (_installer == null)
                {
                    AccountStatus missing = await GetStatusAsync(false, cancellationToken).ConfigureAwait(false);
                    return new AccountActionResult(missing, ex.Message, false, AgentTexts.InstallCommand);
                }

                // Bấm Đăng nhập khi máy chưa có Claude Code = đồng ý cài.
                progress?.Report(AccountPhase.Preparing);
                ClaudeInstallResult install = await _installer.InstallAsync(cancellationToken).ConfigureAwait(false);
                if (!install.Succeeded)
                {
                    AccountStatus notInstalled = await GetStatusAsync(true, cancellationToken).ConfigureAwait(false);
                    return new AccountActionResult(notInstalled, install.Message, false, install.OfferManualCommand ? AgentTexts.InstallCommand : null);
                }

                try
                {
                    installation = await _installation.GetAsync(true, cancellationToken).ConfigureAwait(false);
                }
                catch (ChatBackendException after)
                {
                    AccountStatus problem = await GetStatusAsync(false, cancellationToken).ConfigureAwait(false);
                    return new AccountActionResult(problem, after.Message, false, AgentTexts.InstallCommand);
                }
            }

            return await RunLoginAsync(installation, progress, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Chạy <c>claude auth login</c> ẩn để chính Claude Code mở trình duyệt; hỏi lại <c>claude auth status</c> theo chu kỳ.
        /// Quá <see cref="ClaudeCodeOptions.LoginWindowRevealAfter"/> mà chưa xong (hoặc tiến trình ẩn thoát sớm) thì tắt bản ẩn
        /// và mở cửa sổ lệnh như bản trước (khách dán mã). Tới <see cref="ClaudeCodeOptions.LoginTimeout"/> thì thôi chờ.
        /// </summary>
        private async Task<AccountActionResult> RunLoginAsync(ClaudeInstallation installation, IProgress<AccountPhase>? progress, CancellationToken cancellationToken)
        {
            DateTimeOffset started = _clock.UtcNow;
            IChildProcess? process = null;
            bool windowMode = false;
            try
            {
                process = TryStartLogin(installation, interactive: false);
                if (process == null)
                {
                    process = TryStartLogin(installation, interactive: true);
                    windowMode = true;
                    if (process == null)
                    {
                        AccountStatus current = await GetStatusAsync(false, cancellationToken).ConfigureAwait(false);
                        return new AccountActionResult(current, AgentTexts.CannotRun(AgentTexts.LoginStartFailed), false);
                    }
                }

                progress?.Report(windowMode ? AccountPhase.NeedsCodePaste : AccountPhase.WaitingForBrowser);

                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    TimeSpan remaining = _options.LoginTimeout - (_clock.UtcNow - started);
                    if (remaining <= TimeSpan.Zero)
                    {
                        AccountStatus current = await GetStatusAsync(false, cancellationToken).ConfigureAwait(false);
                        return new AccountActionResult(current, AgentTexts.LoginTimedOut(_options.LoginTimeout), false);
                    }

                    TimeSpan wait = remaining < _options.LoginPollInterval ? remaining : _options.LoginPollInterval;
                    await _clock.DelayAsync(wait, cancellationToken).ConfigureAwait(false);
                    cancellationToken.ThrowIfCancellationRequested();

                    bool exited = process.Exited.IsCompleted;
                    AccountStatus polled = await ReadAuthStatusAsync(installation, cancellationToken).ConfigureAwait(false);
                    if (polled.State == AccountState.LoggedIn)
                    {
                        process.KillTree();
                        AccountStatus after = await GetStatusAsync(false, cancellationToken).ConfigureAwait(false);
                        if (after.PlanNotUsable)
                        {
                            return new AccountActionResult(after, AgentTexts.LoginPlanNotUsable, false);
                        }

                        return new AccountActionResult(after, AgentTexts.LoginDone, true);
                    }

                    if (windowMode)
                    {
                        if (exited)
                        {
                            return new AccountActionResult(polled, AgentTexts.LoginNotDone, false);
                        }

                        continue;
                    }

                    if (exited || _clock.UtcNow - started >= _options.LoginWindowRevealAfter)
                    {
                        // Trang đăng nhập có thể hiện mã phải dán: tắt bản ẩn, mở cửa sổ lệnh như bản trước.
                        process.KillTree();
                        process.Dispose();
                        process = TryStartLogin(installation, interactive: true);
                        if (process == null)
                        {
                            return new AccountActionResult(polled, AgentTexts.CannotRun(AgentTexts.LoginStartFailed), false);
                        }

                        windowMode = true;
                        progress?.Report(AccountPhase.NeedsCodePaste);
                    }
                }
            }
            finally
            {
                if (process != null)
                {
                    if (!windowMode)
                    {
                        // Bản ẩn là của add-in: huỷ hay xong đều dọn. Cửa sổ lệnh của khách thì để yên (không tắt trình duyệt đang mở).
                        process.KillTree();
                    }

                    process.Dispose();
                }
            }
        }

        private IChildProcess? TryStartLogin(ClaudeInstallation installation, bool interactive)
        {
            // Không gom vào Job Object: trình duyệt mà Claude Code mở có thể là tiến trình con và bị tắt theo.
            var spec = new ProcessStartSpec(installation.Program.FileName, installation.Program.With(ClaudeCommandLine.AuthLogin))
            {
                Environment = ClaudeCommandLine.ChildEnvironment(),
                Interactive = interactive,
                KillTreeOnClose = false,
            };

            try
            {
                IChildProcess process = _launcher.Start(spec);
                if (!interactive)
                {
                    // Đầu ra (có thể chứa địa chỉ đăng nhập) chỉ đọc bỏ để ống không đầy; không giữ lại.
                    _ = ProcessCapture.ReadTailAsync(process.StandardOutput, 16);
                    _ = ProcessCapture.ReadTailAsync(process.StandardError, 16);
                }

                return process;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public async Task<AccountActionResult> LogoutAsync(CancellationToken cancellationToken)
        {
            ForgetInfo();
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

            if (ok && _browser != null)
            {
                // Đăng xuất Claude Code chỉ xoá đăng nhập trên máy; phiên trên trình duyệt thì add-in không điều khiển được:
                // mở trang Claude và nhắc khách bấm Đăng xuất ở đó (tài liệu không có địa chỉ đăng xuất trực tiếp).
                message += " " + (_browser.TryOpen(SystemBrowserOpener.ClaudeHomeUrl) ? AgentTexts.LogoutBrowserHint : AgentTexts.LogoutBrowserFailed);
            }

            AccountStatus after = await GetStatusAsync(false, cancellationToken).ConfigureAwait(false);
            return new AccountActionResult(after, message, ok);
        }

        public async Task<System.Collections.Generic.IReadOnlyList<ModelChoice>> GetModelChoicesAsync(CancellationToken cancellationToken)
        {
            try
            {
                ClaudeInstallation installation = await _installation.GetAsync(false, cancellationToken).ConfigureAwait(false);
                ClaudeAccountInfo? info = await EnsureInfoAsync(installation, cancellationToken).ConfigureAwait(false);
                if (info != null && info.Models.Count > 0)
                {
                    return info.Models;
                }
            }
            catch (ChatBackendException)
            {
                // Chưa có Claude Code: dùng danh sách cố định.
            }

            return ClaudeModelCatalog.Fallback;
        }

        public void NotePlanNotUsable()
        {
            lock (_infoGate)
            {
                _info = new ClaudeAccountInfo(AccountPlan.Free, _info?.Models ?? Array.Empty<ModelChoice>());
                _infoTried = true;
            }
        }

        private void ForgetInfo()
        {
            lock (_infoGate)
            {
                _info = null;
                _infoTried = false;
            }
        }

        private async Task<ClaudeAccountInfo?> EnsureInfoAsync(ClaudeInstallation installation, CancellationToken cancellationToken)
        {
            lock (_infoGate)
            {
                if (_info != null || _infoTried || _infoSource == null)
                {
                    return _info;
                }

                _infoTried = true;
            }

            ClaudeAccountInfo? info = await _infoSource.GetAsync(installation, cancellationToken).ConfigureAwait(false);
            lock (_infoGate)
            {
                if (info != null)
                {
                    _info = info;
                }

                return _info;
            }
        }

        private async Task<AccountStatus> ApplyPlanAsync(AccountStatus status, ClaudeInstallation installation, CancellationToken cancellationToken)
        {
            switch (status.AuthMethod)
            {
                case "api_key":
                case "api_key_helper":
                    return status.WithPlan(AccountPlan.Console);
                case "third_party":
                    return status.WithPlan(AccountPlan.Other);
            }

            ClaudeAccountInfo? info = await EnsureInfoAsync(installation, cancellationToken).ConfigureAwait(false);
            AccountPlan plan = info?.Plan ?? AccountPlan.Unknown;
            if (plan == AccountPlan.Unknown || plan == AccountPlan.Console)
            {
                return status.WithPlan(plan);
            }

            return status.WithPlan(plan, AgentTexts.WithVersion(AgentTexts.LoggedInWithPlan(plan), installation.Version));
        }

        /// <summary>Chạy <c>claude auth status</c> ẩn và đọc kết quả (chưa hỏi gói).</summary>
        private async Task<AccountStatus> ReadAuthStatusAsync(ClaudeInstallation installation, CancellationToken cancellationToken)
        {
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
