using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Projects;
using AIchatREVIT.Tools.Core;
using Xunit;
using static AIchatREVIT.Tests.Projects.CommentPdf;

namespace AIchatREVIT.Tests.Tools.VsB1
{
    /// <summary>Vẽ shop B1: tự kiểm tìm đủ lỗi cài sẵn; sổ khớp với các lần trình; kịch bản tám bước với hai bộ quy tắc khác nhau.</summary>
    public sealed class ShopB1Tests
    {
        private sealed class Rig : IDisposable
        {
            public Rig()
            {
                H = new ToolHarness();
                Box = new ProjectSandbox();
                Project = Box.Store.Create("Nhà A", Box.Folder).Id;
                Store = new ShopStore(Box.Locations);
                H.Service.ShopBook = () => Store.Book(Project);
            }

            public ToolHarness H { get; }

            public ProjectSandbox Box { get; }

            public string Project { get; }

            public ShopStore Store { get; }

            public ShopData Data => Store.Book(Project).Read();

            public FakeElement Sheet(string number, string name, FakeElement? view = null, string? titleBlock = "A1: Khung")
            {
                FakeElement sheet = H.Revit.Nc3AddSheet(number, name);
                if (titleBlock != null)
                {
                    sheet.Extra["nc3.titleblock"] = titleBlock;
                }

                if (view != null)
                {
                    H.Revit.Nc3PlaceOnSheet(view, sheet).Start = new XY(H.Revit.Mm(ToolDefaults.SheetWidthMm / 2), H.Revit.Mm(ToolDefaults.SheetHeightMm / 2));
                }

                return sheet;
            }

            public static void Param(FakeElement sheet, string name, string value) => sheet.Params[name] = new FakeParam(ParameterKind.Text, false, value);

            public void Dispose()
            {
                H.Dispose();
                Box.Dispose();
            }
        }

        private static List<string> Problems(JsonValue check, string? sheet = null) =>
            check["findings"].Items.Where(f => sheet == null || f["sheet"].AsString == sheet).Select(f => f["problem"].AsString!).ToList();

        [Fact]
        public void Check_FindsEverySeededFault_AndNeverSaysPassed()
        {
            using (var rig = new Rig())
            {
                FakeRevit revit = rig.H.Revit;
                FakeElement door = revit.AddElement("Doors", "D", revit.Levels[0].Id, new XY(revit.Mm(1000), 0));
                FakeElement plan = revit.Nc3AddView(Nc3ViewKind.FloorPlan, "MB 1", revit.Levels[0].Id, scale: 50);
                FakeElement section = revit.Nc3AddView(Nc3ViewKind.Section, "MC 1", revit.Levels[0].Id);
                rig.Sheet("KT-01", "Mặt bằng", plan);
                rig.Sheet("KT-02", "Sai tên", section);
                rig.Sheet("KT-03", "Trống");
                rig.Sheet("KT 01", "Trùng kiểu");
                FakeElement far = revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Ngoài khung", revit.Levels[0].Id);
                FakeElement outside = rig.Sheet("KT-07", "Ngoài", far);
                revit.Nc3Viewports().Single(v => v.HostId == outside.Id).Start = new XY(revit.Mm(100000), 0);
                Rig.Param(revit.Nc3Views().Single(v => v.Name == "Mặt bằng"), "Drawn By", "");

                rig.H.Ok("shop_sheet_list", "{\"title_fields\":[\"Drawn By\"],\"tag_categories\":[\"door\"],\"sheets\":["
                    + "{\"number\":\"KT-01\",\"name\":\"Mặt bằng\",\"scale\":100,\"needs\":[\"dimensions\",\"levels\",\"notes\",\"tags\"],\"missing\":[\"chiều dày sàn\"]},"
                    + "{\"number\":\"KT-02\",\"name\":\"Mặt cắt\",\"needs\":[\"dimensions\"]},"
                    + "{\"number\":\"KT-03\",\"name\":\"Trống\"},{\"number\":\"KT-07\",\"name\":\"Ngoài\"},{\"number\":\"KT-05\",\"name\":\"Chưa vẽ\"}]}");

                JsonValue check = rig.H.Ok("check_shop_sheets", "{}");
                Assert.Equal("problems_found", check["result"].AsString);
                List<string> first = Problems(check, "KT-01");
                foreach (string expected in new[] { "data_still_missing", "scale_differs", "view_without_dimensions", "view_without_spot_elevations",
                    "view_without_notes", "untagged_elements", "title_field_empty" })
                {
                    Assert.Contains(expected, first);
                }

                Assert.Contains("name_differs", Problems(check, "KT-02"));
                Assert.Contains("view_without_dimensions", Problems(check, "KT-02"));
                Assert.Contains("title_field_not_found", Problems(check, "KT-02"));
                Assert.Contains("empty_sheet", Problems(check, "KT-03"));
                Assert.Contains("view_outside_frame", Problems(check, "KT-07"));
                Assert.Contains("not_in_model", Problems(check, "KT-05"));
                Assert.Contains("not_in_sheet_list", Problems(check, "KT 01"));
                Assert.Contains("similar_sheet_numbers", Problems(check));
                Assert.Contains("gap_in_sheet_numbers", Problems(check));
                Assert.Equal(3, check["also_run"].Count);
                Assert.True(check["eyeball"].Count > 3);
                Assert.Contains(check["not_checked"].Items, n => n.AsString!.Contains("KT-03"));
                Assert.DoesNotContain("passed", check.ToJson());
                Assert.Empty(rig.H.Revit.Committed);
                Assert.Single(rig.H.Confirmation.Asked); // chỉ thẻ lưu danh sách; tự kiểm không hỏi

                JsonValue one = rig.H.Ok("check_shop_sheets", "{\"sheets\":[\"KT-03\"]}");
                Assert.All(one["findings"].Items, f => Assert.Equal("KT-03", f["sheet"].AsString));
            }
        }

