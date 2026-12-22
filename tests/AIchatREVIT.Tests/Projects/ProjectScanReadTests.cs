using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Chat.Tables;
using Xunit;
using static AIchatREVIT.Tests.Projects.ProjectSandbox;

namespace AIchatREVIT.Tests.Projects
{
    public sealed class ProjectScanReadTests
    {
        [Fact]
        public void Scan_ListsInStableOrder_WithKindAndReason_SkippingOwnFolder()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("b.txt", "x");
                box.Write("A.docx", "x");
                box.Write("c.dwg", "x");
                box.Write("d.pdf", "x");
                box.Write("con1/z.csv", "x");
                box.Write("AIchatREVIT/Quy tắc.md", "x");
                box.Write("con1/AIchatREVIT/cua-khach.md", "x");
                box.WriteBytes("to.txt", new byte[ProjectLimits.MaxDocumentBytes + 1]);
                box.WriteBytes("to.pdf", new byte[ProjectLimits.MaxPdfBytes + 1]);
                box.WriteBytes("vua.pdf", new byte[ProjectLimits.MaxDocumentBytes + 1]);

                ProjectListing listing = box.Scan();

                Assert.True(listing.Complete);
                Assert.Equal(
                    new[] { "A.docx", "b.txt", "c.dwg", "d.pdf", "to.pdf", "to.txt", "vua.pdf", "con1/z.csv", "con1/AIchatREVIT/cua-khach.md" }.OrderBy(n => n, StringComparer.Ordinal),
                    listing.Files.Select(f => f.DisplayPath).OrderBy(n => n, StringComparer.Ordinal));
                Assert.Equal(listing.Files.Select(f => f.DisplayPath), box.Scan().Files.Select(f => f.DisplayPath));
                Assert.Equal(Enumerable.Range(1, listing.Files.Count), listing.Files.Select(f => f.Number));
                ReadReason Why(string name) => listing.Files.Single(f => f.DisplayPath == name).Unreadable;
                Assert.Equal(ReadReason.None, Why("A.docx"));
                Assert.Equal(ReadReason.UnsupportedType, Why("c.dwg"));
                Assert.Equal(ReadReason.PdfNotAvailable, Why("d.pdf"));
                Assert.Equal(ReadReason.TooLarge, Why("to.txt"));
                Assert.Equal(ReadReason.TooLarge, Why("to.pdf"));
                Assert.Equal(ReadReason.PdfNotAvailable, Why("vua.pdf"));
                Assert.Equal(ReadReason.TooLarge, box.Read(listing, listing.Files.Single(f => f.DisplayPath == "to.txt").Number).Reason);
                Assert.Equal(ReadReason.NotFound, box.Read(listing, 0).Reason);
                Assert.Equal(ReadReason.NotFound, box.Read(listing, 999).Reason);
            }
        }

        [Fact]
        public void Scan_StopsAtTwoThousandFiles_AndEightLevels()
        {
            using (var box = new ProjectSandbox())
            {
                string deep = string.Empty;
                for (int i = 1; i <= ProjectLimits.MaxFolderDepth; i++)
                {
                    deep += "t" + i + "/";
                }

                box.Write(deep + "trong.txt", "x");
                Assert.True(box.Scan().Complete);
                box.Write(deep + "t9/ngoai.txt", "x");
                ProjectListing tooDeep = box.Scan();
                Assert.True(tooDeep.TooDeep);
                Assert.False(tooDeep.Complete);
                Assert.Single(tooDeep.Files);
                Assert.Equal(SkipReason.TooDeep, Assert.Single(tooDeep.Skipped).Reason);

                for (int i = 0; i < ProjectLimits.MaxListedFiles - 1; i++)
                {
                    box.Write("f" + i + ".txt", string.Empty);
                }

                ProjectListing exact = box.Scan();
                Assert.False(exact.TooManyFiles);
                Assert.Equal(2000, exact.Files.Count);
                box.Write("them.txt", string.Empty);
                ProjectListing over = box.Scan();
                Assert.True(over.TooManyFiles);
                Assert.False(over.Complete);
                Assert.Equal(2000, over.Files.Count);
            }
        }

        [Fact]
        public void Scan_DoesNotFollowLinks()
        {
            using (var box = new ProjectSandbox())
            {
                box.WriteBytes("bi-mat.txt", Encoding.UTF8.GetBytes("bí mật"), box.Outside);
                box.Write("that.txt", "x");
                LinkDirectory(Path.Combine(box.Folder, "loi-thu-muc"), box.Outside);
                LinkDirectory(Path.Combine(box.Folder, "vong"), box.Folder);
                LinkDirectory(Path.Combine(box.Folder, "gay"), Path.Combine(box.Root, "khong-co"));
                bool fileLink = TryLinkFile(Path.Combine(box.Folder, "loi.txt"), Path.Combine(box.Outside, "bi-mat.txt"));

                ProjectListing listing = box.Scan();

                Assert.Equal("that.txt", Assert.Single(listing.Files).DisplayPath);
                Assert.Equal(fileLink ? 4 : 3, listing.Skipped.Count(s => s.Reason == SkipReason.Link));

                string rootLink = Path.Combine(box.Root, "goc-gia");
                LinkDirectory(rootLink, box.Outside);
                Assert.Equal(ScanStatus.IsLink, ProjectScanner.Scan(rootLink, false, Wait, CancellationToken.None).Status);
            }
        }

        [Fact]
        public void Read_RechecksPathRightBeforeOpening()
        {
            using (var box = new ProjectSandbox())
            {
                box.WriteBytes("a.txt", Encoding.UTF8.GetBytes("bí mật"), box.Outside);
                string inside = box.Write("sub/a.txt", "công khai");
                box.Write("b.txt", "b");
                ProjectListing listing = box.Scan();
                int b = listing.Files.Single(f => f.DisplayPath == "b.txt").Number;
                int a = listing.Files.Single(f => f.DisplayPath == "sub/a.txt").Number;
                Assert.Equal("công khai", box.Read(listing, a).Parts.Single());

                // Thư mục con đổi thành lối tắt ra ngoài.
                File.Delete(inside);
                Directory.Delete(Path.Combine(box.Folder, "sub"));
                LinkDirectory(Path.Combine(box.Folder, "sub"), box.Outside);
                Assert.Equal(ReadReason.Unsafe, box.Read(listing, a).Reason);

                // File đổi thành lối tắt.
                File.Delete(Path.Combine(box.Folder, "b.txt"));
                if (TryLinkFile(Path.Combine(box.Folder, "b.txt"), Path.Combine(box.Outside, "a.txt")))
                {
                    Assert.Equal(ReadReason.Unsafe, box.Read(listing, b).Reason);
                    File.Delete(Path.Combine(box.Folder, "b.txt"));
                }

                Assert.Equal(ReadReason.NotFound, box.Read(listing, b).Reason);

                // File phình to sau khi liệt kê.
                box.WriteBytes("b.txt", new byte[ProjectLimits.MaxDocumentBytes + 1]);
                Assert.Equal(ReadReason.TooLarge, box.Read(listing, b).Reason);

                // Cả thư mục dự án bị thay bằng lối tắt.
                Directory.Move(box.Folder, box.Folder + "-cu");
                LinkDirectory(box.Folder, box.Outside);
                Assert.Equal(ReadReason.Unsafe, box.Read(listing, b).Reason);
            }
        }

        [Fact]
        public void Scan_CanBeCancelled_AndMissingFolderIsReported()
        {
            using (var box = new ProjectSandbox())
            {
                var cancelled = new CancellationTokenSource();
                cancelled.Cancel();
                Assert.ThrowsAny<OperationCanceledException>(() => ProjectScanner.Scan(box.Folder, false, Wait, cancelled.Token));
                box.Write("a.txt", "x");
                ProjectListing listing = box.Scan();
                Assert.ThrowsAny<OperationCanceledException>(() => new ProjectDocumentReader().Read(listing, 1, Wait, cancelled.Token));
                Assert.Equal(ScanStatus.Unavailable, ProjectScanner.Scan(Path.Combine(box.Root, "mat"), false, Wait, CancellationToken.None).Status);
                Assert.Equal(ScanStatus.Unavailable, ProjectScanner.Scan("tuong-doi", false, Wait, CancellationToken.None).Status);
            }
        }

        [Fact]
        public void Text_Encodings()
        {
            using (var box = new ProjectSandbox())
            {
                const string text = "Tường dày 220\r\nCao 3300";
                const string expected = "Tường dày 220\nCao 3300";
                Assert.Equal(expected, box.ReadFile("u8.txt", Encoding.UTF8.GetBytes(text)).Parts.Single());
                Assert.Equal(expected, box.ReadFile("bom.md", Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(text)).ToArray()).Parts.Single());
                Assert.Equal(expected, box.ReadFile("le.txt", Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(text)).ToArray()).Parts.Single());
                Assert.Equal(expected, box.ReadFile("be.txt", Encoding.BigEndianUnicode.GetPreamble().Concat(Encoding.BigEndianUnicode.GetBytes(text)).ToArray()).Parts.Single());

                // Windows-1258 / ANSI: byte trên 0x7F không hợp lệ UTF-8.
                Assert.Equal(ReadReason.NotUnicode, box.ReadFile("ansi.txt", new byte[] { 0x54, 0xF5, 0xEC, 0x6E, 0x67 }).Reason);
                Assert.Equal(ReadReason.NotUnicode, box.ReadFile("ansi.csv", new byte[] { 0x61, 0x2C, 0xE0 }).Reason);
                Assert.Equal(ReadReason.NotText, box.ReadFile("nhiphan.txt", new byte[] { 1, 0, 2 }).Reason);
                Assert.Equal(ReadReason.NoText, box.ReadFile("rong.txt", new byte[0]).Reason);
            }
        }

        [Fact]
        public void Csv_ReadsEveryRowAndColumn_BeyondAttachmentLimits()
        {
            using (var box = new ProjectSandbox())
            {
                var csv = new StringBuilder();
                for (int row = 1; row <= 3000; row++)
                {
                    csv.Append(string.Join(";", Enumerable.Range(1, 30).Select(c => "r" + row + "c" + c))).Append('\n');
                }

                DocumentContent content = box.ReadFile("lon.csv", Encoding.UTF8.GetBytes(csv.ToString()));
                Assert.Equal(ReadStatus.Full, content.Status);
                Assert.True(content.Parts.Count > 1);
                string all = string.Concat(content.Parts);
                Assert.Equal(content.CharCount, all.Length);
                Assert.Contains("r3000c30", all);
                Assert.Contains("a\\|b | c", string.Concat(box.ReadFile("t.tsv", Encoding.UTF8.GetBytes("a|b\tc")).Parts));
            }
        }

        [Fact]
        public void Xlsx_ReadsAllSheetsRowsAndColumns_AttachmentUnchanged()
        {
            using (var box = new ProjectSandbox())
            {
                var rows = new StringBuilder();
                for (int row = 1; row <= 700; row++)
                {
                    rows.Append("<row r=\"" + row + "\">" + Cell("A" + row, "d" + row) + Cell("Z" + row, "z" + row) + "</row>");
                }

                string longText = new string('x', 1000) + "hết";
                byte[] book = Xlsx(("Một", rows.ToString()), ("Hai", "<row r=\"5\">" + Cell("B5", longText) + "</row>"));

                DocumentContent content = box.ReadFile("b.xlsx", book);
                Assert.Equal(ReadStatus.Full, content.Status);
                string all = string.Concat(content.Parts);
                Assert.Contains("## Một\n1: d1 |", all);
                Assert.Contains("z700 |", all);
                Assert.Contains("## Hai\n5: | " + longText + " |", all);

                // Nút đính kèm bảng: vẫn chỉ trang đầu, 500 dòng, 20 cột.
                TableData table = XlsxTableReader.Read(book);
                Assert.Equal(500, table.DataRowCount);
                Assert.True(table.ColumnCount <= 20);
            }
        }

        [Fact]
        public void Xlsx_MissingFormulaValueIsPartial_HugeRepetitionIsCutAndReported()
        {
            using (var box = new ProjectSandbox())
            {
                DocumentContent formula = box.ReadFile("f.xlsx", Xlsx(("S", "<row r=\"1\">" + Cell("A1", "a") + "<c r=\"B1\"><f>A1</f></c></row>")));
                Assert.Equal(ReadStatus.Partial, formula.Status);
                Assert.True((formula.Notes & ReadNotes.FormulaWithoutValue) != 0);

                var rows = new StringBuilder();
                for (int row = 1; row <= 1000; row++)
                {
                    rows.Append("<row r=\"" + row + "\"><c r=\"A" + row + "\" t=\"s\"><v>0</v></c></row>");
                }

                DocumentContent cut = box.ReadFile("bom.xlsx", Xlsx(new string('y', 30000), ("S", rows.ToString())));
                Assert.Equal(ReadStatus.Partial, cut.Status);
                Assert.True((cut.Notes & ReadNotes.CutShort) != 0);
                Assert.Equal("S", cut.LastSheet);
                Assert.InRange(cut.LastRow, 600, 999);
                Assert.True(cut.CharCount <= 20 * 1024 * 1024);
            }
        }

        [Fact]
        public void Docx_FullOrPartialOrUnreadable()
        {
            using (var box = new ProjectSandbox())
            {
                DocumentContent full = box.ReadFile("a.docx", Docx(Paragraph("Tường dày 220"), Paragraph(" ")));
                Assert.Equal(ReadStatus.Full, full.Status);
                Assert.Contains("Tường dày 220", full.Parts.Single());

                DocumentContent header = box.ReadFile("b.docx", Docx(Paragraph("thân"), Paragraph("Chủ đầu tư")));
                Assert.Equal(ReadStatus.Partial, header.Status);
                Assert.Equal(ReadNotes.HeadersNotRead, header.Notes);

                DocumentContent picture = box.ReadFile("c.docx", Docx(Paragraph("chữ") + "<w:p><w:r><w:drawing/></w:r></w:p>"));
                Assert.Equal(ReadStatus.Partial, picture.Status);
                Assert.True((picture.Notes & ReadNotes.ContentDropped) != 0);

                Assert.Equal(ReadReason.NoText, box.ReadFile("d.docx", Docx("<w:p/>")).Reason);
                Assert.Equal(ReadReason.Damaged, box.ReadFile("e.docx", new byte[] { 1, 2, 3 }).Reason);
                Assert.Equal(ReadReason.Protected, box.ReadFile("f.docx", new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0 }).Reason);
                Assert.Equal(ReadReason.Protected, box.ReadFile("g.xlsx", new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0 }).Reason);
                Assert.Equal(ReadReason.Damaged, box.ReadFile("h.xlsx", Zip(("../x", "y"))).Reason);
            }
        }

        [Fact]
        public void Pdf_GoesThroughThePlugInReader()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("a.pdf", "%PDF");
                ProjectListing listing = ProjectScanner.Scan(box.Folder, true, Wait, CancellationToken.None);
                Assert.True(listing.Files.Single().CanRead);
                Assert.Equal(ReadReason.PdfNotAvailable, box.Read(listing, 1).Reason);
                DocumentContent content = new ProjectDocumentReader(new FakePdf()).Read(listing, 1, Wait, CancellationToken.None);
                Assert.Equal("4 byte", content.Parts.Single());
            }
        }

        [Fact]
        public void Split_KeepsEveryCharacter_AndSurrogatePairs()
        {
            string text = "ab\ncd\n" + string.Concat(Enumerable.Repeat("😀", 20)) + "\nxyz";
            for (int size = 2; size < 12; size++)
            {
                IReadOnlyList<string> parts = DocumentContent.Split(text, size);
                Assert.Equal(text, string.Concat(parts));
                Assert.All(parts, p => Assert.True(p.Length > 0 && p.Length <= size && !char.IsHighSurrogate(p[p.Length - 1])));
            }
        }

        [Fact]
        public void UnsafeNames_AreNotReadable()
        {
            foreach (string name in new[] { "CON.txt", "a.txt.", "a.txt ", "a:b.txt", "a\nb.txt" })
            {
                Assert.True(ProjectScanner.IsUnsafeName(name), name);
            }

            Assert.False(ProjectScanner.IsUnsafeName("Bản vẽ (1) - tầng 2.docx"));
        }

        private sealed class FakePdf : IPdfTextReader
        {
            public DocumentContent Read(byte[] content, CancellationToken token) => DocumentContent.FromText(content.Length + " byte", ReadNotes.CheckOriginal);
        }
    }
}
