using System;
using System.Globalization;
using System.Text;

namespace AIchatREVIT.Chat.History
{
    /// <summary>Lịch sử trò chuyện gắn theo cái gì của file dự án (điểm Đ2 của kế hoạch nâng cấp).</summary>
    public enum ProjectIdentityKind
    {
        /// <summary>File chưa lưu lần nào: lịch sử chỉ giữ trong bộ nhớ; lưu lần đầu thì ghi ra đĩa.</summary>
        Unsaved,

        /// <summary>File thường: theo đường dẫn file.</summary>
        File,

        /// <summary>File làm việc nhóm (workshared): theo đường dẫn file trung tâm, mọi bản local của cùng file trung tâm dùng chung.</summary>
        Central,

        /// <summary>File trên cloud: theo mã mô hình.</summary>
        Cloud,
    }

    /// <summary>
    /// Những gì add-in đọc được về một file dự án đang mở. Add-in đọc trong <c>RevitUiCompat.ReadDocumentFacts</c> (luồng chính của
    /// Revit); lõi này chỉ chọn danh tính, để test được không cần Revit. Mọi trường có thể null khi Revit không cho đọc.
    /// </summary>
    public sealed class DocumentFacts
    {
        /// <summary>Mã của tài liệu trong phiên Revit này (<c>Document.GetHashCode()</c>), để nhận ra cùng một tài liệu qua các sự kiện.</summary>
        public string RuntimeKey { get; set; } = string.Empty;

        /// <summary>Tên hiện cho khách (tên file, hoặc tiêu đề tài liệu chưa lưu). Không ghi ra đĩa.</summary>
        public string? Title { get; set; }

        public bool IsCloud { get; set; }

        /// <summary><c>GetCloudModelPath().GetModelGUID()</c> khi <see cref="IsCloud"/>.</summary>
        public string? CloudModelGuid { get; set; }

        public bool IsWorkshared { get; set; }

        /// <summary>Đường dẫn file trung tâm (dạng người dùng thấy) khi <see cref="IsWorkshared"/>.</summary>
        public string? CentralPath { get; set; }

        /// <summary><c>Document.PathName</c>: rỗng khi chưa lưu.</summary>
        public string? PathName { get; set; }

        /// <summary><c>Document.CreationGUID</c>: để nhận ra "đường dẫn cũ nhưng là file khác".</summary>
        public string? CreationGuid { get; set; }
    }

    /// <summary>
    /// Danh tính một file dự án cho lịch sử trò chuyện. File trên cloud: mã mô hình; file workshared: đường dẫn file trung tâm;
    /// file thường: đường dẫn file; chưa lưu: chỉ trong bộ nhớ. Tên file lịch sử là <see cref="HistoryCode"/>, chuỗi băm của danh
    /// tính, để tên file dự án không lộ ra trong tên file lịch sử.
    /// </summary>
    public sealed class ProjectIdentity
    {
        private const string CodePrefix = "aichatrevit-history|";

        private ProjectIdentity(string runtimeKey, ProjectIdentityKind kind, string key, string? creationGuid, string displayName)
        {
            RuntimeKey = runtimeKey;
            Kind = kind;
            Key = key;
            CreationGuid = creationGuid;
            DisplayName = displayName;
            HistoryCode = kind == ProjectIdentityKind.Unsaved ? null : Code(kind, key);
        }

        /// <summary>Mã của tài liệu trong phiên Revit này (khoá trong bộ nhớ của khung chat).</summary>
        public string RuntimeKey { get; }

        public ProjectIdentityKind Kind { get; }

        /// <summary>Khoá đã chuẩn hoá (đường dẫn chữ hoa, mã mô hình chữ thường); rỗng khi chưa lưu. Không ghi ra đĩa.</summary>
        public string Key { get; }

        /// <summary>Mã tạo file (chữ thường), hoặc null nếu không đọc được.</summary>
        public string? CreationGuid { get; }

        /// <summary>Tên hiện trong menu "Lịch sử".</summary>
        public string DisplayName { get; }

        /// <summary>Tên file lịch sử (không đuôi): 32 chữ số hex; null khi chưa lưu (không ghi ra đĩa).</summary>
        public string? HistoryCode { get; }

        public bool IsSaved => Kind != ProjectIdentityKind.Unsaved;