        [Fact]
        public void ListEdits_KeepOtherFields_ShowEveryRowOnTheCard_AndRefusalWritesNothing()
        {
            using (var rig = new Rig())
            {
                rig.H.Ok("shop_sheet_list", "{\"sheets\":[{\"number\":\"A-1\",\"name\":\"Một\",\"scale\":50,\"content\":\"Mặt bằng\"}]}");
                rig.H.Ok("shop_sheet_list", "{\"sheets\":[{\"number\":\"a-1\",\"status\":\"done\"}]}");
                ShopRow row = Assert.Single(rig.Data.Sheets);
                Assert.Equal(("A-1", "Một", 50, "Mặt bằng", "done"), (row.Number, row.Name, row.Scale, row.Content, row.Status));

                rig.H.Confirmation.Answer = false;
                Assert.Contains("declined", rig.H.Fail("shop_sheet_list", "{\"remove\":[\"A-1\"]}"));
                Assert.Single(rig.Data.Sheets);
                WriteIntent card = rig.H.Confirmation.Asked.Last();
                Assert.Contains(card.DataLines, l => l.StartsWith("Bỏ A-1"));
                Assert.Contains("không đổi mô hình", SafetyTexts.Confirmation(card).Content);
                Assert.Equal(card.DataLines, SafetyTexts.Confirmation(card).Lines);

                Assert.Contains("needs a name", rig.H.Fail("shop_sheet_list", "{\"sheets\":[{\"number\":\"A-2\"}]}"));
                Assert.Contains("listed once", rig.H.Fail("shop_sheet_list", "{\"sheets\":[{\"number\":\"A-3\",\"name\":\"x\"},{\"number\":\"a-3\",\"name\":\"y\"}]}"));
                Assert.Contains("not in the sheet list", rig.H.Fail("shop_sheet_list", "{\"remove\":[\"Z\"]}"));
            }
        }

