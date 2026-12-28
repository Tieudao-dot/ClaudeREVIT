using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M2
{
    /// <summary>Đợt nâng cấp 2, bước M2: file Excel tự viết (<see cref="XlsxWriter"/>), đọc lại bằng ZIP + XML có tắt DTD.</summary>
    public sealed class M2XlsxWriterTests
    {
        private static IReadOnlyList<IReadOnlyList<string>> Rows(params string[][] rows) => rows;

        private static M2XlsxReader RoundTrip(params XlsxSheet[] sheets)
        {
            var stream = new MemoryStream();
            XlsxWriter.WriteTo(stream, sheets);
            stream.Position = 0;
            return M2XlsxReader.Open(stream);
        }

        [Fact]
        public void Package_HasTheExpectedParts_AndNothingElse()
        {
            M2XlsxReader book = RoundTrip(new XlsxSheet("A", Rows(new[] { "x" }), 0), new XlsxSheet("B", Rows(new[] { "y" }), 0));
            Assert.Equal(
                new[] { "[Content_Types].xml", "_rels/.rels", "xl/_rels/workbook.xml.rels", "xl/styles.xml", "xl/workbook.xml", "xl/worksheets/sheet1.xml", "xl/worksheets/sheet2.xml" },
                book.PartNames.OrderBy(p => p, StringComparer.Ordinal));
            Assert.Equal(new[] { "A", "B" }, book.SheetNames);
        }

        [Fact]
        public void TextThatLooksLikeAFormula_StaysText_NumbersStayNumbers()
        {
            M2XlsxReader book = RoundTrip(new XlsxSheet("S", Rows(
                new[] { "Title" },
                new[] { "=1+1", "+A1", "-2+3", "@SUM(A1)", "=HYPERLINK(\"http://x\")" },
                new[] { "12", "-3.5", "007", "1e5", "1,5", "12345678901234567" }), 1));
            List<M2XlsxReader.Cell> cells = book.Cells(0);
            Assert.DoesNotContain(cells, c => c.HasFormula);
            Assert.Equal("1", cells.Single(c => c.Ref == "A1").Style);
            foreach (string reference in new[] { "A2", "B2", "C2", "D2", "E2", "C3", "D3", "E3", "F3" })
            {
                Assert.Equal("inlineStr", cells.Single(c => c.Ref == reference).Type);
            }

            Assert.Equal("=1+1", cells.Single(c => c.Ref == "A2").Text);
            Assert.Null(cells.Single(c => c.Ref == "A3").Type);
            Assert.Equal("12", cells.Single(c => c.Ref == "A3").Text);
            Assert.Equal("-3.5", cells.Single(c => c.Ref == "B3").Text);
            Assert.Null(cells.Single(c => c.Ref == "B3").Type);
        }

        [Fact]
        public void BoldHeaderRows_AreAlwaysText()
        {
            List<M2XlsxReader.Cell> cells = RoundTrip(new XlsxSheet("S", Rows(new[] { "2024" }, new[] { "2024" }), 1)).Cells(0);
            Assert.Equal("inlineStr", cells.Single(c => c.Ref == "A1").Type);
            Assert.Equal("1", cells.Single(c => c.Ref == "A1").Style);
            Assert.Null(cells.Single(c => c.Ref == "A2").Type);
        }

        [Fact]
        public void ControlCharacters_AreRemoved_LongCells_AreCut_SpacesAreKept()
        {
            string longText = new string('x', XlsxWriter.MaxCellChars + 100);
            List<M2XlsxReader.Cell> cells = RoundTrip(new XlsxSheet("S", Rows(new[] { "a\u0001b\u0000c￾", longText, "  hai  ", "dòng 1\ndòng 2", "😀 \uD800" }), 0)).Cells(0);
            Assert.Equal("abc", cells.Single(c => c.Ref == "A1").Text);
            Assert.Equal(XlsxWriter.MaxCellChars, cells.Single(c => c.Ref == "B1").Text.Length);
            Assert.Equal("  hai  ", cells.Single(c => c.Ref == "C1").Text);
            Assert.Equal("dòng 1\ndòng 2", cells.Single(c => c.Ref == "D1").Text);
            Assert.Equal("😀 ", cells.Single(c => c.Ref == "E1").Text);
        }

        [Fact]
        public void SheetNames_AreCleaned_Cut_AndMadeUnique()
        {
            IReadOnlyList<string> names = XlsxWriter.SheetNames(new[]
            {
                "Door Schedule", "door schedule", "A[1]:B*?/\\", new string('N', 40), new string('N', 40), "'quoted'", "", null, "History", "dòng\nhai",
            });
            Assert.Equal("Door Schedule", names[0]);
            Assert.Equal("door schedule (2)", names[1]);
            Assert.Equal("A1B", names[2]);
            Assert.Equal(new string('N', 31), names[3]);
            Assert.Equal(new string('N', 27) + " (2)", names[4]);
            Assert.Equal("quoted", names[5]);
            Assert.Equal("Sheet7", names[6]);
            Assert.Equal("Sheet8", names[7]);
            Assert.Equal("Sheet9", names[8]);
            Assert.Equal("dònghai", names[9]);
            Assert.All(names, n => Assert.InRange(n.Length, 1, XlsxWriter.MaxSheetNameChars));
            Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }

        [Theory]
        [InlineData("0", true)]
        [InlineData("-12.25", true)]
        [InlineData("123456789012345", true)]
        [InlineData("1234567890123456", false)]
        [InlineData("007", false)]
        [InlineData("1.", false)]
        [InlineData(".5", false)]
        [InlineData("1 200", false)]
        [InlineData("25 m²", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void IsNumber_OnlyPlainInvariantNumbers(string? text, bool expected)
        {
            Assert.Equal(expected, XlsxWriter.IsNumber(text));
        }

        [Fact]
        public void Write_NeverOverwrites_AndLeavesNoTemporaryFile()
        {
            using (var temp = new M0.M0TempFolder())
            {
                string path = temp.Sub("a.xlsx");
                XlsxWriter.Write(path, new[] { new XlsxSheet("S", Rows(new[] { "1" }), 0) });
                byte[] first = File.ReadAllBytes(path);
                Assert.ThrowsAny<IOException>(() => XlsxWriter.Write(path, new[] { new XlsxSheet("T", Rows(new[] { "2" }), 0) }));
                Assert.Equal(first, File.ReadAllBytes(path));
                Assert.Equal(new[] { path }, Directory.GetFiles(temp.Path));
                Assert.Throws<ArgumentException>(() => XlsxWriter.Write(temp.Sub("b.xlsx"), new XlsxSheet[0]));
                Assert.False(File.Exists(temp.Sub("b.xlsx")));
            }
        }

        [Fact]
        public void ColumnNames_GoPastZ()
        {
            Assert.Equal("A", XlsxWriter.ColumnName(0));
            Assert.Equal("Z", XlsxWriter.ColumnName(25));
            Assert.Equal("AA", XlsxWriter.ColumnName(26));
            Assert.Equal("AZ", XlsxWriter.ColumnName(51));
            Assert.Equal("ZZ", XlsxWriter.ColumnName(701));
            Assert.Equal("AAA", XlsxWriter.ColumnName(702));
        }
    }
}
