using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Skills;
using AIchatREVIT.Skills.Docx;
using Xunit;

namespace AIchatREVIT.Tests.Skills
{
    /// <summary>Định dạng SKILL.md, tên skill, giới hạn, mở bằng ứng dụng ngoài, xuất.</summary>
    public class SkillDocumentTests
    {
        [Theory]
        [InlineData("luoi-truc", true)]
        [InlineData("a", true)]
        [InlineData("tuong-bao-2", true)]
        [InlineData("", false)]
        [InlineData("Luoi-truc", false)]
        [InlineData("lưới-trục", false)]
        [InlineData("-a", false)]
        [InlineData("a-", false)]
        [InlineData("a--b", false)]
        [InlineData("a b", false)]
        [InlineData("a/b", false)]
        [InlineData("..", false)]
        [InlineData("con", false)]
        [InlineData("com1", false)]
        [InlineData("lpt9", false)]
        [InlineData("aux", false)]
        [InlineData("a​b", false)]
        [InlineData("<x>", false)]
        public void Names_AreChecked(string name, bool ok)
        {
            Assert.Equal(ok, SkillNames.Check(name) == null);
        }

        [Fact]
        public void Names_LengthLimit()
        {
            Assert.Null(SkillNames.Check(new string('a', SkillLimits.MaxNameLength)));
            Assert.NotNull(SkillNames.Check(new string('a', SkillLimits.MaxNameLength + 1)));
        }

        [Theory]
        [InlineData("Lưới trục và tầng", "luoi-truc-va-tang")]
        [InlineData("Đường dẫn ĐẸP", "duong-dan-dep")]
        [InlineData("  ***  ", "skill-moi")]
        [InlineData("CON", "con-skill")]
        public void Names_Suggest(string text, string expected)
        {
            string suggested = SkillNames.Suggest(text);
            Assert.Null(SkillNames.Check(suggested));
            if (expected != "con-skill")
            {
                Assert.Equal(expected, suggested);
            }
        }

        [Fact]
        public void Parse_Frontmatter_QuotedBlockAndWhenToUse_DropsUnknownKeysWithWarning()
        {
            string text = "﻿---\r\nname: \"luoi-truc\"\r\ndescription: >\r\n  Vẽ lưới trục\r\n  theo bước.\r\nwhen_to_use: Khi người dùng nói \"lưới trục\".\r\nallowed-tools: Bash\r\n---\r\n\r\n# Lưới trục\r\n\r\nGọi create_grids.\r\n";
            ParsedSkill parsed = SkillDocument.Parse(text);
            Assert.True(parsed.HadFrontmatter);
            Assert.Empty(parsed.AllProblems);
            Assert.Equal("luoi-truc", parsed.Document.Name);
            Assert.StartsWith("Vẽ lưới trục theo bước.", parsed.Document.Description);
            Assert.Contains("lưới trục", parsed.Document.Description);
            Assert.Equal("# Lưới trục\n\nGọi create_grids.", parsed.Document.Body);
            Assert.Contains(parsed.Warnings, w => w.Contains("allowed-tools"));
            Assert.DoesNotContain("Bash", parsed.Document.ToMarkdown());
        }

        [Fact]
        public void ToMarkdown_ThenParse_IsIdentity_AndQuotesWhenNeeded()
        {
            var doc = new SkillDocument("a", "Mô tả: có dấu hai chấm # và \"ngoặc\"", "Thân\n\n- một");
            ParsedSkill back = SkillDocument.Parse(doc.ToMarkdown());
            Assert.Empty(back.AllProblems);
            Assert.Equal(doc.Description, back.Document.Description);
            Assert.Equal(doc.Body, back.Document.Body);
            Assert.Equal(doc.Version, back.Document.Version);
        }

