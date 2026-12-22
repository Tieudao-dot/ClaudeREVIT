using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent.Processes;

namespace AIchatREVIT.Agent
{
    /// <summary>Kết quả dọn bản ghi trò chuyện mà Claude Code tự giữ.</summary>
    public enum LocalDataCleanup
    {
        /// <summary>Đã xoá, hoặc Claude Code không giữ gì của thư mục làm việc của add-in.</summary>
        Cleaned,

        /// <summary>Chưa xoá hết (không chạy được, hết giờ, lỗi, thư mục không an toàn).</summary>
        Failed,

        /// <summary>Claude Code trên máy quá cũ để chạy lệnh dọn: khách cần cập nhật.</summary>
        ClaudeTooOld,
    }

    /// <summary>Dọn bản ghi trò chuyện mà phần mềm nền giữ cho riêng thư mục làm việc của add-in.</summary>
    public interface IAssistantDataCleaner
    {
        /// <summary>Không ném lỗi: mọi trục trặc là <see cref="LocalDataCleanup.Failed"/>. Không chạy gì trên luồng gọi.</summary>
        Task<LocalDataCleanup> CleanAsync(CancellationToken cancellationToken);
    }

    /// <summary>
    /// <c>claude purge -y &lt;thư mục làm việc của add-in&gt;</c> (tài liệu Claude Code "CLI reference" và "claude-directory", đọc
    /// 22/12/2026): xoá bản ghi trò chuyện, tác vụ, nhật ký gỡ lỗi, dòng lịch sử gõ lệnh và mục của dự án trong <c>~/.claude.json</c>
    /// cho đúng một thư mục. CHỖ DUY NHẤT trong mã dựng tham số lệnh này. Không bao giờ dọn mọi dự án. Đường dẫn chỉ lấy từ
    /// <see cref="ClaudeWorkspace.WorkDirectory"/>; không nhận đường dẫn từ ngoài.
    /// </summary>
    public sealed class ClaudeLocalDataCleaner : IAssistantDataCleaner
    {
        private const string AddinFolderName = "AIchatREVIT";

        /// <summary>Câu Claude Code in (mã thoát 1) khi không giữ gì của thư mục đó.</summary>
        private const string NothingFound = "No Claude Code project data found for ";

        private readonly IClaudeInstallationProvider _installation;
        private readonly IProcessLauncher _launcher;
        private readonly ClaudeWorkspace _workspace;
        private readonly TimeSpan _timeout;

        /// <summary>Số lượt đã chạy trước lần dọn thành công gần nhất.</summary>
        private long _cleanedThrough;

        public ClaudeLocalDataCleaner(IClaudeInstallationProvider installation, IProcessLauncher launcher, ClaudeWorkspace workspace, TimeSpan? timeout = null)
        {
            _installation = installation ?? throw new ArgumentNullException(nameof(installation));
            _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
            _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
            _timeout = timeout ?? ClaudeCodeLimits.PurgeTimeout;
        }

        public Task<LocalDataCleanup> CleanAsync(CancellationToken cancellationToken) =>
            Task.Run(() => RunAsync(cancellationToken));

