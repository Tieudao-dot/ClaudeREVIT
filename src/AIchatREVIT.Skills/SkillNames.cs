using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AIchatREVIT.Skills
{
    /// <summary>
    /// Tên skill: chữ thường không dấu a–z, số 0–9, gạch nối giữa các phần (vd <c>nha-pho</c>), dài 1–64 ký tự. Đây là kiểu
    /// tên của skill Claude (tên lệnh <c>/nha-pho</c>, cũng là tên thư mục), nên skill chép sang máy khác hay sang Claude Code
    /// vẫn dùng được; tên cũng là tên thư mục trên Windows nên chặn tên thiết bị (con, nul, com1…).
    /// </summary>
    public static class SkillNames
    {
        /// <summary>Tên thiết bị của Windows: không được làm tên thư mục.</summary>
        private static readonly string[] WindowsReserved =
        {
            "con", "prn", "aux", "nul",
            "com0", "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
            "lpt0", "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9",
            "conin", "conout", "clock",
        };

        /// <summary>Kiểm tên. Trả câu báo lỗi tiếng Việt, hoặc null nếu hợp lệ.</summary>
        public static string? Check(string? name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return SkillErrors.NameMissing;
            }

            if (name!.Length > SkillLimits.MaxNameLength)
            {
                return SkillErrors.NameTooLong;
            }

            foreach (char c in name)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-';
                if (!ok)
                {
                    return SkillErrors.NameBadCharacters(Suggest(name));
                }
            }

            if (name[0] == '-' || name[name.Length - 1] == '-' || name.Contains("--"))
            {
                return SkillErrors.NameBadHyphens(Suggest(name));
            }

            if (WindowsReserved.Contains(name, StringComparer.Ordinal))
            {
                return SkillErrors.NameReserved;
            }

            return null;
        }

        /// <summary>
        /// Gợi ý tên hợp lệ từ chữ người dùng gõ: "Nhà phố 5 tầng" → "nha-pho-5-tang". Bỏ dấu tiếng Việt (đ → d), chữ thường,
        /// ký tự khác thành gạch nối. Không ra được gì thì "skill-moi".
        /// </summary>
        public static string Suggest(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return "skill-moi";
            }

            string decomposed = text!.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder();
            bool hyphen = false;
            foreach (char raw in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(raw) == UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }

                char c = char.ToLowerInvariant(raw);
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                {
                    builder.Append(c);
                    hyphen = false;
                }
                else if (builder.Length > 0 && !hyphen)
                {
                    builder.Append('-');
                    hyphen = true;
                }
            }

            string result = builder.ToString().Trim('-');
            if (result.Length > SkillLimits.MaxNameLength)
            {
                result = result.Substring(0, SkillLimits.MaxNameLength).Trim('-');
            }

            if (result.Length == 0 || WindowsReserved.Contains(result, StringComparer.Ordinal))
            {
                result = result.Length == 0 ? "skill-moi" : result + "-skill";
            }

            return result;
        }

        /// <summary>Tên chưa dùng: "nha-pho", rồi "nha-pho-2", "nha-pho-3"…</summary>
        public static string Unused(string name, Func<string, bool> isUsed)
        {
            if (!isUsed(name))
            {
                return name;
            }

            for (int i = 2; i < 1000; i++)
            {
                string suffix = "-" + i.ToString(CultureInfo.InvariantCulture);
                string head = name.Length + suffix.Length > SkillLimits.MaxNameLength
                    ? name.Substring(0, SkillLimits.MaxNameLength - suffix.Length).TrimEnd('-')
                    : name;
                string candidate = head + suffix;
                if (!isUsed(candidate))
                {
                    return candidate;
                }
            }

            return name;
        }
    }
}
