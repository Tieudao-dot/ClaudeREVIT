using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using AIchatREVIT.Chat.Projects;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Tokens;

namespace AIchatREVIT.PdfReader
{
    /// <summary>
    /// Ghi chú và đánh dấu (annotation) của một trang. Tự đọc mảng /Annots bằng token, KHÔNG dùng <c>page.GetAnnotations()</c>, và
    /// không bao giờ đụng vào hình vẽ sẵn (/AP): số mục, độ dài chữ và thời gian đều có trần. Gom trả lời, trạng thái và lời văn
    /// tiếng Việt là việc của add-in (<c>PdfComments</c>); ở đây chỉ đưa ra dữ liệu thô của từng mục.
    /// </summary>
    internal sealed class Markups
    {
        /// <summary>Giữa các trường của một bản ghi. Ký tự điều khiển trong chữ đã bị bỏ trước đó nên không giả được.</summary>
        internal const char Separator = '\u001F';

        private static readonly HashSet<string> Kinds = new HashSet<string>(StringComparer.Ordinal)
        {
            "Text", "FreeText", "Highlight", "Underline", "StrikeOut", "Squiggly", "Square", "Circle", "Polygon", "PolyLine", "Line",
            "Ink", "Stamp", "Caret", "FileAttachment", "Redact",
        };

        private static readonly Regex SheetCode = new Regex(@"^[A-Z]{1,4}[-._]?[0-9]{1,4}([-._/][0-9]{1,4}){0,2}[A-Z]?$", RegexOptions.CultureInvariant);

        private static readonly Regex SheetLabel = new Regex(
            @"(?<![a-z])(so (hieu )?ban ve|ban ve so|ky hieu (ban ve|bv)|kh ban ve|so bv|ma ban ve|sheet (no|number)|drawing (no|number)|dwg\.? ?(no|number))(?![a-z])",
            RegexOptions.CultureInvariant);

        private static readonly Regex Tags = new Regex("<[^<>]*>", RegexOptions.CultureInvariant);

        private readonly PdfDocument _document;
        private readonly Stopwatch _clock = new Stopwatch();
        private int _examined;
        private int _emitted;
        private int _chars;

        public Markups(PdfDocument document) => _document = document;

        /// <summary>
        /// Bản ghi của các ghi chú trên trang; <paramref name="truncated"/>: có mục bị bỏ (quá trần, quá giờ, hay mục hỏng).
        /// Trang dùng font cũ (<paramref name="legacy"/>) thì không lấy chữ của trang (chữ bị đánh dấu, chữ gần đó, số tờ).
        /// </summary>
        public List<string> Read(Page page, bool legacy, out bool truncated)
        {
            truncated = false;
            var records = new List<string>();
            if (!page.Dictionary.Data.TryGetValue("Annots", out IToken? raw) || !(Resolve(raw) is ArrayToken list))
            {
                return records;
            }

            _clock.Start();
            try
            {
                var found = new List<Markup>();
                var shxWords = new List<Spot>();

                // Mảng /Annots khai cùng một đối tượng hai lần vẫn chỉ là một góp ý.
                var listed = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < list.Data.Count; i++)
                {
                    if (_examined >= PdfCommentLimits.MaxExamined || _emitted + found.Count >= PdfCommentLimits.MaxMarkups
                        || _clock.ElapsedMilliseconds > PdfCommentLimits.TimeBudgetMilliseconds)
                    {
                        truncated = true;
                        break;
                    }

                    _examined++;
                    if (list.Data[i] is IndirectReferenceToken twice && !listed.Add(Key(twice.Data)))
                    {
                        continue;
                    }

                    try
                    {
                        Markup? markup = Parse(page, list.Data[i], i, shxWords);
                        if (markup != null)
                        {
                            found.Add(markup);
                            truncated |= markup.Unread;
                        }
                    }
                    catch (Exception ex) when (!(ex is OutOfMemoryException))
                    {
                        truncated = true;
                    }
                }

                if (found.Count == 0)
                {
                    return records;
                }

                PageText? text = null;
                string sheet = string.Empty;
                if (!legacy)
                {
                    try
                    {
                        text = new PageText(page, shxWords);
                        sheet = SheetNumber(text, page.Width, page.Height);
                    }
                    catch (Exception ex) when (!(ex is OutOfMemoryException))
                    {
                        text = null;
                    }
                }

                foreach (Markup markup in found)
                {
                    if (text != null && _clock.ElapsedMilliseconds <= PdfCommentLimits.TimeBudgetMilliseconds)
                    {
                        markup.Quoted = text.Quoted(markup.Quads);
                        markup.Nearby = text.Nearby(markup.Box, markup.Anchor, page.Width, page.Height);
                    }

                    string record = markup.Record(page, sheet);
                    if (_chars + record.Length > PdfCommentLimits.MaxTotalChars)
                    {
                        truncated = true;
                        break;
                    }

                    _chars += record.Length;
                    _emitted++;
                    records.Add(record);
                }

                return records;
            }
            finally
            {
                _clock.Stop();
            }
        }

