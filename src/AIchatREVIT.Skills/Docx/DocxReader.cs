using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml;
using System.Xml.Linq;
using AIchatREVIT.Skills.Markdown;

namespace AIchatREVIT.Skills.Docx
{
    /// <summary>Kết quả đọc một file Word: Markdown (dấu tiếng Việt dạng NFC) và các cảnh báo cho người dùng.</summary>
    public sealed class DocxReadResult
    {
        public DocxReadResult(string markdown, IReadOnlyList<string> warnings)
        {
            Markdown = markdown;
            Warnings = warnings;
        }

        public string Markdown { get; }

        public IReadOnlyList<string> Warnings { get; }

        /// <summary>Chỉ <see cref="DocxReader.ReadDocument"/> điền: đầu trang, chân trang, chú thích.</summary>
        public IReadOnlyList<DocxExtraPart> Extras { get; internal set; } = new DocxExtraPart[0];
    }

    /// <summary>Phần chữ ngoài thân bài, theo thứ tự ghi ra.</summary>
    public enum DocxPartKind
    {
        Header,
        Footer,
        Footnotes,
        Endnotes,
    }

    public sealed class DocxExtraPart
    {
        internal DocxExtraPart(DocxPartKind kind, string markdown)
        {
            Kind = kind;
            Markdown = markdown;
        }

        public DocxPartKind Kind { get; }

        public string Markdown { get; }
    }

    /// <summary>
    /// Đọc file Word (.docx) thành Markdown, chỉ lấy phần chữ (kế hoạch 09/12/2026, mục "An toàn"):
    /// <list type="bullet">
    /// <item>không chạy macro (chỉ báo có), không mở liên kết, không nạp ảnh hay nội dung nhúng (chỉ báo đã bỏ);</item>
    /// <item>XML đọc với DTD bị cấm và không có XmlResolver (chặn XXE và bom thực thể);</item>
    /// <item>giới hạn cỡ file, số mục, và tổng số byte giải nén THẬT SỰ đọc được (không tin cỡ ghi trong file nén);</item>
    /// <item>tên mục lạ (trỏ ra ngoài, tuyệt đối, tên thiết bị) thì từ chối cả file; không ghi gì ra đĩa.</item>
    /// </list>
    /// Chịu được file Word đã lưu lại: chữ tách nhiều <c>w:r</c>, chữ trong <c>w:hyperlink</c>, <c>w:sdt</c>,
    /// <c>w:smartTag</c>, <c>w:fldSimple</c>; danh sách qua <c>w:numPr</c> (cả từ kiểu đoạn); tiêu đề theo kiểu ("heading N")
    /// hoặc mức đề cương; ghi thay đổi: lấy phần thêm (<c>w:ins</c>), bỏ phần xoá (<c>w:del</c>).
    /// </summary>
    public static class DocxReader
    {
        private static readonly XNamespace W = DocxWriter.W;
        private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace PackageRels = "http://schemas.openxmlformats.org/package/2006/relationships";

        private static readonly string[] MonospaceFonts = { "consolas", "courier new", "courier", "lucida console", "cascadia code", "cascadia mono" };

        /// <summary>Độ lồng XML tối đa (số kỹ thuật): file Word thật chỉ vài chục tầng.</summary>
        private const int MaxXmlDepth = 256;

        public static DocxReadResult Read(byte[] content) => Read(content, SkillLimits.MaxDocxBytes, SkillLimits.MaxDocxUncompressedBytes);

        /// <summary>Feedback F2 (file đính kèm): cùng mọi quy tắc an toàn, chỉ khác giới hạn cỡ trước và sau giải nén.</summary>
        public static DocxReadResult Read(byte[] content, long maxBytes, long maxUncompressedBytes) =>
            Read(content, maxBytes, maxUncompressedBytes, null, default);

        /// <summary>
        /// Thư mục dự án: đọc thân bài như <see cref="Read(byte[])"/> và thêm đầu trang, chân trang, chú thích cuối trang / cuối
        /// tài liệu (<see cref="DocxReadResult.Extras"/>). Nhập skill vẫn dùng <see cref="Read(byte[])"/>, hành vi không đổi.
        /// </summary>
        public static DocxReadResult ReadDocument(byte[] content) => ReadDocument(content, default);

        /// <summary>
        /// Như <see cref="ReadDocument(byte[])"/>, dừng được giữa chừng (hạn chờ đọc file dự án); dấu chồng quá
        /// <see cref="CombiningMarks.MaxPerLetter"/> bị bỏ, bảng Word phình quá <see cref="MaxDocumentChars"/> thì báo quá lớn.
        /// </summary>
        public static DocxReadResult ReadDocument(byte[] content, CancellationToken token) =>
            Read(content, SkillLimits.MaxDocxBytes, SkillLimits.MaxDocxUncompressedBytes, new List<DocxExtraPart>(), token);

        /// <summary>
        /// Số kỹ thuật, chặn bộ nhớ: bảng một dòng rất nhiều ô làm mọi dòng khác phải viết đủ ngần ấy ô trống. Chữ thật không thể
        /// dài hơn phần giải nén của file.
        /// </summary>
        private const int MaxDocumentChars = 20 * 1024 * 1024;

