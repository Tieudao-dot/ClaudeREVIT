using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using AIchatREVIT.Json;

namespace AIchatREVIT.Mcp
{
    /// <summary>
    /// File cấu hình MCP cho Claude Code (<c>--mcp-config &lt;file&gt;</c>), một file riêng cho mỗi cửa sổ Revit:
    /// <c>%LocalAppData%\AIchatREVIT\mcp\mcp-&lt;mã tiến trình&gt;-&lt;ngẫu nhiên&gt;.json</c>. Hai Revit chạy cùng lúc có hai server
    /// (hai cổng, hai mã) và hai file, không giẫm lên nhau.
    /// <para>
    /// Nội dung (trang MCP của Claude Code, đọc 09/12/2026):
    /// <c>{"mcpServers":{"aichatrevit":{"type":"http","url":"http://127.0.0.1:&lt;cổng&gt;/mcp","headers":{"Authorization":"Bearer &lt;mã&gt;"},"timeout":&lt;ms&gt;,"alwaysLoad":true}}}</c>.
    /// File chứa mã Bearer: thư mục <c>%LocalAppData%</c> chỉ người dùng Windows đó đọc được; file bị xoá khi Revit đóng;
    /// file sót lại của Revit đã tắt (sập) được dọn ở lần khởi động sau. Mã vô dụng khi Revit đã tắt (server không còn).
    /// </para>
    /// </summary>
    public sealed class McpClientConfigFile : IDisposable
    {
        public const string FolderName = "mcp";
        public const string FilePrefix = "mcp-";

        private McpClientConfigFile(string path, string? onDemandPath = null)
        {
            Path = path;
            OnDemandPath = onDemandPath;
        }

        public string Path { get; }

        /// <summary>
        /// File cấu hình cho chế độ "nạp lệnh theo nhu cầu" (thử nghiệm, bước 0 của đợt nâng cấp lệnh vẽ): cùng server, cùng mã
        /// Bearer, URL thêm <see cref="McpServerDefaults.OnDemandQuery"/> và không có <c>alwaysLoad</c> ở cấp server (cờ đó ép nạp hết
        /// lệnh). Null khi không ghi file này. Mặc định Claude Code vẫn dùng <see cref="Path"/>.
        /// </summary>
        public string? OnDemandPath { get; }

        /// <summary>Nội dung JSON của file (dùng cho test; đừng ghi ra nhật ký vì có mã).</summary>
        public static string BuildJson(string url, McpToken token, TimeSpan toolTimeout) => BuildJson(url, token, toolTimeout, false);

        /// <summary>
        /// <paramref name="onDemand"/> = false: như từ trước (<c>alwaysLoad: true</c> ở cấp server, nạp hết). true: bỏ khoá đó để
        /// Claude Code chỉ nạp sẵn lệnh nào tự đánh dấu <c>_meta["anthropic/alwaysLoad"]</c>, còn lại tìm khi cần (tài liệu MCP của
        /// Claude Code, đọc 11/12/2026).
        /// </summary>
        public static string BuildJson(string url, McpToken token, TimeSpan toolTimeout, bool onDemand)
        {
            JsonValue server = JsonValue.NewObject()
                .Add("type", "http")
                .Add("url", url)
                .Add("headers", JsonValue.NewObject().Add("Authorization", "Bearer " + token.Value))
                .Add("timeout", (long)toolTimeout.TotalMilliseconds);
            if (!onDemand)
            {
                server.Add("alwaysLoad", true);
            }

            return JsonValue.NewObject()
                .Add("mcpServers", JsonValue.NewObject().Add(McpServerDefaults.ServerName, server))
                .ToJson();
        }

        /// <summary>
        /// Ghi file mới trong <c>&lt;dataDirectory&gt;\mcp\</c> (ghi file tạm rồi đổi tên, không bao giờ ghi đè file khác), sau khi
        /// dọn file của các Revit đã tắt.
        /// </summary>
        public static McpClientConfigFile Write(string dataDirectory, string url, McpToken token, TimeSpan toolTimeout) =>
            Write(dataDirectory, url, null, token, toolTimeout);