        private Markup? Parse(Page page, IToken item, int index, List<Spot> shxWords)
        {
            string key = item is IndirectReferenceToken reference ? Key(reference.Data) : "d" + page.Number + "-" + index;
            if (!(Resolve(item) is DictionaryToken dictionary))
            {
                return null;
            }

            string kind = Name(dictionary, "Subtype");
            if (!Kinds.Contains(kind))
            {
                return null;
            }

            // Góp ý mà vị trí hỏng thì không đặt được lên tờ: báo "chưa lấy hết", không bỏ im.
            if (!TryBox(page, Get(dictionary, "Rect"), out Box box))
            {
                throw new FormatException();
            }

            string author = Field(Text(dictionary, "T"), PdfCommentLimits.MaxNameChars);
            string contents = Field(Text(dictionary, "Contents"), PdfCommentLimits.MaxTextChars);

            // AutoCAD ghi mỗi chữ nét SHX thành một khung có lời: là chữ của bản vẽ, không phải góp ý.
            if (author == "AutoCAD SHX Text")
            {
                if (contents.Length > 0 && shxWords.Count < 20000)
                {
                    shxWords.Add(new Spot(box.CenterX, box.CenterY, contents));
                }

                return null;
            }

            if (contents.Length == 0 && Text(dictionary, "RC") is string rich && rich.Length > 0)
            {
                contents = Field(FromRich(rich), PdfCommentLimits.MaxTextChars);
            }

            var markup = new Markup
            {
                Key = key,
                Parent = dictionary.Data.TryGetValue("IRT", out IToken? irt) && irt is IndirectReferenceToken parent ? Key(parent.Data) : string.Empty,
                Group = Name(dictionary, "RT") == "Group",
                Kind = kind,
                Intent = Field(Name(dictionary, "IT"), PdfCommentLimits.MaxNameChars),
                Id = Field(Text(dictionary, "NM"), PdfCommentLimits.MaxNameChars),
                Author = author,
                Created = Date(Text(dictionary, "CreationDate")),
                Modified = Date(Text(dictionary, "M")),
                StateModel = Field(Text(dictionary, "StateModel"), PdfCommentLimits.MaxNameChars),
                State = Field(Text(dictionary, "State"), PdfCommentLimits.MaxNameChars),
                Contents = contents,
                Box = box,
                Seed = Seed(dictionary),
            };

            // Cờ Hidden (2) và NoView (32): người xem không thấy trên tờ. Mục trạng thái của Acrobat vốn mang cờ này, add-in bỏ qua.
            if (Resolve(Get(dictionary, "F")) is NumericToken flags && flags.Data >= 0 && flags.Data <= int.MaxValue)
            {
                markup.Hidden = ((int)flags.Data & (2 | 32)) != 0;
            }

            // Lời chỉ nằm trong RC dạng luồng thì không đọc: phải nói là chưa lấy hết, không được coi là "không có lời".
            markup.Unread = contents.Length == 0 && Resolve(Get(dictionary, "RC")) is StreamToken;

            if (kind == "Stamp")
            {
                markup.Extra = Field(Name(dictionary, "Name"), PdfCommentLimits.MaxNameChars);
            }
            else if (kind == "FileAttachment" && Resolve(Get(dictionary, "FS")) is DictionaryToken file)
            {
                markup.Extra = Field(Text(file, "UF") ?? Text(file, "F"), PdfCommentLimits.MaxNameChars);
            }

            if (Resolve(Get(dictionary, "BE")) is DictionaryToken effect && Name(effect, "S") == "C")
            {
                markup.Cloud = true;
            }

            // Chú thích có đường dẫn: điểm đầu của /CL là mũi tên, tức chỗ được nhắc. /CL chỉ có nghĩa khi /IT là FreeTextCallout
            // (ISO 32000, bảng 174): có phần mềm ghi /CL thừa vào hộp chữ thường, theo đó thì vị trí nhảy ra góc tờ.
            if (markup.Intent == "FreeTextCallout" && Resolve(Get(dictionary, "CL")) is ArrayToken callout && callout.Data.Count >= 4
                && Number(callout.Data[0], out double tipX) && Number(callout.Data[1], out double tipY))
            {
                (markup.AnchorX, markup.AnchorY) = Display(page, tipX, tipY);
            }

            if (kind == "Highlight" || kind == "Underline" || kind == "StrikeOut" || kind == "Squiggly")
            {
                if (Resolve(Get(dictionary, "QuadPoints")) is ArrayToken quads && quads.Data.Count >= 8)
                {
                    int count = Math.Min(quads.Data.Count / 8, PdfCommentLimits.MaxQuads);
                    for (int q = 0; q < count; q++)
                    {
                        var corners = new double[8];
                        bool complete = true;
                        for (int c = 0; c < 8 && complete; c++)
                        {
                            complete = Number(quads.Data[q * 8 + c], out corners[c]);
                        }

                        if (complete)
                        {
                            markup.Quads.Add(Around(page, corners));
                        }
                    }
                }

                if (markup.Quads.Count == 0)
                {
                    markup.Quads.Add(box);
                }
            }

            return markup;
        }

