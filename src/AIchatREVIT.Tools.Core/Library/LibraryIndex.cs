using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Một file family tìm thấy trong thư viện.</summary>
    public sealed class LibraryHit
    {
        public LibraryHit(string library, string relativePath, string fullPath, long sizeBytes, bool hasTypeCatalog)
        {
            Library = library;
            RelativePath = relativePath;
            FullPath = fullPath;
            SizeBytes = sizeBytes;
            HasTypeCatalog = hasTypeCatalog;
        }

        public string Library { get; }

        /// <summary>Đường dẫn tương đối trong thư viện, dấu phân cách <c>/</c>.</summary>
        public string RelativePath { get; }

        public string FullPath { get; }

        public long SizeBytes { get; }

        /// <summary>Có file danh mục loại (type catalog, <c>&lt;tên&gt;.txt</c>) cạnh file family.</summary>
        public bool HasTypeCatalog { get; }
    }

    /// <summary>Kết quả một lần tìm.</summary>
    public sealed class LibrarySearch
    {
        public List<LibraryHit> Hits { get; } = new List<LibraryHit>();

        /// <summary>Thư viện bị bỏ qua kèm lý do (tiếng Anh).</summary>
        public List<KeyValuePair<string, string>> Skipped { get; } = new List<KeyValuePair<string, string>>();

        /// <summary>Số file đã xem qua.</summary>
        public int Scanned { get; set; }

        /// <summary>Dừng vì đủ <see cref="ToolLimits.MaxLibraryFilesScanned"/> file: có thể còn family chưa tìm tới.</summary>
        public bool StoppedEarly { get; set; }

        /// <summary>Có thư mục sâu hơn <see cref="ToolLimits.MaxLibrarySearchDepth"/> tầng không được quét.</summary>
        public bool TooDeep { get; set; }
    }

    /// <summary>
    /// Đợt nâng cấp 2, bước M5: tìm file family (<c>.rfa</c>) trong các thư mục thư viện Revit khai trên máy. Thuần .NET (chạy được
    /// trong test với thư mục tạm), nhưng lệnh gọi nó trên luồng chính như mọi lệnh. Luật:
    /// <list type="bullet">
    /// <item>chỉ thư mục trên ổ của máy: thư viện là đường mạng (<c>\\server\…</c>) thì bỏ qua và báo;</item>
    /// <item>không đi qua lối tắt (junction, symbolic link): thư viện là lối tắt thì bỏ qua; thư mục con hay file là lối tắt thì không
    /// vào, không trả;</item>
    /// <item>sâu tối đa <see cref="ToolLimits.MaxLibrarySearchDepth"/> tầng thư mục con, xem tối đa
    /// <see cref="ToolLimits.MaxLibraryFilesScanned"/> file rồi dừng (báo "chưa tìm hết");</item>
    /// <item>chỉ file đuôi <c>.rfa</c>, bỏ bản sao lưu của Revit (<c>Tên.0001.rfa</c>);</item>
    /// <item>thứ tự cố định (theo thư viện, rồi đường dẫn) để phân trang ổn định.</item>
    /// </list>
    /// </summary>
    public static class LibraryIndex
    {
        public const string FamilyExtension = ".rfa";

        private static readonly Regex Backup = new Regex(@"\.\d{4}\.rfa\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static LibrarySearch Search(IEnumerable<LibraryRoot> roots, string nameContains, string? folderContains) =>
            Search(roots, nameContains, folderContains, ToolLimits.MaxLibraryFilesScanned);

        /// <summary>Như trên, với trần số file riêng (test dùng trần nhỏ để khỏi dựng hàng chục nghìn file).</summary>
        internal static LibrarySearch Search(IEnumerable<LibraryRoot> roots, string nameContains, string? folderContains, int maxFilesScanned)
        {
            var search = new LibrarySearch();
            string name = (nameContains ?? string.Empty).Trim();
            string? folder = string.IsNullOrWhiteSpace(folderContains) ? null : folderContains!.Trim();
            foreach (LibraryRoot root in roots ?? Enumerable.Empty<LibraryRoot>())
            {
                string? problem = RootProblem(root, out string fullRoot);
                if (problem != null)
                {
                    search.Skipped.Add(new KeyValuePair<string, string>(root.Name, problem));
                    continue;
                }

                // Giữ từng thư mục trong lúc liệt kê (Files/PathPin.cs): thư mục bị tráo lối tắt không làm lộ tên file ngoài thư viện.
                PinChain held;
                try
                {
                    held = PinChain.Acquire(fullRoot, fullRoot, targetIsFile: false);
                }
                catch (PinException ex)
                {
                    search.Skipped.Add(new KeyValuePair<string, string>(root.Name, "the folder could not be opened safely: " + ex.Message));
                    continue;
                }

                using (held)
                {
                    if (!Scan(search, root.Name, fullRoot, held.Leaf, held.PathForRevit, 0, name, folder, maxFilesScanned))
                    {
                        search.StoppedEarly = true;
                        break;
                    }
                }
            }

            return search;
        }

        /// <summary>Lý do không dùng được một thư viện (tiếng Anh), hoặc null; <paramref name="fullRoot"/>: đường dẫn đã chuẩn hoá.</summary>
        public static string? RootProblem(LibraryRoot root, out string fullRoot)
        {
            fullRoot = string.Empty;
            string path = root?.Path ?? string.Empty;
            if (string.IsNullOrWhiteSpace(path) || path.Any(char.IsControl))
            {
                return "no folder is set.";
            }

            if (SafePaths.IsNetworkPath(path))
            {
                return "it is a network folder; only folders on this computer are searched.";
            }

            try
            {
                string full = Path.GetFullPath(path);
                fullRoot = full.Length > 3 ? full.TrimEnd('\\', '/') : full; // gốc ổ ("C:\", "/") giữ nguyên
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException || ex is IOException || ex is System.Security.SecurityException)
            {
                return "the folder path is not valid.";
            }

            if (SafePaths.IsNetworkPath(fullRoot))
            {
                return "it is a network folder; only folders on this computer are searched.";
            }

            if (!Directory.Exists(fullRoot))
            {
                return "the folder does not exist on this computer.";
            }

            if (IsMappedNetworkDrive(fullRoot))
            {
                return "it is on a mapped network drive; only folders on this computer are searched.";
            }

            if (SafePaths.PassesThroughLink(fullRoot, fullRoot, includeRoot: true))
            {
                return "the folder is a junction or symbolic link.";
            }

            return null;
        }

        /// <summary>Ổ đĩa ánh xạ từ máy khác (vd Z: trỏ tới \\server\share): không phải thư mục trên máy này. Không đọc được loại ổ thì coi là ổ máy.</summary>
        private static bool IsMappedNetworkDrive(string fullRoot)
        {
            try
            {
                string? driveRoot = Path.GetPathRoot(fullRoot);
                return !string.IsNullOrEmpty(driveRoot) && new DriveInfo(driveRoot).DriveType == DriveType.Network;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                return false;
            }
        }

        /// <summary>Đường dẫn tương đối dạng thống nhất: dấu <c>/</c>, bỏ dấu phân cách đầu / cuối và khoảng trắng hai đầu.</summary>
        public static string NormalizeRelative(string? relativePath) =>
            (relativePath ?? string.Empty).Trim().Replace('\\', '/').Trim('/');

        /// <summary>File family (không phải bản sao lưu <c>.0001.rfa</c>).</summary>
        public static bool IsFamilyFile(string fileName) =>
            fileName.EndsWith(FamilyExtension, StringComparison.OrdinalIgnoreCase) && !Backup.IsMatch(fileName);

        /// <summary>Tên family Revit đặt khi nạp: tên file bỏ đuôi.</summary>
        public static string FamilyNameOf(string path) => Path.GetFileNameWithoutExtension(path) ?? string.Empty;

        /// <summary>Có file danh mục loại (<c>&lt;tên&gt;.txt</c>) cạnh file family.</summary>
        public static bool HasTypeCatalog(string familyFullPath)
        {
            try
            {
                string catalog = Path.ChangeExtension(familyFullPath, ".txt");
                return File.Exists(catalog);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is NotSupportedException)
            {
                return false;
            }
        }

        /// <returns>false nếu đã đủ số file được xem (dừng hẳn).</returns>
        private static bool Scan(LibrarySearch search, string library, string root, PathPin pin, string listing, int depth, string name, string? folderFilter, int maxFiles)
        {
            string folder = pin.FullPath;
            List<string> files;
            List<string> subfolders;
            try
            {
                files = Directory.EnumerateFiles(listing).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
                subfolders = Directory.EnumerateDirectories(listing).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is ArgumentException)
            {
                return true; // thư mục không đọc được: bỏ qua, tìm tiếp chỗ khác
            }

            // Thư mục RỖNG đang giữ vẫn biến thành junction tại chỗ được: thành lối tắt trong lúc liệt kê thì bỏ kết quả.
            if (IsLink(listing))
            {
                return true;
            }

            string relativeFolder = Relative(root, folder);
            bool folderMatches = folderFilter == null || relativeFolder.IndexOf(folderFilter, StringComparison.OrdinalIgnoreCase) >= 0;
            foreach (string file in files)
            {
                if (search.Scanned >= maxFiles)
                {
                    return false;
                }

                search.Scanned++;
                string fileName = Path.GetFileName(file);
                if (!folderMatches || !IsFamilyFile(fileName)
                    || FamilyNameOf(fileName).IndexOf(name, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                FileInfo info;
                try
                {
                    info = new FileInfo(Path.Combine(listing, fileName));
                    if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        continue;
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
                {
                    continue;
                }

                string shown = Path.Combine(folder, fileName);
                search.Hits.Add(new LibraryHit(library, Relative(root, shown), shown, info.Length, HasTypeCatalog(shown)));
            }

            foreach (string sub in subfolders)
            {
                string subName = Path.GetFileName(sub);
                if (IsLink(Path.Combine(listing, subName)))
                {
                    continue;
                }

                if (depth + 1 > ToolLimits.MaxLibrarySearchDepth)
                {
                    search.TooDeep = true;
                    continue;
                }

                PathPin held;
                try
                {
                    held = pin.Child(subName, isFile: false);
                }
                catch (PinException)
                {
                    continue; // vừa thành lối tắt, hay không giữ được: bỏ qua như thư mục không đọc được
                }

                using (held)
                {
                    if (!Scan(search, library, root, held, Path.Combine(listing, subName), depth + 1, name, folderFilter, maxFiles))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static bool IsLink(string path)
        {
            try
            {
                return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is ArgumentException)
            {
                return true; // không đọc được thuộc tính: coi như lối tắt (an toàn hơn)
            }
        }

        private static string Relative(string root, string path) =>
            path.Length <= root.Length ? string.Empty : NormalizeRelative(path.Substring(root.Length));
    }
}
