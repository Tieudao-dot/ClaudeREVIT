using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Projects;
using Xunit;
using static AIchatREVIT.Tests.Projects.ProjectSandbox;

namespace AIchatREVIT.Tests.Projects
{
    public sealed class ProjectStoreTests
    {
        private static ProjectError Error(Action action) => Assert.Throws<ProjectException>(action).Error;

        [Fact]
        public void Limits_AreTheApprovedNumbers()
        {
            Assert.Equal(50, ProjectLimits.MaxProjects);
            Assert.Equal(2000, ProjectLimits.MaxListedFiles);
            Assert.Equal(8, ProjectLimits.MaxFolderDepth);
            Assert.Equal(5 * 1024 * 1024, ProjectLimits.MaxDocumentBytes);
            Assert.Equal(20 * 1024 * 1024, ProjectLimits.MaxPdfBytes);
            Assert.Equal(20, ProjectLimits.MaxFilesPerRead);
            Assert.Equal(100, ProjectLimits.MaxFilesPerFullCheck);
            Assert.Equal(30, ProjectLimits.MaxIdeasPerCard);
            Assert.Equal(10, ProjectLimits.MaxRuleFiles);
            Assert.Equal(40000, ProjectLimits.MaxRuleChars);
            Assert.Equal(210, ProjectLimits.ReadConsentTimeout.TotalSeconds);
            Assert.Equal(60, ProjectLimits.PdfReadTimeout.TotalSeconds);
            Assert.Equal(300000, ProjectLimits.PauseAfterChars);
        }

        [Fact]
        public void CreateRenameRemove_PersistAndNeverTouchCustomerFolder()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("a.txt", "x");
                ProjectInfo project = box.Store.Create("  Nhà A  ", box.Folder);
                Assert.Equal("Nhà A", project.Name);
                Assert.True(project.ApplyRules);
                box.Store.Rename(project.Id, "Nhà B");
                box.Store.SetApplyRules(project.Id, false);

                ProjectInfo loaded = Assert.Single(new ProjectStore(box.Locations, Wait).Load());
                Assert.Equal("Nhà B", loaded.Name);
                Assert.False(loaded.ApplyRules);

