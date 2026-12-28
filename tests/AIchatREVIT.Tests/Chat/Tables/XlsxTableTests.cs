using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Tables;
using Xunit;

namespace AIchatREVIT.Tests.Chat.Tables
{
    /// <summary>
    /// Đọc .xlsx tự viết (đợt N8): chuỗi dùng chung, số, ô trống, công thức có giá trị sẵn, chỉ trang đầu; file độc (bom zip,
    /// DTD / thực thể, quá cỡ, tên mục trỏ ra ngoài, quá số dòng) bị từ chối hoặc cắt có báo. Mọi file dựng lúc chạy.
    /// </summary>
    public sealed class XlsxTableTests
    {
        [Fact]
        public void ReadsSharedStringsNumbersBlanksAndCachedFormulaValues()
        {
            var x = new XlsxSample();
            x.SheetData =
                XlsxSample.Row(1, x.S("A1", "Tên cột"), x.S("B1", "X (mm)"), x.S("C1", "Y (mm)"), x.S("D1", "Ghi chú")) +
                XlsxSample.Row(2, x.S("A2", "C1"), XlsxSample.N("B2", "0"), XlsxSample.N("C2", "0")) +
                XlsxSample.Row(3, x.S("A3", "C2"), XlsxSample.N("B3", "6000.5"), XlsxSample.N("C3", "0.30000000000000004"), x.S("D3", "góc nhà")) +
                // Công thức: lấy giá trị đã tính sẵn trong <v>, không tính lại.
                XlsxSample.Row(4, x.S("A4", "C3"), "<c r=\"B4\"><f>B3*2</f><v>12001</v></c>", "<c r=\"C4\" t=\"str\"><f>\"a\"&amp;\"b\"</f><v>ab</v></c>",
                    "<c r=\"D4\" t=\"inlineStr\"><is><r><t>chữ </t></r><r><t>trong ô</t></r></is></c>");

            TableData table = XlsxTableReader.Read(x.Build());

            Assert.Equal(new[] { "Tên cột", "X (mm)", "Y (mm)", "Ghi chú" }, table.Header);
            Assert.Equal(3, table.DataRowCount);
            Assert.Equal(new[] { "C1", "0", "0", string.Empty }, table.Rows[1]);
            Assert.Equal(new[] { "C2", "6000.5", "0.3", "góc nhà" }, table.Rows[2]);
            Assert.Equal(new[] { "C3", "12001", "ab", "chữ trong ô" }, table.Rows[3]);
            Assert.Empty(table.Notes);
        }

        [Fact]
        public void SparseCells_LandInTheirColumns_AndEmptyRowsAreDropped()
        {
            var x = new XlsxSample();
            x.SheetData =
                XlsxSample.Row(1, x.S("A1", "a"), x.S("C1", "c")) +
                XlsxSample.Row(3, XlsxSample.N("B3", "2")) +
                XlsxSample.Row(5, "<c r=\"A5\"/>") +
                XlsxSample.Row(7, XlsxSample.N("A7", "1"), XlsxSample.N("C7", "3"));

            TableData table = XlsxTableReader.Read(x.Build());

            Assert.Equal(new[] { "a", "Cột 2", "c" }, table.Header);
            Assert.Equal(new[] { string.Empty, "2", string.Empty }, table.Rows[1]);
            Assert.Equal(new[] { "1", string.Empty, "3" }, table.Rows[2]);
            Assert.Equal(2, table.DataRowCount);
        }

        [Fact]
        public void OnlyFirstSheet_WithNote_AndHiddenFirstSheetIsSkipped()
        {
            var x = new XlsxSample();
            x.SheetNames.Add("Trang 2");
            x.SheetNames.Add("Trang 3");
            x.SheetData = XlsxSample.Row(1, x.S("A1", "X"), x.S("B1", "Y")) + XlsxSample.Row(2, XlsxSample.N("A2", "1"), XlsxSample.N("B2", "2"));

            TableData table = XlsxTableReader.Read(x.Build());
            Assert.Equal(new[] { "X", "Y" }, table.Header);
            Assert.Contains(ChatTexts.TableNoteFirstSheetOnly("Sheet1", 3), table.Notes);

            x.FirstSheetState = "hidden";
            TableData visible = XlsxTableReader.Read(x.Build());
            Assert.Equal(new[] { "trang 2" }, visible.Rows[0]);
        }

