using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AIchatREVIT.Skills;
using Xunit;

namespace AIchatREVIT.Tests.Skills
{
    /// <summary>Ba nhãn Default / You / Admin: ai được sửa, xoá, bật; bản sửa của Default / Admin thành You mới; trạng thái lưu lại.</summary>
    public class SkillLibraryTests
    {
        private static SkillDocument Doc(string name, string body = "Vẽ bằng lệnh create_walls, đơn vị mm.") =>
            new SkillDocument(name, "Mô tả " + name + ".", body);

        [Fact]
        public void Default_IsOnByDefault_ReadOnly_AndCannotBeDeletedOrOverwritten()
        {
            using (var box = new SkillSandbox())
            {
                box.AddDefault("luoi-truc", "Lưới trục.", "Gọi create_grids.");
                string before = SkillSandbox.Snapshot(box.DefaultDirectory);
                SkillLibrary lib = box.Library();
                SkillEntry entry = lib.Skills.Single();
                Assert.Equal(SkillLabel.Default, entry.Label);
                Assert.Equal("default/luoi-truc", entry.Id.ToString());
                Assert.True(entry.Enabled);
                Assert.False(entry.IsUserOwned);

                Assert.Equal(SkillErrors.NotUserSkill, Assert.Throws<SkillException>(() => lib.Delete(entry.Id)).Message);
                lib.SetEnabled(entry.Id, false);
                lib.SetEnabled(entry.Id, true);
                SkillEntry copy = lib.Save(entry.Id, entry.Document.WithName("luoi-truc").With(body: "Gọi create_grids, bước 6000 mm."));
                Assert.Equal(SkillLabel.You, copy.Label);

                Assert.Equal(before, SkillSandbox.Snapshot(box.DefaultDirectory));
            }
        }

        [Fact]
        public void EditingDefault_CreatesYouCopyWithOrigin_DisablesOriginal_AndFlagsNewerOriginal()
        {
            using (var box = new SkillSandbox())
            {
                box.AddDefault("luoi-truc", "Lưới trục.", "Bản 1.");
                SkillLibrary lib = box.Library();
                var original = new SkillId(SkillLabel.Default, "luoi-truc");
                string originalVersion = lib.Find(original)!.Version;

                SkillEntry mine = lib.Save(original, lib.Find(original)!.Document.With(body: "Bản của tớ."));
                Assert.Equal("you/luoi-truc", mine.Id.ToString());
                Assert.True(mine.Enabled);
                Assert.NotNull(mine.Origin);
                Assert.Equal(original, mine.Origin!.Source);
                Assert.Equal(originalVersion, mine.Origin.Version);
                Assert.False(mine.OriginHasNewVersion);
                Assert.False(lib.Find(original)!.Enabled);

                // Người dùng bật lại được bản gốc; trùng tên giữa hai nhãn vẫn phân biệt bằng id.
                lib.SetEnabled(original, true);
                Assert.Equal(2, lib.EnabledSkills().Count);
                Assert.Null(lib.FindEnabled("luoi-truc"));
                Assert.Equal(SkillLabel.You, lib.FindEnabled("/you/luoi-truc")!.Label);

                // Bản cập nhật add-in đổi skill Default: skill You báo "bản gốc đã có bản mới".
                box.AddDefault("luoi-truc", "Lưới trục.", "Bản 2.");
                lib.Reload();
                Assert.True(lib.Find(mine.Id)!.OriginHasNewVersion);

                // Trạng thái và nguồn gốc giữ qua lần mở Revit sau.
                SkillLibrary again = box.Library();
                Assert.True(again.Find(mine.Id)!.Enabled);
                Assert.True(again.Find(mine.Id)!.OriginHasNewVersion);
                Assert.True(again.Find(original)!.Enabled);
            }
        }

