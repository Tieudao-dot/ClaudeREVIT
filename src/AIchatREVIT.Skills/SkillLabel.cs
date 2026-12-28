using System;

namespace AIchatREVIT.Skills
{
    /// <summary>
    /// Ba nhãn skill (chủ dự án dặn 09/12/2026). Nhãn tính theo NƠI LƯU, không theo chữ trong file: không có cách nào đổi
    /// nhãn bằng cách sửa <c>SKILL.md</c>.
    /// </summary>
    public enum SkillLabel
    {
        /// <summary>Skill mẫu đi theo bộ cài, thư mục <c>skills\</c> cạnh file add-in. Chỉ đọc.</summary>
        Default,

        /// <summary>Skill của người dùng, <c>%AppData%\AIchatREVIT\skills\</c>. Toàn quyền.</summary>
        You,

        /// <summary>Skill chủ dự án gán theo máy, <c>%AppData%\AIchatREVIT\skills-admin\</c>, chỉ add-in ghi (phần D).</summary>
        Admin,
    }

    public static class SkillLabels
    {
        /// <summary>Chữ hiện cạnh tên skill: đúng <c>Default</c>, <c>You</c>, <c>Admin</c>.</summary>
        public static string Text(SkillLabel label)
        {
            switch (label)
            {
                case SkillLabel.Default:
                    return "Default";
                case SkillLabel.You:
                    return "You";
                case SkillLabel.Admin:
                    return "Admin";
                default:
                    throw new ArgumentOutOfRangeException(nameof(label));
            }
        }

        /// <summary>Tiền tố trong mã skill Claude thấy: <c>default/</c>, <c>you/</c>, <c>admin/</c>.</summary>
        public static string Prefix(SkillLabel label) => Text(label).ToLowerInvariant();

        public static bool TryParsePrefix(string text, out SkillLabel label)
        {
            foreach (SkillLabel candidate in new[] { SkillLabel.Default, SkillLabel.You, SkillLabel.Admin })
            {
                if (string.Equals(Prefix(candidate), text, StringComparison.OrdinalIgnoreCase))
                {
                    label = candidate;
                    return true;
                }
            }

            label = SkillLabel.You;
            return false;
        }

        /// <summary>Người dùng sửa đè / xoá / đổi tên được không (chỉ <c>You</c>).</summary>
        public static bool IsUserOwned(SkillLabel label) => label == SkillLabel.You;
    }

    /// <summary>Mã một skill: nhãn + tên, dạng chữ <c>you/nha-pho</c>. Trùng tên giữa các nhãn được phép.</summary>
    public readonly struct SkillId : IEquatable<SkillId>
    {
        public SkillId(SkillLabel label, string name)
        {
            Label = label;
            Name = name ?? throw new ArgumentNullException(nameof(name));
        }

        public SkillLabel Label { get; }

        public string Name { get; }

        public override string ToString() => SkillLabels.Prefix(Label) + "/" + Name;

        /// <summary>Đọc mã dạng <c>nhãn/tên</c>. Tên phải hợp lệ; chữ lạ thì trả false (không ném).</summary>
        public static bool TryParse(string? text, out SkillId id)
        {
            id = default;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            int slash = text!.IndexOf('/');
            if (slash <= 0 || slash != text.LastIndexOf('/'))
            {
                return false;
            }

            if (!SkillLabels.TryParsePrefix(text.Substring(0, slash), out SkillLabel label))
            {
                return false;
            }

            string name = text.Substring(slash + 1);
            if (SkillNames.Check(name) != null)
            {
                return false;
            }

            id = new SkillId(label, name);
            return true;
        }

        public bool Equals(SkillId other) => Label == other.Label && string.Equals(Name, other.Name, StringComparison.OrdinalIgnoreCase);

        public override bool Equals(object? obj) => obj is SkillId other && Equals(other);

        public override int GetHashCode() => ((int)Label * 397) ^ StringComparer.OrdinalIgnoreCase.GetHashCode(Name ?? string.Empty);

        public static bool operator ==(SkillId a, SkillId b) => a.Equals(b);

        public static bool operator !=(SkillId a, SkillId b) => !a.Equals(b);
    }
}
