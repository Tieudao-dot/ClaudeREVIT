using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using AIchatREVIT.Skills;

namespace AIchatREVIT.Chat.Tables
{
    /// <summary>Cờ của một lần đọc hết file Excel (thư mục dự án, TM1).</summary>
    internal sealed class XlsxWorkbookResult
    {
        public bool HasMacro { get; set; }

        public bool HasExternalLinks { get; set; }

        public bool HasHiddenSheet { get; set; }

        public bool Dates { get; set; }

        public bool Merged { get; set; }

        public bool MissingValue { get; set; }

        public bool CellsCut { get; set; }
    }

    /// <summary>
    /// Đọc trang đầu của file Excel (.xlsx), chỉ lấy giá trị, tự viết (không thêm thư viện). Theo cách đọc an toàn của bộ
    /// chuyển .docx giai đoạn 5 (<c>AIchatREVIT.Skills/Docx/DocxReader.cs</c>):
    /// <list type="bullet">
    /// <item>giới hạn cỡ file (<see cref="PromptLimits.MaxTableFileBytes"/>), số mục nén, và tổng số byte giải nén THẬT SỰ đọc
    /// được (<see cref="PromptLimits.MaxXlsxUncompressedBytes"/>; không tin cỡ ghi trong file nén) — chặn bom zip;</item>
    /// <item>XML đọc với DTD bị cấm, không có XmlResolver, giới hạn ký tự từ thực thể (chặn XXE và bom thực thể);</item>
    /// <item>không chạy macro, không mở liên kết ra ngoài hay file khác, không nạp nội dung nhúng (chỉ báo có);</item>
    /// <item>tên mục lạ (trỏ ra ngoài, tuyệt đối, tên thiết bị Windows) thì từ chối cả file; không ghi gì ra đĩa.</item>
    /// </list>
    /// Công thức: lấy giá trị đã tính sẵn lưu trong file (<c>&lt;v&gt;</c>), không tính lại. Ngày tháng: hiện dạng số như
    /// Excel lưu, có lưu ý. Ô gộp: giá trị chỉ ở ô đầu vùng gộp, có lưu ý.
    /// </summary>
    public static class XlsxTableReader
    {
        private const string MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private const string RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private const string PackageRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";

        private static readonly string[] Devices =
        {
            "con", "prn", "aux", "nul", "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
            "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9", "conin$", "conout$",
        };

        /// <summary>Mã định dạng số dựng sẵn của Excel là ngày / giờ (ECMA-376 phần 1, 18.8.30).</summary>
        private static readonly HashSet<int> BuiltInDateFormats = new HashSet<int>(
            Enumerable.Range(14, 9).Concat(Enumerable.Range(27, 10)).Concat(new[] { 45, 46, 47 }).Concat(Enumerable.Range(50, 9)));

        public static TableData Read(byte[] content)
        {
            if (content == null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            if (content.Length > PromptLimits.MaxTableFileBytes)
            {
                throw new TableException(ChatTexts.TableFileTooLarge(PromptLimits.MaxTableFileBytes));
            }

            if (content.Length < 4 || content[0] != (byte)'P' || content[1] != (byte)'K')
            {
                // .xlsx có mật khẩu là file OLE, không phải zip; .xls đổi đuôi cũng vậy.
                throw new TableException(ChatTexts.TableXlsxDamaged);
            }

            try
            {
                using (var stream = new MemoryStream(content, false))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    return Read(zip);
                }
            }
            catch (TableException)
            {
                throw;
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is XmlException || ex is IOException || ex is NotSupportedException
                || ex is ArgumentException || ex is InvalidOperationException || ex is FormatException || ex is OverflowException)
            {
                throw new TableException(ChatTexts.TableXlsxDamaged, ex);
            }
        }

        private static TableData Read(ZipArchive zip)
        {
            var builder = new TableBuilder();
            Package package = Open(zip, PromptLimits.MaxTableCellChars, out IReadOnlyCollection<string> names);
            if (names.Any(k => k.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase)))
            {
                builder.AddNote(ChatTexts.TableNoteMacro);
            }

