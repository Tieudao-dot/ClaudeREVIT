using System;
using System.Text.RegularExpressions;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Che thông tin nhạy cảm trong chữ do Claude Code in ra (stderr, câu báo lỗi) trước khi hiện trong khung chat: địa chỉ
    /// email, khoá API, mã đăng nhập. Add-in không ghi các chữ này ra file hay nhật ký.
    /// </summary>
    public static class SensitiveText
    {
        private static readonly Regex Email = new Regex(
            @"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex ApiKey = new Regex(
            @"sk-ant-[A-Za-z0-9_\-]+",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex BearerToken = new Regex(
            @"(?i)\b(bearer)\s+[A-Za-z0-9._\-+/=]+",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex KeyValue = new Regex(
            @"(?i)\b(token|authorization|api[_-]?key|password|secret)(\s*[:=]\s*)(?!bearer\b)(?!\[)[""']?[^\s""',;]+",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex LongToken = new Regex(
            @"[A-Za-z0-9_\-=+/]{32,}",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>Độ dài tối đa của một chi tiết lỗi hiện cho khách (số kỹ thuật).</summary>
        public const int MaxDetailLength = 300;

        public static string Redact(string? text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            string result = ApiKey.Replace(text!, "[khoá]");
            result = BearerToken.Replace(result, m => m.Groups[1].Value + " [mã]");
            result = KeyValue.Replace(result, m => m.Groups[1].Value + m.Groups[2].Value + "[mã]");
            result = Email.Replace(result, "[email]");
            result = LongToken.Replace(result, "[mã]");
            return result;
        }

        /// <summary>Dòng cuối có chữ của một đoạn (vd stderr), đã che và cắt ngắn; dùng làm chi tiết lỗi.</summary>
        public static string? LastLine(string? text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }

            string[] lines = text!.Replace("\r", string.Empty).Split('\n');
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string line = lines[i].Trim();
                if (line.Length > 0)
                {
                    return Shorten(Redact(line));
                }
            }

            return null;
        }

        public static string Shorten(string text)
        {
            return text.Length <= MaxDetailLength ? text : text.Substring(0, MaxDetailLength) + "…";
        }
    }
}