        [Fact]
        public void Limits_AreEnforced()
        {
            Assert.Empty(new SkillDocument("a", "b", "c").Problems());
            Assert.NotEmpty(new SkillDocument("a", "", "c").Problems());
            Assert.NotEmpty(new SkillDocument("a", "b", "").Problems());
            Assert.NotEmpty(new SkillDocument("a", new string('x', SkillLimits.MaxDescriptionChars + 1), "c").Problems());
            Assert.NotEmpty(new SkillDocument("a", "b", new string('x', SkillLimits.MaxBodyChars + 1)).Problems());
            Assert.Throws<SkillException>(() => new SkillDocument("Sai Ten", "b", "c").EnsureValid());
        }

        [Fact]
        public void Text_IsNormalizedToNfc_AndNewlines()
        {
            var doc = new SkillDocument("a", "Tường", "dòng 1\r\ndòng 2   \r\n\r\n");
            Assert.Equal("Tường", doc.Description);
            Assert.Equal("dòng 1\ndòng 2", doc.Body);
        }

        [Fact]
        public void SkillId_ParsesLabelPrefix_AndRefusesBadNames()
        {
            Assert.True(SkillId.TryParse("you/nha-pho", out SkillId id));
            Assert.Equal(SkillLabel.You, id.Label);
            Assert.True(SkillId.TryParse("Default/luoi-truc", out id));
            Assert.Equal(SkillLabel.Default, id.Label);
            Assert.False(SkillId.TryParse("you/../x", out _));
            Assert.False(SkillId.TryParse("other/x", out _));
            Assert.False(SkillId.TryParse("you/", out _));
            Assert.False(SkillId.TryParse(null, out _));
        }

        [Fact]
        public void Export_AllFormats_WriteOnlyWhereAllowed()
        {
            using (var box = new SkillSandbox())
            {
                var doc = new SkillDocument("nha-pho", "Nhà phố.", "Vẽ nhà phố 3 tầng.");
                string outDir = Path.Combine(box.Root, "xuat");
                string md = SkillExporter.Export(doc, SkillExportFormat.Markdown, Path.Combine(outDir, "nha-pho.md"), box.Store, null);
                Assert.Equal(doc.ToMarkdown(), File.ReadAllText(md));
                string folderSkill = SkillExporter.Export(doc, SkillExportFormat.Folder, outDir, box.Store, null);
                Assert.Equal(Path.Combine(outDir, "nha-pho", "SKILL.md"), folderSkill);
                Assert.Equal(doc.ToMarkdown(), File.ReadAllText(folderSkill));
                string zip = SkillExporter.Export(doc, SkillExportFormat.Zip, Path.Combine(outDir, "nha-pho.zip"), box.Store, null);
                Assert.Equal("nha-pho", SkillImporter.Preview(zip, _ => false).Document.Name);
                string docx = SkillExporter.Export(doc, SkillExportFormat.Docx, Path.Combine(outDir, "nha-pho.docx"), box.Store, null);
                Assert.Equal(doc.ToMarkdown(), SkillImporter.Preview(docx, _ => false).Document.ToMarkdown());
                Assert.Throws<SkillException>(() => SkillExporter.Export(doc, SkillExportFormat.Pdf, Path.Combine(outDir, "x.pdf"), box.Store, null));
                Assert.Throws<SkillException>(() => SkillExporter.Export(doc, SkillExportFormat.Markdown, Path.Combine(box.DefaultDirectory, "x.md"), box.Store, null));
            }
        }

        [Fact]
        public void ShellLauncher_OpensOnlyOwnTempFiles()
        {
            using (var box = new SkillSandbox())
            {
                var launcher = new ShellFileLauncher(box.Store, null);
                string folder = box.Store.NewTempFolder("x");
                string md = box.Store.WriteTemp(folder, "x.md", new byte[] { 65 });
                string exe = box.Store.WriteTemp(folder, "x.exe", new byte[] { 65 });
                Assert.True(launcher.IsAllowed(md));
                Assert.False(launcher.IsAllowed(exe));
                Assert.False(launcher.IsAllowed(Path.Combine(box.Root, "ngoai.md")));
                Assert.False(launcher.IsAllowed(box.Locations.UserSkillFile("x")));
                Assert.False(launcher.IsAllowed(Path.Combine(folder, "khong-co.md")));
                Assert.False(launcher.IsAllowed(null));
                Assert.Throws<SkillException>(() => launcher.Open(exe));
            }
        }

