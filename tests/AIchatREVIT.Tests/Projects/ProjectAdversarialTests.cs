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
    [Collection(HeavyTests.Name)]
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

        [Fact]
        public void SizeLimits_AreInclusive_AtExactlyFiveAndTwentyMegabytes()
        {
            using (var box = new ProjectSandbox())
            {
                foreach ((string name, long max) in new[] { ("a.txt", 5L * 1024 * 1024), ("b.pdf", 20L * 1024 * 1024) })
                {
                    box.WriteBytes(name, Enumerable.Repeat((byte)'a', (int)max).ToArray());
                    box.WriteBytes("qua-" + name, Enumerable.Repeat((byte)'a', (int)max + 1).ToArray());
                }

                ProjectListing listing = ProjectScanner.Scan(box.Folder, true, Wait, CancellationToken.None);
                Assert.Equal(
                    new[] { ReadReason.None, ReadReason.None, ReadReason.TooLarge, ReadReason.TooLarge },
                    listing.Files.OrderBy(f => f.Name, StringComparer.Ordinal).Select(f => f.Unreadable));
                Assert.Equal(ReadStatus.Full, box.Read(listing, listing.Files.Single(f => f.Name == "a.txt").Number).Status);
            }
        }

        [Fact]
        public void RuleName_TypedWithCombiningMarks_IsTheSameNameAndTheSameFile()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string composed = "Tường";
                RuleInfo rule = box.Rules.Create(project.Id, composed.Normalize(NormalizationForm.FormD), "x").Rule;

                Assert.Equal(composed, rule.Name);
                Assert.True(File.Exists(Path.Combine(box.Folder, "AIchatREVIT", composed + ".md")));
                Assert.Equal(ProjectError.NameTaken, Assert.Throws<ProjectException>(() => box.Rules.Create(project.Id, composed, "y")).Error);
            }
        }

        /// <summary>Ổ mạng treo: trả về đúng hạn, không giữ khoá, việc bỏ lại không ghi muộn, lần sau làm lại được.</summary>
        [Fact]
        public void HungFolder_ReturnsOnTime_ReleasesTheLock_AndNeverWritesLate()
        {
            using (var box = new ProjectSandbox())
            using (var release = new ManualResetEventSlim())
            using (var hung = new ManualResetEventSlim())
            {
                box.Write("a.txt", "x");
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string id = box.Rules.Create(project.Id, "R", "v1").Rule.Id;
                ProjectListing listed = box.Scan();
                var cloud = new CloudFolders(
                    _ => null,
                    entry =>
                    {
                        if (hung.IsSet)
                        {
                            release.Wait(Wait);
                        }

                        return false;
                    });
                var limit = TimeSpan.FromMilliseconds(300);
                var store = new ProjectStore(box.Locations, limit, cloud);
                var rules = new ProjectRuleStore(store);
                hung.Set();
                var watch = System.Diagnostics.Stopwatch.StartNew();

                Assert.Equal(ScanStatus.TimedOut, ProjectScanner.Scan(box.Folder, false, limit, CancellationToken.None, cloud).Status);
                Assert.Equal(ReadReason.TimedOut, new ProjectDocumentReader(cloud: cloud).Read(listed, 1, limit, CancellationToken.None).Reason);
                Assert.Equal(ProjectError.FolderUnavailable, store.CheckFolder(box.Folder));
                Assert.Equal(RuleFolderState.Unavailable, rules.Save(project.Id, id, "v2").Folder);
                Assert.Equal(RuleFolderState.Unavailable, Assert.Single(rules.Check(project.Id)).State);
                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(15), watch.Elapsed.ToString());

                // Khoá đã nhả.
                box.Store.SetApplyRules(project.Id, false);

                release.Set();
                hung.Reset();
                Thread.Sleep(300);
                string mirror = Path.Combine(box.Folder, "AIchatREVIT", "R.md");
                Assert.Equal("v1", File.ReadAllText(mirror));
                Assert.True(Assert.Single(box.Rules.Check(project.Id)).Updated);
                Assert.Equal("v2", File.ReadAllText(mirror));
            }
        }
    }
}
