using System;
using System.Collections.Generic;

namespace AIchatREVIT.Chat.Markdown
{
    /// <summary>Loại khối markdown khung chat hiển thị.</summary>
    public enum MarkdownBlockKind
    {
        Paragraph,
        Heading,
        ListItem,
        CodeBlock,

        /// <summary>Bảng (chỉ khi người gọi bật: câu trả lời trong khung chat; đợt UX 3, ý 1).</summary>
        Table,
    }

    /// <summary>Loại đoạn chữ trong một khối.</summary>
    public enum MarkdownInlineKind
    {
        Text,
        Code,
        LineBreak,
    }

    /// <summary>Một đoạn chữ cùng kiểu (đậm, nghiêng, mã) trong một khối.</summary>
    public sealed class MarkdownInline : IEquatable<MarkdownInline>
    {
        public MarkdownInline(MarkdownInlineKind kind, string text, bool bold = false, bool italic = false)
        {
            Kind = kind;
            Text = text ?? string.Empty;
            Bold = bold;
            Italic = italic;
        }

        public MarkdownInlineKind Kind { get; }

        public string Text { get; }

        public bool Bold { get; }

        public bool Italic { get; }

        public static MarkdownInline Plain(string text) => new MarkdownInline(MarkdownInlineKind.Text, text);

        public static MarkdownInline Break() => new MarkdownInline(MarkdownInlineKind.LineBreak, string.Empty);

        public bool Equals(MarkdownInline? other)
        {
            return other != null && Kind == other.Kind && Text == other.Text && Bold == other.Bold && Italic == other.Italic;
        }

        public override bool Equals(object? obj) => Equals(obj as MarkdownInline);

        public override int GetHashCode() => (Kind, Text, Bold, Italic).GetHashCode();

        public override string ToString()
        {
            string style = (Bold ? "B" : string.Empty) + (Italic ? "I" : string.Empty);
            return Kind + (style.Length > 0 ? "[" + style + "]" : string.Empty) + ":" + Text;
        }
    }

    /// <summary>
    /// Bảng trong câu trả lời (đợt UX 3, ý 1): chỉ giữ phần sẽ hiện (tối đa <see cref="Ux3Limits.TableMaxRows"/> hàng,
    /// <see cref="Ux3Limits.TableMaxColumns"/> cột) và số hàng / cột không hiện. Chữ gốc của tin vẫn đủ để chép.
    /// </summary>
    public sealed class MarkdownTable
    {
        internal MarkdownTable(
            IReadOnlyList<IReadOnlyList<MarkdownInline>> header,
            IReadOnlyList<IReadOnlyList<IReadOnlyList<MarkdownInline>>> rows,
            int hiddenRows,
            int hiddenColumns)
        {
            Header = header;
            Rows = rows;
            HiddenRows = hiddenRows;
            HiddenColumns = hiddenColumns;
        }

        /// <summary>Ô tiêu đề; số ô là số cột hiện ra.</summary>
        public IReadOnlyList<IReadOnlyList<MarkdownInline>> Header { get; }

        /// <summary>Các hàng dữ liệu; hàng nào cũng đúng bằng số cột của tiêu đề.</summary>
        public IReadOnlyList<IReadOnlyList<IReadOnlyList<MarkdownInline>>> Rows { get; }

        public int HiddenRows { get; }

        public int HiddenColumns { get; }
    }

    /// <summary>
    /// Một khối: đoạn văn, tiêu đề, một dòng của danh sách, hoặc khối mã.
    /// Danh sách là chuỗi các khối <see cref="MarkdownBlockKind.ListItem"/> liền nhau.
    /// </summary>
    public sealed class MarkdownBlock
    {
        private MarkdownBlock(MarkdownBlockKind kind, int level, string marker, IReadOnlyList<MarkdownInline> inlines, string code, string language)
        {
            Kind = kind;
            Level = level;
            Marker = marker;
            Inlines = inlines;
            Code = code;
            Language = language;
        }

        public MarkdownBlockKind Kind { get; }

        /// <summary>Tiêu đề: cấp 1–3. Dòng danh sách: mức lùi vào (0 là ngoài cùng). Khối khác: 0.</summary>
        public int Level { get; }

        /// <summary>Dòng danh sách: ký hiệu đầu dòng ("•" hoặc số như "2."). Khối khác: rỗng.</summary>
        public string Marker { get; }

        public IReadOnlyList<MarkdownInline> Inlines { get; }

        /// <summary>Khối mã: nội dung nguyên văn.</summary>
        public string Code { get; }

        /// <summary>Khối mã: tên ngôn ngữ ghi sau ``` (có thể rỗng).</summary>
        public string Language { get; }

        /// <summary>Khối bảng: nội dung bảng. Khối khác: null.</summary>
        public MarkdownTable? Table { get; private set; }

        public static MarkdownBlock TableBlock(MarkdownTable table) =>
            new MarkdownBlock(MarkdownBlockKind.Table, 0, string.Empty, Array.Empty<MarkdownInline>(), string.Empty, string.Empty) { Table = table };

        public static MarkdownBlock Paragraph(IReadOnlyList<MarkdownInline> inlines) =>
            new MarkdownBlock(MarkdownBlockKind.Paragraph, 0, string.Empty, inlines, string.Empty, string.Empty);

        public static MarkdownBlock Heading(int level, IReadOnlyList<MarkdownInline> inlines) =>
            new MarkdownBlock(MarkdownBlockKind.Heading, level, string.Empty, inlines, string.Empty, string.Empty);

        public static MarkdownBlock ListItem(int level, string marker, IReadOnlyList<MarkdownInline> inlines) =>
            new MarkdownBlock(MarkdownBlockKind.ListItem, level, marker, inlines, string.Empty, string.Empty);

        public static MarkdownBlock CodeBlock(string code, string language) =>
            new MarkdownBlock(MarkdownBlockKind.CodeBlock, 0, string.Empty, Array.Empty<MarkdownInline>(), code, language);

        public override string ToString() => Kind + "(" + Level + "," + Marker + "): " + (Kind == MarkdownBlockKind.CodeBlock ? Code : string.Join("|", Inlines));
    }
}