        [Fact]
        public void ExternalEdit_DetectsSaveAfterQuietTime_AndReadsBackThroughReview()
        {
            using (var box = new SkillSandbox())
            {
                SkillLibrary lib = box.Library();
                SkillEntry entry = lib.CreateUserSkill(new SkillDocument("nha-pho", "Nhà phố.", "Bản 1."), true);
                string skillBefore = File.ReadAllText(box.Locations.UserSkillFile("nha-pho"));
                var opener = new RecordingOpener();
                using (var session = new ExternalEditSession(box.Store, opener, entry, SkillOpenWith.Word, TimeSpan.FromMilliseconds(300)))
                using (var saved = new ManualResetEventSlim())
                {
                    ImportPreview? received = null;
                    session.Saved += (_, e) =>
                    {
                        received = e.Preview;
                        saved.Set();
                    };
                    session.Start();
                    Assert.Equal(session.FilePath, opener.Opened.Single());
                    Assert.True(SkillLocations.IsInside(box.Store.SessionTempDirectory, session.FilePath));
                    Assert.Null(session.ReadNow()); // chưa sửa gì

                    // Word lưu: ghi file tạm rồi đổi tên đè lên.
                    string temp = session.FilePath + ".tmp~";
                    File.WriteAllBytes(temp, DocxWriter.Write(entry.Document.With(body: "Bản 2 sửa trong Word.").ToMarkdown()));
                    File.Copy(temp, session.FilePath, true);
                    File.Delete(temp);

                    Assert.True(saved.Wait(TimeSpan.FromSeconds(20)), "không bắt được lần lưu");
                    Assert.Equal("Bản 2 sửa trong Word.", received!.Document.Body);
                    Assert.Equal("nha-pho", received.Document.Name);
                }

                // Add-in không tự ghi vào skill: phải qua bước xem lại.
                Assert.Equal(skillBefore, File.ReadAllText(box.Locations.UserSkillFile("nha-pho")));
            }
        }

        [Fact]
        public void ExternalEdit_Markdown_ForDefaultSkill_UsesTempCopy()
        {
            using (var box = new SkillSandbox())
            {
                box.AddDefault("luoi-truc", "Lưới trục.", "Bản gốc.");
                SkillLibrary lib = box.Library();
                SkillEntry entry = lib.Skills.Single();
                var opener = new RecordingOpener();
                using (var session = new ExternalEditSession(box.Store, opener, entry, SkillOpenWith.Markdown, TimeSpan.FromSeconds(30)))
                {
                    Assert.False(SkillLocations.IsInside(box.DefaultDirectory, session.FilePath));
                    File.WriteAllText(session.FilePath, entry.Document.With(body: "Bản sửa.").ToMarkdown(), new UTF8Encoding(false));
                    ImportPreview? preview = session.ReadNow();
                    Assert.Equal("Bản sửa.", preview!.Document.Body);
                    Assert.Null(session.ReadNow());
                    Assert.NotNull(session.ReadNow(evenIfUnchanged: true));
                }

                Assert.Throws<ArgumentException>(() => new ExternalEditSession(box.Store, new RecordingOpener(), lib.Skills.Single(), SkillOpenWith.Pdf, TimeSpan.FromSeconds(1)));
            }
        }

        private sealed class RecordingOpener : ISkillFileOpener
        {
            public System.Collections.Generic.List<string> Opened { get; } = new System.Collections.Generic.List<string>();

            public bool CanOpen(string extension, out string reason)
            {
                reason = string.Empty;
                return true;
            }

            public void Open(string path) => Opened.Add(path);
        }
    }
}
