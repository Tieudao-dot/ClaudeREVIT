using System;
using System.Collections.Generic;

namespace AIchatREVIT.Agent
{
    /// <summary>Một chỗ tìm thấy claude.exe.</summary>
    public sealed class ClaudeLocation
    {
        public ClaudeLocation(string path, string source)
        {
            Path = path;
            Source = source;
        }

        /// <summary>Đường dẫn đầy đủ tới claude.exe.</summary>
        public string Path { get; }

        /// <summary>Tìm thấy theo cách nào (để ghi trong bàn giao / test; không hiện cho khách).</summary>
        public string Source { get; }
    }

    /// <summary>
    /// Tìm claude.exe trên Windows. Thứ tự (tài liệu Claude Code "Set up" và "Troubleshoot install", đọc 09/12/2026):
    /// <list type="number">
    /// <item>biến <c>AIchatREVIT_CLAUDE_PATH</c> (người hỗ trợ trỏ thẳng tới file, khi Claude Code cài ở chỗ lạ);</item>
    /// <item><c>%USERPROFILE%\.local\bin\claude.exe</c>: chỗ trình cài chính thức (install.ps1) đặt;</item>
    /// <item>các thư mục trong PATH của tiến trình, của người dùng và của máy (Revit mở trước khi cài thì PATH của tiến
    /// trình còn cũ, nên đọc thêm PATH đã lưu), bỏ qua thư mục <c>WindowsApps</c> (ứng dụng Claude Desktop cũ đăng ký
    /// <c>Claude.exe</c> ở đó, không phải Claude Code); thấy <c>claude.cmd</c> của npm thì lấy file chạy thật trong
    /// <c>node_modules\@anthropic-ai\claude-code\bin\claude.exe</c>;</item>
    /// <item><c>%APPDATA%\npm\node_modules\@anthropic-ai\claude-code\bin\claude.exe</c> (cài bằng npm);</item>
    /// <item><c>%LOCALAPPDATA%\Microsoft\WinGet\Links\claude.exe</c> (cài bằng WinGet).</item>
    /// </list>
    /// Trên Windows chỉ nhận file bắt đầu bằng "MZ" (file chạy được): bản npm cài lỗi để lại một file giữ chỗ không chạy được.
    /// </summary>
    public sealed class ClaudeLocator
    {
        public const string OverrideVariable = "AIchatREVIT_CLAUDE_PATH";

        private readonly ISystemEnvironment _environment;

        public ClaudeLocator(ISystemEnvironment environment)
        {
            _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        }

        private string ExecutableName => _environment.IsWindows ? "claude.exe" : "claude";

        /// <summary>Chỗ tìm thấy đầu tiên; null nếu không thấy ở đâu.</summary>
        public ClaudeLocation? Locate()
        {
            foreach (ClaudeLocation candidate in Candidates())
            {
                if (IsUsable(candidate.Path))
                {
                    return candidate;
                }
            }

            return null;
        }

        /// <summary>Mọi chỗ sẽ thử, theo thứ tự (kể cả chỗ không có file).</summary>
        public IEnumerable<ClaudeLocation> Candidates()
        {
            string? overridePath = Trimmed(_environment.GetVariable(OverrideVariable, EnvironmentScope.Process));
            if (overridePath != null)
            {
                yield return new ClaudeLocation(overridePath, OverrideVariable);
            }

            string? profile = Trimmed(_environment.GetVariable("USERPROFILE", EnvironmentScope.Process))
                ?? Trimmed(_environment.GetVariable("HOME", EnvironmentScope.Process));
            if (profile != null)
            {
                yield return new ClaudeLocation(Join(profile, ".local", "bin", ExecutableName), "native");
            }

            foreach (string directory in PathDirectories())
            {
                yield return new ClaudeLocation(Join(directory, ExecutableName), "PATH");
                if (_environment.IsWindows && _environment.FileExists(Join(directory, "claude.cmd")))
                {
                    yield return new ClaudeLocation(NpmBinary(directory), "PATH (npm)");
                }
            }

            string? appData = Trimmed(_environment.GetVariable("APPDATA", EnvironmentScope.Process));
            if (appData != null)
            {
                yield return new ClaudeLocation(NpmBinary(Join(appData, "npm")), "npm");
            }

            string? localAppData = Trimmed(_environment.GetVariable("LOCALAPPDATA", EnvironmentScope.Process));
            if (localAppData != null)
            {
                yield return new ClaudeLocation(Join(localAppData, "Microsoft", "WinGet", "Links", ExecutableName), "WinGet");
            }
        }

