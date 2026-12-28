using System;
using System.IO;
using System.Linq;
using System.Threading;
using AIchatREVIT.Chat.Projects;
using Xunit;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>
    /// File đang được thay (File.Replace của Windows, hay Word lưu): vắng mặt hoặc bị giữ một khoảnh khắc thì chờ, không báo hỏng,
    /// không báo mất. Giả lập bằng cách đổi tên / giữ file trước khi đọc rồi một luồng khác trả lại.
    /// </summary>
    [Collection(HeavyTests.Name)]
    public sealed class ProjectReplaceRaceTests
    {
        /// <summary>Ngắn hơn nhiều so với hạn thử lại (khoảng 300 ms), để máy CI bận vẫn kịp.</summary>
        private const int Gap = 60;

        /// <summary>Làm file vắng ngay, đưa lại sau <see cref="Gap"/> ms. Dispose chờ việc đưa lại xong.</summary>
        private sealed class Away : IDisposable
        {
            private readonly Thread _back;

            public Away(string path)
            {
                string aside = path + ".dang-thay";
                File.Move(path, aside);
                _back = Later(() => File.Move(aside, path));
            }

            public void Dispose() => _back.Join();
        }

        /// <summary>Giữ riêng file (không cho ai mở), nhả sau <see cref="Gap"/> ms.</summary>
        private sealed class Held : IDisposable
        {
            private readonly Thread _release;

            public Held(string path)
            {
                var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
                _release = Later(stream.Dispose);
            }

            public void Dispose() => _release.Join();
        }

        private static Thread Later(Action action)
        {
            var thread = new Thread(() =>
            {
                Thread.Sleep(Gap);
                try
                {
                    action();
                }
                catch (IOException)
                {
                    // Mã bị sai đã tự tạo lại file: để các khẳng định của test báo, đừng làm sập cả lượt chạy.
                }
            });
            thread.Start();
            return thread;
        }

        private static (ProjectInfo Project, string Rule, string Addin, string Folder) Make(ProjectSandbox box)
        {
            ProjectInfo project = box.Store.Create("a", box.Folder);
            string rule = box.Rules.Create(project.Id, "Tường", "tường 220").Rule.Id;
            return (project, rule, box.Locations.RuleFile(project.Id, rule), Path.Combine(box.Folder, "AIchatREVIT", "Tường.md"));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void AddinRule_MissingOrHeldForAMoment_IsStillRead(bool held)
        {
            using (var box = new ProjectSandbox())
            {
                var made = Make(box);
                using (held ? (IDisposable)new Held(made.Addin) : new Away(made.Addin))
                {
                    Assert.Equal("tường 220", box.Rules.Read(made.Project.Id, made.Rule).Text);
                }
            }
        }

        [Fact]
        public void EffectiveRules_DoNotLoseARuleThatIsBeingReplaced()
        {
            using (var box = new ProjectSandbox())
            {
                var made = Make(box);
                var identity = ProjectSandbox.Identity(Path.Combine(box.Folder, "a.rvt"), Guid.NewGuid().ToString());
                box.Store.BindFile(made.Project.Id, identity);
                using (new Away(made.Addin))
                {
                    EffectiveRuleSet set = box.Rules.EffectiveRules(identity);
                    Assert.Empty(set.Damaged);
                    Assert.Single(set);
                }
            }
        }

        [Fact]
        public void AddinRule_ReallyGone_IsStillDamaged()
        {
            using (var box = new ProjectSandbox())
            {
                var made = Make(box);
                File.Delete(made.Addin);
                Assert.Equal(ProjectError.RuleDamaged, Assert.Throws<ProjectException>(() => box.Rules.Read(made.Project.Id, made.Rule)).Error);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Check_DoesNotReportAFolderCopyBeingReplacedAsMissingOrUnavailable(bool held)
        {
            using (var box = new ProjectSandbox())
            {
                var made = Make(box);
                File.WriteAllText(made.Folder, "người khác sửa");
                using (held ? (IDisposable)new Held(made.Folder) : new Away(made.Folder))
                {
                    Assert.Equal(RuleFolderState.Changed, Assert.Single(box.Rules.Check(made.Project.Id)).State);
                }

                Assert.Equal("người khác sửa", File.ReadAllText(made.Folder));
            }
        }

        [Fact]
        public void Save_DoesNotOverwriteAFolderCopyThatWasBeingReplaced()
        {
            using (var box = new ProjectSandbox())
            {
                var made = Make(box);
                File.WriteAllText(made.Folder, "người khác sửa");
                using (new Away(made.Folder))
                {
                    Assert.Equal(RuleFolderState.Changed, box.Rules.Save(made.Project.Id, made.Rule, "bản mới").Folder);
                }

                Assert.Equal("người khác sửa", File.ReadAllText(made.Folder));
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Document_MissingOrHeldForAMoment_IsStillRead(bool held)
        {
            using (var box = new ProjectSandbox())
            {
                string path = box.Write("ghi chú.txt", "tường 220");
                ProjectListing listing = box.Scan();
                using (held ? (IDisposable)new Held(path) : new Away(path))
                {
                    Assert.Equal("tường 220", box.Read(listing, listing.Files.Single().Number).Parts.Single());
                }
            }
        }

        [Fact]
        public void Document_ReallyGone_IsStillNotFound()
        {
            using (var box = new ProjectSandbox())
            {
                string path = box.Write("ghi chú.txt", "tường 220");
                ProjectListing listing = box.Scan();
                File.Delete(path);
                Assert.Equal(ReadReason.NotFound, box.Read(listing, listing.Files.Single().Number).Reason);
            }
        }

        /// <summary>Trên Windows file chỉ đọc làm File.Replace ném UnauthorizedAccessException; nơi khác ghi được ngay.</summary>
        [Fact]
        public void Save_WaitsWhileTheFolderCopyRefusesAccessForAMoment()
        {
            using (var box = new ProjectSandbox())
            {
                var made = Make(box);
                File.SetAttributes(made.Folder, FileAttributes.ReadOnly);
                Thread restore = Later(() =>
                {
                    foreach (string file in Directory.GetFiles(Path.GetDirectoryName(made.Folder)!, "*.md"))
                    {
                        File.SetAttributes(file, FileAttributes.Normal);
                    }
                });
                RuleSaveResult saved = box.Rules.Save(made.Project.Id, made.Rule, "bản mới");
                restore.Join();

                Assert.Equal(RuleFolderState.InSync, saved.Folder);
                Assert.Equal("bản mới", File.ReadAllText(made.Folder));
            }
        }
    }
}
