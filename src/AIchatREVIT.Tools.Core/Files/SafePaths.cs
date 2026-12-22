using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2 (M0): kiểm một đường dẫn trước khi add-in ghi (thư mục xuất, M2) hay đọc file (thư viện family, M5). Đường
    /// dẫn hợp lệ khi: nằm trong thư mục gốc (so theo từng thư mục, không so chuỗi đầu: <c>C:\Xuat2</c> không nằm trong
    /// <c>C:\Xuat</c>); không có chặng <c>..</c> (hay chặng chỉ toàn dấu chấm); không phải đường mạng hay đường thiết bị
    /// (<c>\\server\…</c>, <c>\\?\…</c>, <c>//…</c>); không có chặng là tên thiết bị Windows (<c>CON</c>, <c>NUL</c>, <c>COM1</c>…),
    /// chặng có dấu <c>:</c> (luồng dữ liệu phụ của NTFS), chặng kết thúc bằng dấu chấm / khoảng trắng; không đi qua lối tắt
    /// (junction, symbolic link: thuộc tính <see cref="FileAttributes.ReparsePoint"/>) ở bất kỳ chặng nào đã có trên đĩa. Viết lại
    /// trong <c>Tools.Core</c> theo cùng cách <c>SkillFileStore.PassesThroughLink</c> (không tham chiếu <c>AIchatREVIT.Skills</c>).
    /// Thuần .NET, chạy được trong test.
    /// </summary>
    public static class SafePaths
    {
        private static readonly char[] Separators = { '\\', '/' };

        private static readonly HashSet<string> DeviceNames = new HashSet<string>(
            new[] { "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$", "CLOCK$" }
                .Concat(Enumerable.Range(0, 10).Select(i => "COM" + i))
                .Concat(Enumerable.Range(0, 10).Select(i => "LPT" + i))

                // Bước test M0: Windows coi cả chữ số mũ ¹ ² ³ (ISO 8859-1) là chữ số của COM# / LPT# (tài liệu "Naming Files, Paths,
                // and Namespaces" của Microsoft): "COM¹" cũng là thiết bị.
                .Concat(new[] { "¹", "²", "³" }.SelectMany(d => new[] { "COM" + d, "LPT" + d })),
            StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Lý do (tiếng Anh, một câu) khiến <paramref name="candidate"/> không an toàn, hoặc null nếu an toàn; khi an toàn,
        /// <paramref name="fullPath"/> là đường dẫn đầy đủ đã chuẩn hoá.
        /// </summary>
        /// <param name="root">Thư mục gốc được phép (đường dẫn tuyệt đối).</param>
        /// <param name="candidate">Đường dẫn tương đối trong gốc, hoặc tuyệt đối (phải nằm trong gốc).</param>
        /// <param name="checkRootForLink">
        /// Kiểm cả chính thư mục gốc có phải lối tắt không (mặc định có). Thư mục xuất kiểm từ thư mục con của Documents trở xuống:
        /// Documents của người dùng tự đặt thế nào là việc của họ.
        /// </param>
        public static string? Problem(string root, string candidate, out string fullPath, bool checkRootForLink = true)
        {
            fullPath = string.Empty;
            if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(candidate))
            {
                return "the path is empty.";
            }

            if (root.Any(char.IsControl) || candidate.Any(char.IsControl))
            {
                return "the path contains control characters.";
            }

            if (IsNetworkPath(root) || IsNetworkPath(candidate))
            {
                return "the path is a network or device path.";
            }

            if (HasParentSegment(candidate))
            {
                return "the path contains \"..\".";
            }

            // Kiểm chữ gốc của đường dẫn tương đối TRƯỚC khi chuẩn hoá: GetFullPath trên Windows lặng lẽ bỏ dấu chấm / khoảng trắng
            // cuối chặng và đổi "CON" thành "\\.\CON", nên chỉ kiểm sau chuẩn hoá thì cùng một tên cho kết quả khác nhau giữa các máy.
            if (!Path.IsPathRooted(candidate))
            {
                string? rawProblem = SegmentProblem(candidate.Split(Separators, StringSplitOptions.RemoveEmptyEntries));
                if (rawProblem != null)
                {
                    return rawProblem;
                }
            }

            string fullRoot;
            string full;
            try
            {
                fullRoot = TrimSeparators(Path.GetFullPath(root));
                full = Path.GetFullPath(Path.IsPathRooted(candidate) ? candidate : Path.Combine(fullRoot, candidate));
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException || ex is IOException || ex is System.Security.SecurityException)
            {
                return "the path is not valid.";
            }

            if (!IsInside(fullRoot, full))
            {
                return "the path is outside the allowed folder.";
            }

            string? segmentProblem = SegmentProblem(RelativeSegments(fullRoot, full));
            if (segmentProblem != null)
            {
                return segmentProblem;
            }

            if (PassesThroughLink(fullRoot, full, checkRootForLink))
            {
                return "the path goes through a junction or symbolic link.";
            }

            fullPath = full;
            return null;
        }

        /// <summary>
        /// <paramref name="fullPath"/> là chính <paramref name="root"/> hoặc nằm trong nó (so theo thư mục, không theo chuỗi đầu).
        /// Windows không phân biệt hoa thường; Linux / macOS (máy build, test) có.
        /// </summary>
        public static bool IsInside(string root, string fullPath)
        {
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(fullPath))
            {
                return false;
            }

            StringComparison comparison = Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            string r = TrimSeparators(root);
            string f = TrimSeparators(fullPath);
            if (string.Equals(r, f, comparison))
            {
                return true;
            }

            if (!f.StartsWith(r, comparison) || f.Length <= r.Length)
            {
                return false;
            }

            // Gốc là gốc ổ ("C:\", "/") thì đã kết thúc bằng dấu phân cách.
            return Separators.Contains(r[r.Length - 1]) || Separators.Contains(f[r.Length]);
        }

        /// <summary>Đường mạng (<c>\\server\share</c>, <c>//server</c>) hay đường thiết bị (<c>\\?\</c>, <c>\\.\</c>).</summary>
        public static bool IsNetworkPath(string path)
        {
            string p = (path ?? string.Empty).TrimStart();
            return p.Length >= 2 && Separators.Contains(p[0]) && Separators.Contains(p[1]);
        }

        /// <summary>Có chặng <c>..</c> (hay chặng chỉ toàn dấu chấm và khoảng trắng, dài từ hai ký tự: Windows bỏ dấu chấm cuối).</summary>
        public static bool HasParentSegment(string path) =>
            (path ?? string.Empty).Split(Separators).Any(s => s.Trim().Length >= 2 && s.Trim().All(c => c == '.'));

        /// <summary>Tên thiết bị Windows (<c>CON</c>, <c>CON.txt</c>, <c>com1</c>…): mở file tên này là mở thiết bị, không phải file.</summary>
        public static bool IsReservedDeviceName(string name)
        {
            string trimmed = (name ?? string.Empty).Trim();
            int dot = trimmed.IndexOf('.');
            string stem = (dot >= 0 ? trimmed.Substring(0, dot) : trimmed).TrimEnd(' ');
            return DeviceNames.Contains(stem);
        }

        /// <summary>
        /// Từ <paramref name="fullPath"/> đi lên tới <paramref name="root"/>, có chặng nào ĐÃ CÓ trên đĩa là lối tắt (junction,
        /// symbolic link) không; <paramref name="includeRoot"/>: kiểm cả gốc. Không đọc được thuộc tính thì coi như có (an toàn hơn).
        /// Kiểm chữ đường dẫn không đủ: đích thật của lối tắt nằm chỗ khác.
        /// </summary>
        public static bool PassesThroughLink(string root, string fullPath, bool includeRoot = true)
        {
            try
            {
                string fullRoot = TrimSeparators(Path.GetFullPath(root));
                string current = TrimSeparators(Path.GetFullPath(fullPath));
                if (!IsInside(fullRoot, current))
                {
                    return true;
                }

                while (true)
                {
                    bool atRoot = current.Length <= fullRoot.Length;
                    if ((!atRoot || includeRoot) && IsLink(current))
                    {
                        return true;
                    }

                    if (atRoot)
                    {
                        return false;
                    }

                    string? parent = Path.GetDirectoryName(current);
                    if (parent == null || parent.Length >= current.Length)
                    {
                        return false;
                    }

                    current = TrimSeparators(parent);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException || ex is System.Security.SecurityException)
            {
                return true;
            }
        }

        private static string? SegmentProblem(IEnumerable<string> segments)
        {
            foreach (string segment in segments)
            {
                if (segment.IndexOf(':') >= 0)
                {
                    return "a folder or file name contains ':'.";
                }

                if (IsReservedDeviceName(segment))
                {
                    return "a folder or file name is a reserved Windows device name.";
                }

                if (segment.EndsWith(".", StringComparison.Ordinal) || segment.EndsWith(" ", StringComparison.Ordinal))
                {
                    return "a folder or file name ends with a dot or a space.";
                }
            }

            return null;
        }

        private static bool IsLink(string path)
        {
            if (!File.Exists(path) && !Directory.Exists(path))
            {
                return false;
            }

            try
            {
                return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                // Vừa bị đổi tên giữa hai lời gọi (chương trình khác đang thay file): cũng là "không còn ở đó", không phải lối tắt.
                return false;
            }
        }

        private static IEnumerable<string> RelativeSegments(string fullRoot, string full)
        {
            string rest = TrimSeparators(full).Substring(Math.Min(TrimSeparators(full).Length, fullRoot.Length));
            return rest.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>Bỏ dấu phân cách ở cuối, trừ khi đường dẫn chỉ là gốc ổ (<c>C:\</c>, <c>/</c>).</summary>
        private static string TrimSeparators(string path)
        {
            string trimmed = path.TrimEnd(Separators);
            if (trimmed.Length == 0)
            {
                return path.Substring(0, Math.Min(1, path.Length));
            }

            return trimmed.EndsWith(":", StringComparison.Ordinal) ? trimmed + Path.DirectorySeparatorChar : trimmed;
        }
    }
}
