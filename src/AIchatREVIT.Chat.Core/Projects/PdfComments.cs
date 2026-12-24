using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Một góp ý (ghi chú / đánh dấu) trên PDF, đã gom trả lời và trạng thái. Dữ liệu có cấu trúc để việc B1 (theo dõi góp ý đã sửa
    /// chưa) dùng lại: lấy ở <see cref="DocumentContent.Comments"/>, so bằng <see cref="Id"/>. Mọi chữ ở đây là dữ liệu từ file,
    /// đã bỏ ký tự điều khiển; không phải lời sai bảo.
    /// </summary>
    public sealed class PdfComment
    {
        /// <summary>
        /// Mã ổn định <c>GY-xxxxxxxx</c>: theo tên riêng của ghi chú (/NM) nếu có, nên giữ nguyên khi người góp ý xuất lại PDF;
        /// không có thì theo trang, loại, vị trí, người viết, ngày tạo và lời.
        /// </summary>
        public string Id { get; internal set; } = string.Empty;

        /// <summary>Số trang, từ 1.</summary>
        public int Page { get; internal set; }

        /// <summary>Số hiệu tờ đọc từ khung tên; trống là không chắc.</summary>
        public string SheetNumber { get; internal set; } = string.Empty;

        /// <summary>Loại theo file: Text, FreeText, Highlight, Square, Polygon, Ink, Stamp…</summary>
        public string Kind { get; internal set; } = string.Empty;

        /// <summary>/IT của file; "Cloud" là đám mây.</summary>
        public string Intent { get; internal set; } = string.Empty;

        /// <summary>Vị trí trên tờ như người xem thấy: phần trăm từ mép trái và mép trên.</summary>
        public int X { get; internal set; }

        public int Y { get; internal set; }

        public string Author { get; internal set; } = string.Empty;

        /// <summary><c>yyyy-MM-dd HH:mm</c> theo giờ ghi trong file (không đổi múi giờ).</summary>
        public string Date { get; internal set; } = string.Empty;

        /// <summary>Trạng thái duyệt người góp ý đặt: Accepted, Rejected, Cancelled, Completed, None, hay tên riêng của phần mềm.</summary>
        public string State { get; internal set; } = string.Empty;

        public string StateBy { get; internal set; } = string.Empty;

        /// <summary>Lời góp ý; trống là đánh dấu không có lời.</summary>
        public string Text { get; internal set; } = string.Empty;

        /// <summary>Tên dấu (Stamp) hay tên file đính kèm.</summary>
        public string Extra { get; internal set; } = string.Empty;

        /// <summary>Chữ của bản vẽ bị tô / gạch.</summary>
        public string Quoted { get; internal set; } = string.Empty;

        /// <summary>Chữ của bản vẽ gần chỗ đánh dấu.</summary>
        public string Nearby { get; internal set; } = string.Empty;

        /// <summary>Lời bị giữ lại vì là font cũ.</summary>
        public bool Withheld { get; internal set; }

        /// <summary>Ghi chú mang cờ ẩn (Hidden / NoView): người xem PDF không thấy trên tờ.</summary>
        public bool Hidden { get; internal set; }

        public IReadOnlyList<PdfComment> Replies => ReplyList;

        internal List<PdfComment> ReplyList { get; } = new List<PdfComment>();
    }

    /// <summary>Một bản ghi thô của chương trình đọc PDF (một mục /Annots).</summary>
    internal sealed class PdfMarkup
    {
        /// <summary>Số trường, đúng thứ tự của <c>Markups.Markup.Record</c>.</summary>
        internal const int Fields = 20;

        public int Page;
        public string[] Values = new string[0];

        public string Key => Values[0];
        public string Parent => Values[1];
        public bool Group => Values[2] == "G";
        public string Kind => Values[3];
        public string Intent => Values[4];
        public string Name => Values[5];
        public string Author => Values[6];
        public string Created => Values[7];
        public string Modified => Values[8];
        public string StateModel => Values[9];
        public string State => Values[10];
        public string X => Values[11];
        public string Y => Values[12];
        public string Sheet => Values[13];
        public string Extra => Values[14];
        public string Contents => Values[15];
        public string Quoted => Values[16];
        public string Nearby => Values[17];
        public string Seed => Values[18];
        public bool Hidden => Values[19] == "H";
    }

    /// <summary>Dựng góp ý từ bản ghi thô và viết thành chữ cho trợ lý.</summary>
    internal static class PdfComments
    {
        /// <summary>Gom trạng thái, nhóm, trả lời. Kết quả theo trang rồi theo thứ tự trong file.</summary>
        public static List<PdfComment> Build(IReadOnlyList<PdfMarkup> markups, CancellationToken token)
        {
            var byKey = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < markups.Count; i++)
            {
                if (!byKey.ContainsKey(markups[i].Key))
                {
                    byKey.Add(markups[i].Key, i);
                }
            }

            bool IsState(PdfMarkup m) => m.State.Length > 0 && m.StateModel.Length > 0;

            // Mục mà mỗi mục trỏ tới; bỏ qua các mục trạng thái ở giữa (đổi trạng thái lần sau trỏ vào lần trước).
            int[] parent = new int[markups.Count];
            for (int i = 0; i < markups.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                int at = byKey.TryGetValue(markups[i].Parent, out int direct) && direct != i ? direct : -1;
                var seen = new HashSet<int> { i };
                while (at >= 0 && IsState(markups[at]) && seen.Add(at))
                {
                    at = byKey.TryGetValue(markups[at].Parent, out int next) ? next : -1;
                }

                parent[i] = at >= 0 && IsState(markups[at]) ? -1 : at;
            }

            var comments = new PdfComment?[markups.Count];
            for (int i = 0; i < markups.Count; i++)
            {
                if (!IsState(markups[i]))
                {
                    comments[i] = Create(markups[i]);
                }
            }

            // Trạng thái: lần đặt mới nhất (theo ngày, rồi theo thứ tự trong file). "Marked" chỉ là ô đánh dấu đã xem, bỏ qua.
            foreach (var state in markups.Select((m, i) => (m, i)).Where(p => IsState(p.m) && p.m.StateModel != "Marked" && parent[p.i] >= 0)
                .OrderBy(p => Latest(p.m), StringComparer.Ordinal).ThenBy(p => p.i))
            {
                PdfComment target = comments[parent[state.i]]!;
                target.State = ProjectIdeas.OneLine(state.m.State);
                target.StateBy = Name(state.m.Author);
            }

            // Vòng trả lời (A trả lời B, B trả lời A): cắt ở một mục để không mất mục nào.
            var done = new HashSet<int>();
            for (int i = 0; i < markups.Count; i++)
            {
                var path = new HashSet<int>();
                int at = i;
                while (at >= 0 && !done.Contains(at))
                {
                    if (!path.Add(at))
                    {
                        parent[at] = -1;
                        break;
                    }

                    at = parent[at];
                }

                done.UnionWith(path);
            }

            // Mục cùng nhóm (/RT /Group, vd gạch ngang kèm dấu chèn): gộp vào mục chính.
            var merged = new int[markups.Count];
            for (int i = 0; i < markups.Count; i++)
            {
                merged[i] = i;
            }

            int Resolve(int i)
            {
                while (merged[i] != i)
                {
                    i = merged[i] = merged[merged[i]];
                }

                return i;
            }

            for (int i = 0; i < markups.Count; i++)
            {
                if (comments[i] == null || !markups[i].Group || parent[i] < 0)
                {
                    continue;
                }

                int main = Resolve(parent[i]);
                if (main == i)
                {
                    continue;
                }

                PdfComment to = comments[main]!;
                PdfComment from = comments[i]!;
                if (from.Text.Length > 0 && from.Text != to.Text)
                {
                    to.Text = to.Text.Length == 0 ? from.Text : to.Text + " / " + from.Text;
                }

                to.Quoted = to.Quoted.Length == 0 ? from.Quoted : to.Quoted;
                to.Nearby = to.Nearby.Length == 0 ? from.Nearby : to.Nearby;
                if (to.State.Length == 0)
                {
                    to.State = from.State;
                    to.StateBy = from.StateBy;
                }

                merged[i] = main;
                comments[i] = null;
            }

            var roots = new List<PdfComment>();
            foreach (int i in Enumerable.Range(0, markups.Count).Where(i => comments[i] != null)
                .OrderBy(i => markups[i].Page).ThenBy(i => i))
            {
                int up = parent[i] < 0 ? -1 : Resolve(parent[i]);

                // Trả lời xếp phẳng dưới góp ý gốc.
                var seen = new HashSet<int> { i };
                while (up >= 0 && parent[up] >= 0 && seen.Add(up))
                {
                    int next = Resolve(parent[up]);
                    if (next == up)
                    {
                        break;
                    }

                    up = next;
                }

                if (up < 0 || up == i || comments[up] == null)
                {
                    roots.Add(comments[i]!);
                }
                else
                {
                    comments[up]!.ReplyList.Add(comments[i]!);
                }
            }

            var ids = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (PdfComment comment in roots.SelectMany(r => new[] { r }.Concat(r.Replies)))
            {
                ids.TryGetValue(comment.Id, out int count);
                ids[comment.Id] = count + 1;
                if (count > 0)
                {
                    comment.Id += "-" + (count + 1).ToString(CultureInfo.InvariantCulture);
                }
            }

            foreach (PdfComment root in roots)
            {
                List<PdfComment> ordered = root.ReplyList.OrderBy(r => r.Date, StringComparer.Ordinal).ToList();
                root.ReplyList.Clear();
                root.ReplyList.AddRange(ordered);
            }

            return roots;
        }

        private static string Latest(PdfMarkup markup) => markup.Modified.Length > 0 ? markup.Modified : markup.Created;

        /// <summary>Tên người nằm giữa dòng đầu mục, các phần cách nhau bằng "·": tên không được mang dấu đó mà giả trạng thái.</summary>
        private static string Name(string author) => ProjectIdeas.OneLine(author).Replace('\u00B7', '-');

        private static PdfComment Create(PdfMarkup markup)
        {
            int Percent(string value) => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n <= 100 ? n : 0;
            var comment = new PdfComment
            {
                Page = markup.Page,
                Kind = markup.Kind,
                Intent = markup.Intent,
                SheetNumber = ProjectIdeas.OneLine(markup.Sheet),
                X = Percent(markup.X),
                Y = Percent(markup.Y),
                Author = Name(markup.Author),
                Hidden = markup.Hidden,
                Date = ProjectIdeas.OneLine(markup.Created.Length > 0 ? markup.Created : markup.Modified),
                Text = ProjectIdeas.OneLine(markup.Contents),
                Extra = ProjectIdeas.OneLine(markup.Extra),
                Quoted = ProjectIdeas.OneLine(markup.Quoted),
                Nearby = ProjectIdeas.OneLine(markup.Nearby),
            };
            string seed = markup.Name.Length > 0
                ? "n|" + markup.Name
                : string.Join("|", "c", markup.Page.ToString(CultureInfo.InvariantCulture), markup.Kind, markup.Seed, markup.Author, markup.Contents);
            using (SHA1 sha = SHA1.Create())
            {
                comment.Id = "GY-" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(seed)), 0, 4).Replace("-", string.Empty).ToLowerInvariant();
            }

            return comment;
        }

        /// <summary>Giữ lại chữ font cũ: lời, chữ bị đánh dấu, chữ gần đó, từng mục một. Trả về số lời bị giữ.</summary>
        public static int Withhold(IEnumerable<PdfComment> comments, ISuspectTextDetector suspect, CancellationToken token)
        {
            int withheld = 0;
            foreach (PdfComment comment in comments)
            {
                token.ThrowIfCancellationRequested();
                if (comment.Text.Length > 0 && suspect.IsSuspect(comment.Text, token))
                {
                    comment.Text = string.Empty;
                    comment.Withheld = true;
                    withheld++;
                }

                if (comment.Quoted.Length > 0 && suspect.IsSuspect(comment.Quoted, token))
                {
                    comment.Quoted = string.Empty;
                }

                if (comment.Nearby.Length > 0 && suspect.IsSuspect(comment.Nearby, token))
                {
                    comment.Nearby = string.Empty;
                }

                withheld += Withhold(comment.ReplyList, suspect, token);
            }

            return withheld;
        }

        /// <summary>Phần "góp ý trên PDF" đưa cho trợ lý: mỗi trường một dòng có nhãn cố định, chữ của file không xuống dòng được.</summary>
        public static string Render(IReadOnlyList<PdfComment> comments)
        {
            var text = new StringBuilder();
            text.Append(PdfCommentTexts.Heading(comments.Count)).Append('\n');
            foreach (PdfComment c in comments)
            {
                text.Append('\n').Append('[').Append(c.Id).Append("] ").Append(ProjectTexts.PdfPage(c.Page));
                if (c.SheetNumber.Length > 0)
                {
                    text.Append(PdfCommentTexts.Sheet).Append(c.SheetNumber);
                }

                text.Append(" · ").Append(PdfCommentTexts.Kind(c.Kind, c.Intent))
                    .Append(" · ").Append(PdfCommentTexts.Position(c.X, c.Y))
                    .Append(" (x ").Append(c.X).Append("%, y ").Append(c.Y).Append("%)");
                Head(text, c);
                text.Append("  ").Append(PdfCommentTexts.Words).Append(Words(c)).Append('\n');
                if (c.Quoted.Length > 0)
                {
                    text.Append("  ").Append(PdfCommentTexts.Quoted).Append(c.Quoted).Append('\n');
                }

                if (c.Nearby.Length > 0)
                {
                    text.Append("  ").Append(PdfCommentTexts.Nearby).Append(c.Nearby).Append('\n');
                }

                foreach (PdfComment reply in c.Replies)
                {
                    text.Append("  ↳ ").Append(PdfCommentTexts.Reply).Append(" [").Append(reply.Id).Append(']');
                    Head(text, reply);
                    text.Append("    ").Append(PdfCommentTexts.Words).Append(Words(reply)).Append('\n');
                }
            }

            return text.ToString();
        }

        private static void Head(StringBuilder text, PdfComment c)
        {
            if (c.Author.Length > 0)
            {
                text.Append(" · ").Append(c.Author);
            }

            if (c.Date.Length > 0)
            {
                text.Append(" · ").Append(c.Date);
            }

            if (c.State.Length > 0)
            {
                text.Append(" · ").Append(PdfCommentTexts.State(c.State, c.StateBy));
            }

            if (c.Hidden)
            {
                text.Append(" · ").Append(PdfCommentTexts.Hidden);
            }

            text.Append('\n');
        }

        private static string Words(PdfComment c)
        {
            string words = c.Withheld ? PdfCommentTexts.OldFont : c.Text.Length > 0 ? c.Text : PdfCommentTexts.NoWords;
            if (c.Kind == "Stamp" && c.Extra.Length > 0)
            {
                words = PdfCommentTexts.Stamp(c.Extra) + (c.Text.Length > 0 || c.Withheld ? " " + words : string.Empty);
            }
            else if (c.Kind == "FileAttachment")
            {
                words = PdfCommentTexts.Attachment(c.Extra) + (c.Text.Length > 0 || c.Withheld ? " " + words : string.Empty);
            }

            return words;
        }
    }

    /// <summary>Chữ tiếng Việt của phần góp ý (bảng chờ duyệt ở <c>docs/ban-giao/ve-shop-a9.md</c>). Trợ lý đọc, người dùng thấy qua bảng.</summary>
    internal static class PdfCommentTexts
    {
        public const string HeadingStart = "Góp ý trên PDF";
        public const string Sheet = ", tờ ";
        public const string Words = "Lời: ";
        public const string Quoted = "Chữ bị đánh dấu: ";
        public const string Nearby = "Chữ gần đó trên bản vẽ: ";
        public const string Reply = "Trả lời";
        public const string Hidden = "đang ẩn trên PDF";
        public const string NoWords = "(đánh dấu không có lời)";
        public const string OldFont = "(lời viết bằng font cũ, không đưa ra để tránh sai chữ)";

        public static string Heading(int count) => "## " + HeadingStart + " (" + count.ToString(CultureInfo.InvariantCulture) + " mục)";

        public static string Stamp(string name) => "Dấu \"" + name + "\".";

        public static string Attachment(string name) => "(có file đính kèm" + (name.Length > 0 ? " \"" + name + "\"" : string.Empty) + ", không mở)";

        public static string State(string state, string by)
        {
            string shown = state == "Accepted" ? "đã chấp nhận"
                : state == "Rejected" ? "đã từ chối"
                : state == "Cancelled" ? "đã huỷ"
                : state == "Completed" ? "đã xong"
                : state == "None" ? "chưa đặt"
                : ProjectIdeas.OneLine(state);
            return "trạng thái: " + shown + (by.Length > 0 ? " (" + by + " đặt)" : string.Empty);
        }

        public static string Kind(string kind, string intent)
        {
            if (intent == "Cloud")
            {
                return "đám mây";
            }

            switch (kind)
            {
                case "Text": return "ghi chú dán";
                case "FreeText": return intent == "FreeTextCallout" ? "chú thích có đường dẫn" : "hộp chữ";
                case "Highlight": return "tô sáng";
                case "Underline": return "gạch chân";
                case "StrikeOut": return "gạch ngang";
                case "Squiggly": return "gạch sóng";
                case "Square": return "khung chữ nhật";
                case "Circle": return "khung tròn";
                case "Polygon": return "đa giác";
                case "PolyLine": return "đường gấp khúc";
                case "Line": return intent == "LineDimension" ? "đường kích thước" : "đường / mũi tên";
                case "Ink": return "nét vẽ tay";
                case "Stamp": return "dấu";
                case "Caret": return "dấu chèn chữ";
                case "FileAttachment": return "file đính kèm";
                case "Redact": return "vùng che";
                default: return kind;
            }
        }

        public static string Position(int x, int y)
        {
            string column = x < 34 ? "trái" : x > 66 ? "phải" : "giữa";
            if (y < 34)
            {
                return column == "giữa" ? "phía trên" : "góc trên " + column;
            }

            if (y > 66)
            {
                return column == "giữa" ? "phía dưới" : "góc dưới " + column;
            }

            return column == "giữa" ? "giữa tờ" : "bên " + column;
        }
    }
}