        /// <summary>Các thư mục trong PATH (tiến trình, người dùng, máy), bỏ trùng, bỏ WindowsApps.</summary>
        public IEnumerable<string> PathDirectories()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            char separator = _environment.IsWindows ? ';' : ':';
            foreach (EnvironmentScope scope in new[] { EnvironmentScope.Process, EnvironmentScope.User, EnvironmentScope.Machine })
            {
                string? path = _environment.GetVariable("PATH", scope);
                if (string.IsNullOrEmpty(path))
                {
                    continue;
                }

                foreach (string raw in path!.Split(separator))
                {
                    string directory = raw.Trim().Trim('"');
                    if (directory.Length == 0)
                    {
                        continue;
                    }

                    directory = ExpandUserVariables(directory).TrimEnd('\\', '/');
                    if (directory.Length == 0 || IsWindowsApps(directory) || !seen.Add(directory))
                    {
                        continue;
                    }

                    yield return directory;
                }
            }
        }

        private bool IsUsable(string path)
        {
            if (!_environment.FileExists(path))
            {
                return false;
            }

            if (!_environment.IsWindows)
            {
                return true;
            }

            byte[] header = _environment.ReadFirstBytes(path, 2);
            return header.Length == 2 && header[0] == (byte)'M' && header[1] == (byte)'Z';
        }

        private string NpmBinary(string npmDirectory) =>
            Join(npmDirectory, "node_modules", "@anthropic-ai", "claude-code", "bin", ExecutableName);

        private string Join(params string[] parts)
        {
            char separator = _environment.IsWindows ? '\\' : '/';
            string result = parts[0].TrimEnd('\\', '/');
            for (int i = 1; i < parts.Length; i++)
            {
                result += separator + parts[i].Trim('\\', '/');
            }

            return result;
        }

        /// <summary>PATH của người dùng lưu trong registry hay có dạng %USERPROFILE%\...: thay các biến thường gặp.</summary>
        private string ExpandUserVariables(string directory)
        {
            if (directory.IndexOf('%') < 0)
            {
                return directory;
            }

            foreach (string name in new[] { "USERPROFILE", "LOCALAPPDATA", "APPDATA", "ProgramFiles", "SystemRoot" })
            {
                string token = "%" + name + "%";
                int index = directory.IndexOf(token, StringComparison.OrdinalIgnoreCase);
                if (index < 0)
                {
                    continue;
                }

                string? value = Trimmed(_environment.GetVariable(name, EnvironmentScope.Process));
                if (value != null)
                {
                    directory = directory.Substring(0, index) + value + directory.Substring(index + token.Length);
                }
            }

            return directory;
        }

        private static bool IsWindowsApps(string directory)
        {
            int slash = Math.Max(directory.LastIndexOf('\\'), directory.LastIndexOf('/'));
            string last = slash >= 0 ? directory.Substring(slash + 1) : directory;
            return string.Equals(last, "WindowsApps", StringComparison.OrdinalIgnoreCase);
        }

        private static string? Trimmed(string? value)
        {
            if (value == null)
            {
                return null;
            }

            string trimmed = value.Trim().Trim('"');
            return trimmed.Length == 0 ? null : trimmed;
        }
    }
}
