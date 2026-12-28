using System;
using System.IO;
using System.Linq;
using System.Text;
using AIchatREVIT.Skills;
using AIchatREVIT.Skills.Docx;
using Xunit;
using static AIchatREVIT.Tests.Skills.WordLikeDocx;

namespace AIchatREVIT.Tests.Skills
{
    /// <summary>Thêm skill từ ngoài vào: file nén và .docx độc hại bị từ chối; file đi kèm không bao giờ được chép hay chạy.</summary>
    public class ImportSafetyTests
    {
        private const string Skill = "---\nname: tuong-bao\ndescription: Vẽ tường bao.\n---\n\nVẽ tường bằng create_walls.\n";

        private static readonly Func<string, bool> NoneTaken = _ => false;

        [Theory]
        [InlineData("../SKILL.md")]
        [InlineData("a/../../SKILL.md")]
        [InlineData("/etc/SKILL.md")]
        [InlineData("C:/Windows/SKILL.md")]
        [InlineData("x/CON/SKILL.md")]
        [InlineData("x/nul.txt")]
        [InlineData("x/a:b/SKILL.md")]
        [InlineData("\\\\server\\share\\SKILL.md")]
        public void Archive_WithUnsafeEntryName_IsRejectedWhole(string badName)
        {
            byte[] zip = TestZip.Build(("ok/SKILL.md", TestZip.Utf8(Skill)), (badName, TestZip.Utf8("x")));
            var ex = Assert.Throws<SkillException>(() => SkillImporter.FromArchive(zip, "goi", NoneTaken));
            Assert.Contains("đường dẫn", ex.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Archive_ReadsOnlySkillMd_AndListsScriptsAsSkipped()
        {
            byte[] zip = TestZip.Build(
                ("tuong-bao/SKILL.md", TestZip.Utf8(Skill)),
                ("tuong-bao/scripts/ve.ps1", TestZip.Utf8("Remove-Item C:\\ -Recurse")),
                ("tuong-bao/tool.exe", new byte[] { 0x4D, 0x5A }),
                ("tuong-bao/anh.png", new byte[] { 1, 2, 3 }));
            ImportPreview preview = SkillImporter.FromArchive(zip, "goi", NoneTaken);
            Assert.Equal("tuong-bao", preview.Document.Name);
            Assert.Empty(preview.Problems);
            string warnings = string.Join("\n", preview.Warnings);
            Assert.Contains("ve.ps1", warnings);
            Assert.Contains("tool.exe", warnings);
            Assert.Contains("anh.png", warnings);
        }

        [Fact]
        public void Archive_Import_WritesNothingToDisk()
        {
            using (var box = new SkillSandbox())
            {
                byte[] zip = TestZip.Build(("tuong-bao/SKILL.md", TestZip.Utf8(Skill)), ("tuong-bao/run.bat", TestZip.Utf8("del *")));
                string path = Path.Combine(box.Root, "goi.zip");
                File.WriteAllBytes(path, zip);
                string before = SkillSandbox.Snapshot(box.Root);
                ImportPreview preview = SkillImporter.Preview(path, NoneTaken);
                Assert.Equal("tuong-bao", preview.Document.Name);
                Assert.Equal(before, SkillSandbox.Snapshot(box.Root));
            }
        }

        [Fact]
        public void Archive_Bomb_IsStoppedByTheUnpackedBudget()
        {
            // SKILL.md nén rất nhỏ nhưng giải ra vượt giới hạn: phải dừng khi đọc, không giải hết.
            var big = new StringBuilder("---\nname: bom\ndescription: x\n---\n");
            big.Append('a', (int)SkillLimits.MaxArchiveUncompressedBytes + 1024);
            byte[] zip = TestZip.Build(("bom/SKILL.md", TestZip.Utf8(big.ToString())));
            Assert.True(zip.Length < SkillLimits.MaxArchiveBytes);
            Assert.Throws<SkillException>(() => SkillImporter.FromArchive(zip, "bom", NoneTaken));
        }

        [Fact]
        public void Archive_TooManyEntries_OrSeveralSkills_OrNone_IsRejected()
        {
            var many = Enumerable.Range(0, SkillLimits.MaxArchiveEntries + 1).Select(i => ("f" + i + ".txt", new byte[] { 1 })).ToArray();
            Assert.Throws<SkillException>(() => SkillImporter.FromArchive(TestZip.Build(many), "x", NoneTaken));
            Assert.Equal(SkillErrors.ArchiveManySkills, Assert.Throws<SkillException>(() => SkillImporter.FromArchive(
                TestZip.Build(("a/SKILL.md", TestZip.Utf8(Skill)), ("b/SKILL.md", TestZip.Utf8(Skill))), "x", NoneTaken)).Message);
            Assert.Equal(SkillErrors.ArchiveNoSkill, Assert.Throws<SkillException>(() => SkillImporter.FromArchive(
                TestZip.Build(("a/readme.md", TestZip.Utf8(Skill))), "x", NoneTaken)).Message);
            Assert.Equal(SkillErrors.ArchiveDamaged, Assert.Throws<SkillException>(() => SkillImporter.FromArchive(
                new byte[] { 1, 2, 3, 4 }, "x", NoneTaken)).Message);
        }

        [Fact]
        public void Docx_WithDtd_IsRejected_NoEntityExpansion()
        {
            string xxe = "<?xml version=\"1.0\"?><!DOCTYPE w:document [<!ENTITY x SYSTEM \"file:///etc/passwd\"><!ENTITY a \"aaaaaaaaaa\">]>"
                + "<w:document xmlns:w=\"" + W + "\"><w:body><w:p><w:r><w:t>&x;&a;</w:t></w:r></w:p></w:body></w:document>";
            byte[] docx = TestZip.Build(("word/document.xml", TestZip.Utf8(xxe)));
            var ex = Assert.Throws<SkillException>(() => DocxReader.Read(docx));
            Assert.Equal(SkillErrors.DocxDamaged, ex.Message);
        }

        [Fact]
        public void Docx_WithMacroPart_WarnsAndReadsOnlyText()
        {
            byte[] docx = Build("<w:p>" + R("Tường bao") + "</w:p>", extra: ("word/vbaProject.bin", new byte[] { 0xD0, 0xCF, 0x11, 0xE0 }));
            DocxReadResult read = DocxReader.Read(docx);
            Assert.Equal("Tường bao\n", read.Markdown);
            Assert.Contains(SkillErrors.WarningDocxMacro, read.Warnings);
        }

        [Fact]
        public void Docx_TooLarge_OrBomb_OrTraversal_IsRejected()
        {
            Assert.Equal(SkillErrors.DocxTooLarge, Assert.Throws<SkillException>(() => DocxReader.Read(new byte[SkillLimits.MaxDocxBytes + 1])).Message);

            var huge = new StringBuilder();
            huge.Append('a', (int)SkillLimits.MaxDocxUncompressedBytes + 10);
            byte[] bomb = Build("<w:p>" + R(huge.ToString()) + "</w:p>");
            Assert.True(bomb.Length < SkillLimits.MaxDocxBytes);
            Assert.Throws<SkillException>(() => DocxReader.Read(bomb));

            byte[] traversal = Build("<w:p>" + R("x") + "</w:p>", extra: ("../../evil.xml", TestZip.Utf8("x")));
            Assert.Throws<SkillException>(() => DocxReader.Read(traversal));

            Assert.Equal(SkillErrors.DocxDamaged, Assert.Throws<SkillException>(() => DocxReader.Read(new byte[] { 0x50, 0x4B, 3, 4, 0 })).Message);
        }

        [Fact]
        public void Docx_ExternalRelationshipTargets_AreNeverFollowed()
        {
            // styles trỏ ra ngoài (External): bỏ qua, vẫn đọc được chữ.
            string rels = "<?xml version=\"1.0\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                + "<Relationship Id=\"r1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"file:///C:/x.xml\" TargetMode=\"External\"/>"
                + "</Relationships>";
            string doc = "<w:document xmlns:w=\"" + W + "\"><w:body><w:p><w:r><w:t>chữ</w:t></w:r></w:p></w:body></w:document>";
            byte[] docx = TestZip.Build(("word/document.xml", TestZip.Utf8(doc)), ("word/_rels/document.xml.rels", TestZip.Utf8(rels)));
            Assert.Equal("chữ\n", DocxReader.Read(docx).Markdown);
        }

        [Fact]
        public void Docx_Import_BecomesAPreviewWithFrontmatterKept()
        {
            var doc = new SkillDocument("tuong-bao", "Vẽ tường bao.", "Vẽ tường bằng `create_walls`.");
            ImportPreview preview = SkillImporter.FromDocx(DocxWriter.Write(doc.ToMarkdown()), "tai-lieu", NoneTaken);
            Assert.Equal(doc.ToMarkdown(), preview.Document.ToMarkdown());
            Assert.Empty(preview.Problems);
        }

        [Fact]
        public void Docx_WithoutFrontmatter_GetsNameFromFileAndDescriptionFromFirstParagraph()
        {
            byte[] docx = Build(P("u1", R("Tường bao")) + "<w:p>" + R("Vẽ tường bao quanh lưới trục.") + "</w:p>");
            ImportPreview preview = SkillImporter.FromDocx(docx, "Tường Bao Đẹp", NoneTaken);
            Assert.Equal("tuong-bao-dep", preview.Document.Name);
            Assert.Equal("Tường bao", preview.Document.Description);
            Assert.Contains(SkillErrors.WarningNoFrontmatter, preview.Warnings);
        }

        [Fact]
        public void Import_TakenName_GetsSuffixAndWarning()
        {
            ImportPreview preview = SkillImporter.FromMarkdown(Skill, "x", new System.Collections.Generic.List<string>(), n => n == "tuong-bao");
            Assert.Equal("tuong-bao-2", preview.Document.Name);
            Assert.Contains(preview.Warnings, w => w.Contains("tuong-bao-2"));
        }

        [Fact]
        public void Import_FromFolder_ListsSiblingFiles_ButReadsOnlySkillMd()
        {
            using (var box = new SkillSandbox())
            {
                string folder = Path.Combine(box.Root, "ngoai", "tuong-bao");
                Directory.CreateDirectory(Path.Combine(folder, "scripts"));
                File.WriteAllText(Path.Combine(folder, "SKILL.md"), Skill);
                File.WriteAllText(Path.Combine(folder, "scripts", "chay.py"), "import os");
                ImportPreview preview = SkillImporter.Preview(Path.Combine(folder, "SKILL.md"), NoneTaken);
                Assert.Equal("tuong-bao", preview.Document.Name);
                Assert.Contains(preview.Warnings, w => w.Contains("chay.py"));
                Assert.DoesNotContain("import os", preview.Document.Body);
            }
        }

        [Fact]
        public void Import_FromClaudeCodeFolder_IsRefused()
        {
            string path = Path.Combine(Path.GetTempPath(), ".claude", "skills", "x", "SKILL.md");
            Assert.Throws<SkillException>(() => SkillImporter.Preview(path, NoneTaken));
        }

        [Theory]
        [InlineData("x.pdf")]
        [InlineData("x.exe")]
        [InlineData("x.rvt")]
        public void Import_OtherFileTypes_AreRefused(string file)
        {
            Assert.Equal(SkillErrors.UnsupportedFile, Assert.Throws<SkillException>(() => SkillImporter.Preview(Path.Combine(Path.GetTempPath(), file), NoneTaken)).Message);
        }
    }
}
