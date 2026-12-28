using System.Collections.Generic;
using System.Text;

namespace AIchatREVIT.Chat.Tables
{
    /// <summary>
    /// Đổi bảng thành chữ Markdown gọn để chèn vào tin nhắn: một dòng giới thiệu (nguồn, số dòng × số cột), bảng có dòng
    /// tiêu đề, rồi các lưu ý (đã cắt gì…). Claude không đọc được file trên máy (<c>--tools ""</c>), nên bảng đi trong tin
    /// nhắn và khách thấy đúng thứ được gửi. Quá <see cref="PromptLimits.MaxTableMarkdownChars"/> ký tự thì bỏ bớt dòng cuối,
    /// có lưu ý.
    /// </summary>
    public static class TableMarkdown
    {
        public static string Write(TableData table, string sourceName)
        {
            var notes = new List<string>(table.Notes);
            var rows = new List<string>();
            int budget = PromptLimits.MaxTableMarkdownChars;
            string header = Row(table.Header);
            var separator = new StringBuilder("|");
            for (int i = 0; i < table.ColumnCount; i++)
            {
                separator.Append(" --- |");
            }

            // Chừa chỗ cho dòng giới thiệu và lưu ý (mỗi lưu ý một dòng ngắn).
            int used = header.Length + separator.Length + 400 + (notes.Count + 1) * 200;
            int kept = 0;
            for (int r = 1; r < table.Rows.Count; r++)
            {
                string line = Row(table.Rows[r]);
                if (used + line.Length + 1 > budget)
                {
                    break;
                }

                rows.Add(line);
                used += line.Length + 1;
                kept++;
            }

            if (kept < table.DataRowCount)
            {
                notes.Add(ChatTexts.TableNoteTooLongForMessage(table.DataRowCount - kept));
            }

            var sb = new StringBuilder();
            sb.Append(ChatTexts.TableIntro(sourceName, kept, table.ColumnCount)).Append("\n\n");
            sb.Append(header).Append('\n').Append(separator).Append('\n');
            foreach (string line in rows)
            {
                sb.Append(line).Append('\n');
            }

            foreach (string note in notes)
            {
                sb.Append('\n').Append(ChatTexts.TableNotePrefix).Append(note);
            }

            return sb.ToString().TrimEnd('\n');
        }

        private static string Row(IReadOnlyList<string> cells)
        {
            var sb = new StringBuilder("|");
            foreach (string cell in cells)
            {
                sb.Append(' ').Append(Escape(cell)).Append(" |");
            }

            return sb.ToString();
        }

        /// <summary>
        /// Ô đã là một dòng (TableBuilder) và luôn có dấu cách hai bên; chỉ cần thoát dấu <c>|</c>. Dấu <c>\</c> đứng ngay trước
        /// <c>|</c> được nhân đôi trước, nếu không ô <c>x\|y</c> thành <c>x\\|y</c> và dấu <c>|</c> lại thành ranh giới cột (bước
        /// test N8). Dấu <c>\</c> ở chỗ khác giữ nguyên (đường dẫn Windows đọc như cũ).
        /// </summary>
        private static string Escape(string cell)
        {
            if (cell.IndexOf('|') < 0)
            {
                return cell;
            }

            var sb = new StringBuilder(cell.Length + 8);
            int backslashes = 0;
            foreach (char c in cell)
            {
                if (c == '\\')
                {
                    backslashes++;
                    sb.Append(c);
                    continue;
                }

                if (c == '|')
                {
                    sb.Append('\\', backslashes).Append("\\|");
                }
                else
                {
                    sb.Append(c);
                }

                backslashes = 0;
            }

            return sb.ToString();
        }
    }
}
