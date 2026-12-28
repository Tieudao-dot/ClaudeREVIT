using AIchatREVIT.Agent.Processes;

namespace AIchatREVIT.Agent
{
    /// <summary>Bộ phần nối Claude Code dùng chung một chỗ tìm claude (một lần kiểm phiên bản cho cả khung chat và tài khoản).</summary>
    public sealed class ClaudeCodeServices
    {
        public ClaudeCodeServices(ClaudeCodeBackend backend, IAccountService account, IClaudeInstallationProvider installation, ClaudeCodeOptions? options = null)
        {
            Backend = backend;
            Account = account;
            Installation = installation;
            Options = options;
        }

        /// <summary>Thiết lập đang dùng (đợt UX: khung chat đổi <see cref="ClaudeCodeOptions.RunPreferences"/> khi khách chọn model / mức suy nghĩ).</summary>
        public ClaudeCodeOptions? Options { get; }

        public ClaudeCodeBackend Backend { get; }

        public IAccountService Account { get; }

        public IClaudeInstallationProvider Installation { get; }

        /// <summary>Dọn bản ghi trò chuyện Claude Code tự giữ (nút "Xoá toàn bộ lịch sử"); null khi không dựng bằng <see cref="CreateDefault"/>.</summary>
        public IAssistantDataCleaner? Cleaner { get; private set; }

        /// <summary>Bản chạy thật trên máy: tìm claude.exe, thư mục làm việc trong %LocalAppData%\AIchatREVIT.</summary>
        public static ClaudeCodeServices CreateDefault(ClaudeCodeOptions? options = null)
        {
            options = options ?? new ClaudeCodeOptions();
            var launcher = new SystemProcessLauncher();
            ClaudeInstallationProvider installation = ClaudeInstallationProvider.ForSystem(launcher, options);
            ClaudeWorkspace workspace = ClaudeWorkspace.ForCurrentUser();
            var backend = new ClaudeCodeBackend(installation, launcher, workspace, options);
            var locator = new ClaudeLocator(SystemEnvironment.Instance);
            var verifier = new PowerShellSignatureVerifier(launcher, options.CommandTimeout);
            var installer = new PowerShellClaudeInstaller(launcher, locator.Locate, verifier, options.InstallTimeout);
            var account = new ClaudeAccountService(
                installation,
                launcher,
                options,
                installer,
                new ControlProtocolAccountInfoSource(launcher, options),
                new SystemBrowserOpener(launcher));
            return new ClaudeCodeServices(backend, account, installation, options)
            {
                Cleaner = new ClaudeLocalDataCleaner(installation, launcher, workspace),
            };
        }
    }
}