        [Fact]
        public void Register_KeepsHistory_ChecksRevisions_AndKeepsDocumentTextOutOfTheLog()
        {
            using (var rig = new Rig())
            {
                rig.Sheet("A101", "Mặt bằng");
                rig.Sheet("A102", "Mặt cắt");
                Assert.Contains("not in the model", rig.H.Fail("shop_register", "{\"submit\":{\"sheets\":[\"A999\"]}}"));
                Assert.Contains("exactly one", rig.H.Fail("shop_register", "{}"));
                Assert.Contains("yyyy-mm-dd", rig.H.Fail("shop_register", "{\"submit\":{\"sheets\":[\"A101\"],\"date\":\"24/12\"}}"));
                rig.H.Ok("shop_register", "{\"submit\":{\"sheets\":[\"A101\",\"A102\"],\"date\":\"2026-12-01\",\"files\":[\"a.pdf\"]}}");
                rig.H.Ok("shop_register", "{\"reply\":{\"id\":1,\"result\":\"returned\",\"date\":\"2026-12-05\"}}");
                rig.H.Ok("shop_register", "{\"reply\":{\"id\":1,\"result\":\"approved_with_comments\",\"date\":\"2026-12-06\"}}");
                Assert.Equal(2, rig.Data.Submissions[0].Replies.Count);
                rig.H.Ok("shop_register", "{\"comments\":{\"id\":1,\"items\":[{\"id\":\"GY-1\",\"sheet\":\"A101\",\"text\":\"Bí mật công trình\"}]}}");
                Assert.All(rig.H.Log.Entries, e => Assert.DoesNotContain("Bí mật", e.Arguments));
                Assert.Contains("needs its text", rig.H.Fail("shop_register", "{\"comments\":{\"id\":1,\"items\":[{\"id\":\"GY-2\"}]}}"));

                // "Đã sửa" mà tờ chưa thêm lần sửa thì tự kiểm phải báo.
                rig.H.Ok("shop_register", "{\"comments\":{\"id\":1,\"items\":[{\"id\":\"gy-1\",\"fixed\":true}]}}");
                rig.H.Ok("shop_sheet_list", "{\"sheets\":[{\"number\":\"A101\",\"name\":\"Mặt bằng\"},{\"number\":\"A102\",\"name\":\"Mặt cắt\"}]}");
                Assert.Contains("fixed_but_no_new_revision", Problems(rig.H.Ok("check_shop_sheets", "{}"), "A101"));
                rig.H.Ok("create_revisions", "{\"description\":\"Sửa GY-1\",\"sheets\":[\"A101\"]}");
                JsonValue check = rig.H.Ok("check_shop_sheets", "{}");
                Assert.DoesNotContain("fixed_but_no_new_revision", Problems(check));
                Assert.DoesNotContain("revised_without_comment", Problems(check, "A102"));
                rig.H.Ok("create_revisions", "{\"description\":\"Sửa thêm\",\"sheets\":[\"A102\"]}");
                Assert.Contains("revised_without_comment", Problems(rig.H.Ok("check_shop_sheets", "{}"), "A102"));

                // Mã ghi chú có thể đổi sang ghi chú khác: lời / trang khác bản đã ghi thì thẻ cảnh báo, lịch sử giữ lời cũ.
                JsonValue moved = rig.H.Ok("shop_register", "{\"comments\":{\"id\":1,\"items\":[{\"id\":\"GY-1\",\"page\":2,\"text\":\"Lời khác\"}]}}");
                Assert.Equal("GY-1", Assert.Single(moved["words_or_page_changed"].Items).AsString);
                Assert.Contains(rig.H.Confirmation.Asked.Last().DataLines, l => l.StartsWith("CHÚ Ý GY-1") && l.Contains("Bí mật"));

                ShopComment comment = rig.Data.Submissions[0].Comments.Single();
                Assert.Contains(comment.History, x => x.Contains("Bí mật công trình"));
                Assert.True(comment.Fixed);
                Assert.Contains(comment.History, h => h.EndsWith("đã sửa"));
            }
        }

        [Fact]
        public void Preview_NeverWritesTheRegister()
        {
            using (var rig = new Rig())
            {
                var gate = new PreviewGate(new SafetyPolicyGate(rig.H.Confirmation));
                var tools = new ToolService(rig.H.Dispatcher, gate) { PackContextSource = () => new PackContext(true), ShopBook = () => rig.Store.Book(rig.Project) };
                gate.StartChatTurn(true);
                var result = tools.CallToolAsync("shop_sheet_list", JsonParser.Parse("{\"sheets\":[{\"number\":\"1\",\"name\":\"a\"}]}"), CancellationToken.None).GetAwaiter().GetResult();
                Assert.True(result.IsError);
                Assert.Contains("Preview mode", result.Text);
                Assert.Empty(rig.H.Confirmation.Asked);
                Assert.False(File.Exists(rig.Store.FileOf(rig.Project)));
            }
        }

