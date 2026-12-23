using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Một trang của file Excel: tên trang (đã làm sạch bằng <see cref="XlsxWriter.SheetNames"/>), các dòng chữ.</summary>
    public sealed class XlsxSheet
    {
        public XlsxSheet(string name, IReadOnlyList<IReadOnlyList<string>> rows, int boldRows)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Rows = rows ?? throw new ArgumentNullException(nameof(rows));
            BoldRows = Math.Max(0, boldRows);
        }

        public string Name { get; }

        /// <summary>Các dòng, mỗi dòng là chữ của từng ô (theo thứ tự cột).</summary>
        public IReadOnlyList<IReadOnlyList<string>> Rows { get; }

        /// <summary>Số dòng đầu in đậm (tiêu đề bảng, tên cột).</summary>
        public int BoldRows { get; }
    }

    /// <summary>
    /// Đợt nâng cấp 2, bước M2 (Đ3): ghi file Excel <c>.xlsx</c> tự viết, không thêm thư viện. File là gói ZIP gồm
    /// <c>[Content_Types].xml</c>, <c>_rels/.rels</c>, <c>xl/workbook.xml</c>, <c>xl/_rels/workbook.xml.rels</c>, <c>xl/styles.xml</c>
    /// (một kiểu chữ đậm cho dòng tiêu đề) và <c>xl/worksheets/sheet&lt;n&gt;.xml</c>.
    /// <list type="bullet">
    /// <item>Ô chữ ghi dạng "inline string" (<c>t="inlineStr"</c>): Excel không bao giờ coi là công thức, kể cả chữ bắt đầu bằng
    /// <c>=</c>, <c>+</c>, <c>-</c>, <c>@</c> (chặn kiểu "chèn công thức" của CSV).</item>
    /// <item>Ô chỉ có một số (dạng invariant, không đơn vị, không số 0 đầu, tối đa 15 chữ số) ghi dạng số để cộng được.</item>
    /// <item>Ký tự XML không hợp lệ (ký tự điều khiển, nửa cặp surrogate) bị bỏ; ô dài quá <see cref="MaxCellChars"/> bị cắt.</item>
    /// <item>Không ghi công thức, macro, liên kết ngoài. Dựng cả gói trong bộ nhớ rồi mới tạo file (không ghi đè file đã có), nên
    /// lỗi khi dựng gói không để lại file dở.</item>
    /// </list>
    /// Thuần .NET (netstandard2.0), dùng chung cho Revit thật và Revit giả (test đọc lại được).
    /// </summary>
    public static class XlsxWriter
    {
        /// <summary>Số ký tự tối đa của một ô Excel (giới hạn của Excel; số kỹ thuật, khách không chọn).</summary>
        public const int MaxCellChars = 32767;

        /// <summary>Số ký tự tối đa của tên trang Excel (giới hạn của Excel; số kỹ thuật).</summary>
        public const int MaxSheetNameChars = 31;

        /// <summary>Số chữ số có nghĩa tối đa của ô ghi dạng số (Excel giữ đúng 15 chữ số; số kỹ thuật).</summary>
        private const int MaxNumberDigits = 15;

        private const string MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private const string RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private const string PackageRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";
        private const string ContentTypesNs = "http://schemas.openxmlformats.org/package/2006/content-types";

        // Bước test M2: neo cuối bằng \z, không dùng $ (trong .NET, $ khớp cả trước dấu xuống dòng cuối: "12\n" từng bị ghi thành ô số
        // "<v>12\n</v>", Excel báo file hỏng hoặc đọc sai).
        private static readonly Regex NumberPattern = new Regex(@"^-?(0|[1-9][0-9]*)(\.[0-9]+)?\z");

        /// <summary>
        /// Ghi file <paramref name="path"/> (chưa có; thư mục phải có sẵn). Dựng cả gói trong bộ nhớ trước, rồi mới tạo file
        /// (<see cref="FileMode.CreateNew"/>: không ghi đè) và ghi một lần, để lỗi khi dựng gói không để lại file dở.
        /// <para>
        /// Bước khép lượt A: ổ không đủ chỗ cho cả gói thì báo lỗi TRƯỚC khi tạo file (không có file dở). Đĩa vẫn lỗi giữa lúc ghi (ổ
        /// đầy vì chương trình khác ghi cùng lúc) thì lớp lõi không tự xoá file (luật <c>SafetyBypassTests</c>): câu lỗi gửi Claude
        /// nêu đúng tên file có thể dở để khách tự xoá.
        /// </para>
        /// </summary>
        public static void Write(string path, IReadOnlyList<XlsxSheet> sheets) => Write(path, sheets, ExportLocations.FreeBytesOf, null);

        /// <summary>Cho test: dung lượng ổ giả, và luồng ghi giả (đĩa đầy giữa chừng). <paramref name="wrap"/> null = ghi thẳng.</summary>
        internal static void Write(string path, IReadOnlyList<XlsxSheet> sheets, Func<string, long?> freeBytes, Func<Stream, Stream>? wrap)
        {
            if (path == null)
            {
                throw new ArgumentNullException(nameof(path));
            }

            if (sheets == null || sheets.Count == 0)
            {
                throw new ArgumentException("A workbook needs at least one sheet.", nameof(sheets));
            }

            if (freeBytes == null)
            {
                throw new ArgumentNullException(nameof(freeBytes));
            }

            using (var buffer = new MemoryStream())
            {
                WriteTo(buffer, sheets);

                string file = Path.GetFileName(path);
                string? folder = Path.GetDirectoryName(path);
                long? free = freeBytes(string.IsNullOrEmpty(folder) ? path : folder!);
                if (free.HasValue && free.Value < buffer.Length)
                {
                    throw new ToolException(ExportErrors.NotEnoughDiskSpaceForFile(file, buffer.Length, free.Value));
                }

                // Không đệm trong FileStream (bufferSize 1): gói đã nằm trọn trong bộ nhớ; lỗi đĩa ném ngay trong try bên dưới, lúc đóng
                // file không còn gì để ghi nên không ném lỗi thứ hai che mất câu báo file dở.
                // Kiểm vị trí thật của file vừa tạo TRƯỚC khi ghi byte nào (Files/PathPin.cs).
                FileStream created;
                try
                {
                    created = ExportHold.CreateNewFile(path, FileMode.CreateNew);
                }
                catch (PinException ex)
                {
                    throw new ToolException(ExportErrors.CannotHold(ex.Message), ex);
                }

                using (FileStream stream = created)
                {
                    // File đã tạo: từ đây lỗi đĩa có thể để lại file dở. Lỗi trước dòng này (file đã có…) vẫn ném nguyên như cũ.
                    try
                    {
                        Stream target = wrap == null ? stream : wrap(stream);
                        buffer.Position = 0;
                        buffer.CopyTo(target);
                        target.Flush();
                        stream.Flush(true);
                    }
                    catch (IOException ex)
                    {
                        throw new ToolException(ExportErrors.IncompleteFile(file, string.IsNullOrEmpty(folder) ? null : Path.GetFileName(folder)), ex);
                    }
                }
            }
        }

        /// <summary>Ghi gói <c>.xlsx</c> vào <paramref name="stream"/>.</summary>
        public static void WriteTo(Stream stream, IReadOnlyList<XlsxSheet> sheets)
        {
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            {
                Entry(zip, "[Content_Types].xml", w => ContentTypes(w, sheets.Count));
                Entry(zip, "_rels/.rels", PackageRels);
                Entry(zip, "xl/workbook.xml", w => Workbook(w, sheets));
                Entry(zip, "xl/_rels/workbook.xml.rels", w => WorkbookRels(w, sheets.Count));
                Entry(zip, "xl/styles.xml", Styles);
                for (int i = 0; i < sheets.Count; i++)
                {
                    XlsxSheet sheet = sheets[i];
                    Entry(zip, "xl/worksheets/sheet" + (i + 1).ToString(CultureInfo.InvariantCulture) + ".xml", w => Worksheet(w, sheet));
                }
            }
        }

        /// <summary>
        /// Tên trang Excel hợp lệ, không trùng (so không phân biệt hoa thường), cùng thứ tự với <paramref name="names"/>: bỏ ký tự
        /// <c>[ ] : * ? / \</c> và ký tự điều khiển, bỏ dấu nháy đơn đầu / cuối, cắt <see cref="MaxSheetNameChars"/> ký tự, tên rỗng
        /// hay "History" (Excel giữ riêng) thì đặt "Sheet&lt;n&gt;", trùng thì thêm " (2)", " (3)"…
        /// </summary>
        public static IReadOnlyList<string> SheetNames(IEnumerable<string?> names)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<string>();
            int index = 0;
            foreach (string? raw in names)
            {
                index++;
                var builder = new StringBuilder();
                foreach (char c in XmlSafe(raw ?? string.Empty))
                {
                    if (!char.IsControl(c) && "[]:*?/\\".IndexOf(c) < 0)
                    {
                        builder.Append(c);
                    }
                }

                string name = Cut(builder.ToString().Trim().Trim('\''), MaxSheetNameChars).Trim().Trim('\'');
                if (name.Length == 0 || string.Equals(name, "History", StringComparison.OrdinalIgnoreCase))
                {
                    name = "Sheet" + index.ToString(CultureInfo.InvariantCulture);
                }

                string unique = name;
                for (int n = 2; used.Contains(unique); n++)
                {
                    string suffix = " (" + n.ToString(CultureInfo.InvariantCulture) + ")";
                    unique = Cut(name, MaxSheetNameChars - suffix.Length).TrimEnd().Trim('\'') + suffix;
                }

                used.Add(unique);
                result.Add(unique);
            }

            return result;
        }

        /// <summary>Chữ của ô có ghi dạng số không (để cộng được trong Excel).</summary>
        public static bool IsNumber(string? text)
        {
            if (text == null || !NumberPattern.IsMatch(text))
            {
                return false;
            }

            int digits = text.Count(char.IsDigit);
            return digits <= MaxNumberDigits;
        }

        /// <summary>Bỏ ký tự không được phép trong XML 1.0 (ký tự điều khiển trừ tab / xuống dòng, nửa cặp surrogate, U+FFFE / U+FFFF).</summary>
        public static string XmlSafe(string text)
        {
            var builder = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                    {
                        builder.Append(c).Append(text[i + 1]);
                        i++;
                    }

                    continue;
                }

                if (char.IsLowSurrogate(c))
                {
                    continue;
                }

                bool ok = c == '\t' || c == '\n' || c == '\r' || (c >= ' ' && c <= '\uD7FF') || (c >= '\uE000' && c <= '\uFFFD');
                if (ok)
                {
                    builder.Append(c);
                }
            }

            return builder.ToString();
        }

        /// <summary>Tên cột Excel của cột thứ <paramref name="column"/> (đếm từ 0): A, B, …, Z, AA…</summary>
        public static string ColumnName(int column)
        {
            var builder = new StringBuilder();
            for (int n = column + 1; n > 0; n = (n - 1) / 26)
            {
                builder.Insert(0, (char)('A' + ((n - 1) % 26)));
            }

            return builder.ToString();
        }

        private static string Cut(string text, int max)
        {
            if (text.Length <= max)
            {
                return text;
            }

            // Không cắt giữa một cặp surrogate.
            int length = char.IsHighSurrogate(text[max - 1]) ? max - 1 : max;
            return text.Substring(0, length);
        }

        private static void Entry(ZipArchive zip, string name, Action<XmlWriter> write)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name, CompressionLevel.Optimal);

            // Giờ ghi cố định (như DocxWriter): cùng bảng cho cùng file, byte nào cũng giống nhau; trước đây giờ ghi lấy theo đồng hồ nên hai
            // lần ghi cách nhau vài giây cho hai file khác byte (làm test KhepAExportTests chập chờn) và file lộ giờ máy.
            entry.LastWriteTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
            using (Stream stream = entry.Open())
            using (XmlWriter writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false), CloseOutput = false }))
            {
                writer.WriteStartDocument(true);
                write(writer);
                writer.WriteEndDocument();
            }
        }

        private static void ContentTypes(XmlWriter w, int sheetCount)
        {
            w.WriteStartElement("Types", ContentTypesNs);
            Default(w, "rels", "application/vnd.openxmlformats-package.relationships+xml");
            Default(w, "xml", "application/xml");
            Override(w, "/xl/workbook.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml");
            Override(w, "/xl/styles.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml");
            for (int i = 1; i <= sheetCount; i++)
            {
                Override(w, "/xl/worksheets/sheet" + i.ToString(CultureInfo.InvariantCulture) + ".xml",
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml");
            }

            w.WriteEndElement();
        }

        private static void Default(XmlWriter w, string extension, string type)
        {
            w.WriteStartElement("Default", ContentTypesNs);
            w.WriteAttributeString("Extension", extension);
            w.WriteAttributeString("ContentType", type);
            w.WriteEndElement();
        }

        private static void Override(XmlWriter w, string part, string type)
        {
            w.WriteStartElement("Override", ContentTypesNs);
            w.WriteAttributeString("PartName", part);
            w.WriteAttributeString("ContentType", type);
            w.WriteEndElement();
        }

        private static void PackageRels(XmlWriter w)
        {
            w.WriteStartElement("Relationships", PackageRelNs);
            Relationship(w, "rId1", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument", "xl/workbook.xml");
            w.WriteEndElement();
        }

        private static void WorkbookRels(XmlWriter w, int sheetCount)
        {
            w.WriteStartElement("Relationships", PackageRelNs);
            for (int i = 1; i <= sheetCount; i++)
            {
                Relationship(w, "rId" + i.ToString(CultureInfo.InvariantCulture), "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet",
                    "worksheets/sheet" + i.ToString(CultureInfo.InvariantCulture) + ".xml");
            }

            Relationship(w, "rId" + (sheetCount + 1).ToString(CultureInfo.InvariantCulture), "http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles",
                "styles.xml");
            w.WriteEndElement();
        }

        private static void Relationship(XmlWriter w, string id, string type, string target)
        {
            w.WriteStartElement("Relationship", PackageRelNs);
            w.WriteAttributeString("Id", id);
            w.WriteAttributeString("Type", type);
            w.WriteAttributeString("Target", target);
            w.WriteEndElement();
        }

        private static void Workbook(XmlWriter w, IReadOnlyList<XlsxSheet> sheets)
        {
            w.WriteStartElement("workbook", MainNs);
            w.WriteAttributeString("xmlns", "r", null, RelNs);
            w.WriteStartElement("sheets", MainNs);
            for (int i = 0; i < sheets.Count; i++)
            {
                string number = (i + 1).ToString(CultureInfo.InvariantCulture);
                w.WriteStartElement("sheet", MainNs);
                w.WriteAttributeString("name", sheets[i].Name);
                w.WriteAttributeString("sheetId", number);
                w.WriteAttributeString("id", RelNs, "rId" + number);
                w.WriteEndElement();
            }

            w.WriteEndElement();
            w.WriteEndElement();
        }

        private static void Styles(XmlWriter w)
        {
            // Hai phông (thường, đậm) và hai kiểu ô: 0 = thường, 1 = đậm (dòng tiêu đề). Không có định dạng số riêng.
            w.WriteStartElement("styleSheet", MainNs);
            w.WriteStartElement("fonts", MainNs);
            w.WriteAttributeString("count", "2");
            Font(w, bold: false);
            Font(w, bold: true);
            w.WriteEndElement();

            w.WriteStartElement("fills", MainNs);
            w.WriteAttributeString("count", "2");
            Fill(w, "none");
            Fill(w, "gray125");
            w.WriteEndElement();

            w.WriteStartElement("borders", MainNs);
            w.WriteAttributeString("count", "1");
            w.WriteStartElement("border", MainNs);
            foreach (string side in new[] { "left", "right", "top", "bottom", "diagonal" })
            {
                w.WriteElementString(side, MainNs, string.Empty);
            }

            w.WriteEndElement();
            w.WriteEndElement();

            w.WriteStartElement("cellStyleXfs", MainNs);
            w.WriteAttributeString("count", "1");
            CellFormat(w, "0", withXfId: false);
            w.WriteEndElement();

            w.WriteStartElement("cellXfs", MainNs);
            w.WriteAttributeString("count", "2");
            CellFormat(w, "0", withXfId: true);
            CellFormat(w, "1", withXfId: true);
            w.WriteEndElement();

            w.WriteEndElement();
        }

        private static void Font(XmlWriter w, bool bold)
        {
            w.WriteStartElement("font", MainNs);
            if (bold)
            {
                w.WriteElementString("b", MainNs, string.Empty);
            }

            w.WriteStartElement("sz", MainNs);
            w.WriteAttributeString("val", "11");
            w.WriteEndElement();
            w.WriteStartElement("name", MainNs);
            w.WriteAttributeString("val", "Calibri");
            w.WriteEndElement();
            w.WriteEndElement();
        }

        private static void Fill(XmlWriter w, string pattern)
        {
            w.WriteStartElement("fill", MainNs);
            w.WriteStartElement("patternFill", MainNs);
            w.WriteAttributeString("patternType", pattern);
            w.WriteEndElement();
            w.WriteEndElement();
        }

        private static void CellFormat(XmlWriter w, string fontId, bool withXfId)
        {
            w.WriteStartElement("xf", MainNs);
            w.WriteAttributeString("numFmtId", "0");
            w.WriteAttributeString("fontId", fontId);
            w.WriteAttributeString("fillId", "0");
            w.WriteAttributeString("borderId", "0");
            if (withXfId)
            {
                w.WriteAttributeString("xfId", "0");
                if (fontId != "0")
                {
                    w.WriteAttributeString("applyFont", "1");
                }
            }

            w.WriteEndElement();
        }

        private static void Worksheet(XmlWriter w, XlsxSheet sheet)
        {
            w.WriteStartElement("worksheet", MainNs);
            w.WriteStartElement("sheetData", MainNs);
            for (int r = 0; r < sheet.Rows.Count; r++)
            {
                string rowNumber = (r + 1).ToString(CultureInfo.InvariantCulture);
                w.WriteStartElement("row", MainNs);
                w.WriteAttributeString("r", rowNumber);
                IReadOnlyList<string> row = sheet.Rows[r] ?? new string[0];
                bool bold = r < sheet.BoldRows;
                for (int c = 0; c < row.Count; c++)
                {
                    string text = Cut(XmlSafe(row[c] ?? string.Empty), MaxCellChars);
                    if (text.Length == 0)
                    {
                        continue;
                    }

                    w.WriteStartElement("c", MainNs);
                    w.WriteAttributeString("r", ColumnName(c) + rowNumber);
                    if (bold)
                    {
                        w.WriteAttributeString("s", "1");
                    }

                    if (!bold && IsNumber(text))
                    {
                        w.WriteElementString("v", MainNs, text);
                    }
                    else
                    {
                        w.WriteAttributeString("t", "inlineStr");
                        w.WriteStartElement("is", MainNs);
                        w.WriteStartElement("t", MainNs);
                        w.WriteAttributeString("xml", "space", null, "preserve");
                        w.WriteString(text);
                        w.WriteEndElement();
                        w.WriteEndElement();
                    }

                    w.WriteEndElement();
                }

                w.WriteEndElement();
            }

            w.WriteEndElement();
            w.WriteEndElement();
        }
    }
}
