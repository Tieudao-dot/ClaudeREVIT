using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using AIchatREVIT.Skills;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Đọc đầu ra của chương trình đọc PDF (định dạng ở <c>AIchatREVIT.PdfReader/Program.cs</c>). Đầu ra coi là không tin cậy:
    /// sai định dạng ở bất kỳ đâu (kể cả thiếu dòng "end" vì sập giữa chừng) thì cả file bị bỏ; ký tự điều khiển trong chữ đổi
    /// thành U+FFFD (bộ nhận chữ rác vẫn thấy), giới hạn dấu chồng và chuẩn hoá NFC lại.
    /// </summary>
    internal static class PdfHelperOutput
    {
        private const int MaxPages = 100000;
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        /// <summary>
        /// Dòng trong chữ của trang giống hệt tiêu đề trang (<c>## Trang 7</c>): thêm <c>\</c> đằng trước, để tài liệu không giả
        /// được số trang mà trợ lý ghi khi trích. Chỉ xét dấu <c>#</c> đầu dòng.
        /// </summary>
        private static readonly Regex FakeHeading = new Regex(
            "(?=#)(?<=(?:^|[\n\u2028\u2029])[\\p{Zs}\t]*)(?=#+[\\p{Zs}\t]*(?:Trang[\\p{Zs}\t]*[0-9]|Góp ý trên PDF))",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        public static DocumentContent Parse(byte[] output, CancellationToken token)
        {
            try
            {
                return ParseStrict(output, token);
            }
            catch (Exception ex) when (ex is FormatException || ex is ArgumentException || ex is OverflowException)
            {
                return DocumentContent.Unreadable(ReadReason.ReaderFailed);
            }
        }

        private static DocumentContent ParseStrict(byte[] output, CancellationToken token)
        {
            int position = 0;
            Expect(Line(output, ref position), "AICHATPDF 1");
            string status = Line(output, ref position);
            if (status != "status ok")
            {
                ReadReason reason = status == "status password" ? ReadReason.Protected
                    : status == "status damaged" ? ReadReason.Damaged
                    : status == "status toobig" ? ReadReason.TooLarge
                    : throw new FormatException();
                End(output, ref position);
                return DocumentContent.Unreadable(reason);
            }

            string[] header = Line(output, ref position).Split(' ');
            if (header.Length != 2 || header[0] != "pages")
            {
                throw new FormatException();
            }

            int pages = Number(header[1], 0, MaxPages);
            var text = new StringBuilder();
            var images = new List<int>();
            var empty = new List<int>();
            var failed = new List<int>();
            long chars = 0; // chữ của các trang, không tính tiêu đề: đếm giống chương trình phụ
            int page = 0;
            int lastText = 0;
            int legacyPage = 0;
            bool legacy = false;
            bool cut = false;
            var markups = new List<PdfMarkup>();
            bool markupsCut = false;
            long markupChars = 0;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                string line = Line(output, ref position);
                if (line == "end")
                {
                    break;
                }

                string[] parts = line.Split(' ');
                if (cut || parts.Length < 2 || parts[0].Length != 1 || parts.Length != (parts[0] == "T" || parts[0] == "M" ? 3 : 2))
                {
                    throw new FormatException();
                }

                // Ghi chú đứng ngay sau mục của chính trang đó.
                if (parts[0] == "M" || parts[0] == "X")
                {
                    if (page == 0 || legacyPage != 0 || Number(parts[1], page, page) != page)
                    {
                        throw new FormatException();
                    }

                    if (parts[0] == "X")
                    {
                        markupsCut = true;
                        continue;
                    }

                    int size = Number(parts[2], 1, output.Length - position - 1);
                    string record = StrictUtf8.GetString(output, position, size);
                    position += size;
                    markupChars += record.Length;
                    string[] values = record.Split('\u001F');
                    if (output[position++] != (byte)'\n' || values.Length != PdfMarkup.Fields || markups.Count >= PdfCommentLimits.MaxMarkups
                        || markupChars > PdfCommentLimits.MaxTotalChars)
                    {
                        throw new FormatException();
                    }

                    markups.Add(new PdfMarkup { Page = page, Values = Array.ConvertAll(values, Clean) });
                    continue;
                }

                // Mỗi trang đúng một mục, theo thứ tự; "L" đứng ngay trước mục của trang đó.
                int number = Number(parts[1], page + 1, page + 1);
                if (number > pages || (legacyPage != 0 && legacyPage != number))
                {
                    throw new FormatException();
                }

                if (parts[0] == "L")
                {
                    if (legacyPage != 0)
                    {
                        throw new FormatException();
                    }

                    legacyPage = number;
                    legacy = true;
                    continue;
                }

                legacyPage = 0;
                page = number;
                switch (parts[0])
                {
                    case "I":
                        images.Add(number);
                        break;
                    case "E":
                        empty.Add(number);
                        break;
                    case "F":
                        failed.Add(number);
                        break;
                    case "C":
                        cut = true;
                        break;
                    case "T":
                        int length = Number(parts[2], 1, output.Length - position - 1);
                        string body = Clean(StrictUtf8.GetString(output, position, length));
                        position += length;
                        if (output[position++] != (byte)'\n')
                        {
                            throw new FormatException();
                        }

                        chars += body.Length;
                        if (chars > ProjectLimits.MaxExtractedChars)
                        {
                            throw new FormatException();
                        }

                        if (text.Length > 0)
                        {
                            text.Append('\n');
                        }

                        text.Append("## ").Append(ProjectTexts.PdfPage(number)).Append('\n').Append(FakeHeading.Replace(body, "\\")).Append('\n');
                        lastText = number;
                        break;
                    default:
                        throw new FormatException();
                }
            }

            if (position != output.Length || legacyPage != 0 || (!cut && page != pages))
            {
                throw new FormatException();
            }

            DocumentContent content;
            if (legacy)
            {
                content = DocumentContent.Unreadable(ReadReason.SuspectFont);
            }
            else
            {
                ReadNotes notes = ReadNotes.CheckOriginal
                    | (images.Count > 0 ? ReadNotes.ImageOnlyPages : 0)
                    | (failed.Count > 0 ? ReadNotes.FailedPages : 0)
                    | (empty.Count > 0 ? ReadNotes.EmptyPages : 0)
                    | (cut ? ReadNotes.CutShort : 0);
                content = lastText > 0 ? DocumentContent.FromText(text.ToString(), notes)
                    : DocumentContent.Unreadable(failed.Count > 0 && images.Count == 0 ? ReadReason.Damaged : ReadReason.NoText);
            }

            content.PageCount = pages;
            content.ImageOnlyPages = images;
            content.EmptyPages = empty;
            content.FailedPages = failed;
            content.LastPage = cut ? page - 1 : 0;
            content.Markups = markups;
            // Dừng giữa chừng vì quá nhiều chữ thì góp ý của các trang sau cũng chưa đọc, dù phần đã đọc không có góp ý nào.
            content.CommentsTruncated = markupsCut || cut;
            content.LegacyPages = legacy;
            return content;
        }

        private static string Clean(string text)
        {
            var clean = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r')
                {
                    continue;
                }

                bool pair = char.IsHighSurrogate(c);
                int code = pair ? char.ConvertToUtf32(c, text[i + 1]) : c;
                if ((char.IsControl(c) && c != '\n' && c != '\t') || (code & 0xFFFE) == 0xFFFE || (code >= 0xFDD0 && code <= 0xFDEF))
                {
                    clean.Append('\uFFFD');
                }
                else
                {
                    clean.Append(c);
                    if (pair)
                    {
                        clean.Append(text[i + 1]);
                    }
                }

                i += pair ? 1 : 0;
            }

            return CombiningMarks.Limit(clean.ToString()).Normalize(NormalizationForm.FormC);
        }

        private static void End(byte[] output, ref int position)
        {
            Expect(Line(output, ref position), "end");
            if (position != output.Length)
            {
                throw new FormatException();
            }
        }

        private static void Expect(string actual, string expected)
        {
            if (actual != expected)
            {
                throw new FormatException();
            }
        }

        private static int Number(string digits, int min, int max)
        {
            if (!int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int value) || value < min || value > max)
            {
                throw new FormatException();
            }

            return value;
        }

        /// <summary>Một dòng đánh dấu (ngắn, ASCII, kết thúc bằng LF).</summary>
        private static string Line(byte[] output, ref int position)
        {
            int length = Array.IndexOf(output, (byte)'\n', position, Math.Min(64, output.Length - position));
            if (length < 0)
            {
                throw new FormatException();
            }

            length -= position;
            string line = Encoding.ASCII.GetString(output, position, length);
            position += length + 1;
            return line;
        }
    }
}