        /// <summary>
        /// Tám bước của kế hoạch trên Revit giả: dự án, quy tắc, danh sách tờ, vẽ một tờ, tự kiểm, xuất, ghi lần trình, góp ý trên PDF, sửa, lần sửa
        /// tăng đúng tờ, xuất lại, sổ khớp. Hai bộ quy tắc đòi hai thứ khác nhau, add-in không đổi.
        /// </summary>
        [Theory]
        [InlineData("Quy tắc A: mặt bằng 1:100, phải có kích thước và ghi chú, ô Drawn By, cửa có tag.", "dimensions\",\"notes", "Drawn By", "doors")]
        [InlineData("Quy tắc B: mặt bằng 1:100, phải có cao độ, ô Checked By, cửa sổ có tag.", "levels", "Checked By", "windows")]
        public void EightSteps_RegisterMatchesTheSubmissions(string rule, string needs, string field, string tagged)
        {
            using (var rig = new Rig())
            {
                FakeRevit revit = rig.H.Revit;
                // 1-2. Dự án (đã tạo trong rig) và quy tắc.
                rig.Box.Rules.Create(rig.Project, "Chuẩn trình bày", rule);

                // 3. Danh sách tờ theo quy tắc, người dùng duyệt thẻ.
                rig.H.Ok("shop_sheet_list", "{\"title_fields\":[\"" + field + "\"],\"tag_categories\":[\"" + tagged + "\"],\"sheets\":["
                    + "{\"number\":\"KT-01\",\"name\":\"Mặt bằng tầng 1\",\"scale\":100,\"needs\":[\"" + needs + "\"]},"
                    + "{\"number\":\"KT-02\",\"name\":\"Mặt bằng tầng 2\",\"scale\":100,\"needs\":[\"" + needs + "\"]}]}");

                // 4. Vẽ KT-01 đúng quy tắc; KT-02 mới đặt view.
                FakeElement wall = revit.AddWall(new XY(0, 0), new XY(8000, 0));
                revit.AddElement(tagged == "doors" ? "Doors" : "Windows", "D", revit.Levels[0].Id, new XY(revit.Mm(3000), 0), hostId: wall.Id);
                FakeElement plan = revit.Nc3AddView(Nc3ViewKind.FloorPlan, "MB tầng 1", revit.Levels[0].Id);
                FakeElement first = rig.Sheet("KT-01", "Mặt bằng tầng 1", plan);
                Rig.Param(first, field, "AB");
                Rig.Param(rig.Sheet("KT-02", "Mặt bằng tầng 2"), field, "AB");
                rig.H.Ok("tag_elements", "{\"view_id\":" + plan.Id + ",\"categories\":[\"" + tagged + "\"]}");
                if (needs.StartsWith("dimensions", StringComparison.Ordinal))
                {
                    rig.H.Ok("auto_dimension_plan", "{\"view_id\":" + plan.Id + "}");
                }

                if (needs.EndsWith("notes", StringComparison.Ordinal))
                {
                    rig.H.Ok("create_text_notes", "{\"view_id\":" + plan.Id + ",\"notes\":[{\"at\":[200,200],\"text\":\"Ghi chú\"}]}");
                }
                else
                {
                    FakeElement floor = revit.AddElement("Floors", "Floor", revit.Levels[0].Id);
                    rig.H.Ok("create_spot_elevations", "{\"view_id\":" + plan.Id + ",\"targets\":[{\"element_id\":" + floor.Id + ",\"at\":[1000,1000]}]}");
                }

                // 5. Tự kiểm: KT-02 trống.
                JsonValue check = rig.H.Ok("check_shop_sheets", "{}");
                Assert.Equal(new[] { "empty_sheet" }, Problems(check, "KT-02"));
                Assert.Equal(string.Empty, string.Join(";", check["findings"].Items.Where(f => f["sheet"].AsString == "KT-01").Select(f => f.ToJson())));

                // 6-7. Xuất rồi ghi lần trình (chỉ khi khách nói đã gửi).
                JsonValue export = rig.H.Ok("export_shop_set", "{\"format\":\"pdf\",\"sheets\":[\"KT-01\"]}");
                string file = export["sheets"][0]["file"].AsString!;
                rig.H.Ok("shop_register", "{\"submit\":{\"sheets\":[\"KT-01\"],\"date\":\"2026-12-24\",\"files\":[\"" + file + "\"]}}");

                // 8. Góp ý trên PDF, sửa, lần sửa đúng tờ, xuất lại, sổ.
                var pdf = new CommentPdf();
                int note = pdf.Add(Annot("Text", "500 700 520 720", "/T (Tu van) /NM (note-1) /Contents " + Utf16("Thiếu kích thước trục")));
                pdf.Page(new (int, int, string)[] { (430, 80, "So ban ve: KT-01") }, new[] { Ref(note) });
                rig.Box.WriteBytes("gop-y.pdf", pdf.Build());
                var reader = new ProjectDocumentReader(ProjectPdfTests.Reader());
                ProjectListing listing = ProjectScanner.Scan(rig.Box.Folder, true, ProjectSandbox.Wait, CancellationToken.None);
                PdfComment comment = Assert.Single(reader.Read(listing, listing.Files.Single(f => f.Name == "gop-y.pdf").Number, CancellationToken.None).Comments);
                rig.H.Ok("shop_register", "{\"reply\":{\"id\":1,\"result\":\"returned\",\"date\":\"2026-12-28\"}}");
                rig.H.Ok("shop_register", "{\"comments\":{\"id\":1,\"items\":[{\"id\":\"" + comment.Id + "\",\"sheet\":\"KT-01\",\"page\":" + comment.Page + ",\"text\":\"" + comment.Text + "\"}]}}");
                Assert.Contains("comment_open", Problems(rig.H.Ok("check_shop_sheets", "{}"), "KT-01"));
                rig.H.Ok("create_text_notes", "{\"view_id\":" + plan.Id + ",\"notes\":[{\"at\":[100,100],\"text\":\"Đã bổ sung\"}]}");
                rig.H.Ok("create_revisions", "{\"description\":\"Sửa theo " + comment.Id + "\",\"sheets\":[\"KT-01\"]}");
                rig.H.Ok("shop_register", "{\"comments\":{\"id\":1,\"items\":[{\"id\":\"" + comment.Id + "\",\"fixed\":true}]}}");
                JsonValue revisions = rig.H.Ok("list_revisions", "{}");
                Assert.Equal("1", revisions["current_by_sheet"]["KT-01"].AsString);
                Assert.True(revisions["current_by_sheet"]["KT-02"].IsMissing || revisions["current_by_sheet"]["KT-02"].AsString == string.Empty);
                JsonValue again = rig.H.Ok("export_shop_set", "{\"format\":\"pdf\",\"sheets\":[\"KT-01\"]}");
                Assert.Equal("1", again["sheets"][0]["rev"].AsString);
                rig.H.Ok("shop_register", "{\"submit\":{\"sheets\":[\"KT-01\"],\"date\":\"2026-12-30\",\"files\":[\"" + again["sheets"][0]["file"].AsString + "\"]}}");

                ShopData data = rig.Data;
                Assert.Equal(2, data.Submissions.Count);
                Assert.Equal(("returned", "2026-12-28", string.Empty, "1"),
                    (data.Submissions[0].Result, data.Submissions[0].ReplyDate, data.Submissions[0].Sheets[0].Revision, data.Submissions[1].Sheets[0].Revision));
                Assert.Equal((ShopData.Pending, file), (data.Submissions[1].Result, data.Submissions[0].Files[0]));
                Assert.True(data.Submissions[0].Comments.Single().Fixed);
                Assert.DoesNotContain("fixed_but_no_new_revision", Problems(rig.H.Ok("check_shop_sheets", "{}")));
                JsonValue register = rig.H.Ok("check_shop_sheets", "{\"view\":\"register\"}");
                Assert.Equal((2L, 0L), (register["submissions_total"].AsInt64!.Value, register["open_comments_total"].AsInt64!.Value));
                Assert.Equal(2, rig.H.Ok("check_shop_sheets", "{\"view\":\"list\"}")["sheets"].Count);

                JsonValue excel = rig.H.Ok("export_shop_register", "{}");
                Assert.Equal(1, excel["files"].Count);
                string path = Directory.GetFiles(rig.H.Revit.ExportBaseFolder, "*.xlsx", SearchOption.AllDirectories).Single();
                using (ZipArchive zip = ZipFile.OpenRead(path))
                {
                    string all = string.Concat(zip.Entries.Where(e => e.FullName.StartsWith("xl/worksheets/", StringComparison.Ordinal))
                        .Select(e => new StreamReader(e.Open()).ReadToEnd()));
                    Assert.Contains(comment.Id, all);
                    Assert.Contains("trả lại", all);
                    Assert.Contains("đang chờ", all);
                    Assert.Contains("đã sửa", all);
                }
            }
        }