        private static DocxPartKind? ExtraKind(string relationshipType) =>
            relationshipType.EndsWith("/header", StringComparison.Ordinal) ? DocxPartKind.Header
            : relationshipType.EndsWith("/footer", StringComparison.Ordinal) ? DocxPartKind.Footer
            : relationshipType.EndsWith("/footnotes", StringComparison.Ordinal) ? DocxPartKind.Footnotes
            : relationshipType.EndsWith("/endnotes", StringComparison.Ordinal) ? DocxPartKind.Endnotes
            : (DocxPartKind?)null;

        private static string ReadExtra(DocxPartKind kind, XDocument? part, ReadContext context)
        {
            if (part?.Root == null)
            {
                context.DroppedContent = true;
                return string.Empty;
            }

            var items = new List<Item>();
            if (kind == DocxPartKind.Header || kind == DocxPartKind.Footer)
            {
                CollectBlocks(part.Root, context, items);
            }
            else
            {
                // Bỏ các mục kẻ ngăn (separator, continuationSeparator…).
                foreach (XElement note in part.Root.Elements().Where(n => (n.Name == W + "footnote" || n.Name == W + "endnote")
                    && ((string?)n.Attribute(W + "type") ?? "normal") == "normal"))
                {
                    CollectBlocks(note, context, items);
                }
            }

            return Finish(ToBlocks(items, context), context);
        }

        // Một cách viết cho mọi nơi đọc (thân bài, đính kèm, nhập skill): giới hạn độ dài và dấu chồng. Chữ thật thì ra đúng như cũ.
        private static string Finish(List<MdBlock> blocks, ReadContext context) =>
            CombiningMarks.Limit(MdWriter.Write(blocks, MaxDocumentChars, context.Token)).Normalize(NormalizationForm.FormC);

        private static DocxReadResult Read(byte[] content, long maxBytes, long maxUncompressedBytes, List<DocxExtraPart>? extras,
            CancellationToken token)
        {
            if (content == null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            if (content.Length > maxBytes)
            {
                throw new SkillException(SkillErrors.DocxTooLarge);
            }

            try
            {
                using (var stream = new MemoryStream(content, false))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    return Read(zip, maxUncompressedBytes, extras, token);
                }
            }
            catch (SkillException)
            {
                throw;
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is XmlException || ex is IOException || ex is NotSupportedException
                || ex is ArgumentException || ex is InvalidOperationException || ex is FormatException)
            {
                throw new SkillException(SkillErrors.DocxDamaged, ex);
            }
        }

        private static DocxReadResult Read(ZipArchive zip, long maxUncompressedBytes, List<DocxExtraPart>? extras, CancellationToken token)
        {
            var warnings = new List<string>();
            if (zip.Entries.Count > SkillLimits.MaxDocxEntries)
            {
                throw new SkillException(SkillErrors.DocxDamaged);
            }

            var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                if (!ZipPaths.IsSafeEntryName(entry.FullName))
                {
                    throw new SkillException(SkillErrors.ArchiveBadPath(entry.FullName));
                }

                entries[entry.FullName.Replace('\\', '/')] = entry;
            }

