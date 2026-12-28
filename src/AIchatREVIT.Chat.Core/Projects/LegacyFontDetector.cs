using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>Bộ nhận chữ sai biết thêm việc file có khai font cũ (.Vn..., VNI...): khi có thì cần ít dấu hiệu hơn.</summary>
    public interface ILegacyFontAwareDetector : ISuspectTextDetector
    {
        bool IsSuspect(string text, bool legacyFontDeclared, CancellationToken token);
    }

    /// <summary>
    /// Nhận chữ lấy ra bị sai: (1) font TCVN3 (.VnTime...) hay VNI-Windows (VNI-Times...), chữ Việt hiện thành ký hiệu Latin-1;
    /// (2) PDF thiếu bảng ToUnicode, ra ký tự điều khiển / vùng dùng riêng. Ưu tiên không báo nhầm.
    /// <para>
    /// Cách nhận (1): một "tiếng" được tính là nghi khi nó KHÔNG phải tiếng Việt hợp lệ, nhưng đổi theo bảng TCVN3 hay VNI thì
    /// thành tiếng Việt hợp lệ. Cần đủ số tiếng nghi và đủ tỉ lệ trên các tiếng có chữ ngoài ASCII, trong cả file, trong một khúc
    /// khoảng 600 ký tự, hoặc trong riêng một dòng / một ô bảng (file trộn: chỉ một phần dùng font cũ). Chưa chuyển mã (đợt 2).
    /// </para>
    /// <para>
    /// Nguồn bảng mã (tra 22/12/2026): bảng TCVN5712-1 của glibc (<c>localedata/charmaps/TCVN5712-1</c>; TCVN3 là phần VN3) và
    /// <c>charsets.js</c> của gói npm <c>vietnamese-conversion</c> 2.0.0 (giấy phép MIT, github.com/duydev/vietnamese-conversion);
    /// 74 mã một byte của TCVN3 ở hai nguồn khớp nhau. Riêng VNI "yû" (ỷ), "yõ" (ỹ) thêm theo quy luật dấu của VNI.
    /// </para>
    /// </summary>
    public sealed class LegacyFontDetector : ILegacyFontAwareDetector
    {
        // ---------------- số kỹ thuật của bộ nhận ----------------

        private const int BlockChars = 600;
        private const int MinSuspect = 4;
        private const int MinSuspectWithFont = 2;
        private const int SuspectPercent = 30;
        private const int MinStrong = 2;

        /// <summary>Đoạn rất ngắn: ít tiếng hơn cũng đủ khi phần lớn tiếng ngoài ASCII là nghi và đều mang dấu hiệu mạnh.</summary>
        private const int DensePercent = 60;
        /// <summary>
        /// Xét từng dòng / ô (chủ dự án chốt 22/12/2026 sau khi đo): số tiếng nghi, số dấu hiệu mạnh, phần trăm tiếng có dấu là nghi.
        /// </summary>
        private const int LineSuspect = 3;
        private const int LineStrong = 1;
        private const int LinePercent = 60;

        private const int MinGarbage = 10;
        private const int GarbagePercent = 5;
        private const int MaxSyllable = 12;

        // Cặp (mã trong chữ sai, chữ đúng): TCVN3 một ký tự một chữ.
        private const string TcvnPairs = "\u00A2\u00C2\u00A3\u00CA\u00A4\u00D4\u00B5\u00E0\u00B8\u00E1\u00A9\u00E2\u00B7\u00E3\u00CC\u00E8\u00D0\u00E9\u00AA\u00EA\u00D7\u00EC\u00DD\u00ED\u00DF\u00F2\u00E3\u00F3\u00AB\u00F4\u00E2\u00F5\u00EF\u00F9\u00F3\u00FA\u00FD\u00FD\u00A1\u0102\u00A7\u0110\u00A5\u01A0\u00A6\u01AF\u00A8\u0103\u00AE\u0111\u00DC\u0129\u00F2\u0169\u00AC\u01A1\u00AD\u01B0\u00B9\u1EA1\u00B6\u1EA3\u00CA\u1EA5\u00C7\u1EA7\u00C8\u1EA9\u00C9\u1EAB\u00CB\u1EAD\u00BE\u1EAF\u00BB\u1EB1\u00BC\u1EB3\u00BD\u1EB5\u00C6\u1EB7\u00D1\u1EB9\u00CE\u1EBB\u00CF\u1EBD\u00D5\u1EBF\u00D2\u1EC1\u00D3\u1EC3\u00D4\u1EC5\u00D6\u1EC7\u00D8\u1EC9\u00DE\u1ECB\u00E4\u1ECD\u00E1\u1ECF\u00E8\u1ED1\u00E5\u1ED3\u00E6\u1ED5\u00E7\u1ED7\u00E9\u1ED9\u00ED\u1EDB\u00EA\u1EDD\u00EB\u1EDF\u00EC\u1EE1\u00EE\u1EE3\u00F4\u1EE5\u00F1\u1EE7\u00F8\u1EE9\u00F5\u1EEB\u00F6\u1EED\u00F7\u1EEF\u00F9\u1EF1\u00FA\u1EF3\u00FE\u1EF5\u00FB\u1EF7\u00FC\u1EF9";

        private const string VniPairs = "a\u00F8=\u00E0 a\u00F9=\u00E1 a\u00E2=\u00E2 a\u00F5=\u00E3 e\u00F8=\u00E8 e\u00F9=\u00E9 e\u00E2=\u00EA \u00EC=\u00EC \u00ED=\u00ED o\u00F8=\u00F2 o\u00F9=\u00F3 o\u00E2=\u00F4 o\u00F5=\u00F5 u\u00F8=\u00F9 u\u00F9=\u00FA y\u00F9=\u00FD a\u00EA=\u0103 \u00F1=\u0111 \u00F3=\u0129 u\u00F5=\u0169 \u00F4=\u01A1 \u00F6=\u01B0 a\u00EF=\u1EA1 a\u00FB=\u1EA3 a\u00E1=\u1EA5 a\u00E0=\u1EA7 a\u00E5=\u1EA9 a\u00E3=\u1EAB a\u00E4=\u1EAD a\u00E9=\u1EAF a\u00E8=\u1EB1 a\u00FA=\u1EB3 a\u00FC=\u1EB5 a\u00EB=\u1EB7 e\u00EF=\u1EB9 e\u00FB=\u1EBB e\u00F5=\u1EBD e\u00E1=\u1EBF e\u00E0=\u1EC1 e\u00E5=\u1EC3 e\u00E3=\u1EC5 e\u00E4=\u1EC7 \u00E6=\u1EC9 \u00F2=\u1ECB o\u00EF=\u1ECD o\u00FB=\u1ECF o\u00E1=\u1ED1 o\u00E0=\u1ED3 o\u00E5=\u1ED5 o\u00E3=\u1ED7 o\u00E4=\u1ED9 \u00F4\u00F9=\u1EDB \u00F4\u00F8=\u1EDD \u00F4\u00FB=\u1EDF \u00F4\u00F5=\u1EE1 \u00F4\u00EF=\u1EE3 u\u00EF=\u1EE5 u\u00FB=\u1EE7 \u00F6\u00F9=\u1EE9 \u00F6\u00F8=\u1EEB \u00F6\u00FB=\u1EED \u00F6\u00F5=\u1EEF \u00F6\u00EF=\u1EF1 y\u00F8=\u1EF3 \u00EE=\u1EF5 \u00EB=\u1EF7 y\u00FB=\u1EF7 y\u00F5=\u1EF9";

        private static readonly Dictionary<char, char> Tcvn = BuildTcvn();
        private static readonly Dictionary<string, char> Vni = BuildVni();

        /// <summary>Ký hiệu (không phải chữ cái) mà TCVN3 dùng làm chữ Việt: dấu hiệu mạnh.</summary>
        private static readonly char[] TcvnSymbols = "\u00A8\u00A9\u00AA\u00AB\u00AC\u00AD\u00AE\u00B5\u00B6\u00B7\u00B8\u00B9\u00BB\u00BC\u00BD\u00BE\u00D7\u00F7".ToCharArray();

        /// <summary>Dấu nhân, dấu chia: ở vị trí của kích thước thì không làm căn cứ.</summary>
        private static readonly char[] DimensionSigns = { '\u00D7', '\u00F7' };

        /// <summary>Ø ø × ÷ ± ° ½ ¼ ¾ ² ³ ¹ ® © ¶ ª º « » · . Không có µ và §: TCVN3 dùng làm "à" và "Đ" (chủ dự án chốt 22/12/2026).</summary>
        private const string TechnicalSymbols = "\u00D8\u00F8\u00D7\u00F7\u00B1\u00B0\u00BD\u00BC\u00BE\u00B2\u00B3\u00B9\u00AE\u00A9\u00B6\u00AA\u00BA\u00AB\u00BB\u00B7";

        private static readonly char[] VniMarks = { '\u00F8', '\u00F5', '\u00E5', '\u00E4', '\u00F1', '\u00F6' };

        private static readonly Regex Syllable = new Regex(
            "^(ngh|ng|nh|ch|gh|gi|kh|ph|th|tr|qu|b|c|d|\u0111|g|h|k|l|m|n|p|r|s|t|v|x)?"
            + "(i\u00EAu|y\u00EAu|oai|oay|oeo|u\u00E2y|u\u00F4i|\u01B0\u01A1i|\u01B0\u01A1u|uy\u00EA|uya|uyu"
            + "|ai|ao|au|ay|\u00E2u|\u00E2y|eo|\u00EAu|ia|i\u00EA|iu|oa|o\u0103|oe|oi|\u00F4i|\u01A1i|oo|ua|u\u00E2|u\u00EA|ui|u\u00F4|u\u01A1|uy|\u01B0a|\u01B0i|\u01B0\u01A1|\u01B0u|y\u00EA"
            + "|a|\u0103|\u00E2|e|\u00EA|i|o|\u00F4|\u01A1|u|\u01B0|y)"
            + "(ch|ng|nh|c|m|n|p|t)?$",
            RegexOptions.CultureInvariant);

        /// <summary>
        /// Đơn vị đo viết bằng µ hay dấu chấm giữa, và tích hai ký hiệu một chữ cái trong công thức ("n·m", "t·n"): không phải chữ
        /// Việt TCVN3, dù đổi ra thì đọc được.
        /// </summary>
        private static readonly Regex Unit = new Regex(
            "^(\u00B5([mM]|[sS]|[gG]|[lL]|[aA]|[vV]|[fF]|[hH]|[nN]|[wW]|[tT]|P[aA]|PA|mol|MOL|rad|RAD)|(k|M|G|m|\u00B5)?(N|W|Pa|J|V|A|s|g)\u00B7(m|K|s|h|mm)|[A-Za-z]\u00B7[A-Za-z])$",
            RegexOptions.CultureInvariant);

        public bool IsSuspect(string text, CancellationToken token) => IsSuspect(text, false, token);

        public bool IsSuspect(string text, bool legacyFontDeclared, CancellationToken token)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            var total = new Count();
            var block = new Count();
            var line = new Count(); // một dòng: đoạn Word, hàng bảng, dòng PDF
            var cell = new Count(); // một ô của hàng bảng ("|")
            var word = new StringBuilder();
            int blockStart = 0;
            for (int i = 0; i <= text.Length; i++)
            {
                char c = i < text.Length ? text[i] : '\n';
                if ((i & 0xFFF) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                if (Separates(c))
                {
                    if (word.Length > 0)
                    {
                        string read = word.ToString();
                        Seen seen = WithoutDimensionSigns(read, Judge(read));
                        word.Clear();
                        block.Add(seen);
                        line.Add(seen);
                        cell.Add(seen);
                    }

                    // Xét thêm từng ô và từng dòng (chủ dự án chốt 22/12/2026): 1 đến 3 dòng font cũ lẫn trong file tốt không đủ
                    // tỉ lệ của cả khúc. Đếm dồn từng tiếng nên dòng dài mấy cũng chỉ đi một lượt.
                    bool endOfLine = c == '\n' || c == '\r' || c == '\u2028' || c == '\u2029';
                    if (endOfLine || c == '|')
                    {
                        if (cell.IsLegacyLine())
                        {
                            return true;
                        }

                        cell = default;
                    }

                    if (endOfLine)
                    {
                        if (line.IsLegacyLine())
                        {
                            return true;
                        }

                        line = default;
                    }

                    if (i == text.Length || (i - blockStart >= BlockChars && (c == '\n' || i - blockStart >= BlockChars * 2)))
                    {
                        if (block.IsSuspect(legacyFontDeclared))
                        {
                            return true;
                        }

                        total.Add(block);
                        block = default;
                        blockStart = i;
                    }
                }
                else
                {
                    word.Append(c);
                }

                if (i < text.Length && !char.IsWhiteSpace(c))
                {
                    block.Visible++;
                    if (IsGarbage(text, i))
                    {
                        block.Garbage++;
                    }
                }
            }

            return total.IsSuspect(legacyFontDeclared);
        }

        /// <summary>Một tiếng được tính thế nào.</summary>
        [Flags]
        private enum Seen
        {
            None = 0,
            Word = 1,
            Tcvn = 2,
            TcvnStrong = 4,
            Vni = 8,
            VniStrong = 16,
        }

        private struct Count
        {
            public int Visible;
            public int Garbage;
            public int Words; // tiếng có chữ ngoài ASCII
            public int Tcvn;
            public int TcvnStrong;
            public int Vni;
            public int VniStrong;

            public void Add(Seen seen)
            {
                Words += (seen & Seen.Word) != 0 ? 1 : 0;
                Tcvn += (seen & Seen.Tcvn) != 0 ? 1 : 0;
                TcvnStrong += (seen & Seen.TcvnStrong) != 0 ? 1 : 0;
                Vni += (seen & Seen.Vni) != 0 ? 1 : 0;
                VniStrong += (seen & Seen.VniStrong) != 0 ? 1 : 0;
            }

            /// <summary>Một dòng (hay một ô) tự đủ: cả ba con số đã duyệt, không phụ thuộc font khai.</summary>
            public bool IsLegacyLine() =>
                (Tcvn >= LineSuspect && TcvnStrong >= LineStrong && (long)Tcvn * 100 >= (long)Words * LinePercent)
                || (Vni >= LineSuspect && VniStrong >= LineStrong && (long)Vni * 100 >= (long)Words * LinePercent);

            public void Add(Count other)
            {
                Visible += other.Visible;
                Garbage += other.Garbage;
                Words += other.Words;
                Tcvn += other.Tcvn;
                TcvnStrong += other.TcvnStrong;
                Vni += other.Vni;
                VniStrong += other.VniStrong;
            }

            public bool IsSuspect(bool font)
            {
                if (Garbage >= MinGarbage && (long)Garbage * 100 >= (long)Visible * GarbagePercent)
                {
                    return true;
                }

                int min = font ? MinSuspectWithFont : MinSuspect;
                if (Tcvn >= min && TcvnStrong >= (font ? 1 : MinStrong) && (long)Tcvn * 100 >= (long)Words * SuspectPercent)
                {
                    return true;
                }

                if (Vni >= min && VniStrong >= (font ? 1 : MinStrong) && (long)Vni * 100 >= (long)Words * SuspectPercent)
                {
                    return true;
                }

                return (TcvnStrong >= MinStrong && (long)Tcvn * 100 >= (long)Words * DensePercent)
                    || (VniStrong >= MinStrong && (long)Vni * 100 >= (long)Words * DensePercent);
            }
        }

        private static bool IsGarbage(string text, int i)
        {
            char c = text[i];
            if (c == '\uFFFD' || (char.IsControl(c) && !char.IsWhiteSpace(c)))
            {
                return true;
            }

            // Vùng dùng riêng, trừ U+F000-U+F0FF: Word / PDF dùng cho dấu đầu dòng của font ký hiệu (Wingdings, Symbol).
            return (c >= '\uE000' && c <= '\uF8FF') && !(c >= '\uF000' && c <= '\uF0FF');
        }

        private static bool Separates(char c)
        {
            if (char.IsWhiteSpace(c) || char.IsDigit(c))
            {
                return true;
            }

            if (c < 128)
            {
                return !char.IsLetter(c);
            }

            switch (c)
            {
                case '\u2013':
                case '\u2014':
                case '\u2018':
                case '\u2019':
                case '\u201C':
                case '\u201D':
                case '\u2022':
                case '\u2026':
                    return true;
                default:
                    return false;
            }
        }

        private static Seen Judge(string word)
        {
            if (word.Length < 2 || word.Length > MaxSyllable || IsAscii(word))
            {
                return Seen.None;
            }

            // Chữ có dấu gõ tổ hợp (NFD) đưa về dựng sẵn; nửa cặp surrogate thì bỏ qua tiếng đó.
            string nfc;
            try
            {
                nfc = word.Normalize(NormalizationForm.FormC);
            }
            catch (ArgumentException)
            {
                return Seen.None;
            }

            if (Unit.IsMatch(nfc) || IsSymbolWithLetter(nfc))
            {
                return Seen.None;
            }

            // "kÝch", "tÝnh": chữ hoa có dấu ngay sau chữ thường không phải cách viết tiếng Việt, dù bỏ hoa thường thì đọc được.
            if (IsVietnamese(nfc) && !HasCapitalInside(nfc))
            {
                return Seen.Word;
            }

            Seen seen = Seen.Word;

            // Một tiếng có thể đọc được theo cả hai bảng ("Chuû": VNI "Chủ", TCVN3 "Chuỷ"): tính cho cả hai, mỗi bảng tự đủ ngưỡng.
            if (AsTcvn(nfc) is string tcvn && IsVietnamese(tcvn))
            {
                seen |= Seen.Tcvn;

                // Ký hiệu TCVN3 (trừ "®", "©" cuối tiếng: nhãn hiệu, bản quyền), hay chữ hoa có dấu đứng ngay sau chữ thường ("ViÖt").
                if (nfc.TrimEnd('\u00AE', '\u00A9').IndexOfAny(TcvnSymbols) >= 0 || HasCapitalInside(nfc))
                {
                    seen |= Seen.TcvnStrong;
                }
            }

            if (AsVni(nfc) is string vni && IsVietnamese(vni))
            {
                seen |= Seen.Vni;

                // Dấu VNI mà tiếng châu Âu không viết ("goût", "naïf" thì có thể trùng): ø õ å ä, hoặc ñ (đ), ö (ư).
                if (nfc.ToLowerInvariant().IndexOfAny(VniMarks) >= 0)
                {
                    seen |= Seen.VniStrong;
                }
            }

            return seen;
        }

        /// <summary>
        /// "×", "÷" đứng đầu tiếng ("×CH", "÷a"), hay tiếng đúng dạng chữ, dấu, chữ HOA ("B÷C", "M×N"): kích thước, khoảng trục, không
        /// phải căn cứ font cũ (chủ dự án chốt 22/12/2026, cho cả dòng, ô, khúc và cả file). Còn ký tự ngoài ASCII khác thì xét theo
        /// ký tự đó. Dấu ở chỗ khác ("gi÷a", "V÷a") vẫn tính.
        /// </summary>
        private static Seen WithoutDimensionSigns(string word, Seen seen)
        {
            int at = word.IndexOfAny(DimensionSigns);
            if (at < 0 || (at > 0 && !(word.Length == 3 && at == 1 && char.IsUpper(word[2]))))
            {
                return seen;
            }

            bool other = false;
            bool strong = HasCapitalInside(word);
            foreach (char c in word.TrimEnd('\u00AE', '\u00A9'))
            {
                if (c >= 128 && Array.IndexOf(DimensionSigns, c) < 0)
                {
                    other = true;
                    strong |= Array.IndexOf(TcvnSymbols, c) >= 0;
                }
            }

            if (!other)
            {
                return Seen.None;
            }

            return strong ? seen : seen & ~Seen.TcvnStrong;
        }

        /// <summary>
        /// Ký hiệu kỹ thuật kèm đúng một chữ cái ASCII ("×M16", "3÷A", "½N", "®A", "ØA"): không phải chữ Việt font cũ (chủ dự án
        /// chốt 22/12/2026). Số và dấu . , / - đã tách tiếng nên ở đây chỉ còn ký hiệu và chữ.
        /// </summary>
        private static bool IsSymbolWithLetter(string word)
        {
            int letters = 0;
            foreach (char c in word)
            {
                if (c < 128)
                {
                    letters++;
                }
                else if (TechnicalSymbols.IndexOf(c) < 0)
                {
                    return false;
                }
            }

            return letters == 1;
        }

        private static bool HasCapitalInside(string word)
        {
            for (int i = 1; i < word.Length; i++)
            {
                if (word[i] >= 128 && char.IsUpper(word[i]) && char.IsLower(word[i - 1]))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsAscii(string word)
        {
            foreach (char c in word)
            {
                if (c >= 128)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Đúng một tiếng tiếng Việt (không xét nghĩa): phụ âm đầu + vần + phụ âm cuối, tối đa một dấu thanh.</summary>
        internal static bool IsVietnamese(string word)
        {
            var plain = new StringBuilder(word.Length);
            int tones = 0;
            foreach (char c in word.ToLowerInvariant().Normalize(NormalizationForm.FormD))
            {
                if (c == '\u0300' || c == '\u0301' || c == '\u0303' || c == '\u0309' || c == '\u0323')
                {
                    tones++;
                }
                else
                {
                    plain.Append(c);
                }
            }

            return tones <= 1 && Syllable.IsMatch(plain.ToString().Normalize(NormalizationForm.FormC));
        }

        private static string? AsTcvn(string word)
        {
            var result = new StringBuilder(word.Length);
            bool changed = false;
            foreach (char c in word)
            {
                if (c < 128)
                {
                    result.Append(c);
                }
                else if (Tcvn.TryGetValue(c, out char mapped))
                {
                    result.Append(mapped);
                    changed = true;
                }
                else
                {
                    return null;
                }
            }

            return changed ? result.ToString() : null;
        }

        private static string? AsVni(string word)
        {
            string lower = word.ToLowerInvariant();
            var result = new StringBuilder(lower.Length);
            bool changed = false;
            for (int i = 0; i < lower.Length; i++)
            {
                if (i + 1 < lower.Length && Vni.TryGetValue(lower.Substring(i, 2), out char pair))
                {
                    result.Append(pair);
                    changed = true;
                    i++;
                }
                else if (Vni.TryGetValue(lower.Substring(i, 1), out char single))
                {
                    result.Append(single);
                    changed = true;
                }
                else if (lower[i] < 128)
                {
                    result.Append(lower[i]);
                }
                else
                {
                    return null;
                }
            }

            return changed ? result.ToString() : null;
        }

        private static Dictionary<char, char> BuildTcvn()
        {
            var map = new Dictionary<char, char>();
            for (int i = 0; i + 1 < TcvnPairs.Length; i += 2)
            {
                map[TcvnPairs[i]] = TcvnPairs[i + 1];
            }

            return map;
        }

        private static Dictionary<string, char> BuildVni()
        {
            var map = new Dictionary<string, char>(StringComparer.Ordinal);
            foreach (string entry in VniPairs.Split(' '))
            {
                int equals = entry.IndexOf('=');
                map[entry.Substring(0, equals)] = entry[equals + 1];
            }

            return map;
        }
    }
}
