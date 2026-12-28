using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Skills.Docx;
using Xunit;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>TM2: hai việc nối TM1 (giới hạn dấu chồng khi nhập skill từ Word; mã nội dung khi giải quyết hai bản lệch).</summary>
    public sealed class ProjectTm2Tests
    {
        /// <summary>Kết quả của mã ở commit 69168e8 cho đúng tài liệu này.</summary>
        private const string Golden = "IyBW4bq9IHTGsOG7nW5nIGJhbwoKRMO5bmcgKip0xrDhu51uZyAyMjAqKiwgY2FvICozNjAwKi4KCi0gVHLhu6VjIGBBYCDEkeG6v24gYERgCi0gQ2jhu68gdMOhY2ggcuG7nWk6IOG6vyDhurcKCjEuIMSQ4buNYyBtw7QgaMOsbmgKMi4gSOG7j2kgbOG6oWkKCnwgVOG6p25nIHwgQ2FvIHwKfCAtLS0gfCAtLS0gfAp8IDEgfCAzNjAwIHwKCmBgYApjcmVhdGVfZ3JpZHMKYGBgCg==";

        [Fact]
        public void OrdinarySkill_ImportsFromWord_ExactlyAsBefore()
        {
            const string Markdown = "# Vẽ tường bao\n\nDùng **tường 220**, cao *3600*.\n\n- Trục `A` đến `D`\n- Chữ tách rời: e\u0302\u0301 a\u0306\u0323\n\n1. Đọc mô hình\n2. Hỏi lại\n\n| Tầng | Cao |\n|---|---|\n| 1 | 3600 |\n\n```\ncreate_grids\n```\n";
            Assert.Equal(Encoding.UTF8.GetString(Convert.FromBase64String(Golden)), DocxReader.Read(DocxWriter.Write(Markdown)).Markdown);
        }

        [Fact]
        public void SkillFromWord_WithThousandsOfStackedMarks_IsQuick_AndCut()
        {
            byte[] docx = DocxWriter.Write("a" + string.Concat(Enumerable.Repeat("\u0301\u0323", 100000)));
            var watch = Stopwatch.StartNew();
            string markdown = DocxReader.Read(docx).Markdown;
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), watch.Elapsed.ToString());
            Assert.True(markdown.Length < 40, markdown.Length.ToString());
        }

        [Fact]
        public void Resolve_RefusesWhenTheAddinCopyChangedSinceTheCard()
        {
            foreach (RuleSide side in new[] { RuleSide.Addin, RuleSide.Folder })
            {
                using (var box = new ProjectSandbox())
                {
                    ProjectInfo project = box.Store.Create("a", box.Folder);
                    string id = box.Rules.Create(project.Id, "Tường", "v0").Rule.Id;
                    string file = box.Write("AIchatREVIT/Tường.md", "người khác sửa");
                    RuleSyncStatus card = box.Rules.Check(project.Id).Single();
                    Assert.NotNull(card.AddinHash);

                    // Phiên Revit khác lưu sau khi thẻ hiện; file trong thư mục không đổi.
                    box.Rules.Save(project.Id, id, "vừa lưu");
                    var error = Assert.Throws<ProjectException>(() => box.Rules.Resolve(project.Id, id, side, card.FolderHash, card.AddinHash));
                    Assert.Equal(ProjectError.RuleChanged, error.Error);
                    Assert.Equal("vừa lưu", box.Rules.Read(project.Id, id).Text);
                    Assert.Equal("người khác sửa", File.ReadAllText(file));

                    // Hiện lại thẻ với bản mới nhất thì chọn được.
                    RuleSyncStatus again = box.Rules.Check(project.Id).Single();
                    Assert.Equal(RuleFolderState.InSync, box.Rules.Resolve(project.Id, id, side, again.FolderHash, again.AddinHash).Folder);
                    Assert.Equal(side == RuleSide.Addin ? "vừa lưu" : "người khác sửa", box.Rules.Read(project.Id, id).Text);
                }
            }
        }

        [Fact]
        public void Resolve_RefusesWhenTheFolderCopyChanged_AndHandlesADamagedAddinCopy()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string id = box.Rules.Create(project.Id, "Tường", "v0").Rule.Id;
                box.Write("AIchatREVIT/Tường.md", "lần một");
                RuleSyncStatus card = box.Rules.Check(project.Id).Single();
                box.Write("AIchatREVIT/Tường.md", "lần hai");
                Assert.Equal(ProjectError.RuleChanged, Assert.Throws<ProjectException>(() => box.Rules.Resolve(project.Id, id, RuleSide.Folder, card.FolderHash, card.AddinHash)).Error);
                Assert.Equal("v0", box.Rules.Read(project.Id, id).Text);

                File.Delete(box.Locations.RuleFile(project.Id, id));
                RuleSyncStatus damaged = box.Rules.Check(project.Id).Single();
                Assert.Null(damaged.AddinHash);
                box.Rules.Resolve(project.Id, id, RuleSide.Folder, damaged.FolderHash, damaged.AddinHash);
                Assert.Equal("lần hai", box.Rules.Read(project.Id, id).Text);
            }
        }
    }
}