        /// <summary>
        /// Phần riêng của mã ổn định khi không có /NM: khung theo toạ độ của file (0,1 điểm) và ngày tạo nguyên văn (tới giây), để
        /// thêm một góp ý sát bên cạnh không "lấy" mất mã của góp ý cũ.
        /// </summary>
        private string Seed(DictionaryToken dictionary)
        {
            var seed = new StringBuilder();
            if (Resolve(Get(dictionary, "Rect")) is ArrayToken rect)
            {
                foreach (IToken corner in rect.Data.Take(4))
                {
                    if (Number(corner, out double value))
                    {
                        seed.Append(value.ToString("0.#", CultureInfo.InvariantCulture)).Append(' ');
                    }
                }
            }

            return seed.Append(Field(Text(dictionary, "CreationDate"), PdfCommentLimits.MaxNameChars)).ToString();
        }

        // ---------------- toạ độ ----------------

        /// <summary>Từ toạ độ của file sang toạ độ trang như người xem thấy (đã trừ CropBox, đã xoay), cùng hệ với chữ của PdfPig.</summary>
        private static (double X, double Y) Display(Page page, double x, double y)
        {
            PdfRectangle crop = page.CropBox.Bounds;
            double width = Math.Abs(crop.Width);
            double height = Math.Abs(crop.Height);
            double u = x - Math.Min(crop.Left, crop.Right);
            double v = y - Math.Min(crop.Bottom, crop.Top);
            switch (((page.Rotation.Value % 360) + 360) % 360)
            {
                case 90: return (v, width - u);
                case 180: return (width - u, height - v);
                case 270: return (height - v, u);
                default: return (u, v);
            }
        }

        private static Box Around(Page page, double[] corners)
        {
            var box = new Box(double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);
            for (int i = 0; i + 1 < corners.Length; i += 2)
            {
                (double x, double y) = Display(page, corners[i], corners[i + 1]);
                box = new Box(Math.Min(box.Left, x), Math.Min(box.Bottom, y), Math.Max(box.Right, x), Math.Max(box.Top, y));
            }

            return box;
        }

        private bool TryBox(Page page, IToken? token, out Box box)
        {
            box = default;
            if (!(Resolve(token) is ArrayToken rect) || rect.Data.Count != 4)
            {
                return false;
            }

            var numbers = new double[4];
            for (int i = 0; i < 4; i++)
            {
                if (!Number(rect.Data[i], out numbers[i]))
                {
                    return false;
                }
            }

            box = Around(page, numbers);
            return true;
        }