        /// <summary>
        /// Như trên, kèm file thứ hai cho chế độ nạp theo nhu cầu khi <paramref name="onDemandUrl"/> khác null. File thứ hai chỉ phục vụ
        /// tính năng thử nghiệm: ghi nó thất bại (đĩa đầy, bị khoá, phần mềm diệt vi-rút…) thì <see cref="OnDemandPath"/> là null (khách
        /// nạp hết như khi công tắc tắt) và MCP vẫn chạy bình thường bằng file thứ nhất (lỗi nhẹ để lại từ bước test LV1-0).
        /// </summary>
        public static McpClientConfigFile Write(string dataDirectory, string url, string? onDemandUrl, McpToken token, TimeSpan toolTimeout) =>
            Write(dataDirectory, url, onDemandUrl, token, toolTimeout, WriteAtomically);

        /// <summary>Như trên; <paramref name="writeFile"/> (đường dẫn, nội dung) cho test dựng lỗi ghi file.</summary>
        internal static McpClientConfigFile Write(string dataDirectory, string url, string? onDemandUrl, McpToken token, TimeSpan toolTimeout, Action<string, string> writeFile)
        {
            string folder = System.IO.Path.Combine(dataDirectory, FolderName);
            Directory.CreateDirectory(folder);
            CleanupStale(folder);

            int pid = Process.GetCurrentProcess().Id;
            string stem = FilePrefix + pid.ToString(CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            string path = System.IO.Path.Combine(folder, stem + ".json");
            writeFile(path, BuildJson(url, token, toolTimeout, false));
            string? onDemandPath = null;
            if (onDemandUrl != null)
            {
                string candidate = System.IO.Path.Combine(folder, stem + "-ondemand.json");
                try
                {
                    writeFile(candidate, BuildJson(onDemandUrl, token, toolTimeout, true));
                    onDemandPath = candidate;
                }
                catch (Exception)
                {
                    // Không có file thứ hai thì coi như nạp hết (OnDemandPath = null); dọn mọi mảnh còn sót, không ném lỗi.
                    TryDelete(candidate);
                    TryDelete(candidate + ".tmp");
                }
            }

            return new McpClientConfigFile(path, onDemandPath);
        }

        private static void TryDelete(string file)
        {
            try
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
            catch (Exception)
            {
                // Bỏ qua: lần khởi động sau dọn.
            }
        }

        private static void WriteAtomically(string path, string content)
        {
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, content, new UTF8Encoding(false));
            File.Move(temporary, path);
        }

        /// <summary>Xoá file (Revit đóng). Lỗi xoá bỏ qua: lần khởi động sau dọn.</summary>
        public void Dispose()
        {
            foreach (string? file in new[] { Path, OnDemandPath })
            {
                try
                {
                    if (file != null && File.Exists(file))
                    {
                        File.Delete(file);
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // Bỏ qua.
                }
            }
        }

        /// <summary>
        /// Xoá file của tiến trình không còn chạy (Revit sập, máy tắt ngang). File của Revit khác đang chạy (cùng tên tiến trình
        /// với tiến trình này) thì giữ.
        /// </summary>
        internal static void CleanupStale(string folder)
        {
            string self;
            try
            {
                self = Process.GetCurrentProcess().ProcessName;
            }
            catch (Exception)
            {
                return;
            }

            string[] files;
            try
            {
                files = Directory.GetFiles(folder, FilePrefix + "*");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return;
            }

            foreach (string file in files)
            {
                string name = System.IO.Path.GetFileName(file);
                string[] parts = name.Substring(FilePrefix.Length).Split('-');
                if (parts.Length < 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int pid))
                {
                    continue;
                }

                if (IsAlive(pid, self))
                {
                    continue;
                }

                try
                {
                    File.Delete(file);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // Bỏ qua.
                }
            }
        }

        private static bool IsAlive(int pid, string processName)
        {
            try
            {
                using (Process process = Process.GetProcessById(pid))
                {
                    return !process.HasExited && string.Equals(process.ProcessName, processName, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
