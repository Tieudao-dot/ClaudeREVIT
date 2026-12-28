using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Skills.Docx;
using Xunit;
using static AIchatREVIT.Tests.Projects.ProjectSandbox;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>12 điểm chủ dự án chốt sau TM1 (mục 12 của kế hoạch).</summary>
    public sealed class ProjectDecisionTests
    {
        private static ProjectError Error(Action action) => Assert.Throws<ProjectException>(action).Error;

        private static CloudFolders OneDrive(string? root, string variable = "OneDrive") =>
            new CloudFolders(name => name == variable ? root : null, _ => false);

        private static string Mirror(ProjectSandbox box, string name) => Path.Combine(box.Folder, "AIchatREVIT", name + ".md");

        [Theory]
        [InlineData("OneDrive")]
        [InlineData("OneDriveCommercial")]
        [InlineData("OneDriveConsumer")]
        public void OneDrive_ByEnvironmentVariable_IsRefusedEverywhere(string variable)
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("a.txt", "x");
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string rule = box.Rules.Create(project.Id, "R", "v1").Rule.Id;
                ProjectListing listed = box.Scan();

                // Thư mục thành ổ đồng bộ sau khi đã tạo dự án: mọi việc sau đó đều từ chối.
                CloudFolders cloud = OneDrive(box.Root.ToUpperInvariant() == box.Root ? box.Root : box.Root + Path.DirectorySeparatorChar, variable);
                var store = new ProjectStore(box.Locations, Wait, cloud);
                var rules = new ProjectRuleStore(store);

                Assert.Equal(ProjectError.FolderIsCloudSynced, Error(() => store.Create("b", box.Outside)));
                Assert.Equal(ProjectError.FolderIsCloudSynced, store.CheckFolder(box.Folder));
                Assert.Equal(ScanStatus.CloudSynced, ProjectScanner.Scan(box.Folder, false, Wait, CancellationToken.None, cloud).Status);
                Assert.Equal(ReadReason.CloudSynced, new ProjectDocumentReader(cloud: cloud).Read(listed, 1, Wait, CancellationToken.None).Reason);
                Assert.Equal(RuleFolderState.CloudSynced, rules.Save(project.Id, rule, "v2").Folder);
                Assert.Equal("v1", File.ReadAllText(Mirror(box, "R")));
                Assert.Equal(RuleFolderState.CloudSynced, Assert.Single(rules.Check(project.Id)).State);
                Assert.Equal(RuleFolderState.CloudSynced, rules.FindImportable(project.Id).Problem);
            }
        }

        [Fact]
        public void OneDrive_DoesNotCatchSiblingsWithTheSameStart_AndMarksAreRecognised()
        {
            using (var box = new ProjectSandbox())
            {
                var store = new ProjectStore(box.Locations, Wait, OneDrive(box.Folder.Substring(0, box.Folder.Length - 1)));
                store.Create("a", box.Folder);

                Assert.True(CloudFolders.IsCloudMark((FileAttributes)0x400000, 0));
                Assert.True(CloudFolders.IsCloudMark((FileAttributes)0x40000, 0));
                Assert.True(CloudFolders.IsCloudMark((FileAttributes)0x80000, 0));
                Assert.True(CloudFolders.IsCloudMark((FileAttributes)0x100000, 0));
                Assert.True(CloudFolders.IsCloudMark(FileAttributes.ReparsePoint, 0x9000001A));
                Assert.True(CloudFolders.IsCloudMark(FileAttributes.ReparsePoint, 0x9000F01A));
                Assert.True(CloudFolders.IsCloudMark(FileAttributes.ReparsePoint, 0x80000021));
                Assert.False(CloudFolders.IsCloudMark(FileAttributes.ReparsePoint, 0xA0000003)); // junction
                Assert.False(CloudFolders.IsCloudMark(FileAttributes.ReparsePoint, 0xA000000C)); // symlink
                Assert.False(CloudFolders.IsCloudMark(FileAttributes.Offline | FileAttributes.Directory, 0));
            }
        }

        [Fact]
        public void CloudMarkedEntries_AreSkipped_AndMarkedParentRefusesTheFolder()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("thuong.txt", "x");
                box.Write("may.txt", "x");
                box.Write("may-thu-muc/b.txt", "x");
                var cloud = new CloudFolders(_ => null, entry => entry.Name.StartsWith("may", StringComparison.Ordinal));

                ProjectListing listing = ProjectScanner.Scan(box.Folder, false, Wait, CancellationToken.None, cloud);
                Assert.Equal("thuong.txt", Assert.Single(listing.Files).DisplayPath);
                Assert.False(listing.Complete);
                Assert.Equal(2, listing.Skipped.Count(s => s.Reason == SkipReason.CloudSynced));

                var parentMarked = new CloudFolders(_ => null, entry => entry.FullName == box.Root);
                Assert.Equal(ScanStatus.CloudSynced, ProjectScanner.Scan(box.Folder, false, Wait, CancellationToken.None, parentMarked).Status);
            }
        }

        [Fact]
        public void ListTimeout_IsSixtySeconds_AndScanUsesItByDefault()
        {
            Assert.Equal(TimeSpan.FromSeconds(60), ProjectLimits.ListTimeout);
            using (var box = new ProjectSandbox())
            {
                box.Write("a.txt", "x");
                Assert.Single(ProjectScanner.Scan(box.Folder, false, CancellationToken.None).Files);
            }
        }

        [Fact]
        public void SuspectText_IsNotReturned_ForAnyFileKind()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("a.txt", "Céng hßa");
                box.Write("b.csv", "Céng,hßa");
                box.WriteBytes("c.docx", Docx(Paragraph("thân"), ("header", "header1.xml", Paragraph("Céng hßa"))));
                box.WriteBytes("d.xlsx", Xlsx(("S", "<row r=\"1\">" + Cell("A1", "Céng hßa") + "</row>")));
                box.Write("e.pdf", "%PDF");
                box.Write("f.txt", "Cộng hoà");
                var reader = new ProjectDocumentReader(new FakePdf(), new FakeDetector());
                ProjectListing listing = ProjectScanner.Scan(box.Folder, true, Wait, CancellationToken.None);
                foreach (ProjectFile file in listing.Files)
                {
                    DocumentContent content = reader.Read(listing, file.Number, Wait, CancellationToken.None);
                    Assert.Equal(file.DisplayPath == "f.txt" ? ReadReason.None : ReadReason.SuspectFont, content.Reason);
                    Assert.Equal(file.DisplayPath == "f.txt" ? 1 : 0, content.Parts.Count);
                }
            }
        }

        [Fact]
        public void StaleCopy_IsRewrittenOnCheck_ButNotWhenSomeoneEditedIt()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string id = box.Rules.Create(project.Id, "R", "v1").Rule.Id;
                Directory.Move(box.Folder, box.Folder + "-mat");
                box.Rules.Save(project.Id, id, "v2");
                Directory.Move(box.Folder + "-mat", box.Folder);
                File.WriteAllText(Mirror(box, "R"), "người khác sửa");

                RuleSyncStatus status = Assert.Single(box.Rules.Check(project.Id));
                Assert.Equal(RuleFolderState.Changed, status.State);
                Assert.False(status.Updated);
                Assert.Equal("người khác sửa", File.ReadAllText(Mirror(box, "R")));
            }
        }

        [Fact]
        public void Delete_RemovesAddinCopyOnly_FreesASlot_AndLeftoverIsNeverReportedOrImportedByItself()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                var ids = new List<string>();
                for (int i = 0; i < ProjectLimits.MaxRuleFiles; i++)
                {
                    ids.Add(box.Rules.Create(project.Id, "R" + i, "v" + i).Rule.Id);
                }

                box.Rules.Save(project.Id, ids[0], "v0 mới");
                box.Rules.Delete(project.Id, ids[0]);

                Assert.Equal("v0 mới", File.ReadAllText(Mirror(box, "R0")));
                Assert.Empty(Directory.GetFiles(box.Locations.RulesDirectory(project.Id), ids[0] + "*"));
                Assert.Equal(9, box.Rules.Check(project.Id).Count);
                Assert.All(box.Rules.Check(project.Id), s => Assert.Equal(RuleFolderState.InSync, s.State));
                Assert.Equal(9, box.Store.Get(project.Id).Rules.Count);
                Assert.Equal(ProjectError.RuleNotFound, Error(() => box.Rules.Delete(project.Id, ids[0])));
                box.Rules.Create(project.Id, "Mới", "x");
                Assert.Equal(10, box.Store.Get(project.Id).Rules.Count);
            }
        }

        [Fact]
        public void SameFolder_IsRefusedWithTheHoldingProject_DuplicateNamesAndNestingAllowed()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo first = box.Store.Create("a", box.Folder);
                foreach (string same in new[] { box.Folder + Path.DirectorySeparatorChar, box.Folder })
                {
                    ProjectException error = Assert.Throws<ProjectException>(() => box.Store.Create("b", same));
                    Assert.Equal(ProjectError.FolderInUse, error.Error);
                    Assert.Equal(first.Id, error.ProjectId);
                }

                // Khác kiểu chữ: hệ thống Windows coi là một thư mục; Linux thì thư mục thứ hai phải có thật mới tới được bước này.
                string upper = Path.Combine(box.Root, "DU-AN");
                Directory.CreateDirectory(upper);
                Assert.Equal(ProjectError.FolderInUse, Error(() => box.Store.Create("c", upper)));

                box.Store.Create("a", box.Outside);
                string child = Path.Combine(box.Folder, "con");
                Directory.CreateDirectory(child);
                box.Store.Create("con", child);
                box.Store.Create("cha", box.Root);
                Assert.Equal(4, box.Store.Load().Count);
            }
        }

        [Fact]
        public void Import_ListsWithPreview_ImportsOnlyChosen_AndLeavesFilesAlone()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("AIchatREVIT/A.md", "một\r\nhai");
                box.Write("AIchatREVIT/B.md", "b");
                box.Write("AIchatREVIT/Dài.md", new string('x', 40001));
                box.WriteBytes("AIchatREVIT/Mã.md", new byte[] { 0x54, 0xF5 });
                box.Write("AIchatREVIT/ghi-chu.txt", "không phải quy tắc");
                box.WriteBytes("ngoai.md", Encoding.UTF8.GetBytes("bí mật"), box.Outside);
                bool linked = TryLinkFile(Path.Combine(box.Folder, "AIchatREVIT", "Lối.md"), Path.Combine(box.Outside, "ngoai.md"));

                ProjectInfo project = box.Store.Create("a", box.Folder);
                Assert.Empty(box.Store.Get(project.Id).Rules);

                ImportListing found = box.Rules.FindImportable(project.Id);
                Assert.Null(found.Problem);
                Assert.Equal(new[] { "A", "B", "Dài", "Mã" }, found.Candidates.Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal));
                Assert.DoesNotContain(found.Candidates, c => c.Text == "bí mật");
                ImportCandidate a = found.Candidates.Single(c => c.Name == "A");
                Assert.Equal("một\nhai", a.Text);
                ImportCandidate tooLong = found.Candidates.Single(c => c.Name == "Dài");
                Assert.Equal(ProjectError.RuleTooLong, tooLong.Problem);
                Assert.Equal(ProjectError.RuleDamaged, found.Candidates.Single(c => c.Name == "Mã").Problem);
                Assert.Equal(ProjectError.RuleTooLong, Error(() => box.Rules.Import(project.Id, new[] { a, tooLong })));
                Assert.Empty(box.Store.Get(project.Id).Rules);

                RuleInfo rule = Assert.Single(box.Rules.Import(project.Id, new[] { a }));
                Assert.Equal("một\nhai", box.Rules.Read(project.Id, rule.Id).Text);
                Assert.Equal("một\r\nhai", File.ReadAllText(Mirror(box, "A")));
                Assert.Equal(RuleFolderState.InSync, Assert.Single(box.Rules.Check(project.Id)).State);
                Assert.DoesNotContain(box.Rules.FindImportable(project.Id).Candidates, c => c.Name == "A");

                ImportCandidate b = box.Rules.FindImportable(project.Id).Candidates.Single(c => c.Name == "B");
                File.WriteAllText(Mirror(box, "B"), "đổi sau khi xem");
                Assert.Equal(ProjectError.RuleChanged, Error(() => box.Rules.Import(project.Id, new[] { b })));
                Assert.True(linked || Path.DirectorySeparatorChar == '\\');
            }
        }

        [Fact]
        public void Import_RespectsTenFiles_AndRefusesLinkedSubFolder()
        {
            using (var box = new ProjectSandbox())
            {
                for (int i = 0; i < 11; i++)
                {
                    box.Write("AIchatREVIT/R" + i + ".md", "v");
                }

                ProjectInfo project = box.Store.Create("a", box.Folder);
                IReadOnlyList<ImportCandidate> all = box.Rules.FindImportable(project.Id).Candidates;
                Assert.Equal(ProjectError.TooManyRules, Error(() => box.Rules.Import(project.Id, all)));
                Assert.Empty(box.Store.Get(project.Id).Rules);
                Assert.Equal(10, box.Rules.Import(project.Id, all.Take(10).ToList()).Count);

                ProjectInfo other = box.Store.Create("b", box.NewFolder("b"));
                LinkDirectory(Path.Combine(other.Folder, "AIchatREVIT"), Path.Combine(box.Folder, "AIchatREVIT"));
                ImportListing linked = box.Rules.FindImportable(other.Id);
                Assert.Equal(RuleFolderState.Unsafe, linked.Problem);
                Assert.Empty(linked.Candidates);
            }
        }

        [Fact]
        public void DamagedList_CanRestorePrevious_KeepingTheBadFile()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo a = box.Store.Create("a", box.Folder);
                string keep = box.Rules.Create(a.Id, "Giữ", "1").Rule.Id;
                string gone = box.Rules.Create(a.Id, "Xoá", "2").Rule.Id;
                Assert.False(box.Store.CanRestorePrevious());
                Assert.Equal(ProjectError.NothingToRestore, Error(() => box.Store.RestorePrevious()));
                box.Rules.Delete(a.Id, gone); // bản liền trước vẫn còn nhắc quy tắc này

                File.WriteAllText(box.Locations.IndexFile, "hỏng");
                Assert.Equal(ProjectError.StoreDamaged, Error(() => box.Store.Create("b", box.Outside)));
                Assert.True(box.Store.CanRestorePrevious());

                ProjectInfo restored = Assert.Single(box.Store.RestorePrevious());
                Assert.Equal(keep, Assert.Single(restored.Rules).Id);
                string bad = Assert.Single(Directory.GetFiles(box.Locations.Directory, "projects.json.hong-*"));
                Assert.Equal("hỏng", File.ReadAllText(bad));
                box.Store.Create("b", box.Outside);
                Assert.Equal(2, box.Store.Load().Count);

                // Bản liền trước cũng hỏng: không làm gì.
                File.WriteAllText(box.Locations.IndexFile, "x");
                File.WriteAllText(box.Locations.IndexFile + ".bak", "y");
                Assert.False(box.Store.CanRestorePrevious());
                Assert.Equal(ProjectError.NothingToRestore, Error(() => box.Store.RestorePrevious()));
                Assert.Equal("x", File.ReadAllText(box.Locations.IndexFile));
            }
        }

        [Fact]
        public void DamagedList_NeverReplacesTheGoodBackup()
        {
            using (var box = new ProjectSandbox())
            {
                box.Store.Create("a", box.Folder);
                box.Store.Create("b", box.Outside);
                byte[] good = File.ReadAllBytes(box.Locations.IndexFile + ".bak");
                File.WriteAllText(box.Locations.IndexFile, "hỏng");
                Assert.Equal(ProjectError.StoreDamaged, Error(() => box.Store.Create("c", box.NewFolder("c"))));
                Assert.Equal(good, File.ReadAllBytes(box.Locations.IndexFile + ".bak"));
            }
        }

        [Fact]
        public void Docx_ReadsHeadersFootersAndNotes_Once_WithoutChangingSkillImport()
        {
            using (var box = new ProjectSandbox())
            {
                byte[] bytes = Docx(
                    "<w:p><w:r><w:t>thân bài</w:t></w:r><w:r><w:footnoteReference w:id=\"1\"/></w:r></w:p>",
                    ("header", "header1.xml", Paragraph("Chủ đầu tư X")),
                    ("header", "header2.xml", Paragraph("Chủ đầu tư X")),
                    ("footer", "footer1.xml", Paragraph("Bản vẽ số 7")),
                    ("footnotes", "footnotes.xml", "<w:footnote w:type=\"separator\" w:id=\"0\">" + Paragraph("kẻ") + "</w:footnote><w:footnote w:id=\"1\">" + Paragraph("ghi chú dưới") + "</w:footnote>"),
                    ("endnotes", "endnotes.xml", "<w:endnote w:id=\"1\">" + Paragraph("ghi chú cuối") + "</w:endnote>"));

                DocumentContent content = box.ReadFile("a.docx", bytes);

                Assert.Equal(ReadStatus.Full, content.Status);
                Assert.Equal(new[] { DocxPartKind.Header, DocxPartKind.Footer, DocxPartKind.Footnotes, DocxPartKind.Endnotes }, content.ExtraParts);
                string text = string.Concat(content.Parts);
                Assert.Equal(2, text.Split(new[] { "Chủ đầu tư X" }, StringSplitOptions.None).Length);
                Assert.DoesNotContain("kẻ", text);
                int last = -1;
                foreach (string expected in new[] { "thân bài", "## Đầu trang", "Chủ đầu tư X", "## Chân trang", "Bản vẽ số 7", "## Chú thích cuối trang", "ghi chú dưới", "## Chú thích cuối tài liệu", "ghi chú cuối" })
                {
                    int at = text.IndexOf(expected, StringComparison.Ordinal);
                    Assert.True(at > last, expected);
                    last = at;
                }

                DocxReadResult skill = DocxReader.Read(bytes);
                Assert.DoesNotContain("Chủ đầu tư", skill.Markdown);
                Assert.Empty(skill.Extras);
                Assert.Single(skill.Warnings); // vẫn báo phần không được giữ (chú thích)
            }
        }

        [Fact]
        public void Docx_CommentsTextBoxesAndMissingNotes_StayPartial_HeaderOnlyIsRead()
        {
            using (var box = new ProjectSandbox())
            {
                DocumentContent comment = box.ReadFile("c.docx", Docx(Paragraph("x") + "<w:p><w:r><w:commentReference w:id=\"0\"/></w:r></w:p>"));
                Assert.Equal(ReadStatus.Partial, comment.Status);
                DocumentContent missing = box.ReadFile("m.docx", Docx(Paragraph("x") + "<w:p><w:r><w:footnoteReference w:id=\"1\"/></w:r></w:p>"));
                Assert.Equal(ReadStatus.Partial, missing.Status);
                DocumentContent textBox = box.ReadFile("t.docx", Docx(Paragraph("x"), ("header", "header1.xml", "<w:p><w:r><w:pict/></w:r></w:p>")));
                Assert.Equal(ReadStatus.Partial, textBox.Status);
                DocumentContent only = box.ReadFile("h.docx", Docx("<w:p/>", ("header", "header1.xml", Paragraph("chỉ đầu trang"))));
                Assert.Equal(ReadStatus.Full, only.Status);
                Assert.Contains("chỉ đầu trang", only.Parts.Single());
            }
        }

        [Fact]
        public void Xlsx_HiddenSheet_IsReadAndNamed()
        {
            using (var box = new ProjectSandbox())
            {
                byte[] book = Xlsx(("Hiện", "<row r=\"1\">" + Cell("A1", "a") + "</row>"), ("Kín", "<row r=\"1\">" + Cell("A1", "b") + "</row>"));
                using (var memory = new MemoryStream())
                {
                    memory.Write(book, 0, book.Length);
                    using (var zip = new System.IO.Compression.ZipArchive(memory, System.IO.Compression.ZipArchiveMode.Update, true))
                    {
                        System.IO.Compression.ZipArchiveEntry entry = zip.GetEntry("xl/workbook.xml")!;
                        string xml;
                        using (var reader = new StreamReader(entry.Open()))
                        {
                            xml = reader.ReadToEnd().Replace("name=\"Kín\"", "name=\"Kín\" state=\"hidden\"");
                        }

                        entry.Delete();
                        using (var writer = new StreamWriter(zip.CreateEntry("xl/workbook.xml").Open(), new UTF8Encoding(false)))
                        {
                            writer.Write(xml);
                        }
                    }

                    book = memory.ToArray();
                }

                DocumentContent content = box.ReadFile("h.xlsx", book);
                Assert.Equal(ReadStatus.Full, content.Status);
                Assert.Equal(new[] { "Kín" }, content.HiddenSheets);
                Assert.Contains("## Kín (trang ẩn)\n1: b |", content.Parts.Single());
                Assert.Contains("## Hiện\n", content.Parts.Single());
            }
        }

        [Fact]
        public void SaveAs_BindsTheNewFileToTheSameProject()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo a = box.Store.Create("a", box.Folder);
                ProjectInfo b = box.Store.Create("b", box.Outside);
                var old = Identity(@"C:\a.rvt");
                var copy = Identity(@"C:\a-moi.rvt");
                Assert.Equal(ProjectError.ProjectNotFound, Error(() => box.Store.BindSaveAs(old, copy)));
                box.Store.BindFile(a.Id, old);
                Assert.Equal(a.Id, box.Store.BindSaveAs(old, copy).Id);
                Assert.Equal(a.Id, box.Store.FindByFile(old)!.Id);
                Assert.Equal(a.Id, box.Store.FindByFile(copy)!.Id);
                var taken = Identity(@"C:\b.rvt");
                box.Store.BindFile(b.Id, taken);
                Assert.Equal(ProjectError.FileAlreadyBound, Error(() => box.Store.BindSaveAs(old, taken)));
                Assert.Equal(ProjectError.FileNotSaved, Error(() => box.Store.BindSaveAs(old, Identity(null))));
            }
        }

        [Fact]
        public void DefaultTimeoutForReadingAndSaving_IsSixtySeconds()
        {
            Assert.Equal(TimeSpan.FromSeconds(60), ProjectLimits.FileTimeout);
            using (var box = new ProjectSandbox())
            {
                box.Write("a.txt", "x");
                Assert.Equal("x", new ProjectDocumentReader().Read(box.Scan(), 1, CancellationToken.None).Parts.Single());
                var store = new ProjectStore(box.Locations);
                Assert.Equal(ProjectLimits.FileTimeout, store.FolderTimeout);
                ProjectInfo project = store.Create("a", box.Folder);
                Assert.Equal(RuleFolderState.InSync, new ProjectRuleStore(store).Create(project.Id, "R", "v").Folder);
            }
        }

        [Fact]
        public void NeverWrittenCopy_IsWrittenByTheNextCheck_ButADeletedOneIsNot()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                Directory.Move(box.Folder, box.Folder + "-mat");
                string id = box.Rules.Create(project.Id, "R", "v1").Rule.Id;
                Assert.False(Assert.Single(box.Rules.Check(project.Id)).Updated);
                Directory.Move(box.Folder + "-mat", box.Folder);

                RuleSyncStatus status = Assert.Single(box.Rules.Check(project.Id));
                Assert.True(status.Updated);
                Assert.Equal(RuleFolderState.InSync, status.State);
                Assert.Equal("v1", File.ReadAllText(Mirror(box, "R")));

                // Đã ghi được mà nay mất file: có thể khách cố ý xoá, không tự ghi; lần lưu sau mới ghi.
                File.Delete(Mirror(box, "R"));
                status = Assert.Single(box.Rules.Check(project.Id));
                Assert.Equal(RuleFolderState.Missing, status.State);
                Assert.False(status.Updated);
                Assert.False(File.Exists(Mirror(box, "R")));
                box.Rules.Save(project.Id, id, "v2");
                Assert.Equal("v2", File.ReadAllText(Mirror(box, "R")));
            }
        }

        [Fact]
        public void NeverWrittenCopy_NeverOverwritesAFileWithTheSameName_IncludingAfterDelete()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string old = box.Rules.Create(project.Id, "Tường", "cũ").Rule.Id;
                box.Rules.Delete(project.Id, old);
                Assert.Equal(RuleFolderState.Changed, box.Rules.Create(project.Id, "Tường", "mới").Folder);

                RuleSyncStatus status = Assert.Single(box.Rules.Check(project.Id));
                Assert.Equal(RuleFolderState.Changed, status.State);
                Assert.False(status.Updated);
                Assert.Equal("cũ", status.FolderText);
                Assert.Equal("cũ", File.ReadAllText(Mirror(box, "Tường")));
            }
        }

        [Fact]
        public void WindowsSyncRoots_AreRefusedLikeOneDrive_AndARegistryFailureBreaksNothing()
        {
            using (var box = new ProjectSandbox())
            {
                string synced = Path.Combine(box.Folder, "Cong ty - Ho so");
                Directory.CreateDirectory(synced);
                box.Write("thuong.txt", "x");
                box.Write("Cong ty - Ho so/b.txt", "x");
                var cloud = new CloudFolders(_ => null, _ => false, () => new[] { synced + Path.DirectorySeparatorChar, "", "tuong-doi" });
                var store = new ProjectStore(box.Locations, Wait, cloud);

                Assert.Equal(ProjectError.FolderIsCloudSynced, Error(() => store.Create("b", synced)));
                Assert.Equal(ScanStatus.CloudSynced, ProjectScanner.Scan(synced, false, Wait, CancellationToken.None, cloud).Status);
                ProjectListing parent = ProjectScanner.Scan(box.Folder, false, Wait, CancellationToken.None, cloud);
                Assert.Equal("thuong.txt", Assert.Single(parent.Files).DisplayPath);
                Assert.Equal(SkipReason.CloudSynced, Assert.Single(parent.Skipped).Reason);

                var broken = new CloudFolders(_ => null, _ => false, () => throw new InvalidOperationException("registry"));
                new ProjectStore(box.Locations, Wait, broken).Create("ok", box.Folder);
                Assert.Equal(2, ProjectScanner.Scan(box.Folder, false, Wait, CancellationToken.None, broken).Files.Count);

                // Bộ đọc registry nằm ở project WPF (test trên Linux không nạp được): kiểm là add-in có cắm và chỉ đọc.
                Assert.Contains("CloudFolders.SystemSyncRoots = AIchatREVIT.Chat.Projects.WindowsSyncRoots.Read;", File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "App.cs")));
                string source = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Projects", "WindowsSyncRoots.cs"));
                foreach (string writer in new[] { "SetValue", "CreateSubKey", "DeleteValue", "DeleteSubKey", "writable: true", ", true)" })
                {
                    Assert.DoesNotContain(writer, source);
                }
            }
        }

        private sealed class FakeDetector : ISuspectTextDetector
        {
            public bool IsSuspect(string text, CancellationToken token) => text.Contains("hßa");
        }

        private sealed class FakePdf : IPdfTextReader
        {
            public DocumentContent Read(byte[] content, CancellationToken token) => DocumentContent.FromText("Céng hßa", ReadNotes.CheckOriginal);
        }
    }
}
