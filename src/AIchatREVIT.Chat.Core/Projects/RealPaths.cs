using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Vị trí thật của một đường dẫn: đi qua hết lối tắt (junction, symlink), ổ ánh xạ, ổ "subst". Chỉ hỏi, không đọc nội dung,
    /// không ghi. Có thể treo khi ổ mạng rớt: chỉ gọi trên luồng có hạn chờ (<see cref="FolderAccess.Run{T}"/>).
    /// </summary>
    internal static class RealPaths
    {
        private const int MaxLinks = 40;

        /// <summary>Đường dẫn thật, hoặc null nếu không lần ra được (mục không có, không có quyền, hệ thống file không trả lời).</summary>
        public static string? Resolve(string fullPath)
        {
            try
            {
                return Path.DirectorySeparatorChar == '\\' ? Windows(fullPath) : Other(fullPath);
            }
            catch (Exception ex) when (FolderAccess.IsDiskError(ex) || ex is TargetInvocationException)
            {
                return null;
            }
        }

        /// <summary>Đổi dạng <c>\\?\…</c> mà Windows trả về thành đường dẫn thường; dạng khác (ổ không có chữ cái…) thì null.</summary>
        internal static string? FromFinalPath(string final)
        {
            const string unc = @"\\?\UNC\";
            const string prefix = @"\\?\";
            if (final.StartsWith(unc, StringComparison.OrdinalIgnoreCase))
            {
                return @"\\" + final.Substring(unc.Length);
            }

            if (!final.StartsWith(prefix, StringComparison.Ordinal))
            {
                return null;
            }

            string path = final.Substring(prefix.Length);
            return path.Length >= 3 && char.IsLetter(path[0]) && path[1] == ':' && path[2] == '\\' ? path : null;
        }

        /// <summary>Thêm <c>\\?\</c> cho đường dẫn dài, để Windows mở được trên mọi nền.</summary>
        private static string Long(string path) =>
            path.Length < 248 ? path
            : path.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + path.Substring(2)
            : @"\\?\" + path;

        private static string? Windows(string fullPath)
        {
            // Quyền truy cập 0: chỉ lấy thông tin. BACKUP_SEMANTICS để mở được thư mục; không có OPEN_REPARSE_POINT nên đi theo lối tắt.
            using (SafeFileHandle handle = NativeMethods.CreateFile(Long(fullPath), 0, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero))
            {
                if (handle.IsInvalid)
                {
                    return null;
                }

                // Tên đã chuẩn hoá (0) hỏng trên vài ổ mạng khi thư mục cha không cho xem; tên lúc mở (8) vẫn đã đi qua lối tắt.
                return Final(handle, 0) ?? Final(handle, 8);
            }
        }

        private static string? Final(SafeFileHandle handle, uint flags)
        {
            var buffer = new StringBuilder(512);
            uint length = NativeMethods.GetFinalPathNameByHandle(handle, buffer, (uint)buffer.Capacity, flags);
            if (length >= buffer.Capacity && length < 70000)
            {
                buffer = new StringBuilder((int)length + 1);
                length = NativeMethods.GetFinalPathNameByHandle(handle, buffer, (uint)buffer.Capacity, flags);
            }

            return length == 0 || length >= buffer.Capacity ? null : FromFinalPath(buffer.ToString());
        }

        /// <summary>
        /// Ngoài Windows (chỉ để test trên máy build): đi từng đoạn, theo lối tắt. <c>LinkTarget</c> có từ .NET 6, lõi là
        /// netstandard2.0 nên lấy qua phản chiếu.
        /// </summary>
        private static string? Other(string fullPath)
        {
            PropertyInfo? target = typeof(FileSystemInfo).GetProperty("LinkTarget");
            string path = fullPath;
            for (int links = 0; links <= MaxLinks; links++)
            {
                string current = Path.GetPathRoot(path)!;
                string[] parts = path.Substring(current.Length).Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                bool followed = false;
                for (int i = 0; i < parts.Length && !followed; i++)
                {
                    string next = Path.Combine(current, parts[i]);
                    FileSystemInfo entry = Directory.Exists(next) ? new DirectoryInfo(next) : (FileSystemInfo)new FileInfo(next);
                    if (target?.GetValue(entry) is string link)
                    {
                        path = Path.GetFullPath(Path.Combine(current, link));
                        for (int rest = i + 1; rest < parts.Length; rest++)
                        {
                            path = Path.Combine(path, parts[rest]);
                        }

                        followed = true;
                    }
                    else if (!entry.Exists)
                    {
                        return null;
                    }

                    current = next;
                }

                if (!followed)
                {
                    return path;
                }
            }

            return null;
        }

        private static class NativeMethods
        {
            [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            public static extern SafeFileHandle CreateFile(string fileName, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

            [DllImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", CharSet = CharSet.Unicode, SetLastError = true)]
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            public static extern uint GetFinalPathNameByHandle(SafeFileHandle file, StringBuilder path, uint length, uint flags);
        }
    }
}
