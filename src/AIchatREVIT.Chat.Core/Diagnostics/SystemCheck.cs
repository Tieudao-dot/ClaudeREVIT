using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;

namespace AIchatREVIT.Chat.Diagnostics
{
    /// <summary>Các mục "Kiểm tra hệ thống" (đợt cải thiện UX, nhóm B), theo thứ tự hiện.</summary>
    public enum SystemCheckId
    {
        ClaudeCode,
        Account,
        Mcp,
        Revit,
        DataFolder,
        DeviceServer,
    }

    /// <summary>Kết quả một mục: Đạt hoặc Lỗi, kèm cách sửa bằng lời thường khi lỗi.</summary>
    public sealed class SystemCheckItem
    {
        public SystemCheckItem(SystemCheckId id, string title, bool passed, string detail, string? fix = null)
        {
            Id = id;
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Passed = passed;
            Detail = detail ?? string.Empty;
            Fix = passed ? null : fix;
        }

        public SystemCheckId Id { get; }

        public string Title { get; }

        public bool Passed { get; }

        /// <summary>"Đạt" hoặc "Lỗi".</summary>
        public string StateText => Passed ? ChatTexts.CheckPassed : ChatTexts.CheckFailed;

        /// <summary>Một hai câu nói gì đã kiểm được.</summary>
        public string Detail { get; }

        /// <summary>Cách sửa bằng lời thường (chỉ khi lỗi).</summary>
        public string? Fix { get; }

        public bool HasFix => !string.IsNullOrEmpty(Fix);
    }

    /// <summary>Kết quả cả lượt kiểm tra.</summary>
    public sealed class SystemCheckReport
    {
        public SystemCheckReport(DateTimeOffset time, IReadOnlyList<SystemCheckItem> items)
        {
            Time = time;
            Items = items ?? throw new ArgumentNullException(nameof(items));
        }

        public DateTimeOffset Time { get; }

        public IReadOnlyList<SystemCheckItem> Items { get; }

        public bool AllPassed => Items.All(i => i.Passed);

        public int FailedCount => Items.Count(i => !i.Passed);

        /// <summary>Dạng chữ cho gói báo lỗi (chưa che thông tin riêng; gói báo lỗi che sau).</summary>
        public string ToText()
        {
            var sb = new StringBuilder();
            sb.AppendLine(ChatTexts.CheckReportHeader);
            sb.AppendLine(ChatTexts.CheckReportTime(Time));
            sb.AppendLine();
            foreach (SystemCheckItem item in Items)
            {
                sb.AppendLine("[" + item.StateText + "] " + item.Title);
                if (item.Detail.Length > 0)
                {
                    sb.AppendLine("    " + item.Detail);
                }

                if (item.HasFix)
                {
                    sb.AppendLine("    " + ChatTexts.CheckFixLabel + " " + item.Fix);
                }
            }

            return sb.ToString().TrimEnd();
        }
    }

    // ---- Dữ liệu các nguồn đưa vào (không dính Revit, MCP hay WPF, để test bằng nguồn giả) ----

    public sealed class ClaudeProbe
    {
        /// <summary>Tìm thấy và chạy được <c>claude --version</c>.</summary>
        public bool Found { get; set; }

        public ClaudeVersion? Version { get; set; }

        public ClaudeVersionCheck? Check { get; set; }

        /// <summary>Câu báo lỗi (tiếng Việt) khi không tìm thấy hay không chạy được.</summary>
        public string? Problem { get; set; }
    }

    public sealed class McpProbe
    {
        public bool Listening { get; set; }

        public int ToolCount { get; set; }

        public string? Problem { get; set; }
    }

    public sealed class RevitProbe
    {
        /// <summary>Số đời Revit đang chạy (vd "2025"), hoặc null nếu không biết.</summary>
        public string? RunningVersion { get; set; }

        /// <summary>Đời Revit mà bản add-in này build cho.</summary>
        public string? BuiltForVersion { get; set; }

        public string? Framework { get; set; }
    }

    public enum DeviceProbeState
    {
        /// <summary>Chưa nối máy chủ quản lý (bản này không dùng tính năng đó).</summary>
        NotConnected,

        /// <summary>Đã nối; lần hỏi gần nhất ổn hoặc chưa hỏi lần nào.</summary>
        Ok,

        NoNetwork,
        ServerNoAnswer,
        ServerNotReady,
        BadData,
    }

    public sealed class DeviceProbe
    {
        public DeviceProbeState State { get; set; }

        public DateTime? LastCheckUtc { get; set; }
    }

    /// <summary>
    /// Nguồn dữ liệu của lượt kiểm tra, do add-in nối (Claude Code, tài khoản, MCP, Revit, thư mục dữ liệu, máy chủ quản lý). Mọi hàm
    /// chỉ ĐỌC trạng thái sẵn có: không gửi gì thêm đi đâu, không đổi gì trên máy.
    /// </summary>
    public interface ISystemCheckSource
    {
        Task<ClaudeProbe> ProbeClaudeAsync(CancellationToken cancellationToken);