        [Fact]
        public void DatesMergedCellsMacrosAndMissingFormulaValues_AreReportedNotHidden()
        {
            var x = new XlsxSample();
            x.Styles = "<numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"dd/mm/yyyy\"/></numFmts>"
                + "<cellXfs count=\"3\"><xf numFmtId=\"0\"/><xf numFmtId=\"164\"/><xf numFmtId=\"14\"/></cellXfs>";
            x.SheetData =
                XlsxSample.Row(1, x.S("A1", "Ngày"), x.S("B1", "Giá trị")) +
                XlsxSample.Row(2, XlsxSample.N("A2", "46000", 1), "<c r=\"B2\"><f>A2+1</f></c>");
            x.AfterSheetData = "<mergeCells count=\"1\"><mergeCell ref=\"A1:A2\"/></mergeCells>";
            x.ExtraEntries["xl/vbaProject.bin"] = new byte[] { 1, 2, 3 };
            x.ExtraEntries["xl/externalLinks/externalLink1.xml"] = Encoding.UTF8.GetBytes("<externalLink/>");

            TableData table = XlsxTableReader.Read(x.Build());

            Assert.Equal("46000", table.Rows[1][0]); // ngày giữ dạng số, có lưu ý
            Assert.Equal(string.Empty, table.Rows[1].ElementAtOrDefault(1) ?? string.Empty);
            Assert.Contains(ChatTexts.TableNoteDatesAsNumbers, table.Notes);
            Assert.Contains(ChatTexts.TableNoteMergedCells, table.Notes);
            Assert.Contains(ChatTexts.TableNoteMacro, table.Notes);
            Assert.Contains(ChatTexts.TableNoteExternalLinks, table.Notes);
            Assert.Contains(ChatTexts.TableNoteFormulaWithoutValue, table.Notes);
        }

        [Fact]
        public void PhoneticRuns_AreNotPartOfTheText()
        {
            var x = new XlsxSample();
            x.SheetData = "<row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>漢字</t><rPh sb=\"0\" eb=\"2\"><t>かんじ</t></rPh></is></c><c r=\"B1\" t=\"inlineStr\"><is><t>b</t></is></c></row>";
            TableData table = XlsxTableReader.Read(x.Build());
            Assert.Equal(new[] { "漢字", "b" }, table.Header);
        }

        [Fact]
        public void TooManyRows_KeepsTheLimit_AndSaysHowManyWereDropped()
        {
            var x = new XlsxSample();
            var rows = new StringBuilder(XlsxSample.Row(1, x.S("A1", "X"), x.S("B1", "Y")));
            int dataRows = PromptLimits.MaxTableRows + 37;
            for (int i = 0; i < dataRows; i++)
            {
                rows.Append(XlsxSample.Row(i + 2, XlsxSample.N("A" + (i + 2), i.ToString(System.Globalization.CultureInfo.InvariantCulture)), XlsxSample.N("B" + (i + 2), "1")));
            }

            x.SheetData = rows.ToString();
            TableData table = XlsxTableReader.Read(x.Build());

            Assert.Equal(PromptLimits.MaxTableRows, table.DataRowCount);
            Assert.Contains(ChatTexts.TableNoteRowsDropped(PromptLimits.MaxTableRows, 37), table.Notes);
        }

        [Fact]
        public void TooManyColumnsAndLongCells_AreCutWithNotes()
        {
            var x = new XlsxSample();
            string header = string.Concat(Enumerable.Range(0, PromptLimits.MaxTableColumns + 5).Select(i => x.S(Column(i) + "1", "c" + i)));
            x.SheetData = XlsxSample.Row(1, header) + XlsxSample.Row(2, x.S("A2", new string('x', PromptLimits.MaxTableCellChars + 50)), "<c r=\"ZZZ2\"><v>1</v></c>");

            TableData table = XlsxTableReader.Read(x.Build());

            Assert.Equal(PromptLimits.MaxTableColumns, table.ColumnCount);
            Assert.Equal(PromptLimits.MaxTableCellChars, table.Rows[1][0].Length);
            Assert.EndsWith("…", table.Rows[1][0]);
            Assert.Contains(ChatTexts.TableNoteColumnsDropped(PromptLimits.MaxTableColumns), table.Notes);
            Assert.Contains(ChatTexts.TableNoteCellsCut(PromptLimits.MaxTableCellChars), table.Notes);
        }

        [Fact]
        public void ZipBomb_IsRefusedByTheRealUnpackedByteCount()
        {
            // Trang tính giải nén ra hơn 20 MB (nén lại chỉ vài chục KB).
            var x = new XlsxSample();
            x.SheetData = XlsxSample.Row(1, x.S("A1", "a"));
            byte[] normal = x.Build();
            byte[] bomb = Replace(normal, "xl/worksheets/sheet1.xml", "<?xml version=\"1.0\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>"
                + new string(' ', (int)PromptLimits.MaxXlsxUncompressedBytes + 1024) + "</sheetData></worksheet>");
            Assert.True(bomb.Length < PromptLimits.MaxTableFileBytes);

            var error = Assert.Throws<TableException>(() => XlsxTableReader.Read(bomb));
            Assert.Equal(ChatTexts.TableXlsxTooBigUnpacked, error.Message);
        }

