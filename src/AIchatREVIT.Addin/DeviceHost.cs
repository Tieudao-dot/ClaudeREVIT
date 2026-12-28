using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Device;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Device;
using AIchatREVIT.Skills;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Quản lý thiết bị mức 1 trong một phiên Revit (docs/quan-ly-thiet-bi/): dựng <see cref="DeviceService"/> một lần, hỏi máy
    /// chủ ở luồng nền, chặn lượt chat khi máy chưa được dùng, thẻ ở đầu khung chat, thông tin cho cửa sổ Giới thiệu.
    /// </summary>
    /// <remarks>
    /// Lúc Revit khởi động chỉ đọc một giá trị registry và vài đường dẫn (không gọi mạng, không chờ): lần hỏi đầu chạy ở luồng
    /// nền sau trễ ngẫu nhiên 5–60 giây (spec.md mục 9.1). Link máy chủ và khoá công khai lấy từ
    /// <see cref="DeviceServerConfig.Default"/> (AIchatREVIT.Device): chỉ bản chính thức build từ main mới có; không có thì add-in chạy
    /// như chưa có quản lý thiết bị và báo rõ.
    /// </remarks>
    internal static class DeviceHost
    {
        private static readonly object Sync = new object();
        private static DeviceService? _service;
        private static string? _runningRevit;
        private static IClaudeInstallationProvider? _claude;
        private static AdminSkillBridge? _adminSkills;
        private static bool _started;

        /// <summary>Thư mục <c>%LocalAppData%\AIchatREVIT\thiet-bi\</c>.</summary>
        public static string Folder => Path.Combine(SafetyServices.DataDirectory, DeviceStateFile.FolderName);

        /// <summary>Dịch vụ thiết bị duy nhất của phiên Revit (dựng lười, không ném lỗi).</summary>
        public static DeviceService Service
        {
            get
            {
                lock (Sync)
                {
                    return _service ?? (_service = Create());
                }
            }
        }

        /// <summary>
        /// Skill <c>Admin</c> gán theo máy (phần D): nơi ghi <c>skills-admin\</c> và danh sách có chữ ký cho kho Skill vẽ. Null khi bản
        /// add-in chưa nối máy chủ quản lý (khi đó không nạp skill Admin nào).
        /// </summary>
        public static AdminSkillBridge? AdminSkills
        {
            get
            {
                lock (Sync)
                {
                    if (_service == null)
                    {
                        _service = Create();
                    }

                    return _adminSkills;
                }
            }
        }

        /// <summary>Đời Revit đang chạy (số, vd "2025"), nhớ từ <see cref="Start"/>; null nếu chưa biết (đợt UX nhóm B: Kiểm tra hệ thống).</summary>
        public static string? RunningRevitVersion
        {
            get
            {
                lock (Sync)
                {
                    return _runningRevit;
                }
            }
        }

        /// <summary>Gọi trong OnStartup: nhớ đời Revit đang chạy, bắt đầu lịch hỏi máy chủ ở luồng nền.</summary>
        public static void Start(string? runningRevitVersion)
        {
            lock (Sync)
            {
                _runningRevit = runningRevitVersion;
                _started = true;
            }

            Service.Start();
        }

        /// <summary>
        /// Máy được dùng "Thư mục dự án" (<see cref="DeviceStatus.ProjectFolderAllowed"/>). Trước <see cref="Start"/> (MCP server liệt kê lệnh
        /// lúc Revit mở) không dựng <see cref="Service"/> sớm, vì nó cần đời Revit: bản đã nối máy chủ trả false, chưa có file nào mở.
        /// </summary>
        public static bool ProjectFolderAllowed
        {
            get
            {
                if (!DeviceServerConfig.Default.IsConnected)
                {
                    return true;
                }

                lock (Sync)
                {
                    if (!_started)
                    {
                        return false;
                    }
                }

                return Service.Status.ProjectFolderAllowed;
            }
        }

        /// <summary>Khung chat đã dựng phần chạy Claude Code: lấy số phiên bản Claude Code đã kiểm để gửi lên (Đ6).</summary>
        public static void UseClaudeInstallation(IClaudeInstallationProvider installation)
        {
            lock (Sync)
            {
                _claude = installation;
            }
        }

        /// <summary>Bọc bên trả lời: lượt mới chỉ chạy khi máy được dùng (lượt đang chạy không bị cắt, Đ10).</summary>
        public static IChatBackend Guard(IChatBackend backend)
        {
            DeviceService service = Service;
            return service.Config.IsConnected ? new DeviceGuardedChatBackend(backend, DeviceGuardedChatBackend.For(service)) : backend;
        }

        /// <summary>
        /// Vùng thẻ ở đầu khung chat. Không có nút Tải về: chưa có repo phát hành công khai (Đ2) và mở trình duyệt chỉ được làm ở
        /// một chỗ đã duyệt của add-in; link vẫn do add-in tự ghép khi có repo.
        /// </summary>
        public static DeviceCardsViewModel CreateCards(IUiDispatcher dispatcher) => new DeviceCardsViewModel(Service, dispatcher, openLink: null);

        public static void Shutdown()
        {
            lock (Sync)
            {
                _service?.Dispose();
            }
        }

        /// <summary>Phần "Quản lý thiết bị" trong cửa sổ Giới thiệu: tình trạng, mã máy, dữ liệu gửi gần nhất.</summary>
        public static string Describe()
        {
            DeviceService service = Service;
            var sb = new StringBuilder();
            sb.AppendLine(DeviceTexts.AboutHeader + ":");
            sb.AppendLine("  Tình trạng: " + DeviceTexts.AboutStatus(service.Status));
            sb.AppendLine("  " + DeviceTexts.MachineCodeLine(service.MachineCode));
            DeviceServerConfig config = service.Config;
            if (config.IsConnected)
            {
                if (service.Status.ProjectFolderAllowed)
                {
                    sb.AppendLine("  " + DeviceTexts.AboutProjectFolder); // chưa cấp thì không có dòng nào
                }

                sb.AppendLine("  Khoá công khai: " + config.PublicKey!.Fingerprint);
                sb.AppendLine("  Lần hỏi được máy chủ gần nhất: " + (service.LastCheckUtc.HasValue ? DeviceTexts.Local(service.LastCheckUtc.Value) : "chưa có"));
                if (service.LastFailure != DeviceCheckFailure.None)
                {
                    sb.AppendLine("  Lần hỏi hỏng gần nhất: " + (service.LastFailureUtc.HasValue ? DeviceTexts.Local(service.LastFailureUtc.Value) : "?")
                        + " (" + service.LastFailure + (string.IsNullOrEmpty(service.LastProblem) ? string.Empty : ", " + service.LastProblem) + ")");
                }

                sb.AppendLine("  Dữ liệu gửi cho chủ plugin lần gần nhất"
                    + (service.LastSentUtc.HasValue ? " (" + DeviceTexts.Local(service.LastSentUtc.Value) + ")" : string.Empty) + ":");
                sb.AppendLine("  " + (service.LastSentJson ?? "chưa gửi lần nào"));
            }
            else
            {
                sb.AppendLine("  Cấu hình máy chủ: " + config.Problem);
            }

            return sb.ToString().TrimEnd();
        }

        private static DeviceService Create()
        {
            DeviceServerConfig config = DeviceServerConfig.Default;
            string folder;
            try
            {
                folder = Folder;
            }
            catch (Exception)
            {
                folder = string.Empty;
            }

            string? code = null;
            if (config.IsConnected)
            {
                code = MachineIdentity.Resolve(ReadMachineGuid(), folder.Length > 0 ? folder : null);
            }

            string? running;
            lock (Sync)
            {
                running = _runningRevit;
            }

            var machine = new MachineInfo(code, SafeGet(() => Environment.MachineName), SafeGet(() => Environment.UserName),
                AddinVersion(), InstalledRevitVersions(), running);
            IDeviceStateStore store = folder.Length > 0 ? (IDeviceStateStore)new DeviceStateFile(SafetyServices.DataDirectory) : new MemoryDeviceStateStore();
            var options = new DeviceServiceOptions(config, store, new HttpDeviceTransport(), machine)
            {
                ClaudeCodeVersion = ClaudeVersionAsync,
                MaySendAutomatically = () => SafetyServices.DeviceDataStepAccepted,
                UninstallReportFolder = folder.Length > 0 ? folder : null,
            };

            DeviceService? service = null;
            if (config.IsConnected && code != null)
            {
                try
                {
                    // Skill Admin (phần D): chỉ add-in ghi %AppData%\AIchatREVIT\skills-admin\, theo danh sách có chữ ký của máy này.
                    var bridge = new AdminSkillBridge(new AdminSkillFolder(SkillLocations.ForCurrentUser(null).AdminDirectory), () => service?.AdminSkills);
                    options.AdminSkillStore = bridge;
                    _adminSkills = bridge;
                }
                catch (Exception)
                {
                    _adminSkills = null; // Không có thư mục dữ liệu: chạy như không có skill Admin.
                }
            }

            service = new DeviceService(options);
            return service;
        }

        /// <summary>Chỉ số phiên bản đã kiểm của Claude Code (Đ6); chưa mở khung chat thì không gửi.</summary>
        private static async Task<string?> ClaudeVersionAsync(CancellationToken cancellationToken)
        {
            IClaudeInstallationProvider? claude;
            lock (Sync)
            {
                claude = _claude;
            }

            if (claude == null)
            {
                return null;
            }

            ClaudeInstallation installation = await claude.GetAsync(false, cancellationToken).ConfigureAwait(false);
            return installation.Version.ToString();
        }

        /// <summary><c>HKLM\SOFTWARE\Microsoft\Cryptography\MachineGuid</c>, khung nhìn 64 bit (giao-thuc.md mục 6). Không cần admin.</summary>
        private static string? ReadMachineGuid()
        {
            try
            {
                using (RegistryKey root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey? key = root.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography", false))
                {
                    return key?.GetValue("MachineGuid") as string;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Các đời Revit có file AIchatREVIT.addin trong thư mục add-in của người dùng (cột Đời Revit).</summary>
        private static IEnumerable<string> InstalledRevitVersions()
        {
            var result = new List<string>();
            try
            {
                string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Autodesk", "Revit", "Addins");
                foreach (string year in new[] { "2024", "2025", "2026", "2027" })
                {
                    if (File.Exists(Path.Combine(root, year, "AIchatREVIT.addin")))
                    {
                        result.Add(year);
                    }
                }
            }
            catch (Exception)
            {
                // Không đọc được: không gửi cột này.
            }

            return result;
        }

        private static string AddinVersion()
        {
            var attribute = typeof(DeviceHost).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            return DeviceVersion.Clean(attribute?.InformationalVersion ?? typeof(DeviceHost).Assembly.GetName().Version?.ToString());
        }

        private static string SafeGet(Func<string> read)
        {
            try
            {
                return read() ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }
    }
}
