using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using AIchatREVIT.Skills;
using AIchatREVIT.Skills.Docx;
using AIchatREVIT.Skills.Markdown;
using Xunit;
using static AIchatREVIT.Tests.Skills.WordLikeDocx;

namespace AIchatREVIT.Tests.Skills
{
    /// <summary>Bộ chuyển Markdown ↔ .docx tự viết: chuyển đi rồi chuyển về phải ra đúng chữ cũ; đọc được .docx kiểu Word thật.</summary>
    public class DocxConversionTests
    {
        private const string Sample =
            "---\nname: luoi-truc\ndescription: Vẽ lưới trục theo bước cho trước.\n---\n\n"
            + "# Lưới trục và tầng\n\n"
            + "Dùng lệnh **create_grids** với *bước* tính bằng mm. Có cả ***đậm nghiêng*** và `create_level`.\n\n"
            + "## Các bước\n\n"
            + "1. Hỏi số nhịp.\n2. Hỏi bước trục:\n   - trục số theo phương X\n   - trục chữ theo phương Y\n3. Gọi lệnh.\n\n"
            + "- Đơn vị luôn là mm\n- Cao độ tầng 1 là 0\n\n"
            + "| Tầng | Cao độ (mm) |\n| --- | --- |\n| Tầng 1 | 0 |\n| Tầng 2 | 3600 |\n\n"
            + "```json\n{\n  \"x_spacings_mm\": [6000, 6000]\n}\n```\n\n"
            + "Dòng một\ndòng hai trong cùng đoạn.\n";

        [Fact]
        public void MarkdownWriter_IsStableOnCanonicalText()
        {
            string once = MdWriter.Write(MdParser.Parse(Sample));
            Assert.Equal(Sample, once);
        }

        [Fact]
        public void RoundTrip_MarkdownToDocxAndBack_KeepsTheText()
        {
            byte[] docx = DocxWriter.Write(Sample);
            DocxReadResult back = DocxReader.Read(docx);
            Assert.Equal(Sample, back.Markdown);
            Assert.Empty(back.Warnings);
        }

        [Fact]
        public void RoundTrip_SkillDocument_SurvivesWordTwice()
        {
            var doc = new SkillDocument("tuong-bao", "Tường bao theo lưới trục, cao 3000 mm.", "# Tường bao\n\nVẽ tường bằng `create_walls`, đơn vị mm.\n\n1. Một\n2. Hai");
            string first = DocxReader.Read(DocxWriter.Write(doc.ToMarkdown())).Markdown;
            string second = DocxReader.Read(DocxWriter.Write(first)).Markdown;
            Assert.Equal(doc.ToMarkdown(), first);
            Assert.Equal(first, second);
            ParsedSkill parsed = SkillDocument.Parse(second);
            Assert.Empty(parsed.AllProblems);
            Assert.Equal(doc.Version, parsed.Document.Version);
        }

        [Fact]
        public void Writer_ProducesOnlyTextParts_NoMacroOrExternalLinks()
        {
            byte[] docx = DocxWriter.Write(Sample);
            using (var zip = new ZipArchive(new MemoryStream(docx), ZipArchiveMode.Read))
            {
                string[] names = zip.Entries.Select(e => e.FullName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
                Assert.Equal(
                    new[] { "[Content_Types].xml", "_rels/.rels", "word/_rels/document.xml.rels", "word/document.xml", "word/numbering.xml", "word/styles.xml" },
                    names);
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    using (var reader = new StreamReader(entry.Open(), Encoding.UTF8))
                    {
                        string xml = reader.ReadToEnd();
                        Assert.DoesNotContain("External", xml);
                        Assert.DoesNotContain("vbaProject", xml);
                        Assert.DoesNotContain("<!DOCTYPE", xml);
                    }
                }
            }
        }

