using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using AIchatREVIT.Chat.Tables;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Projects
{
    public enum ProjectFileKind
    {
        Other,
        Word,
        Excel,
        Csv,
        Text,
        Pdf,

        /// <summary>DWG, DXF.</summary>
        Cad,

        /// <summary>.rvt, .rfa: đọc bằng cách mở ngầm một bản sao trong chính Revit đang chạy.</summary>
        Revit,
    }

    public enum ScanStatus
    {
        Ok,

        /// <summary>Không thấy thư mục, không có quyền, hoặc ổ mạng lỗi.</summary>
        Unavailable,

        /// <summary>Thư mục dự án là lối tắt.</summary>
        IsLink,

        TimedOut,

        /// <summary>Thư mục trong OneDrive / ổ đồng bộ đám mây: không hỗ trợ.</summary>
        CloudSynced,

        /// <summary>Không lần ra được vị trí thật của thư mục.</summary>
        Unresolved,
    }

    public enum SkipReason
    {
        /// <summary>Lối tắt (symlink, junction, hay mục reparse khác): không đi theo.</summary>
        Link,

        AccessDenied,

        /// <summary>Sâu quá <see cref="ProjectLimits.MaxFolderDepth"/> tầng.</summary>
        TooDeep,

        /// <summary>Mục của OneDrive / ổ đồng bộ đám mây.</summary>
        CloudSynced,
    }

    public sealed class SkippedEntry
    {
        internal SkippedEntry(string path, SkipReason reason)
        {
            Path = path;
            Reason = reason;
        }

        public string Path { get; }

        public SkipReason Reason { get; }
    }

    public sealed class ProjectFile
    {
        internal ProjectFile(int number, string relativePath, ProjectFileKind kind, long size, DateTime modifiedUtc, ReadReason unreadable)
        {
            Number = number;
            RelativePath = relativePath;
            Kind = kind;
            Size = size;
            ModifiedUtc = modifiedUtc;
            Unreadable = unreadable;
        }

        /// <summary>Số thứ tự trong lần liệt kê này, từ 1. Trợ lý chỉ chọn file bằng số này.</summary>
        public int Number { get; }

        internal string RelativePath { get; }

        /// <summary>Đường dẫn tương đối để hiện: bỏ ký tự điều khiển và ký tự vô hình, dùng "/".</summary>
        public string DisplayPath => ProjectScanner.Display(RelativePath.Replace('\\', '/'));

        public string Name => ProjectScanner.Display(Path.GetFileName(RelativePath));

        public ProjectFileKind Kind { get; }

        public long Size { get; }

        public DateTime ModifiedUtc { get; }

        /// <summary>Vì sao bản này không đọc được nội dung; <see cref="ReadReason.None"/> là đọc được.</summary>
        public ReadReason Unreadable { get; internal set; }

        /// <summary>File Revit đã xem nhanh (<see cref="ProjectDocumentReader.QuickLook"/>); null là chưa xem.</summary>
        public RevitFileHeader? Revit { get; internal set; }

        /// <summary>File .rfa (khi <see cref="Kind"/> là Revit).</summary>
        public bool IsFamily => RelativePath.EndsWith(".rfa", StringComparison.OrdinalIgnoreCase);

        public bool CanRead => Unreadable == ReadReason.None;
    }

    /// <summary>Kết quả một lần liệt kê.</summary>
    public sealed class ProjectListing
    {
        internal ProjectListing(string root, ScanStatus status)
        {
            Root = root;
            Status = status;
        }

        public string Id { get; } = Guid.NewGuid().ToString("N");

        public string Root { get; }

        public ScanStatus Status { get; }

        public IReadOnlyList<ProjectFile> Files => FileList;

        public IReadOnlyList<SkippedEntry> Skipped => SkippedList;

        public int SkippedCount { get; internal set; }

        /// <summary>Còn file sau <see cref="ProjectLimits.MaxListedFiles"/>.</summary>
        public bool TooManyFiles { get; internal set; }

        public bool TooDeep { get; internal set; }

        public bool AccessDenied { get; internal set; }

        public bool HasCloudEntries { get; internal set; }

        /// <summary>Số bản sao lưu Revit (<c>tên.0001.rvt</c>) không đưa vào danh sách.</summary>
        public int RevitBackups { get; internal set; }

        /// <summary>False thì phải báo "chưa liệt kê hết".</summary>
        public bool Complete => Status == ScanStatus.Ok && !TooManyFiles && !TooDeep && !AccessDenied && !HasCloudEntries;

        internal List<ProjectFile> FileList { get; } = new List<ProjectFile>();

        internal List<SkippedEntry> SkippedList { get; } = new List<SkippedEntry>();

        public ProjectFile? File(int number) => number >= 1 && number <= FileList.Count ? FileList[number - 1] : null;

        internal void Skip(string path, SkipReason reason)
        {
            SkippedCount++;
            if (SkippedList.Count < ProjectLimits.MaxSkippedKept)
            {
                SkippedList.Add(new SkippedEntry(ProjectScanner.Display(path.Replace('\\', '/')), reason));
            }
        }
    }

    /// <summary>Liệt kê file trong thư mục dự án. Chỉ đọc; gọi trên luồng nền.</summary>
    public static class ProjectScanner
    {
        /// <summary>Liệt kê với hạn chờ đã duyệt (<see cref="ProjectLimits.ListTimeout"/>).</summary>
        public static ProjectListing Scan(string folder, bool pdfAvailable, CancellationToken token) =>
            Scan(folder, pdfAvailable, ProjectLimits.ListTimeout, token);

        /// <param name="folder">Thư mục dự án.</param>
        /// <param name="pdfAvailable">Có bộ đọc PDF (TM2) hay không.</param>
        /// <param name="timeout">Hạn chờ cả lần liệt kê.</param>
        /// <param name="token">Huỷ: ném <see cref="OperationCanceledException"/>.</param>
        public static ProjectListing Scan(
            string folder, bool pdfAvailable, TimeSpan timeout, CancellationToken token, CloudFolders? cloud = null, bool cadAvailable = false, bool revitAvailable = false)
        {
            CloudFolders clouds = cloud ?? new CloudFolders();
            string? root = FolderAccess.Normalize(folder);
            if (root == null)
            {
                return new ProjectListing(folder ?? string.Empty, ScanStatus.Unavailable);
            }

            try
            {
                return FolderAccess.Run(cancel => Walk(root, pdfAvailable, cadAvailable, revitAvailable, clouds, cancel), timeout, token);
            }
            catch (TimeoutException)
            {
                return new ProjectListing(root, ScanStatus.TimedOut);
            }
            catch (Exception ex) when (FolderAccess.IsDiskError(ex))
            {
                return new ProjectListing(root, ScanStatus.Unavailable);
            }
        }

        public static ProjectFileKind KindOf(string name)
        {
            switch (Path.GetExtension(name).ToLowerInvariant())
            {
                case ".docx": return ProjectFileKind.Word;
                case ".xlsx": return ProjectFileKind.Excel;
                case ".csv":
                case ".tsv": return ProjectFileKind.Csv;
                case ".txt":
                case ".md": return ProjectFileKind.Text;
                case ".pdf": return ProjectFileKind.Pdf;
                case ".dwg":
                case ".dxf": return ProjectFileKind.Cad;
                case ".rvt":
                case ".rfa": return ProjectFileKind.Revit;
                default: return ProjectFileKind.Other;
            }
        }

        /// <summary>
        /// Bản sao lưu Revit tự tạo: <c>tên.0001.rvt</c>, <c>tên.0012.rfa</c> (bốn chữ số, bắt đầu bằng 0, nên tên kết thúc bằng
        /// năm như <c>Nhà A.2024.rvt</c> không bị coi nhầm). Chỉ bỏ khi file gốc <c>tên.rvt</c> nằm cùng thư mục: Revit luôn để
        /// hai file cạnh nhau, còn một mình <c>tên.0001.rvt</c> (nhận riêng từ người khác) có thể là file duy nhất khách có.
        /// </summary>
        internal static bool IsRevitBackup(string name, ICollection<string> sameFolder)
        {
            Match match = RevitBackupName.Match(name);
            return match.Success && sameFolder.Contains(name.Substring(0, match.Index) + "." + match.Groups[1].Value);
        }

        private static readonly Regex RevitBackupName = new Regex(@"\.0[0-9]{3}\.(rvt|rfa)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        /// <summary>
        /// Tên để hiện. NTFS cho tên file chứa nửa cặp surrogate lẻ, mà chuẩn hoá NFC ném lỗi với chuỗi như vậy: thay bằng
        /// U+FFFD trước.
        /// </summary>
        internal static string Display(string name) => TableBuilder.Clean(HasLoneSurrogate(name) ? ReplaceLoneSurrogates(name) : name);

        internal static bool HasLoneSurrogate(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsSurrogate(text[i]))
                {
                    if (!char.IsSurrogatePair(text, i))
                    {
                        return true;
                    }

                    i++;
                }
            }

            return false;
        }

        private static string ReplaceLoneSurrogates(string text)
        {
            char[] chars = text.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (char.IsSurrogate(chars[i]))
                {
                    if (char.IsSurrogatePair(text, i))
                    {
                        i++;
                    }
                    else
                    {
                        chars[i] = '\uFFFD';
                    }
                }
            }

            return new string(chars);
        }

        internal static long MaxBytes(ProjectFileKind kind, string? name = null) => kind == ProjectFileKind.Pdf ? ProjectLimits.MaxPdfBytes
            : kind == ProjectFileKind.Cad ? CadLimits.MaxBytes
            : kind == ProjectFileKind.Revit ? (name != null && name.EndsWith(".rfa", StringComparison.OrdinalIgnoreCase) ? ToolLimits.MaxRevitFamilyBytes : ToolLimits.MaxRevitProjectBytes)
            : ProjectLimits.MaxDocumentBytes;

        /// <summary>
        /// Tên Windows không mở đúng được (tên thiết bị, có ':', kết thúc bằng chấm hay dấu cách, ký tự điều khiển): mở tên đó có
        /// thể ra file khác.
        /// </summary>
        internal static bool IsUnsafeName(string name) =>
            name.IndexOf(':') >= 0 || name.IndexOf('\\') >= 0 || name.Any(char.IsControl) || SafePaths.IsReservedDeviceName(name)
            || name.EndsWith(".", StringComparison.Ordinal) || name.EndsWith(" ", StringComparison.Ordinal);

        private static ProjectListing Walk(string root, bool pdfAvailable, bool cadAvailable, bool revitAvailable, CloudFolders cloud, CancellationToken token)
        {
            if (cloud.IsCloud(root))
            {
                return new ProjectListing(root, ScanStatus.CloudSynced);
            }

            var top = new DirectoryInfo(root);
            if (!top.Exists)
            {
                return new ProjectListing(root, ScanStatus.Unavailable);
            }

            if (FolderAccess.IsLink(top))
            {
                return new ProjectListing(root, ScanStatus.IsLink);
            }

            CloudFolders.Place place = cloud.Locate(root, string.Empty, out string realRoot);
            if (place != CloudFolders.Place.Ok)
            {
                return new ProjectListing(root, place == CloudFolders.Place.Cloud ? ScanStatus.CloudSynced : ScanStatus.Unresolved);
            }

            var listing = new ProjectListing(root, ScanStatus.Ok);
            Func<FileSystemInfo, bool> isCloud = cloud.EntryCheck(root, realRoot);

            // Theo chiều sâu, file của một thư mục trước, tên theo thứ tự: số thứ tự không phụ thuộc thứ tự của hệ thống file.
            var stack = new Stack<(DirectoryInfo Directory, string Relative, int Depth)>();
            stack.Push((top, string.Empty, 0));
            while (stack.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                (DirectoryInfo directory, string relative, int depth) = stack.Pop();
                var entries = new List<FileSystemInfo>();
                try
                {
                    if (depth > 0)
                    {
                        directory.Refresh();

                        // Mục vừa bị xoá trả thuộc tính -1 (mọi cờ bật): không xét cờ, để bước liệt kê bên dưới báo không mở được.
                        if (directory.Exists && isCloud(directory))
                        {
                            listing.HasCloudEntries = true;
                            listing.Skip(relative, SkipReason.CloudSynced);
                            continue;
                        }

                        if (directory.Exists && FolderAccess.IsLink(directory))
                        {
                            listing.Skip(relative, SkipReason.Link);
                            continue;
                        }
                    }

                    foreach (FileSystemInfo entry in directory.EnumerateFileSystemInfos())
                    {
                        token.ThrowIfCancellationRequested();
                        entries.Add(entry);
                    }
                }
                catch (Exception ex) when (depth > 0 && (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is ArgumentException))
                {
                    listing.AccessDenied = true;
                    listing.Skip(relative, SkipReason.AccessDenied);
                    continue;
                }

                entries.Sort((a, b) =>
                {
                    int order = StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
                    return order != 0 ? order : StringComparer.Ordinal.Compare(a.Name, b.Name);
                });

                var folders = new List<(DirectoryInfo, string, int)>();
                var fileNames = new HashSet<string>(entries.OfType<FileInfo>().Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
                foreach (FileSystemInfo entry in entries)
                {
                    string path = relative.Length == 0 ? entry.Name : relative + Path.DirectorySeparatorChar + entry.Name;
                    bool isDirectory = entry is DirectoryInfo;

                    // Thư mục con add-in ghi quy tắc vào: không phải tài liệu của khách.
                    if (depth == 0 && isDirectory && string.Equals(entry.Name, ProjectRuleStore.FolderName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    // File tạm của Office khi đang mở tài liệu: không phải tài liệu, không đếm, không báo.
                    if (!isDirectory && entry.Name.StartsWith("~$", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    // Trước "lối tắt": mục của ổ đồng bộ cũng là reparse point.
                    if (isCloud(entry))
                    {
                        listing.HasCloudEntries = true;
                        listing.Skip(path, SkipReason.CloudSynced);
                        continue;
                    }

                    if (FolderAccess.IsLink(entry))
                    {
                        listing.Skip(path, SkipReason.Link);
                        continue;
                    }

                    if (entry is DirectoryInfo sub)
                    {
                        if (depth >= ProjectLimits.MaxFolderDepth)
                        {
                            listing.TooDeep = true;
                            listing.Skip(path, SkipReason.TooDeep);
                        }
                        else if (IsUnsafeName(sub.Name))
                        {
                            listing.AccessDenied = true;
                            listing.Skip(path, SkipReason.AccessDenied);
                        }
                        else
                        {
                            folders.Add((sub, path, depth + 1));
                        }

                        continue;
                    }

                    // Không phải tài liệu của khách: không chiếm chỗ trong danh sách hay suất mở file Revit, chỉ đếm.
                    if (IsRevitBackup(entry.Name, fileNames))
                    {
                        listing.RevitBackups++;
                        continue;
                    }

                    if (listing.FileList.Count >= ProjectLimits.MaxListedFiles)
                    {
                        listing.TooManyFiles = true;
                        return listing;
                    }

                    var file = (FileInfo)entry;
                    ProjectFileKind kind = KindOf(file.Name);
                    long size;
                    DateTime modified;
                    try
                    {
                        size = file.Length;
                        modified = file.LastWriteTimeUtc;
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        listing.AccessDenied = true;
                        listing.Skip(path, SkipReason.AccessDenied);
                        continue;
                    }

                    ReadReason unreadable = IsUnsafeName(file.Name) ? ReadReason.UnsafeName
                        : kind == ProjectFileKind.Other ? ReadReason.UnsupportedType
                        : size > MaxBytes(kind, file.Name) ? ReadReason.TooLarge
                        : kind == ProjectFileKind.Pdf && !pdfAvailable ? ReadReason.PdfNotAvailable
                        : kind == ProjectFileKind.Cad && !cadAvailable ? ReadReason.CadNotAvailable
                        : kind == ProjectFileKind.Revit && !revitAvailable ? ReadReason.RevitNotAvailable
                        : ReadReason.None;
                    listing.FileList.Add(new ProjectFile(listing.FileList.Count + 1, path, kind, size, modified, unreadable));
                }

                for (int i = folders.Count - 1; i >= 0; i--)
                {
                    stack.Push(folders[i]);
                }
            }

            return listing;
        }
    }
}
