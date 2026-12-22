using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace AIchatREVIT.Chat.Markdown
{
    /// <summary>
    /// Bộ đọc markdown tối giản, tự viết (không thư viện ngoài), đủ cho câu trả lời trong khung chat:
    /// đoạn văn, tiêu đề (#, ##, ###), danh sách gạch đầu dòng và đánh số (lùi vào nhiều mức), khối mã ```, bảng (khi bật),
    /// chữ đậm, nghiêng, mã trong dòng, liên kết (hiện chữ kèm địa chỉ, không bấm được).
    /// Không bao giờ ném lỗi: chữ không hiểu thì hiện nguyên văn. Khối mã chưa đóng (đang hiện dần) vẫn hiện là mã.
    /// </summary>
    public static class MarkdownParser
    {
        private const int MaxListLevel = 3;
        private const int MaxHeadingLevel = 3;

        private static readonly Regex HeadingRegex = new Regex(@"^ {0,3}(#{1,6})[ \t]+(.*?)(?:[ \t]+#+)?[ \t]*$", RegexOptions.CultureInvariant);
        private static readonly Regex BulletRegex = new Regex(@"^([ \t]*)([-*+])[ \t]+(.*)$", RegexOptions.CultureInvariant);
        private static readonly Regex OrderedRegex = new Regex(@"^([ \t]*)(\d{1,9})([.)])[ \t]+(.*)$", RegexOptions.CultureInvariant);

        public const string BulletMarker = "•";

        private static readonly Regex TableDelimiterCellRegex = new Regex(@"^:?-+:?$", RegexOptions.CultureInvariant);

        /// <param name="text">Chữ markdown.</param>
        /// <param name="tables">
        /// Nhận bảng (đợt UX 3, ý 1). Chỉ khung chat bật cho câu trả lời; nơi khác (vd xuất PDF skill) giữ nguyên như trước.
        /// </param>
        public static IReadOnlyList<MarkdownBlock> Parse(string? text, bool tables = false)
        {
            var blocks = new List<MarkdownBlock>();
            if (string.IsNullOrEmpty(text))
            {
                return blocks;
            }

            string[] lines = text!.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var paragraph = new List<string>();
            PendingListItem? listItem = null;
            List<string>? code = null;
            string codeLanguage = string.Empty;
            int codeIndent = 0;
            string codeFence = string.Empty;

            void FlushParagraph()
            {
                if (paragraph.Count > 0)
                {
                    blocks.Add(MarkdownBlock.Paragraph(ParseLines(paragraph)));
                    paragraph.Clear();
                }
            }

            void FlushListItem()
            {
                if (listItem != null)
                {
                    blocks.Add(MarkdownBlock.ListItem(listItem.Level, listItem.Marker, ParseLines(listItem.Lines)));
                    listItem = null;
                }
            }

            for (int index = 0; index < lines.Length; index++)
            {
                string line = lines[index];
                if (code != null)
                {
                    if (IsClosingFence(line, codeFence))
                    {
                        blocks.Add(MarkdownBlock.CodeBlock(string.Join("\n", code), codeLanguage));
                        code = null;
                    }
                    else
                    {
                        code.Add(RemoveIndent(line, codeIndent));
                    }

                    continue;
                }

                string trimmed = line.Trim();
                if (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
                {
                    FlushParagraph();
                    FlushListItem();
                    codeFence = FenceOf(trimmed);
                    codeLanguage = trimmed.Substring(codeFence.Length).Trim();
                    codeIndent = IndentWidth(line);
                    code = new List<string>();
                    continue;
                }

                if (trimmed.Length == 0)
                {
                    FlushParagraph();
                    FlushListItem();
                    continue;
                }

                Match heading = HeadingRegex.Match(line);
                if (heading.Success)
                {
                    FlushParagraph();
                    FlushListItem();
                    int level = Math.Min(heading.Groups[1].Value.Length, MaxHeadingLevel);
                    blocks.Add(MarkdownBlock.Heading(level, ParseInlines(heading.Groups[2].Value)));
                    continue;
                }

                Match bullet = BulletRegex.Match(line);
                Match ordered = bullet.Success ? Match.Empty : OrderedRegex.Match(line);
                if (bullet.Success || ordered.Success)
                {
                    FlushParagraph();
                    FlushListItem();
                    Match m = bullet.Success ? bullet : ordered;
                    int level = Math.Min(IndentWidth(m.Groups[1].Value) / 2, MaxListLevel);
                    string marker = bullet.Success ? BulletMarker : ordered.Groups[2].Value + ordered.Groups[3].Value;
                    string content = bullet.Success ? bullet.Groups[3].Value : ordered.Groups[4].Value;
                    listItem = new PendingListItem(level, marker);
                    listItem.Lines.Add(content);
                    continue;
                }

                if (tables && TryReadTable(lines, index, out MarkdownTable? table, out int lastLine))
                {
                    FlushParagraph();
                    FlushListItem();
                    blocks.Add(MarkdownBlock.TableBlock(table!));
                    index = lastLine;
                    continue;
                }

                if (listItem != null)
                {
                    // Dòng tiếp theo của cùng một mục danh sách (lùi vào hoặc viết liền).
                    listItem.Lines.Add(trimmed);
                    continue;
                }

                paragraph.Add(line);
            }

            if (code != null)
            {
                // Khối mã chưa đóng: câu trả lời đang hiện dần, hoặc người viết quên đóng.
                blocks.Add(MarkdownBlock.CodeBlock(string.Join("\n", code), codeLanguage));
            }

            FlushParagraph();
            FlushListItem();
            return blocks;
        }

        /// <summary>
        /// Bảng kiểu GitHub: dòng tiêu đề có dấu |, dòng kế là dòng gạch (|---|---|) cùng số ô, rồi các hàng còn dấu |.
        /// Số ô không khớp thì không phải bảng (hiện nguyên văn). Hàng thiếu ô được bù ô trống; hàng thừa ô thì phần thừa gộp
        /// vào ô cuối để không mất chữ. Hàng và cột vượt giới hạn chỉ đếm, không phân tích.
        /// </summary>
        private static bool TryReadTable(string[] lines, int start, out MarkdownTable? table, out int lastLine)
        {
            table = null;
            lastLine = start;
            if (start + 1 >= lines.Length || !HasPipe(lines[start]) || !HasPipe(lines[start + 1]))
            {
                return false;
            }

            List<string> delimiter = SplitCells(lines[start + 1]);
            foreach (string cell in delimiter)
            {
                if (!TableDelimiterCellRegex.IsMatch(cell))
                {
                    return false;
                }
            }

            List<string> header = SplitCells(lines[start]);
            if (header.Count != delimiter.Count)
            {
                return false;
            }

            int columns = Math.Min(header.Count, Ux3Limits.TableMaxColumns);
            var headerCells = new List<IReadOnlyList<MarkdownInline>>(columns);
            for (int c = 0; c < columns; c++)
            {
                headerCells.Add(ParseInlines(header[c]));
            }

            var rows = new List<IReadOnlyList<IReadOnlyList<MarkdownInline>>>();
            int hiddenRows = 0;
            int i = start + 2;
            for (; i < lines.Length && IsTableRow(lines[i]); i++)
            {
                if (rows.Count >= Ux3Limits.TableMaxRows)
                {
                    hiddenRows++;
                    continue;
                }

                List<string> cells = SplitCells(lines[i]);
                if (cells.Count > header.Count && header.Count <= Ux3Limits.TableMaxColumns)
                {
                    cells[columns - 1] = string.Join(" | ", cells.GetRange(columns - 1, cells.Count - columns + 1));
                }

                var row = new List<IReadOnlyList<MarkdownInline>>(columns);
                for (int c = 0; c < columns; c++)
                {
                    row.Add(ParseInlines(c < cells.Count ? cells[c] : string.Empty));
                }

                rows.Add(row);
            }

            table = new MarkdownTable(headerCells, rows, hiddenRows, header.Count - columns);
            lastLine = i - 1;
            return true;
        }

        private static bool IsTableRow(string line)
        {
            string trimmed = line.Trim();
            return trimmed.Length > 0
                && !trimmed.StartsWith("```", StringComparison.Ordinal)
                && !trimmed.StartsWith("~~~", StringComparison.Ordinal)
                && !HeadingRegex.IsMatch(line)
                && !BulletRegex.IsMatch(line)
                && HasPipe(trimmed);
        }

        private static bool HasPipe(string line)
        {
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] == '|' && !IsEscapedAt(line, i))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Ký tự ở <paramref name="index"/> có số lẻ dấu \ đứng ngay trước.</summary>
        private static bool IsEscapedAt(string line, int index)
        {
            int slashes = 0;
            while (index - slashes - 1 >= 0 && line[index - slashes - 1] == '\\')
            {
                slashes++;
            }

            return slashes % 2 == 1;
        }

        private static List<string> SplitCells(string line)
        {
            string trimmed = line.Trim();
            int from = trimmed.StartsWith("|", StringComparison.Ordinal) ? 1 : 0;
            int to = trimmed.Length;
            if (to > from && trimmed[to - 1] == '|' && !IsEscapedAt(trimmed, to - 1))
            {
                to--;
            }

            var cells = new List<string>();
            int cellStart = from;
            for (int i = from; i <= to; i++)
            {
                if (i == to || (trimmed[i] == '|' && !IsEscapedAt(trimmed, i)))
                {
                    // "\|" là dấu gạch đứng trong ô, kể cả trong `mã`.
                    cells.Add(trimmed.Substring(cellStart, i - cellStart).Replace("\\|", "|").Trim());
                    cellStart = i + 1;
                }
            }

            return cells;
        }

        /// <summary>Đọc chữ đậm, nghiêng, mã trong một dòng.</summary>
        public static IReadOnlyList<MarkdownInline> ParseInlines(string text)
        {
            var output = new List<MarkdownInline>();
            ParseInlinesInto(text ?? string.Empty, false, false, output);
            return Merge(output);
        }

        private static IReadOnlyList<MarkdownInline> ParseLines(List<string> lines)
        {
            var output = new List<MarkdownInline>();
            for (int i = 0; i < lines.Count; i++)
            {
                if (i > 0)
                {
                    output.Add(MarkdownInline.Break());
                }

                ParseInlinesInto(lines[i].Trim(), false, false, output);
            }

            return Merge(output);
        }

        private static void ParseInlinesInto(string text, bool bold, bool italic, List<MarkdownInline> output)
        {
            var buffer = new StringBuilder();

            void FlushText()
            {
                if (buffer.Length > 0)
                {
                    output.Add(new MarkdownInline(MarkdownInlineKind.Text, buffer.ToString(), bold, italic));
                    buffer.Clear();
                }
            }

            // Chỗ đã tìm mà không thấy ký hiệu đóng: từ đó về sau cũng không có, khỏi tìm lại. Không có cái này thì chữ
            // có rất nhiều dấu * lẻ (vd "*a *a *a …") làm mỗi dấu quét lại tới cuối dòng: chậm theo bình phương độ dài,
            // treo luồng giao diện của Revit vài giây với câu trả lời dài.
            // Chỉ số: 0 '*', 1 "**", 2 '_', 3 "__".
            int[] noEmphasisCloseFrom = { int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue };
            int noLinkFrom = int.MaxValue;

            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];

                if (c == '\\' && i + 1 < text.Length && IsEscapable(text[i + 1]))
                {
                    buffer.Append(text[i + 1]);
                    i += 2;
                    continue;
                }

                if (c == '`')
                {
                    int run = RunLength(text, i, '`');
                    int close = FindBacktickClose(text, i + run, run);
                    if (close > 0)
                    {
                        FlushText();
                        string content = text.Substring(i + run, close - i - run);
                        if (content.Length >= 2 && content[0] == ' ' && content[content.Length - 1] == ' ' && content.Trim().Length > 0)
                        {
                            content = content.Substring(1, content.Length - 2);
                        }

                        output.Add(new MarkdownInline(MarkdownInlineKind.Code, content, bold, italic));
                        i = close + run;
                        continue;
                    }

                    buffer.Append(text, i, run);
                    i += run;
                    continue;
                }

                if (c == '*' || c == '_')
                {
                    bool isDouble = i + 1 < text.Length && text[i + 1] == c;
                    int width = isDouble ? 2 : 1;
                    int contentStart = i + width;
                    bool opens = contentStart < text.Length
                        && !char.IsWhiteSpace(text[contentStart])
                        && !(c == '_' && i > 0 && char.IsLetterOrDigit(text[i - 1]));
                    int kind = (c == '*' ? 0 : 2) + (isDouble ? 1 : 0);
                    if (opens && contentStart < noEmphasisCloseFrom[kind])
                    {
                        int close = FindEmphasisClose(text, contentStart, c, isDouble);
                        if (close < 0)
                        {
                            noEmphasisCloseFrom[kind] = contentStart;
                        }

                        if (close > contentStart)
                        {
                            FlushText();
                            string inner = text.Substring(contentStart, close - contentStart);
                            ParseInlinesInto(inner, bold || isDouble, italic || !isDouble, output);
                            i = close + width;
                            continue;
                        }
                    }

                    buffer.Append(text, i, width);
                    i += width;
                    continue;
                }

                if (c == '[' && i < noLinkFrom)
                {
                    int textEnd = text.IndexOf("](", i + 1, StringComparison.Ordinal);
                    int urlEnd = textEnd > i ? text.IndexOf(')', textEnd + 2) : -1;
                    if (textEnd < 0 || urlEnd < 0)
                    {
                        // Không còn "](" hoặc ")" phía sau: mọi dấu [ sau cũng không thành liên kết.
                        noLinkFrom = i;
                    }

                    if (textEnd > i + 1 && urlEnd > textEnd + 2)
                    {
                        FlushText();
                        string label = text.Substring(i + 1, textEnd - i - 1);
                        string url = text.Substring(textEnd + 2, urlEnd - textEnd - 2).Trim();
                        ParseInlinesInto(label, bold, italic, output);
                        output.Add(new MarkdownInline(MarkdownInlineKind.Text, " (" + url + ")", bold, italic));
                        i = urlEnd + 1;
                        continue;
                    }
                }

                buffer.Append(c);
                i++;
            }

            FlushText();
        }

        private static int FindEmphasisClose(string text, int start, char delimiter, bool isDouble)
        {
            int j = start;
            while (j < text.Length)
            {
                char c = text[j];
                if (c == '\\')
                {
                    j += 2;
                    continue;
                }

                if (c == '`')
                {
                    int run = RunLength(text, j, '`');
                    int close = FindBacktickClose(text, j + run, run);
                    j = close > 0 ? close + run : j + run;
                    continue;
                }

                if (c == delimiter)
                {
                    bool here2 = j + 1 < text.Length && text[j + 1] == delimiter;
                    bool afterNonSpace = !char.IsWhiteSpace(text[j - 1]);
                    if (isDouble && here2 && afterNonSpace && j > start)
                    {
                        return j;
                    }

                    if (!isDouble && !here2 && afterNonSpace && j > start)
                    {
                        bool closesWord = delimiter != '_' || j + 1 >= text.Length || !char.IsLetterOrDigit(text[j + 1]);
                        if (closesWord)
                        {
                            return j;
                        }
                    }

                    // Bỏ qua cặp ký hiệu đôi khi đang tìm ký hiệu đơn (vd *nghiêng **đậm** nghiêng*).
                    j += here2 ? 2 : 1;
                    continue;
                }

                j++;
            }

            return -1;
        }

        private static int FindBacktickClose(string text, int start, int run)
        {
            int j = start;
            while (j < text.Length)
            {
                if (text[j] == '`')
                {
                    int length = RunLength(text, j, '`');
                    if (length == run)
                    {
                        return j;
                    }

                    j += length;
                    continue;
                }

                j++;
            }

            return -1;
        }

        private static IReadOnlyList<MarkdownInline> Merge(List<MarkdownInline> inlines)
        {
            var merged = new List<MarkdownInline>(inlines.Count);
            foreach (MarkdownInline inline in inlines)
            {
                if (inline.Kind == MarkdownInlineKind.Text && inline.Text.Length == 0)
                {
                    continue;
                }

                int last = merged.Count - 1;
                if (last >= 0
                    && inline.Kind == MarkdownInlineKind.Text
                    && merged[last].Kind == MarkdownInlineKind.Text
                    && merged[last].Bold == inline.Bold
                    && merged[last].Italic == inline.Italic)
                {
                    merged[last] = new MarkdownInline(MarkdownInlineKind.Text, merged[last].Text + inline.Text, inline.Bold, inline.Italic);
                }
                else
                {
                    merged.Add(inline);
                }
            }

            return merged;
        }

        private static bool IsClosingFence(string line, string fence)
        {
            string trimmed = line.Trim();
            if (trimmed.Length < fence.Length || trimmed[0] != fence[0])
            {
                return false;
            }

            int run = RunLength(trimmed, 0, fence[0]);
            return run >= fence.Length && run == trimmed.Length;
        }

        private static string FenceOf(string trimmed) => new string(trimmed[0], RunLength(trimmed, 0, trimmed[0]));

        private static int RunLength(string text, int start, char c)
        {
            int n = 0;
            while (start + n < text.Length && text[start + n] == c)
            {
                n++;
            }

            return n;
        }

        private static int IndentWidth(string text)
        {
            int width = 0;
            foreach (char c in text)
            {
                if (c == ' ')
                {
                    width++;
                }
                else if (c == '\t')
                {
                    width += 4;
                }
                else
                {
                    break;
                }
            }

            return width;
        }

        private static string RemoveIndent(string line, int indent)
        {
            int i = 0;
            while (i < line.Length && i < indent && line[i] == ' ')
            {
                i++;
            }

            return line.Substring(i);
        }

        private static bool IsEscapable(char c) => "\\`*_[]()#+-.!>~|{}".IndexOf(c) >= 0;

        private sealed class PendingListItem
        {
            public PendingListItem(int level, string marker)
            {
                Level = level;
                Marker = marker;
            }

            public int Level { get; }

            public string Marker { get; }

            public List<string> Lines { get; } = new List<string>();
        }
    }
}