            if (names.Any(k => k.StartsWith("xl/externalLinks/", StringComparison.OrdinalIgnoreCase)))
            {
                builder.AddNote(ChatTexts.TableNoteExternalLinks);
            }

            List<SheetRef> sheets = package.Sheets;

            // Trang đầu khách thấy là trang bảng tính (worksheet) hiện đầu tiên; trang biểu đồ (chartsheet) đứng đầu thì bỏ qua,
            // không báo "bảng không có dữ liệu" oan (bước test N8). Không có trang bảng tính nào thì lấy trang hiện đầu tiên như cũ.
            SheetRef? first = sheets.FirstOrDefault(s => s.Visible && IsWorksheet(package.Rels, s))
                ?? sheets.FirstOrDefault(s => s.Visible) ?? sheets.FirstOrDefault();
            if (first == null || !package.Rels.TryGetValue(first.RelationshipId, out Relationship? sheetRel) || !package.Entries.ContainsKey(sheetRel.Target))
            {
                throw new TableException(ChatTexts.TableXlsxDamaged);
            }

            if (sheets.Count > 1)
            {
                // Tên trang do file đặt: một dòng, cắt ngắn (có thể chứa xuống dòng &#10; và rất dài).
                builder.AddNote(ChatTexts.TableNoteFirstSheetOnly(TableBuilder.Short(first.Name, PromptLimits.MaxTableCellChars), sheets.Count));
            }

            package.LoadStringsAndStyles();
            var sink = new SheetSink
            {
                MaxCellChars = PromptLimits.MaxTableCellChars,
                KeptColumns = PromptLimits.MaxTableColumns * 4,
                IsFull = () => builder.IsFull,
                Skipped = hasValue => builder.AddRow(hasValue ? new[] { "x" } : new[] { string.Empty }),
                Row = (number, cells) =>
                {
                    int width = cells.Keys.Max() + 1;
                    builder.AddRow(Enumerable.Range(0, width).Select(i => cells.TryGetValue(i, out string? v) ? v : string.Empty));
                },
            };
            SheetFlags flags = ReadSheet(Bytes(package.Entries, sheetRel.Target, package.Budget), package.SharedStrings, package.DateStyles, sink);
            if (flags.Dates)
            {
                builder.AddNote(ChatTexts.TableNoteDatesAsNumbers);
            }

            if (flags.Merged)
            {
                builder.AddNote(ChatTexts.TableNoteMergedCells);
            }

            if (flags.MissingValue)
            {
                builder.AddNote(ChatTexts.TableNoteFormulaWithoutValue);
            }

            return builder.Build();
        }

