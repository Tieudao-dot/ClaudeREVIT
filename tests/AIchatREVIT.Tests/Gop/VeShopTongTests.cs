using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ACadSharp;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Json;
using AIchatREVIT.Skills;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.NghiemThu;
using AIchatREVIT.Tests.Projects;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tools.Core;
using Xunit;
using static AIchatREVIT.Tests.Projects.CommentPdf;

namespace AIchatREVIT.Tests.Gop
{
    /// <summary>
    /// Test tổng thể phần lõi vẽ shop (Revit giả, Claude giả): khung chat thật → Claude giả → MCP HTTP thật → các lớp bọc như McpHost → cổng an
    /// toàn thật. Hai file Revit cùng mở, mỗi file một dự án có chuẩn khác nhau; mỗi thư mục mẫu có Word, Excel, PDF góp ý, DWG, DXF, RVT giả.
    /// Đủ tám bước, không đổi add-in giữa hai dự án.
    /// </summary>
    [Collection(HeavyTests.Name)]
    public sealed class VeShopTongTests
    {
        private sealed class Spec
        {
            public string Name = string.Empty;
            public string SheetNumber = string.Empty;
            public string OtherSheet = string.Empty;
            public int Scale;
            public string Rule = string.Empty;
            public string Code = string.Empty;
            public string Prefix = string.Empty;
            public string Comment = string.Empty;
            public string Needs = string.Empty;
            public string TagCategory = string.Empty;
        }

        private static readonly Spec A = new Spec
        {
            Name = "Nhà A", SheetNumber = "KT-01", OtherSheet = "KT-02", Scale = 100, Prefix = "T",
            Rule = "Mặt bằng 1:100; phải có kích thước và ghi chú; mã tường T01; cửa có tag.", Code = "T01",
            Comment = "Bổ sung kích thước trục 1-2", Needs = "\"dimensions\",\"notes\"", TagCategory = "doors",
        };

        private static readonly Spec B = new Spec
        {
            Name = "Nhà B", SheetNumber = "AR-201", OtherSheet = "AR-202", Scale = 50, Prefix = "W",
            Rule = "Mặt bằng 1:50; phải có cao độ; mã tường W001; cửa sổ có tag.", Code = "W001",
            Comment = "Thiếu cao độ sàn tầng 1", Needs = "\"levels\"", TagCategory = "windows",
        };

        private sealed class Consent : IProjectReadConsent
        {
            public List<ProjectReadQuestion> Questions { get; } = new List<ProjectReadQuestion>();

            public bool Ask(ProjectReadQuestion question, CancellationToken cancel)
            {
                Questions.Add(question);
                return true;
            }
        }

        private sealed class Sink : IProjectIdeaSink
        {
            public List<ProjectIdeaBatch> Batches { get; } = new List<ProjectIdeaBatch>();

            public bool Offer(ProjectIdeaBatch batch)
            {
                Batches.Add(batch);
                return true;
            }
        }

        private static bool Windows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

        private static (string File, string[] Before) Helper(string project, string exe)
        {
            var baseDir = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            string output = RepoLayout.PathOf("src", project, "bin", baseDir.Parent!.Name, Windows ? "net48" : "net10.0");
            if (Windows)
            {
                return (Path.Combine(output, exe), new string[0]);
            }

            string host = Process.GetCurrentProcess().MainModule!.FileName!;
            if (Path.GetFileNameWithoutExtension(host) != "dotnet")
            {
                host = Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT") ?? "/usr/share/dotnet", "dotnet");
            }

            return (host, new[] { Path.Combine(output, project + ".dll") });
        }

        private static ProjectDocumentReader Reader(FakeBackgroundRevit revit, RevitTempCopies temp)
        {
            var pdf = Helper("AIchatREVIT.PdfReader", PdfHelperReader.HelperFile);
            var cad = Helper("AIchatREVIT.CadReader", CadHelperReader.HelperFile);
            return new ProjectDocumentReader(new PdfHelperReader(pdf.File, pdf.Before), cad: new CadHelperReader(cad.File, cad.Before), revit: revit, temp: temp);
        }

