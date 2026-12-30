using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AIchatREVIT.Device
{
    /// <summary>Mã máy <c>RVT-XXXX-XXXX-XXXX</c> (giao-thuc.md mục 6). Mọi đời Revit, mọi người dùng Windows trên một máy cùng một mã.</summary>
    public static class MachineCode
    {
        /// <summary>Tiền tố cố định của chuỗi băm. Đổi là đổi mã của mọi máy (coi như đổi bản giao thức).</summary>
        public const string HashPrefix = "AIchatREVIT/ma-may/v1|";

        private static readonly Regex Pattern = new Regex(@"^RVT-[0-9A-F]{4}-[0-9A-F]{4}-[0-9A-F]{4}\z", RegexOptions.CultureInvariant);

        /// <summary>Tính mã từ <c>MachineGuid</c> của Windows. Rỗng sau chuẩn hoá thì trả null (không cho mọi máy lỗi chung một mã).</summary>
        public static string? FromMachineGuid(string? machineGuid)
        {
            string g = (machineGuid ?? string.Empty).Trim();
            if (g.StartsWith("{", StringComparison.Ordinal))
            {
                g = g.Substring(1);
            }

            if (g.EndsWith("}", StringComparison.Ordinal))
            {
                g = g.Substring(0, g.Length - 1);
            }

            g = g.ToLowerInvariant();
            if (g.Length == 0)
            {
                return null;
            }

            byte[] hash;
            using (SHA256 sha = SHA256.Create())
            {
                hash = sha.ComputeHash(Encoding.UTF8.GetBytes(HashPrefix + g));
            }

            string hex = BitConverter.ToString(hash, 0, 6).Replace("-", string.Empty);
            return "RVT-" + hex.Substring(0, 4) + "-" + hex.Substring(4, 4) + "-" + hex.Substring(8, 4);
        }

        public static bool IsValid(string? code) => code != null && Pattern.IsMatch(code);
    }

    /// <summary>Key <c>XXXX-XXXX-XXXX-XXXX</c>: add-in không tính được key (không có chuỗi bí mật), chỉ chuẩn hoá chữ khách gõ (mục 7).</summary>
    public static class DeviceKey
    {
        public const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";

        /// <summary>Đổi chữ hoa, bỏ khoảng trắng, <c>- _ .</c>; phải còn đúng 16 chữ trong bảng. Chữ toàn khổ không được nhận.</summary>
        public static bool TryNormalize(string? typed, out string normalized)
        {
            normalized = string.Empty;
            if (typed == null || typed.Length > DeviceLimits.MaxKeyInputChars)
            {
                return false;
            }

            var letters = new StringBuilder(16);
            foreach (char c in typed.ToUpperInvariant())
            {
                if (char.IsWhiteSpace(c) || c == '-' || c == '_' || c == '.')
                {
                    continue;
                }

                if (Alphabet.IndexOf(c) < 0 || letters.Length >= 16)
                {
                    return false;
                }

                letters.Append(c);
            }

            if (letters.Length != 16)
            {
                return false;
            }

            string s = letters.ToString();
            normalized = s.Substring(0, 4) + "-" + s.Substring(4, 4) + "-" + s.Substring(8, 4) + "-" + s.Substring(12, 4);
            return true;
        }
    }

    /// <summary>
    /// Key cài đặt <c>CD-XXXX-XXXX-XXXX-XXXX</c> (giao-thuc.md mục 7.1): chuẩn hoá đúng như máy chủ (<c>chuanHoaKeyCaiDat</c>). Bộ cài
    /// không tính được key, chỉ chuẩn hoá chữ khách gõ rồi gửi lên.
    /// </summary>
    public static class InstallKey
    {
        public const string Prefix = "CD";

        public static bool TryNormalize(string? typed, out string normalized)
        {
            normalized = string.Empty;
            string trimmed = (typed ?? string.Empty).Trim();
            if (trimmed.Length == 0 || trimmed.Length > DeviceLimits.MaxKeyInputChars)
            {
                return false;
            }

            var compact = new StringBuilder(trimmed.Length);
            foreach (char c in trimmed.ToUpperInvariant())
            {
                if (!char.IsWhiteSpace(c) && c != '-' && c != '_' && c != '.' && c != ',')
                {
                    compact.Append(c);
                }
            }

            string text = compact.ToString();
            if (text.Length != Prefix.Length + 16 || !text.StartsWith(Prefix, StringComparison.Ordinal)
                || !DeviceKey.TryNormalize(text.Substring(Prefix.Length), out string body))
            {
                return false;
            }

            normalized = Prefix + "-" + body;
            return true;
        }
    }

    /// <summary>Số phiên bản của add-in (giao-thuc.md mục 5.2): tối đa 4 số cách nhau bằng dấu chấm, có thể có hậu tố <c>-…</c>.</summary>
    public static class DeviceVersion
    {
        private static readonly Regex Pattern = new Regex(@"^[0-9]{1,6}(\.[0-9]{1,6}){0,3}(-[0-9A-Za-z.]{1,20})?\z", RegexOptions.CultureInvariant);

        public static bool IsValid(string? version) => version != null && version.Length <= 32 && Pattern.IsMatch(version);

        /// <summary>So hai số phiên bản hợp lệ: từng số (thiếu là 0); có hậu tố (bản thử) nhỏ hơn không hậu tố.</summary>
        public static int Compare(string a, string b)
        {
            SplitVersion(a, out int[] na, out string? sa);
            SplitVersion(b, out int[] nb, out string? sb);
            for (int i = 0; i < 4; i++)
            {
                int c = na[i].CompareTo(nb[i]);
                if (c != 0)
                {
                    return c;
                }
            }

            if (sa == null || sb == null)
            {
                return sa == null ? (sb == null ? 0 : 1) : -1;
            }

            return string.CompareOrdinal(sa, sb);
        }

        /// <summary>Bỏ phần "+…" (mã commit) của số phiên bản trong assembly, vd "0.1.0+abc" → "0.1.0".</summary>
        public static string Clean(string? informational)
        {
            string text = (informational ?? string.Empty).Trim();
            int plus = text.IndexOf('+');
            if (plus >= 0)
            {
                text = text.Substring(0, plus);
            }

            return text;
        }

        private static void SplitVersion(string text, out int[] numbers, out string? suffix)
        {
            numbers = new int[4];
            suffix = null;
            int dash = text.IndexOf('-');
            string main = dash >= 0 ? text.Substring(0, dash) : text;
            if (dash >= 0)
            {
                suffix = text.Substring(dash + 1);
            }

            string[] parts = main.Split('.');
            for (int i = 0; i < parts.Length && i < 4; i++)
            {
                int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]);
            }
        }
    }

    /// <summary>
    /// Link tải bản cài: add-in TỰ ghép từ tên repo phát hành viết cứng và số phiên bản đã kiểm dạng; máy chủ không bao giờ gửi
    /// link (máy chủ bị chiếm cũng không đẩy được link lạ xuống máy khách, spec.md mục 4.3).
    /// </summary>
    public static class DownloadLink
    {
        /// <summary>Link tải bản <paramref name="version"/>, hoặc null khi chưa có repo phát hành (Đ2) hay số phiên bản lạ.</summary>
        public static string? Build(string? releaseRepository, string? version)
        {
            if (string.IsNullOrEmpty(releaseRepository) || !DeviceVersion.IsValid(version))
            {
                return null;
            }

            return "https://github.com/" + releaseRepository + "/releases/download/v" + version + "/AIchatREVIT-Setup-" + version + ".exe";
        }
    }
}
