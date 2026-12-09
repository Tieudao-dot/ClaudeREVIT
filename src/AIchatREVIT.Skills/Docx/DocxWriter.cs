using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;
using AIchatREVIT.Skills.Markdown;

namespace AIchatREVIT.Skills.Docx
{
    /// <summary>
    /// Tạo file Word (.docx) từ Markdown của skill. Tự viết bằng <see cref="ZipArchive"/> và <see cref="XmlWriter"/>, không
    /// thư viện ngoài (kế hoạch 09/12/2026). Tài liệu chỉ gồm chữ: không macro, không liên kết ngoài, không ảnh.
    /// </summary>
    /// <remarks>
    /// Cách đặt các thành phần (để <see cref="DocxReader"/> đọc ngược đúng):
    /// <list type="bullet">
    /// <item>phần đầu (<c>---</c>, <c>name:</c>, <c>description:</c>, <c>---</c>) và khối mã (kể cả dòng <c>```</c>): mỗi dòng
    /// một đoạn kiểu <see cref="CodeStyle"/> (phông Consolas);</item>
    /// <item>tiêu đề: kiểu Heading1…Heading6; danh sách: <c>w:numPr</c> trỏ tới định nghĩa chấm / số trong numbering.xml,
    /// mỗi danh sách số một <c>w:num</c> riêng để đánh số lại từ đầu;</item>
    /// <item>đậm, nghiêng: <c>w:b</c>, <c>w:i</c>; mã trong dòng: kiểu ký tự <see cref="CodeCharStyle"/>;</item>
    /// <item>xuống dòng trong đoạn: <c>w:br</c>; bảng: <c>w:tbl</c>, hàng đầu là tiêu đề.</item>
    /// </list>
    /// </remarks>
    public static class DocxWriter
    {
        public const string CodeStyle = "AIchatREVITCode";
        public const string CodeCharStyle = "AIchatREVITCodeChar";

        internal const string W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        private const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private const string PackageRels = "http://schemas.openxmlformats.org/package/2006/relationships";
        private const string ContentTypes = "http://schemas.openxmlformats.org/package/2006/content-types";
        private const int BulletAbstract = 1;
        private const int NumberAbstract = 2;

        /// <summary>Markdown (gồm phần đầu nếu có) → nội dung file .docx.</summary>
        public static byte[] Write(string markdown)
        {
            List<MdBlock> blocks = MdParser.Parse(markdown);
            var numbering = new List<(int NumId, int AbstractId, int Start)>();
            byte[] document = Xml(writer => WriteDocument(writer, blocks, numbering));

            using (var stream = new MemoryStream())
            {
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
                {
                    Add(zip, "[Content_Types].xml", Xml(WriteContentTypes));
                    Add(zip, "_rels/.rels", Xml(WriteRootRels));
                    Add(zip, "word/_rels/document.xml.rels", Xml(WriteDocumentRels));
                    Add(zip, "word/document.xml", document);
                    Add(zip, "word/styles.xml", Xml(WriteStyles));
                    Add(zip, "word/numbering.xml", Xml(w => WriteNumbering(w, numbering)));
                }

                return stream.ToArray();
            }
        }

