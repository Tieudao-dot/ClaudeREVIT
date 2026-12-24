using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AIchatREVIT.CadReader
{
    /// <summary>Chữ trong bản vẽ: mã đặc biệt của AutoCAD, font cũ, và dấu hiệu file DXF đủ đầu đủ đuôi.</summary>
    internal static class DxfText
    {
        /// <summary>
        /// DXF nhị phân (có dòng mở đầu riêng), hoặc DXF chữ có "SECTION" ở đầu và dòng "EOF" ở cuối. Thiếu "EOF" là file bị cắt:
        /// bộ đọc có thể vẫn trả một phần mà không báo gì.
        /// </summary>
        public static bool LooksLikeCompleteDxf(byte[] content)
        {
            const string Binary = "AutoCAD Binary DXF";
            if (content.Length >= Binary.Length && Encoding.ASCII.GetString(content, 0, Binary.Length) == Binary)
            {
                return true;
            }

            if (content.Length == 0)
            {
                return false;
            }

            string head = Encoding.ASCII.GetString(content, 0, Math.Min(content.Length, 4096));
            if (head.IndexOf("SECTION", StringComparison.Ordinal) < 0)
            {
                return false;
            }

            int start = Math.Max(0, content.Length - 256);
            string tail = Encoding.ASCII.GetString(content, start, content.Length - start).TrimEnd('\r', '\n', ' ', '\t', '\0', '\u001a');
            return tail.EndsWith("\nEOF", StringComparison.Ordinal) || tail.EndsWith("\rEOF", StringComparison.Ordinal);
        }

        private static readonly Regex Unicode = new Regex(@"\\U\+([0-9A-Fa-f]{4})", RegexOptions.CultureInvariant);

        private static readonly Regex Percent = new Regex(@"%%(\d{3}|[cCdDpPuUoOkK%])", RegexOptions.CultureInvariant);

        /// <summary>Đổi \U+1EA7, %%c (đường kính), %%d (độ), %%p (cộng trừ)... thành ký tự; bỏ mã gạch chân, gạch trên.</summary>
        public static string Decode(string? text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            string result = Unicode.Replace(text!, m => ((char)int.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString());
            return Percent.Replace(result, m =>
            {
                string code = m.Groups[1].Value;
                if (code.Length == 3)
                {
                    int value = int.Parse(code, CultureInfo.InvariantCulture);
                    return value < 256 ? ((char)value).ToString() : m.Value;
                }

                switch (char.ToLowerInvariant(code[0]))
                {
                    case 'c': return "Ø";
                    case 'd': return "°";
                    case 'p': return "±";
                    case '%': return "%";
                    default: return string.Empty;
                }
            });
        }

        // Font TCVN3 (.VnTime: file vntime.ttf, vnarial.ttf...; .shx tên vn...) và VNI (VNI-Times, vni*.shx, VTIMESN.TTF).
        private static readonly Regex LegacyFont = new Regex(@"^\s*(\.vn|vni|vtimes|vn[a-z0-9_-]*\.(shx|ttf)\s*$|vn(time|arial|courier)\b)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex InlineFont = new Regex(@"\\[fF]([^;|{}\\]+)", RegexOptions.CultureInvariant);

        private static readonly Regex SymbolByNumber = new Regex(@"(?<=\d\s?)[°²³]|[Ø⌀±×](?=\s?\d)|(?<=\d\s?)[±×]", RegexOptions.CultureInvariant);

        public static bool IsLegacyFont(string? font) => !string.IsNullOrEmpty(font) && LegacyFont.IsMatch(FileName(font!));

        /// <summary>Đoạn chữ nhiều dòng tự đặt font (\f.VnTime|...;).</summary>
        public static bool UsesLegacyFontInline(string? raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return false;
            }

            foreach (Match match in InlineFont.Matches(raw!))
            {
                if (IsLegacyFont(match.Groups[1].Value))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Chữ viết bằng font cũ mà có ký tự ngoài ASCII (không tính ký hiệu đi với số) và không có chữ Việt Unicode dựng sẵn: lấy
        /// ra sẽ sai. Chữ chỉ có ASCII thì font nào cũng đúng.
        /// </summary>
        public static bool WouldBeWrong(string text)
        {
            bool suspicious = false;
            foreach (char c in SymbolByNumber.Replace(text, string.Empty))
            {
                if ((c >= '\u1E00' && c <= '\u1EFF') || c == 'ă' || c == 'Ă' || c == 'đ' || c == 'Đ' || c == 'ơ' || c == 'Ơ' || c == 'ư' || c == 'Ư')
                {
                    return false;
                }

                suspicious |= c >= '\u0080';
            }

            return suspicious;
        }

        /// <summary>Chỉ tên file, dù đường dẫn dùng "\" hay "/".</summary>
        public static string FileName(string path)
        {
            int slash = path.LastIndexOfAny(new[] { '\\', '/' });
            return slash < 0 ? path : path.Substring(slash + 1);
        }
    }
}
