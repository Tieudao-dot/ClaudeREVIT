using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Objects;
using ACadSharp.Tables;
using CSMath;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>
    /// DWG, DXF mẫu tạo lúc chạy, không commit file nào: (1) bằng chính ACadSharp ở nhiều đời; (2) DXF viết tay theo tài liệu
    /// định dạng, để đối chiếu không phụ thuộc bộ ghi của thư viện. Không mẫu nào do AutoCAD tạo.
    /// </summary>
    internal static class TestCad
    {
        static TestCad()
        {
#if NET
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
#endif
        }

        /// <summary>
        /// Một "bản shop" nhỏ: layer TUONG (đỏ, tắt), chữ, mtext, hai kích thước (một bị ghi đè), block khung tên có hai thuộc tính đặt
        /// trên trang in, một khung nhìn tỷ lệ 1:50. <paramref name="vietnamese"/>: false cho đời trước 2007 (bộ ghi của thư viện
        /// làm mất dấu ở các đời đó, AutoCAD thì không).
        /// </summary>
        public static byte[] Drawing(ACadVersion version, bool dxf, bool vietnamese = true)
        {
            var document = new CadDocument(version);
            var walls = new Layer("TUONG") { Color = new Color(1), IsOn = false };
            document.Layers.Add(walls);
            var style = new TextStyle("CHU-SHOP") { Filename = "arial.ttf", Height = 0 };
            document.TextStyles.Add(style);
            document.Entities.Add(new TextEntity { Value = vietnamese ? "Tường dày 220" : "Tuong day 220", Layer = walls, Height = 2.5, Style = style });
            document.Entities.Add(new MText { Value = "{\\fArial|b1;GHI CHU}\\Pdong 2 %%c12", Height = 2.5, Layer = walls });
            document.Entities.Add(new DimensionAligned(new XYZ(0, 0, 0), new XYZ(3000, 0, 0)) { Offset = 200 });
            document.Entities.Add(new DimensionAligned(new XYZ(0, 500, 0), new XYZ(1234, 500, 0)) { Offset = 200, Text = "1250" });

            var frame = new BlockRecord("KHUNG-TEN-A1");
            frame.Entities.Add(new AttributeDefinition { Tag = "TEN_BV", Value = "?", Height = 2 });
            frame.Entities.Add(new AttributeDefinition { Tag = "SO_HIEU", Value = "?", Height = 2 });
            frame.Entities.Add(new TextEntity { Value = "CONG TY THU", Height = 3 });
            document.BlockRecords.Add(frame);
            var insert = new Insert(frame);
            document.PaperSpace.Entities.Add(insert);
            var values = new Dictionary<string, string> { ["TEN_BV"] = vietnamese ? "Mặt bằng tầng 1" : "Mat bang tang 1", ["SO_HIEU"] = "KC-01" };
            foreach (AttributeEntity attribute in insert.Attributes)
            {
                attribute.Value = values[attribute.Tag];
            }

            document.PaperSpace.Entities.Add(new Viewport { Width = 200, Height = 100, ViewHeight = 5000, Center = new XYZ(100, 100, 0) });
            return Save(document, dxf);
        }

        public static byte[] Save(CadDocument document, bool dxf)
        {
            using (var memory = new MemoryStream())
            {
                if (dxf)
                {
                    using (var writer = new DxfWriter(memory, document, false))
                    {
                        writer.Configuration.CloseStream = false;
                        writer.Write();
                    }
                }
                else
                {
                    using (var writer = new DwgWriter(memory, document))
                    {
                        writer.Configuration.CloseStream = false;
                        writer.Write();
                    }
                }

                return memory.ToArray();
            }
        }

        // ---------------- DXF viết tay ----------------

        /// <summary>Mỗi phần tử "mã giá-trị"; kết quả đúng kiểu DXF chữ: mã một dòng, giá trị một dòng.</summary>
        public static string Pairs(IEnumerable<string> pairs) =>
            string.Concat(pairs.Select(p =>
            {
                int space = p.IndexOf(' ');
                return p.Substring(0, space).PadLeft(3) + "\r\n" + p.Substring(space + 1) + "\r\n";
            }));

        public static string[] TextEntity(string layer, string value, string? style = null) =>
            style == null
                ? new[] { "0 TEXT", "8 " + layer, "10 0", "20 0", "40 2.5", "1 " + value }
                : new[] { "0 TEXT", "8 " + layer, "10 0", "20 0", "40 2.5", "1 " + value, "7 " + style };

        /// <summary>DXF R2000 tối giản: kiểu chữ, block tự viết và đối tượng của bản vẽ.</summary>
        public static byte[] Dxf(IEnumerable<string>? styles = null, IEnumerable<string>? blocks = null, IEnumerable<string>? entities = null)
        {
            var lines = new List<string> { "0 SECTION", "2 HEADER", "9 $ACADVER", "1 AC1015", "9 $DWGCODEPAGE", "3 ANSI_1252", "0 ENDSEC" };
            lines.AddRange(new[] { "0 SECTION", "2 CLASSES", "0 CLASS", "1 AECC_ALIGNMENT", "2 AeccDbAlignment", "3 Aecc", "90 0", "91 1", "280 0", "281 1", "0 ENDSEC" });
            var records = blocks?.Where((line, i) => i > 0 && line.StartsWith("3 ", System.StringComparison.Ordinal)).Select(line => line.Substring(2)).ToList();
            if (styles != null || records != null)
            {
                lines.AddRange(new[] { "0 SECTION", "2 TABLES" });
                if (styles != null)
                {
                    lines.AddRange(new[] { "0 TABLE", "2 STYLE", "70 4" });
                    lines.AddRange(styles);
                    lines.Add("0 ENDTAB");
                }

                if (records != null)
                {
                    lines.AddRange(new[] { "0 TABLE", "2 BLOCK_RECORD", "70 4" });
                    for (int i = 0; i < records.Count; i++)
                    {
                        lines.AddRange(new[] { "0 BLOCK_RECORD", "5 " + RecordHandle(i), "100 AcDbSymbolTableRecord", "100 AcDbBlockTableRecord", "2 " + records[i] });
                    }

                    lines.Add("0 ENDTAB");
                }

                lines.Add("0 ENDSEC");
            }

            if (blocks != null)
            {
                lines.AddRange(new[] { "0 SECTION", "2 BLOCKS" });
                // Như AutoCAD: mọi thứ trong một block mang mã riêng (5) và trỏ về bản ghi block (330).
                int block = -1;
                int handle = 0x500;
                foreach (string line in blocks)
                {
                    lines.Add(line);
                    if (line.StartsWith("0 ", System.StringComparison.Ordinal))
                    {
                        block += line == "0 BLOCK" ? 1 : 0;
                        lines.Add("5 " + (handle++).ToString("X"));
                        lines.Add("330 " + RecordHandle(block));
                    }
                }

                lines.Add("0 ENDSEC");
            }

            lines.AddRange(new[] { "0 SECTION", "2 ENTITIES" });
            lines.AddRange(entities ?? new string[0]);
            lines.AddRange(new[] { "0 ENDSEC", "0 EOF" });
            // Bảng mã 1252 khai ở đầu file: chữ Việt Unicode viết bằng \\U+xxxx như AutoCAD đời cũ; byte font cũ giữ nguyên.
            return Encoding.GetEncoding(28591).GetBytes(Pairs(lines));
        }

        private static string RecordHandle(int index) => (0x400 + index).ToString("X");

        public static string[] Style(string name, string font) => new[] { "0 STYLE", "2 " + name, "70 0", "40 0", "41 1", "3 " + font };

        public static string[] Block(string name, string xref, params string[] body) =>
            new[] { "0 BLOCK", "100 AcDbEntity", "8 0", "100 AcDbBlockBegin", "2 " + name, "70 " + (xref.Length > 0 ? "4" : "0"), "10 0", "20 0", "30 0", "3 " + name, "1 " + xref }
                .Concat(body).Concat(new[] { "0 ENDBLK", "100 AcDbEntity", "8 0", "100 AcDbBlockEnd" }).ToArray();
    }
}