        private static void WriteDocument(XmlWriter w, List<MdBlock> blocks, List<(int NumId, int AbstractId, int Start)> numbering)
        {
            w.WriteStartElement("w", "document", W);
            w.WriteAttributeString("xmlns", "r", null, R);
            w.WriteStartElement("w", "body", W);

            int? currentNum = null;
            bool currentOrdered = false;
            MdBlock? previous = null;
            foreach (MdBlock block in blocks)
            {
                switch (block)
                {
                    case MdFrontmatter front:
                        foreach (string line in front.Lines)
                        {
                            CodeParagraph(w, line);
                        }

                        break;
                    case MdCodeBlock code:
                        foreach (string line in code.Lines)
                        {
                            CodeParagraph(w, line);
                        }

                        break;
                    case MdHeading heading:
                        Paragraph(w, "Heading" + heading.Level.ToString(CultureInfo.InvariantCulture), null, 0, heading.Runs);
                        break;
                    case MdParagraph paragraph:
                        Paragraph(w, null, null, 0, paragraph.Runs);
                        break;
                    case MdListItem item:
                        bool continues = previous is MdListItem && currentNum.HasValue;
                        if (!continues || (item.Level == 0 && item.Ordered != currentOrdered))
                        {
                            currentNum = null;
                        }

                        if (!currentNum.HasValue || (item.Ordered && item.Level == 0 && !continues))
                        {
                            int id = numbering.Count + 1;
                            numbering.Add((id, item.Ordered ? NumberAbstract : BulletAbstract, item.Number > 0 ? item.Number : 1));
                            currentNum = id;
                            currentOrdered = item.Ordered;
                        }

                        // Mục con khác loại với danh sách cha (vd chấm trong danh sách số): dùng định nghĩa riêng của loại đó,
                        // mỗi cấp một kiểu theo abstractNum (cả hai abstractNum đều có đủ 9 cấp).
                        int numId = currentNum.Value;
                        if (item.Ordered != currentOrdered)
                        {
                            int abstractId = item.Ordered ? NumberAbstract : BulletAbstract;
                            int existing = numbering.FindIndex(n => n.AbstractId == abstractId && n.Start == -numId);
                            if (existing < 0)
                            {
                                numbering.Add((numbering.Count + 1, abstractId, -numId));
                                existing = numbering.Count - 1;
                            }

                            numId = numbering[existing].NumId;
                        }

                        Paragraph(w, "ListParagraph", numId, item.Level, item.Runs);
                        break;
                    case MdTable table:
                        Table(w, table);
                        break;
                }

                previous = block;
            }

            w.WriteStartElement("w", "sectPr", W);
            w.WriteStartElement("w", "pgSz", W);
            w.WriteAttributeString("w", "w", W, "11906");
            w.WriteAttributeString("w", "h", W, "16838");
            w.WriteEndElement();
            w.WriteStartElement("w", "pgMar", W);
            foreach (string side in new[] { "top", "right", "bottom", "left" })
            {
                w.WriteAttributeString("w", side, W, "1134");
            }

            w.WriteAttributeString("w", "header", W, "709");
            w.WriteAttributeString("w", "footer", W, "709");
            w.WriteAttributeString("w", "gutter", W, "0");
            w.WriteEndElement();
            w.WriteEndElement();

            w.WriteEndElement();
            w.WriteEndElement();
        }

        private static void CodeParagraph(XmlWriter w, string line)
        {
            w.WriteStartElement("w", "p", W);
            w.WriteStartElement("w", "pPr", W);
            Value(w, "pStyle", CodeStyle);
            w.WriteEndElement();
            if (line.Length > 0)
            {
                w.WriteStartElement("w", "r", W);
                Text(w, line);
                w.WriteEndElement();
            }

            w.WriteEndElement();
        }

        private static void Paragraph(XmlWriter w, string? style, int? numId, int level, IReadOnlyList<MdRun> runs)
        {
            w.WriteStartElement("w", "p", W);
            if (style != null || numId.HasValue)
            {
                w.WriteStartElement("w", "pPr", W);
                if (style != null)
                {
                    Value(w, "pStyle", style);
                }

                if (numId.HasValue)
                {
                    w.WriteStartElement("w", "numPr", W);
                    Value(w, "ilvl", level.ToString(CultureInfo.InvariantCulture));
                    Value(w, "numId", numId.Value.ToString(CultureInfo.InvariantCulture));
                    w.WriteEndElement();
                }

                w.WriteEndElement();
            }

            Runs(w, runs);
            w.WriteEndElement();
        }

