using System;
using System.Collections.Generic;
using AIchatREVIT.Agent.Processes;

namespace AIchatREVIT.Agent
{
    /// <summary>Mở một trang web bằng trình duyệt mặc định của máy (dùng cho bước Đăng xuất: mở trang Claude).</summary>
    public interface IBrowserOpener
    {
        /// <summary>true nếu đã ra lệnh mở được; không chờ trình duyệt.</summary>
        bool TryOpen(string url);
    }

    /// <summary>
    /// Bản thật trên Windows: <c>rundll32.exe url.dll,FileProtocolHandler &lt;địa chỉ&gt;</c> qua <see cref="IProcessLauncher"/> (không
    /// thêm chỗ nào gọi <c>Process.Start</c>). Chỉ mở địa chỉ https của claude.ai; địa chỉ khác bị từ chối.
    /// </summary>
    public sealed class SystemBrowserOpener : IBrowserOpener
    {
        /// <summary>
        /// Trang mở khi đăng xuất. Tài liệu Claude Code (authentication, setup, đọc 10/12/2026) không có địa chỉ đăng xuất trực
        /// tiếp nào, nên mở trang chủ Claude; khách bấm Đăng xuất ở đó.
        /// </summary>
        public const string ClaudeHomeUrl = "https://claude.ai";

        private readonly IProcessLauncher _launcher;
        private readonly ISystemEnvironment _environment;

        public SystemBrowserOpener(IProcessLauncher launcher, ISystemEnvironment? environment = null)
        {
            _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
            _environment = environment ?? SystemEnvironment.Instance;
        }

        public static bool IsAllowedUrl(string? url)
        {
            if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
            {
                return false;
            }

            return uri.Scheme == Uri.UriSchemeHttps
                && (string.Equals(uri.Host, "claude.ai", StringComparison.OrdinalIgnoreCase)
                    || uri.Host.EndsWith(".claude.ai", StringComparison.OrdinalIgnoreCase))
                && string.IsNullOrEmpty(uri.UserInfo);
        }

        public bool TryOpen(string url)
        {
            if (!IsAllowedUrl(url) || !_environment.IsWindows)
            {
                return false;
            }

            try
            {
                string systemRoot = _environment.GetVariable("SystemRoot", EnvironmentScope.Process) ?? @"C:\Windows";
                string rundll = systemRoot.TrimEnd('\\', '/') + @"\System32\rundll32.exe";
                var spec = new ProcessStartSpec(rundll, new List<string> { "url.dll,FileProtocolHandler", url })
                {
                    KillTreeOnClose = false,
                };
                using (_launcher.Start(spec))
                {
                    // rundll32 chuyển địa chỉ cho trình duyệt rồi thoát; không chờ.
                }

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