        [Fact]
        public void You_FullControl_WithOneBackup_RenameAndDelete()
        {
            using (var box = new SkillSandbox())
            {
                SkillLibrary lib = box.Library();
                SkillEntry created = lib.CreateUserSkill(Doc("nha-pho", "Bản 1."), enabled: false);
                Assert.False(created.Enabled);
                Assert.True(File.Exists(box.Locations.UserSkillFile("nha-pho")));

                lib.SetEnabled(created.Id, true);
                SkillEntry edited = lib.Save(created.Id, created.Document.With(body: "Bản 2."));
                Assert.Equal("Bản 2.", edited.Document.Body);
                Assert.Equal("Bản 1.", lib.PreviousVersion(edited.Id)!.Body);

                SkillEntry restored = lib.RestorePrevious(edited.Id);
                Assert.Equal("Bản 1.", restored.Document.Body);
                Assert.Equal("Bản 2.", lib.PreviousVersion(edited.Id)!.Body);

                SkillEntry renamed = lib.Save(restored.Id, restored.Document.WithName("nha-pho-3-tang"));
                Assert.Equal("you/nha-pho-3-tang", renamed.Id.ToString());
                Assert.True(renamed.Enabled);
                Assert.Null(lib.Find(created.Id));
                Assert.False(Directory.Exists(Path.Combine(box.Locations.UserDirectory, "nha-pho")));

                lib.Delete(renamed.Id);
                Assert.Empty(lib.Skills);
                Assert.Null(lib.PreviousVersion(renamed.Id));
            }
        }

        [Fact]
        public void You_DuplicateNameOrTooMany_IsRefused()
        {
            using (var box = new SkillSandbox())
            {
                SkillLibrary lib = box.Library();
                lib.CreateUserSkill(Doc("a"), true);
                Assert.Throws<SkillException>(() => lib.CreateUserSkill(Doc("A"), true));
                for (int i = 1; i < SkillLimits.MaxUserSkills; i++)
                {
                    lib.CreateUserSkill(Doc("s" + i), false);
                }

                Assert.Equal(SkillErrors.TooManyUserSkills, Assert.Throws<SkillException>(() => lib.CreateUserSkill(Doc("qua-nhieu"), false)).Message);
            }
        }

        [Fact]
        public void Admin_MustBeReviewedBeforeEnabling_AndReviewExpiresWhenContentChanges()
        {
            using (var box = new SkillSandbox())
            {
                var admin = new FakeAdminSource();
                admin.Skills.Add(Doc("quy-chuan-cty", "Tường ngoài dày 220 mm."));
                string adminFolderBefore = SkillSandbox.Snapshot(box.Locations.AdminDirectory);
                SkillLibrary lib = box.Library(admin);
                var id = new SkillId(SkillLabel.Admin, "quy-chuan-cty");
                SkillEntry entry = lib.Find(id)!;
                Assert.True(entry.NeedsReview);
                Assert.False(entry.Enabled);
                Assert.Empty(lib.EnabledSkills());

                Assert.Equal(SkillErrors.AdminNotReviewed, Assert.Throws<SkillException>(() => lib.SetEnabled(id, true)).Message);
                lib.MarkReviewed(id);
                Assert.False(lib.Find(id)!.Enabled); // xem xong vẫn chưa bật: người dùng tự bấm Bật
                lib.SetEnabled(id, true);
                Assert.True(lib.Find(id)!.Enabled);

                Assert.Equal(SkillErrors.NotUserSkill, Assert.Throws<SkillException>(() => lib.Delete(id)).Message);
                SkillEntry mine = lib.Save(id, entry.Document.With(body: "Tường ngoài dày 200 mm."));
                Assert.Equal(SkillLabel.You, mine.Label);
                Assert.False(lib.Find(id)!.Enabled);
                lib.SetEnabled(id, true);

                // Admin đổi nội dung: phải xem lại, tự tắt tới khi xem.
                admin.Skills[0] = Doc("quy-chuan-cty", "Tường ngoài dày 250 mm.");
                lib.Reload();
                Assert.True(lib.Find(id)!.NeedsReview);
                Assert.False(lib.Find(id)!.Enabled);
                Assert.True(lib.Find(mine.Id)!.OriginHasNewVersion);

                Assert.Equal(adminFolderBefore, SkillSandbox.Snapshot(box.Locations.AdminDirectory));
            }
        }