        private static byte[] Pdf(Spec spec)
        {
            var pdf = new CommentPdf();
            int note = pdf.Add(Annot("Text", "500 700 520 720", "/T (Tu van) /NM (gy-" + spec.Code + ") /Contents " + Utf16(spec.Comment)));
            pdf.Page(new (int, int, string)[] { (430, 80, "So ban ve: " + spec.SheetNumber) }, new[] { Ref(note) });
            return pdf.Build();
        }

        private static void Sample(ProjectSandbox box, string folder, Spec spec)
        {
            box.WriteBytes("chi-dan.docx", ProjectSandbox.Docx(ProjectSandbox.Paragraph(spec.Rule)), folder);
            box.WriteBytes("ma-hieu.xlsx", ProjectSandbox.Xlsx(("Ma", "<row r=\"1\">" + ProjectSandbox.Cell("A1", "Mã tường") + ProjectSandbox.Cell("B1", spec.Code) + "</row>")), folder);
            box.WriteBytes("gop-y.pdf", Pdf(spec), folder);
            box.WriteBytes("shop/mau.dwg", TestCad.Drawing(ACadVersion.AC1032, false), folder);
            box.WriteBytes("shop/mau.dxf", TestCad.Drawing(ACadVersion.AC1027, true), folder);
            box.WriteBytes("mo-hinh/mau.rvt", TestRevitFiles.File("2024"), folder);
        }

        private sealed class Site
        {
            public Spec Spec = null!;
            public string Project = string.Empty;
            public string Folder = string.Empty;
            public ProjectIdentity File = null!;
            public FakeRevit Revit = null!;
            public long PlanId;
            public long Level;
            public string CommentId = string.Empty;
            public int CommentPage;
            public string CommentText = string.Empty;
        }