        private static void Runs(XmlWriter w, IReadOnlyList<MdRun> runs)
        {
            foreach (MdRun run in runs)
            {
                string[] parts = run.Text.Split('\n');
                for (int i = 0; i < parts.Length; i++)
                {
                    if (parts[i].Length == 0 && i < parts.Length - 1)
                    {
                        Break(w);
                        continue;
                    }

                    if (parts[i].Length == 0)
                    {
                        continue;
                    }

                    w.WriteStartElement("w", "r", W);
                    if (run.Bold || run.Italic || run.Code)
                    {
                        w.WriteStartElement("w", "rPr", W);
                        if (run.Code)
                        {
                            Value(w, "rStyle", CodeCharStyle);
                        }

                        if (run.Bold)
                        {
                            w.WriteElementString("w", "b", W, null);
                        }

                        if (run.Italic)
                        {
                            w.WriteElementString("w", "i", W, null);
                        }

                        w.WriteEndElement();
                    }

                    Text(w, parts[i]);
                    w.WriteEndElement();
                    if (i < parts.Length - 1)
                    {
                        Break(w);
                    }
                }
            }
        }

        private static void Break(XmlWriter w)
        {
            w.WriteStartElement("w", "r", W);
            w.WriteElementString("w", "br", W, null);
            w.WriteEndElement();
        }

        private static void Table(XmlWriter w, MdTable table)
        {
            int columns = table.Rows.Count == 0 ? 1 : Math.Max(1, table.Rows.Max(r => r.Count));
            int cellWidth = 9638 / columns;
            w.WriteStartElement("w", "tbl", W);
            w.WriteStartElement("w", "tblPr", W);
            Value(w, "tblStyle", "TableGrid");
            w.WriteStartElement("w", "tblW", W);
            w.WriteAttributeString("w", "w", W, "0");
            w.WriteAttributeString("w", "type", W, "auto");
            w.WriteEndElement();
            w.WriteStartElement("w", "tblLook", W);
            w.WriteAttributeString("w", "val", W, "0420");
            w.WriteAttributeString("w", "firstRow", W, "1");
            w.WriteAttributeString("w", "lastRow", W, "0");
            w.WriteAttributeString("w", "firstColumn", W, "0");
            w.WriteAttributeString("w", "lastColumn", W, "0");
            w.WriteAttributeString("w", "noHBand", W, "1");
            w.WriteAttributeString("w", "noVBand", W, "1");
            w.WriteEndElement();
            w.WriteEndElement();
            w.WriteStartElement("w", "tblGrid", W);
            for (int c = 0; c < columns; c++)
            {
                w.WriteStartElement("w", "gridCol", W);
                w.WriteAttributeString("w", "w", W, cellWidth.ToString(CultureInfo.InvariantCulture));
                w.WriteEndElement();
            }

            w.WriteEndElement();
            for (int r = 0; r < table.Rows.Count; r++)
            {
                w.WriteStartElement("w", "tr", W);
                if (r == 0)
                {
                    w.WriteStartElement("w", "trPr", W);
                    w.WriteElementString("w", "tblHeader", W, null);
                    w.WriteEndElement();
                }

                for (int c = 0; c < columns; c++)
                {
                    w.WriteStartElement("w", "tc", W);
                    w.WriteStartElement("w", "tcPr", W);
                    w.WriteStartElement("w", "tcW", W);
                    w.WriteAttributeString("w", "w", W, cellWidth.ToString(CultureInfo.InvariantCulture));
                    w.WriteAttributeString("w", "type", W, "dxa");
                    w.WriteEndElement();
                    w.WriteEndElement();
                    // Hàng tiêu đề in đậm nhờ kiểu bảng (firstRow), không ghi w:b vào chữ: đọc ngược không thành **…**.
                    IReadOnlyList<MdRun> cell = c < table.Rows[r].Count ? table.Rows[r][c] : Array.Empty<MdRun>();
                    Paragraph(w, null, null, 0, cell);
                    w.WriteEndElement();
                }

                w.WriteEndElement();
            }

            w.WriteEndElement();

            // Word cần một đoạn sau bảng; đoạn rỗng này bị bỏ khi đọc ngược.
            w.WriteStartElement("w", "p", W);
            w.WriteEndElement();
        }

