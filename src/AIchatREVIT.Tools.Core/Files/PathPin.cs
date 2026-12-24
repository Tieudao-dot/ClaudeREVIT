using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace AIchatREVIT.Tools.Core
{
    // TOÀN BỘ việc "giữ" file, thư mục trong lúc Revit làm nằm ở file này (nạp family, xuất PDF / DWG / IFC / Excel).
    // Muốn gỡ việc giữ (bản kế, nếu Revit không chịu): đổi ĐÚNG dòng "Holding = true" bên dưới thành false. Các bước kiểm
    // (lối tắt, vị trí thật, kiểm lại sau khi Revit làm, tạo Excel an toàn) vẫn còn; chỉ thôi khoá. Không có công tắc cho khách.

    /// <summary>Không giữ được, hay đường dẫn không an toàn. <see cref="Exception.Message"/> là lý do (tiếng Anh, không chứa đường dẫn).</summary>
    internal sealed class PinException : IOException
    {
        public PinException(string reason)
            : base(reason)
        {
        }
    }

    /// <summary>
    /// Kiểm đường dẫn rồi Revit mở theo đường dẫn là hai lúc khác nhau: giữa hai lúc đó file hay thư mục có thể bị tráo thành lối
    /// tắt. <see cref="PathPin"/> mở một tay cầm và GIỮ nó trong lúc Revit làm.
    /// <para>
    /// Windows: tay cầm xin quyền đọc dữ liệu (quyền "chỉ hỏi thông tin" không tham gia kiểm chia sẻ, giữ cũng như không) và không
    /// chia sẻ quyền xoá, nên mục đó không đổi tên / xoá / thay được. File chỉ chia sẻ ĐỌC (cấm cả ghi); thư mục chia sẻ đọc, ghi
    /// để còn tạo file bên trong. Thư mục cha được giữ từng chặng từ gốc.
    /// </para>
    /// <para>
    /// Linux (chỉ máy build và test): không có khoá như vậy; chỉ còn các bước kiểm (vị trí thật qua <c>/proc/self/fd</c>), nên
    /// KHÔNG bảo đảm gì trước việc tráo đúng lúc.
    /// </para>
    /// </summary>
    internal sealed class PathPin : IDisposable
    {
        /// <summary>Gỡ việc giữ: đổi dòng này (xem chú thích đầu file).</summary>
        private static readonly bool Holding = true;

        private const uint ReadData = 0x0001; // thư mục: FILE_LIST_DIRECTORY
        private const uint Traverse = 0x0020; // thư mục chỉ cho đi qua: cũng tính là "đọc" khi kiểm chia sẻ
        private const uint ReadAttributes = 0x0080;
        private const uint ShareRead = 1;
        private const uint ShareReadWrite = 3;
        private const uint OpenExisting = 3;
        private const uint BackupSemantics = 0x02000000;
        private const uint OpenReparsePoint = 0x00200000;
        private const int ErrorAccessDenied = 5;

        /// <summary>Hạn thử lại cả vòng (số kỹ thuật). Chạy trên luồng chính của Revit nên ngắn.</summary>
        internal const int RetryMilliseconds = 300;

        private readonly IDisposable? _handle;

        private PathPin(IDisposable? handle, string path, string realPath, bool isFile)
        {
            _handle = handle;
            FullPath = path;
            RealPath = realPath;
            IsFile = isFile;
        }

        private static bool Windows => Path.DirectorySeparatorChar == '\\';

        /// <summary>Đường dẫn như người gọi đưa.</summary>
        public string FullPath { get; }

        /// <summary>Vị trí thật của chính mục đang giữ.</summary>
        public string RealPath { get; }

        public bool IsFile { get; }

        /// <summary>Giữ thư mục gốc. Gốc có thể nằm sau lối tắt ở phía trên; bản thân gốc là lối tắt chỉ được khi <paramref name="checkLink"/> false.</summary>
        public static PathPin Root(string root, bool checkLink) => Open(root, null, false, checkLink);

        /// <summary>Giữ một mục con trực tiếp; không bao giờ là lối tắt, và vị trí thật phải đúng là con của thư mục đang giữ.</summary>
        public PathPin Child(string name, bool isFile) =>
            Open(Path.Combine(FullPath, name), Path.Combine(RealPath, name), isFile, checkLink: true);

        public void Dispose() => _handle?.Dispose();

        private static PathPin Open(string path, string? expectedReal, bool isFile, bool checkLink)
        {
            CheckLink(path, checkLink);
            IDisposable? handle = null;
            bool kept = false;
            try
            {
                string? real = Windows ? OpenWindows(path, isFile, checkLink, out handle) : OpenOther(path, isFile, out handle);

                // Kiểm SAU khi giữ: từ đây mục này không tráo được nữa (Windows).
                CheckLink(path, checkLink);
                if (isFile ? !File.Exists(path) : !Directory.Exists(path))
                {
                    throw new PinException("it is not there any more.");
                }

                if (real == null)
                {
                    throw new PinException("Windows cannot tell where it really is (some network or virtual drives).");
                }

                if (expectedReal != null && !Same(expectedReal, real))
                {
                    throw new PinException("its real location is not inside the allowed folder.");
                }

                kept = true;
                return new PathPin(handle, path, real, isFile);
            }
            catch (Exception ex) when (!(ex is PinException) && (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException || ex is System.Security.SecurityException))
            {
                throw new PinException("it cannot be opened (" + ex.GetType().Name + ").");
            }
            finally
            {
                if (!kept)
                {
                    handle?.Dispose();
                }
            }
        }

        private static void CheckLink(string path, bool check)
        {
            if (check && SafePaths.PassesThroughLink(path, path))
            {
                throw new PinException("it goes through a junction or symbolic link.");
            }
        }

        private static string? OpenWindows(string path, bool isFile, bool checkLink, out IDisposable handle)
        {
            // Mục không được là lối tắt thì mở CHÍNH mục đó (không đi theo), rồi hỏi trên tay cầm. Nếu đi theo, mục bị tráo thành lối
            // tắt đúng lúc mở rồi trả lại trước bước kiểm theo đường dẫn sẽ làm ta giữ đích bên ngoài mà tưởng là gốc (gốc không có
            // vị trí mong đợi để so).
            uint flags = checkLink ? BackupSemantics | OpenReparsePoint : BackupSemantics;
            uint share = isFile ? ShareRead : ShareReadWrite;
            uint access = Holding ? ReadData | ReadAttributes : ReadAttributes;
            SafeFileHandle opened = Native.CreateFile(Long(path), access, share, IntPtr.Zero, OpenExisting, flags, IntPtr.Zero);
            int error = opened.IsInvalid ? Marshal.GetLastWin32Error() : 0;
            if (error == ErrorAccessDenied && !isFile && Holding)
            {
                opened.Dispose();
                opened = Native.CreateFile(Long(path), Traverse | ReadAttributes, share, IntPtr.Zero, OpenExisting, flags, IntPtr.Zero);
                error = opened.IsInvalid ? Marshal.GetLastWin32Error() : 0;
            }

            handle = opened;
            if (opened.IsInvalid)
            {
                throw new PinException("it cannot be held (Windows error " + error.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + "): another program is writing, renaming or deleting it, or this Windows user may not read it.");
            }

            if (checkLink && (!Native.GetFileInformationByHandle(opened, out FileInformation info) || (info.Attributes & (uint)FileAttributes.ReparsePoint) != 0))
            {
                throw new PinException("it goes through a junction or symbolic link.");
            }

            return DiskPaths.Final(opened);
        }

        /// <summary>Linux, macOS: không khoá được; file thì giữ luồng đọc để hỏi vị trí thật, thư mục chỉ lần đường dẫn.</summary>
        private static string? OpenOther(string path, bool isFile, out IDisposable? handle)
        {
            if (!isFile)
            {
                handle = null;
                return DiskPaths.Resolve(Path.GetFullPath(path));
            }

            var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            handle = stream;
            return DiskPaths.OfHandle(stream);
        }

        internal static bool Same(string a, string b) =>
            string.Equals(a.TrimEnd('\\', '/'), b.TrimEnd('\\', '/'), Windows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

        private static string Long(string path) =>
            path.Length < 248 || path.StartsWith(@"\\?\", StringComparison.Ordinal) ? path
            : path.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + path.Substring(2)
            : @"\\?\" + path;

        /// <summary>
        /// Tạo file mới (<paramref name="mode"/> là <see cref="FileMode.CreateNew"/>) để add-in tự ghi: không đi theo lối tắt ở chính
        /// tên đó, và kiểm vị trí thật của file vừa tạo nằm ngay trong <paramref name="expectedFolder"/> TRƯỚC khi trả cho người ghi.
        /// </summary>
        internal static FileStream CreateNewInside(string path, FileMode mode, string expectedFolder)
        {
            FileStream stream = Windows ? CreateWindows(path) : new FileStream(path, mode, FileAccess.Write, FileShare.Read, 1);
            string? real = DiskPaths.OfHandle(stream);
            if (real == null || !Same(Path.Combine(expectedFolder, Path.GetFileName(path)), real))
            {
                // Trên Windows không tới được đây khi thư mục đang được giữ. Không xoá gì: file (rỗng) chưa được ghi byte nào.
                stream.Dispose();
                throw new PinException("the new file is not inside the export folder.");
            }

            return stream;
        }

        private static FileStream CreateWindows(string path)
        {
            const uint genericWrite = 0x40000000;
            const uint createNew = 1;
            const uint normalOpenReparsePoint = 0x80 | OpenReparsePoint;
            SafeFileHandle handle = Native.CreateFile(Long(path), genericWrite, ShareRead, IntPtr.Zero, createNew, normalOpenReparsePoint, IntPtr.Zero);
            if (handle.IsInvalid)
            {
                int error = Marshal.GetLastWin32Error();
                handle.Dispose();
                string message = "Could not create the file (Windows error " + error.ToString(System.Globalization.CultureInfo.InvariantCulture) + ").";
                if (error == ErrorAccessDenied)
                {
                    throw new UnauthorizedAccessException(message);
                }

                if (error == 3)
                {
                    throw new DirectoryNotFoundException(message);
                }

                throw new IOException(message);
            }

            return new FileStream(handle, FileAccess.Write, 1);
        }

        /// <summary>File do Revit vừa ghi: có phải lối tắt, hay có nhiều tên (hardlink) không. Chỉ Windows; không hỏi được thì coi là có.</summary>
        internal static bool IsLinkedFile(string path)
        {
            if (!Windows)
            {
                return false;
            }

            return !TryQuery(path, out FileInformation info) || (info.Attributes & (uint)FileAttributes.ReparsePoint) != 0 || info.Links > 1;
        }

        /// <summary>
        /// Mục đã có sẵn trong thư mục xuất có nhiều tên (hardlink) không: Revit ghi đè tên đó là ghi vào file ở chỗ khác. Không hỏi
        /// được (file đang chờ xoá…) thì không coi là có, để file tạm của trình xuất không chặn lần ghi kế. Chỉ Windows.
        /// </summary>
        internal static bool IsHardLinked(string path) => Windows && TryQuery(path, out FileInformation info) && info.Links > 1;

        private static bool TryQuery(string path, out FileInformation information)
        {
            using (SafeFileHandle handle = Native.CreateFile(Long(path), ReadAttributes, 7, IntPtr.Zero, OpenExisting, BackupSemantics | OpenReparsePoint, IntPtr.Zero))
            {
                information = default;
                return !handle.IsInvalid && Native.GetFileInformationByHandle(handle, out information);
            }
        }

        /// <summary>Tên file giữ chỗ của <see cref="Keeper"/> (<c>~</c> + 8 chữ số hex + <c>.tmp</c>): không phải file Revit xuất.</summary>
        internal static bool IsKeeperName(string name) =>
            name.Length == 13 && name[0] == '~' && name.EndsWith(".tmp", StringComparison.Ordinal) && name.Substring(1, 8).All(Uri.IsHexDigit);

        /// <summary>
        /// Một file rỗng tên ngẫu nhiên giữ mở trong thư mục đang giữ: thư mục rỗng có thể bị biến thành junction tại chỗ (chỉ cần
        /// quyền ghi thuộc tính, không bị chế độ chia sẻ cản), thư mục có file thì không. Tự mất khi đóng. Null: không cần (không giữ).
        /// </summary>
        internal static IDisposable? Keeper(string folder)
        {
            if (!Windows || !Holding)
            {
                return null;
            }

            string name = "~" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
            return new FileStream(Path.Combine(folder, name), FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        }

        /// <summary>
        /// <c>BY_HANDLE_FILE_INFORMATION</c> (52 byte). Ba mốc thời gian là <c>FILETIME</c> (hai DWORD, căn 4 byte) nên bắt buộc
        /// <c>Pack = 4</c>: để mặc định thì <c>long</c> bị đẩy xuống offset 8 và mọi trường sau lệch 4 byte.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        internal struct FileInformation
        {
            public uint Attributes;
            public long Created;
            public long Accessed;
            public long Written;
            public uint Volume;
            public uint SizeHigh;
            public uint SizeLow;
            public uint Links;
            public uint IndexHigh;
            public uint IndexLow;
        }

        private static class Native
        {
            [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            public static extern SafeFileHandle CreateFile(string fileName, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

            [DllImport("kernel32.dll", SetLastError = true)]
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            public static extern bool GetFileInformationByHandle(SafeFileHandle file, out FileInformation information);
        }
    }

    /// <summary>Giữ cả chuỗi từ gốc tới đích (gốc, từng thư mục, đích).</summary>
    internal sealed class PinChain : IDisposable
    {
        private readonly List<PathPin> _pins = new List<PathPin>();
        private readonly string _root;
        private readonly bool _checkRootLink;

        private PinChain(string root, bool checkRootLink)
        {
            _root = root;
            _checkRootLink = checkRootLink;
        }

        public PathPin Leaf => _pins[_pins.Count - 1];

        /// <summary>
        /// Đường dẫn đưa cho Revit. Bình thường là đường dẫn như add-in vẫn dùng. Phía trên gốc có lối tắt, hay ổ "subst" (các mục đó
        /// không được giữ, có thể bị đổi hướng) thì đưa vị trí thật. Ổ mạng gán chữ: giữ đường dẫn theo chữ ổ.
        /// </summary>
        public string PathForRevit
        {
            get
            {
                string original = Leaf.FullPath;
                string real = Leaf.RealPath;
                if (PathPin.Same(original, real))
                {
                    return original;
                }

                string? volume = Path.GetPathRoot(_root);
                bool linkAbove = !string.IsNullOrEmpty(volume) && SafePaths.PassesThroughLink(volume!, _root, includeRoot: false);
                bool substituted = !SafePaths.IsNetworkPath(real) && !string.Equals(Path.GetPathRoot(original), Path.GetPathRoot(real), StringComparison.OrdinalIgnoreCase);
                return linkAbove || substituted ? real : original;
            }
        }

        /// <summary>
        /// Giữ <paramref name="target"/> (đã qua <see cref="SafePaths.Problem"/>, nằm trong <paramref name="root"/>). Lần nào không
        /// được thì nhả hết, thử lại cả vòng trong <see cref="PathPin.RetryMilliseconds"/>, hết hạn ném <see cref="PinException"/>.
        /// </summary>
        public static PinChain Acquire(string root, string target, bool targetIsFile, bool checkRootLink = true, bool retry = true)
        {
            var clock = Stopwatch.StartNew();
            while (true)
            {
                var chain = new PinChain(root, checkRootLink);
                try
                {
                    chain.Walk(target, targetIsFile, create: false);
                    return chain;
                }
                catch (PinException)
                {
                    chain.Dispose();
                    if (!retry || clock.ElapsedMilliseconds >= PathPin.RetryMilliseconds)
                    {
                        throw;
                    }

                    Thread.Sleep(15);
                }
                catch
                {
                    chain.Dispose();
                    throw;
                }
            }
        }

        /// <summary>Tạo thư mục từng chặng, mỗi chặng tạo khi chặng trên đang được giữ. Không tạo gì xuyên qua lối tắt.</summary>
        public static void CreateFolders(string root, string folder)
        {
            Directory.CreateDirectory(root);
            using (var chain = new PinChain(root, checkRootLink: false))
            {
                chain.Walk(folder, false, create: true);
            }
        }

        /// <summary>Sau khi Revit làm xong: mọi chặng vẫn ở đúng chỗ, không chặng nào thành lối tắt.</summary>
        public bool Unchanged()
        {
            for (int i = 0; i < _pins.Count; i++)
            {
                PathPin pin = _pins[i];
                if ((i > 0 || _checkRootLink) && SafePaths.PassesThroughLink(pin.FullPath, pin.FullPath))
                {
                    return false;
                }

                string? real = DiskPaths.Resolve(Path.GetFullPath(pin.FullPath));
                if (real == null || !PathPin.Same(real, pin.RealPath))
                {
                    return false;
                }
            }

            return true;
        }

        public void Dispose()
        {
            for (int i = _pins.Count - 1; i >= 0; i--)
            {
                _pins[i].Dispose();
            }

            _pins.Clear();
        }

        /// <summary>
        /// Đường dẫn đầy đủ viết cùng một kiểu dù đích đã có hay chưa. <see cref="Path.GetFullPath(string)"/> đổi tên ngắn 8.3
        /// (<c>THUMUC~1</c>) thành tên dài cho đường dẫn đã có, nhưng trên .NET Framework 4.8 có lúc để nguyên khi phần cuối chưa
        /// có: gốc thành tên dài, đích còn tên ngắn, so chữ thì đích "nằm ngoài" gốc. Nên chuẩn hoá phần đã có riêng rồi nối
        /// phần chưa có.
        /// </summary>
        internal static string Normalize(string path) =>
            Normalize(path, p => Directory.Exists(p) || File.Exists(p), Path.GetFullPath);

        /// <summary>Phần tính thuần (test truyền sẵn hai cách viết).</summary>
        internal static string Normalize(string path, Func<string, bool> exists, Func<string, string> fullPath)
        {
            string full = fullPath(path);
            var missing = new Stack<string>();
            string current = full;
            while (!exists(current))
            {
                string? parent = Path.GetDirectoryName(current);
                if (string.IsNullOrEmpty(parent) || parent!.Length >= current.Length)
                {
                    return full;
                }

                missing.Push(Path.GetFileName(current));
                current = parent;
            }

            string result = fullPath(current);
            while (missing.Count > 0)
            {
                result = Path.Combine(result, missing.Pop());
            }

            return result;
        }

        private void Walk(string target, bool targetIsFile, bool create)
        {
            string root = Normalize(_root);
            string full = Normalize(target);
            if (!SafePaths.IsInside(root, full))
            {
                throw new PinException("it is outside the allowed folder.");
            }

            string[] parts = full.Length <= root.Length
                ? new string[0]
                : full.Substring(root.Length).Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
            _pins.Add(PathPin.Root(root, _checkRootLink));
            for (int i = 0; i < parts.Length; i++)
            {
                if (create)
                {
                    string next = Path.Combine(Leaf.FullPath, parts[i]);
                    if (!Directory.Exists(next))
                    {
                        Directory.CreateDirectory(next);
                    }
                }

                _pins.Add(Leaf.Child(parts[i], targetIsFile && i == parts.Length - 1));
            }
        }
    }

    /// <summary>
    /// Giữ thư mục của một lần xuất trong lúc Revit (hay add-in) ghi file vào đó, và kiểm trước / sau mỗi lần ghi. Lấy bằng
    /// <see cref="ExportFolder.Hold"/>.
    /// </summary>
    internal sealed class ExportHold : IDisposable
    {
        [ThreadStatic]
        private static ExportHold? _current;

        private readonly ExportHold? _previous;
        private readonly PinChain _chain;
        private readonly IDisposable? _keeper;
        private volatile bool _disposed;

        private ExportHold(PinChain chain, IDisposable? keeper)
        {
            _chain = chain;
            _keeper = keeper;
            _previous = Active;
            _current = this;
        }

        /// <summary>
        /// Lần giữ đang có hiệu lực trên luồng này. Nhả ở luồng khác thì ô nhớ của luồng đã giữ không được xoá: lần giữ đã nhả
        /// coi như không có (người gọi sẽ giữ lại thư mục).
        /// </summary>
        private static ExportHold? Active => _current != null && !_current._disposed ? _current : null;

        /// <summary>Thư mục đưa cho Revit.</summary>
        public string RevitFolder => _chain.PathForRevit;

        public static ExportHold Acquire(string baseFolder, string folder)
        {
            PinChain chain = PinChain.Acquire(baseFolder, folder, targetIsFile: false, checkRootLink: false);
            try
            {
                return new ExportHold(chain, PathPin.Keeper(chain.Leaf.RealPath));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                chain.Dispose();
                throw new PinException("a file cannot be created in it (" + ex.GetType().Name + ").");
            }
            catch
            {
                chain.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Tạo file để add-in tự ghi trong <paramref name="path"/>: đang giữ đúng thư mục đó thì so với thư mục đang giữ, không thì
        /// giữ thư mục cha ngay lúc này.
        /// </summary>
        public static FileStream CreateNewFile(string path, FileMode mode)
        {
            string folder = PinChain.Normalize(Path.GetDirectoryName(Path.GetFullPath(path))!);
            ExportHold? current = Active;
            if (current != null && PathPin.Same(current._chain.Leaf.FullPath, folder))
            {
                return PathPin.CreateNewInside(path, mode, current._chain.Leaf.RealPath);
            }

            if (!Directory.Exists(folder))
            {
                // Không mở theo đường dẫn khi chưa giữ được thư mục (thư mục có thể vừa được tạo thành lối tắt).
                throw new DirectoryNotFoundException("The export folder does not exist.");
            }

            using (PinChain chain = PinChain.Acquire(folder, folder, targetIsFile: false, checkRootLink: false))
            {
                return PathPin.CreateNewInside(path, mode, chain.Leaf.RealPath);
            }
        }

        /// <summary>Ngay trước khi ghi: thư mục còn nguyên, không có lối tắt ai đặt sẵn trong đó.</summary>
        public void CheckBeforeWrite()
        {
            Check();
            foreach (string entry in Directory.EnumerateFileSystemEntries(_chain.Leaf.FullPath))
            {
                if (SafePaths.PassesThroughLink(entry, entry)
                    || (!PathPin.IsKeeperName(Path.GetFileName(entry)) && File.Exists(entry) && PathPin.IsHardLinked(entry)))
                {
                    throw new ToolException(ExportErrors.UnsafeExportPath("a link appeared in the export folder."));
                }
            }
        }

        /// <summary>Ngay sau khi ghi: thư mục còn nguyên, mỗi file mới là file thật, một tên, nằm trong thư mục đang giữ.</summary>
        public void CheckWritten(IEnumerable<string> files)
        {
            Check();
            foreach (string file in files)
            {
                string? real = DiskPaths.Resolve(file);
                if (real == null || !SafePaths.IsInside(_chain.Leaf.RealPath, real) || PathPin.IsLinkedFile(file))
                {
                    throw new ToolException(M2Errors.OutsideFolder(Path.GetFileName(file)));
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _current = _previous;
            _keeper?.Dispose();
            _chain.Dispose();
        }

        private void Check()
        {
            if (!_chain.Unchanged())
            {
                throw new ToolException(ExportErrors.UnsafeExportPath("the export folder was moved or replaced during the export."));
            }
        }
    }
}
