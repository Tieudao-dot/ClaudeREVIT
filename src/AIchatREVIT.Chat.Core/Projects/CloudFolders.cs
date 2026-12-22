using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Nhận thư mục / file của OneDrive hay ổ đồng bộ đám mây tương tự: add-in không hỗ trợ (chủ dự án chốt 22/12/2026). Hai dấu
    /// hiệu: nằm trong thư mục mà biến môi trường OneDrive hay danh sách đồng bộ của Windows (<see cref="SystemSyncRoots"/>) chỉ
    /// tới, hoặc chính nó / thư mục cha mang cờ reparse hay thuộc tính file đám mây của Windows.
    /// </summary>
    public sealed class CloudFolders
    {
        /// <summary>Kết quả xét vị trí thật của một đường dẫn.</summary>
        internal enum Place
        {
            Ok,

            /// <summary>Vị trí thật thuộc ổ đồng bộ đám mây.</summary>
            Cloud,

            /// <summary>Không lần ra được vị trí thật: không nhận.</summary>
            Unresolved,
        }

        private static readonly string[] Variables = { "OneDrive", "OneDriveCommercial", "OneDriveConsumer" };

        // Thuộc tính file của Windows (winnt.h) mà System.IO.FileAttributes không đặt tên.
        private const int RecallOnOpen = 0x40000;
        private const int Pinned = 0x80000;
        private const int Unpinned = 0x100000;
        private const int RecallOnDataAccess = 0x400000;

        private readonly Func<string, string?> _environment;
        private readonly Func<FileSystemInfo, bool> _marked;
        private readonly Func<IEnumerable<string>> _syncRoots;
        private readonly Func<string, string?> _realPath;

        /// <summary>
        /// Nguồn danh sách đồng bộ của máy. Lõi không đọc registry; add-in cắm <c>WindowsSyncRoots.Read</c> (project
        /// AIchatREVIT.Chat) lúc khởi động.
        /// </summary>
        public static Func<IEnumerable<string>>? SystemSyncRoots { get; set; }

        /// <param name="environment">Nguồn biến môi trường; null là của tiến trình.</param>
        /// <param name="marked">Mục có cờ / thuộc tính đám mây không; null là hỏi Windows.</param>
        /// <param name="syncRoots">Các thư mục đang đồng bộ theo Windows; null là <see cref="SystemSyncRoots"/>.</param>
        /// <param name="realPath">Đường dẫn thật (qua mọi lối tắt), null nếu không lần ra được; tham số null là hỏi hệ điều hành.</param>
        public CloudFolders(
            Func<string, string?>? environment = null,
            Func<FileSystemInfo, bool>? marked = null,
            Func<IEnumerable<string>>? syncRoots = null,
            Func<string, string?>? realPath = null)
        {
            _realPath = realPath ?? RealPaths.Resolve;
            _syncRoots = syncRoots ?? (() => SystemSyncRoots?.Invoke() ?? Enumerable.Empty<string>());
            _environment = environment ?? Environment.GetEnvironmentVariable;
            _marked = marked ?? HasCloudMark;
        }

        /// <summary>Thuộc tính và mã reparse (0 nếu không có) có phải của file đám mây không.</summary>
        internal static bool IsCloudMark(FileAttributes attributes, uint reparseTag)
        {
            if (((int)attributes & (RecallOnOpen | Pinned | Unpinned | RecallOnDataAccess)) != 0)
            {
                return true;
            }

            // IO_REPARSE_TAG_CLOUD_0..F (0x9000x01A) và IO_REPARSE_TAG_ONEDRIVE.
            return (attributes & FileAttributes.ReparsePoint) != 0 && ((reparseTag & 0xFFFF0FFF) == 0x9000001A || reparseTag == 0x80000021);
        }

        /// <summary>Đường dẫn thật, null nếu không lần ra được.</summary>
        internal string? RealPath(string fullPath)
        {
            string? real = _realPath(fullPath);
            return real == null ? null : FolderAccess.Normalize(real);
        }

        /// <summary>
        /// Lần ra vị trí thật của thư mục dự án <paramref name="root"/> rồi xét đồng bộ trên vị trí đó (chủ dự án chốt 22/12/2026).
        /// <paramref name="relative"/>: mục bên trong (đã kiểm không đi qua lối tắt). Chạm đĩa: gọi trên luồng có hạn chờ.
        /// </summary>
        internal Place Locate(string root, string relative, out string realRoot)
        {
            realRoot = RealPath(root) ?? string.Empty;
            if (realRoot.Length == 0)
            {
                return Place.Unresolved;
            }

            string full = relative.Length == 0 ? realRoot : Path.Combine(realRoot, relative);
            return IsCloud(full, RealRoots()) ? Place.Cloud : Place.Ok;
        }

        /// <summary>
        /// Phép kiểm cho các mục bên trong một thư mục (danh sách đồng bộ đọc một lần cho cả lượt): có dấu đám mây, hoặc là thư
        /// mục gốc của một nơi đồng bộ nằm bên trong (xét cả theo đường đã chọn và theo vị trí thật).
        /// </summary>
        internal Func<FileSystemInfo, bool> EntryCheck(string root, string realRoot)
        {
            List<string> roots = RealRoots();
            return entry => _marked(entry)
                || (entry is DirectoryInfo && (IsUnder(roots, entry.FullName)
                    || IsUnder(roots, Path.Combine(realRoot, entry.FullName.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar)))));
        }

        /// <summary>Thư mục gốc đồng bộ, thêm vị trí thật của gốc nào đi qua lối tắt.</summary>
        private List<string> RealRoots()
        {
            List<string> chosen = Roots(keepCase: true);
            var roots = new List<string>(chosen.Select(r => r.ToUpperInvariant()));
            roots.AddRange(chosen.Select(RealPath).Where(r => r != null).Select(r => r!.ToUpperInvariant()));
            return roots;
        }

        /// <summary>Đường dẫn đầy đủ này (hay một thư mục cha) thuộc ổ đồng bộ. Mục chưa có trên đĩa thì chỉ xét phần đã có.</summary>
        internal bool IsCloud(string fullPath) => IsCloud(fullPath, Roots());

        private bool IsCloud(string fullPath, List<string> roots)
        {
            if (IsUnder(roots, fullPath))
            {
                return true;
            }

            try
            {
                for (string? current = fullPath; !string.IsNullOrEmpty(current); current = Path.GetDirectoryName(current))
                {
                    FileSystemInfo entry = Directory.Exists(current) ? new DirectoryInfo(current) : (FileSystemInfo)new FileInfo(current!);
                    if (entry.Exists && _marked(entry))
                    {
                        return true;
                    }
                }
            }
            catch (Exception ex) when (FolderAccess.IsDiskError(ex))
            {
                // Không xem được thuộc tính: bước mở thư mục sau đó sẽ báo lỗi.
            }

            return false;
        }

        /// <summary>Thư mục gốc đồng bộ đã chuẩn hoá, chữ hoa. Nguồn lỗi thì bỏ nguồn đó, không ném lỗi.</summary>
        private List<string> Roots(bool keepCase = false)
        {
            var values = new List<string?>(Variables.Select(v => _environment(v)));
            try
            {
                values.AddRange(_syncRoots());
            }
            catch (Exception)
            {
                // Không đọc được danh sách đồng bộ: còn biến môi trường và thuộc tính file.
            }

            var roots = new List<string>();
            foreach (string? value in values)
            {
                string? root = string.IsNullOrWhiteSpace(value) ? null : FolderAccess.Normalize(value!.Trim());
                if (root != null)
                {
                    // Không phân biệt hoa thường ở mọi nơi: thà từ chối nhầm còn hơn lọt.
                    roots.Add(keepCase ? root : root.ToUpperInvariant());
                }
            }

            return roots;
        }

        private static bool IsUnder(List<string> roots, string fullPath)
        {
            string upper = fullPath.ToUpperInvariant();
            return roots.Any(root => SafePaths.IsInside(root, upper));
        }

        private static bool HasCloudMark(FileSystemInfo entry)
        {
            FileAttributes attributes = entry.Attributes;
            uint tag = 0;
            if ((attributes & FileAttributes.ReparsePoint) != 0 && Path.DirectorySeparatorChar == '\\')
            {
                // Mã reparse phân biệt file đám mây với symlink / junction: chỉ FindFirstFile trả về mà không mở mục đó.
                IntPtr handle = NativeMethods.FindFirstFile(entry.FullName, out NativeMethods.FindData data);
                if (handle != new IntPtr(-1))
                {
                    NativeMethods.FindClose(handle);
                    tag = data.Reserved0;
                }
            }

            return IsCloudMark(attributes, tag);
        }

        private static class NativeMethods
        {
            [DllImport("kernel32.dll", EntryPoint = "FindFirstFileW", CharSet = CharSet.Unicode, SetLastError = true)]
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            public static extern IntPtr FindFirstFile(string fileName, out FindData data);

            [DllImport("kernel32.dll", SetLastError = true)]
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            public static extern bool FindClose(IntPtr handle);

            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
            public struct FindData
            {
                public uint Attributes;
                public long CreationTime;
                public long LastAccessTime;
                public long LastWriteTime;
                public uint SizeHigh;
                public uint SizeLow;
                public uint Reserved0;
                public uint Reserved1;

                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
                public string FileName;

                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
                public string AlternateFileName;
            }
        }
    }
}