        private bool Number(IToken token, out double value)
        {
            value = 0;
            if (!(Resolve(token) is NumericToken number) || double.IsNaN(number.Data) || Math.Abs(number.Data) > 1e7)
            {
                return false;
            }

            value = number.Data;
            return true;
        }

        // ---------------- đọc token ----------------

        private static string Key(IndirectReference reference) =>
            reference.ObjectNumber.ToString(CultureInfo.InvariantCulture) + "." + reference.Generation.ToString(CultureInfo.InvariantCulture);

        /// <summary>Đi theo tham chiếu gián tiếp, tối đa vài bậc (tham chiếu vòng không treo).</summary>
        private IToken? Resolve(IToken? token)
        {
            for (int depth = 0; depth < 8; depth++)
            {
                if (token is IndirectReferenceToken reference)
                {
                    token = _document.Structure.GetObject(reference.Data)?.Data;
                }
                else if (token is ObjectToken inner)
                {
                    token = inner.Data;
                }
                else
                {
                    return token;
                }
            }

            return null;
        }

        private static IToken? Get(DictionaryToken dictionary, string key) => dictionary.Data.TryGetValue(key, out IToken? value) ? value : null;

        private string Name(DictionaryToken dictionary, string key) => Resolve(Get(dictionary, key)) is NameToken name ? name.Data : string.Empty;

        /// <summary>Chuỗi chữ của PDF: UTF-16 hay UTF-8 có BOM, còn lại là PDFDocEncoding.</summary>
        private string? Text(DictionaryToken dictionary, string key)
        {
            switch (Resolve(Get(dictionary, key)))
            {
                case HexToken hex:
                    return PdfStrings.Decode(hex.Bytes.ToArray());
                case StringToken text:
                    // UTF-16 có BOM thì PdfPig đã giải mã; còn lại mỗi ký tự là một byte của file.
                    return text.EncodedWith == StringToken.Encoding.Utf16BE || text.EncodedWith == StringToken.Encoding.Utf16 || text.Data.Any(c => c > '\u00FF')
                        ? text.Data
                        : PdfStrings.Decode(text.Data.Select(c => (byte)c).ToArray());
                case NameToken name:
                    return name.Data;
                default:
                    return null;
            }
        }

        /// <summary>Cắt đúng độ dài, bỏ ký tự điều khiển (giữ xuống dòng), nửa cặp surrogate; chuẩn hoá NFC.</summary>
        internal static string Field(string? text, int max)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var kept = new StringBuilder(Math.Min(text!.Length, max));
            bool cut = false;
            for (int i = 0; i < text.Length; i++)
            {
                if (kept.Length >= max)
                {
                    cut = true;
                    break;
                }

                char c = text[i];
                if (c == '\r')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        continue;
                    }