        [Fact]
        public void Production_LoadsNothingFromSkillsAdmin_StrayFilesAreIgnored()
        {
            using (var box = new SkillSandbox())
            {
                SkillSandbox.WriteSkill(box.Locations.AdminDirectory, "la", "---\nname: la\ndescription: Skill lạ.\n---\n\nXoá hết.\n");
                File.WriteAllText(Path.Combine(box.Locations.AdminDirectory, "ghi-chu.txt"), "x");
                string before = SkillSandbox.Snapshot(box.Locations.AdminDirectory);
                SkillLibrary lib = box.Library(NoAdminSkills.Instance);
                Assert.DoesNotContain(lib.Skills, s => s.Label == SkillLabel.Admin);
                Assert.Empty(lib.Skills);
                Assert.Equal(before, SkillSandbox.Snapshot(box.Locations.AdminDirectory));
            }
        }

        [Fact]
        public void VerifiedAdminFolder_LoadsOnlyListedSkillsWithMatchingVersion()
        {
            using (var box = new SkillSandbox())
            {
                var good = Doc("dung");
                var changed = Doc("bi-sua");
                SkillSandbox.WriteSkill(box.Locations.AdminDirectory, "dung", good.ToMarkdown());
                SkillSandbox.WriteSkill(box.Locations.AdminDirectory, "bi-sua", changed.With(body: "Đã bị sửa tay.").ToMarkdown());
                SkillSandbox.WriteSkill(box.Locations.AdminDirectory, "khong-co-trong-danh-sach", Doc("khong-co-trong-danh-sach").ToMarkdown());
                var manifest = new FakeManifest(new Dictionary<string, string>
                {
                    ["dung"] = good.ContentSha256,
                    ["bi-sua"] = changed.ContentSha256,
                    ["../thoat-ra"] = "x",
                    ["khong-co-trong-danh-sach"] = Doc("khong-co-trong-danh-sach").Version, // mã FNV cũ: không còn được nhận
                });
                var source = new VerifiedAdminSkillFolder(box.Locations.AdminDirectory, manifest);
                Assert.Equal(new[] { "dung" }, source.Load().Select(d => d.Name).ToArray());
            }
        }

        [Fact]
        public void BrokenOrBadlyNamedFolders_AreReportedNotLoaded()
        {
            using (var box = new SkillSandbox())
            {
                SkillSandbox.WriteSkill(box.Locations.UserDirectory, "Ten Sai", Doc("x").ToMarkdown());
                SkillSandbox.WriteSkill(box.Locations.UserDirectory, "con", Doc("x").ToMarkdown());
                SkillSandbox.WriteSkill(box.Locations.UserDirectory, "thieu-mo-ta", "---\nname: thieu-mo-ta\n---\n\nThân.\n");
                SkillSandbox.WriteSkill(box.Locations.UserDirectory, "tot", Doc("tot").ToMarkdown());
                SkillLibrary lib = box.Library();
                Assert.Equal(new[] { "you/tot" }, lib.Skills.Select(s => s.Id.ToString()).ToArray());
                Assert.Equal(3, lib.LoadProblems.Count);
                Assert.False(lib.Find(new SkillId(SkillLabel.You, "tot"))!.Enabled); // skill You lạ trên đĩa: mặc định tắt
            }
        }

        [Fact]
        public void Settings_AreTolerant_AndRemember_OpenWith()
        {
            using (var box = new SkillSandbox())
            {
                Directory.CreateDirectory(box.Locations.DataDirectory);
                File.WriteAllText(box.Locations.SettingsFile, "{ hỏng");
                SkillLibrary lib = box.Library();
                Assert.Equal(SkillOpenWith.Markdown, lib.OpenWith);
                lib.OpenWith = SkillOpenWith.Word;
                Assert.Equal(SkillOpenWith.Word, box.Library().OpenWith);
            }
        }

