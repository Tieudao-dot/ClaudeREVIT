using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AIchatREVIT.CadReader
{
    /// <summary>Chữ trong bản vẽ: mã đặc biệt của AutoCAD, font cũ, và dấu hiệu file DXF đủ đầu đủ đuôi.</summary>
    internal static class DxfText
    {
        private const string Binary = "AutoCAD Binary DXF";

        /// <summary>
        /// DXF nhị phân (có dòng mở đầu riêng), hoặc DXF chữ có "SECTION" ở đầu và dòng "EOF" ở cuối. Thiếu "EOF" là file bị cắt:
        /// bộ đọc có thể vẫn trả một phần mà không báo gì.
        /// </summary>
        public static bool LooksLikeCompleteDxf(byte[] content)
        {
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

        private static readonly Regex Header = new Regex(@"\$(ACADVER|DWGCODEPAGE)[ \t]*\r?\n[ \t]*[13][ \t]*\r?\n([^\r\n]*)", RegexOptions.CultureInvariant);

        /// <summary>
        /// DXF chữ đời trước 2007 dùng bảng mã 1258 (tiếng Việt của Windows): ACadSharp 3.8.67 không biết bảng mã này nên chữ thành ký tự
        /// lỗi. Đổi cả file sang UTF-8 (khai là đời 2007, đời đầu dùng UTF-8). Trả nguyên byte khi không cần; <paramref name="version"/>
        /// là đời thật khi đã đổi.
        /// </summary>
        public static byte[] FromVietnameseCodePage(byte[] content, out string? version)
        {
            version = null;
            string head = Encoding.ASCII.GetString(content, 0, Math.Min(content.Length, 65536));
            if (head.StartsWith(Binary, StringComparison.Ordinal))
            {
                return content;
            }

            Match? acad = null;
            bool vietnamese = false;
            foreach (Match match in Header.Matches(head))
            {
                string value = match.Groups[2].Value.Trim();
                if (match.Groups[1].Value == "ACADVER")
                {
                    acad = match;
                }
                else
                {
                    vietnamese = value.Equals("ANSI_1258", StringComparison.OrdinalIgnoreCase) || value.Equals("ANSI1258", StringComparison.OrdinalIgnoreCase);
                }
            }

            if (!vietnamese || acad == null || string.CompareOrdinal(acad.Groups[2].Value.Trim(), "AC1021") >= 0)
            {
                return content;
            }

            version = acad.Groups[2].Value.Trim();
            // Phần trước giá trị phiên bản là ASCII, nên vị trí theo byte và theo ký tự trùng nhau.
            string text = Encoding.GetEncoding(1258).GetString(content);
            Group found = acad.Groups[2];
            return new UTF8Encoding(false).GetBytes(text.Substring(0, found.Index) + "AC1021" + text.Substring(found.Index + found.Length));
        }

        /// <summary>
        /// DXF chữ bị cắt (thiếu "EOF"): giữ tới trước bản ghi cuối cùng (bản ghi đó có thể dở dang) rồi đóng section, để đọc được phần
        /// còn lại. null khi không phải DXF chữ hay không còn gì để giữ. Đi một lượt theo cặp "mã, giá trị".
        /// </summary>
        public static byte[]? CloseTruncated(byte[] content)
        {
            string head = Encoding.ASCII.GetString(content, 0, Math.Min(content.Length, 4096));
            if (head.StartsWith(Binary, StringComparison.Ordinal) || head.IndexOf("SECTION", StringComparison.Ordinal) < 0)
            {
                return null;
            }

            int lines = 0;
            int lineStart = 0;
            int lastRecord = 0;
            for (int i = 0; i < content.Length; i++)
            {
                if (content[i] != '\n')
                {
                    continue;
                }

                // Dòng chẵn (đếm từ 0) là dòng mã; mã "0" mở một bản ghi mới.
                if (lines % 2 == 0 && i - lineStart < 16 && Encoding.ASCII.GetString(content, lineStart, i - lineStart).Trim() == "0")
                {
                    lastRecord = lineStart;
                }

                lines++;
                lineStart = i + 1;
            }

            if (lastRecord == 0)
            {
                return null;
            }

            byte[] tail = Encoding.ASCII.GetBytes("  0\r\nENDSEC\r\n  0\r\nEOF\r\n");
            var result = new byte[lastRecord + tail.Length];
            Array.Copy(content, result, lastRecord);
            Array.Copy(tail, 0, result, lastRecord, tail.Length);
            return result;
        }

        /// <summary>
        /// Chữ thuần của MTEXT: bỏ mã định dạng, giữ chữ. Tự viết vì <c>MText.PlainText</c> của thư viện để sót \L, \W, \S, \~... Đi
        /// một lượt, không đệ quy.
        /// </summary>
        public static string Plain(string? raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }

            string text = raw!;
            var result = new StringBuilder(text.Length);
            int semicolon = -1; // vị trí ";" kế tiếp đã tìm, để không tìm lại nhiều lần
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '{' || c == '}')
                {
                    continue;
                }

                if (c == '^' && i + 1 < text.Length && (text[i + 1] == 'I' || text[i + 1] == 'J' || text[i + 1] == 'M'))
                {
                    char control = text[++i];
                    result.Append(control == 'I' ? '\t' : control == 'J' ? '\n' : ' ');
                    continue;
                }

                if (c != '\\' || i + 1 >= text.Length)
                {
                    result.Append(c);
                    continue;
                }

                char code = text[++i];
                switch (code)
                {
                    case '\\':
                    case '{':
                    case '}':
                        result.Append(code);
                        break;
                    case 'P':
                    case 'N':
                    case 'X':
                        result.Append('\n');
                        break;
                    case '~':
                        result.Append(' ');
                        break;
                    case 'L':
                    case 'l':
                    case 'O':
                    case 'o':
                    case 'K':
                    case 'k':
                        break;
                    case 'A':
                    case 'C':
                    case 'c':
                    case 'F':
                    case 'f':
                    case 'H':
                    case 'p':
                    case 'Q':
                    case 'S':
                    case 'T':
                    case 'W':
                        if (semicolon <= i)
                        {
                            semicolon = text.IndexOf(';', i + 1);
                            semicolon = semicolon < 0 ? text.Length : semicolon;
                        }

                        if (semicolon == text.Length)
                        {
                            break; // thiếu ";": chỉ bỏ chữ cái mã
                        }

                        if (code == 'S')
                        {
                            result.Append(Stacked(text.Substring(i + 1, semicolon - i - 1)));
                        }

                        i = semicolon;
                        break;
                    default:
                        result.Append('\\').Append(code); // gồm \U+xxxx: Decode đổi
                        break;
                }
            }

            return result.ToString();
        }

        /// <summary>Phân số hay dung sai chồng ("1/2", "1#2", "+0.1^-0.2").</summary>
        private static string Stacked(string value)
        {
            int tolerance = value.IndexOf('^');
            return tolerance >= 0 ? (value.Substring(0, tolerance) + " " + value.Substring(tolerance + 1)).Trim() : value.Replace('#', '/');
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
            return Compose(Percent.Replace(result, m =>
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
            }));
        }

        /// <summary>Dấu tổ hợp (bảng mã 1258 lưu dấu thanh rời) gộp thành chữ dựng sẵn.</summary>
        private static string Compose(string text)
        {
            try
            {
                return text.Normalize(NormalizationForm.FormC);
            }
            catch (ArgumentException)
            {
                return text; // nửa cặp surrogate lẻ
            }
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