                box.Store.Remove(project.Id);
                Assert.Empty(box.Store.Load());
                Assert.Equal(new[] { Path.Combine(box.Folder, "a.txt") }, Directory.GetFileSystemEntries(box.Folder));
            }
        }

        [Fact]
        public void Create_RejectsBadNamesAndFolders()
        {
            using (var box = new ProjectSandbox())
            {
                Assert.Equal(ProjectError.NameEmpty, Error(() => box.Store.Create(" \u202E ", box.Folder)));
                Assert.Equal(ProjectError.FolderInvalid, Error(() => box.Store.Create("a", "tuong-doi")));
                Assert.Equal(ProjectError.FolderInvalid, Error(() => box.Store.Create("a", Path.Combine(box.Folder, "..", "ngoai"))));
                Assert.Equal(ProjectError.FolderInvalid, Error(() => box.Store.Create("a", box.Folder + "\n")));
                Assert.Equal(ProjectError.FolderUnavailable, Error(() => box.Store.Create("a", Path.Combine(box.Root, "khong-co"))));
                string link = Path.Combine(box.Root, "loi-tat");
                LinkDirectory(link, box.Outside);
                Assert.Equal(ProjectError.FolderIsLink, Error(() => box.Store.Create("a", link)));
                Assert.Empty(box.Store.Load());
                Assert.Equal(ProjectError.ProjectNotFound, Error(() => box.Store.Rename("khong", "x")));
            }
        }

        [Fact]
        public void Create_StopsAtFiftyProjects()
        {
            using (var box = new ProjectSandbox())
            {
                for (int i = 0; i < ProjectLimits.MaxProjects; i++)
                {
                    box.Store.Create("p" + i, box.NewFolder("p" + i));
                }

                Assert.Equal(ProjectError.TooManyProjects, Error(() => box.Store.Create("thừa", box.NewFolder("thua"))));
                Assert.Equal(50, box.Store.Load().Count);
            }
        }

        [Fact]
        public void BindFile_OneFileOneProject_UnsavedRefused_OverwrittenFileNotMatched()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo a = box.Store.Create("a", box.Folder);
                ProjectInfo b = box.Store.Create("b", box.Outside);
                var one = Identity(@"C:\Du an\nha.rvt", "11111111-1111-1111-1111-111111111111");
                var two = Identity(@"C:\Du an\san.rvt");

                box.Store.BindFile(a.Id, one);
                box.Store.BindFile(a.Id, two);
                box.Store.BindFile(a.Id, one);
                Assert.Equal(2, box.Store.Get(a.Id).Files.Count);
                Assert.Equal(a.Id, box.Store.FindByFile(Identity(@"c:/du an/NHA.rvt", "11111111-1111-1111-1111-111111111111", "khac"))!.Id);
                Assert.Equal(ProjectError.FileAlreadyBound, Error(() => box.Store.BindFile(b.Id, one)));
                Assert.Equal(ProjectError.FileNotSaved, Error(() => box.Store.BindFile(b.Id, Identity(null))));
                Assert.Null(box.Store.FindByFile(Identity(null)));

                var overwritten = Identity(@"C:\Du an\nha.rvt", "22222222-2222-2222-2222-222222222222");
                Assert.Null(box.Store.FindByFile(overwritten));
                box.Store.BindFile(b.Id, overwritten);
                Assert.Single(box.Store.Get(a.Id).Files);

                box.Store.UnbindFile(overwritten);
                Assert.Null(box.Store.FindByFile(overwritten));
            }
        }

        [Theory]
        [InlineData("")]
        [InlineData("{ cắt cụt")]
        [InlineData("{\"version\":2,\"projects\":[]}")]
        [InlineData("{\"version\":1,\"projects\":[{\"id\":\"../../x\",\"name\":\"a\"}]}")]
        public void DamagedStore_IsReported_NeverOverwritten(string content)
        {
            using (var box = new ProjectSandbox())
            {
                box.Store.Create("giữ", box.Folder);
                box.Store.Create("giữ 2", box.Outside);
                File.WriteAllText(box.Locations.IndexFile, content);

                Assert.Equal(ProjectError.StoreDamaged, Error(() => box.Store.Load()));
                Assert.Equal(ProjectError.StoreDamaged, Error(() => box.Store.Create("mới", box.NewFolder("moi"))));
                Assert.Equal(content, File.ReadAllText(box.Locations.IndexFile));
                Assert.Contains("gi", File.ReadAllText(box.Locations.IndexFile + ".bak"));
            }
        }

        [Fact]
        public void MissingIndexWithBackup_IsDamaged_NotEmpty()
        {
            using (var box = new ProjectSandbox())
            {
                box.Store.Create("a", box.Folder);
                box.Store.Create("b", box.Outside);
                File.Delete(box.Locations.IndexFile);
                Assert.Equal(ProjectError.StoreDamaged, Error(() => box.Store.Load()));
            }
        }

        [Fact]
        public async Task TwoSessionsWritingAtOnce_LoseNothing()
        {
            using (var box = new ProjectSandbox())
            {
                var first = new ProjectStore(box.Locations, Wait);
                var second = new ProjectStore(box.Locations, Wait);
                Task Run(ProjectStore store, string prefix) => Task.Factory.StartNew(
                    () =>
                    {
                        for (int i = 0; i < 20; i++)
                        {
                            store.Create(prefix + i, box.NewFolder(prefix + i));
                            store.Load();
                        }
                    },
                    TaskCreationOptions.LongRunning);

                await Task.WhenAll(Run(first, "a"), Run(second, "b"));
                Assert.Equal(40, box.Store.Load().Select(p => p.Name).Distinct().Count());
                Assert.Empty(Directory.GetFiles(box.Locations.Directory, "*.tmp"));
            }
        }
    }
}