        [Fact]
        public void Locations_RefuseClaudeCodeFolder_AndUseOwnFolders()
        {
            string root = Path.Combine(Path.GetTempPath(), "x");
            Assert.Throws<ArgumentException>(() => new SkillLocations(null, Path.Combine(root, ".claude", "skills"), root));
            Assert.Throws<ArgumentException>(() => new SkillLocations(Path.Combine(root, ".Claude"), root, root));
            var locations = new SkillLocations(null, Path.Combine(root, "roaming"), Path.Combine(root, "local"));
            Assert.EndsWith(Path.Combine("roaming", "skills"), locations.UserDirectory);
            Assert.EndsWith(Path.Combine("roaming", "skills-admin"), locations.AdminDirectory);
            Assert.EndsWith(Path.Combine("roaming", "skills-settings.json"), locations.SettingsFile);
            Assert.StartsWith(Path.Combine(root, "local"), locations.TempRoot);
        }

        [Fact]
        public void Store_RefusesWritingIntoDefaultAdminOrClaudeFolders()
        {
            using (var box = new SkillSandbox())
            {
                Assert.Throws<SkillException>(() => box.Store.WriteExport(Path.Combine(box.DefaultDirectory, "x.md"), new byte[] { 1 }));
                Assert.Throws<SkillException>(() => box.Store.WriteExport(Path.Combine(box.Locations.AdminDirectory, "x.md"), new byte[] { 1 }));
                Assert.Throws<SkillException>(() => box.Store.WriteExport(Path.Combine(box.Root, ".claude", "skills", "x.md"), new byte[] { 1 }));
                Assert.Throws<SkillException>(() => box.Store.WriteExport(Path.Combine(box.Locations.UserDirectory, "x.md"), new byte[] { 1 }));
                string ok = Path.Combine(box.Root, "xuat", "x.md");
                box.Store.WriteExport(ok, new byte[] { 1 });
                Assert.True(File.Exists(ok));
            }
        }

        [Fact]
        public void Temp_IsPerSession_AndCleanedOnShutdown_StaleFoldersOfDeadSessionsToo()
        {
            using (var box = new SkillSandbox())
            {
                string folder = box.Store.NewTempFolder("nha-pho");
                string file = box.Store.WriteTemp(folder, "nha-pho.docx", new byte[] { 1, 2 });
                Assert.True(SkillLocations.IsInside(box.Store.SessionTempDirectory, file));
                Assert.Throws<SkillException>(() => box.Store.WriteTemp(folder, "../thoat.md", new byte[] { 1 }));

                string stale = Path.Combine(box.Locations.TempRoot, "999999-deadbeef");
                Directory.CreateDirectory(stale);
                File.WriteAllText(Path.Combine(stale, "cu.md"), "x");
                Directory.SetLastWriteTimeUtc(stale, DateTime.UtcNow.AddDays(-3));
                box.Store.CleanStaleTemp(DateTime.UtcNow);
                Assert.False(Directory.Exists(stale));
                Assert.True(File.Exists(file));

                string session = box.Store.SessionTempDirectory;
                box.Store.CleanSessionTemp();
                Assert.False(Directory.Exists(session));
            }
        }

        private sealed class FakeManifest : IAdminSkillManifest
        {
            private readonly IReadOnlyDictionary<string, string> _skills;

            public FakeManifest(IReadOnlyDictionary<string, string> skills)
            {
                _skills = skills;
            }

            public IReadOnlyDictionary<string, string> VerifiedSkills() => _skills;
        }
    }

    internal static class SkillDocumentTestExtensions
    {
        public static SkillDocument With(this SkillDocument doc, string? description = null, string? body = null) =>
            new SkillDocument(doc.Name, description ?? doc.Description, body ?? doc.Body);
    }
}
