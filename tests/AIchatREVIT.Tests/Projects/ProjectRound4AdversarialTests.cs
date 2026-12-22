using System;
using System.IO;
using System.Linq;
using System.Threading;
using AIchatREVIT.Chat.Projects;
using Xunit;
using static AIchatREVIT.Tests.Projects.ProjectSandbox;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>Test độc lập lượt hai: phá phần viết ở lượt bốn.</summary>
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
    }
}