        /// <summary>Hai danh tính cùng trỏ tới một lịch sử trên đĩa (cùng mã), hoặc cùng là một tài liệu chưa lưu.</summary>
        public bool SameHistoryAs(ProjectIdentity other) =>
            other != null && (IsSaved || other.IsSaved
                ? string.Equals(HistoryCode, other.HistoryCode, StringComparison.Ordinal)
                : string.Equals(RuntimeKey, other.RuntimeKey, StringComparison.Ordinal));

        /// <summary>Chọn danh tính theo thứ tự cloud → file trung tâm → đường dẫn file → chưa lưu.</summary>
        public static ProjectIdentity From(DocumentFacts facts)
        {
            if (facts == null)
            {
                throw new ArgumentNullException(nameof(facts));
            }

            string runtimeKey = facts.RuntimeKey ?? string.Empty;
            string? creation = NormalizeGuid(facts.CreationGuid);
            string? path = Trim(facts.PathName);
            string display = DisplayNameOf(facts.Title, path);

            string? cloud = NormalizeGuid(facts.CloudModelGuid);
            if (facts.IsCloud && cloud != null)
            {
                return new ProjectIdentity(runtimeKey, ProjectIdentityKind.Cloud, cloud, creation, display);
            }

            string? central = Trim(facts.CentralPath);
            if (facts.IsWorkshared && central != null)
            {
                return new ProjectIdentity(runtimeKey, ProjectIdentityKind.Central, NormalizePath(central), creation, display);
            }

            if (path != null)
            {
                return new ProjectIdentity(runtimeKey, ProjectIdentityKind.File, NormalizePath(path), creation, display);
            }

            return new ProjectIdentity(runtimeKey, ProjectIdentityKind.Unsaved, string.Empty, creation, display);
        }

        /// <summary>Không có file dự án nào đang mở (khung chat vẫn dùng được, lịch sử chỉ trong bộ nhớ).</summary>
        public static ProjectIdentity None { get; } = new ProjectIdentity(string.Empty, ProjectIdentityKind.Unsaved, string.Empty, null, string.Empty);

        public bool IsNone => RuntimeKey.Length == 0;

        /// <summary>
        /// 32 chữ số hex: hai lần FNV-1a 64 bit trên "loại|khoá" với hai tiền tố khác nhau. Không dùng lớp SHA của .NET: máy
        /// .NET Framework bật FIPS có thể từ chối (cùng lý do với <c>ClaudeWorkspace.ContentCode</c>). Chỉ cần không lộ tên file
        /// và không trùng giữa vài trăm file dự án; không phải để chống người cố ý.
        /// </summary>
        internal static string Code(ProjectIdentityKind kind, string key)
        {
            string text = kind.ToString() + "|" + key;
            byte[] first = Encoding.UTF8.GetBytes(CodePrefix + "1|" + text);
            byte[] second = Encoding.UTF8.GetBytes(CodePrefix + "2|" + text);
            return Fnv(first) + Fnv(second);
        }

        private static string Fnv(byte[] bytes)
        {
            ulong hash = 14695981039346656037UL;
            foreach (byte b in bytes)
            {
                hash = unchecked((hash ^ b) * 1099511628211UL);
            }

            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        /// <summary>Đường dẫn Windows không phân biệt hoa thường; "/" và "\" như nhau; bỏ "\" cuối.</summary>
        internal static string NormalizePath(string path) =>
            path.Trim().Replace('/', '\\').TrimEnd('\\').ToUpperInvariant();

        private static string? NormalizeGuid(string? value)
        {
            string? trimmed = Trim(value);
            if (trimmed == null)
            {
                return null;
            }

            if (Guid.TryParse(trimmed, out Guid guid))
            {
                return guid == Guid.Empty ? null : guid.ToString("D");
            }

            return trimmed.ToLowerInvariant();
        }

        private static string? Trim(string? value)
        {
            if (value == null)
            {
                return null;
            }

            string trimmed = value.Trim();
            return trimmed.Length == 0 ? null : trimmed;
        }

        private static string DisplayNameOf(string? title, string? path)
        {
            if (path != null)
            {
                int slash = Math.Max(path.LastIndexOf('\\'), path.LastIndexOf('/'));
                string name = slash >= 0 ? path.Substring(slash + 1) : path;
                if (name.Length > 0)
                {
                    return name;
                }
            }

            return Trim(title) ?? string.Empty;
        }
    }
}
