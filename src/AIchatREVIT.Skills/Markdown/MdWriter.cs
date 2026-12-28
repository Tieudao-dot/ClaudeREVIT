using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;

namespace AIchatREVIT.Skills.Markdown
{
    /// <summary>
    /// Viết <see cref="MdBlock"/> thành Markdown dạng chuẩn của add-in: khối cách nhau một dòng trống, mục danh sách liền
    /// nhau, danh sách chấm dùng "- ", danh sách số đánh lại 1, 2, 3…, mục con thụt tới cột chữ của mục cha, bảng dạng
    /// <c>| a | b |</c>. Markdown đã ở dạng chuẩn thì đọc rồi viết lại ra đúng như cũ.
    /// </summary>
    public static class MdWriter
    {
        public static string Write(IEnumerable<MdBlock> blocks) => Write(blocks, int.MaxValue, default);

        /// <summary>Như <see cref="Write(IEnumerable{MdBlock})"/>, dừng được và không viết quá <paramref name="maxChars"/> ký tự.</summary>
        internal static string Write(IEnumerable<MdBlock> blocks, int maxChars, CancellationToken token)
        {
            var output = new StringBuilder();
            MdBlock? previous = null;
            var columns = new List<int>();
            var numbers = new List<int>();
            bool? topOrdered = null;

            foreach (MdBlock block in blocks)
            {
                // Mục cấp ngoài cùng đổi kiểu (số ↔ gạch đầu dòng) là danh sách mới: cách một dòng trống để đọc lại ra đúng.
                bool listContinues = block is MdListItem current && previous is MdListItem
                    && !(current.Level == 0 && topOrdered.HasValue && topOrdered.Value != current.Ordered);
                if (output.Length > 0)
                {
                    output.Append(listContinues ? "\n" : "\n\n");
                }

                switch (block)
                {
                    case MdFrontmatter front:
                        output.Append(string.Join("\n", front.Lines));
                        break;
                    case MdHeading heading:
                        output.Append('#', heading.Level).Append(' ').Append(Inline(heading.Runs));
                        break;
                    case MdCodeBlock code:
                        output.Append(string.Join("\n", code.Lines));
                        if (code.Lines.Count > 0 && !IsFenceClose(code.Lines))
                        {
                            output.Append('\n').Append(FenceOf(code.Lines[0]));
                        }

                        break;
                    case MdTable table:
                        WriteTable(table, output, maxChars, token);
                        break;
                    case MdListItem item:
                        if (!listContinues)
                        {
                            columns.Clear();
                            numbers.Clear();
                        }

                        if (item.Level == 0 || !listContinues)
                        {
                            topOrdered = item.Ordered;
                        }

                        WriteItem(item, columns, numbers, output);
                        break;
                    case MdParagraph paragraph:
                        output.Append(Inline(paragraph.Runs));
                        break;
                }

                previous = block;
                Guard(output, maxChars, token);
            }

            // Văn bản kết thúc bằng một dấu xuống dòng, như SKILL.md do add-in ghi.
            if (output.Length > 0)
            {
                output.Append('\n');
            }

            return output.ToString();
        }

        private static void WriteItem(MdListItem item, List<int> columns, List<int> numbers, StringBuilder output)
        {
            int level = Math.Min(item.Level, columns.Count);
            while (columns.Count > level + 1)
            {
                columns.RemoveAt(columns.Count - 1);
                numbers.RemoveAt(numbers.Count - 1);
            }

            int indent = level == 0 ? 0 : columns[level - 1];
            int number = 0;
            if (item.Ordered)
            {
                if (columns.Count == level + 1 && numbers[level] > 0)
                {
                    number = numbers[level] + 1;
                }
                else
                {
                    number = item.Number > 0 ? item.Number : 1;
                }
            }

            string marker = item.Ordered ? number.ToString(CultureInfo.InvariantCulture) + ". " : "- ";
            if (columns.Count == level + 1)
            {
                columns[level] = indent + marker.Length;
                numbers[level] = item.Ordered ? number : 0;
            }
            else
            {
                columns.Add(indent + marker.Length);
                numbers.Add(item.Ordered ? number : 0);
            }

            string pad = new string(' ', indent + marker.Length);
            string text = Inline(item.Runs).Replace("\n", "\n" + pad);
            output.Append(' ', indent).Append(marker).Append(text);
        }

        private static void Guard(StringBuilder output, int maxChars, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (output.Length > maxChars)
            {
                throw new SkillException(SkillErrors.DocxTooLarge);
            }
        }

        private static void WriteTable(MdTable table, StringBuilder output, int maxChars, CancellationToken token)
        {
            int width = table.Rows.Count == 0 ? 0 : table.Rows.Max(r => r.Count);
            for (int r = 0; r < table.Rows.Count; r++)
            {
                if (r > 0)
                {
                    output.Append('\n');
                }

                IReadOnlyList<IReadOnlyList<MdRun>> row = table.Rows[r];
                output.Append('|');
                for (int c = 0; c < width; c++)
                {
                    string cell = c < row.Count ? Inline(row[c], inTable: true).Replace("\n", " ") : string.Empty;
                    output.Append(' ').Append(cell).Append(cell.Length > 0 ? " |" : "|");
                    Guard(output, maxChars, token);
                }

                if (r == 0)
                {
                    output.Append("\n|");
                    for (int c = 0; c < width; c++)
                    {
                        output.Append(" --- |");
                    }
                }
            }
        }

