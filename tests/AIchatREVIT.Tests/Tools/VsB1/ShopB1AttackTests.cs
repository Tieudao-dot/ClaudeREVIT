using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Projects;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.VsB1
{
    /// <summary>Test độc lập B1: không mất dữ liệu sổ, đổi dự án lúc thẻ mở, file đã xuất, tự kiểm trên tờ sạch và tờ chưa kiểm được.</summary>
    public sealed class ShopB1AttackTests
    {
        private static void Add(ShopStore store, string id, string number) => store.Book(id).Update(d => d.Sheets.Add(new ShopRow { Number = number, Name = "n" }));

        private static string[] Numbers(ShopStore store, string id) => store.Book(id).Read().Sheets.Select(r => r.Number).ToArray();

        [Fact]
        public void DamagedAgainAndAgain_NeverSticks_AndNeverOverwritesAKeptCopy()
        {
            using (var box = new ProjectSandbox())
            {
                string id = box.Store.Create("A", box.Folder).Id;
                var store = new ShopStore(box.Locations);
                string main = store.FileOf(id);
                Add(store, id, "1");
                Add(store, id, "2");

                string[] bad = { "{hỏng một", "{\"version\":1,\"sheets\":[{\"number\":\"9\"}]}", "rác", "{hỏng một" };
                for (int i = 0; i < bad.Length; i++)
                {
                    File.WriteAllText(main, bad[i]);
                    Add(store, id, "x" + i); // không kẹt
                }

                string[] kept = Directory.GetFiles(Path.GetDirectoryName(main)!, "*.hong*").Select(File.ReadAllText).OrderBy(t => t).ToArray();
                Assert.Equal(bad.Distinct().OrderBy(t => t).ToArray(), kept);
                Assert.Contains("x3", Numbers(store, id));
                Assert.Contains("1", Numbers(store, id));
            }
        }

        [Fact]
        public void RestoringNeverReplacesTheGoodBackupWithTheDamagedFile_AndEmptyOrMissingMainIsFine()
        {
            using (var box = new ProjectSandbox())
            {
                string id = box.Store.Create("A", box.Folder).Id;
                var store = new ShopStore(box.Locations);
                string main = store.FileOf(id);
                Add(store, id, "1");
                Add(store, id, "2");
                string backup = File.ReadAllText(main + ".bak");

                File.WriteAllBytes(main, new byte[0]);
                Add(store, id, "3");
                Assert.Equal(backup, File.ReadAllText(main + ".bak"));
                Assert.Equal(new[] { "1", "3" }, Numbers(store, id));

                File.Delete(main);
                Assert.Equal(new[] { "1" }, Numbers(store, id));
                Assert.NotNull(store.Book(id).Read().Warning);
                Add(store, id, "4");
                Assert.Equal(backup, File.ReadAllText(main + ".bak"));

                // Cả hai hỏng: giữ cả hai rồi mới bắt đầu trống.
                File.WriteAllText(main, "hỏng chính");
                File.WriteAllText(main + ".bak", "hỏng phụ");
                Add(store, id, "5");
                Add(store, id, "6");
                string all = string.Join("|", Directory.GetFiles(Path.GetDirectoryName(main)!, "*.hong*").Select(File.ReadAllText));
                Assert.Contains("hỏng chính", all);
                Assert.Contains("hỏng phụ", all);
            }
        }

        [Fact]
        public void OversizedOrNotUtf8OrBom_NothingIsLost()
        {
            using (var box = new ProjectSandbox())
            {
                string id = box.Store.Create("A", box.Folder).Id;
                var store = new ShopStore(box.Locations);
                string main = store.FileOf(id);
                Add(store, id, "1");
                Add(store, id, "2");

                byte[] big = new byte[ToolLimits.MaxShopDataBytes + 1];
                File.WriteAllBytes(main, big);
                Assert.Throws<ToolException>(() => store.Book(id).Read());
                Assert.Throws<ToolException>(() => Add(store, id, "3"));
                Assert.Equal(big.Length, new FileInfo(main).Length);

                File.WriteAllBytes(main, new byte[] { 0x7B, 0xFF, 0x7D });
                Add(store, id, "3");
                Assert.Equal(new byte[] { 0x7B, 0xFF, 0x7D }, File.ReadAllBytes(main + ".hong"));

                File.WriteAllText(main, "﻿" + File.ReadAllText(main), new System.Text.UTF8Encoding(false));
                Assert.Null(store.Book(id).Read().Warning);
            }
        }

        [Fact]
        public void LockedFileLeftTempAndLinkedFolder_WriteNothing()
        {
            using (var box = new ProjectSandbox())
            {
                string id = box.Store.Create("A", box.Folder).Id;
                var store = new ShopStore(box.Locations);
                string main = store.FileOf(id);
                Add(store, id, "1");

                using (new FileStream(main + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                {
                    Assert.Contains("busy", Assert.Throws<ToolException>(() => Add(store, id, "2")).Message);
                }

                // Tắt giữa lúc ghi: file tạm sót lại không ảnh hưởng.
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(main)!, "~abc.tmp"), "{dở");
                Assert.Equal(new[] { "1" }, Numbers(store, id));

                // Gỡ dự án khỏi danh sách rồi tạo lại: dự án mới trống, dữ liệu dự án cũ còn nguyên trên đĩa.
                string before = File.ReadAllText(main);
                box.Store.Remove(id);
                string again = box.Store.Create("A", box.Folder).Id;
                Assert.NotEqual(id, again);
                Assert.Empty(Numbers(store, again));
                Assert.Equal(before, File.ReadAllText(main));
            }
        }

        /// <summary>Mô hình đối chiếu: ghi ngẫu nhiên, hỏng ngẫu nhiên; dữ liệu chỉ lùi tối đa một lần ghi khi file chính hỏng.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(7)]
        [InlineData(2026)]
        public void RandomWritesAndDamage_AgreeWithAModel(int seed)
        {
            using (var box = new ProjectSandbox())
            {
                var random = new Random(seed);
                string id = box.Store.Create("A", box.Folder).Id;
                var stores = new[] { new ShopStore(box.Locations), new ShopStore(box.Locations) };
                string main = stores[0].FileOf(id);
                var current = new List<string>();
                List<string>? previous = null; // nội dung của .bak
                var damaged = new List<string>();
                bool broken = false;
                for (int step = 0; step < 80; step++)
                {
                    ShopStore store = stores[random.Next(2)];
                    if (random.Next(4) == 0 && File.Exists(main))
                    {
                        string junk = "hỏng " + step;
                        File.WriteAllText(main, junk);
                        if (broken)
                        {
                            damaged.RemoveAt(damaged.Count - 1); // bản hỏng trước bị đè khi chưa ai ghi: không còn để giữ
                        }

                        damaged.Add(junk);

                        broken = true;
                        continue;
                    }

                    List<string> basis = broken ? new List<string>(previous ?? new List<string>()) : current;
                    Assert.Equal(basis, Numbers(store, id));
                    string number = "s" + step;
                    Add(store, id, number);
                    if (!broken && current.Count > 0)
                    {
                        previous = new List<string>(current);
                    }

                    current = new List<string>(basis) { number };
                    broken = false;
                    Assert.Equal(current, Numbers(store, id));
                }

                string folder = Path.GetDirectoryName(main)!;
                var kept = new HashSet<string>(Directory.GetFiles(folder, "*.hong*").Select(File.ReadAllText));
                // Mọi file hỏng mà một lần ghi đã đi qua đều còn bản giữ.
                foreach (string junk in damaged.Where(j => j != (broken ? File.ReadAllText(main) : null)))
                {
                    Assert.Contains(junk, kept);
                }
            }
        }

        private sealed class Rig : IDisposable
        {
            public Rig()
            {
                H = new ToolHarness();
                Box = new ProjectSandbox();
                Project = Box.Store.Create("Nhà A", Box.Folder).Id;
                Store = new ShopStore(Box.Locations);
                H.Service.ShopBook = () => Current == null ? null : Store.Book(Current);
                Current = Project;
            }

            public ToolHarness H { get; }

            public ProjectSandbox Box { get; }

            public string Project { get; }

            public string? Current { get; set; }

            public ShopStore Store { get; }

            public FakeElement Sheet(string number, string name, FakeElement? view = null)
            {
                FakeElement sheet = H.Revit.Nc3AddSheet(number, name);
                sheet.Extra["nc3.titleblock"] = "A1: Khung";
                if (view != null)
                {
                    H.Revit.Nc3PlaceOnSheet(view, sheet).Start = new XY(H.Revit.Mm(ToolDefaults.SheetWidthMm / 2), H.Revit.Mm(ToolDefaults.SheetHeightMm / 2));
                }

                return sheet;
            }

            public void Dispose()
            {
                H.Dispose();
                Box.Dispose();
            }
        }

        [Theory]
        [InlineData("removed")]
        [InlineData("other")]
        public void ProjectChangedWhileTheCardIsOpen_NothingIsWritten(string change)
        {
            using (var rig = new Rig())
            {
                string other = rig.Box.Store.Create("B", Directory.CreateDirectory(rig.Box.Folder + "-b").FullName).Id;
                rig.H.Confirmation.OnAsk = () => rig.Current = change == "removed" ? null : other;
                string error = rig.H.Fail("shop_sheet_list", "{\"sheets\":[{\"number\":\"1\",\"name\":\"a\"}]}");
                Assert.Contains("project", error);
                Assert.False(File.Exists(rig.Store.FileOf(rig.Project)));
                Assert.False(File.Exists(rig.Store.FileOf(other)));
            }
        }

        [Fact]
        public void SubmittedFiles_KeepOnlyTheName_AndSayWhichWereNotSeen()
        {
            using (var rig = new Rig())
            {
                rig.Sheet("A101", "Mặt bằng", rig.H.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "MB", rig.H.Revit.Levels[0].Id));
                JsonValue export = rig.H.Ok("export_shop_set", "{\"format\":\"pdf\",\"sheets\":[\"A101\"]}");
                string real = export["sheets"][0]["file"].AsString!;
                JsonValue done = rig.H.Ok("shop_register", "{\"submit\":{\"sheets\":[\"A101\"],\"files\":[\"C:\\\\Users\\\\ai\\\\" + real + "\",\"../khong-co.pdf\",\"..\"]}}");
                Assert.Equal(new[] { "khong-co.pdf", ".." }, done["files_not_found"].Items.Select(f => f.AsString).ToArray());
                ShopSubmission stored = rig.Store.Book(rig.Project).Read().Submissions.Single();
                Assert.Equal(new[] { real, "khong-co.pdf", ".." }, stored.Files.ToArray());
                Assert.Equal(new[] { "khong-co.pdf", ".." }, stored.FilesNotFound.ToArray());
                Assert.Contains(rig.H.Confirmation.Asked.Last().DataLines, l => l.StartsWith("File: khong-co.pdf") && l.Contains("chưa thấy"));
                Assert.DoesNotContain(rig.H.Confirmation.Asked.Last().DataLines, l => l.Contains("Users"));
            }
        }

        [Fact]
        public void ExportedExcel_IsWellFormed_AndPoisonTextStaysText()
        {
            using (var rig = new Rig())
            {
                rig.Sheet("A101", "Mặt bằng");
                rig.H.Ok("shop_sheet_list", "{\"sheets\":[{\"number\":\"A101\",\"name\":\"=CMD|'/c calc'!A1\",\"content\":\"a\\nb\\u0001 <x> & \\ud800\"}]}");
                rig.H.Ok("shop_register", "{\"submit\":{\"sheets\":[\"A101\"],\"note\":\"@SUM(1)\"}}");
                rig.H.Ok("export_shop_register", "{}");
                string path = Directory.GetFiles(rig.H.Revit.ExportBaseFolder, "*.xlsx", SearchOption.AllDirectories).Single();
                using (ZipArchive zip = ZipFile.OpenRead(path))
                {
                    var cells = new List<string>();
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        using (Stream stream = entry.Open())
                        {
                            XDocument document = XDocument.Load(stream);
                            Assert.DoesNotContain(document.Descendants(), e => e.Name.LocalName == "f");
                            cells.AddRange(document.Descendants().Where(e => e.Name.LocalName == "t").Select(e => e.Value));
                        }
                    }

                    Assert.Contains("=CMD|'/c calc'!A1", cells);
                    Assert.Contains("@SUM(1)", cells);
                    Assert.Contains(cells, c => c.StartsWith("a b", StringComparison.Ordinal) && !c.Contains('\n'));
                }
            }
        }

        [Fact]
        public void CleanSheets_HaveNoFindings_AndLookAlikeNumbersAreToldApart()
        {
            using (var rig = new Rig())
            {
                string[] numbers = { "A-1.1", "A-11", "A-1.10", "A-110", "S100", "S101", "A-0", "B" };
                var rows = new List<string>();
                foreach (string number in numbers)
                {
                    FakeElement view = rig.H.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "MB " + number, rig.H.Revit.Levels[0].Id);
                    rig.Sheet(number, "Tờ " + number, view);
                    rows.Add("{\"number\":\"" + number + "\",\"name\":\"Tờ " + number + "\"}");
                }

                rig.H.Ok("shop_sheet_list", "{\"sheets\":[" + string.Join(",", rows) + "]}");
                JsonValue check = rig.H.Ok("check_shop_sheets", "{}");
                Assert.Equal("[]", check["findings"].ToJson());

                rig.Sheet("A-01.01", "x", rig.H.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "y", rig.H.Revit.Levels[0].Id));
                Assert.Contains(rig.H.Ok("check_shop_sheets", "{}")["findings"].Items, f => f["problem"].AsString == "similar_sheet_numbers" && f["detail"].AsString == "A-1.1, A-01.01");
            }
        }

        [Fact]
        public void ThingsThatCannotBeChecked_AreNeverReportedAsChecked()
        {
            using (var rig = new Rig())
            {
                rig.Sheet("A101", "Mặt bằng", rig.H.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "MB", rig.H.Revit.Levels[0].Id));
                rig.H.Revit.VsA8Placeholders.Add("A102");
                rig.H.Revit.Nc3AddSheet("A102", "Giữ chỗ");
                rig.H.Ok("shop_sheet_list", "{\"sheets\":[{\"number\":\"A101\",\"name\":\"Mặt bằng\"},{\"number\":\"A102\",\"name\":\"Giữ chỗ\"}]}");
                JsonValue check = rig.H.Ok("check_shop_sheets", "{}");
                Assert.Equal(new[] { "placeholder_sheet" }, check["findings"].Items.Where(f => f["sheet"].AsString == "A102").Select(f => f["problem"].AsString).ToArray());

                JsonValue unknown = rig.H.Ok("check_shop_sheets", "{\"sheets\":[\"Z9\"]}");
                Assert.Equal("problems_found", unknown["result"].AsString);

                rig.H.Ok("shop_register", "{\"submit\":{\"sheets\":[\"A101\"]}}");
                rig.H.Ok("shop_register", "{\"comments\":{\"id\":1,\"items\":[{\"id\":\"GY-1\",\"text\":\"t\",\"fixed\":true}]}}");
                Assert.Contains(rig.H.Ok("check_shop_sheets", "{}")["not_checked"].Items, n => n.AsString!.Contains("GY-1"));
            }
        }

        [Fact]
        public void BigListAndRegister_CanStillBeRead()
        {
            using (var rig = new Rig())
            {
                var data = rig.Store.Book(rig.Project);
                data.Update(d =>
                {
                    for (int i = 0; i < ToolLimits.MaxShopSheetRows; i++)
                    {
                        var row = new ShopRow { Number = "S" + i, Name = new string('n', 200), Content = new string('c', 200) };
                        row.Missing.AddRange(Enumerable.Range(0, 10).Select(k => k + new string('m', 190)));
                        d.Sheets.Add(row);
                    }

                    var submission = new ShopSubmission { Id = 1, Date = "2026-12-24" };
                    submission.Sheets.AddRange(d.Sheets.Select(r => new ShopSubmittedSheet(r.Number, "1", 1)));
                    for (int i = 0; i < 100; i++)
                    {
                        submission.Comments.Add(new ShopComment { Id = "GY-" + i, Sheet = "S1", Text = new string('t', 500) });
                    }

                    d.Submissions.Add(submission);
                });

                JsonValue list = rig.H.Ok("check_shop_sheets", "{\"view\":\"list\"}");
                Assert.Equal(ToolLimits.MaxShopSheetRows, list["sheets"].Count + list["more_sheets_ask_by_number"].Count);
                Assert.Equal(100L, rig.H.Ok("check_shop_sheets", "{\"view\":\"register\"}")["open_comments_total"].AsInt64);
                Assert.True(rig.H.Ok("check_shop_sheets", "{}")["findings_total"].AsInt64 > 0);
            }
        }
    }
}