        private static void Text(XmlWriter w, string text)
        {
            // Tab trong chữ: w:tab; còn lại w:t giữ nguyên khoảng trắng.
            string[] parts = text.Split('\t');
            for (int i = 0; i < parts.Length; i++)
            {
                if (i > 0)
                {
                    w.WriteElementString("w", "tab", W, null);
                }

                if (parts[i].Length > 0)
                {
                    w.WriteStartElement("w", "t", W);
                    w.WriteAttributeString("xml", "space", null, "preserve");
                    w.WriteString(XmlSafe(parts[i]));
                    w.WriteEndElement();
                }
            }
        }

        /// <summary>Bỏ ký tự XML không cho phép (ký tự điều khiển): SkillDocument đã chặn, đây là lớp chặn thêm.</summary>
        private static string XmlSafe(string text) =>
            new string(SkillDocument.ReplaceLoneSurrogates(text).Where(c => c == '\t' || c == '\n' || c == '\r' || (c >= 0x20 && c != 0xFFFE && c != 0xFFFF)).ToArray());

        private static void Value(XmlWriter w, string element, string value)
        {
            w.WriteStartElement("w", element, W);
            w.WriteAttributeString("w", "val", W, value);
            w.WriteEndElement();
        }

        private static void WriteStyles(XmlWriter w)
        {
            w.WriteStartElement("w", "styles", W);

            w.WriteStartElement("w", "docDefaults", W);
            w.WriteStartElement("w", "rPrDefault", W);
            w.WriteStartElement("w", "rPr", W);
            Fonts(w, "Segoe UI");
            Value(w, "sz", "21");
            Value(w, "lang", "vi-VN");
            w.WriteEndElement();
            w.WriteEndElement();
            w.WriteStartElement("w", "pPrDefault", W);
            w.WriteStartElement("w", "pPr", W);
            w.WriteStartElement("w", "spacing", W);
            w.WriteAttributeString("w", "after", W, "120");
            w.WriteEndElement();
            w.WriteEndElement();
            w.WriteEndElement();
            w.WriteEndElement();

            Style(w, "paragraph", "Normal", "Normal", null, isDefault: true);
            for (int level = 1; level <= 6; level++)
            {
                string id = "Heading" + level.ToString(CultureInfo.InvariantCulture);
                Style(w, "paragraph", id, "heading " + level.ToString(CultureInfo.InvariantCulture), writer =>
                {
                    writer.WriteStartElement("w", "pPr", W);
                    writer.WriteElementString("w", "keepNext", W, null);
                    writer.WriteStartElement("w", "spacing", W);
                    writer.WriteAttributeString("w", "before", W, "240");
                    writer.WriteAttributeString("w", "after", W, "120");
                    writer.WriteEndElement();
                    Value(writer, "outlineLvl", (level - 1).ToString(CultureInfo.InvariantCulture));
                    writer.WriteEndElement();
                    writer.WriteStartElement("w", "rPr", W);
                    writer.WriteElementString("w", "b", W, null);
                    Value(writer, "sz", (36 - level * 3).ToString(CultureInfo.InvariantCulture));
                    writer.WriteEndElement();
                });
            }

            Style(w, "paragraph", "ListParagraph", "List Paragraph", writer =>
            {
                writer.WriteStartElement("w", "pPr", W);
                writer.WriteStartElement("w", "spacing", W);
                writer.WriteAttributeString("w", "after", W, "40");
                writer.WriteEndElement();
                writer.WriteEndElement();
            });

            Style(w, "paragraph", CodeStyle, "AIchatREVIT Code", writer =>
            {
                writer.WriteStartElement("w", "pPr", W);
                writer.WriteStartElement("w", "spacing", W);
                writer.WriteAttributeString("w", "after", W, "0");
                writer.WriteEndElement();
                writer.WriteStartElement("w", "shd", W);
                writer.WriteAttributeString("w", "val", W, "clear");
                writer.WriteAttributeString("w", "color", W, "auto");
                writer.WriteAttributeString("w", "fill", W, "F2F2F2");
                writer.WriteEndElement();
                writer.WriteEndElement();
                writer.WriteStartElement("w", "rPr", W);
                Fonts(writer, "Consolas");
                Value(writer, "sz", "19");
                writer.WriteEndElement();
            });

            Style(w, "character", CodeCharStyle, "AIchatREVIT Code Char", writer =>
            {
                writer.WriteStartElement("w", "rPr", W);
                Fonts(writer, "Consolas");
                writer.WriteEndElement();
            });

            Style(w, "table", "TableGrid", "Table Grid", writer =>
            {
                writer.WriteStartElement("w", "tblPr", W);
                writer.WriteStartElement("w", "tblBorders", W);
                foreach (string side in new[] { "top", "left", "bottom", "right", "insideH", "insideV" })
                {
                    writer.WriteStartElement("w", side, W);
                    writer.WriteAttributeString("w", "val", W, "single");
                    writer.WriteAttributeString("w", "sz", W, "4");
                    writer.WriteAttributeString("w", "space", W, "0");
                    writer.WriteAttributeString("w", "color", W, "auto");
                    writer.WriteEndElement();
                }

                writer.WriteEndElement();
                writer.WriteEndElement();
                writer.WriteStartElement("w", "tblStylePr", W);
                writer.WriteAttributeString("w", "type", W, "firstRow");
                writer.WriteStartElement("w", "rPr", W);
                writer.WriteElementString("w", "b", W, null);
                writer.WriteEndElement();
                writer.WriteEndElement();
            });

            w.WriteEndElement();
        }

