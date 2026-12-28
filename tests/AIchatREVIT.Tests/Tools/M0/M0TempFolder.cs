using System;
using System.IO;
using System.Runtime.InteropServices;

namespace AIchatREVIT.Tests.Tools.M0
{
    /// <summary>Đợt nâng cấp 2 (M0): thư mục tạm ngẫu nhiên cho test đường dẫn (không dùng Documents thật), xoá khi xong.</summary>
    internal sealed class M0TempFolder : IDisposable
    {
        public M0TempFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "AIchatREVIT-tests", "m0-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public string Sub(params string[] parts)
        {
            string full = Path;
            foreach (string part in parts)
            {
                full = System.IO.Path.Combine(full, part);
            }

            return full;
        }

        public void Dispose()
        {
            try
            {
                DeleteTree(Path);
            }
            catch (IOException)
            {
                // Thư mục tạm: không xoá được thì thôi.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        /// <summary>
        /// Tạo lối tắt thư mục <paramref name="link"/> trỏ tới <paramref name="target"/>: symbolic link (Linux, macOS, Windows có quyền),
        /// không được thì junction bằng <c>mklink /J</c> (Windows, không cần quyền quản trị; net48 luôn dùng cách này).
        /// </summary>
        public static bool TryDirectoryLink(string link, string target)
        {
#if NET6_0_OR_GREATER
            try
            {
                Directory.CreateSymbolicLink(link, target);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Windows không có quyền tạo symlink: thử junction bên dưới.
            }
#endif
            return Junction(link, target) && Directory.Exists(link);
        }

        private static bool Junction(string link, string target)
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return false;
            }

            var start = new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + target + "\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using (System.Diagnostics.Process process = System.Diagnostics.Process.Start(start)!)
            {
                process.StandardOutput.ReadToEnd();
                process.StandardError.ReadToEnd();
                return process.WaitForExit(30000) && process.ExitCode == 0;
            }
        }

        /// <summary>Xoá cây thư mục, KHÔNG đi theo lối tắt (xoá lối tắt, giữ nguyên đích).</summary>
        internal static void DeleteTree(string path)
        {
            if (!Directory.Exists(path))
            {
                return;
            }

            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            {
                Directory.Delete(path, recursive: false);
                return;
            }

            foreach (string dir in Directory.GetDirectories(path))
            {
                DeleteTree(dir);
            }

            foreach (string file in Directory.GetFiles(path))
            {
                // Lối tắt file: xoá chính nó, không đổi thuộc tính (Linux đổi quyền sẽ đi xuyên sang đích).
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0)
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }

                File.Delete(file);
            }

            Directory.Delete(path, recursive: false);
        }
    }
}
