using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Chat.Tables;
using AIchatREVIT.Skills;
using AIchatREVIT.Skills.Docx;
using AIchatREVIT.Skills.Markdown;
using Xunit;
using static AIchatREVIT.Tests.Projects.ProjectSandbox;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>Lượt bốn: các chốt ở mục 14 của kế hoạch thư mục dự án.</summary>
    [Collection(HeavyTests.Name)]
    public sealed class ProjectRound4Tests
    {
        private static string Repeat(string s, int n) => string.Concat(Enumerable.Repeat(s, n));

        private static CloudFolders Cloud(string? syncRoot = null, Func<string, string?>? realPath = null) =>
            new CloudFolders(_ => null, _ => false, () => syncRoot == null ? new string[0] : new[] { syncRoot }, realPath);

        private static ProjectError CreateError(ProjectStore store, string name, string folder) =>
            Assert.Throws<ProjectException>(() => store.Create(name, folder)).Error;

        // ---------------- 1. thư mục nằm trong lối tắt ----------------

        [Fact]
        public void FolderInsideALink_ToAnOrdinaryPlace_IsAccepted_AndWorks()
        {
            using (var box = new ProjectSandbox())
            {
                box.WriteBytes("NhaA/a.txt", Encoding.UTF8.GetBytes("chữ"), box.Outside);
                string link = Path.Combine(box.Root, "loi-tat");
                LinkDirectory(link, box.Outside);
                try
                {
                    var store = new ProjectStore(box.Locations, Wait, Cloud());
                    ProjectInfo project = store.Create("a", Path.Combine(link, "NhaA"));
                    Assert.Equal(Path.Combine(link, "NhaA"), project.Folder); // giữ đường khách chọn

                    ProjectListing listing = ProjectScanner.Scan(project.Folder, false, Wait, CancellationToken.None, Cloud());
                    Assert.Equal(ScanStatus.Ok, listing.Status);
                    Assert.Equal("chữ", string.Concat(new ProjectDocumentReader(cloud: Cloud()).Read(listing, 1, CancellationToken.None).Parts));

                    var rules = new ProjectRuleStore(store);
                    Assert.Equal(RuleFolderState.InSync, rules.Create(project.Id, "Tường", "x").Folder);
                    Assert.True(File.Exists(Path.Combine(box.Outside, "NhaA", "AIchatREVIT", "Tường.md")));
                }
                finally
                {
                    Unlink(link);
                }
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void FolderInsideALink_ToASyncedPlace_IsRefusedEverywhere(bool rootRegisteredThroughALink)
        {
            using (var box = new ProjectSandbox())
            {
                box.WriteBytes("dong-bo/NhaA/a.txt", Encoding.UTF8.GetBytes("x"), box.Outside);
                string synced = Path.Combine(box.Outside, "dong-bo");
                string link = Path.Combine(box.Root, "loi-tat");
                string other = Path.Combine(box.Root, "loi-tat-goc");
                LinkDirectory(link, synced);
                LinkDirectory(other, synced);
                try
                {
                    CloudFolders cloud = Cloud(rootRegisteredThroughALink ? other : synced);
                    string chosen = Path.Combine(link, "NhaA");
                    var store = new ProjectStore(box.Locations, Wait, cloud);
                    Assert.Equal(ProjectError.FolderIsCloudSynced, CreateError(store, "a", chosen));
                    ProjectListing listing = ProjectScanner.Scan(chosen, false, Wait, CancellationToken.None, cloud);
                    Assert.Equal(ScanStatus.CloudSynced, listing.Status);
                    Assert.Empty(listing.Files);
                }
                finally
                {
                    Unlink(link);
                    Unlink(other);
                }
            }
        }

        [Fact]
        public void LinkRetargetedToASyncedPlace_AfterTheProjectWasMade_IsNeitherReadNorWritten()
        {
            using (var box = new ProjectSandbox())
            {
                string synced = Path.Combine(box.Outside, "dong-bo");
                box.WriteBytes("NhaA/a.txt", Encoding.UTF8.GetBytes("x"));
                box.WriteBytes("dong-bo/NhaA/a.txt", Encoding.UTF8.GetBytes("bí mật"), box.Outside);
                string link = Path.Combine(box.Root, "loi-tat");
                LinkDirectory(link, box.Folder);
                try
                {
                    var store = new ProjectStore(box.Locations, Wait, Cloud(synced));
                    var rules = new ProjectRuleStore(store);
                    ProjectInfo project = store.Create("a", Path.Combine(link, "NhaA"));
                    string rule = rules.Create(project.Id, "Tường", "x").Rule.Id;
                    ProjectListing listing = ProjectScanner.Scan(project.Folder, false, Wait, CancellationToken.None, Cloud(synced));

                    Unlink(link);
                    LinkDirectory(link, synced);

                    Assert.Equal(ReadReason.CloudSynced, new ProjectDocumentReader(cloud: Cloud(synced)).Read(listing, 1, CancellationToken.None).Reason);
                    Assert.Equal(RuleFolderState.CloudSynced, Assert.Single(rules.Check(project.Id)).State);
                    Assert.Equal(RuleFolderState.CloudSynced, rules.Save(project.Id, rule, "mới").Folder);
                    Assert.False(Directory.Exists(Path.Combine(synced, "NhaA", "AIchatREVIT")));
                    Assert.Equal(RuleFolderState.CloudSynced, rules.FindImportable(project.Id).Problem);
                }
                finally
                {
                    Unlink(link);
                }
            }
        }

        [Fact]
        public void SyncedFolderBelowAProjectReachedThroughALink_IsSkipped()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("NhaA/dong-bo/b.txt", "x");
                box.Write("NhaA/a.txt", "x");
                string link = Path.Combine(box.Root, "loi-tat");
                LinkDirectory(link, box.Folder);
                try
                {
                    CloudFolders cloud = Cloud(Path.Combine(box.Folder, "NhaA", "dong-bo"));
                    ProjectListing listing = ProjectScanner.Scan(Path.Combine(link, "NhaA"), false, Wait, CancellationToken.None, cloud);
                    Assert.Equal("a.txt", Assert.Single(listing.Files).DisplayPath);
                    Assert.Equal(SkipReason.CloudSynced, Assert.Single(listing.Skipped).Reason);
                }
                finally
                {
                    Unlink(link);
                }
            }
        }

        [Fact]
        public void RealLocationUnknown_IsRefused_WithItsOwnReason()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("a.txt", "x");
                CloudFolders cloud = Cloud(realPath: _ => null);
                Assert.Equal(ProjectError.FolderUnresolved, CreateError(new ProjectStore(box.Locations, Wait, cloud), "a", box.Folder));
                ProjectListing listing = ProjectScanner.Scan(box.Folder, false, Wait, CancellationToken.None, cloud);
                Assert.Equal(ScanStatus.Unresolved, listing.Status);
                Assert.Empty(listing.Files);
            }
        }

        [Fact]
        public void TwoPathsToTheSameRealFolder_AreTheSameFolder()
        {
            using (var box = new ProjectSandbox())
            {
                box.WriteBytes("NhaA/a.txt", Encoding.UTF8.GetBytes("x"), box.Outside);
                string link = Path.Combine(box.Root, "loi-tat");
                LinkDirectory(link, box.Outside);
                try
                {
                    var store = new ProjectStore(box.Locations, Wait, Cloud());
                    ProjectInfo first = store.Create("a", Path.Combine(link, "NhaA"));
                    ProjectException ex = Assert.Throws<ProjectException>(() => store.Create("b", Path.Combine(box.Outside, "NhaA")));
                    Assert.Equal(ProjectError.FolderInUse, ex.Error);
                    Assert.Equal(first.Id, ex.ProjectId);
                    store.Create("cha", box.Outside); // cha / con vẫn được
                }
                finally
                {
                    Unlink(link);
                }
            }
        }

        [Theory]
        [InlineData(@"\\?\C:\Cong Trinh\A", @"C:\Cong Trinh\A")]
        [InlineData(@"\\?\UNC\may\chiase\A", @"\\may\chiase\A")]
        [InlineData(@"\\?\Volume{0}\A", null)]
        [InlineData(@"C:\A", null)]
        public void WindowsFinalPath_IsTurnedIntoAnOrdinaryPath(string final, string? expected) =>
            Assert.Equal(expected, RealPaths.FromFinalPath(final));

        // ---------------- 2. hạn chờ tính cả đọc hiểu; dấu chồng ----------------

        private sealed class SlowDetector : ISuspectTextDetector
        {
            public readonly ManualResetEventSlim Stopped = new ManualResetEventSlim();

            public bool IsSuspect(string text, CancellationToken token)
            {
                token.WaitHandle.WaitOne(TimeSpan.FromSeconds(60));
                Stopped.Set();
                token.ThrowIfCancellationRequested();
                return false;
            }
        }

        [Fact]
        public void TimeLimit_CoversUnderstandingTheContent_AndCancelsIt()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("a.txt", "x");
                var detector = new SlowDetector();
                var watch = Stopwatch.StartNew();
                DocumentContent content = new ProjectDocumentReader(suspect: detector).Read(box.Scan(), 1, TimeSpan.FromMilliseconds(500), CancellationToken.None);
                Assert.Equal(ReadReason.TimedOut, content.Reason);
                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20));
                Assert.True(detector.Stopped.Wait(TimeSpan.FromSeconds(10)));
            }
        }

        /// <summary>File nặng thật cho từng bộ đọc: quá hạn thì luồng đọc phải dừng hẳn, không chạy nốt.</summary>
        [Theory]
        [InlineData("cham.xlsx")]
        [InlineData("cham.docx")]
        [InlineData("cham.csv")]
        public void HeavyFile_IsReallyStopped_WhenTimeRunsOut(string name)
        {
            using (var box = new ProjectSandbox())
            {
                byte[] bytes;
                if (name.EndsWith(".xlsx", StringComparison.Ordinal))
                {
                    // Hàng triệu ô trỏ tới cùng một chuỗi dài toàn dấu cách: không ra chữ nào nên không chạm trần số ký tự.
                    string cells = Repeat("<c t=\"s\"><v>0</v></c>", 2000);
                    bytes = Xlsx(new string(' ', 32000), ("S", Repeat("<row>" + cells + "</row>", 450)));
                }
                else if (name.EndsWith(".docx", StringComparison.Ordinal))
                {
                    bytes = Docx(Repeat("<w:p><w:r><w:t>x</w:t></w:r></w:p>", 500000));
                }
                else
                {
                    bytes = Encoding.ASCII.GetBytes(Repeat("a,", 2600000));
                }

                box.WriteBytes(name, bytes);
                using (var ended = new ManualResetEventSlim())
                {
                    var reader = new ProjectDocumentReader { ExtractionEnded = ended.Set };
                    ProjectListing listing = box.Scan();
                    Assert.True(listing.Files[0].CanRead, listing.Files[0].Unreadable.ToString());

                    // Hạn đủ để đọc byte (tối đa 5 MB) nhưng không đủ để đọc hiểu (đọc hết mất từ khoảng một giây tới gần một phút).
                    TimeSpan limit = TimeSpan.FromMilliseconds(name.EndsWith(".csv", StringComparison.Ordinal) ? 300 : 1000);
                    DocumentContent content = reader.Read(listing, 1, limit, CancellationToken.None);
                    Assert.Equal(ReadReason.TimedOut, content.Reason);
                    Assert.True(ended.Wait(TimeSpan.FromSeconds(10)), "luồng đọc còn chạy");
                }
            }
        }

        [Fact]
        public void TooManyMarks_AreDroppedAfterTheThirtieth()
        {
            string thirty = "a" + Repeat("\u0301", 30);
            Assert.Same(thirty, CombiningMarks.Limit(thirty));
            Assert.Equal(thirty + "b" + Repeat("\u0316", 30), CombiningMarks.Limit("a" + Repeat("\u0301", 31) + "b" + Repeat("\u0316", 99)));
            string supplementary = "a" + Repeat("\U0001D165", 31) + "z"; // dấu ngoài mặt phẳng cơ bản (cặp surrogate)
            Assert.Equal("a" + Repeat("\U0001D165", 30) + "z", CombiningMarks.Limit(supplementary));

            // Dấu bị ngăn bằng ký tự vô hình: ô đã bỏ ký tự đó nên vẫn là một dãy.
            Assert.Equal(31 - 1, TableBuilder.Clean("x" + Repeat("\u0316\u200B", 500)).Length - 1);
        }

        /// <summary>Mọi ký tự mà chuẩn hoá phải xếp lại chỗ đều thuộc loại "dấu": giới hạn không bỏ sót loại nào.</summary>
        [Fact]
        public void EveryReorderableCharacter_CountsAsAMark()
        {
            var missed = new List<int>();
            for (int code = 0; code <= 0x10FFFF; code++)
            {
                if ((code >= 0xD800 && code <= 0xDFFF) || (code >= 0xFDD0 && code <= 0xFDEF) || (code & 0xFFFE) == 0xFFFE) // không phải ký tự
                {
                    continue;
                }

                string c = char.ConvertFromUtf32(code);
                if (CombiningMarks.Limit(Repeat(c, 31)).Length != 31 * c.Length)
                {
                    continue; // được tính là dấu
                }

                // Ký tự đổi chỗ với dấu lớp 1 hay lớp 240 là ký tự có lớp tổ hợp khác 0.
                string high = c + "\u0334", low = "\u0345" + c;
                if (high.Normalize(NormalizationForm.FormD).StartsWith("\u0334", StringComparison.Ordinal)
                    || low.Normalize(NormalizationForm.FormD).EndsWith("\u0345", StringComparison.Ordinal) && c.Normalize(NormalizationForm.FormD) == c)
                {
                    missed.Add(code);
                }
            }

            Assert.True(missed.Count == 0, string.Join(",", missed.Take(20).Select(m => m.ToString("X4"))) + " / " + missed.Count);
        }

        [Fact]
        public void FileFullOfMarks_IsReadQuickly_AlsoByTheAttachButton()
        {
            using (var box = new ProjectSandbox())
            {
                // Hai lớp dấu xen kẽ: đúng kiểu làm chuẩn hoá chậm theo bình phương.
                byte[] csv = Encoding.UTF8.GetBytes("a" + Repeat("\u0301\u0316", 1200000));
                var watch = Stopwatch.StartNew();
                DocumentContent content = box.ReadFile("dau.csv", csv);
                Assert.Equal(ReadStatus.Full, content.Status);
                Assert.Equal(31, string.Concat(content.Parts).TrimEnd('\n').Length, 1.0);
                TableAttachment attached = TableFileReader.Read(Path.Combine(box.Folder, "dau.csv"));
                Assert.True(attached.Markdown.Length < 2000);
                box.ReadFile("dau.docx", Docx(Paragraph("a" + Repeat("\u0301\u0316", 500000))));
                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), watch.Elapsed.ToString());
            }
        }

        /// <summary>Bản làm sạch ô ở 69168e8, chép lại để so.</summary>
        private static string OldClean(string raw)
        {
            var sb = new StringBuilder();
            bool space = false;
            foreach (char c in raw)
            {
                if (char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format)
                {
                    continue;
                }

                if (char.IsWhiteSpace(c) || char.IsControl(c) || c == '\u2028' || c == '\u2029')
                {
                    space = sb.Length > 0;
                    continue;
                }

                if (space)
                {
                    sb.Append(' ');
                    space = false;
                }

                sb.Append(c);
            }

            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        [Fact]
        public void OrdinaryText_IsCleanedExactlyAsBefore()
        {
            var random = new Random(20261222);
            string[] pieces =
            {
                "a", "ệ", "Đ", " ", "\t", "\n", "\u200B", "\u0301", "\u0323", "\u0302", "한", "\u1100\u1161", "क\u093F\u094D", "ก\u0E31\u0E49",
                "ש\u05C1\u05BC\u05B8", "ا\u064E\u0651", "\U0001F600", "1,5", "|",
            };
            for (int n = 0; n < 20000; n++)
            {
                string text = string.Concat(Enumerable.Range(0, random.Next(0, 20)).Select(_ => pieces[random.Next(pieces.Length)]));
                Assert.Equal(OldClean(text), TableBuilder.Clean(text));
            }
        }

        [Fact]
        public void DateFormatCheck_AnswersAsTheOldPattern()
        {
            var random = new Random(20261222);
            const string alphabet = "\"[]\\dDyY0#\n x";
            for (int n = 0; n < 100000; n++)
            {
                string code = new string(Enumerable.Range(0, random.Next(1, 14)).Select(_ => alphabet[random.Next(alphabet.Length)]).ToArray());
                string plain = Regex.Replace(code, "\"[^\"]*\"|\\[[^\\]]*\\]|\\\\.", string.Empty);
                Assert.True((plain.IndexOfAny(new[] { 'd', 'D', 'y', 'Y' }) >= 0) == XlsxTableReader.IsDateFormatCode(code), code);
            }

            var watch = Stopwatch.StartNew();
            Assert.False(XlsxTableReader.IsDateFormatCode(new string('[', 3000000) + new string('\\', 1)));
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10));
        }

        [Fact]
        public void MergingRuns_GivesTheSameResultAsBefore()
        {
            var random = new Random(7);
            for (int n = 0; n < 5000; n++)
            {
                List<MdRun> runs = Enumerable.Range(0, random.Next(0, 12))
                    .Select(_ => new MdRun(new string('a', random.Next(0, 3)), random.Next(2) == 0, false, random.Next(3) == 0)).ToList();
                var old = new List<MdRun>();
                foreach (MdRun run in runs.Where(r => r.Text.Length > 0))
                {
                    if (old.Count > 0 && old[old.Count - 1].SameStyle(run))
                    {
                        old[old.Count - 1] = run.WithText(old[old.Count - 1].Text + run.Text);
                    }
                    else
                    {
                        old.Add(run);
                    }
                }

                Assert.Equal(
                    old.Select(r => (r.Text, r.Bold, r.Italic, r.Code)),
                    MdParser.Merge(runs).Select(r => (r.Text, r.Bold, r.Italic, r.Code)));
            }
        }

        [Fact]
        public void WordWithAVeryLongStyleChain_DoesNotOverflowTheStack()
        {
            const string w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            var styles = new StringBuilder("<w:styles xmlns:w=\"" + w + "\">");
            for (int i = 0; i < 100000; i++)
            {
                styles.Append("<w:style w:styleId=\"s" + i + "\"><w:basedOn w:val=\"s" + (i + 1) + "\"/></w:style>");
            }

            styles.Append("<w:style w:styleId=\"s100000\"><w:name w:val=\"heading 2\"/></w:style></w:styles>");
            byte[] docx = Zip(
                ("word/document.xml", "<w:document xmlns:w=\"" + w + "\"><w:body><w:p><w:pPr><w:pStyle w:val=\"s0\"/></w:pPr><w:r><w:t>Mục</w:t></w:r></w:p></w:body></w:document>"),
                ("word/styles.xml", styles.ToString()));
            Assert.Equal("## Mục\n", DocxReader.Read(docx).Markdown);
        }

        [Fact]
        public void WordTableThatExplodesWhenWritten_IsTooLarge()
        {
            using (var box = new ProjectSandbox())
            {
                string body = "<w:tbl><w:tr>" + Repeat("<w:tc/>", 20000) + "</w:tr>" + Repeat("<w:tr><w:tc/></w:tr>", 20000) + "</w:tbl>";
                Assert.Equal(ReadReason.TooLarge, box.ReadFile("bang.docx", Docx(body)).Reason);
            }
        }

        // ---------------- 3. ổ mạng treo, khoá kho ----------------

        /// <summary>Giả ổ mạng treo: mọi lần xét file quy tắc trong thư mục đứng yên tới khi nhả.</summary>
        private sealed class Hang : IDisposable
        {
            private readonly ManualResetEventSlim _release = new ManualResetEventSlim();
            public volatile bool On;
            public int Calls;

            public string? Resolve(string path)
            {
                if (On)
                {
                    Interlocked.Increment(ref Calls);
                    _release.Wait(TimeSpan.FromSeconds(60));
                }

                return path;
            }

            public void Release()
            {
                On = false;
                _release.Set();
            }

            public void Dispose() => Release();
        }

        [Fact]
        public async Task HangingFolder_IsTriedOnce_AndOtherSessionsAreNotBusy()
        {
            using (var box = new ProjectSandbox())
            using (var hang = new Hang())
            {
                var store = new ProjectStore(box.Locations, TimeSpan.FromSeconds(1), Cloud(realPath: hang.Resolve));
                var rules = new ProjectRuleStore(store);
                ProjectInfo project = store.Create("a", box.Folder);
                string first = rules.Create(project.Id, "một", "1").Rule.Id;
                rules.Create(project.Id, "hai", "2");
                rules.Create(project.Id, "ba", "3");
                store.BindFile(project.Id, Identity(Path.Combine(box.Root, "m.rvt")));

                hang.On = true;
                Task<IReadOnlyList<RuleSyncStatus>> check = Task.Run(() => rules.Check(project.Id));
                SpinWait.SpinUntil(() => Volatile.Read(ref hang.Calls) > 0, TimeSpan.FromSeconds(10));

                // Phiên khác trong lúc đang treo: kho không bị khoá.
                var watch = Stopwatch.StartNew();
                box.Store.Rename(project.Id, "đổi tên");
                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5));

                Assert.Equal(new[] { RuleFolderState.Unavailable, RuleFolderState.Unavailable, RuleFolderState.Unavailable }, (await check).Select(s => s.State));
                Assert.Equal(1, Volatile.Read(ref hang.Calls));
                Assert.Equal(3, rules.EffectiveRules(Identity(Path.Combine(box.Root, "m.rvt"))).Count);

                // Lưu trong lúc thư mục còn treo: bản trong add-in đã lưu, không báo "bận".
                RuleSaveResult saved = rules.Save(project.Id, first, "mới");
                Assert.Equal(RuleFolderState.Unavailable, saved.Folder);
                Assert.Equal("mới", rules.Read(project.Id, first).Text);

                hang.Release();
                Assert.Equal(RuleFolderState.InSync, box.Rules.Check(project.Id)[0].State);
                Assert.Equal("mới", File.ReadAllText(Path.Combine(box.Folder, "AIchatREVIT", "một.md")));
            }
        }

        [Fact]
        public async Task LaterSaveFromAnotherSession_IsNeverOverwrittenByAnEarlierOne()
        {
            using (var box = new ProjectSandbox())
            using (var hang = new Hang())
            {
                var slow = new ProjectRuleStore(new ProjectStore(box.Locations, Wait, Cloud(realPath: hang.Resolve)));
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string rule = box.Rules.Create(project.Id, "Tường", "v0").Rule.Id;
                string file = Path.Combine(box.Folder, "AIchatREVIT", "Tường.md");

                hang.On = true;
                Task<RuleSaveResult> a = Task.Run(() => slow.Save(project.Id, rule, "v1"));
                SpinWait.SpinUntil(() => Volatile.Read(ref hang.Calls) > 0, TimeSpan.FromSeconds(10));
                Task<RuleSaveResult> b = Task.Run(() => box.Rules.Save(project.Id, rule, "v2"));
                SpinWait.SpinUntil(() => box.Rules.Read(project.Id, rule).Text == "v2", TimeSpan.FromSeconds(10));
                hang.Release();
                await Task.WhenAll(a, b);

                Assert.Equal("v2", box.Rules.Read(project.Id, rule).Text);
                Assert.Equal("v2", File.ReadAllText(file));
                Assert.Equal(RuleFolderState.InSync, Assert.Single(box.Rules.Check(project.Id)).State);
            }
        }

        [Fact]
        public async Task TakingTheFolderCopy_DoesNotOverwriteASaveMadeMeanwhile()
        {
            using (var box = new ProjectSandbox())
            using (var hang = new Hang())
            {
                var slow = new ProjectRuleStore(new ProjectStore(box.Locations, Wait, Cloud(realPath: hang.Resolve)));
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string rule = box.Rules.Create(project.Id, "Tường", "v0").Rule.Id;
                box.Write("AIchatREVIT/Tường.md", "người khác sửa");
                string? seen = Assert.Single(box.Rules.Check(project.Id)).FolderHash;

                hang.On = true;
                Task<RuleSaveResult> take = Task.Run(() => slow.Resolve(project.Id, rule, RuleSide.Folder, seen));
                SpinWait.SpinUntil(() => Volatile.Read(ref hang.Calls) > 0, TimeSpan.FromSeconds(10));
                Task<RuleSaveResult> save = Task.Run(() => box.Rules.Save(project.Id, rule, "vừa gõ"));
                SpinWait.SpinUntil(() => box.Rules.Read(project.Id, rule).Text == "vừa gõ", TimeSpan.FromSeconds(10));
                hang.Release();

                Assert.Equal(ProjectError.RuleChanged, (await Assert.ThrowsAsync<ProjectException>(() => take)).Error);
                Assert.Equal(RuleFolderState.Changed, (await save).Folder);
                Assert.Equal("vừa gõ", box.Rules.Read(project.Id, rule).Text);
                Assert.Equal("người khác sửa", File.ReadAllText(Path.Combine(box.Folder, "AIchatREVIT", "Tường.md")));
            }
        }

        // ---------------- 4. bản trong add-in mất hoặc hỏng ----------------

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void DamagedAddinCopy_IsLeftOutByName_AndCanBeTakenBackFromTheFolder(bool deleted)
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string broken = box.Rules.Create(project.Id, "Tường", "tường 220").Rule.Id;
                box.Rules.Create(project.Id, "Sàn", "sàn 150");
                var identity = Identity(Path.Combine(box.Root, "m.rvt"));
                box.Store.BindFile(project.Id, identity);
                string path = box.Locations.RuleFile(project.Id, broken);
                if (deleted)
                {
                    File.Delete(path);
                }
                else
                {
                    File.WriteAllText(path + ".bak", "bản tốt trước");
                    File.WriteAllBytes(path, new byte[] { 0xC3, 0x28 });
                }

                IReadOnlyList<RuleSyncStatus> statuses = box.Rules.Check(project.Id);
                Assert.Equal(RuleFolderState.AddinDamaged, statuses[0].State);
                Assert.Equal("Tường", statuses[0].Rule.Name);
                Assert.Equal("tường 220", statuses[0].FolderText);
                Assert.Equal(RuleFolderState.InSync, statuses[1].State);
                EffectiveRuleSet effective = box.Rules.EffectiveRules(identity);
                Assert.Equal("Sàn", Assert.Single(effective).Name);
                Assert.Equal("Tường", Assert.Single(effective.Damaged));
                Assert.Equal(
                    ProjectError.RuleDamaged,
                    Assert.Throws<ProjectException>(() => box.Rules.Resolve(project.Id, broken, RuleSide.Addin, statuses[0].FolderHash)).Error);

                Assert.Equal(RuleFolderState.InSync, box.Rules.Resolve(project.Id, broken, RuleSide.Folder, statuses[0].FolderHash).Folder);
                Assert.Equal("tường 220", box.Rules.Read(project.Id, broken).Text);
                Assert.Empty(box.Rules.EffectiveRules(identity).Damaged);
                if (!deleted)
                {
                    Assert.Equal("bản tốt trước", File.ReadAllText(path + ".bak")); // file hỏng không đè bản .bak
                }
            }
        }

        // ---------------- 5, 6 ----------------

        [Fact]
        public void OfficeTemporaryFiles_AreNotListedNorCounted()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("~$Ho so.docx", "x");
                box.Write("phu/~$Bang.xlsx", "x");
                box.Write("Ho so.txt", "x");
                box.Write("~ghi chu.txt", "x");
                ProjectListing listing = box.Scan();
                Assert.Equal(new[] { "Ho so.txt", "~ghi chu.txt" }, listing.Files.Select(f => f.DisplayPath));
                Assert.Equal(new[] { 1, 2 }, listing.Files.Select(f => f.Number));
                Assert.Equal(0, listing.SkippedCount);
                Assert.True(listing.Complete);
            }
        }

        [Theory]
        [InlineData(@"D:\", true)]
        [InlineData(@"Z:", true)]
        [InlineData("/", true)]
        [InlineData(@"D:\CongTrinh", false)]
        [InlineData(@"\\may\chiase", false)]
        [InlineData("/nha", false)]
        public void DriveRoot_IsRecognised(string path, bool expected) => Assert.Equal(expected, FolderAccess.IsDriveRoot(path));

        [Fact]
        public void WholeDrive_IsRefused_WithItsOwnError()
        {
            using (var box = new ProjectSandbox())
            {
                string root = Path.GetPathRoot(box.Folder)!;
                Assert.Equal(ProjectError.FolderIsDriveRoot, CreateError(box.Store, "a", root));
                Assert.Equal(ProjectError.FolderIsDriveRoot, box.Store.CheckFolder(root));
            }
        }
    }
}