        private static void Style(XmlWriter w, string type, string id, string name, Action<XmlWriter>? body, bool isDefault = false)
        {
            w.WriteStartElement("w", "style", W);
            w.WriteAttributeString("w", "type", W, type);
            w.WriteAttributeString("w", "styleId", W, id);
            if (isDefault)
            {
                w.WriteAttributeString("w", "default", W, "1");
            }

            Value(w, "name", name);
            if (id != "Normal" && type == "paragraph")
            {
                Value(w, "basedOn", "Normal");
            }

            w.WriteElementString("w", "qFormat", W, null);
            body?.Invoke(w);
            w.WriteEndElement();
        }

        private static void Fonts(XmlWriter w, string font)
        {
            w.WriteStartElement("w", "rFonts", W);
            w.WriteAttributeString("w", "ascii", W, font);
            w.WriteAttributeString("w", "hAnsi", W, font);
            w.WriteAttributeString("w", "cs", W, font);
            w.WriteEndElement();
        }

        private static void WriteNumbering(XmlWriter w, List<(int NumId, int AbstractId, int Start)> numbering)
        {
            w.WriteStartElement("w", "numbering", W);
            foreach (int abstractId in new[] { BulletAbstract, NumberAbstract })
            {
                w.WriteStartElement("w", "abstractNum", W);
                w.WriteAttributeString("w", "abstractNumId", W, abstractId.ToString(CultureInfo.InvariantCulture));
                Value(w, "multiLevelType", "hybridMultilevel");
                for (int level = 0; level <= MdListItem.MaxLevel; level++)
                {
                    w.WriteStartElement("w", "lvl", W);
                    w.WriteAttributeString("w", "ilvl", W, level.ToString(CultureInfo.InvariantCulture));
                    Value(w, "start", "1");
                    bool bullet = abstractId == BulletAbstract;
                    Value(w, "numFmt", bullet ? "bullet" : "decimal");
                    Value(w, "lvlText", bullet ? (level % 2 == 0 ? "•" : "◦") : "%" + (level + 1).ToString(CultureInfo.InvariantCulture) + ".");
                    Value(w, "lvlJc", "left");
                    w.WriteStartElement("w", "pPr", W);
                    w.WriteStartElement("w", "ind", W);
                    w.WriteAttributeString("w", "left", W, (360 * (level + 1)).ToString(CultureInfo.InvariantCulture));
                    w.WriteAttributeString("w", "hanging", W, "360");
                    w.WriteEndElement();
                    w.WriteEndElement();
                    w.WriteEndElement();
                }

                w.WriteEndElement();
            }

            foreach ((int numId, int abstractId, int start) in numbering)
            {
                w.WriteStartElement("w", "num", W);
                w.WriteAttributeString("w", "numId", W, numId.ToString(CultureInfo.InvariantCulture));
                Value(w, "abstractNumId", abstractId.ToString(CultureInfo.InvariantCulture));
                if (abstractId == NumberAbstract)
                {
                    // Mỗi danh sách số bắt đầu lại từ số đầu của nó (mặc định 1).
                    w.WriteStartElement("w", "lvlOverride", W);
                    w.WriteAttributeString("w", "ilvl", W, "0");
                    Value(w, "startOverride", (start > 0 ? start : 1).ToString(CultureInfo.InvariantCulture));
                    w.WriteEndElement();
                }

                w.WriteEndElement();
            }

            w.WriteEndElement();
        }

