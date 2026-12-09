using System.IO;
using System.Linq;
using System.Text;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Tables;
using AIchatREVIT.Tests.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Chat.Tables
{
    /// <summary>
    /// CSV / TXT và chữ dán từ Excel (đợt N8): dấu phẩy / chấm phẩy / tab, dấu thập phân phẩy kiểu Việt Nam, ô có ngoặc kép,
    /// UTF-8 có / không BOM; đổi thành bảng Markdown gọn; đọc file có giới hạn cỡ.
    /// </summary>
    public sealed class DelimitedTableTests
    {
        [Theory]
        [InlineData("X,Y,Tên\n0,0,C1\n6000,0,C2\n", "0", "6000")]
        [InlineData("X;Y;Tên\r\n0;0;C1\r\n6000;0;C2\r\n", "0", "6000")]
        [InlineData("X\tY\tTên\n0\t0\tC1\n6000\t0\tC2", "0", "6000")]
        public void GuessesTheDelimiter(string text, string first, string second)
        {
            TableData table = DelimitedTableReader.Parse(text, null);
            Assert.Equal(new[] { "X", "Y", "Tên" }, table.Header);
            Assert.Equal(2, table.DataRowCount);
            Assert.Equal(first, table.Rows[1][0]);
            Assert.Equal(second, table.Rows[2][0]);
            Assert.Equal("C2", table.Rows[2][2]);
        }

        [Fact]
        public void VietnameseDecimalComma_WithSemicolons_BecomesDot_WithNote()
        {
            TableData table = DelimitedTableReader.Parse("X (mm);Y (mm)\n6000,5;-1200,25\n1.234,5;7\n", null);
            Assert.Equal(new[] { "6000.5", "-1200.25" }, table.Rows[1]);
            Assert.Equal(new[] { "1.234,5", "7" }, table.Rows[2]); // không chắc dấu chấm là gì: giữ nguyên
            Assert.Contains(ChatTexts.TableNoteDecimalComma, table.Notes);
        }

        [Fact]
        public void CommaFile_KeepsQuotedCommas()
        {
            TableData table = DelimitedTableReader.Parse("Tên,Ghi chú\n\"Cột, góc\",\"nói \"\"to\"\"\"\n", null);
            Assert.Equal(new[] { "Cột, góc", "nói \"to\"" }, table.Rows[1]);
            Assert.DoesNotContain(ChatTexts.TableNoteDecimalComma, table.Notes);
        }

        [Fact]
        public void QuotedNewlines_StayInOneCell_AsOneLine()
        {
            TableData table = DelimitedTableReader.Parse("a,b\n\"dòng 1\ndòng 2\",x\n", null);
            Assert.Equal(1, table.DataRowCount);
            Assert.Equal("dòng 1 dòng 2", table.Rows[1][0]);
        }

        [Fact]
        public void NumericFirstRow_GetsGeneratedHeader()
        {
            TableData table = DelimitedTableReader.Parse("0;0\n6000;0\n", null);
            Assert.Equal(new[] { ChatTexts.TableColumnName(1), ChatTexts.TableColumnName(2) }, table.Header);
            Assert.Equal(2, table.DataRowCount);
        }

        [Fact]
        public void RaggedRows_ArePadded_AndBlankRowsDropped()
        {
            TableData table = DelimitedTableReader.Parse("a,b,c\n1\n\n,,\n1,2,3,,\n", null);
            Assert.Equal(new[] { "1", string.Empty, string.Empty }, table.Rows[1]);
            Assert.Equal(new[] { "1", "2", "3" }, table.Rows[2]);
            Assert.Equal(2, table.DataRowCount);
        }

        [Fact]
        public void Utf8WithAndWithoutBom_AndUtf16_Decode()
        {
            const string text = "Tên;Toạ độ\nCột góc;6000\n";
            byte[] withBom = new UTF8Encoding(true).GetPreamble().Concat(new UTF8Encoding(false).GetBytes(text)).ToArray();
            byte[] withoutBom = new UTF8Encoding(false).GetBytes(text);
            byte[] utf16 = new UnicodeEncoding(false, true).GetPreamble().Concat(new UnicodeEncoding(false, false).GetBytes(text)).ToArray();
            foreach (byte[] content in new[] { withBom, withoutBom, utf16 })
            {
                TableData table = DelimitedTableReader.Read(content);
                Assert.Equal(new[] { "Tên", "Toạ độ" }, table.Header);
                Assert.Equal("Cột góc", table.Rows[1][0]);
            }
        }

        [Fact]
        public void DecomposedVietnamese_IsNormalizedToNfc()
        {
            string decomposed = "Toạ độ".Normalize(NormalizationForm.FormD);
            TableData table = DelimitedTableReader.Parse("a;" + decomposed + "\n1;2\n", null);
            Assert.Equal("Toạ độ", table.Header[1]);
            Assert.True(table.Header[1].IsNormalized(NormalizationForm.FormC));
        }

        [Fact]
        public void AnsiCsv_IsRefusedWithHowToSaveAsUtf8()
        {
            // "Tọa độ" theo bảng mã Windows-1258 (Excel lưu "CSV" thường): không phải UTF-8 hợp lệ.
            byte[] ansi = { 0x54, 0xF2, 0x61, 0x3B, 0x31, 0x0A, 0x31, 0x3B, 0x32 };
            Assert.Equal(ChatTexts.TableNotUtf8, Assert.Throws<TableException>(() => DelimitedTableReader.Read(ansi)).Message);
            Assert.Equal(ChatTexts.TableNotText, Assert.Throws<TableException>(() => DelimitedTableReader.Read(new byte[] { 0x50, 0x4B, 3, 4, 0, 0, 1 })).Message);
            Assert.Equal(ChatTexts.TableEmpty, Assert.Throws<TableException>(() => DelimitedTableReader.Read(new byte[0])).Message);
        }

        [Fact]
        public void PastedFromExcel_IsRecognised_OnlyWhenItIsATable()
        {
            Assert.True(DelimitedTableReader.TryParsePasted("X\tY\r\n0\t0\r\n6000\t0\r\n", out TableData? table));
            Assert.Equal(new[] { "X", "Y" }, table!.Header);
            Assert.Equal(2, table.DataRowCount);

            // Ô có xuống dòng: Excel đặt trong ngoặc kép.
            Assert.True(DelimitedTableReader.TryParsePasted("a\tb\r\n\"x\ny\"\t1\r\n", out table));
            Assert.Equal("x y", table!.Rows[1][0]);

            Assert.False(DelimitedTableReader.TryParsePasted("Vẽ tường dài 6 m", out _));
            Assert.False(DelimitedTableReader.TryParsePasted("một\thàng", out _));
            Assert.False(DelimitedTableReader.TryParsePasted("a\tb\nc\n", out _)); // số cột khác nhau: dán nguyên chữ
            Assert.False(DelimitedTableReader.TryParsePasted("a,b\n1,2\n", out _)); // không có tab: không phải chép từ Excel
            Assert.False(DelimitedTableReader.TryParsePasted(null, out _));
        }

        [Fact]
        public void Markdown_HasIntroHeaderSeparatorRowsAndNotes_AndEscapesPipes()
        {
            TableData table = DelimitedTableReader.Parse("Tên;Ghi chú\nC|1;6000,5\n", null);
            string markdown = new TableAttachment("toa-do.csv", table).Markdown;
            string[] lines = markdown.Split('\n');
            Assert.Equal(ChatTexts.TableIntro("toa-do.csv", 1, 2), lines[0]);
            Assert.Equal(string.Empty, lines[1]);
            Assert.Equal("| Tên | Ghi chú |", lines[2]);
            Assert.Equal("| --- | --- |", lines[3]);
            Assert.Equal("| C\\|1 | 6000.5 |", lines[4]);
            Assert.Equal(ChatTexts.TableNotePrefix + ChatTexts.TableNoteDecimalComma, lines.Last());

            Assert.StartsWith(ChatTexts.TableIntro(string.Empty, 1, 2), new TableAttachment(string.Empty, table).Markdown);
        }

        [Fact]
        public void Markdown_StaysUnderTheMessageBudget()
        {
            Assert.True(PromptLimits.MaxTableMarkdownChars < ClaudeCodeLimits.MaxPromptLength);

            // Bảng tối đa: 500 dòng × 20 cột × 200 ký tự (khoảng 2 triệu ký tự) phải bị cắt dòng cho vừa một tin nhắn.
            string cell = new string('x', PromptLimits.MaxTableCellChars);
            string row = string.Join(";", Enumerable.Repeat(cell, PromptLimits.MaxTableColumns));
            string text = string.Join("\n", Enumerable.Repeat(row, PromptLimits.MaxTableRows + 1));
            var attachment = new TableAttachment("lon.csv", DelimitedTableReader.Parse(text, ';'));

            Assert.True(attachment.Markdown.Length <= PromptLimits.MaxTableMarkdownChars, attachment.Markdown.Length.ToString());
            Assert.Contains(ChatTexts.TableNotePrefix + "Bảng quá dài cho một tin nhắn", attachment.Markdown);
        }

        [Fact]
        public void FileReader_ChecksExtensionAndSize_BeforeReading()
        {
            using (var temp = new TempDirectory())
            {
                string csv = Path.Combine(temp.Path, "toa-do.csv");
                File.WriteAllText(csv, "X;Y\n0;0\n", new UTF8Encoding(true));
                TableAttachment attachment = TableFileReader.Read(csv);
                Assert.Equal("toa-do.csv", attachment.SourceName);
                Assert.Equal(1, attachment.Table.DataRowCount);
                Assert.DoesNotContain(temp.Path, attachment.Markdown); // chỉ tên file, không có thư mục

                string xls = Path.Combine(temp.Path, "cu.xls");
                File.WriteAllBytes(xls, new byte[] { 0xD0, 0xCF });
                Assert.Equal(ChatTexts.TableUnsupportedFormat(".xls"), Assert.Throws<TableException>(() => TableFileReader.Read(xls)).Message);
                Assert.Throws<TableException>(() => TableFileReader.Read(Path.Combine(temp.Path, "a.exe")));

                string big = Path.Combine(temp.Path, "lon.csv");
                using (var stream = File.Create(big))
                {
                    stream.SetLength(PromptLimits.MaxTableFileBytes + 1);
                }

                Assert.Equal(ChatTexts.TableFileTooLarge(PromptLimits.MaxTableFileBytes), Assert.Throws<TableException>(() => TableFileReader.Read(big)).Message);
                Assert.Equal(ChatTexts.TableCannotOpen, Assert.Throws<TableException>(() => TableFileReader.Read(Path.Combine(temp.Path, "khong-co.csv"))).Message);
            }
        }
    }
}
