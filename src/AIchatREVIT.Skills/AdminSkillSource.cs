using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AIchatREVIT.Skills
{
    /// <summary>
    /// Nguồn skill nhãn <c>Admin</c> (chủ dự án gán theo máy). Phần D của quản lý thiết bị nối nguồn thật vào đây; giai đoạn 5
    /// chỉ có <see cref="NoAdminSkills"/> (bản chạy thật) và nguồn giả trong test.
    /// </summary>
    public interface IAdminSkillSource
    {
        /// <summary>Skill Admin hiện có. Gọi mỗi lần thư viện nạp lại; không ném (lỗi thì trả rỗng).</summary>
        IReadOnlyList<SkillDocument> Load();
    }

    /// <summary>
    /// Bản chạy thật ở giai đoạn 5: chưa có gói skill có chữ ký (phần D chưa làm) nên KHÔNG nạp gì từ
    /// <c>skills-admin\</c>; file lạ do ai đó chép vào thư mục đó bị bỏ qua.
    /// </summary>
    public sealed class NoAdminSkills : IAdminSkillSource
    {
        public static readonly NoAdminSkills Instance = new NoAdminSkills();

        private NoAdminSkills()
        {
        }

        public IReadOnlyList<SkillDocument> Load() => Array.Empty<SkillDocument>();
    }

    /// <summary>
    /// Danh sách skill Admin đã được xác minh (phần D: lấy từ gói có chữ ký số của máy chủ, đúng mã máy): tên → SHA-256 của
    /// nội dung (<see cref="SkillDocument.ContentSha256"/>, 64 chữ hex). Không dùng <see cref="SkillDocument.Version"/> (FNV-1a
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

                    ParsedSkill parsed = SkillDocument.Parse(SkillFileStore.ReadText(path, SkillLimits.MaxMarkdownFileBytes));
                    SkillDocument document = parsed.Document.WithName(pair.Key);
                    if (parsed.Problems.Count == 0 && document.Problems().Count == 0
                        && !SkillFileStore.PassesThroughLink(_directory, path)
                        && string.Equals(document.ContentSha256, pair.Value, StringComparison.OrdinalIgnoreCase))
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
