using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using AIchatREVIT.Chat.Projects;
using Xunit;
using static AIchatREVIT.Tests.Projects.ProjectSandbox;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>Test độc lập lượt hai: phá phần viết ở lượt bốn.</summary>
    [Collection(HeavyTests.Name)]
    public sealed class ProjectRound4AdversarialTests
    {
        [Theory]
        [InlineData(@"\\may\chiase")]
        [InlineData(@"\\may\chiase\")]
        [InlineData("//may/chiase")]
        [InlineData(@"\\may\chiase\.")]
        [InlineData(@"\\?\UNC\may\chiase")]
        [InlineData(@"\\?\unc\may\chiase\")]
        [InlineData(@"\\may\C$")]
        [InlineData("D:")]
        [InlineData(@"D:\")]
        [InlineData("d:/")]
        [InlineData(@"D:\.")]
        [InlineData(@"\\?\D:\")]
        public void WholeShareOrDrive_IsRefused(string folder)
        {
            using (var box = new ProjectSandbox())
            {
                Assert.Equal(ProjectError.FolderIsDriveRoot, Assert.Throws<ProjectException>(() => box.Store.Create("a", folder)).Error);
                Assert.Equal(ProjectError.FolderIsDriveRoot, box.Store.CheckFolder(folder));
                Assert.Empty(box.Store.Load());
            }
        }

        [Theory]
        [InlineData(@"\\may\chiase\NhaA")]
        [InlineData(@"\\may\chiase\NhaA\")]
        [InlineData(@"\\?\UNC\may\chiase\NhaA")]
        [InlineData(@"\\may")]
        [InlineData(@"D:\NhaA")]
        [InlineData(@"\\?\D:\NhaA")]
        [InlineData(@"\D:")]
        [InlineData("/nha")]
        [InlineData("")]
        [InlineData(null)]
        public void FolderBelowAShareOrDrive_IsNotAWholeVolume(string? folder) => Assert.False(FolderAccess.IsWholeVolume(folder));

        [Fact]
        public void WordOwnerFileOfARule_IsNotOfferedForImport()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("AIchatREVIT/~$ờng.md", "rác của Word");
                box.Write("AIchatREVIT/Tường.md", "x");
                ProjectInfo project = box.Store.Create("a", box.Folder);
                Assert.Equal("Tường", Assert.Single(box.Rules.FindImportable(project.Id).Candidates).Name);
            }
        }

        [Fact]
        public void AddinCopyBusyForAMoment_IsNotReportedDamaged()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string rule = box.Rules.Create(project.Id, "Tường", "x").Rule.Id;
                var identity = Identity(Path.Combine(box.Root, "m.rvt"));
                box.Store.BindFile(project.Id, identity);
                var held = new FileStream(box.Locations.RuleFile(project.Id, rule), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                // Luồng riêng: máy bận thì hẹn giờ của thread pool thức quá muộn.
                var release = new Thread(() =>
                {
                    Thread.Sleep(60);
                    held.Dispose();
                });
                release.Start();
                EffectiveRuleSet rules = box.Rules.EffectiveRules(identity);
                release.Join();
                Assert.Empty(rules.Damaged);
                Assert.Equal("x", Assert.Single(rules).Text);
            }
        }

        private static CloudFolders Cloud(Func<string, string?>? realPath = null, Action? onRoots = null) =>
            new CloudFolders(
                _ => null,
                _ => false,
                () =>
                {
                    onRoots?.Invoke();
                    return new string[0];
                },
                realPath);

        [Fact]
        public void MissingProjectFolder_IsLookedAtOnce_NotOncePerRule()
        {
            using (var box = new ProjectSandbox())
            {
                int looks = 0;
                var rules = new ProjectRuleStore(new ProjectStore(box.Locations, Wait, Cloud(onRoots: () => Interlocked.Increment(ref looks))));
                ProjectInfo project = box.Store.Create("a", box.Folder);
                box.Rules.Create(project.Id, "một", "1");
                box.Rules.Create(project.Id, "hai", "2");
                box.Rules.Create(project.Id, "ba", "3");
                Directory.Delete(box.Folder, true);

                Assert.Equal(Enumerable.Repeat(RuleFolderState.Unavailable, 3), rules.Check(project.Id).Select(x => x.State));
                Assert.Equal(1, looks);
            }
        }

        [Fact]
        public void HangingFolder_CostsOneTimeLimit_NotOnePerRule()
        {
            using (var box = new ProjectSandbox())
            using (var release = new ManualResetEventSlim())
            {
                var rules = new ProjectRuleStore(new ProjectStore(
                    box.Locations,
                    TimeSpan.FromSeconds(2),
                    Cloud(path =>
                    {
                        release.Wait(TimeSpan.FromSeconds(60));
                        return path;
                    })));
                ProjectInfo project = box.Store.Create("a", box.Folder);
                for (int i = 0; i < 5; i++)
                {
                    box.Rules.Create(project.Id, "r" + i, "x");
                }

                var watch = Stopwatch.StartNew();
                Assert.Equal(5, rules.Check(project.Id).Count);
                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(7), watch.Elapsed.ToString());
                release.Set();
            }
        }

        [Fact]
        public void WriteThatFinishesAfterTheTimeLimit_LeavesTheFolderAsItWas()
        {
            using (var box = new ProjectSandbox())
            using (var release = new ManualResetEventSlim())
            {
                var slow = new ProjectRuleStore(new ProjectStore(
                    box.Locations,
                    TimeSpan.FromMilliseconds(300),
                    Cloud(path =>
                    {
                        release.Wait(TimeSpan.FromSeconds(60));
                        return path;
                    })));
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string rule = box.Rules.Create(project.Id, "Tường", "cũ").Rule.Id;

                Assert.Equal(RuleFolderState.Unavailable, slow.Save(project.Id, rule, "mới").Folder);
                release.Set();

                // Chờ luồng nền nhả khoá thư mục.
                box.Store.LockFolder(project.Id, new CancellationTokenSource(TimeSpan.FromSeconds(20)).Token).Dispose();
                Assert.Equal("cũ", File.ReadAllText(Path.Combine(box.Folder, "AIchatREVIT", "Tường.md")));
                Assert.Empty(Directory.GetFiles(Path.Combine(box.Folder, "AIchatREVIT"), "*.tmp"));
                Assert.Equal(RuleFolderState.InSync, Assert.Single(box.Rules.Check(project.Id)).State);
                Assert.Equal("mới", File.ReadAllText(Path.Combine(box.Folder, "AIchatREVIT", "Tường.md")));
            }
        }

        [Fact]
        public void FolderWrite_TakesTheCopySavedMeanwhile_NotTheOneItStartedWith()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string rule = box.Rules.Create(project.Id, "Tường", "v0").Rule.Id;
                IDisposable folderLock = box.Store.LockFolder(project.Id, CancellationToken.None);
                Exception? failed = null;
                var first = new Thread(() =>
                {
                    try
                    {
                        box.Rules.Save(project.Id, rule, "v1");
                    }
                    catch (Exception ex)
                    {
                        failed = ex;
                    }
                });
                first.Start();
                Assert.True(SpinWait.SpinUntil(() => box.Rules.Read(project.Id, rule).Text == "v1", TimeSpan.FromSeconds(10)));

                // Phiên Revit khác đã lưu v2 vào add-in nhưng chưa tới lượt ghi thư mục.
                File.WriteAllText(box.Locations.RuleFile(project.Id, rule), "v2");
                folderLock.Dispose();
                first.Join();

                Assert.Null(failed);
                Assert.Equal("v2", File.ReadAllText(Path.Combine(box.Folder, "AIchatREVIT", "Tường.md")));
            }
        }

        [Fact]
        public void TakingTheFolderCopy_WhileTheAddinCopyCannotBeOpened_ChangesNothing()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string rule = box.Rules.Create(project.Id, "Tường", "bản add-in").Rule.Id;
                box.Write("AIchatREVIT/Tường.md", "bản thư mục");
                string? seen = Assert.Single(box.Rules.Check(project.Id)).FolderHash;
                using (new FileStream(box.Locations.RuleFile(project.Id, rule), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    ProjectException ex = Assert.Throws<ProjectException>(() => box.Rules.Resolve(project.Id, rule, RuleSide.Folder, seen));
                    Assert.Equal(ProjectError.StoreUnavailable, ex.Error);
                }

                Assert.Equal("bản add-in", box.Rules.Read(project.Id, rule).Text);
            }
        }

        [Fact]
        public void CustomerFolderNamedLikeAnOfficeTemporaryFile_IsStillListed()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("~$luu/a.txt", "x");
                Assert.Single(box.Scan().Files);
            }
        }

        private sealed class Stuck : ISuspectTextDetector
        {
            public bool IsSuspect(string text, CancellationToken token)
            {
                token.WaitHandle.WaitOne(TimeSpan.FromSeconds(60));
                token.ThrowIfCancellationRequested();
                return false;
            }
        }

        [Fact]
        public void UnderstandingTheContent_GetsOnlyWhatIsLeftOfTheTimeLimit()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("a.txt", "x");
                var watch = Stopwatch.StartNew();
                DocumentContent content = new ProjectDocumentReader(suspect: new Stuck()).Read(box.Scan(), 1, TimeSpan.FromSeconds(2), CancellationToken.None);
                Assert.Equal(ReadReason.TimedOut, content.Reason);
                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(4.5), watch.Elapsed.ToString());
            }
        }
    }
}
