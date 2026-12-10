using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace AIchatREVIT.Tests.Chat.Tables
{
    /// <summary>
    /// Dựng file .xlsx tối giản lúc chạy test (không commit file nhị phân): workbook, quan hệ, trang tính, chuỗi dùng chung,
    /// kiểu ô. Cho phép thêm mục lạ để thử file độc.
    /// </summary>
    internal sealed class XlsxSample
    {
        private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private const string PackageRel = "http://schemas.openxmlformats.org/package/2006/relationships";

        public List<string> SheetNames { get; } = new List<string> { "Sheet1" };

        /// <summary>Phần trong <c>&lt;sheetData&gt;</c> của trang đầu.</summary>
        public string SheetData { get; set; } = string.Empty;

        /// <summary>Phần sau <c>&lt;/sheetData&gt;</c> (vd mergeCells).</summary>
        public string AfterSheetData { get; set; } = string.Empty;

        public List<string> SharedStrings { get; } = new List<string>();

        /// <summary>Phần trong <c>styles.xml</c> (numFmts, cellXfs); null thì không có file kiểu.</summary>
        public string? Styles { get; set; }

        /// <summary>Đặt trước phần tử gốc của trang tính (vd DTD).</summary>
        public string SheetPrologue { get; set; } = string.Empty;

        public Dictionary<string, byte[]> ExtraEntries { get; } = new Dictionary<string, byte[]>();

        public string? FirstSheetState { get; set; }

        public byte[] Build()
        {
            using (var stream = new MemoryStream())
            {
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
                {
                    Add(zip, "[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"/>");
                    Add(zip, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"" + PackageRel + "\">"
                        + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");

                    var sheets = new StringBuilder();
                    var rels = new StringBuilder();
                    for (int i = 0; i < SheetNames.Count; i++)
                    {
                        string state = i == 0 && FirstSheetState != null ? " state=\"" + FirstSheetState + "\"" : string.Empty;
                        sheets.Append("<sheet name=\"" + SheetNames[i] + "\" sheetId=\"" + (i + 1) + "\"" + state + " r:id=\"rId" + (i + 1) + "\"/>");
                        rels.Append("<Relationship Id=\"rId" + (i + 1) + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet" + (i + 1) + ".xml\"/>");
                        string data = i == 0 ? SheetData : "<row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>trang " + (i + 1) + "</t></is></c></row>";
                        Add(zip, "xl/worksheets/sheet" + (i + 1) + ".xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" + (i == 0 ? SheetPrologue : string.Empty)
                            + "<worksheet xmlns=\"" + Main + "\" xmlns:r=\"" + Rel + "\"><sheetData>" + data + "</sheetData>" + (i == 0 ? AfterSheetData : string.Empty) + "</worksheet>");
                    }

                    rels.Append("<Relationship Id=\"rIdS\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/sharedStrings\" Target=\"sharedStrings.xml\"/>");
                    if (Styles != null)
                    {
                        rels.Append("<Relationship Id=\"rIdT\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>");
                        Add(zip, "xl/styles.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><styleSheet xmlns=\"" + Main + "\">" + Styles + "</styleSheet>");
                    }

                    Add(zip, "xl/workbook.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><workbook xmlns=\"" + Main + "\" xmlns:r=\"" + Rel + "\"><sheets>" + sheets + "</sheets></workbook>");
                    Add(zip, "xl/_rels/workbook.xml.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"" + PackageRel + "\">" + rels + "</Relationships>");

                    var shared = new StringBuilder();
                    foreach (string s in SharedStrings)
                    {
                        shared.Append("<si><t xml:space=\"preserve\">" + System.Security.SecurityElement.Escape(s) + "</t></si>");
                    }

                    Add(zip, "xl/sharedStrings.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><sst xmlns=\"" + Main + "\" count=\"" + SharedStrings.Count + "\">" + shared + "</sst>");

                    foreach (KeyValuePair<string, byte[]> extra in ExtraEntries)
                    {
                        ZipArchiveEntry entry = zip.CreateEntry(extra.Key);
                        using (Stream target = entry.Open())
                        {
                            target.Write(extra.Value, 0, extra.Value.Length);
                        }
                    }
                }

                return stream.ToArray();
            }
        }

        /// <summary>Ô chuỗi dùng chung.</summary>
        public string S(string reference, string text)
        {
            int index = SharedStrings.IndexOf(text);
            if (index < 0)
            {
                SharedStrings.Add(text);
                index = SharedStrings.Count - 1;
            }

            return "<c r=\"" + reference + "\" t=\"s\"><v>" + index + "</v></c>";
        }

        /// <summary>Ô số.</summary>
        public static string N(string reference, string value, int? style = null) =>
            "<c r=\"" + reference + "\"" + (style == null ? string.Empty : " s=\"" + style + "\"") + "><v>" + value + "</v></c>";

        public static string Row(int number, params string[] cells) => "<row r=\"" + number + "\">" + string.Concat(cells) + "</row>";

        private static void Add(ZipArchive zip, string name, string content)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name);
            using (Stream stream = entry.Open())
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(content);
                stream.Write(bytes, 0, bytes.Length);
            }
        }
    }
}