        // ---------------------------------------------------------------- kho file

        [Fact]
        public void Store_NewerVersionIsLeftAlone_DamagedIsKeptAndRestored_AndOldProjectsOpenAsBefore()
        {
            using (var box = new ProjectSandbox())
            {
                string id = box.Store.Create("Nhà A", box.Folder).Id;
                var store = new ShopStore(box.Locations);
                string index = File.ReadAllText(box.Locations.IndexFile);
                Assert.Empty(store.Book(id).Read().Sheets);
                Assert.False(File.Exists(store.FileOf(id)));

                store.Book(id).Update(d => d.Sheets.Add(new ShopRow { Number = "1", Name = "a" }));
                store.Book(id).Update(d => d.Sheets.Add(new ShopRow { Number = "2", Name = "b" }));
                Assert.Equal(index, File.ReadAllText(box.Locations.IndexFile)); // không đụng danh sách dự án chung

                File.WriteAllText(store.FileOf(id), "{hỏng");
                ShopData restored = store.Book(id).Read();
                Assert.Single(restored.Sheets);
                Assert.NotNull(restored.Warning);
                Assert.Equal("{hỏng", File.ReadAllText(store.FileOf(id)));
                Assert.False(File.Exists(store.FileOf(id) + ".hong"));
                store.Book(id).Update(d => d.Sheets.Add(new ShopRow { Number = "3", Name = "c" }));
                Assert.Equal("{hỏng", File.ReadAllText(store.FileOf(id) + ".hong"));
                Assert.Equal(new[] { "1", "3" }, store.Book(id).Read().Sheets.Select(r => r.Number).ToArray());

                File.WriteAllText(store.FileOf(id), "{hỏng khác");
                store.Book(id).Update(d => { }); // đã có .hong khác: giữ thêm .hong2, không kẹt, không đè bản cũ
                Assert.Equal("{hỏng", File.ReadAllText(store.FileOf(id) + ".hong"));
                Assert.Equal("{hỏng khác", File.ReadAllText(store.FileOf(id) + ".hong2"));

                File.WriteAllText(store.FileOf(id), "{\"version\":2,\"new\":true}");
                Assert.Contains("newer", Assert.Throws<ToolException>(() => store.Book(id).Read()).Message);
                Assert.Throws<ToolException>(() => store.Book(id).Update(d => { }));
                Assert.Equal("{\"version\":2,\"new\":true}", File.ReadAllText(store.FileOf(id)));
            }
        }

