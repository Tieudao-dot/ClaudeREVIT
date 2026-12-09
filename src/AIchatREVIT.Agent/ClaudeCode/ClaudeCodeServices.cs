using AIchatREVIT.Agent.Processes;

namespace AIchatREVIT.Agent
{
    /// <summary>Bộ phần nối Claude Code dùng chung một chỗ tìm claude (một lần kiểm phiên bản cho cả khung chat và tài khoản).</summary>
    public sealed class ClaudeCodeServices
    {
        public ClaudeCodeServices(ClaudeCodeBackend backend, IAccountService account, IClaudeInstallationProvider installation)
        {
            Backend = backend;
            Account = account;
            Installation = installation;
        }

        public ClaudeCodeBackend Backend { get; }

        public IAccountService Account { get; }

        public IClaudeInstallationProvider Installation { get; }

        /// <summary>Bản chạy thật trên máy: tìm claude.exe, thư mục làm việc trong %LocalAppData%\AIchatREVIT.</summary>
        public static ClaudeCodeServices CreateDefault(ClaudeCodeOptions? options = null)
        {
            options = options ?? new ClaudeCodeOptions();
            var launcher = new SystemProcessLauncher();
            ClaudeInstallationProvider installation = ClaudeInstallationProvider.ForSystem(launcher, options);
            var backend = new ClaudeCodeBackend(installation, launcher, ClaudeWorkspace.ForCurrentUser(), options);
            var account = new ClaudeAccountService(installation, launcher, options);
            return new ClaudeCodeServices(backend, account, installation);
        }
    }
}