        private async Task<LocalDataCleanup> RunAsync(CancellationToken cancellationToken)
        {
            try
            {
                if (!IsAddinWorkDirectory(_workspace.DataDirectory, _workspace.WorkDirectory))
                {
                    return LocalDataCleanup.Failed;
                }

                // Kiểm lại phiên bản (khách vừa cập nhật). Bản cũ không biết lệnh này có thể coi chữ sau "claude" là câu hỏi gửi
                // đi, nên không đọc được phiên bản thì không chạy.
                ClaudeInstallation installation = await _installation.GetAsync(true, cancellationToken).ConfigureAwait(false);
                if (installation.Version < ClaudeCodeLimits.PurgeMinimumVersion)
                {
                    return LocalDataCleanup.ClaudeTooOld;
                }

                if (!installation.VersionIsCertain)
                {
                    return LocalDataCleanup.Failed;
                }

                long turns = _workspace.TurnsStarted;
                var spec = new ProcessStartSpec(installation.Program.FileName,
                    installation.Program.With(new[] { "purge", "-y", _workspace.WorkDirectory }))
                {
                    Environment = ClaudeCommandLine.ChildEnvironment(),
                    KillTreeOnClose = true,
                };
                if (Directory.Exists(_workspace.DataDirectory))
                {
                    spec.WorkingDirectory = _workspace.DataDirectory;
                }

                CapturedOutput output = await ProcessCapture.RunAsync(_launcher, spec, _timeout, cancellationToken).ConfigureAwait(false);
                if (output.TimedOut)
                {
                    return LocalDataCleanup.Failed;
                }

                // "Không có gì" mà đã chạy lượt chat sau lần dọn trước: đường dẫn lệnh tìm không khớp chỗ đã ghi, bản ghi vẫn còn.
                bool cleaned = output.ExitCode == 0 || (output.ExitCode == 1 && turns <= Interlocked.Read(ref _cleanedThrough)
                    && SaysNothingFound(output.StandardOutput + "\n" + output.StandardErrorTail));
                if (cleaned)
                {
                    Interlocked.Exchange(ref _cleanedThrough, turns);
                }

                return cleaned ? LocalDataCleanup.Cleaned : LocalDataCleanup.Failed;
            }
            catch (ChatBackendException ex)
            {
                return ex.Kind == ChatFailureKind.ClaudeTooOld ? LocalDataCleanup.ClaudeTooOld : LocalDataCleanup.Failed;
            }
            catch (Exception)
            {
                return LocalDataCleanup.Failed;
            }
        }

        /// <summary>"Không có gì của thư mục này" và không kèm dấu hiệu còn sót. Câu lạ thì coi là chưa xoá được.</summary>
        private static bool SaysNothingFound(string output)
        {
            if (output.IndexOf(NothingFound, StringComparison.Ordinal) < 0)
            {
                return false;
            }

            foreach (string sign in new[] { "could not", "couldn't", "by hand", "still on disk", "not removed" })
            {
                if (output.IndexOf(sign, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Đúng thư mục <c>…\AIchatREVIT\claude-work</c> nằm ngay trong thư mục dữ liệu của add-in: đường dẫn đầy đủ, không phải gốc
        /// hay thư mục cha, và hai tầng của add-in không phải lối tắt (symlink, junction) — qua lối tắt thì lệnh dọn có thể xoá dữ
        /// liệu của một dự án khác của khách.
        /// </summary>
        internal static bool IsAddinWorkDirectory(string dataDirectory, string workDirectory)
        {
            try
            {
                if (string.IsNullOrEmpty(dataDirectory) || string.IsNullOrEmpty(workDirectory) || !Path.IsPathRooted(workDirectory))
                {
                    return false;
                }

                // So chữ, không qua GetFullPath: .NET Framework đổi tên ngắn kiểu 8.3 nên so sẽ lệch. Thay vào đó cấm đoạn "." / "..".
                string data = dataDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string? root = Path.GetPathRoot(workDirectory);
                string? parent = Path.GetDirectoryName(workDirectory);
                return root != null && (Path.DirectorySeparatorChar != '\\' || root.Length >= 3) // "\x", "C:x": còn tuỳ ổ / thư mục đang đứng
                    && !workDirectory.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(p => p == "." || p == "..")
                    && string.Equals(Path.GetFileName(workDirectory), ClaudeWorkspace.WorkFolderName, StringComparison.Ordinal)
                    && parent != null
                    && string.Equals(parent, data, StringComparison.Ordinal)
                    && string.Equals(Path.GetFileName(parent), AddinFolderName, StringComparison.Ordinal)
                    && !string.IsNullOrEmpty(Path.GetDirectoryName(parent))
                    && !IsLink(parent)
                    && !IsLink(workDirectory);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                return false;
            }
        }

        private static bool IsLink(string path)
        {
            try
            {
                return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                return false;
            }
        }
    }
}
