using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Skills;
using AIchatREVIT.Skills.Docx;
using Xunit;
using static AIchatREVIT.Tests.Projects.ProjectSandbox;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>Bước test độc lập TM1: lỗi tìm được khi thử phá.</summary>
    public sealed class ProjectAdversarialTests
    {
        private static string Repeat(string s, int n) => string.Concat(Enumerable.Repeat(s, n));

        /// <summary>Trước khi sửa: tràn ngăn xếp, cả tiến trình (Revit) tắt.</summary>
        [Theory]
        [InlineData("<w:sdt><w:sdtContent>", "</w:sdtContent></w:sdt>", false)]
        [InlineData("<w:smartTag>", "</w:smartTag>", true)]
        [InlineData("<w:tbl><w:tr><w:tc>", "</w:tc></w:tr></w:tbl>", false)]
        public void DeeplyNestedWord_IsRefused_NotAStackOverflow(string open, string close, bool insideParagraph)
        {
            using (var box = new ProjectSandbox())
            {
                string run = "<w:r><w:t>x</w:t></w:r>";
                string body = insideParagraph
                    ? "<w:p>" + Repeat(open, 100000) + run + Repeat(close, 100000) + "</w:p>"
                    : Repeat(open, 100000) + Paragraph("x") + Repeat(close, 100000);
                byte[] docx = Docx(body);

                Assert.Equal(ReadReason.Damaged, box.ReadFile("sau.docx", docx).Reason);
                Assert.Equal(SkillErrors.DocxDamaged, Assert.Throws<SkillException>(() => DocxReader.Read(docx)).Message);
                Assert.Equal(
                    ReadReason.Damaged,
                    box.ReadFile("dau.docx", Docx(Paragraph("thân"), ("header", "header1.xml", body))).Reason);
            }
        }

        [Fact]
        public void NormallyNestedWord_StillReads()
        {
            using (var box = new ProjectSandbox())
            {
                string body = Repeat("<w:sdt><w:sdtContent>", 40) + Paragraph("sâu vừa") + Repeat("</w:sdtContent></w:sdt>", 40);
                Assert.Equal("sâu vừa", string.Concat(box.ReadFile("a.docx", Docx(body)).Parts).Trim());
            }
        }

        [Fact]
        public void UnpackedTooBig_IsReportedAsTooLarge_NotDamaged()
        {
            using (var box = new ProjectSandbox())
            {
                string filler = new string(' ', 21 * 1024 * 1024);
                Assert.Equal(ReadReason.TooLarge, box.ReadFile("to.docx", Docx(Paragraph("x") + filler)).Reason);
                Assert.Equal(ReadReason.TooLarge, box.ReadFile("to.xlsx", Xlsx(("S", filler))).Reason);
                Assert.Equal(ReadReason.Damaged, box.ReadFile("hong.xlsx", Encoding.ASCII.GetBytes("PK\u0003\u0004rác")).Reason);
            }
        }

        [Fact]
        public void SubFolderDeletedDuringScan_IsNotReportedAsCloudFolder()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("a-con/x.txt", "x");
                box.Write("b.txt", "x");
                var cloud = new CloudFolders(
                    _ => null,
                    entry =>
                    {
                        // Xét tới b.txt (sau a-con trong cùng thư mục) thì a-con biến mất.
                        if (entry.Name == "b.txt" && Directory.Exists(Path.Combine(box.Folder, "a-con")))
                        {
                            Directory.Delete(Path.Combine(box.Folder, "a-con"), true);
                        }

                        return CloudFolders.IsCloudMark(entry.Attributes, 0);
                    });

                ProjectListing listing = ProjectScanner.Scan(box.Folder, false, Wait, CancellationToken.None, cloud);
                Assert.False(listing.HasCloudEntries);
                Assert.Equal(SkipReason.AccessDenied, Assert.Single(listing.Skipped).Reason);
                Assert.False(listing.Complete);
                Assert.Equal("b.txt", Assert.Single(listing.Files).DisplayPath);
            }
        }

        [Fact]
        public void ListFromNewerVersion_IsNeverReplacedByThePreviousCopy()
        {
            using (var box = new ProjectSandbox())
            {
                box.Store.Create("a", box.Folder);
                box.Store.Create("b", box.Outside);
                const string newer = "{\"version\":2,\"projects\":[]}";
                File.WriteAllText(box.Locations.IndexFile, newer);

                Assert.False(box.Store.CanRestorePrevious());
                Assert.Equal(ProjectError.NothingToRestore, Assert.Throws<ProjectException>(() => box.Store.RestorePrevious()).Error);
                Assert.Equal(newer, File.ReadAllText(box.Locations.IndexFile));
            }
        }

        [Fact]
        public void NameWithLoneSurrogate_IsShownWithoutThrowing_AndNotAValidRuleName()
        {
            Assert.Equal("a\uFFFDb.txt", ProjectScanner.Display("a\uD800b.txt"));
            Assert.Equal("\uFFFD\U0001F600\uFFFD", ProjectScanner.Display("\uDC00\U0001F600\uD800"));
            Assert.False(ProjectRuleStore.IsValidName("a\uD800"));
            Assert.True(ProjectRuleStore.IsValidName("a\U0001F600"));
        }
    }
}
