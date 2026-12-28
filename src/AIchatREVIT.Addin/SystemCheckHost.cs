using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Diagnostics;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Device;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Nối "Kiểm tra hệ thống" và "Xuất gói báo lỗi" (đợt cải thiện UX, nhóm B) với các phần của add-in: Claude Code, tài khoản, MCP,
    /// Revit, thư mục dữ liệu, máy chủ quản lý thiết bị. Chỉ ĐỌC trạng thái đã có; không gửi gì đi đâu, không gọi thêm lệnh nào của
    /// Claude Code ngoài <c>claude --version</c> và <c>claude auth status</c> mà khung chat vẫn dùng.
    /// </summary>
    internal sealed class SystemCheckHost : ISupportBundleHost, ISystemCheckSource, ISupportBundleLogSource, ISupportBundleErrorSource
    {
        private readonly IClaudeInstallationProvider _installation;
        private readonly IAccountService _account;
        private readonly Func<string, string?> _chooseSavePath;

        public SystemCheckHost(IClaudeInstallationProvider installation, IAccountService account, Func<string, string?> chooseSavePath)
        {
            _installation = installation ?? throw new ArgumentNullException(nameof(installation));
            _account = account ?? throw new ArgumentNullException(nameof(account));
            _chooseSavePath = chooseSavePath ?? throw new ArgumentNullException(nameof(chooseSavePath));
        }

        public ISystemCheckSource CheckSource => this;

        public string DescribeInstallation()
        {
            try
            {
                return DiagnosticsInfo.BuildRemembered();
            }
            catch (Exception ex)
            {
                return "Không đọc được thông tin chẩn đoán: " + ex.GetType().Name + ": " + ex.Message;
            }
        }

        public ISupportBundleLogSource? Logs => this;

        public SupportBundlePrivacy Privacy => SupportBundlePrivacy.ForCurrentUser();

        public string? DesktopFolder
        {
            get
            {
                try
                {
                    string folder = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    return string.IsNullOrEmpty(folder) ? null : folder;
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        public string? DataDirectory
        {
            get
            {
                try
                {
                    return SafetyServices.DataDirectory;
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        public string? ChooseSavePath(string suggestedFileName)
        {
            string? picked = _chooseSavePath(suggestedFileName);
            return picked;
        }

        public async Task<ClaudeProbe> ProbeClaudeAsync(CancellationToken cancellationToken)
        {
            try
            {
                ClaudeInstallation installation = await _installation.GetAsync(true, cancellationToken).ConfigureAwait(false);
                return new ClaudeProbe { Found = true, Version = installation.Version, Check = installation.Check };
            }
            catch (ChatBackendException ex)
            {
                return new ClaudeProbe { Found = false, Problem = ex.Message };
            }
        }

        public async Task<AccountStatus?> ProbeAccountAsync(CancellationToken cancellationToken) =>
            await _account.GetStatusAsync(false, cancellationToken).ConfigureAwait(false);

        public McpProbe ProbeMcp()
        {
            McpHost? host = AddinServices.Mcp;
            if (host == null)
            {
                return new McpProbe { Listening = false, Problem = AddinServices.McpStartError };
            }

            return new McpProbe { Listening = host.IsListening, ToolCount = host.ToolCount, Problem = host.FaultReason };
        }

        public RevitProbe ProbeRevit()
        {
            Assembly assembly = typeof(SystemCheckHost).Assembly;
            return new RevitProbe
            {
                RunningVersion = DeviceHost.RunningRevitVersion,
                BuiltForVersion = DiagnosticsInfo.BuiltForRevitVersion(assembly),
                Framework = RuntimeInformation.FrameworkDescription,
            };
        }

        public DeviceProbe ProbeDevice()
        {
            DeviceService service = DeviceHost.Service;
            if (!service.Config.IsConnected)
            {
                return new DeviceProbe { State = DeviceProbeState.NotConnected };
            }

            DeviceProbeState state;
            switch (service.LastFailure)
            {
                case DeviceCheckFailure.None:
                    state = DeviceProbeState.Ok;
                    break;
                case DeviceCheckFailure.NoNetwork:
                    state = DeviceProbeState.NoNetwork;
                    break;
                case DeviceCheckFailure.ServerNoAnswer:
                    state = DeviceProbeState.ServerNoAnswer;
                    break;
                case DeviceCheckFailure.ServerNotReady:
                    state = DeviceProbeState.ServerNotReady;
                    break;
                default:
                    state = DeviceProbeState.BadData;
                    break;
            }

            return new DeviceProbe { State = state, LastCheckUtc = service.LastCheckUtc };
        }

        public async Task<SupportBundleInfo> GetInfoAsync(CancellationToken cancellationToken)
        {
            Assembly assembly = typeof(SystemCheckHost).Assembly;
            string claude = "?";
            try
            {
                ClaudeInstallation installation = await _installation.GetAsync(false, cancellationToken).ConfigureAwait(false);
                claude = installation.Version.ToString();
            }
            catch (ChatBackendException)
            {
                claude = "không tìm thấy";
            }

            return new SupportBundleInfo
            {
                AddinVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? assembly.GetName().Version?.ToString() ?? "?",
                ClaudeCodeVersion = claude,
                RevitRunning = DeviceHost.RunningRevitVersion ?? "?",
                RevitBuiltFor = DiagnosticsInfo.BuiltForRevitVersion(assembly),
                Framework = RuntimeInformation.FrameworkDescription,
                OperatingSystem = RuntimeInformation.OSDescription,
            };
        }

        /// <summary>Phần cuối của <c>logs\commands.log</c>: chỉ tên lệnh và tham số (nhật ký không ghi nội dung chat hay tài khoản).</summary>
        public string? ReadLogTail(int maxBytes)
        {
            string path = Path.Combine(SafetyServices.LogDirectory, AIchatREVIT.Tools.Core.CommandLogFile.CurrentFileName);
            return SupportBundleBuilder.ReadTail(path, maxBytes);
        }

        /// <summary>Phần cuối của <c>logs\errors.log</c> (chẩn đoán lỗi bất ngờ).</summary>
        public string? ReadErrorTail(int maxBytes)
        {
            string path = Path.Combine(SafetyServices.LogDirectory, AIchatREVIT.Tools.Core.ErrorLogFile.FileName);
            return SupportBundleBuilder.ReadTail(path, maxBytes);
        }
    }
}