        /// <summary>Trạng thái đăng nhập; null nếu không có dịch vụ tài khoản.</summary>
        Task<AccountStatus?> ProbeAccountAsync(CancellationToken cancellationToken);

        McpProbe ProbeMcp();

        RevitProbe ProbeRevit();

        /// <summary>Thư mục dữ liệu của add-in (<c>%LocalAppData%\AIchatREVIT\</c>), hoặc null nếu không xác định được.</summary>
        string? DataDirectory { get; }

        DeviceProbe ProbeDevice();
    }

    /// <summary>Chạy lần lượt các kiểm tra. Mỗi mục tự bắt lỗi: một mục hỏng không làm mất các mục sau.</summary>
    public static class SystemCheckRunner
    {
        public static async Task<SystemCheckReport> RunAsync(ISystemCheckSource source, CancellationToken cancellationToken, DateTimeOffset? now = null)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            var items = new List<SystemCheckItem>
            {
                await GuardAsync(SystemCheckId.ClaudeCode, ChatTexts.CheckClaudeTitle, async () => ClaudeItem(await source.ProbeClaudeAsync(cancellationToken).ConfigureAwait(false)), cancellationToken).ConfigureAwait(false),
                await GuardAsync(SystemCheckId.Account, ChatTexts.CheckAccountTitle, async () => AccountItem(await source.ProbeAccountAsync(cancellationToken).ConfigureAwait(false)), cancellationToken).ConfigureAwait(false),
                Guard(SystemCheckId.Mcp, ChatTexts.CheckMcpTitle, () => McpItem(source.ProbeMcp())),
                Guard(SystemCheckId.Revit, ChatTexts.CheckRevitTitle, () => RevitItem(source.ProbeRevit())),
                Guard(SystemCheckId.DataFolder, ChatTexts.CheckDataFolderTitle, () => DataFolderItem(source.DataDirectory)),
                Guard(SystemCheckId.DeviceServer, ChatTexts.CheckDeviceTitle, () => DeviceItem(source.ProbeDevice())),
            };
            return new SystemCheckReport(now ?? DateTimeOffset.Now, items);
        }

        private static async Task<SystemCheckItem> GuardAsync(SystemCheckId id, string title, Func<Task<SystemCheckItem>> check, CancellationToken cancellationToken)
        {
            try
            {
                return await check().ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                return Crashed(id, title, ex);
            }
        }

        private static SystemCheckItem Guard(SystemCheckId id, string title, Func<SystemCheckItem> check)
        {
            try
            {
                return check();
            }
            catch (Exception ex)
            {
                return Crashed(id, title, ex);
            }
        }

        private static SystemCheckItem Crashed(SystemCheckId id, string title, Exception ex) =>
            new SystemCheckItem(id, title, false, ChatTexts.CheckCouldNotCheck(ex.GetType().Name), ChatTexts.CheckFixRestartRevit);

        internal static SystemCheckItem ClaudeItem(ClaudeProbe probe)
        {
            string title = ChatTexts.CheckClaudeTitle;
            if (!probe.Found || probe.Version == null)
            {
                string problem = string.IsNullOrWhiteSpace(probe.Problem) ? ChatTexts.CheckClaudeMissing : SensitiveText.Shorten(SensitiveText.Redact(probe.Problem));
                return new SystemCheckItem(SystemCheckId.ClaudeCode, title, false, problem, ChatTexts.CheckClaudeFixInstall);
            }

            string version = probe.Version.ToString();
            switch (probe.Check)
            {
                case ClaudeVersionCheck.TooOld:
                    return new SystemCheckItem(SystemCheckId.ClaudeCode, title, false,
                        ChatTexts.CheckClaudeTooOld(version, ClaudeCodeLimits.MinimumVersion.ToString()), ChatTexts.CheckClaudeFixUpdate);
                case ClaudeVersionCheck.NewerThanVerified:
                    return new SystemCheckItem(SystemCheckId.ClaudeCode, title, true,
                        ChatTexts.CheckClaudeNewer(version, ClaudeCodeLimits.VerifiedVersion.ToString()));
                default:
                    return new SystemCheckItem(SystemCheckId.ClaudeCode, title, true, ChatTexts.CheckClaudeOk(version));
            }
        }

        internal static SystemCheckItem AccountItem(AccountStatus? status)
        {
            string title = ChatTexts.CheckAccountTitle;
            if (status == null)
            {
                return new SystemCheckItem(SystemCheckId.Account, title, false, ChatTexts.CheckAccountNoService, ChatTexts.CheckFixRestartRevit);
            }

            switch (status.State)
            {
                case AccountState.LoggedIn when status.PlanNotUsable:
                    return new SystemCheckItem(SystemCheckId.Account, title, false, ChatTexts.CheckAccountPlanNotUsable, ChatTexts.CheckAccountFixPlan);
                case AccountState.LoggedIn:
                    return new SystemCheckItem(SystemCheckId.Account, title, true, ChatTexts.CheckAccountOk(status.Plan));
                case AccountState.LoggedOut:
                    return new SystemCheckItem(SystemCheckId.Account, title, false, ChatTexts.CheckAccountLoggedOut, ChatTexts.CheckAccountFixLogin);
                case AccountState.NotInstalled:
                    return new SystemCheckItem(SystemCheckId.Account, title, false, ChatTexts.CheckAccountNeedsClaude, ChatTexts.CheckClaudeFixInstall);
                case AccountState.ClaudeCodeProblem:
                    return new SystemCheckItem(SystemCheckId.Account, title, false, ChatTexts.CheckAccountNeedsClaude, ChatTexts.CheckClaudeFixUpdate);
                default:
                    return new SystemCheckItem(SystemCheckId.Account, title, false, ChatTexts.CheckAccountUnknown, ChatTexts.CheckAccountFixRetry);
            }
        }

