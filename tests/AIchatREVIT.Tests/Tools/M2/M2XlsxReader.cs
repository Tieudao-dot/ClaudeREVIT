using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace AIchatREVIT.Tests.Tools.M2
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M2: đọc lại file <c>.xlsx</c> do <c>XlsxWriter</c> ghi (chỉ phần test cần: tên trang, ô, kiểu ô). Đọc XML
    /// có tắt DTD, như mọi chỗ đọc file của add-in.
    /// </summary>
    internal sealed class M2XlsxReader
    {
        private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        private readonly Dictionary<string, XDocument> _parts;

        private M2XlsxReader(Dictionary<string, XDocument> parts)
        {
            _parts = parts;
        }

        public List<string> SheetNames => _parts["xl/workbook.xml"].Descendants(Main + "sheet").Select(s => (string)s.Attribute("name")!).ToList();

        public IReadOnlyCollection<string> PartNames => _parts.Keys;

        public static M2XlsxReader Open(string path)
        {
            using (FileStream stream = File.OpenRead(path))
            {
                return Open(stream);
            }
        }

        public static M2XlsxReader Open(Stream stream)
        {
            var parts = new Dictionary<string, XDocument>();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    using (Stream part = entry.Open())
                    using (XmlReader reader = XmlReader.Create(part, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                    {
                        parts[entry.FullName] = XDocument.Load(reader);
                    }
                }
            }

            return new M2XlsxReader(parts);
        }

        /// <summary>Các ô của trang thứ <paramref name="index"/> (đếm từ 0).</summary>
        public List<Cell> Cells(int index)
        {
            XDocument sheet = _parts["xl/worksheets/sheet" + (index + 1) + ".xml"];
            return sheet.Descendants(Main + "c").Select(c => new Cell(
                (string)c.Attribute("r")!,
                (string?)c.Attribute("t"),
                (string?)c.Attribute("s"),
                c.Element(Main + "f") != null,
                c.Attribute("t")?.Value == "inlineStr" ? string.Concat(c.Descendants(Main + "t").Select(t => t.Value)) : c.Element(Main + "v")?.Value ?? string.Empty)).ToList();
        }

        internal sealed class Cell
        {
            public Cell(string reference, string? type, string? style, bool hasFormula, string text)
            {
                Ref = reference;
                Type = type;
                Style = style;
                HasFormula = hasFormula;
                Text = text;
            }

            public string Ref { get; }

            public string? Type { get; }

            public string? Style { get; }

            public bool HasFormula { get; }

            public string Text { get; }
        }
    }
}