        private static void WriteContentTypes(XmlWriter w)
        {
            w.WriteStartElement("Types", ContentTypes);
            Default(w, "rels", "application/vnd.openxmlformats-package.relationships+xml");
            Default(w, "xml", "application/xml");
            Override(w, "/word/document.xml", "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml");
            Override(w, "/word/styles.xml", "application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml");
            Override(w, "/word/numbering.xml", "application/vnd.openxmlformats-officedocument.wordprocessingml.numbering+xml");
            w.WriteEndElement();
        }

        private static void Default(XmlWriter w, string extension, string type)
        {
            w.WriteStartElement("Default", ContentTypes);
            w.WriteAttributeString("Extension", extension);
            w.WriteAttributeString("ContentType", type);
            w.WriteEndElement();
        }

        private static void Override(XmlWriter w, string part, string type)
        {
            w.WriteStartElement("Override", ContentTypes);
            w.WriteAttributeString("PartName", part);
            w.WriteAttributeString("ContentType", type);
            w.WriteEndElement();
        }

        private static void WriteRootRels(XmlWriter w)
        {
            w.WriteStartElement("Relationships", PackageRels);
            Relationship(w, "rId1", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument", "word/document.xml");
            w.WriteEndElement();
        }

        private static void WriteDocumentRels(XmlWriter w)
        {
            w.WriteStartElement("Relationships", PackageRels);
            Relationship(w, "rId1", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles", "styles.xml");
            Relationship(w, "rId2", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/numbering", "numbering.xml");
            w.WriteEndElement();
        }

        private static void Relationship(XmlWriter w, string id, string type, string target)
        {
            w.WriteStartElement("Relationship", PackageRels);
            w.WriteAttributeString("Id", id);
            w.WriteAttributeString("Type", type);
            w.WriteAttributeString("Target", target);
            w.WriteEndElement();
        }

        private static byte[] Xml(Action<XmlWriter> write)
        {
            var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = false, CloseOutput = false };
            using (var stream = new MemoryStream())
            {
                using (XmlWriter writer = XmlWriter.Create(stream, settings))
                {
                    writer.WriteStartDocument(true);
                    write(writer);
                    writer.WriteEndDocument();
                }

                return stream.ToArray();
            }
        }

        private static void Add(ZipArchive zip, string name, byte[] content)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name, CompressionLevel.Optimal);
            entry.LastWriteTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
            using (Stream stream = entry.Open())
            {
                stream.Write(content, 0, content.Length);
            }
        }
    }
}