        [Fact]
        public void Dtd_AndEntityExpansion_AreRefused()
        {
            var x = new XlsxSample();
            x.SheetPrologue = "<!DOCTYPE worksheet [<!ENTITY a \"aaaaaaaaaa\"><!ENTITY b \"&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;\">]>";
            x.SheetData = "<row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>&b;</t></is></c></row>";

            var error = Assert.Throws<TableException>(() => XlsxTableReader.Read(x.Build()));
            Assert.Equal(ChatTexts.TableXlsxDamaged, error.Message);
        }

        [Fact]
        public void ExternalEntity_IsNeverResolved()
        {
            string secret = Path.Combine(Path.GetTempPath(), "aichatrevit-xxe-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(secret, "BI-MAT");
            try
            {
                var x = new XlsxSample();
                x.SheetPrologue = "<!DOCTYPE worksheet [<!ENTITY xxe SYSTEM \"file:///" + secret.Replace('\\', '/') + "\">]>";
                x.SheetData = "<row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>&xxe;</t></is></c><c r=\"B1\" t=\"inlineStr\"><is><t>b</t></is></c></row>";
                Assert.Throws<TableException>(() => XlsxTableReader.Read(x.Build()));
            }
            finally
            {
                File.Delete(secret);
            }
        }

        [Theory]
        [InlineData("../evil.xml")]
        [InlineData("/abs.xml")]
        [InlineData("xl/con.xml")]
        [InlineData("C:evil.xml")]
        public void BadEntryNames_RejectTheWholeFile(string name)
        {
            var x = new XlsxSample();
            x.SheetData = XlsxSample.Row(1, x.S("A1", "a"), x.S("B1", "b"));
            x.ExtraEntries[name] = new byte[] { 1 };
            Assert.Throws<TableException>(() => XlsxTableReader.Read(x.Build()));
        }

        [Fact]
        public void ExternalRelationshipTargets_AreIgnored()
        {
            // Trang tính trỏ ra ngoài (TargetMode="External", "http://…"): không mở, coi như file hỏng.
            var x = new XlsxSample();
            x.SheetData = XlsxSample.Row(1, x.S("A1", "a"));
            byte[] content = Replace(x.Build(), "xl/_rels/workbook.xml.rels",
                "<?xml version=\"1.0\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"http://example.invalid/sheet1.xml\" TargetMode=\"External\"/></Relationships>");
            var error = Assert.Throws<TableException>(() => XlsxTableReader.Read(content));
            Assert.Equal(ChatTexts.TableXlsxDamaged, error.Message);
        }

        [Fact]
        public void TooLarge_NotZip_AndEmpty_AreRefusedClearly()
        {
            Assert.Equal(ChatTexts.TableFileTooLarge(PromptLimits.MaxTableFileBytes),
                Assert.Throws<TableException>(() => XlsxTableReader.Read(new byte[PromptLimits.MaxTableFileBytes + 1])).Message);
            Assert.Equal(ChatTexts.TableXlsxDamaged, Assert.Throws<TableException>(() => XlsxTableReader.Read(Encoding.ASCII.GetBytes("a,b\n1,2"))).Message);
            Assert.Equal(ChatTexts.TableXlsxDamaged, Assert.Throws<TableException>(() => XlsxTableReader.Read(new byte[] { 0x50, 0x4B, 3, 4, 0, 0 })).Message);

            var x = new XlsxSample();
            Assert.Equal(ChatTexts.TableEmpty, Assert.Throws<TableException>(() => XlsxTableReader.Read(x.Build())).Message);
        }

        [Theory]
        [InlineData("A1", 0)]
        [InlineData("Z9", 25)]
        [InlineData("AA10", 26)]
        [InlineData("XFD1", 16383)]
        [InlineData("", null)]
        [InlineData("12", null)]
        [InlineData("ABCD1", null)]
        public void ColumnReferences(string reference, int? expected)
        {
            Assert.Equal(expected, XlsxTableReader.ColumnIndex(reference));
        }

        private static string Column(int index)
        {
            string name = string.Empty;
            index++;
            while (index > 0)
            {
                int rem = (index - 1) % 26;
                name = (char)('A' + rem) + name;
                index = (index - 1) / 26;
            }

            return name;
        }

        /// <summary>Thay nội dung một mục trong file nén (nén tối đa).</summary>
        private static byte[] Replace(byte[] package, string entryName, string content)
        {
            using (var stream = new MemoryStream())
            {
                stream.Write(package, 0, package.Length);
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, true))
                {
                    zip.GetEntry(entryName)?.Delete();
                    ZipArchiveEntry entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
                    using (Stream target = entry.Open())
                    {
                        byte[] bytes = new UTF8Encoding(false).GetBytes(content);
                        target.Write(bytes, 0, bytes.Length);
                    }
                }

                return stream.ToArray();
            }
        }
    }
}