            if (entries.Keys.Any(k => k.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase) || k.IndexOf("/vba", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                warnings.Add(SkillErrors.WarningDocxMacro);
            }

            var budget = new ReadBudget(maxUncompressedBytes, token);
            string mainPart = "word/document.xml";
            XDocument? rootRels = Load(entries, "_rels/.rels", budget, token);
            if (rootRels != null)
            {
                string? target = rootRels.Root?.Elements(PackageRels + "Relationship")
                    .Where(r => ((string?)r.Attribute("Type") ?? string.Empty).EndsWith("/officeDocument", StringComparison.Ordinal))
                    .Select(r => (string?)r.Attribute("Target"))
                    .FirstOrDefault();
                string? resolved = target == null ? null : ZipPaths.Resolve(string.Empty, target);
                if (resolved != null && entries.ContainsKey(resolved))
                {
                    mainPart = resolved;
                }
            }

            XDocument? document = Load(entries, mainPart, budget, token);
            if (document?.Root == null)
            {
                throw new SkillException(SkillErrors.DocxDamaged);
            }

            string folder = mainPart.Contains("/") ? mainPart.Substring(0, mainPart.LastIndexOf('/') + 1) : string.Empty;
            string relsPart = folder + "_rels/" + mainPart.Substring(folder.Length) + ".rels";
            string stylesPart = folder + "styles.xml";
            string numberingPart = folder + "numbering.xml";
            var extraParts = new List<(DocxPartKind Kind, string Part)>();
            XDocument? documentRels = Load(entries, relsPart, budget, token);
            if (documentRels?.Root != null)
            {
                foreach (XElement rel in documentRels.Root.Elements(PackageRels + "Relationship"))
                {
                    string type = (string?)rel.Attribute("Type") ?? string.Empty;
                    string? target = (string?)rel.Attribute("Target");
                    if (target == null || string.Equals((string?)rel.Attribute("TargetMode"), "External", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string? resolved = ZipPaths.Resolve(folder, target);
                    if (resolved == null)
                    {
                        continue;
                    }

                    if (type.EndsWith("/styles", StringComparison.Ordinal))
                    {
                        stylesPart = resolved;
                    }
                    else if (type.EndsWith("/numbering", StringComparison.Ordinal))
                    {
                        numberingPart = resolved;
                    }
                    else if (extras != null && ExtraKind(type) is DocxPartKind kind)
                    {
                        extraParts.Add((kind, resolved));
                    }
                }
            }

            var context = new ReadContext(Load(entries, stylesPart, budget, token), Load(entries, numberingPart, budget, token))
            {
                Token = token,
            };
            XElement? body = document.Root.Element(W + "body");
            if (body == null)
            {
                throw new SkillException(SkillErrors.DocxDamaged);
            }

            var items = new List<Item>();
            CollectBlocks(body, context, items);
            List<MdBlock> blocks = ToBlocks(items, context);
            string markdown = Finish(blocks, context);
            foreach ((DocxPartKind kind, string part) in extraParts.OrderBy(p => p.Kind).ThenBy(p => p.Part.Length).ThenBy(p => p.Part, StringComparer.Ordinal))
            {
                string text = ReadExtra(kind, Load(entries, part, budget, token), context);

                // Đầu / chân trang lặp giữa các section: chỉ ghi một lần.
                if (text.Trim().Length > 0 && !extras!.Any(e => e.Kind == kind && e.Markdown == text))
                {
                    extras!.Add(new DocxExtraPart(kind, text));
                }
            }

            if (markdown.Trim().Length == 0 && (extras == null || extras.Count == 0))
            {
                throw new SkillException(SkillErrors.DocxNoText);
            }

            if (context.TrackedChanges)
            {
                warnings.Add(SkillErrors.WarningDocxTrackedChanges);
            }

            if (context.DroppedContent || (context.NoteReferences && (extras == null || !extras.Any(e => e.Kind == DocxPartKind.Footnotes || e.Kind == DocxPartKind.Endnotes))))
            {
                warnings.Add(SkillErrors.WarningDocxDropped);
            }

            return new DocxReadResult(markdown, warnings) { Extras = (IReadOnlyList<DocxExtraPart>?)extras ?? new DocxExtraPart[0] };
        }

        // ---------------- đọc khối ----------------

        private sealed class Item
        {
            public string Kind = "p"; // p, h, li, code, table
            public int Level;
            public bool Ordered;
            public int NumId;
            public int Start = 1;
            public List<MdRun> Runs = new List<MdRun>();
            public List<List<List<MdRun>>> Rows = new List<List<List<MdRun>>>();

            public string PlainText => string.Concat(Runs.Select(r => r.Text));
        }

        private static void CollectBlocks(XElement container, ReadContext context, List<Item> items)
        {
            foreach (XElement element in container.Elements())
            {
                context.Token.ThrowIfCancellationRequested();
                string name = element.Name.LocalName;
                if (element.Name.Namespace != W)
                {
                    // mc:AlternateContent và phần mở rộng khác: chỉ đi vào nhánh Fallback nếu có chữ.
                    XElement? fallback = element.Elements().FirstOrDefault(e => e.Name.LocalName == "Fallback");
                    if (fallback != null)
                    {
                        CollectBlocks(fallback, context, items);
                    }
                    else if (element.Descendants().Any())
                    {
                        context.DroppedContent = true; // phần mở rộng không có bản thay thế: bỏ, có báo
                    }

                    continue;
                }

                switch (name)
                {
                    case "p":
                        items.Add(ReadParagraph(element, context));
                        break;
                    case "tbl":
                        items.Add(ReadTable(element, context));
                        break;
                    case "sdt":
                        XElement? sdtContent = element.Element(W + "sdtContent");
                        if (sdtContent != null)
                        {
                            CollectBlocks(sdtContent, context, items);
                        }

                        break;
                    case "customXml":
                    case "ins":
                    case "moveTo":
                        if (name != "customXml")
                        {
                            context.TrackedChanges = true;
                        }

                        CollectBlocks(element, context, items);
                        break;
                    case "del":
                    case "moveFrom":
                        context.TrackedChanges = true;
                        break;
                    case "altChunk":
                        context.DroppedContent = true;
                        break;
                }
            }
        }

        private static Item ReadParagraph(XElement p, ReadContext context)
        {
            var item = new Item();
            XElement? pPr = p.Element(W + "pPr");
            string? styleId = (string?)pPr?.Element(W + "pStyle")?.Attribute(W + "val");
            StyleInfo style = context.Style(styleId);

            var runs = new List<MdRun>();
            var field = new FieldState();
            CollectRuns(p, context, style, runs, field);
            if (style.IsCode)
            {
                // Dòng mã giữ nguyên khoảng trắng đầu dòng (thụt lề).
                item.Kind = "code";
                item.Runs = MdParser.Merge(runs.Select(r => new MdRun(r.Text)));
                return item;
            }

            item.Runs = TrimRuns(MdParser.Merge(runs));

            int? heading = style.HeadingLevel;
            string? outline = (string?)pPr?.Element(W + "outlineLvl")?.Attribute(W + "val");
            if (heading == null && outline != null && int.TryParse(outline, NumberStyles.Integer, CultureInfo.InvariantCulture, out int outlineLevel) && outlineLevel >= 0 && outlineLevel < 6)
            {
                heading = outlineLevel + 1;
            }

            if (heading != null)
            {
                item.Kind = "h";
                item.Level = heading.Value;
                return item;
            }

            XElement? numPr = pPr?.Element(W + "numPr");
            string? numIdText = (string?)numPr?.Element(W + "numId")?.Attribute(W + "val") ?? style.NumId;
            string? ilvlText = (string?)numPr?.Element(W + "ilvl")?.Attribute(W + "val") ?? style.Ilvl ?? "0";
            if (numIdText != null
                && int.TryParse(numIdText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int numId) && numId > 0
                && int.TryParse(ilvlText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int ilvl))
            {
                ListFormat format = context.Format(numId, ilvl);
                if (!format.None)
                {
                    item.Kind = "li";
                    item.Level = Math.Max(0, Math.Min(MdListItem.MaxLevel, ilvl));
                    item.Ordered = format.Ordered;
                    item.NumId = numId;
                    item.Start = format.Start;
                }
            }

            return item;
        }

        private static Item ReadTable(XElement table, ReadContext context)
        {
            var item = new Item { Kind = "table" };
            foreach (XElement row in table.Elements().SelectMany(e => e.Name == W + "tr" ? new[] { e } : e.Descendants(W + "tr").Where(r => r.Ancestors(W + "tbl").First() == table)))
            {
                var cells = new List<List<MdRun>>();
                foreach (XElement cell in row.Elements().SelectMany(e => e.Name == W + "tc" ? new[] { e } : e.Descendants(W + "tc").Where(c => c.Ancestors(W + "tr").First() == row)))
                {
                    context.Token.ThrowIfCancellationRequested();
                    var runs = new List<MdRun>();
                    var nested = new List<Item>();
                    CollectBlocks(cell, context, nested);
                    foreach (Item paragraph in nested)
                    {
                        List<MdRun> parts = paragraph.Kind == "table"
                            ? paragraph.Rows.SelectMany(r => r.SelectMany(c => c)).ToList()
                            : paragraph.Runs;
                        if (parts.Count == 0)
                        {
                            continue;
                        }

                        if (runs.Count > 0)
                        {
                            runs.Add(new MdRun(" "));
                        }

                        runs.AddRange(parts.Select(r => r.WithText(r.Text.Replace('\n', ' '))));
                    }

                    cells.Add(MdParser.Merge(runs));
                }

                item.Rows.Add(cells);
            }

            return item;
        }

        private sealed class FieldState
        {
            public int Depth;
            public bool InInstruction;
        }

        private static void CollectRuns(XElement parent, ReadContext context, StyleInfo paragraphStyle, List<MdRun> runs, FieldState field)
        {
            foreach (XElement element in parent.Elements())
            {
                context.Token.ThrowIfCancellationRequested();
                if (element.Name.Namespace != W)
                {
                    XElement? fallback = element.Elements().FirstOrDefault(e => e.Name.LocalName == "Fallback");
                    if (fallback != null)
                    {
                        CollectRuns(fallback, context, paragraphStyle, runs, field);
                    }
                    else if (element.Descendants().Any())
                    {
                        context.DroppedContent = true;
                    }

                    continue;
                }

                switch (element.Name.LocalName)
                {
                    case "r":
                        ReadRun(element, context, runs, field);
                        break;
                    case "hyperlink":
                    case "smartTag":
                    case "customXml":
                    case "fldSimple":
                    case "dir":
                    case "bdo":
                        CollectRuns(element, context, paragraphStyle, runs, field);
                        break;
                    case "sdt":
                        XElement? content = element.Element(W + "sdtContent");
                        if (content != null)
                        {
                            CollectRuns(content, context, paragraphStyle, runs, field);
                        }

                        break;
                    case "ins":
                    case "moveTo":
                        context.TrackedChanges = true;
                        CollectRuns(element, context, paragraphStyle, runs, field);
                        break;
                    case "del":
                    case "moveFrom":
                        context.TrackedChanges = true;
                        break;
                    case "pPr":
                        if (element.Descendants(W + "del").Any() || element.Descendants(W + "ins").Any())
                        {
                            context.TrackedChanges = true;
                        }

                        break;
                    case "oMath":
                    case "oMathPara":
                        context.DroppedContent = true;
                        break;
                }
            }
        }

        private static void ReadRun(XElement r, ReadContext context, List<MdRun> runs, FieldState field)
        {
            XElement? rPr = r.Element(W + "rPr");
            StyleInfo charStyle = context.Style((string?)rPr?.Element(W + "rStyle")?.Attribute(W + "val"));
            bool bold = Toggle(rPr?.Element(W + "b")) ?? charStyle.Bold;
            bool italic = Toggle(rPr?.Element(W + "i")) ?? charStyle.Italic;
            bool code = charStyle.IsCode || IsMonospace(rPr?.Element(W + "rFonts"));
            if (rPr?.Element(W + "vanish") != null && Toggle(rPr.Element(W + "vanish")) != false)
            {
                return; // chữ ẩn
            }

            var text = new StringBuilder();
            foreach (XElement child in r.Elements())
            {
                if (child.Name.Namespace != W)
                {
                    context.DroppedContent = true;
                    continue;
                }

                switch (child.Name.LocalName)
                {
                    case "t":
                        if (!field.InInstruction)
                        {
                            text.Append(child.Value);
                        }

                        break;
                    case "tab":
                    case "ptab":
                        if (!field.InInstruction)
                        {
                            text.Append('\t');
                        }

                        break;
                    case "br":
                    case "cr":
                        if (!field.InInstruction)
                        {
                            text.Append('\n');
                        }

                        break;
                    case "noBreakHyphen":
                        text.Append('-');
                        break;
                    case "fldChar":
                        string type = (string?)child.Attribute(W + "fldCharType") ?? string.Empty;
                        if (type == "begin")
                        {
                            field.Depth++;
                            field.InInstruction = true;
                        }
                        else if (type == "separate")
                        {
                            field.InInstruction = false;
                        }
                        else if (type == "end")
                        {
                            field.Depth = Math.Max(0, field.Depth - 1);
                            field.InInstruction = false;
                        }

                        break;
                    case "drawing":
                    case "pict":
                    case "object":
                    case "embed":
                        context.DroppedContent = true;
                        break;
                    case "delText":
                        context.TrackedChanges = true;
                        break;
                    case "footnoteReference":
                    case "endnoteReference":
                        // Chú thích nằm ở phần khác của file: nhập skill không lấy; ReadDocument thì đọc riêng.
                        context.NoteReferences = true;
                        break;
                    case "commentReference":
                        // Chú thích cuối trang / cuối tài liệu và ghi chú nằm ở phần khác của file: không lấy, có báo.
                        context.DroppedContent = true;
                        break;
                }
            }

            if (text.Length > 0)
            {
                runs.Add(new MdRun(text.ToString(), bold, italic, code));
            }
        }

        private static bool? Toggle(XElement? element)
        {
            if (element == null)
            {
                return null;
            }

            string? value = (string?)element.Attribute(W + "val");
            return value == null || !(value == "0" || value.Equals("false", StringComparison.OrdinalIgnoreCase) || value.Equals("off", StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsMonospace(XElement? fonts)
        {
            string? ascii = (string?)fonts?.Attribute(W + "ascii") ?? (string?)fonts?.Attribute(W + "hAnsi");
            return ascii != null && MonospaceFonts.Contains(ascii.Trim().ToLowerInvariant());
        }

        private static List<MdRun> TrimRuns(List<MdRun> runs)
        {
            // Bỏ một lượt: xoá từng phần tử ở đầu danh sách chậm theo bình phương khi có rất nhiều đoạn chỉ toàn khoảng trắng.
            int skip = 0;
            while (skip < runs.Count && runs[skip].Text.TrimStart(' ', '\t').Length == 0 && !runs[skip].Text.Contains("\n"))
            {
                skip++;
            }

            var result = runs.GetRange(skip, runs.Count - skip);

            while (result.Count > 0 && result[result.Count - 1].Text.Trim().Length == 0)
            {
                result.RemoveAt(result.Count - 1);
            }

            if (result.Count > 0 && !result[0].Code)
            {
                result[0] = result[0].WithText(result[0].Text.TrimStart(' ', '\t'));
            }

            if (result.Count > 0 && !result[result.Count - 1].Code)
            {
                result[result.Count - 1] = result[result.Count - 1].WithText(result[result.Count - 1].Text.TrimEnd());
            }

            return result.Where(x => x.Text.Length > 0).ToList();
        }

        // ---------------- ghép thành Markdown ----------------

        private static List<MdBlock> ToBlocks(List<Item> items, ReadContext context)
        {
            var blocks = new List<MdBlock>();
            int i = 0;

            // Phần đầu: đoạn đầu tiên có chữ là "---" thì gom tới dòng "---" kế tiếp.
            int first = items.FindIndex(x => x.Kind != "table" && x.PlainText.Trim().Length > 0);
            if (first >= 0 && items[first].PlainText.Trim() == "---" && items.Skip(first).All(x => x.Kind != "table" || true))
            {
                int close = items.FindIndex(first + 1, x => x.Kind != "table" && x.PlainText.Trim() == "---");
                if (close > first && items.Skip(first + 1).Take(close - first - 1).All(x => x.Kind != "table"))
                {
                    var lines = new List<string> { "---" };
                    lines.AddRange(items.Skip(first + 1).Take(close - first - 1).Where(x => x.PlainText.Trim().Length > 0).Select(x => x.PlainText.TrimEnd()));
                    lines.Add("---");
                    blocks.Add(new MdFrontmatter(lines));
                    i = close + 1;
                }
            }

            var counters = new int[MdListItem.MaxLevel + 1];
            int lastNumIdAtTop = -1;
            Item? previous = null;
            while (i < items.Count)
            {
                context.Token.ThrowIfCancellationRequested();
                Item item = items[i];
                bool startsFence = item.Kind != "table" && item.PlainText.TrimStart().StartsWith("```", StringComparison.Ordinal);
                if (item.Kind == "code" || startsFence)
                {
                    var lines = new List<string>();
                    bool fenced = startsFence || (item.Kind == "code" && item.PlainText.TrimStart().StartsWith("```", StringComparison.Ordinal));
                    if (fenced)
                    {
                        lines.Add(item.PlainText.TrimEnd());
                        i++;
                        while (i < items.Count && items[i].Kind != "table")
                        {
                            string line = items[i].PlainText.TrimEnd();
                            lines.Add(line);
                            i++;
                            if (line.Trim().Length >= 3 && line.Trim().Trim('`').Length == 0)
                            {
                                break;
                            }
                        }
                    }
                    else
                    {
                        lines.Add("```");
                        while (i < items.Count && items[i].Kind == "code" && !items[i].PlainText.TrimStart().StartsWith("```", StringComparison.Ordinal))
                        {
                            lines.Add(items[i].PlainText.TrimEnd());
                            i++;
                        }

                        while (lines.Count > 1 && lines[lines.Count - 1].Length == 0)
                        {
                            lines.RemoveAt(lines.Count - 1);
                        }

                        lines.Add("```");
                    }

                    blocks.Add(new MdCodeBlock(lines));
                    previous = null;
                    continue;
                }

                i++;
                switch (item.Kind)
                {
                    case "h":
                        if (item.Runs.Count > 0)
                        {
                            blocks.Add(new MdHeading(item.Level, item.Runs));
                        }

                        break;
                    case "table":
                        if (item.Rows.Count > 0)
                        {
                            blocks.Add(new MdTable(item.Rows.Select(r => (IReadOnlyList<IReadOnlyList<MdRun>>)r.Cast<IReadOnlyList<MdRun>>().ToList()).ToList()));
                        }

                        break;
                    case "li":
                        bool newList = previous == null || previous.Kind != "li" || (item.Level == 0 && item.NumId != lastNumIdAtTop);
                        if (newList)
                        {
                            Array.Clear(counters, 0, counters.Length);
                        }

                        if (item.Level == 0)
                        {
                            lastNumIdAtTop = item.NumId;
                        }

                        for (int deeper = item.Level + 1; deeper < counters.Length; deeper++)
                        {
                            counters[deeper] = 0;
                        }

                        counters[item.Level] = counters[item.Level] == 0 ? item.Start : counters[item.Level] + 1;
                        blocks.Add(new MdListItem(item.Ordered, item.Level, counters[item.Level], item.Runs));
                        break;
                    default:
                        if (item.Runs.Count > 0)
                        {
                            blocks.Add(new MdParagraph(item.Runs));
                        }

                        break;
                }

                // Đoạn rỗng giữa hai mục danh sách không cắt danh sách.
                if (item.Kind == "li" || item.Runs.Count > 0 || item.Kind == "table" || item.Kind == "h")
                {
                    previous = item;
                }
            }

            return blocks;
        }

        // ---------------- kiểu và đánh số ----------------

        private sealed class StyleInfo
        {
            public static readonly StyleInfo None = new StyleInfo();

            public int? HeadingLevel;
            public bool IsCode;
            public bool Bold;
            public bool Italic;
            public string? NumId;
            public string? Ilvl;
        }

        private struct ListFormat
        {
            public bool None;
            public bool Ordered;
            public int Start;
        }

        private sealed class ReadContext
        {
            private readonly Dictionary<string, XElement> _styles = new Dictionary<string, XElement>(StringComparer.Ordinal);
            private readonly Dictionary<string, StyleInfo> _resolved = new Dictionary<string, StyleInfo>(StringComparer.Ordinal);
            private readonly Dictionary<int, (int AbstractId, Dictionary<int, int> StartOverrides)> _nums = new Dictionary<int, (int, Dictionary<int, int>)>();
            private readonly Dictionary<int, XElement> _abstracts = new Dictionary<int, XElement>();

            public ReadContext(XDocument? styles, XDocument? numbering)
            {
                if (styles?.Root != null)
                {
                    foreach (XElement style in styles.Root.Elements(W + "style"))
                    {
                        string? id = (string?)style.Attribute(W + "styleId");
                        if (id != null)
                        {
                            _styles[id] = style;
                        }
                    }
                }

                if (numbering?.Root != null)
                {
                    foreach (XElement abs in numbering.Root.Elements(W + "abstractNum"))
                    {
                        if (TryInt((string?)abs.Attribute(W + "abstractNumId"), out int id))
                        {
                            _abstracts[id] = abs;
                        }
                    }

                    foreach (XElement num in numbering.Root.Elements(W + "num"))
                    {
                        if (TryInt((string?)num.Attribute(W + "numId"), out int numId)
                            && TryInt((string?)num.Element(W + "abstractNumId")?.Attribute(W + "val"), out int abstractId))
                        {
                            var overrides = new Dictionary<int, int>();
                            foreach (XElement lvl in num.Elements(W + "lvlOverride"))
                            {
                                if (TryInt((string?)lvl.Attribute(W + "ilvl"), out int ilvl)
                                    && TryInt((string?)lvl.Element(W + "startOverride")?.Attribute(W + "val"), out int start))
                                {
                                    overrides[ilvl] = start;
                                }
                            }

                            _nums[numId] = (abstractId, overrides);
                        }
                    }
                }
            }

            private readonly Dictionary<XElement, Dictionary<string, XElement>> _levels = new Dictionary<XElement, Dictionary<string, XElement>>();

            public CancellationToken Token { get; set; }

            public bool TrackedChanges { get; set; }

            public bool NoteReferences { get; set; }

            public bool DroppedContent { get; set; }

            public StyleInfo Style(string? id)
            {
                if (id == null)
                {
                    return StyleInfo.None;
                }

                if (_resolved.TryGetValue(id, out StyleInfo? cached))
                {
                    return cached;
                }

                // Đi ngược chuỗi basedOn bằng vòng lặp: đệ quy trên chuỗi hàng vạn kiểu làm tràn ngăn xếp, tắt luôn Revit.
                var chain = new List<string>();
                string? current = id;
                while (current != null && !_resolved.ContainsKey(current))
                {
                    Token.ThrowIfCancellationRequested();
                    _resolved[current] = new StyleInfo(); // chặn vòng lặp basedOn
                    chain.Add(current);
                    current = _styles.TryGetValue(current, out XElement? next) ? (string?)next.Element(W + "basedOn")?.Attribute(W + "val") : null;
                }

                StyleInfo parent = current == null ? StyleInfo.None : _resolved[current];
                for (int i = chain.Count - 1; i >= 0; i--)
                {
                    Fill(chain[i], _resolved[chain[i]], parent);
                    parent = _resolved[chain[i]];
                }

                return parent;
            }

            private void Fill(string id, StyleInfo info, StyleInfo parent)
            {
                string name = id;
                if (_styles.TryGetValue(id, out XElement? style))
                {
                    name = (string?)style.Element(W + "name")?.Attribute(W + "val") ?? id;
                    info.HeadingLevel = parent.HeadingLevel;
                    info.IsCode = parent.IsCode;
                    info.Bold = parent.Bold;
                    info.Italic = parent.Italic;
                    info.NumId = parent.NumId;
                    info.Ilvl = parent.Ilvl;

                    XElement? rPr = style.Element(W + "rPr");
                    info.Bold = Toggle(rPr?.Element(W + "b")) ?? info.Bold;
                    info.Italic = Toggle(rPr?.Element(W + "i")) ?? info.Italic;
                    if (IsMonospace(rPr?.Element(W + "rFonts")))
                    {
                        info.IsCode = true;
                    }

                    XElement? pPr = style.Element(W + "pPr");
                    XElement? numPr = pPr?.Element(W + "numPr");
                    info.NumId = (string?)numPr?.Element(W + "numId")?.Attribute(W + "val") ?? info.NumId;
                    info.Ilvl = (string?)numPr?.Element(W + "ilvl")?.Attribute(W + "val") ?? info.Ilvl;
                    string? outline = (string?)pPr?.Element(W + "outlineLvl")?.Attribute(W + "val");
                    if (TryInt(outline, out int level) && level >= 0 && level < 6)
                    {
                        info.HeadingLevel = level + 1;
                    }
                }

                string lower = name.Trim().ToLowerInvariant();
                string lowerId = id.ToLowerInvariant();
                for (int level = 1; level <= 6; level++)
                {
                    string n = level.ToString(CultureInfo.InvariantCulture);
                    if (lower == "heading " + n || lowerId == "heading" + n)
                    {
                        info.HeadingLevel = level;
                    }
                }

                if (lower == "title")
                {
                    info.HeadingLevel = 1;
                }

                if (id == DocxWriter.CodeStyle || id == DocxWriter.CodeCharStyle || lower.Contains("code") || lower == "html preformatted")
                {
                    info.IsCode = true;
                }

                if (lower == "strong")
                {
                    info.Bold = true;
                }
                else if (lower == "emphasis")
                {
                    info.Italic = true;
                }
            }

            public ListFormat Format(int numId, int ilvl)
            {
                if (!_nums.TryGetValue(numId, out var num))
                {
                    return new ListFormat { None = false, Ordered = false, Start = 1 };
                }

                int start = 1;
                string format = "decimal";
                if (_abstracts.TryGetValue(num.AbstractId, out XElement? abs))
                {
                    XElement? lvl = Level(abs, ilvl.ToString(CultureInfo.InvariantCulture));
                    format = (string?)lvl?.Element(W + "numFmt")?.Attribute(W + "val") ?? "decimal";
                    if (TryInt((string?)lvl?.Element(W + "start")?.Attribute(W + "val"), out int lvlStart))
                    {
                        start = lvlStart;
                    }
                }

                if (num.StartOverrides.TryGetValue(ilvl, out int overrideStart))
                {
                    start = overrideStart;
                }

                return new ListFormat
                {
                    None = format == "none",
                    Ordered = format != "bullet",
                    Start = Math.Max(0, start),
                };
            }

            /// <summary>Mức của một kiểu đánh số; lập bảng một lần để file rất nhiều mức không chậm theo bình phương.</summary>
            private XElement? Level(XElement abs, string ilvl)
            {
                if (!_levels.TryGetValue(abs, out Dictionary<string, XElement>? map))
                {
                    map = new Dictionary<string, XElement>(StringComparer.Ordinal);
                    foreach (XElement lvl in abs.Elements(W + "lvl"))
                    {
                        if ((string?)lvl.Attribute(W + "ilvl") is string key && !map.ContainsKey(key))
                        {
                            map.Add(key, lvl);
                        }
                    }

                    _levels.Add(abs, map);
                }

                return map.TryGetValue(ilvl, out XElement? found) ? found : null;
            }

            private static bool TryInt(string? text, out int value) =>
                int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        // ---------------- đọc XML an toàn ----------------

        private static XDocument? Load(Dictionary<string, ZipArchiveEntry> entries, string name, ReadBudget budget, CancellationToken token)
        {
            if (!entries.TryGetValue(name, out ZipArchiveEntry? entry))
            {
                return null;
            }

            byte[] bytes = budget.ReadAll(entry);
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersFromEntities = 1024,
                MaxCharactersInDocument = SkillLimits.MaxDocxUncompressedBytes,
                IgnoreComments = true,
                IgnoreProcessingInstructions = true,
            };
            // Bộ đọc khối gọi đệ quy theo độ lồng của XML: file lồng hàng vạn tầng làm tràn ngăn xếp, tắt luôn Revit (không bắt
            // được). Đếm độ sâu trước, quá thì coi là file hỏng.
            using (var stream = new CancellableReadStream(bytes, token))
            using (XmlReader reader = XmlReader.Create(stream, settings))
            {
                while (reader.Read())
                {
                    if (reader.Depth > MaxXmlDepth)
                    {
                        throw new SkillException(SkillErrors.DocxDamaged);
                    }
                }
            }

            using (var stream = new CancellableReadStream(bytes, token))
            using (XmlReader reader = XmlReader.Create(stream, settings))
            {
                return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
            }
        }
    }

    /// <summary>Đếm số byte giải nén thật sự đọc được; quá ngân sách thì dừng (không tin cỡ ghi trong file nén).</summary>
    internal sealed class ReadBudget
    {
        private long _remaining;

        private readonly CancellationToken _token;

        public ReadBudget(long limit, CancellationToken token = default)
        {
            _remaining = limit;
            _token = token;
        }

        public byte[] ReadAll(ZipArchiveEntry entry)
        {
            if (entry.Length > _remaining)
            {
                throw new SkillException(SkillErrors.DocxTooBigUnpacked);
            }

            using (Stream stream = entry.Open())
            using (var output = new MemoryStream())
            {
                var buffer = new byte[81920];
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    _token.ThrowIfCancellationRequested();
                    _remaining -= read;
                    if (_remaining < 0)
                    {
                        throw new SkillException(SkillErrors.DocxTooBigUnpacked);
                    }

                    output.Write(buffer, 0, read);
                }

                return output.ToArray();
            }
        }
    }

    /// <summary>Kiểm tên mục trong file nén (.zip, .docx).</summary>
    internal static class ZipPaths
    {
        private static readonly string[] Devices =
        {
            "con", "prn", "aux", "nul", "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
            "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9", "conin$", "conout$",
        };

        /// <summary>
        /// Tên mục an toàn: tương đối, không có <c>..</c>, không bắt đầu bằng <c>/</c> hay <c>\</c>, không có ổ đĩa / dấu hai
        /// chấm (luồng dữ liệu phụ của NTFS), không ký tự điều khiển, không phần nào là tên thiết bị của Windows.
        /// </summary>
        public static bool IsSafeEntryName(string? name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            if (name![0] == '/' || name[0] == '\\' || name.IndexOf(':') >= 0 || name.Any(char.IsControl))
            {
                return false;
            }

            foreach (string part in name.Replace('\\', '/').Split('/'))
            {
                if (part == ".." || part == ".")
                {
                    return false;
                }

                string stem = part.Split('.')[0].TrimEnd(' ').ToLowerInvariant();
                if (part.Length > 0 && Devices.Contains(stem))
                {
                    return false;
                }

                if (part.Length > 0 && (part.EndsWith(" ", StringComparison.Ordinal) || part.EndsWith(".", StringComparison.Ordinal)))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Ghép đích của quan hệ (rels) với thư mục gốc trong gói; trỏ ra ngoài gói thì null.</summary>
        public static string? Resolve(string folder, string target)
        {
            if (target.Contains("://"))
            {
                return null;
            }

            string combined = target.StartsWith("/", StringComparison.Ordinal) ? target.Substring(1) : folder + target;
            var parts = new List<string>();
            foreach (string part in combined.Replace('\\', '/').Split('/'))
            {
                if (part.Length == 0 || part == ".")
                {
                    continue;
                }

                if (part == "..")
                {
                    if (parts.Count == 0)
                    {
                        return null;
                    }

                    parts.RemoveAt(parts.Count - 1);
                    continue;
                }

                parts.Add(part);
            }

            return parts.Count == 0 ? null : string.Join("/", parts);
        }
    }
}