        /// <summary>
        /// Viết các run thành Markdown trong dòng. Đậm / nghiêng mở đóng theo kiểu ngăn xếp; khoảng trắng ở rìa đoạn đậm /
        /// nghiêng (hay gặp ở chữ lấy từ Word) đưa ra ngoài dấu để Markdown còn hiểu đúng.
        /// </summary>
        public static string Inline(IReadOnlyList<MdRun> runs, bool inTable = false)
        {
            var output = new StringBuilder();
            var open = new List<char>(); // 'b' hoặc 'i', theo thứ tự mở
            foreach (MdRun original in MdParser.Merge(runs))
            {
                MdRun run = original;
                string text = run.Text;

                // Khoảng trắng ở rìa: viết ở ngoài dấu đậm / nghiêng.
                string lead = string.Empty;
                string trail = string.Empty;
                if ((run.Bold || run.Italic) && !run.Code)
                {
                    int start = 0;
                    while (start < text.Length && char.IsWhiteSpace(text[start]))
                    {
                        start++;
                    }

                    int end = text.Length;
                    while (end > start && char.IsWhiteSpace(text[end - 1]))
                    {
                        end--;
                    }

                    lead = text.Substring(0, start);
                    trail = text.Substring(end);
                    text = text.Substring(start, end - start);
                }

                if (text.Length == 0)
                {
                    CloseAll(open, output);
                    output.Append(Escape(lead + trail, inTable));
                    continue;
                }

                bool wantBold = run.Bold;
                bool wantItalic = run.Italic;

                // Đóng dấu không còn cần (và mọi dấu mở sau nó).
                int keep = 0;
                while (keep < open.Count && ((open[keep] == 'b' && wantBold) || (open[keep] == 'i' && wantItalic)))
                {
                    keep++;
                }

                if (lead.Length > 0)
                {
                    keep = 0;
                }

                for (int k = open.Count - 1; k >= keep; k--)
                {
                    output.Append(open[k] == 'b' ? "**" : "*");
                    open.RemoveAt(k);
                }

                output.Append(Escape(lead, inTable));
                if (wantBold && !open.Contains('b'))
                {
                    output.Append("**");
                    open.Add('b');
                }

                if (wantItalic && !open.Contains('i'))
                {
                    output.Append('*');
                    open.Add('i');
                }

                output.Append(run.Code ? CodeSpan(text) : Escape(text, inTable));
                if (trail.Length > 0)
                {
                    CloseAll(open, output);
                    output.Append(Escape(trail, inTable));
                }
            }

            CloseAll(open, output);
            return output.ToString();
        }

        private static void CloseAll(List<char> open, StringBuilder output)
        {
            for (int k = open.Count - 1; k >= 0; k--)
            {
                output.Append(open[k] == 'b' ? "**" : "*");
            }

            open.Clear();
        }

        private static string CodeSpan(string text)
        {
            int longest = 0;
            int current = 0;
            foreach (char c in text)
            {
                current = c == '`' ? current + 1 : 0;
                longest = Math.Max(longest, current);
            }

            string ticks = new string('`', longest + 1);
            bool pad = longest > 0 && (text.StartsWith("`", StringComparison.Ordinal) || text.EndsWith("`", StringComparison.Ordinal));
            return ticks + (pad ? " " + text + " " : text) + ticks;
        }

        /// <summary>Chữ thường: thêm "\" trước "*", "`" (và "\" đứng trước chúng) để không thành định dạng.</summary>
        internal static string Escape(string text, bool inTable = false)
        {
            var output = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '*' || c == '`' || (inTable && c == '|'))
                {
                    output.Append('\\').Append(c);
                }
                else if (c == '\\' && i + 1 < text.Length && MdParser.IsEscapable(text[i + 1]))
                {
                    output.Append("\\\\");
                }
                else if (c == '\\' && i + 1 == text.Length)
                {
                    output.Append('\\');
                }
                else
                {
                    output.Append(c);
                }
            }

            return output.ToString();
        }

        private static bool IsFenceClose(IReadOnlyList<string> lines)
        {
            if (lines.Count < 2)
            {
                return false;
            }

            string fence = FenceOf(lines[0]);
            string last = lines[lines.Count - 1].Trim();
            return last.Length >= 3 && last.Trim(fence[0]).Length == 0;
        }

        private static string FenceOf(string open)
        {
            string trimmed = open.TrimStart();
            char c = trimmed.Length > 0 && trimmed[0] == '~' ? '~' : '`';
            int n = 0;
            while (n < trimmed.Length && trimmed[n] == c)
            {
                n++;
            }

            return new string(c, Math.Max(3, n));
        }
    }
}
