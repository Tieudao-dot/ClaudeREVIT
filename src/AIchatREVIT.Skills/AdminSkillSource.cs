using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AIchatREVIT.Skills
{
    /// <summary>
    /// Nguồn skill nhãn <c>Admin</c> (chủ dự án gán theo máy). Bản chạy thật (phần D) là <see cref="VerifiedAdminSkillFolder"/> với
    /// danh sách lấy từ phong bì có chữ ký của máy chủ quản lý thiết bị; <see cref="NoAdminSkills"/> khi không có máy chủ.
    /// </summary>
    public interface IAdminSkillSource
    {
        /// <summary>Skill Admin hiện có. Gọi mỗi lần thư viện nạp lại; không ném (lỗi thì trả rỗng).</summary>
        IReadOnlyList<SkillDocument> Load();
    }

    /// <summary>Không nạp gì từ <c>skills-admin\</c> (test, hoặc khi kho skill dựng không có quản lý thiết bị).</summary>
    public sealed class NoAdminSkills : IAdminSkillSource
    {
        public static readonly NoAdminSkills Instance = new NoAdminSkills();

        private NoAdminSkills()
        {
        }

        public IReadOnlyList<SkillDocument> Load() => Array.Empty<SkillDocument>();
    }

    /// <summary>
    /// Danh sách skill Admin đã được xác minh (phần D: lấy từ phong bì có chữ ký số của máy chủ, đúng mã máy, bỏ skill Ẩn): tên →
    /// SHA-256 (64 chữ hex) của các byte của file <c>SKILL.md</c> đúng như máy chủ gửi (giao-thuc.md mục 5.5). Skill do add-in tự
    /// viết (<see cref="SkillDocument.ToMarkdown"/>, UTF-8 không BOM) thì bằng <see cref="SkillDocument.ContentSha256"/>. Không dùng <see cref="SkillDocument.Version"/> (FNV-1a
    /// 64 bit): mã đó làm giả được, nên ai ghi được vào <c>skills-admin\</c> có thể soạn nội dung khác cùng mã. Chữ ký chỉ
    /// chứng minh nguồn, không cho skill thêm quyền gì.
    /// </summary>
    public interface IAdminSkillManifest
    {
        IReadOnlyDictionary<string, string> VerifiedSkills();
    }

    /// <summary>
    /// Chỗ cắm cho phần D: đọc <c>skills-admin\&lt;tên&gt;\SKILL.md</c> nhưng CHỈ nhận skill có trong danh sách đã xác minh và
    /// đúng SHA-256 nội dung; thư mục hay file khác trong <c>skills-admin\</c> (kể cả lối tắt) bị bỏ qua. Không ghi gì.
    /// </summary>
    public sealed class VerifiedAdminSkillFolder : IAdminSkillSource
    {
        private readonly string _directory;
        private readonly IAdminSkillManifest _manifest;

        public VerifiedAdminSkillFolder(string directory, IAdminSkillManifest manifest)
        {
            _directory = directory ?? throw new ArgumentNullException(nameof(directory));
            _manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
        }

        public IReadOnlyList<SkillDocument> Load()
        {
            var result = new List<SkillDocument>();
            IReadOnlyDictionary<string, string> verified;
            try
            {
                verified = _manifest.VerifiedSkills();
            }
            catch (Exception)
            {
                return result;
            }

            foreach (KeyValuePair<string, string> pair in verified.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                if (result.Count >= SkillLimits.MaxAdminSkills || SkillNames.Check(pair.Key) != null)
                {
                    continue;
                }

                string path = Path.Combine(_directory, pair.Key, SkillLocations.SkillFileName);
                try
                {
                    if (!File.Exists(path))
                    {
                        continue;
                    }

                    if (SkillFileStore.PassesThroughLink(_directory, path))
                    {
                        continue;
                    }

                    // So đúng các byte trên đĩa với danh sách có chữ ký: sửa một byte (kể cả xuống dòng, BOM) là không nạp.
                    byte[] bytes = SkillFileStore.ReadBytes(path, SkillLimits.MaxMarkdownFileBytes);
                    if (!string.Equals(ContentHash.Sha256Hex(bytes), pair.Value, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    ParsedSkill parsed = SkillDocument.Parse(SkillFileStore.Utf8Decode(bytes));
                    SkillDocument document = parsed.Document.WithName(pair.Key);
                    if (parsed.Problems.Count == 0 && document.Problems().Count == 0)
                    {
                        result.Add(document);
                    }
                }
                catch (SkillException)
                {
                    // File hỏng hay không đọc được: bỏ qua skill này.
                }
            }

            return result;
        }
    }
}

namespace AIchatREVIT.Skills
{
    /// <summary>
    /// Ghi và xoá skill <c>Admin</c> trong <c>skills-admin\</c> (phần D). Chỉ lớp này ghi vào thư mục đó, và chỉ khi được gọi từ
    /// phần đồng bộ của quản lý thiết bị với nội dung đã khớp danh sách có chữ ký. Mỗi skill là một thư mục <c>&lt;tên&gt;\SKILL.md</c>;
    /// không ghi file nào khác, không ghi hay xoá qua lối tắt (symlink, junction), không đụng thư mục có tên sai luật (file lạ ai
    /// đó chép vào thì để yên, <see cref="VerifiedAdminSkillFolder"/> bỏ qua chúng). Không ném lỗi: trả false / danh sách rỗng.
    /// </summary>
    public sealed class AdminSkillFolder
    {
        private readonly string _directory;

        public AdminSkillFolder(string directory)
        {
            _directory = Path.GetFullPath(directory ?? throw new ArgumentNullException(nameof(directory)));
        }

        public string Directory => _directory;

        /// <summary>File <c>SKILL.md</c> của skill có và đúng SHA-256 (các byte trên đĩa).</summary>
        public bool IsCurrent(string name, string sha256)
        {
            string? path = SkillFile(name);
            if (path == null)
            {
                return false;
            }

            try
            {
                return File.Exists(path) && !SkillFileStore.PassesThroughLink(_directory, path)
                    && string.Equals(ContentHash.Sha256Hex(SkillFileStore.ReadBytes(path, SkillLimits.MaxMarkdownFileBytes)), sha256, StringComparison.OrdinalIgnoreCase);
            }
            catch (SkillException)
            {
                return false;
            }
        }

        /// <summary>
        /// Ghi nguyên <paramref name="content"/> vào <c>&lt;tên&gt;\SKILL.md</c> (thay nguyên file). Chỉ ghi khi tên đúng luật, cỡ trong
        /// giới hạn, SHA-256 đúng, và nội dung đọc được thành một skill hợp lệ; nếu không thì trả false, không ghi gì.
        /// </summary>
        public bool Write(string name, string sha256, byte[] content)
        {
            string? path = SkillFile(name);
            if (path == null || content == null || content.Length == 0 || content.Length > SkillLimits.MaxMarkdownFileBytes
                || !string.Equals(ContentHash.Sha256Hex(content), sha256, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            try
            {
                ParsedSkill parsed = SkillDocument.Parse(SkillFileStore.Utf8Decode(content));
                if (parsed.Problems.Count > 0 || parsed.Document.WithName(name).Problems().Count > 0)
                {
                    return false;
                }

                if (SkillFileStore.PassesThroughLink(_directory, path))
                {
                    return false;
                }

                SkillFileStore.WriteAdminSkillFile(_directory, path, content);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException || ex is SkillException)
            {
                return false;
            }
        }

        /// <summary>
        /// Xoá các skill có tên đúng luật mà không còn trong <paramref name="keep"/>: chỉ xoá <c>SKILL.md</c> (và file tạm của add-in),
        /// rồi xoá thư mục nếu đã trống. Thư mục lạ, lối tắt, file khác: để yên. Trả các tên đã xoá.
        /// </summary>
        public IReadOnlyList<string> RemoveExcept(IReadOnlyCollection<string> keep)
        {
            var removed = new List<string>();
            try
            {
                if (!System.IO.Directory.Exists(_directory) || SkillFileStore.PassesThroughLink(_directory, _directory))
                {
                    return removed;
                }

                var kept = new HashSet<string>(keep ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
                foreach (string folder in System.IO.Directory.GetDirectories(_directory))
                {
                    string name = Path.GetFileName(folder);
                    if (kept.Contains(name) || SkillNames.Check(name) != null || SkillFileStore.PassesThroughLink(_directory, folder))
                    {
                        continue;
                    }

                    try
                    {
                        if (SkillFileStore.DeleteAdminSkillFolder(_directory, folder))
                        {
                            removed.Add(name);
                        }
                    }
                    catch (SkillException)
                    {
                        // File đang mở: lần đồng bộ sau xoá tiếp.
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                // Không liệt kê được thư mục: lần sau thử lại.
            }

            return removed;
        }

        private string? SkillFile(string name)
        {
            if (SkillNames.Check(name) != null)
            {
                return null;
            }

            string path = Path.GetFullPath(Path.Combine(_directory, name, SkillLocations.SkillFileName));
            return SkillLocations.IsInside(_directory, path) ? path : null;
        }
    }
}