        [Fact]
        public void Store_TwoWritersLoseNothing_AndAFailedChangeOrAFullFileWritesNothing()
        {
            using (var box = new ProjectSandbox())
            {
                string id = box.Store.Create("Nhà A", box.Folder).Id;
                Parallel.For(0, 40, i => new ShopStore(box.Locations).Book(id).Update(d => d.Sheets.Add(new ShopRow { Number = "S" + i, Name = "x" })));
                var store = new ShopStore(box.Locations);
                Assert.Equal(40, store.Book(id).Read().Sheets.Count);
                string before = File.ReadAllText(store.FileOf(id));
                Assert.Throws<ToolException>(() => store.Book(id).Update(d =>
                {
                    d.Sheets.Clear();
                    throw new ToolException("no");
                }));
                Assert.Contains("full", Assert.Throws<ToolException>(() => store.Book(id).Update(d => d.Sheets[0].Content = new string('x', ToolLimits.MaxShopDataBytes))).Message);
                Assert.Equal(before, File.ReadAllText(store.FileOf(id)));
            }
        }

        [Fact]
        public void Data_RoundTripsEveryField_AndRejectsAnythingOdd()
        {
            var data = new ShopData();
            var row = new ShopRow { Number = "1", Name = "n", Content = "c", Scale = 50, TitleBlock = "t", Status = ShopData.Drawing };
            row.Missing.Add("m");
            row.Needs.Add("tags");
            data.Sheets.Add(row);
            data.TitleFields.Add("f");
            data.TagCategories.Add("door");
            var submission = new ShopSubmission { Id = 1, Date = "d", Note = "n" };
            submission.Files.Add("a.pdf");
            submission.Sheets.Add(new ShopSubmittedSheet("1", "2", 3));
            submission.Replies.Add(new ShopReply("d", ShopData.Approved));
            var comment = new ShopComment { Id = "GY-1", Sheet = "1", Text = "t", Page = 2, Fixed = true, Note = "n" };
            comment.History.Add("h");
            submission.Comments.Add(comment);
            data.Submissions.Add(submission);
            string json = data.ToJson();
            Assert.Equal(json, ShopData.Parse(json, 10000)!.ToJson());
            Assert.Null(ShopData.Parse(json.Replace("\"approved\"", "\"maybe\""), 10000));
            Assert.Null(ShopData.Parse(json.Replace("\"status\":\"drawing\"", "\"status\":\"x\""), 10000));
            Assert.Null(ShopData.Parse(json.Replace("\"version\":1", "\"version\":2"), 10000));
        }
    }
}