        [Fact]
        public void Reader_HandlesWordStyleSplitRunsHyperlinkSdtNumberingAndStyleIds()
        {
            string body =
                P("u1", R("Lưới ") + R("trục") + R(" và tầng"))
                + "<w:p>" + R("Gọi ") + R("create", "<w:b/>") + R("_grids", "<w:b/>") + R(" rồi xem ")
                + "<w:hyperlink r:id=\"rId9\">" + R("tài liệu") + "</w:hyperlink>" + R(".") + "</w:p>"
                + "<w:sdt><w:sdtPr/><w:sdtContent>" + P("u2", R("Các bước")) + "</w:sdtContent></w:sdt>"
                + Li(6, 0, R("Hỏi số nhịp."))
                + Li(6, 0, R("Gọi ") + R("lệnh", "<w:rStyle w:val=\"Manh\"/>") + R("."))
                + Li(5, 0, R("Đơn vị mm"))
                + Li(5, 1, R("kể cả cao độ"))
                + P("MaNguon", R("{\"a\": 1}"));
            DocxReadResult read = DocxReader.Read(Build(body));
            string expected =
                "# Lưới trục và tầng\n\n"
                + "Gọi **create_grids** rồi xem tài liệu.\n\n"
                + "## Các bước\n\n"
                + "1. Hỏi số nhịp.\n2. Gọi **lệnh**.\n\n"
                + "- Đơn vị mm\n  - kể cả cao độ\n\n"
                + "```\n{\"a\": 1}\n```\n"; // đoạn kiểu phông máy chữ (Consolas) thành khối mã
            Assert.Equal(expected, read.Markdown);
        }

        [Fact]
        public void Reader_NormalizesDecomposedVietnameseToNfc()
        {
            string decomposed = "Tu\u031Bo\u031B\u0300ng bao".Normalize(NormalizationForm.FormD);
            Assert.NotEqual(decomposed, decomposed.Normalize(NormalizationForm.FormC));
            DocxReadResult read = DocxReader.Read(Build("<w:p>" + R(decomposed) + "</w:p>"));
            Assert.Equal("Tường bao\n", read.Markdown);
            Assert.True(read.Markdown.IsNormalized(NormalizationForm.FormC));
        }

        [Fact]
        public void Reader_KeepsInsertions_DropsDeletionsHiddenTextAndFieldCodes_AndWarns()
        {
            string body = "<w:p>" + R("Tường ")
                + "<w:ins w:id=\"1\" w:author=\"a\">" + R("cao ") + "</w:ins>"
                + "<w:del w:id=\"2\" w:author=\"a\"><w:r><w:delText>thấp </w:delText></w:r></w:del>"
                + R("bí mật ", "<w:vanish/>")
                + "<w:r><w:fldChar w:fldCharType=\"begin\"/></w:r><w:r><w:instrText>HYPERLINK \"x\"</w:instrText></w:r><w:r><w:fldChar w:fldCharType=\"separate\"/></w:r>"
                + R("3000 mm") + "<w:r><w:fldChar w:fldCharType=\"end\"/></w:r>"
                + "</w:p>"
                + "<w:p><w:r><w:drawing/></w:r>" + R("Ảnh bị bỏ") + "</w:p>";
            DocxReadResult read = DocxReader.Read(Build(body));
            Assert.Equal("Tường cao 3000 mm\n\nẢnh bị bỏ\n", read.Markdown);
            Assert.Contains(SkillErrors.WarningDocxTrackedChanges, read.Warnings);
            Assert.Contains(SkillErrors.WarningDocxDropped, read.Warnings);
        }

        [Fact]
        public void Reader_WithoutStylesOrNumbering_StillReadsText()
        {
            string body = Li(5, 0, R("một")) + "<w:p>" + R("hai") + "</w:p>";
            DocxReadResult read = DocxReader.Read(Build(body, styles: null, numbering: null));
            Assert.Contains("một", read.Markdown);
            Assert.Contains("hai", read.Markdown);
        }

        [Fact]
        public void Reader_AlternateContent_UsesFallbackOnly()
        {
            string body = "<w:p><mc:AlternateContent><mc:Choice Requires=\"w14\">" + R("chọn") + "</mc:Choice><mc:Fallback>" + R("dự phòng") + "</mc:Fallback></mc:AlternateContent></w:p>";
            Assert.Equal("dự phòng\n", DocxReader.Read(Build(body)).Markdown);
        }

        [Fact]
        public void Reader_EmptyDocument_IsRefused()
        {
            var ex = Assert.Throws<SkillException>(() => DocxReader.Read(Build("<w:p/>")));
            Assert.Equal(SkillErrors.DocxNoText, ex.Message);
        }

        [Theory]
        [InlineData("a * b", "a \\* b")]
        [InlineData("dùng `x`", "dùng `x`")]
        [InlineData("snake_case_name", "snake_case_name")]
        public void Inline_EscapesOnlyWhatNeedsEscaping(string markdown, string expected)
        {
            Assert.Equal(expected + "\n", MdWriter.Write(MdParser.Parse(markdown)));
        }
    }
}