        /// <summary>
        /// Thư mục dự án (TM1): đọc MỌI trang bảng tính, mọi dòng và mọi cột, đưa từng dòng cho <paramref name="row"/> (trả false
        /// thì dừng). Cùng cách đọc an toàn như <see cref="Read(byte[])"/>; hành vi đính kèm bảng không đổi.
        /// </summary>
        internal static XlsxWorkbookResult ReadWorkbook(byte[] content, Func<string, bool, int, SortedDictionary<int, string>, bool> row, CancellationToken token)
        {
            if (content.Length < 4 || content[0] != (byte)'P' || content[1] != (byte)'K')
            {
                throw new TableException(ChatTexts.TableXlsxDamaged);
            }

            try
            {
                using (var stream = new MemoryStream(content, false))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    Package package = Open(zip, MaxExcelCellChars, out IReadOnlyCollection<string> names, token);
                    package.LoadStringsAndStyles();
                    var result = new XlsxWorkbookResult
                    {
                        HasMacro = names.Any(k => k.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase)),
                        HasExternalLinks = names.Any(k => k.StartsWith("xl/externalLinks/", StringComparison.OrdinalIgnoreCase)),
                    };
                    bool stop = false;
                    foreach (SheetRef sheet in package.Sheets)
                    {
                        token.ThrowIfCancellationRequested();
                        if (!IsWorksheet(package.Rels, sheet))
                        {
                            continue;
                        }

                        if (!package.Rels.TryGetValue(sheet.RelationshipId, out Relationship? rel) || !package.Entries.ContainsKey(rel.Target))
                        {
                            throw new TableException(ChatTexts.TableXlsxDamaged);
                        }

                        result.HasHiddenSheet |= !sheet.Visible;
                        string name = TableBuilder.Short(sheet.Name, PromptLimits.MaxTableCellChars);
                        var sink = new SheetSink
                        {
                            MaxCellChars = MaxExcelCellChars,
                            KeptColumns = MaxExcelColumns,
                            IsFull = () => stop,
                            Skipped = hasValue => { },
                            Row = (number, cells) =>
                            {
                                token.ThrowIfCancellationRequested();
                                stop = !row(name, !sheet.Visible, number, cells);
                            },
                        };
                        SheetFlags flags = ReadSheet(Bytes(package.Entries, rel.Target, package.Budget), package.SharedStrings, package.DateStyles, sink, token);
                        result.Dates |= flags.Dates;
                        result.Merged |= flags.Merged;
                        result.MissingValue |= flags.MissingValue;
                        result.CellsCut |= flags.CellsCut;
                        if (stop)
                        {
                            break;
                        }
                    }

                    return result;
                }
            }
            catch (TableException)
            {
                throw;
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is XmlException || ex is IOException || ex is NotSupportedException
                || ex is ArgumentException || ex is InvalidOperationException || ex is FormatException || ex is OverflowException)
            {
                throw new TableException(ChatTexts.TableXlsxDamaged, ex);
            }
        }

        /// <summary>Giới hạn của chính định dạng Excel: 32 767 ký tự mỗi ô, 16 384 cột.</summary>
        private const int MaxExcelCellChars = 32767;

        private const int MaxExcelColumns = 16384;

        private sealed class Package
        {
            public Package(Dictionary<string, ZipArchiveEntry> entries, ReadBudget budget, string folder, Dictionary<string, Relationship> rels, List<SheetRef> sheets, int maxCellChars)
            {
                Entries = entries;
                Budget = budget;
                Folder = folder;
                Rels = rels;
                Sheets = sheets;
                MaxCellChars = maxCellChars;
            }

            public Dictionary<string, ZipArchiveEntry> Entries { get; }

            public ReadBudget Budget { get; }

            private string Folder { get; }

            private int MaxCellChars { get; }

            public Dictionary<string, Relationship> Rels { get; }

            public List<SheetRef> Sheets { get; }

            public List<string> SharedStrings { get; private set; } = new List<string>();

            public HashSet<int> DateStyles { get; private set; } = new HashSet<int>();

            public void LoadStringsAndStyles()
            {
                Relationship? stringsRel = Rels.Values.FirstOrDefault(r => r.Type.EndsWith("/sharedStrings", StringComparison.Ordinal));
                string sharedPart = stringsRel?.Target ?? Folder + "sharedStrings.xml";
                if (Entries.ContainsKey(sharedPart))
                {
                    SharedStrings = ReadSharedStrings(Bytes(Entries, sharedPart, Budget), MaxCellChars, Budget.Token);
                }

                Relationship? stylesRel = Rels.Values.FirstOrDefault(r => r.Type.EndsWith("/styles", StringComparison.Ordinal));
                string stylesPart = stylesRel?.Target ?? Folder + "styles.xml";
                if (Entries.ContainsKey(stylesPart))
                {
                    DateStyles = ReadDateStyles(Bytes(Entries, stylesPart, Budget), Budget.Token);
                }
            }
        }

        private static Package Open(ZipArchive zip, int maxCellChars, out IReadOnlyCollection<string> names, CancellationToken token = default)
        {
            if (zip.Entries.Count > PromptLimits.MaxXlsxEntries)
            {
                throw new TableException(ChatTexts.TableXlsxDamaged);
            }

            var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                if (!IsSafeEntryName(entry.FullName))
                {
                    throw new TableException(ChatTexts.TableXlsxDamaged);
                }

                entries[entry.FullName.Replace('\\', '/')] = entry;
            }

            names = entries.Keys;
            var budget = new ReadBudget(PromptLimits.MaxXlsxUncompressedBytes, token);

            // _rels/.rels → workbook (thường xl/workbook.xml).
            string workbookPart = "xl/workbook.xml";
            foreach (Relationship rel in Relationships(entries, "_rels/.rels", string.Empty, budget))
            {
                if (rel.Type.EndsWith("/officeDocument", StringComparison.Ordinal) && entries.ContainsKey(rel.Target))
                {
                    workbookPart = rel.Target;
                    break;
                }
            }

            if (!entries.ContainsKey(workbookPart))
            {
                throw new TableException(ChatTexts.TableXlsxDamaged);
            }

            string folder = workbookPart.Contains("/") ? workbookPart.Substring(0, workbookPart.LastIndexOf('/') + 1) : string.Empty;
            string relsPart = folder + "_rels/" + workbookPart.Substring(folder.Length) + ".rels";
            Dictionary<string, Relationship> workbookRels = Relationships(entries, relsPart, folder, budget).ToDictionary(r => r.Id, StringComparer.Ordinal);

            List<SheetRef> sheets = ReadSheets(Bytes(entries, workbookPart, budget), token);
            return new Package(entries, budget, folder, workbookRels, sheets, maxCellChars);
        }

        // ---------------- workbook, quan hệ ----------------

        private sealed class Relationship
        {
            public Relationship(string id, string type, string target)
            {
                Id = id;
                Type = type;
                Target = target;
            }

            public string Id { get; }

            public string Type { get; }

            public string Target { get; }
        }

        private sealed class SheetRef
        {
            public SheetRef(string name, string relationshipId, bool visible)
            {
                Name = name;
                RelationshipId = relationshipId;
                Visible = visible;
            }

            public string Name { get; }

            public string RelationshipId { get; }

            public bool Visible { get; }
        }

        private static bool IsWorksheet(Dictionary<string, Relationship> workbookRels, SheetRef sheet) =>
            workbookRels.TryGetValue(sheet.RelationshipId, out Relationship? rel) && rel.Type.EndsWith("/worksheet", StringComparison.Ordinal);

        /// <summary>Quan hệ trong gói; đích ở ngoài (TargetMode="External", có "://") bị bỏ qua, không bao giờ mở.</summary>
        private static List<Relationship> Relationships(Dictionary<string, ZipArchiveEntry> entries, string part, string folder, ReadBudget budget)
        {
            var result = new List<Relationship>();
            if (!entries.ContainsKey(part))
            {
                return result;
            }

            using (XmlReader reader = Xml(Bytes(entries, part, budget), budget.Token))
            {
                while (reader.Read())
                {
                    if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "Relationship" || reader.NamespaceURI != PackageRelNs)
                    {
                        continue;
                    }

                    string? id = reader.GetAttribute("Id");
                    string? type = reader.GetAttribute("Type");
                    string? target = reader.GetAttribute("Target");
                    if (id == null || type == null || target == null
                        || string.Equals(reader.GetAttribute("TargetMode"), "External", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string? resolved = Resolve(folder, target);
                    if (resolved != null)
                    {
                        result.Add(new Relationship(id, type, resolved));
                    }
                }
            }

            return result;
        }

        private static List<SheetRef> ReadSheets(byte[] workbook, CancellationToken token)
        {
            var sheets = new List<SheetRef>();
            using (XmlReader reader = Xml(workbook, token))
            {
                while (reader.Read())
                {
                    if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "sheet" && reader.NamespaceURI == MainNs)
                    {
                        string name = reader.GetAttribute("name") ?? string.Empty;
                        string? id = reader.GetAttribute("id", RelNs);
                        string state = reader.GetAttribute("state") ?? "visible";
                        if (id != null)
                        {
                            sheets.Add(new SheetRef(name, id, state == "visible"));
                        }
                    }
                }
            }

            return sheets;
        }

        // ---------------- chuỗi dùng chung, kiểu ô ----------------

        private static List<string> ReadSharedStrings(byte[] content, int maxCellChars, CancellationToken token)
        {
            var strings = new List<string>();
            using (XmlReader reader = Xml(content, token))
            {
                while (reader.Read())
                {
                    if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "si" && reader.NamespaceURI == MainNs)
                    {
                        strings.Add(ReadRichText(reader, maxCellChars));
                    }
                }
            }

            return strings;
        }

        /// <summary>
        /// Chữ của một <c>si</c> / <c>is</c>: mọi <c>t</c>, bỏ phần phiên âm (<c>rPh</c>). Đứng ở thẻ mở; xong thì đứng ở thẻ
        /// đóng của nó (hoặc chính nó nếu là thẻ rỗng).
        /// </summary>
        private static string ReadRichText(XmlReader reader, int maxCellChars)
        {
            if (reader.IsEmptyElement)
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            int depth = reader.Depth;
            reader.Read();
            while (!reader.EOF && reader.Depth > depth)
            {
                if (reader.NodeType == XmlNodeType.Element && reader.NamespaceURI == MainNs)
                {
                    if (reader.LocalName == "rPh" || reader.LocalName == "phoneticPr")
                    {
                        reader.Skip();
                        continue;
                    }

                    if (reader.LocalName == "t")
                    {
                        string text = reader.ReadElementContentAsString();
                        if (sb.Length <= maxCellChars)
                        {
                            sb.Append(text);
                        }

                        continue;
                    }
                }

                reader.Read();
            }

            return sb.ToString();
        }

        /// <summary>Chỉ số kiểu ô (cellXfs) có định dạng ngày / giờ.</summary>
        private static HashSet<int> ReadDateStyles(byte[] content, CancellationToken token)
        {
            var customDate = new HashSet<int>();
            var result = new HashSet<int>();
            using (XmlReader reader = Xml(content, token))
            {
                bool inCellXfs = false;
                int index = 0;
                while (reader.Read())
                {
                    if (reader.NamespaceURI != MainNs)
                    {
                        continue;
                    }

                    if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "numFmt")
                    {
                        if (int.TryParse(reader.GetAttribute("numFmtId"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)
                            && IsDateFormatCode(reader.GetAttribute("formatCode")))
                        {
                            customDate.Add(id);
                        }
                    }
                    else if (reader.LocalName == "cellXfs")
                    {
                        inCellXfs = reader.NodeType == XmlNodeType.Element && !reader.IsEmptyElement;
                    }
                    else if (inCellXfs && reader.NodeType == XmlNodeType.Element && reader.LocalName == "xf")
                    {
                        if (int.TryParse(reader.GetAttribute("numFmtId"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int format)
                            && (BuiltInDateFormats.Contains(format) || customDate.Contains(format)))
                        {
                            result.Add(index);
                        }

                        index++;
                    }
                }
            }

            return result;
        }

        internal static bool IsDateFormatCode(string? code)
        {
            if (string.IsNullOrEmpty(code))
            {
                return false;
            }

            // Bỏ chữ trong ngoặc kép, phần [màu] / [$-vi-VN], ký tự thoát; còn d hoặc y thì là ngày. Duyệt một lượt, cho kết quả như
            // biểu thức "\"[^\"]*\"|\[[^\]]*\]|\\." dùng trước đây: biểu thức đó chậm theo bình phương khi có rất nhiều dấu mở mà không
            // đóng, và không dừng được.
            string text = code!;
            bool noQuote = false;
            bool noBracket = false;
            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                if (c == '"' && !noQuote)
                {
                    int close = text.IndexOf('"', i + 1);
                    if (close >= 0)
                    {
                        i = close + 1;
                        continue;
                    }

                    noQuote = true;
                }
                else if (c == '[' && !noBracket)
                {
                    int close = text.IndexOf(']', i + 1);
                    if (close >= 0)
                    {
                        i = close + 1;
                        continue;
                    }

                    noBracket = true;
                }
                else if (c == '\\' && i + 1 < text.Length && text[i + 1] != '\n')
                {
                    i += 2;
                    continue;
                }

                if (c == 'd' || c == 'D' || c == 'y' || c == 'Y')
                {
                    return true;
                }

                i++;
            }

            return false;
        }

        // ---------------- trang tính ----------------

        private sealed class SheetSink
        {
            public int MaxCellChars;
            public int KeptColumns;
            public Func<bool> IsFull = () => false;
            public Action<bool> Skipped = _ => { };
            public Action<int, SortedDictionary<int, string>> Row = (_, __) => { };
        }

        private struct SheetFlags
        {
            public bool Merged;
            public bool MissingValue;
            public bool Dates;
            public bool CellsCut;
        }

        private static SheetFlags ReadSheet(byte[] content, List<string> sharedStrings, HashSet<int> dateStyles, SheetSink sink, CancellationToken token = default)
        {
            var flags = default(SheetFlags);
            int rowNumber = 0;
            using (XmlReader reader = Xml(content, token))
            {
                while (reader.Read())
                {
                    if (reader.NodeType != XmlNodeType.Element || reader.NamespaceURI != MainNs)
                    {
                        continue;
                    }

                    if (reader.LocalName == "mergeCell")
                    {
                        flags.Merged = true;
                    }
                    else if (reader.LocalName == "row")
                    {
                        rowNumber = int.TryParse(reader.GetAttribute("r"), NumberStyles.None, CultureInfo.InvariantCulture, out int r) ? r : rowNumber + 1;
                        if (sink.IsFull())
                        {
                            // Đủ số dòng giữ lại: dòng sau chỉ đếm để báo, không đọc ô.
                            sink.Skipped(!reader.IsEmptyElement && RowHasValue(reader));
                            continue;
                        }

                        var cells = new SortedDictionary<int, string>();
                        if (!reader.IsEmptyElement)
                        {
                            int depth = reader.Depth;
                            int next = 0;
                            while (reader.Read() && reader.Depth > depth)
                            {
                                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "c" && reader.NamespaceURI == MainNs)
                                {
                                    token.ThrowIfCancellationRequested();
                                    int column = ColumnIndex(reader.GetAttribute("r")) ?? next;
                                    next = column + 1;
                                    CellValue value = ReadCell(reader, sharedStrings, dateStyles, sink.MaxCellChars);
                                    flags.MissingValue |= value.MissingValue;
                                    flags.Dates |= value.IsDate;
                                    flags.CellsCut |= value.Text.Length > sink.MaxCellChars;
                                    if (value.Text.Length > 0 && column < sink.KeptColumns)
                                    {
                                        // Cột quá xa bên phải (gấp 4 lần giới hạn) không giữ, chỉ để biết có cột bị bỏ.
                                        cells[column] = value.Text;
                                    }
                                    else if (value.Text.Length > 0)
                                    {
                                        cells[sink.KeptColumns] = value.Text;
                                    }
                                }
                            }
                        }

                        if (cells.Count > 0)
                        {
                            sink.Row(rowNumber, cells);
                        }
                    }
                }
            }

            return flags;
        }

        /// <summary>Dòng (đứng ở thẻ mở <c>row</c>) có ô nào có giá trị không; đọc hết dòng.</summary>
        private static bool RowHasValue(XmlReader reader)
        {
            if (reader.IsEmptyElement)
            {
                return false;
            }

            bool any = false;
            int depth = reader.Depth;
            while (reader.Read() && reader.Depth > depth)
            {
                if (reader.NodeType == XmlNodeType.Element && (reader.LocalName == "v" || reader.LocalName == "t") && !reader.IsEmptyElement)
                {
                    any = true;
                }
            }

            return any;
        }

        private struct CellValue
        {
            public string Text;
            public bool MissingValue;
            public bool IsDate;
        }

        /// <summary>Đứng ở thẻ mở <c>c</c>: đọc giá trị theo kiểu <c>t</c>; xong thì đứng ở thẻ đóng <c>c</c> (hoặc chính nó nếu rỗng).</summary>
        private static CellValue ReadCell(XmlReader reader, List<string> sharedStrings, HashSet<int> dateStyles, int maxCellChars)
        {
            string type = reader.GetAttribute("t") ?? "n";
            int.TryParse(reader.GetAttribute("s"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int style);
            var result = new CellValue { Text = string.Empty };
            if (reader.IsEmptyElement)
            {
                return result;
            }

            string? raw = null;
            string? inline = null;
            bool formula = false;
            int depth = reader.Depth;
            reader.Read();
            while (!reader.EOF && reader.Depth > depth)
            {
                if (reader.NodeType == XmlNodeType.Element && reader.NamespaceURI == MainNs)
                {
                    if (reader.LocalName == "v")
                    {
                        raw = reader.ReadElementContentAsString();
                        continue;
                    }

                    if (reader.LocalName == "f")
                    {
                        formula = true;
                        reader.Skip();
                        continue;
                    }

                    if (reader.LocalName == "is")
                    {
                        inline = ReadRichText(reader, maxCellChars);
                    }
                }

                reader.Read();
            }

            switch (type)
            {
                case "s":
                    if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int index) && index >= 0 && index < sharedStrings.Count)
                    {
                        result.Text = sharedStrings[index];
                    }

                    break;
                case "inlineStr":
                    result.Text = inline ?? string.Empty;
                    break;
                case "b":
                    result.Text = raw == null ? string.Empty : raw.Trim() == "1" ? "TRUE" : "FALSE";
                    break;
                case "str":
                case "e":
                    result.Text = raw ?? string.Empty;
                    break;
                default:
                    if (raw != null && double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
                    {
                        result.Text = number.ToString("G15", CultureInfo.InvariantCulture);
                        result.IsDate = dateStyles.Contains(style);
                    }
                    else
                    {
                        result.Text = raw ?? string.Empty;
                    }

                    break;
            }

            result.MissingValue = formula && raw == null;
            return result;
        }

        /// <summary>"AB12" → 27 (cột tính từ 0); không đọc được thì null.</summary>
        internal static int? ColumnIndex(string? reference)
        {
            if (string.IsNullOrEmpty(reference))
            {
                return null;
            }

            int column = 0;
            int letters = 0;
            foreach (char c in reference!)
            {
                char upper = char.ToUpperInvariant(c);
                if (upper < 'A' || upper > 'Z')
                {
                    break;
                }

                column = (column * 26) + (upper - 'A' + 1);
                letters++;
                if (letters > 3)
                {
                    return null; // Excel có tối đa 3 chữ cái (XFD).
                }
            }

            return letters == 0 ? (int?)null : column - 1;
        }

        // ---------------- đọc an toàn ----------------

        private static byte[] Bytes(Dictionary<string, ZipArchiveEntry> entries, string name, ReadBudget budget)
        {
            if (!entries.TryGetValue(name, out ZipArchiveEntry? entry))
            {
                throw new TableException(ChatTexts.TableXlsxDamaged);
            }

            return budget.ReadAll(entry);
        }

        private static XmlReader Xml(byte[] content, CancellationToken token)
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersFromEntities = 1024,
                MaxCharactersInDocument = PromptLimits.MaxXlsxUncompressedBytes,
                IgnoreComments = true,
                IgnoreProcessingInstructions = true,
                IgnoreWhitespace = false,
            };
            return XmlReader.Create(new CancellableReadStream(content, token), settings);
        }

        /// <summary>Đếm số byte giải nén thật sự đọc được; quá ngân sách thì dừng (không tin cỡ ghi trong file nén).</summary>
        private sealed class ReadBudget
        {
            private long _remaining;

            public ReadBudget(long limit, CancellationToken token)
            {
                _remaining = limit;
                Token = token;
            }

            public CancellationToken Token { get; }

            public byte[] ReadAll(ZipArchiveEntry entry)
            {
                if (entry.Length > _remaining)
                {
                    throw new TableException(ChatTexts.TableXlsxTooBigUnpacked);
                }

                using (Stream stream = entry.Open())
                using (var output = new MemoryStream())
                {
                    var buffer = new byte[PromptLimits.ReadBufferBytes];
                    int read;
                    while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        Token.ThrowIfCancellationRequested();
                        _remaining -= read;
                        if (_remaining < 0)
                        {
                            throw new TableException(ChatTexts.TableXlsxTooBigUnpacked);
                        }

                        output.Write(buffer, 0, read);
                    }

                    return output.ToArray();
                }
            }
        }

        /// <summary>
        /// Tên mục an toàn (như <c>ZipPaths.IsSafeEntryName</c> của Skill vẽ): tương đối, không <c>..</c>, không bắt đầu bằng
        /// <c>/</c> hay <c>\</c>, không có dấu hai chấm, không ký tự điều khiển, không phần nào là tên thiết bị của Windows.
        /// </summary>
        internal static bool IsSafeEntryName(string? name)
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
            }

            return true;
        }

        /// <summary>Ghép đích của quan hệ với thư mục trong gói; trỏ ra ngoài gói thì null.</summary>
        private static string? Resolve(string folder, string target)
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