        [Fact]
        public async Task TwoProjects_TwoOpenFiles_AllEightSteps_EachFollowsItsOwnRules()
        {
            var box = new ProjectSandbox();
            var background = new FakeBackgroundRevit();
            var consent = new Consent();
            var sink = new Sink();
            var session = new ProjectSession(box.Store, Reader(background, new RevitTempCopies(Path.Combine(box.Root, "temp"))), consent) { IdeaSink = sink };
            var shop = new ShopStore(box.Locations);
            FakeRevit viewing = null!;
            using (background)
            using (var rig = new NghiemThuRig(
                wrapTools: (r, inner) => McpToolChain.Compose(inner, new CommandLoggedTools(new UserDialogTools(new QuestionBroker("x"), new ChoiceLog()), r.Log), all => new ProjectToolProvider(all, session, r.Log), r.Service),
                wrapBackend: (r, backend) => new ProjectChatBackend(backend, session)))
            {
                rig.Service.PackContextSource = () => new PackContext(session.FileBelongsToProject);
                rig.Service.PackFileStamp = () => session.FileStamp;
                rig.Service.ShopBook = () => ShopStore.OpenFor(session);
                rig.Service.ActiveDocumentKey = () => viewing.DocumentKey;
                rig.Main.OnRaise = () => rig.Dispatcher.Drain(viewing);
                var second = new FakeRevit { MainThread = rig.Main.Thread };
                rig.Revit.Viewing = second.Viewing = () => viewing.DocumentKey;

                var sites = new[] { new Site { Spec = A, Revit = rig.Revit }, new Site { Spec = B, Revit = second } };
                try
                {
                    // Bước 1-2: hai dự án, hai thư mục, hai file gắn riêng.
                    foreach (Site site in sites)
                    {
                        site.Folder = box.NewFolder(site.Spec.SheetNumber);
                        Sample(box, site.Folder, site.Spec);
                        site.Project = box.Store.Create(site.Spec.Name, site.Folder).Id;
                        site.File = ProjectSandbox.Identity("C:\\du-an\\" + site.Spec.SheetNumber + ".rvt", key: site.Revit.DocumentKey!);
                        box.Store.BindFile(site.Project, site.File);
                    }

                    async Task<ToolMemory> Run(string tool, string arguments)
                    {
                        Turn turn = await rig.SayAsync("làm " + tool, NghiemThuRig.Call(tool, arguments));
                        Assert.True(turn.Tools.Count == 1, turn.ToString());
                        return turn.Tools[0];
                    }

                    async Task<JsonValue> Ok(string tool, string arguments)
                    {
                        ToolMemory memory = await Run(tool, arguments);
                        Assert.False(memory.IsError, tool + " " + arguments + " => " + memory.Text);
                        return memory.Json;
                    }

                    void Switch(Site site)
                    {
                        viewing = site.Revit;
                        session.SetActiveFile(site.File);
                    }

                    // Bước 3-4: đọc mẫu (một lượt, đủ sáu loại), duyệt ý thành quy tắc; chưa đọc quy tắc thì chưa ghi được.
                    foreach (Site site in sites)
                    {
                        Switch(site);
                        JsonValue list = await Ok("list_project_files", "{}");
                        List<JsonValue> files = list["files"].Items.ToList();
                        Assert.Equal(6, files.Count);
                        Assert.All(files, f => Assert.True(f["readable"].AsBoolean, f.ToJson()));
                        string numbers = string.Join(",", files.Select(f => f["n"].AsInt64!.Value.ToString()));
                        int asked = consent.Questions.Count;
                        var read = new StringBuilder();
                        JsonValue page = await Ok("read_project_files", "{\"list_id\":\"" + list["list_id"].AsString + "\",\"numbers\":[" + numbers + "]}");
                        for (int i = 0; ; i++)
                        {
                            Assert.True(i < 40, "đọc không dứt");
                            foreach (JsonValue part in page["content"].Items)
                            {
                                read.Append(part["data"].AsString);
                            }

                            if (string.IsNullOrEmpty(page["cursor"].AsString))
                            {
                                break;
                            }

                            page = await Ok("read_project_files", "{\"cursor\":\"" + page["cursor"].AsString + "\"}");
                        }

                        // Mỗi tin một lần hỏi: ở đây mỗi lần gọi là một tin, nên lần đọc tiếp hỏi lại đúng các file còn lại.
                        Assert.Equal(1, consent.Questions[asked].RevitFiles);
                        Assert.Equal(6, consent.Questions[asked].Files.Count);
                        string text = read.ToString();
                        foreach (string expected in new[] { site.Spec.Rule, site.Spec.Code, site.Spec.Comment, "Tường dày 220", "KHUNG-TEN-A1", "KC-01 | Mặt bằng móng" })
                        {
                            Assert.Contains(expected, text);
                        }

                        int docx = (int)files.Single(f => f["name"].AsString == "chi-dan.docx")["n"].AsInt64!.Value;
                        await Ok("propose_project_ideas", "{\"list_id\":\"" + list["list_id"].AsString + "\",\"ideas\":[{\"text\":"
                            + JsonValue.From(site.Spec.Rule).ToJson() + ",\"file\":" + docx + "}]}");
                        ProjectIdea idea = sink.Batches.Last().Ideas.Single();
                        box.Rules.Create(site.Project, "Chuẩn trình bày", idea.Text); // khách tick rồi tạo quy tắc

                        ToolMemory early = await Run("create_walls", "{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,0],\"end\":[8000,0]}]}");
                        Assert.True(early.IsError);
                        Assert.Contains("read_project_rules", early.Text);
                        Assert.Empty(site.Revit.Committed);

                        JsonValue rules = await Ok("read_project_rules", "{}");
                        Assert.Contains(site.Spec.Code, rules.ToJson());
                    }

                    // Bước 5: danh sách tờ theo đúng quy tắc từng dự án.
                    foreach (Site site in sites)
                    {
                        Switch(site);
                        await Ok("read_project_rules", "{}");
                        await Ok("shop_sheet_list", "{\"tag_categories\":[\"" + site.Spec.TagCategory + "\"],\"sheets\":["
                            + "{\"number\":\"" + site.Spec.SheetNumber + "\",\"name\":\"Mặt bằng tầng 1\",\"scale\":" + site.Spec.Scale + ",\"needs\":[" + site.Spec.Needs + "]},"
                            + "{\"number\":\"" + site.Spec.OtherSheet + "\",\"name\":\"Mặt cắt\",\"scale\":" + site.Spec.Scale + "}]}");
                    }

                    // Bước 6: vẽ. Mô hình, view, tag, kích thước / cao độ, ghi chú, mã, bảng, lên tờ.
                    foreach (Site site in sites)
                    {
                        Switch(site);
                        await Ok("read_project_rules", "{}");
                        JsonValue walls = await Ok("create_walls", "{\"level\":\"Level 1\",\"polyline\":{\"points\":[[0,0],[8000,0],[8000,5000],[0,5000]],\"closed\":true}}");
                        Assert.Equal(4, walls["walls"].Count);
                        long south = walls["walls"][0]["id"].AsInt64!.Value;
                        JsonValue types = await Ok("list_types", "{\"kind\":\"" + (site.Spec.TagCategory == "doors" ? "door" : "window") + "\"}");
                        string typeName = types["types"][0]["name"].AsString!;
                        await Ok("place_door_window", "{\"kind\":\"" + (site.Spec.TagCategory == "doors" ? "door" : "window") + "\",\"type\":"
                            + JsonValue.From(typeName).ToJson() + ",\"openings\":[{\"wall_id\":" + south + ",\"offset_mm\":3000}]}");
                        JsonValue views = await Ok("create_views", "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 1\",\"name\":\"MB shop 1\",\"scale\":" + site.Spec.Scale
                            + "},{\"kind\":\"section\",\"name\":\"MC 1\",\"start\":[-1000,2500],\"end\":[9000,2500],\"scale\":" + site.Spec.Scale + "}]}");
                        site.PlanId = views["views"][0]["id"].AsInt64!.Value;
                        long section = views["views"][1]["id"].AsInt64!.Value;
                        await Ok("tag_elements", "{\"view_id\":" + site.PlanId + ",\"categories\":[\"" + site.Spec.TagCategory + "\"]}");
                        await Ok("number_by_rule", "{\"category\":\"wall\",\"prefix\":\"" + site.Spec.Prefix + "\",\"digits\":" + (site.Spec.Code.Length - 1) + ",\"same_code_by\":[\"type\"]}");
                        Assert.Contains("AIchatREVIT: number_by_rule", site.Revit.Committed);
                        if (site.Spec == A)
                        {
                            await Ok("auto_dimension_plan", "{\"view_id\":" + site.PlanId + "}");
                            await Ok("create_text_notes", "{\"view_id\":" + site.PlanId + ",\"notes\":[{\"at\":[500,500],\"text\":\"Ghi chú A\"}]}");
                        }
                        else
                        {
                            JsonValue floor = await Ok("create_floor", "{\"level\":\"Level 1\",\"boundary\":[[0,0],[8000,0],[8000,5000],[0,5000]]}");
                            long floorId = floor["id"].AsInt64 ?? floor["floor"]["id"].AsInt64!.Value;
                            await Ok("create_spot_elevations", "{\"view_id\":" + site.PlanId + ",\"targets\":[{\"element_id\":" + floorId + ",\"at\":[1000,1000]}]}");
                        }

                        JsonValue schedule = await Ok("create_takeoff_schedule", "{\"category\":\"walls\",\"name\":\"Bảng tường\",\"columns\":[{\"field\":\"Mark\"},{\"field\":\"Length\"}]}");
                        long scheduleId = schedule["id"].AsInt64 ?? schedule["schedule"]["id"].AsInt64!.Value;
                        JsonValue codes = await Ok("check_drawing_codes", "{\"schedule_id\":" + scheduleId + ",\"view_ids\":[" + site.PlanId + "]}");
                        Assert.DoesNotContain("\"error\"", codes.ToJson());
                        await Ok("place_on_sheet", "{\"number\":\"" + site.Spec.SheetNumber + "\",\"name\":\"Mặt bằng tầng 1\",\"items\":[{\"view_id\":" + site.PlanId + "},{\"view_id\":" + scheduleId + "}]}");
                        await Ok("place_on_sheet", "{\"number\":\"" + site.Spec.OtherSheet + "\",\"name\":\"Mặt cắt\",\"items\":[{\"view_id\":" + section + "}]}");

                        // Bước 7: tự kiểm, va chạm, lỗi mô hình.
                        JsonValue check = await Ok("check_shop_sheets", "{}");
                        List<string> mine = check["findings"].Items.Where(f => f["sheet"].AsString == site.Spec.SheetNumber).Select(f => f["problem"].AsString!).ToList();
                        Assert.True(mine.Count == 0, check.ToJson());
                        Assert.DoesNotContain("passed", check.ToJson());
                        await Ok("check_3d", "{\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"wall\"]}}");
                        await Ok("check_model", "{}");
                    }

                    // Bước 8: xuất, lần trình, góp ý trên PDF, sửa, lần sửa đúng tờ, xuất lại, sổ.
                    foreach (Site site in sites)
                    {
                        Switch(site);
                        await Ok("read_project_rules", "{}");
                        JsonValue pdfSet = await Ok("export_shop_set", "{\"format\":\"pdf\",\"sheets\":[\"" + site.Spec.OtherSheet + "\",\"" + site.Spec.SheetNumber + "\"]}");
                        Assert.Equal(new[] { site.Spec.OtherSheet, site.Spec.SheetNumber }, pdfSet["sheets"].Items.Select(s => s["number"].AsString!).ToArray());
                        JsonValue dwgSet = await Ok("export_shop_set", "{\"format\":\"dwg\",\"sheets\":[\"" + site.Spec.SheetNumber + "\"],\"layers\":[{\"category\":\"wall\",\"layer\":\"A-WALL\",\"color\":3}]}");
                        Assert.Equal(1, dwgSet["sheets"].Count);
                        await Ok("shop_register", "{\"submit\":{\"sheets\":[\"" + site.Spec.SheetNumber + "\",\"" + site.Spec.OtherSheet + "\"],\"date\":\"2026-12-24\"}}");

                        JsonValue list = await Ok("list_project_files", "{}");
                        long pdfNumber = list["files"].Items.Single(f => f["name"].AsString == "gop-y.pdf")["n"].AsInt64!.Value;
                        JsonValue comments = await Ok("read_project_files", "{\"list_id\":\"" + list["list_id"].AsString + "\",\"numbers\":[" + pdfNumber + "],\"comments_only\":true}");
                        string data = string.Concat(comments["content"].Items.Select(c => c["data"].AsString));
                        Assert.Contains(site.Spec.Comment, data);
                        Assert.Contains("Trang 1", data);
                        var match = System.Text.RegularExpressions.Regex.Match(data, "GY-[0-9A-Za-z-]+");
                        Assert.True(match.Success, data);
                        site.CommentId = match.Value;

                        await Ok("shop_register", "{\"reply\":{\"id\":1,\"result\":\"returned\",\"date\":\"2026-12-28\"}}");
                        await Ok("shop_register", "{\"comments\":{\"id\":1,\"items\":[{\"id\":\"" + site.CommentId + "\",\"sheet\":\"" + site.Spec.SheetNumber
                            + "\",\"page\":1,\"text\":" + JsonValue.From(site.Spec.Comment).ToJson() + "}]}}");
                        await Ok("create_text_notes", "{\"view_id\":" + site.PlanId + ",\"notes\":[{\"at\":[900,900],\"text\":\"Đã sửa\"}]}");
                        JsonValue revision = await Ok("create_revisions", "{\"description\":\"Sửa theo góp ý\",\"sheets\":[\"" + site.Spec.SheetNumber
                            + "\"],\"clouds\":[{\"sheet\":\"" + site.Spec.SheetNumber + "\",\"box\":[[100,100],[200,200]]}]}");
                        Assert.True(revision.HasValue);
                        await Ok("shop_register", "{\"comments\":{\"id\":1,\"items\":[{\"id\":\"" + site.CommentId + "\",\"fixed\":true}]}}");
                        JsonValue revisions = await Ok("list_revisions", "{}");
                        Assert.Equal("1", revisions["current_by_sheet"][site.Spec.SheetNumber].AsString);
                        Assert.True(string.IsNullOrEmpty(revisions["current_by_sheet"][site.Spec.OtherSheet].AsString), revisions.ToJson());
                        JsonValue again = await Ok("export_shop_set", "{\"format\":\"pdf\",\"sheets\":[\"" + site.Spec.SheetNumber + "\"]}");
                        Assert.Equal("1", again["sheets"][0]["rev"].AsString);
                        await Ok("shop_register", "{\"submit\":{\"sheets\":[\"" + site.Spec.SheetNumber + "\"],\"date\":\"2026-12-30\"}}");
                        await Ok("export_shop_register", "{}");
                    }

                    // Sổ từng dự án đúng đáp án, không lẫn nhau; mô hình file này không có gì của dự án kia; file mẫu không đổi.
                    foreach (Site site in sites)
                    {
                        Spec other = site.Spec == A ? B : A;
                        ShopData data = shop.Book(site.Project).Read();
                        Assert.Equal(new[] { site.Spec.SheetNumber, site.Spec.OtherSheet }, data.Sheets.Select(s => s.Number).ToArray());
                        Assert.All(data.Sheets, s => Assert.Equal(site.Spec.Scale, s.Scale));
                        Assert.Equal(2, data.Submissions.Count);
                        Assert.Equal(("returned", string.Empty, "1"), (data.Submissions[0].Result, data.Submissions[0].Sheets[0].Revision, data.Submissions[1].Sheets[0].Revision));
                        ShopComment comment = Assert.Single(data.Submissions[0].Comments);
                        Assert.Equal((site.Spec.Comment, 1, true), (comment.Text, comment.Page, comment.Fixed));
                        string json = data.ToJson();
                        Assert.DoesNotContain(other.SheetNumber, json);
                        Assert.DoesNotContain(other.Comment, json);
                        var marks = site.Revit.Elements.Where(e => e.Category == "Walls").Select(e => e.Params["Mark"].Display()).ToList();
                        Assert.All(marks, m => Assert.Equal(site.Spec.Code, m));
                        Assert.Equal(TestRevitFiles.File("2024"), File.ReadAllBytes(Path.Combine(site.Folder, "mo-hinh", "mau.rvt")));
                        string xlsx = Directory.GetFiles(site.Revit.ExportBaseFolder, "*.xlsx", SearchOption.AllDirectories).Single();
                        using (ZipArchive zip = ZipFile.OpenRead(xlsx))
                        {
                            string all = string.Concat(zip.Entries.Where(e => e.FullName.StartsWith("xl/worksheets/", StringComparison.Ordinal))
                                .Select(e => new StreamReader(e.Open()).ReadToEnd()));
                            Assert.Contains(site.CommentId, all);
                            Assert.DoesNotContain(other.SheetNumber, all);
                        }
                    }

                    Assert.DoesNotContain(rig.Recorded.Entries, e => e.Arguments.Contains(A.Comment) && e.Tool == "shop_register");
                }
                finally
                {
                    second.DeleteExportBaseFolder();
                    rig.Revit.DeleteExportBaseFolder();
                    box.Dispose();
                }
            }
        }