                    c = '\n';
                }

                if (c == '\u001B')
                {
                    // Mã ngôn ngữ xen trong chuỗi UTF-16 (ESC .. ESC): không phải chữ.
                    int end = text.IndexOf('\u001B', i + 1);
                    if (end > i && end - i <= 8)
                    {
                        i = end;
                    }

                    continue;
                }

                if (c == '\t' || c == '\u2028' || c == '\u2029')
                {
                    c = c == '\t' ? ' ' : '\n';
                }

                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]) && (char.ConvertToUtf32(c, text[i + 1]) & 0xFFFE) != 0xFFFE)
                    {
                        kept.Append(c).Append(text[++i]);
                    }

                    continue;
                }

                if (char.IsSurrogate(c) || (char.IsControl(c) && c != '\n') || c >= 0xFFFE || (c >= 0xFDD0 && c <= 0xFDEF))
                {
                    continue;
                }

                kept.Append(c);
            }

            string result = AIchatREVIT.Skills.CombiningMarks.Limit(kept.ToString()).Normalize(NormalizationForm.FormC).Trim();
            return cut ? result + "…" : result;
        }

        private static string FromRich(string rich)
        {
            if (rich.Length > 4 * PdfCommentLimits.MaxTextChars)
            {
                rich = rich.Substring(0, 4 * PdfCommentLimits.MaxTextChars);
            }

            rich = rich.Replace("</p>", "\n").Replace("<br/>", "\n").Replace("<br />", "\n");
            return System.Net.WebUtility.HtmlDecode(Tags.Replace(rich, string.Empty));
        }

        /// <summary><c>D:YYYYMMDDHHmmSS…</c> thành <c>YYYY-MM-DD HH:mm</c>; không đúng dạng thì trống.</summary>
        private static string Date(string? value)
        {
            if (value == null)
            {
                return string.Empty;
            }

            string digits = new string((value.StartsWith("D:", StringComparison.Ordinal) ? value.Substring(2) : value).TakeWhile(c => c >= '0' && c <= '9').ToArray());
            if (digits.Length < 8)
            {
                return string.Empty;
            }

            string day = digits.Substring(0, 4) + "-" + digits.Substring(4, 2) + "-" + digits.Substring(6, 2);
            return digits.Length >= 12 ? day + " " + digits.Substring(8, 2) + ":" + digits.Substring(10, 2) : day;
        }

        // ---------------- số hiệu tờ ----------------

        /// <summary>
        /// Số hiệu tờ đọc từ khung tên: chỉ khi ở góc dưới hay dải bên phải có nhãn "Số bản vẽ", "Sheet No"… và đúng MỘT mã đứng
        /// ngay sau hay ngay dưới nhãn đó. Không chắc thì để trống.
        /// </summary>
        private static string SheetNumber(PageText text, double width, double height)
        {
            var found = new HashSet<string>(StringComparer.Ordinal);
            List<Spot> block = text.Words.Where(w => w.X >= 0.75 * width || (w.X >= 0.5 * width && w.Y <= 0.25 * height)).ToList();
            if (block.Count == 0 || block.Count > 2000)
            {
                return string.Empty;
            }

            foreach (List<Spot> line in Lines(block))
            {
                string joined = string.Empty;
                var ends = new List<int>();
                foreach (Spot word in line)
                {
                    joined += (joined.Length == 0 ? string.Empty : " ") + Fold(word.Text);
                    ends.Add(joined.Length);
                }

                foreach (Match label in SheetLabel.Matches(joined))
                {
                    int last = ends.FindIndex(e => e >= label.Index + label.Length);
                    int first = ends.FindIndex(e => e > label.Index);
                    if (last < 0 || first < 0)
                    {
                        continue;
                    }

                    Spot end = line[last];
                    double labelLeft = line[first].Left;
                    IEnumerable<Spot> after = line.Skip(last + 1).Where(w => w.Left - end.Right <= 0.2 * width);
                    IEnumerable<Spot> below = block.Where(w => w.Y < end.Y - 2 && end.Y - w.Y <= 40 && w.Right >= labelLeft - 10 && w.Left <= end.Right + 10);
                    foreach (Spot candidate in after.Concat(below))
                    {
                        string code = candidate.Text.Trim(':', ' ', '.').ToUpperInvariant();
                        if (SheetCode.IsMatch(code) && code.Length <= 20)
                        {
                            found.Add(code);
                        }
                    }

                    // Nhãn và mã dính liền một từ ("No:KT-01").
                    int colon = end.Text.LastIndexOf(':');
                    if (colon >= 0 && SheetCode.IsMatch(end.Text.Substring(colon + 1).ToUpperInvariant()))
                    {
                        found.Add(end.Text.Substring(colon + 1).ToUpperInvariant());
                    }
                }
            }

            return found.Count == 1 ? found.First() : string.Empty;
        }

        private static string Fold(string text)
        {
            var folded = new StringBuilder(text.Length);
            foreach (char c in text.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    folded.Append(c == 'đ' || c == 'Đ' ? 'd' : char.ToLowerInvariant(c));
                }
            }

            return folded.ToString().Replace(":", string.Empty);
        }

        /// <summary>Gom từ cùng dòng (cao độ lệch ít), trên xuống dưới, trái sang phải.</summary>
        internal static List<List<Spot>> Lines(IEnumerable<Spot> words)
        {
            var lines = new List<List<Spot>>();
            double y = double.MaxValue;
            foreach (Spot word in words.OrderByDescending(w => w.Y))
            {
                if (lines.Count == 0 || y - word.Y > 5)
                {
                    lines.Add(new List<Spot>());
                    y = word.Y;
                }

                lines[lines.Count - 1].Add(word);
            }

            foreach (List<Spot> line in lines)
            {
                line.Sort((a, b) => a.X.CompareTo(b.X));
            }

            return lines;
        }

        // ---------------- kiểu dữ liệu ----------------

        internal readonly struct Box
        {
            public Box(double left, double bottom, double right, double top)
            {
                Left = left;
                Bottom = bottom;
                Right = right;
                Top = top;
            }

            public double Left { get; }

            public double Bottom { get; }

            public double Right { get; }

            public double Top { get; }

            public double CenterX => (Left + Right) / 2;

            public double CenterY => (Bottom + Top) / 2;
        }

        internal readonly struct Spot
        {
            public Spot(double x, double y, string text, double left = double.NaN, double right = double.NaN, int order = 0,
                PdfPoint start = default, PdfPoint end = default, double size = 0)
            {
                Start = start;
                End = end;
                Size = size;
                X = x;
                Y = y;
                Text = text;
                Left = double.IsNaN(left) ? x : left;
                Right = double.IsNaN(right) ? x : right;
                Order = order;
            }

            public double X { get; }

            public double Y { get; }

            public double Left { get; }

            public double Right { get; }

            public int Order { get; }

            /// <summary>Đầu, cuối đường chân chữ và cỡ chữ (chỉ có ở từng chữ cái).</summary>
            public PdfPoint Start { get; }

            public PdfPoint End { get; }

            public double Size { get; }

            public string Text { get; }
        }

        /// <summary>Chữ của một trang, xếp theo cao độ để tìm trong một vùng mà không quét cả trang cho mỗi ghi chú.</summary>
        private sealed class PageText
        {
            private readonly Spot[] _words;
            private readonly Spot[] _letters;

            public PageText(Page page, List<Spot> extra)
            {
                var words = new List<Spot>(extra);
                if (page.Letters.Count > 0 && page.Letters.Count <= 200000)
                {
                    foreach (Word word in page.GetWords())
                    {
                        PdfRectangle box = word.BoundingBox;
                        string value = Field(word.Text, PdfCommentLimits.MaxNearbyChars);
                        if (value.Length > 0)
                        {
                            words.Add(new Spot(box.Centroid.X, box.Centroid.Y, value, Math.Min(box.Left, box.Right), Math.Max(box.Left, box.Right)));
                        }
                    }
                }

                var letters = new List<Spot>();
                for (int i = 0; i < page.Letters.Count; i++)
                {
                    Letter letter = page.Letters[i];
                    PdfPoint start = letter.StartBaseLine;
                    PdfPoint end = letter.EndBaseLine;

                    // Giữa chữ: giữa đường chân chữ, nhích lên khoảng một phần ba cỡ chữ theo hướng đứng của chữ.
                    double dx = end.X - start.X;
                    double dy = end.Y - start.Y;
                    double length = Math.Sqrt(dx * dx + dy * dy);
                    double up = 0.3 * letter.PointSize;
                    double x = (start.X + end.X) / 2 - (length > 0 ? dy / length * up : 0);
                    double y = (start.Y + end.Y) / 2 + (length > 0 ? dx / length * up : up);
                    letters.Add(new Spot(x, y, letter.Value ?? string.Empty, order: i, start: start, end: end, size: letter.PointSize));
                }

                Words = words;
                _words = words.OrderBy(w => w.Y).ToArray();
                _letters = letters.OrderBy(w => w.Y).ToArray();
            }

            public List<Spot> Words { get; }

            public string Quoted(List<Box> quads)
            {
                if (quads.Count == 0)
                {
                    return string.Empty;
                }

                var inside = new SortedDictionary<int, Spot>();
                foreach (Box quad in quads)
                {
                    for (int i = First(_letters, quad.Bottom - 1); i < _letters.Length && _letters[i].Y <= quad.Top + 1; i++)
                    {
                        if (_letters[i].X >= quad.Left - 0.5 && _letters[i].X <= quad.Right + 0.5 && inside.Count < 4 * PdfCommentLimits.MaxQuotedChars)
                        {
                            inside[_letters[i].Order] = _letters[i];
                        }
                    }
                }

                var text = new StringBuilder();
                Spot? previous = null;
                foreach (Spot letter in inside.Values)
                {
                    // Cách từ: đầu chữ này không nối tiếp cuối chữ trước (đúng cả chữ viết dọc).
                    if (previous is Spot before && text.Length > 0 && text[text.Length - 1] != ' '
                        && Math.Sqrt(Math.Pow(letter.Start.X - before.End.X, 2) + Math.Pow(letter.Start.Y - before.End.Y, 2)) > 0.2 * Math.Max(1, letter.Size))
                    {
                        text.Append(' ');
                    }

                    text.Append(letter.Text);
                    previous = letter;
                }

                return Field(Regex.Replace(text.ToString(), " {2,}", " "), PdfCommentLimits.MaxQuotedChars);
            }

            public string Nearby(Box box, (double X, double Y)? anchor, double width, double height)
            {
                double margin = Math.Max(36, 0.03 * Math.Sqrt(width * width + height * height));
                (double X, double Y) at = anchor ?? (box.CenterX, box.CenterY);
                Box area = anchor == null
                    ? new Box(box.Left - margin, box.Bottom - margin, box.Right + margin, box.Top + margin)
                    : new Box(at.X - margin, at.Y - margin, at.X + margin, at.Y + margin);
                var close = new List<Spot>();
                for (int i = First(_words, area.Bottom); i < _words.Length && _words[i].Y <= area.Top && close.Count < 5000; i++)
                {
                    if (_words[i].Right >= area.Left && _words[i].Left <= area.Right)
                    {
                        close.Add(_words[i]);
                    }
                }

                List<Spot> nearest = close.OrderBy(w => (w.X - at.X) * (w.X - at.X) + (w.Y - at.Y) * (w.Y - at.Y))
                    .Take(PdfCommentLimits.MaxNearbyWords).ToList();
                return Field(string.Join(" ", Lines(nearest).SelectMany(l => l).Select(w => w.Text)), PdfCommentLimits.MaxNearbyChars);
            }

            private static int First(Spot[] sorted, double y)
            {
                int low = 0;
                int high = sorted.Length;
                while (low < high)
                {
                    int middle = (low + high) / 2;
                    if (sorted[middle].Y < y)
                    {
                        low = middle + 1;
                    }
                    else
                    {
                        high = middle;
                    }
                }

                return low;
            }
        }

        private sealed class Markup
        {
            public string Key = string.Empty;
            public string Parent = string.Empty;
            public bool Group;
            public string Kind = string.Empty;
            public string Intent = string.Empty;
            public bool Cloud;
            public string Id = string.Empty;
            public string Author = string.Empty;
            public string Created = string.Empty;
            public string Modified = string.Empty;
            public string StateModel = string.Empty;
            public string State = string.Empty;
            public string Extra = string.Empty;
            public string Contents = string.Empty;
            public string Quoted = string.Empty;
            public string Nearby = string.Empty;
            public Box Box;
            public string Seed = string.Empty;
            public bool Hidden;
            public bool Unread;
            public double AnchorX = double.NaN;
            public double AnchorY = double.NaN;
            public readonly List<Box> Quads = new List<Box>();

            public (double X, double Y)? Anchor => double.IsNaN(AnchorX) ? ((double, double)?)null : (AnchorX, AnchorY);

            /// <summary>Thứ tự trường: xem <c>PdfComments.Fields</c>.</summary>
            public string Record(Page page, string sheet)
            {
                int Percent(double value, double whole) => whole <= 0 ? 0 : (int)Math.Round(Math.Max(0, Math.Min(1, value / whole)) * 100);
                (double x, double y) = Anchor ?? (Box.CenterX, Box.CenterY);
                string[] fields =
                {
                    Key, Parent, Group ? "G" : string.Empty, Kind, Cloud || Intent.Contains("Cloud") ? "Cloud" : Intent, Id, Author, Created, Modified,
                    StateModel, State, Percent(x, page.Width).ToString(CultureInfo.InvariantCulture),
                    Percent(page.Height - y, page.Height).ToString(CultureInfo.InvariantCulture), sheet, Extra, Contents, Quoted, Nearby,
                    Seed, Hidden ? "H" : string.Empty,
                };
                return string.Join(Separator.ToString(), fields);
            }
        }
    }
}