        internal static SystemCheckItem McpItem(McpProbe probe)
        {
            string title = ChatTexts.CheckMcpTitle;
            if (!probe.Listening)
            {
                string reason = string.IsNullOrWhiteSpace(probe.Problem) ? ChatTexts.CheckMcpNotRunning : SensitiveText.Shorten(SensitiveText.Redact(probe.Problem));
                return new SystemCheckItem(SystemCheckId.Mcp, title, false, reason, ChatTexts.CheckMcpFix);
            }

            return new SystemCheckItem(SystemCheckId.Mcp, title, true, ChatTexts.CheckMcpOk(probe.ToolCount));
        }

        internal static SystemCheckItem RevitItem(RevitProbe probe)
        {
            string title = ChatTexts.CheckRevitTitle;
            bool mismatch = !string.IsNullOrEmpty(probe.RunningVersion) && !string.IsNullOrEmpty(probe.BuiltForVersion)
                && !string.Equals(probe.RunningVersion, probe.BuiltForVersion, StringComparison.Ordinal);
            string detail = ChatTexts.CheckRevitDetail(probe.RunningVersion, probe.BuiltForVersion, probe.Framework);
            return mismatch
                ? new SystemCheckItem(SystemCheckId.Revit, title, false, detail, ChatTexts.CheckRevitFix(probe.RunningVersion!))
                : new SystemCheckItem(SystemCheckId.Revit, title, true, detail);
        }

        /// <summary>Thử tạo rồi xoá một file nhỏ trong thư mục dữ liệu: ghi được thì skill, lịch sử và nhật ký lưu được.</summary>
        internal static SystemCheckItem DataFolderItem(string? directory)
        {
            string title = ChatTexts.CheckDataFolderTitle;
            if (string.IsNullOrEmpty(directory))
            {
                return new SystemCheckItem(SystemCheckId.DataFolder, title, false, ChatTexts.CheckDataFolderUnknown, ChatTexts.CheckDataFolderFix);
            }

            string probe = string.Empty;
            try
            {
                Directory.CreateDirectory(directory);
                probe = Path.Combine(directory, ".kiem-tra-" + Guid.NewGuid().ToString("N") + ".tmp");
                using (FileStream stream = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.WriteByte(0x4F);
                }

                File.Delete(probe);
                return new SystemCheckItem(SystemCheckId.DataFolder, title, true, ChatTexts.CheckDataFolderOk);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is NotSupportedException)
            {
                TryDelete(probe);
                return new SystemCheckItem(SystemCheckId.DataFolder, title, false, ChatTexts.CheckDataFolderFailed(ex.GetType().Name), ChatTexts.CheckDataFolderFix);
            }
        }

        private static void TryDelete(string path)
        {
            if (path.Length == 0)
            {
                return;
            }

            try
            {
                File.Delete(path);
            }
            catch (Exception)
            {
                // Không xoá được file thử: bỏ qua.
            }
        }

        internal static SystemCheckItem DeviceItem(DeviceProbe probe)
        {
            string title = ChatTexts.CheckDeviceTitle;
            switch (probe.State)
            {
                case DeviceProbeState.NotConnected:
                    return new SystemCheckItem(SystemCheckId.DeviceServer, title, true, ChatTexts.CheckDeviceNotConnected);
                case DeviceProbeState.Ok:
                    return new SystemCheckItem(SystemCheckId.DeviceServer, title, true, ChatTexts.CheckDeviceOk(probe.LastCheckUtc));
                case DeviceProbeState.NoNetwork:
                    return new SystemCheckItem(SystemCheckId.DeviceServer, title, false, ChatTexts.CheckDeviceNoNetwork, ChatTexts.CheckDeviceFixNetwork);
                case DeviceProbeState.ServerNoAnswer:
                    return new SystemCheckItem(SystemCheckId.DeviceServer, title, false, ChatTexts.CheckDeviceNoAnswer, ChatTexts.CheckDeviceFixServer);
                case DeviceProbeState.ServerNotReady:
                    return new SystemCheckItem(SystemCheckId.DeviceServer, title, false, ChatTexts.CheckDeviceNotReady, ChatTexts.CheckDeviceFixServer);
                default:
                    return new SystemCheckItem(SystemCheckId.DeviceServer, title, false, ChatTexts.CheckDeviceBadData, ChatTexts.CheckDeviceFixServer);
            }
        }
    }
}