        /// <summary>
        /// Chốt đổi file và từ chối ghi với MỌI lệnh ghi của gói vẽ shop (mẫu thật): đổi file lúc lệnh chờ Revit, đổi file lúc thẻ xác nhận đang mở,
        /// tài liệu không ghi được. Không Transaction, không file xuất, không dữ liệu dự án nào được ghi.
        /// </summary>
        [Fact]
        public void EveryPackWrite_SwitchedFileOrReadOnlyDocument_WritesNothing()
        {
            var writes = ToolCatalog.CreateEverything().Where(t => t.Writes && ToolPacks.Default.IsPackTool(t.Name)).Select(t => t.Name).ToList();
            Assert.True(writes.Count >= 14, string.Join(", ", writes));
            var bad = new List<string>();
            var asked = new List<string>();
            foreach (string name in writes)
            {
                foreach (string how in new[] { "queued", "card", "read_only" })
                {
                    using (var main = new FakeMainThread())
                    {
                        var revit = new FakeRevit { MainThread = main.Thread };
                        string viewing = revit.DocumentKey!;
                        revit.Viewing = () => viewing;
                        var dispatcher = new MainThreadDispatcher<IRevitBackend>(main, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
                        var book = new Tools.VsB1.MemoryShopBook();
                        var log = new RecordingCommandLog();
                        Action? whileQueued = null;
                        main.OnRaise = () =>
                        {
                            whileQueued?.Invoke();
                            dispatcher.Drain(revit);
                        };
                        var confirmation = new SwitchingConfirmation();
                        var tools = new ToolService(dispatcher, new SafetyPolicyGate(confirmation), log: log)
                        {
                            PackContextSource = () => new PackContext(true),
                            ShopBook = () => book,
                            ActiveDocumentKey = () => viewing,
                        };
                        try
                        {
                            Dictionary<string, string> samples = null!;
                            main.RunAndWait(() => samples = Tools.VsB2.PackWriteSamples.All(revit));
                            if (how == "queued")
                            {
                                whileQueued = () => viewing = "doc:other";
                            }
                            else if (how == "card")
                            {
                                confirmation.WhileOpen = () => viewing = "doc:other";
                            }
                            else
                            {
                                revit.Problem = "The document is read-only.";
                            }

                            McpToolResult result = tools.CallToolAsync(name, JsonParser.Parse(samples[name]), CancellationToken.None).GetAwaiter().GetResult();
                            if (how == "card" && confirmation.Count == 0)
                            {
                                continue; // lệnh này không hỏi ở cỡ mẫu: không có thẻ để đổi file
                            }

                            if (how == "card")
                            {
                                asked.Add(name);
                            }

                            bool dataOnly = name == "shop_sheet_list" || name == "shop_register";
                            // Dữ liệu dự án và xuất sổ trình duyệt không đổi mô hình: tài liệu chỉ đọc không cản.
                            if (how == "read_only" && (dataOnly || name.StartsWith("export_", StringComparison.Ordinal)))
                            {
                                continue;
                            }

                            bool exported = Directory.Exists(revit.ExportBaseFolder) && Directory.GetFiles(revit.ExportBaseFolder, "*", SearchOption.AllDirectories).Length > 0;
                            if (!result.IsError || revit.Committed.Count != 0 || book.Writes != 0 || exported)
                            {
                                bad.Add(name + " (" + how + "): " + result.Text);
                            }
                        }
                        finally
                        {
                            dispatcher.Shutdown();
                            revit.DeleteExportBaseFolder();
                        }
                    }
                }
            }

            Assert.True(bad.Count == 0, string.Join("\n", bad));
            Assert.Contains("shop_sheet_list", asked);
            Assert.Contains("shop_register", asked);
        }

        /// <summary>
        /// Lệnh shop trong run_steps: ghi đè mã trong một bước vẫn hỏi (Không thì cả nhóm hoàn tác), Đồng ý thì cả nhóm là MỘT bước Ctrl+Z, xem trước
        /// không ghi gì; dữ liệu dự án và lệnh phát hành không làm bước được.
        /// </summary>
        [Fact]
        public void ShopStepsInRunSteps_AskBeforeOverwriting_UndoAsOne_AndDataCommandsAreNotSteps()
        {
            using (var h = new ToolHarness())
            {
                h.Service.PackContextSource = () => new PackContext(true);
                h.Ok("create_walls", "{\"level\":\"Level 1\",\"polyline\":{\"points\":[[0,0],[8000,0],[8000,5000]]}}");
                h.Ok("number_by_rule", "{\"category\":\"wall\",\"prefix\":\"A\"}");
                string before = h.Revit.Fingerprint();
                int committed = h.Revit.Committed.Count;
                const string steps = "{\"steps\":[{\"tool\":\"create_level\",\"args\":{\"levels\":[{\"elevation_mm\":9000}]}},"
                    + "{\"tool\":\"number_by_rule\",\"args\":{\"category\":\"wall\",\"prefix\":\"B\",\"existing\":\"replace\"}}]}";

                h.Confirmation.Answer = false;
                int asked = h.Confirmation.Asked.Count;
                Assert.Contains("declined", h.Fail("run_steps", steps));
                Assert.Contains(h.Confirmation.Asked.Skip(asked), i => i.IrreversibleWarning != null);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Equal(committed, h.Revit.Committed.Count);

                h.Confirmation.Answer = true;
                h.Ok("run_steps", steps);
                Assert.Equal(committed + 1, h.Revit.Committed.Count);
                Assert.NotEqual(before, h.Revit.Fingerprint());
                Assert.NotNull(h.Revit.Undo());
                Assert.Equal(before, h.Revit.Fingerprint());

                foreach (string tool in new[] { "shop_sheet_list", "shop_register", "create_revisions", "export_shop_set", "export_shop_register" })
                {
                    Assert.True(h.Call("run_steps", "{\"steps\":[{\"tool\":\"create_level\",\"args\":{\"levels\":[{\"elevation_mm\":12000}]}},{\"tool\":\""
                        + tool + "\",\"args\":{}}]}").IsError, tool);
                }

                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        private sealed class SwitchingConfirmation : IUserConfirmation
        {
            public Action? WhileOpen { get; set; }

            public int Count { get; private set; }

            public bool Confirm(WriteIntent intent)
            {
                Count++;
                WhileOpen?.Invoke();
                return true;
            }
        }
    }
}
