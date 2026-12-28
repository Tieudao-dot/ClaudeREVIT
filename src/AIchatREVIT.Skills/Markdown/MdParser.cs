using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AIchatREVIT.Skills.Markdown
{
    /// <summary>
    /// Đọc Markdown của skill thành <see cref="MdBlock"/>. Tự viết (không Markdig, kế hoạch 09/12/2026), chỉ đủ cho các thành
    /// phần được giữ khi chuyển sang Word / PDF. Chữ đánh dấu bằng <c>*</c>, <c>**</c>, <c>`</c>; dấu <c>_</c> không phải
    /// chữ nghiêng (skill hay có tên tham số như <c>x_mm</c>). <c>\*</c>, <c>\`</c>, <c>\\</c> là ký tự thường.
    /// </summary>
    public static class MdParser
    {
        private static readonly Regex Heading = new Regex(@"^(#{1,6})[ \t]+(.*?)[ \t]*#*[ \t]*$", RegexOptions.CultureInvariant);
        private static readonly Regex Bullet = new Regex(@"^([ \t]*)([-*+])[ \t]+(.*)$", RegexOptions.CultureInvariant);
        private static readonly Regex Ordered = new Regex(@"^([ \t]*)(\d{1,9})([.)])[ \t]+(.*)$", RegexOptions.CultureInvariant);
        private static readonly Regex Fence = new Regex(@"^[ ]{0,3}(`{3,}|~{3,})", RegexOptions.CultureInvariant);
        private static readonly Regex TableDelimiter = new Regex(@"^\s*\|?\s*:?-{3,}:?\s*(\|\s*:?-{3,}:?\s*)*\|?\s*$", RegexOptions.CultureInvariant);

        public static List<MdBlock> Parse(string markdown)
        {
            string[] lines = SkillDocument.NormalizeNewlines(markdown ?? string.Empty).Split('\n');
            var blocks = new List<MdBlock>();
            int i = 0;

            if (lines.Length > 0 && lines[0].TrimEnd() == "---")
            {
                int close = Array.FindIndex(lines, 1, l => l.TrimEnd() == "---");
                if (close > 0)
                {
                    blocks.Add(new MdFrontmatter(lines.Take(close + 1).Select(l => l.TrimEnd()).ToList()));
                    i = close + 1;
                }
            }

            var listStack = new List<(int Indent, int ContentColumn)>();
            while (i < lines.Length)
            {
                string line = lines[i];
                if (line.Trim().Length == 0)
                {
                    i++;
                    continue;
                }

                Match fence = Fence.Match(line);
                if (fence.Success)
                {
                    string marker = fence.Groups[1].Value;
                    var code = new List<string> { line.TrimEnd() };
                    i++;
                    while (i < lines.Length)
                    {
                        string inner = lines[i];
                        i++;
                        if (inner.TrimStart().StartsWith(marker.Substring(0, 3), StringComparison.Ordinal) && inner.Trim().Trim(marker[0]).Length == 0)
                        {
                            code.Add(inner.TrimEnd());
                            break;
                        }

                        code.Add(inner.TrimEnd());
                    }

                    blocks.Add(new MdCodeBlock(code));
                    listStack.Clear();
                    continue;
                }

                Match heading = Heading.Match(line);
                if (heading.Success && line.Length > 0 && line[0] == '#')
                {
                    blocks.Add(new MdHeading(heading.Groups[1].Value.Length, ParseInline(heading.Groups[2].Value)));
                    listStack.Clear();
                    i++;
                    continue;
                }

                if (IsTableRow(line) && i + 1 < lines.Length && TableDelimiter.IsMatch(lines[i + 1]))
                {
                    var rows = new List<IReadOnlyList<IReadOnlyList<MdRun>>> { SplitRow(line) };
                    i += 2;
                    while (i < lines.Length && IsTableRow(lines[i]))
                    {
                        rows.Add(SplitRow(lines[i]));
                        i++;
                    }

                    blocks.Add(new MdTable(rows));
                    listStack.Clear();
                    continue;
                }

                Match bullet = Bullet.Match(line);
                Match ordered = Ordered.Match(line);
                if ((bullet.Success && !IsThematicBreak(line)) || ordered.Success)
                {
                    bool isOrdered = !bullet.Success || IsThematicBreak(line);
                    Match m = isOrdered ? ordered : bullet;
                    int indent = Width(m.Groups[1].Value);
                    string text = isOrdered ? m.Groups[4].Value : m.Groups[3].Value;
                    int markerWidth = isOrdered ? m.Groups[2].Length + 2 : 2;
                    while (listStack.Count > 0 && indent < listStack[listStack.Count - 1].ContentColumn)
                    {
                        if (indent >= listStack[listStack.Count - 1].Indent)
                        {
                            // Cùng cấp với mục trên cùng của ngăn xếp.
                            listStack.RemoveAt(listStack.Count - 1);
                            break;
                        }

                        listStack.RemoveAt(listStack.Count - 1);
                    }

                    int level = listStack.Count;
                    listStack.Add((indent, indent + markerWidth));
                    int number = isOrdered ? int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : 0;

                    // Dòng viết tiếp của mục (thụt vào tới cột chữ của mục, không phải mục mới).
                    var itemText = new StringBuilder(text);
                    i++;
                    while (i < lines.Length && lines[i].Trim().Length > 0 && Width(LeadingWhitespace(lines[i])) >= indent + markerWidth
                        && !Bullet.IsMatch(lines[i]) && !Ordered.IsMatch(lines[i]) && !Fence.IsMatch(lines[i]))
                    {
                        itemText.Append('\n').Append(lines[i].Trim());
                        i++;
                    }

                    blocks.Add(new MdListItem(isOrdered, level, number, ParseInline(itemText.ToString())));
                    continue;
                }

                listStack.Clear();

                // Đoạn văn: các dòng liền nhau tới dòng trống hay khối khác.
                var paragraph = new StringBuilder(line.Trim());
                i++;
                while (i < lines.Length && lines[i].Trim().Length > 0 && !StartsBlock(lines, i))
                {
                    paragraph.Append('\n').Append(lines[i].Trim());
                    i++;
                }

                blocks.Add(new MdParagraph(ParseInline(paragraph.ToString())));
            }

            return blocks;
        }

        /// <summary>Định dạng trong dòng: <c>**đậm**</c>, <c>*nghiêng*</c>, <c>`mã`</c>; "\n" giữ làm xuống dòng.</summary>
        public static List<MdRun> ParseInline(string text)
        {
            var runs = new List<MdRun>();
            ParseInline(text ?? string.Empty, false, false, runs);
            return Merge(runs);
        }

        internal static List<MdRun> Merge(IEnumerable<MdRun> runs)
        {
            var merged = new List<MdRun>();

            // Nối chữ bằng StringBuilder: cộng chuỗi từng đoạn chậm theo bình phương khi một đoạn văn có hàng vạn đoạn cùng kiểu.
            var text = new StringBuilder();
            MdRun? pending = null;
            foreach (MdRun run in runs)
            {
                if (run.Text.Length == 0)
                {
                    continue;
                }

                if (pending != null && !pending.SameStyle(run))
                {
                    merged.Add(pending.Text.Length == text.Length ? pending : pending.WithText(text.ToString()));
                    text.Clear();
                }

                if (text.Length == 0)
                {
                    pending = run;
                }

                text.Append(run.Text);
            }

            if (pending != null)
            {
                merged.Add(pending.Text.Length == text.Length ? pending : pending.WithText(text.ToString()));
            }

            return merged;
        }

        private static void ParseInline(string text, bool bold, bool italic, List<MdRun> runs)
        {
            var plain = new StringBuilder();
            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                if (c == '\\' && i + 1 < text.Length && IsEscapable(text[i + 1]))
                {
                    plain.Append(text[i + 1]);
                    i += 2;
                    continue;
                }

                if (c == '`')
                {
                    int ticks = CountRun(text, i, '`');
                    int close = FindTicks(text, i + ticks, ticks);
                    if (close > 0)
                    {
                        Flush(plain, bold, italic, runs);
                        string inner = text.Substring(i + ticks, close - i - ticks);
                        if (ticks > 1 && inner.Length >= 2 && inner[0] == ' ' && inner[inner.Length - 1] == ' ')
                        {
                            inner = inner.Substring(1, inner.Length - 2);
                        }

                        runs.Add(new MdRun(inner, bold, italic, code: true));
                        i = close + ticks;
                        continue;
                    }

                    plain.Append(text, i, ticks);
                    i += ticks;
                    continue;
                }

                if (c == '*')
                {
                    int stars = CountRun(text, i, '*');
                    int open = stars >= 3 ? 3 : stars;
                    if (open == 3 && !bold && !italic)
                    {
                        int close = FindCloser(text, i + 3, "***");
                        if (close > 0)
                        {
                            Flush(plain, bold, italic, runs);
                            ParseInline(text.Substring(i + 3, close - i - 3), true, true, runs);
                            i = close + 3;
                            continue;
                        }
                    }

                    if (open >= 2 && !bold)
                    {
                        int close = FindCloser(text, i + 2, "**");
                        if (close > 0)
                        {
                            Flush(plain, bold, italic, runs);
                            ParseInline(text.Substring(i + 2, close - i - 2), true, italic, runs);
                            i = close + 2;
                            continue;
                        }
                    }

                    if (!italic)
                    {
                        int close = FindCloser(text, i + 1, "*");
                        if (close > 0)
                        {
                            Flush(plain, bold, italic, runs);
                            ParseInline(text.Substring(i + 1, close - i - 1), bold, true, runs);
                            i = close + 1;
                            continue;
                        }
                    }

                    plain.Append('*');
                    i++;
                    continue;
                }

                plain.Append(c);
                i++;
            }

            Flush(plain, bold, italic, runs);
        }

        /// <summary>Tìm dấu đóng: không đứng sau khoảng trắng, nội dung không rỗng và không bắt đầu bằng khoảng trắng.</summary>
        private static int FindCloser(string text, int start, string marker)
        {
            if (start >= text.Length || char.IsWhiteSpace(text[start]))
            {
                return -1;
            }

            int i = start;
            while (i < text.Length)
            {
                char c = text[i];
                if (c == '\\' && i + 1 < text.Length && IsEscapable(text[i + 1]))
                {
                    i += 2;
                    continue;
                }

                if (c == '`')
                {
                    int ticks = CountRun(text, i, '`');
                    int close = FindTicks(text, i + ticks, ticks);
                    i = close > 0 ? close + ticks : i + ticks;
                    continue;
                }

                if (c == '*')
                {
                    int stars = CountRun(text, i, '*');
                    if (i > start && !char.IsWhiteSpace(text[i - 1]))
                    {
                        if (marker.Length == 1 && stars == 1)
                        {
                            return i;
                        }

                        if (marker.Length == 2 && stars >= 2 && stars != 3)
                        {
                            return i;
                        }

                        if (marker.Length == 2 && stars == 3)
                        {
                            // "**đậm *nghiêng***": dấu nghiêng đóng trước, dấu đậm là hai dấu sau.
                            return i + 1;
                        }

                        if (marker.Length == 3 && stars == 3)
                        {
                            return i;
                        }
                    }

                    if (marker.Length == 1 && stars >= 2)
                    {
                        // Đậm lồng trong nghiêng: bỏ qua cặp ** bên trong.
                        int inner = FindCloser(text, i + 2, "**");
                        if (inner > 0)
                        {
                            i = inner + 2;
                            continue;
                        }
                    }

                    i += stars;
                    continue;
                }

                i++;
            }

            return -1;
        }

        private static int FindTicks(string text, int start, int ticks)
        {
            int i = start;
            while (i < text.Length)
            {
                if (text[i] == '`')
                {
                    int run = CountRun(text, i, '`');
                    if (run == ticks)
                    {
                        return i;
                    }

                    i += run;
                    continue;
                }

                i++;
            }

            return -1;
        }

        private static int CountRun(string text, int start, char c)
        {
            int n = 0;
            while (start + n < text.Length && text[start + n] == c)
            {
                n++;
            }

            return n;
        }

        internal static bool IsEscapable(char c) => c == '*' || c == '`' || c == '\\' || c == '|';

        private static void Flush(StringBuilder plain, bool bold, bool italic, List<MdRun> runs)
        {
            if (plain.Length > 0)
            {
                runs.Add(new MdRun(plain.ToString(), bold, italic));
                plain.Clear();
            }
        }

        private static bool StartsBlock(string[] lines, int i)
        {
            string line = lines[i];
            return Fence.IsMatch(line)
                || (line.Length > 0 && line[0] == '#' && Heading.IsMatch(line))
                || (Bullet.IsMatch(line) && !IsThematicBreak(line))
                || Ordered.IsMatch(line)
                || (IsTableRow(line) && i + 1 < lines.Length && TableDelimiter.IsMatch(lines[i + 1]));
        }

        private static bool IsThematicBreak(string line)
        {
            string compact = line.Replace(" ", string.Empty).Replace("\t", string.Empty);
            return compact.Length >= 3 && (compact.All(c => c == '-') || compact.All(c => c == '*'));
        }

        private static bool IsTableRow(string line)
        {
            string trimmed = line.Trim();
            return trimmed.Length >= 2 && trimmed[0] == '|' && trimmed.IndexOf('|', 1) > 0;
        }

        private static IReadOnlyList<IReadOnlyList<MdRun>> SplitRow(string line)
        {
            string trimmed = line.Trim();
            if (trimmed.StartsWith("|", StringComparison.Ordinal))
            {
                trimmed = trimmed.Substring(1);
            }

            if (trimmed.EndsWith("|", StringComparison.Ordinal) && !trimmed.EndsWith("\\|", StringComparison.Ordinal))
            {
                trimmed = trimmed.Substring(0, trimmed.Length - 1);
            }

            var cells = new List<IReadOnlyList<MdRun>>();
            var cell = new StringBuilder();
            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                if (c == '\\' && i + 1 < trimmed.Length && trimmed[i + 1] == '|')
                {
                    cell.Append("\\|");
                    i++;
                }
                else if (c == '|')
                {
                    cells.Add(ParseInline(cell.ToString().Trim()));
                    cell.Clear();
                }
                else
                {
                    cell.Append(c);
                }
            }

            cells.Add(ParseInline(cell.ToString().Trim()));
            return cells;
        }

        private static string LeadingWhitespace(string line)
        {
            int n = 0;
            while (n < line.Length && (line[n] == ' ' || line[n] == '\t'))
            {
                n++;
            }

            return line.Substring(0, n);
        }

        private static int Width(string whitespace)
        {
            int width = 0;
            foreach (char c in whitespace)
            {
                width = c == '\t' ? (width / 4 + 1) * 4 : width + 1;
            }

            return width;
        }
    }
}
