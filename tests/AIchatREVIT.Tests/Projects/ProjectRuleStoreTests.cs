using System;
using System.IO;
using System.Linq;
using System.Text;
using AIchatREVIT.Chat.Projects;
using Xunit;
using static AIchatREVIT.Tests.Projects.ProjectSandbox;

namespace AIchatREVIT.Tests.Projects
{
    public sealed class ProjectRuleStoreTests
    {
        private static ProjectError Error(Action action) => Assert.Throws<ProjectException>(action).Error;

        private static string Mirror(ProjectSandbox box, string name) => Path.Combine(box.Folder, "AIchatREVIT", name + ".md");

        [Fact]
        public void Save_WritesBothCopies_OnlyInsideTheSubFolder()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("khach.txt", "của khách");
                ProjectInfo project = box.Store.Create("a", box.Folder);
                RuleSaveResult created = box.Rules.Create(project.Id, "Quy chuẩn", "dòng 1\r\ndòng 2");
                Assert.Equal(RuleFolderState.InSync, created.Folder);
                Assert.Equal("dòng 1\ndòng 2", File.ReadAllText(Mirror(box, "Quy chuẩn")));
                Assert.Equal("dòng 1\ndòng 2", box.Rules.Read(project.Id, created.Rule.Id).Text);

                Assert.Equal(RuleFolderState.InSync, box.Rules.Save(project.Id, created.Rule.Id, "mới", created.Hash).Folder);
                Assert.Equal("mới", File.ReadAllText(Mirror(box, "Quy chuẩn")));
                Assert.Equal(ProjectError.RuleChanged, Error(() => box.Rules.Save(project.Id, created.Rule.Id, "đè", created.Hash)));

                // Đổi kiểu xuống dòng hay thêm BOM không phải là "lệch".
                box.Rules.Save(project.Id, created.Rule.Id, "x\ny");
                File.WriteAllText(Mirror(box, "Quy chuẩn"), "x\r\ny", new UTF8Encoding(true));
                Assert.Equal(RuleFolderState.InSync, Assert.Single(box.Rules.Check(project.Id)).State);

