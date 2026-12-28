using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace AIchatREVIT.Chat.Tables
{
    /// <summary>
    /// Đọc bảng dạng chữ: file CSV / TXT (dấu phẩy, chấm phẩy hoặc tab) và chữ dán từ Excel (Excel chép bảng thành chữ cách
    /// nhau bằng tab, ô có xuống dòng nằm trong ngoặc kép). Theo RFC 4180: ô trong ngoặc kép, <c>""</c> là một dấu ngoặc
    /// kép, xuống dòng trong ngoặc kép thuộc về ô.
    /// </summary>
    /// <remarks>
    /// Dấu phân cách tự đoán: chọn dấu cho nhiều dòng có cùng số cột (hơn 1) nhất; bằng nhau thì ưu tiên tab, rồi chấm phẩy
    /// (Excel máy đặt kiểu Việt Nam lưu CSV bằng chấm phẩy vì dấu phẩy là dấu thập phân), rồi dấu phẩy. Với file chấm phẩy
    /// hoặc tab, số kiểu <c>6000,5</c> (chỉ một dấu phẩy, không có dấu chấm) đổi thành <c>6000.5</c> và có lưu ý, để Claude
    /// không đọc nhầm; số kiểu <c>1.234,5</c> giữ nguyên vì không chắc dấu chấm là gì.
    /// </remarks>
    public static class DelimitedTableReader
    {
        private static readonly char[] Candidates = { '\t', ';', ',' };
        private static readonly Regex DecimalComma = new Regex(@"^[+-]?\d+,\d+$", RegexOptions.CultureInvariant);

        /// <summary>Đọc file CSV / TXT. Chỉ nhận UTF-8 (có hoặc không BOM) hoặc UTF-16 có BOM.</summary>
        public static TableData Read(byte[] content)
        {
            if (content == null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            return Parse(Decode(content), null);
        }

        /// <summary>Đọc chữ (đã giải mã). <paramref name="delimiter"/> null thì tự đoán.</summary>
        public static TableData Parse(string text, char? delimiter)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            return Build(text, delimiter ?? Guess(text), false)!;
        }

        /// <summary>
        /// Chữ vừa dán có phải bảng chép từ Excel không: có tab, ít nhất 2 dòng, mọi dòng cùng số cột (ít nhất 2). Không phải
        /// thì trả false (khung chat dán nguyên chữ như thường).
        /// </summary>
        public static bool TryParsePasted(string? text, out TableData? table)
        {
            table = null;
            if (string.IsNullOrEmpty(text) || text!.IndexOf('\t') < 0 || text.Length > PromptLimits.MaxTableFileBytes)
            {
                return false;
            }

            try
            {
                table = Build(text, '\t', true);
                return table != null;
            }
            catch (TableException)
            {
                return false;
            }
        }

        /// <summary>
        /// Một lượt duyệt chữ: tách bản ghi, đổi dấu phẩy thập phân, gom bảng. <paramref name="pasted"/>: chữ dán, phải là bảng
        /// (mọi dòng có chữ cùng số cột, ít nhất 2 cột, ít nhất 2 dòng); lệch thì trả null ngay. Chữ dán xử lý trên luồng giao
        /// diện, nên chỉ duyệt một lần và không làm sạch các dòng sau giới hạn (bước test N8: dán 5 MB từng mất hơn 1 giây).
        /// </summary>
        private static TableData? Build(string text, char chosen, bool pasted)
        {
            var builder = new TableBuilder();
            bool convertedDecimal = false;
            int columns = -1;
            int rows = 0;
            foreach (List<string> record in Records(text, chosen))
            {
                if (pasted)
                {
                    if (!record.Any(c => c.Trim().Length > 0))
                    {
                        continue;
                    }

                    if (columns < 0)
                    {
                        columns = record.Count;
                        if (columns < 2)
                        {
                            return null;
                        }
                    }
                    else if (record.Count != columns)
                    {
                        return null;
                    }

                    rows++;
                }

                if (chosen != ',' && !builder.IsFull)
                {
                    for (int i = 0; i < record.Count; i++)
                    {
                        string cell = record[i].Trim();
                        if (DecimalComma.IsMatch(cell))
                        {
                            record[i] = cell.Replace(',', '.');
                            convertedDecimal = true;
                        }
                    }
                }

                builder.AddRow(record);
            }

            if (pasted && rows < 2)
            {
                return null;
            }

            if (convertedDecimal)
            {
                builder.AddNote(ChatTexts.TableNoteDecimalComma);
            }

            return builder.Build();
        }

        /// <summary>UTF-8 (có / không BOM) hoặc UTF-16 có BOM; byte không hợp lệ thì báo lưu lại bằng "CSV UTF-8".</summary>
        internal static string Decode(byte[] content)
        {
            if (content.Length >= 2 && content[0] == 0xFF && content[1] == 0xFE)
            {
                return Strict(new UnicodeEncoding(false, false, true), content, 2);
            }

            if (content.Length >= 2 && content[0] == 0xFE && content[1] == 0xFF)
            {
                return Strict(new UnicodeEncoding(true, false, true), content, 2);
            }

            int skip = content.Length >= 3 && content[0] == 0xEF && content[1] == 0xBB && content[2] == 0xBF ? 3 : 0;
            if (Array.IndexOf(content, (byte)0) >= 0)
            {
                // Không có BOM mà có byte 0: file nhị phân (hay .xlsx đổi đuôi), không phải chữ.
                throw new TableException(ChatTexts.TableNotText);
            }

            return Strict(new UTF8Encoding(false, true), content, skip);
        }

        private static string Strict(Encoding encoding, byte[] content, int skip)
        {
            try
            {
                return encoding.GetString(content, skip, content.Length - skip);
            }
            catch (DecoderFallbackException)
            {
                throw new TableException(ChatTexts.TableNotUtf8);
            }
        }

        internal static char Guess(string text, CancellationToken token = default)
        {
            char best = ',';
            int bestScore = 0;
            foreach (char candidate in Candidates)
            {
                List<int> counts = Records(text, candidate, token).Take(PromptLimits.DelimiterSampleRecords)
                    .Where(r => r.Any(c => c.Trim().Length > 0)).Select(r => r.Count).ToList();
                if (counts.Count == 0)
                {
                    continue;
                }

                int mode = counts.GroupBy(c => c).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).First().Key;
                int score = mode > 1 ? counts.Count(c => c == mode) : 0;
                if (score > bestScore)
                {
                    best = candidate;
                    bestScore = score;
                }
            }

            return best;
        }

        /// <summary>Tách bản ghi theo RFC 4180 (CRLF, LF hoặc CR kết thúc dòng ngoài ngoặc kép).</summary>
        internal static IEnumerable<List<string>> Records(string text, char delimiter, CancellationToken token = default)
        {
            var record = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            bool any = false;

            // Ô đang gom (ngoài ngoặc kép) mới toàn khoảng trắng. Giữ bằng cờ: xét lại cả ô ở mỗi dấu ngoặc kép làm file có dãy
            // dài dấu ngoặc kép chậm theo bình phương (0,5 MB mất hơn một phút).
            bool blank = true;
            int i = 0;
            while (i < text.Length)
            {
                // Đường đọc của thư mục dự án huỷ được cả giữa một bản ghi rất dài.
                token.ThrowIfCancellationRequested();
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            cell.Append('"');
                            blank = false;
                            i += 2;
                            continue;
                        }

                        quoted = false;
                        i++;
                        continue;
                    }

                    cell.Append(c);
                    blank = blank && char.IsWhiteSpace(c);
                    i++;
                    continue;
                }

                if (c == '"' && blank)
                {
                    cell.Clear();
                    quoted = true;
                    any = true;
                    i++;
                    continue;
                }

                if (c == delimiter)
                {
                    record.Add(cell.ToString());
                    cell.Clear();
                    blank = true;
                    any = true;
                    i++;
                    continue;
                }

                if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }

                    i++;
                    record.Add(cell.ToString());
                    cell.Clear();
                    blank = true;
                    yield return record;
                    record = new List<string>();
                    any = false;
                    continue;
                }

                cell.Append(c);
                blank = blank && char.IsWhiteSpace(c);
                any = true;
                i++;
            }

            if (any || cell.Length > 0 || record.Count > 0)
            {
                record.Add(cell.ToString());
                yield return record;
            }
        }
    }
}
