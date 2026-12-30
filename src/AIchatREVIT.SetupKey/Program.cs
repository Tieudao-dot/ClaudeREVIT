using System;
using System.IO;
using System.Threading;
using AIchatREVIT.Device;

namespace AIchatREVIT.SetupKey
{
    /// <summary>
    /// Bộ cài chạy chương trình này ở thư mục tạm rồi đọc file kết quả (<see cref="SetupKeyCommand"/>). Lỗi gì cũng chỉ thoát mã 1,
    /// không ghi kết quả: bộ cài coi là không kiểm được và không cài. Không in gì, không ghi nhật ký.
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            try
            {
                using (new Timer(_ => Environment.Exit(1), null, DeviceLimits.SetupKeyWatchdog, Timeout.InfiniteTimeSpan))
                using (var transport = new HttpDeviceTransport())
                {
                    bool done = SetupKeyCommand.RunAsync(args, (version, revits) =>
                    {
                        DeviceServerConfig config = DeviceServerConfig.Default;
                        string data = DataDirectory();
                        // Bản chưa nối thì không đụng tới thư mục của khách (kể cả file mã máy dự phòng).
                        string? code = config.IsConnected
                            ? MachineIdentity.Resolve(WindowsMachineGuid.Read(), Path.Combine(data, DeviceStateFile.FolderName))
                            : null;
                        var machine = new MachineInfo(code, Environment.MachineName, Environment.UserName, version, revits, null);
                        return new SetupKeyFlow(new SetupKeyOptions(config, transport, machine, data));
                    }).GetAwaiter().GetResult();
                    return done ? 0 : 1;
                }
            }
            catch (Exception)
            {
                return 1;
            }
        }

        /// <summary>Cùng chỗ với add-in (ClaudeWorkspace.ForCurrentUser).</summary>
        private static string DataDirectory()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(localAppData))
            {
                localAppData = Path.GetTempPath();
            }

            return Path.Combine(localAppData, "AIchatREVIT");
        }
    }
}
