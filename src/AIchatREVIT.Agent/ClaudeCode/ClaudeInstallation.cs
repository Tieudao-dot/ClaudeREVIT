using System;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent.Processes;

namespace AIchatREVIT.Agent
{
    /// <summary>Claude Code đã tìm thấy và đã kiểm phiên bản.</summary>
    public sealed class ClaudeInstallation
    {
        public ClaudeInstallation(ClaudeProgram program, ClaudeVersion version, ClaudeVersionCheck check)
        {
            Program = program;
            Version = version;
            Check = check;
        }

        public ClaudeProgram Program { get; }

        public ClaudeVersion Version { get; }

        public ClaudeVersionCheck Check { get; }

        /// <summary><c>claude --version</c> thoát 0 và in đúng một bản phát hành (không hậu tố): đủ chắc để chạy lệnh dọn.</summary>
        public bool VersionIsCertain { get; internal set; } = true;
    }

    /// <summary>Cho biết claude chạy ở đâu và đã kiểm phiên bản chưa.</summary>
    public interface IClaudeInstallationProvider
    {
        /// <summary>
        /// Tìm claude và kiểm <c>claude --version</c> (kết quả được nhớ; <paramref name="refresh"/> = true thì kiểm lại).
        /// Lỗi khách cần đọc (chưa cài, bản quá cũ, không phải Claude Code…) ném <see cref="ChatBackendException"/>.
        /// </summary>
        Task<ClaudeInstallation> GetAsync(bool refresh, CancellationToken cancellationToken);
    }

    /// <summary>Tìm claude.exe bằng <see cref="ClaudeLocator"/> rồi chạy <c>claude --version</c> ẩn cửa sổ.</summary>
    public sealed class ClaudeInstallationProvider : IClaudeInstallationProvider
    {
        private readonly Func<ClaudeProgram?> _locate;
        private readonly IProcessLauncher _launcher;
        private readonly ClaudeCodeOptions _options;
        private readonly object _gate = new object();
        private Task<ClaudeInstallation>? _cached;

        public ClaudeInstallationProvider(Func<ClaudeProgram?> locate, IProcessLauncher launcher, ClaudeCodeOptions options)
        {
            _locate = locate ?? throw new ArgumentNullException(nameof(locate));
            _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        /// <summary>Bản tìm trên máy thật bằng <see cref="ClaudeLocator"/>.</summary>
        public static ClaudeInstallationProvider ForSystem(IProcessLauncher launcher, ClaudeCodeOptions options)
        {
            var locator = new ClaudeLocator(SystemEnvironment.Instance);
            return new ClaudeInstallationProvider(
                () =>
                {
                    ClaudeLocation? location = locator.Locate();
                    return location == null ? null : new ClaudeProgram(location.Path);
                },
                launcher,
                options);
        }

        public Task<ClaudeInstallation> GetAsync(bool refresh, CancellationToken cancellationToken)
        {
            Task<ClaudeInstallation> task;
            lock (_gate)
            {
                if (refresh || _cached == null || _cached.IsFaulted || _cached.IsCanceled)
                {
                    _cached = DetectAsync();
                }

                task = _cached;
            }

            return WaitAsync(task, cancellationToken);
        }

        private static async Task<ClaudeInstallation> WaitAsync(Task<ClaudeInstallation> task, CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled || task.IsCompleted)
            {
                return await task.ConfigureAwait(false);
            }

            var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (cancellationToken.Register(() => cancelled.TrySetResult(true)))
            {
                if (await Task.WhenAny(task, cancelled.Task).ConfigureAwait(false) != task)
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            return await task.ConfigureAwait(false);
        }

        private async Task<ClaudeInstallation> DetectAsync()
        {
            await Task.Yield();
            ClaudeProgram? program = _locate();
            if (program == null)
            {
                throw new ChatBackendException(AgentTexts.NotInstalled);
            }

            CapturedOutput output;
            try
            {
                var spec = new ProcessStartSpec(program.FileName, program.With(ClaudeCommandLine.Version))
                {
                    Environment = ClaudeCommandLine.ChildEnvironment(),
                    KillTreeOnClose = true,
                };
                output = await ProcessCapture.RunAsync(_launcher, spec, _options.CommandTimeout, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex) when (!(ex is ChatBackendException))
            {
                throw new ChatBackendException(AgentTexts.CannotRun(SensitiveText.Shorten(SensitiveText.Redact(ex.Message))), ex);
            }

            if (output.TimedOut)
            {
                throw new ChatBackendException(AgentTexts.CannotRun(AgentTexts.CommandTimedOut("claude --version", _options.CommandTimeout)));
            }

            if (!ClaudeVersion.TryParseVersionOutput(output.StandardOutput, out ClaudeVersion version))
            {
                throw new ChatBackendException(AgentTexts.VersionUnrecognized(program.FileName));
            }

            ClaudeVersionCheck check = ClaudeVersionPolicy.Check(version, ClaudeCodeLimits.MinimumVersion, ClaudeCodeLimits.VerifiedVersion);
            if (check == ClaudeVersionCheck.TooOld)
            {
                throw new ChatBackendException(AgentTexts.VersionTooOld(version, ClaudeCodeLimits.MinimumVersion), ChatFailureKind.ClaudeTooOld);
            }

            return new ClaudeInstallation(program, version, check)
            {
                VersionIsCertain = output.ExitCode == 0 && ClaudeVersion.IsPlainRelease(output.StandardOutput),
            };
        }
    }
}
