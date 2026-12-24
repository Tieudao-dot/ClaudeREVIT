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
        /// <summary>
        /// Chỉ bắt đầu ở đầu một dãy ký tự của phần tên (lookbehind): nếu không, trên .NET Framework 4.8 (Revit 2024) một dãy dài
        /// không có "@" bị quét lại từ mọi vị trí, chạy theo bình phương độ dài (20.000 ký tự mất khoảng 10 giây; lỗi của bước
        /// test giai đoạn 4, chỉ thấy trên CI Windows net48). Kết quả che không đổi: email nào khớp từ giữa dãy thì cũng khớp từ
        /// đầu dãy.
        /// </summary>
        private static readonly Regex Email = new Regex(
            @"(?<![A-Za-z0-9._%+\-])[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex ApiKey = new Regex(
            @"sk-ant-[A-Za-z0-9_\-]+",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex BearerToken = new Regex(
            @"(?i)\b(bearer)\s+[A-Za-z0-9._\-+/=]+",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>
        /// "tên = giá trị" với tên là token, mật khẩu, khoá…: kể cả tên ghép (<c>ANTHROPIC_AUTH_TOKEN</c>, <c>access_token</c>,
        /// <c>client_secret</c>, <c>x-api-key</c>) và tên trong dấu nháy kiểu JSON (<c>"password":"…"</c>). Giá trị kiểu
        /// "Bearer …" / "Basic …" để hai mẫu dưới che. Phần tiền tố của tên giới hạn 8 đoạn: không giới hạn thì chữ dài dạng
        /// "ab-cd_ab-cd_…" làm mẫu chạy theo bình phương độ dài (1 MB mất cả tiếng; lỗi của bước test giai đoạn 4).
        /// </summary>
        private static readonly Regex KeyValue = new Regex(
            @"(?i)(?<![A-Za-z0-9])((?:[A-Za-z0-9]+[_-]){0,8}(?:token|authorization|api[_-]?key|password|passwd|secret|cookie|credentials?))"
            + @"([""']?\s*[:=]\s*)([""']?)(?!bearer\b|basic\b)(?!\[)[^\s""',;}]+",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex BasicCredentials = new Regex(
            @"(?i)\b(basic)\s+[A-Za-z0-9+/]{4,}={0,2}(?=$|[\s""',;}])",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex LongToken = new Regex(
            @"[A-Za-z0-9_\-=+/]{32,}",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>Độ dài tối đa của một chi tiết lỗi hiện cho khách (số kỹ thuật).</summary>
        public const int MaxDetailLength = 300;

        public static string Redact(string? text)
        {
            string result = RedactKeepingLongNames(text);
            return result.Length == 0 ? result : LongToken.Replace(result, "[mã]");
        }

        /// <summary>
        /// Như <see cref="Redact"/> nhưng không che "dãy dài từ 32 ký tự": cho chẩn đoán lỗi, nơi chữ là tên kiểu / tên hàm trong mã
        /// (vd <c>ModificationOutsideTransactionException</c>) và che mất thì không còn dò được.
        /// </summary>
        public static string RedactKeepingLongNames(string? text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            string result = ApiKey.Replace(text!, "[khoá]");
            result = BearerToken.Replace(result, m => m.Groups[1].Value + " [mã]");
            result = KeyValue.Replace(result, m => m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value + "[mã]");
            result = AfterAuthorization(result);
            result = Email.Replace(result, "[email]");
            return result;
        }

        /// <summary>"Authorization: Basic xxx": chỉ che khi đứng sau chữ Authorization, để câu thường có chữ "basic" không bị che.</summary>
        private static string AfterAuthorization(string text)
        {
            int index = text.IndexOf("authorization", StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                return text;
            }

            return text.Substring(0, index) + BasicCredentials.Replace(text.Substring(index), m => m.Groups[1].Value + " [mã]");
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