                Assert.Equal("của khách", File.ReadAllText(Path.Combine(box.Folder, "khach.txt")));
                Assert.Equal(2, Directory.GetFileSystemEntries(box.Folder).Length);
                Assert.Single(Directory.GetFileSystemEntries(Path.Combine(box.Folder, "AIchatREVIT")));
            }
        }

        [Fact]
        public void EditedFolderCopy_IsNeverOverwritten_UntilTheCustomerChooses()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string id = box.Rules.Create(project.Id, "R", "v1").Rule.Id;
                File.WriteAllText(Mirror(box, "R"), "người khác sửa");

                Assert.Equal(RuleFolderState.Changed, box.Rules.Save(project.Id, id, "v2").Folder);
                Assert.Equal(RuleFolderState.Changed, box.Rules.Save(project.Id, id, "v3").Folder);
                Assert.Equal("người khác sửa", File.ReadAllText(Mirror(box, "R")));
                box.Store.BindFile(project.Id, Identity(@"C:\a.rvt"));
                Assert.Equal("v3", box.Rules.EffectiveRules(Identity(@"C:\a.rvt")).Single().Text);

                RuleSyncStatus seen = Assert.Single(box.Rules.Check(project.Id));
                Assert.Equal("người khác sửa", seen.FolderText);
                File.WriteAllText(Mirror(box, "R"), "sửa tiếp");
                Assert.Equal(ProjectError.RuleChanged, Error(() => box.Rules.Resolve(project.Id, id, RuleSide.Addin, seen.FolderHash)));
                Assert.Equal("sửa tiếp", File.ReadAllText(Mirror(box, "R")));

                seen = Assert.Single(box.Rules.Check(project.Id));
                box.Rules.Resolve(project.Id, id, RuleSide.Folder, seen.FolderHash);
                Assert.Equal("sửa tiếp", box.Rules.Read(project.Id, id).Text);
                Assert.Equal(RuleFolderState.InSync, Assert.Single(box.Rules.Check(project.Id)).State);

                File.WriteAllText(Mirror(box, "R"), "lần nữa");
                seen = Assert.Single(box.Rules.Check(project.Id));
                Assert.Equal(RuleFolderState.InSync, box.Rules.Resolve(project.Id, id, RuleSide.Addin, seen.FolderHash).Folder);
                Assert.Equal("sửa tiếp", File.ReadAllText(Mirror(box, "R")));
            }
        }

        [Fact]
        public void FolderCopyThatIsNotUnicodeOrTooLong_CountsAsChanged()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string id = box.Rules.Create(project.Id, "R", "v1").Rule.Id;
                foreach (byte[] bytes in new[] { new byte[] { 0x54, 0xF5 }, new byte[200000], Encoding.UTF8.GetBytes(new string('x', 40001)) })
                {
                    File.WriteAllBytes(Mirror(box, "R"), bytes);
                    Assert.Equal(RuleFolderState.Changed, box.Rules.Save(project.Id, id, "v2").Folder);
                    Assert.Equal(bytes, File.ReadAllBytes(Mirror(box, "R")));
                    RuleSyncStatus status = Assert.Single(box.Rules.Check(project.Id));
                    Assert.ThrowsAny<ProjectException>(() => box.Rules.Resolve(project.Id, id, RuleSide.Folder, status.FolderHash));
                    Assert.Equal("v2", box.Rules.Read(project.Id, id).Text);
                }
            }
        }

        [Fact]
        public void ExistingFileInFolder_IsNotOverwrittenByANewRule()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("AIchatREVIT/R.md", "có từ trước");
                ProjectInfo project = box.Store.Create("a", box.Folder);
                Assert.Equal(RuleFolderState.Changed, box.Rules.Create(project.Id, "R", "mới").Folder);
                Assert.Equal("có từ trước", File.ReadAllText(Mirror(box, "R")));
            }
        }

        [Fact]
        public void FolderGone_AddinCopyIsKept_ThenUpdatedByTheNextCheck_FolderNotRecreated()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string id = box.Rules.Create(project.Id, "R", "v1").Rule.Id;
                Directory.Move(box.Folder, box.Folder + "-mat");

                Assert.Equal(RuleFolderState.Unavailable, box.Rules.Save(project.Id, id, "v2").Folder);
                Assert.Equal(RuleFolderState.Unavailable, Assert.Single(box.Rules.Check(project.Id)).State);
                Assert.Equal("v2", box.Rules.Read(project.Id, id).Text);
                Assert.False(Directory.Exists(box.Folder));

                Directory.Move(box.Folder + "-mat", box.Folder);
                RuleSyncStatus updated = Assert.Single(box.Rules.Check(project.Id));
                Assert.Equal(RuleFolderState.InSync, updated.State);
                Assert.True(updated.Updated);
                Assert.Equal("v2", File.ReadAllText(Mirror(box, "R")));
                Assert.False(Assert.Single(box.Rules.Check(project.Id)).Updated);
                Assert.Equal(RuleFolderState.InSync, box.Rules.Save(project.Id, id, "v3").Folder);

                File.Delete(Mirror(box, "R"));
                Assert.Equal(RuleFolderState.Missing, Assert.Single(box.Rules.Check(project.Id)).State);
                Assert.False(File.Exists(Mirror(box, "R")));
            }
        }

        [Fact]
        public void SubFolderThatIsAFile_ReportsUnavailable_AddinCopyKept()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("AIchatREVIT", "là file");
                ProjectInfo project = box.Store.Create("a", box.Folder);
                RuleSaveResult result = box.Rules.Create(project.Id, "R", "v1");
                Assert.Equal(RuleFolderState.Unavailable, result.Folder);
                Assert.Equal("v1", box.Rules.Read(project.Id, result.Rule.Id).Text);
                Assert.Equal("là file", File.ReadAllText(Path.Combine(box.Folder, "AIchatREVIT")));
            }
        }

        [Fact]
        public void LinkedSubFolderOrFile_IsRefused()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string sub = Path.Combine(box.Folder, "AIchatREVIT");
                LinkDirectory(sub, box.Outside);
                RuleSaveResult result = box.Rules.Create(project.Id, "R", "v1");
                Assert.Equal(RuleFolderState.Unsafe, result.Folder);
                Assert.Equal(RuleFolderState.Unsafe, Assert.Single(box.Rules.Check(project.Id)).State);
                Assert.Empty(Directory.GetFileSystemEntries(box.Outside));
                Unlink(sub);

                // Lối tắt gãy.
                LinkDirectory(sub, Path.Combine(box.Root, "khong-co"));
                Assert.NotEqual(RuleFolderState.InSync, box.Rules.Save(project.Id, result.Rule.Id, "v2").Folder);
                Assert.False(Directory.Exists(Path.Combine(box.Root, "khong-co")));
                Unlink(sub);

                Directory.CreateDirectory(sub);
                string victim = Path.Combine(box.Outside, "nan-nhan.md");
                File.WriteAllText(victim, "giữ nguyên");
                if (TryLinkFile(Mirror(box, "R"), victim))
                {
                    Assert.Equal(RuleFolderState.Unsafe, box.Rules.Save(project.Id, result.Rule.Id, "v3").Folder);
                    Assert.Equal("giữ nguyên", File.ReadAllText(victim));
                }
            }
        }

        [Theory]
        [InlineData("../x")]
        [InlineData(@"..\x")]
        [InlineData("a/b")]
        [InlineData("a:b")]
        [InlineData("CON")]
        [InlineData("x.")]
        [InlineData("a\nb")]
        [InlineData("a\u202Eb")]
        public void Create_RejectsNamesThatAreNotPlainFileNames(string name)
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                Assert.Equal(ProjectError.NameInvalid, Error(() => box.Rules.Create(project.Id, name, "x")));
                Assert.False(Directory.Exists(Path.Combine(box.Folder, "AIchatREVIT")));
            }
        }

        [Fact]
        public void Limits_TenFiles_FortyThousandChars_UniqueNames_EnableSwitch()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string first = box.Rules.Create(project.Id, "R0", new string('a', 40000)).Rule.Id;
                Assert.Equal(ProjectError.RuleTooLong, Error(() => box.Rules.Save(project.Id, first, new string('a', 40001))));
                Assert.Equal(40000, box.Rules.Read(project.Id, first).Text.Length);
                Assert.Equal(ProjectError.NameTaken, Error(() => box.Rules.Create(project.Id, "r0", "x")));
                for (int i = 1; i < 10; i++)
                {
                    box.Rules.Create(project.Id, "R" + i, "x" + i);
                }

                Assert.Equal(ProjectError.TooManyRules, Error(() => box.Rules.Create(project.Id, "R10", "x")));

                var file = Identity(@"C:\a.rvt");
                Assert.Empty(box.Rules.EffectiveRules(file));
                box.Store.BindFile(project.Id, file);
                box.Rules.SetEnabled(project.Id, first, false);
                Assert.Equal(9, box.Rules.EffectiveRules(file).Count);
                box.Store.SetApplyRules(project.Id, false);
                Assert.Empty(box.Rules.EffectiveRules(file));
            }
        }
    }
}
