using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Skills;
using AIchatREVIT.Tests.Skills;
using AIchatREVIT.Tests.NghiemThu;
using AIchatREVIT.Tests.Projects;
using AIchatREVIT.Tests.Tools.Nc0;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.VsB2
{
    /// <summary>
    /// Việc B2: chỗ cắm gói lệnh. Gói GIẢ cắm vào thì lệnh hiện ra và chạy qua đủ cổng an toàn, nhật ký, xem trước, run_steps; gỡ ra (hoặc file
    /// không thuộc dự án) thì <c>tools/list</c> giống từng ký tự khi không có gói.
    /// </summary>
    public sealed class ToolPackTests
    {
        private const string FakeCount = "fake_count_levels";
        private const string FakeCreate = "fake_create_levels";

        private static IToolGroup FakeGroup() => new ToolGroup("fake-levels",
            new ToolEntry(FakeCount, "Đếm tầng (gói giả)", () => new ToolSpec(FakeCount, "Fake pack: count levels.", new ObjectSchema(), false, false,
                args => context => (JsonValue)JsonValue.NewObject().Add("count", context.Levels.Count))),
            new ToolEntry(FakeCreate, "Tạo tầng (gói giả)", CreateSpec));

        private static ToolSpec CreateSpec()
        {
            var schema = new ObjectSchema()
                .Required("names", new ArraySchema("Level names.", Schema.Name("Name."), 1, 200))
                .Optional("at", Schema.Point("Unused point, only to exercise the compact schema."));
            return new ToolSpec(FakeCreate, "Fake pack: create levels.", schema, true, false, args =>
            {
                List<string> names = args["names"].Items.Select(i => i.AsString!).ToList();
                return context =>
                {
                    var intent = new WriteIntent(FakeCreate, names.Count, false, "Tạo " + names.Count + " tầng.");
                    WriteOutcome<List<long>> outcome = context.Write(intent, writer =>
                        names.Select((n, i) => writer.CreateLevel(context.Units.Mm(3000 * (i + 2)), n, false).Id).ToList());
                    JsonValue list = JsonValue.NewArray();
                    foreach (long id in outcome.Value)
                    {
                        list.Append(JsonValue.From(id));
                    }

                    return JsonValue.NewObject().Add("ids", list);
                };
            });
        }

        private static ToolPackRegistry Fake(Func<PackContext, bool>? condition = null) => new ToolPackRegistry(new ToolPack("fake", "Gói giả",
            new[] { FakeGroup() }, condition ?? (c => c.FileBelongsToProject), guidance: "Fake guidance.",
            steps: new[] { PackStep.Create(FakeCreate, "tầng giả") }));

        private sealed class Rig : IDisposable
        {
            private readonly FakeMainThread _main = new FakeMainThread();

            public Rig(ToolPackRegistry packs, ProjectSession? session = null)
            {
                Revit = new FakeRevit { MainThread = _main.Thread };
                Dispatcher = new MainThreadDispatcher<IRevitBackend>(_main, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(20));
                _main.OnRaise = () =>
                {
                    WhileWaiting?.Invoke();
                    Dispatcher.Drain(Revit);
                };
                Safety = new SafetyPolicyGate(Confirmation);
                Preview = new PreviewGate(Safety);
                Tools = new ToolService(Dispatcher, Preview, log: Log, packs: packs)
                {
                    PackContextSource = () => new PackContext(session != null ? session.FileBelongsToProject : InProject),
                    PackFileStamp = () => session != null ? session.FileStamp : Stamp,
                    ShopBook = () => Book,
                };
                Provider = McpToolChain.Compose(Tools, new EmptyTools(), inner => session == null ? inner : new ProjectToolProvider(inner, session, Log), Tools);
            }

            public VsB1.MemoryShopBook Book { get; } = new VsB1.MemoryShopBook();

            public bool InProject { get; set; } = true;

            public string Stamp { get; set; } = "a.rvt";

            /// <summary>Việc xảy ra giữa lúc lệnh được nhận và lúc Revit chạy nó.</summary>
            public Action? WhileWaiting { get; set; }

            public FakeRevit Revit { get; }

            public MainThreadDispatcher<IRevitBackend> Dispatcher { get; }

            public FakeConfirmation Confirmation { get; } = new FakeConfirmation();

            public RecordingCommandLog Log { get; } = new RecordingCommandLog();

            public SafetyPolicyGate Safety { get; }

            public PreviewGate Preview { get; }

            public ToolService Tools { get; }

            public IMcpToolProvider Provider { get; }

            public McpToolResult Call(string tool, string arguments) =>
                Provider.CallToolAsync(tool, JsonParser.Parse(arguments), CancellationToken.None).GetAwaiter().GetResult();

            public string List() => string.Join("\n", Provider.ListTools().Select(t => t.ToJson().ToJson()));

            public string[] Names() => Provider.ListTools().Select(t => t.Name).ToArray();

            public void Dispose()
            {
                Dispatcher.Shutdown();
                _main.Dispose();
                Revit.DeleteExportBaseFolder();
            }
        }

        private sealed class EmptyTools : IMcpToolProvider
        {
            public IReadOnlyList<McpToolDefinition> ListTools() => new McpToolDefinition[0];

            public Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation) =>
                Task.FromResult(McpToolResult.Error("none"));
        }

        private static string CoreList()
        {
            using (var rig = new Rig(ToolPackRegistry.Empty))
            {
                return rig.List();
            }
        }

        private static string Names(int count) => "{\"names\":[" + string.Join(",", Enumerable.Range(1, count).Select(i => "\"G" + i + "\"")) + "]}";

        [Fact]
        public void PluggingAPackIn_ShowsItsTools_OnlyWhenActive_AndUnpluggingLeavesTheCoreUnchanged()
        {
            string core = CoreList();
            using (var rig = new Rig(Fake()))
            {
                rig.InProject = false;
                Assert.Equal(core, rig.List()); // cắm mà chưa bật: giống từng ký tự

                rig.InProject = true;
                Assert.Contains(FakeCount, rig.Names());
                Assert.Contains(FakeCreate, rig.Names());
                JsonValue runSteps = rig.Provider.ListTools().Single(t => t.Name == "run_steps").InputSchema;
                Assert.Contains(FakeCreate, runSteps.ToJson());
                Assert.DoesNotContain(FakeCount, runSteps.ToJson()); // lệnh đọc không làm bước được
                JsonValue at = rig.Provider.ListTools().Single(t => t.Name == FakeCreate).InputSchema["properties"]["at"];
                Assert.Equal("array", at["type"].AsString); // lệnh của gói luôn khai gọn, không cần ToolSearch

                rig.InProject = false;
                Assert.Equal(core, rig.List());
            }

            Assert.Equal(core, CoreList()); // gỡ ra: lõi không đổi
        }

        [Fact]
        public void TheShippedPacks_AreInvisibleWithoutAProject()
        {
            using (var rig = new Rig(ToolPacks.Default))
            {
                rig.InProject = false;
                Assert.Equal(CoreList(), rig.List());
            }
        }

        [Fact]
        public void PackElementKinds_WorkOnlyWhileThePackIsActive()
        {
            var parking = new ElementCategoryDef("fake_parking", "fake_parkings", "chỗ đỗ (giả)", new[] { "OST_Parking" });
            var packs = new ToolPackRegistry(new ToolPack("fake", "Gói giả", new[] { FakeGroup() }, c => c.FileBelongsToProject, elementKinds: new[] { parking }));
            using (var rig = new Rig(packs))
            {
                Assert.False(rig.Call(ToolNames.ListElements, "{\"category\":\"fake_parking\"}").IsError);
                rig.InProject = false;
                Assert.True(rig.Call(ToolNames.ListElements, "{\"category\":\"fake_parking\"}").IsError);
            }
        }

        [Fact]
        public async Task OnDemandSwitch_ListsPackToolsAsLazy_AndNamesThemInTheInstructions()
        {
            using (var rig = new Rig(Fake()))
            {
                var options = new McpServerOptions
                {
                    Instructions = "EAGER",
                    OnDemandInstructions = OnDemandTools.Instructions + PackInstructions.OnDemandSuffix(rig.Tools.Packs),
                    AlwaysLoadTools = OnDemandTools.CoreSet,
                };
                var protocol = new McpProtocol(rig.Provider, options);
                McpResponse list = await protocol.HandleAsync(new McpRequest("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\"}", onDemand: true), CancellationToken.None);
                JsonValue tool = JsonParser.Parse(list.Body!)["result"]["tools"].Items.Single(t => t["name"].AsString == FakeCreate);
                Assert.True(tool["_meta"].IsMissing);
                McpResponse init = await protocol.HandleAsync(new McpRequest(
                    "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"initialize\",\"params\":{}}", onDemand: true), CancellationToken.None);
                Assert.Contains(FakeCreate, init.Body);
            }
        }

        /// <summary>Lõi không biết gói cụ thể: ngoài chỗ đăng ký, mã lõi không nhắc gói nào; add-in đặt ngữ cảnh và lớp gói.</summary>
        [Fact]
        public void Wiring_OnlyTheRegistryNamesAPack_AndTheAddinSetsTheContext()
        {
            string core = RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core");
            foreach (string file in System.IO.Directory.GetFiles(core, "*.cs", System.IO.SearchOption.AllDirectories))
            {
                if (!file.EndsWith("ToolPacks.cs", StringComparison.Ordinal) && !file.Contains("obj"))
                {
                    Assert.DoesNotContain("ToolPacks.Shop", System.IO.File.ReadAllText(file));
                }
            }

            string host = System.IO.File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "McpHost.cs"));
            Assert.Contains("tools.PackContextSource = () => new PackContext(ProjectHost.Session?.FileBelongsToProject == true)", host);
            Assert.Contains("packs: tools", host);
            Assert.Contains("PackInstructions.Suffix(tools.Packs)", host);
            Assert.Contains("PackInstructions.OnDemandSuffix(tools.Packs)", host);
        }

        [Fact]
        public void StepsThatCannotBeSteps_AreRejectedWhenTheServiceIsBuilt()
        {
            var packs = new ToolPackRegistry(new ToolPack("fake", "Gói giả", new[] { FakeGroup() }, _ => true, steps: new[] { PackStep.Edit(FakeCount) }));
            using (var h = new ToolHarness())
            {
                Assert.Throws<InvalidOperationException>(() => new ToolService(h.Dispatcher, h.Gate, packs: packs));
            }
        }

        [Fact]
        public async Task HiddenTool_IsRefused_WithTheReason_AlsoOverTheProtocol_AndAsARunStepsStep()
        {
            using (var rig = new Rig(Fake()))
            {
                rig.InProject = false;
                McpToolResult direct = await rig.Tools.CallToolAsync(FakeCreate, JsonParser.Parse(Names(1)), CancellationToken.None);
                Assert.True(direct.IsError);
                Assert.Contains("create or choose a project", direct.Text);
                Assert.Equal(CommandOutcome.Refused, rig.Log.Last.Outcome);

                McpResponse reply = await new McpProtocol(rig.Provider).HandleAsync(new McpRequest(
                    "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"" + FakeCreate + "\",\"arguments\":{}}}"), CancellationToken.None);
                Assert.Contains("create or choose a project", reply.Body);
                Assert.Contains("isError", reply.Body);

                McpToolResult step = rig.Call("run_steps", "{\"steps\":[{\"tool\":\"" + FakeCreate + "\",\"args\":" + Names(1) + "},{\"tool\":\"create_level\",\"args\":{\"levels\":[{\"elevation_mm\":9000}]}}]}");
                Assert.True(step.IsError, step.Text);
                Assert.Empty(rig.Revit.Committed);

                string unknown = (await rig.Tools.CallToolAsync("no_such_tool", JsonValue.NewObject(), CancellationToken.None)).Text;
                Assert.DoesNotContain(FakeCreate, unknown);
            }
        }

        [Fact]
        public void PackWrite_GoesThroughTheGate_TheLog_AndOneUndoStep()
        {
            using (var rig = new Rig(Fake()))
            {
                McpToolResult ok = rig.Call(FakeCreate, Names(2));
                Assert.False(ok.IsError, ok.Text);
                Assert.Equal("AIchatREVIT: " + FakeCreate, Assert.Single(rig.Revit.Committed));
                Assert.Equal(CommandOutcome.Success, rig.Log.Last.Outcome);
                Assert.Equal(FakeCreate, rig.Log.Last.Tool);
                Assert.Empty(rig.Confirmation.Asked);

                rig.Confirmation.Answer = false;
                McpToolResult refused = rig.Call(FakeCreate, Names(SafetyLimits.ConfirmAboveElementCount + 1));
                Assert.True(refused.IsError);
                Assert.Single(rig.Confirmation.Asked);
                Assert.Single(rig.Revit.Committed);
                Assert.Equal(CommandOutcome.DeclinedByUser, rig.Log.Last.Outcome);
            }
        }

        [Fact]
        public void PackWrite_IsRefusedInPreview_AndRunsInRunSteps_WithOnePlan()
        {
            string steps = "{\"steps\":[{\"tool\":\"" + FakeCreate + "\",\"args\":{\"names\":[\"A\",\"B\"]}},"
                + "{\"tool\":\"create_level\",\"args\":{\"levels\":[{\"elevation_mm\":20000}]}}]}";
            using (var rig = new Rig(Fake()))
            {
                rig.Preview.StartChatTurn(true);
                Assert.True(rig.Call(FakeCreate, Names(1)).IsError);
                Assert.True(rig.Call("run_steps", steps).IsError);
                Assert.Empty(rig.Revit.Committed);
                Assert.Contains(rig.Preview.TakeIntents(), i => i.ToolName == FakeCreate);

                rig.Preview.StartChatTurn(false);
                McpToolResult ran = rig.Call("run_steps", steps);
                Assert.False(ran.IsError, ran.Text);
                Assert.Contains("run_steps", Assert.Single(rig.Revit.Committed));
            }
        }

        [Fact]
        public void PackWrite_WaitsForTheProjectRules_LikeEveryCoreWrite()
        {
            using (var box = new ProjectSandbox())
            {
                string id = box.Store.Create("Nhà A", box.Folder).Id;
                AIchatREVIT.Chat.History.ProjectIdentity file = ProjectSandbox.Identity("C:\\du-an\\nha.rvt");
                var session = new ProjectSession(box.Store, new ProjectDocumentReader(), new NoConsent(), _ => { }, true);
                session.SetActiveFile(file);
                using (var rig = new Rig(Fake(), session))
                {
                    Assert.DoesNotContain(FakeCreate, rig.Names()); // chưa gắn dự án
                    box.Store.BindFile(id, file);
                    box.Rules.Create(id, "Quy chuẩn", "Tường 220.");
                    Assert.Contains(FakeCreate, rig.Names());
                    Assert.Contains(ProjectToolProvider.ReadRulesName, rig.Names());

                    McpToolResult early = rig.Call(FakeCreate, Names(1));
                    Assert.True(early.IsError);
                    Assert.Contains("read_project_rules", early.Text);
                    Assert.Empty(rig.Revit.Committed);

                    Assert.False(rig.Call(ProjectToolProvider.ReadRulesName, "{}").IsError);
                    McpToolResult later = rig.Call(FakeCreate, Names(1));
                    Assert.False(later.IsError, later.Text);
                }
            }
        }

        [Fact]
        public void Instructions_TellTheAssistantHowToAsk_AndNameEveryPackTool()
        {
            ToolPackRegistry packs = Fake();
            Assert.Contains("create or choose a project", PackInstructions.Suffix(packs));
            Assert.Contains("Fake guidance.", PackInstructions.Suffix(packs));
            Assert.Contains(FakeCreate, OnDemandTools.Instructions + PackInstructions.OnDemandSuffix(packs));
            Assert.Contains(FakeCount, OnDemandTools.Instructions + PackInstructions.OnDemandSuffix(packs));
            Assert.True((OnDemandTools.Instructions + PackInstructions.OnDemandSuffix(packs)).Length <= ToolListBudget.DescriptionMax);
        }

        [Fact]
        public void Registry_RejectsBadPacks()
        {
            Assert.Throws<ArgumentException>(() => new ToolPackRegistry(Fake().Packs[0], Fake().Packs[0]));
            Assert.Throws<ArgumentException>(() => new ToolPack("fake", "x", new[] { new ToolGroup("other-x") }, _ => true));
            Assert.Throws<ArgumentException>(() => new ToolPack("fake", "x", new[] { FakeGroup() }, _ => true, steps: new[] { PackStep.Edit("delete_elements") }));
            // Lệnh của gói trùng tên lệnh lõi: lỗi ngay lúc dựng.
            var clash = new ToolPackRegistry(new ToolPack("fake", "x", new[] { new ToolGroup("fake-x", new ToolEntry(ToolNames.ListLevels, "x", () => CreateSpec())) }, _ => true));
            Assert.Throws<InvalidOperationException>(() => ToolCatalog.Create(clash));
        }

        /// <summary>
        /// Trần chữ: lõi (không gói) giữ trần cũ (các test cũ); mỗi gói đã đăng ký có trần riêng; danh sách ĐẦY ĐỦ khi bật gói (lõi + Skill vẽ +
        /// hỏi đáp + thư mục dự án + gói) không quá trần tổng.
        /// </summary>
        [Fact]
        public void Budgets_EachPackAndTheWholeListInAProjectFile()
        {
            using (var h = new ToolHarness())
            using (var skills = new SkillSandbox())
            using (var box = new ProjectSandbox())
            {
                var file = ProjectSandbox.Identity("C:\\du-an\\nha.rvt");
                var session = new ProjectSession(box.Store, new ProjectDocumentReader(), new NoConsent(), _ => { }, true);
                session.SetActiveFile(file);
                box.Store.BindFile(box.Store.Create("Nhà A", box.Folder).Id, file);
                IReadOnlyList<McpToolDefinition> tools = McpToolChain.Compose(
                    new CompositeToolProvider(h.Service, new CommandLoggedTools(new SkillToolProvider(skills.Library()), h.Log)),
                    new CommandLoggedTools(new UserDialogTools(new QuestionBroker("x"), new ChoiceLog()), h.Log),
                    inner => new ProjectToolProvider(inner, session, h.Log), h.Service).ListTools();
                Assert.Contains(tools, t => t.Name == ProjectToolProvider.ListFilesName);
                foreach (ToolPack pack in ToolPacks.Default.Packs)
                {
                    int size = tools.Where(t => pack.ToolNames.Contains(t.Name)).Sum(t => t.ToJson().ToJson().Length);
                    Assert.True(size <= ToolListBudget.PackMax, "gói " + pack.Code + ": " + size);
                }

                int total = tools.Sum(t => t.ToJson().ToJson().Length);
                // File chưa thuộc dự án nào: lõi kể cả lệnh skill và hỏi đáp vẫn dưới trần cũ 110 000.
                var packNames = new HashSet<string>(ToolPacks.Default.Packs.SelectMany(p => p.ToolNames));
                int outsideProject = tools.Where(t => !packNames.Contains(t.Name) && !ProjectToolProvider.IsProjectTool(t.Name)).Sum(t => t.ToJson().ToJson().Length);
                Assert.True(outsideProject <= ToolListBudget.EagerAllMax, "lõi: " + outsideProject);
                Assert.True(total <= ToolListBudget.ActiveTotalMax, "tổng khi bật: " + total);
            }
        }

        /// <summary>Lệnh của gói đi cùng add-in phải có tên tiếng Việt, mô tả tiếng Anh ngắn, không tham số tắt hỏi, và lệnh ghi phải có mẫu.</summary>
        [Fact]
        public void EveryShippedPackTool_FollowsTheRulesOfCoreTools()
        {
            var core = ToolCatalog.CreateAll().Select(t => t.Name).ToHashSet();
            foreach (ToolSpec tool in ToolCatalog.CreateEverything().Where(t => !core.Contains(t.Name)))
            {
                Assert.True(tool.Description.Length <= ToolListBudget.DescriptionMax, tool.Name);
                Assert.DoesNotContain(tool.Description, c => c > 0x2000 && c != '…');
                Assert.False(tool.Destructive, tool.Name + ": lệnh của gói không được xoá");
                if (tool.Writes)
                {
                    Assert.Contains(tool.Name, PackWriteSamples.All(new FakeRevit()).Keys);
                }
            }
        }

        /// <summary>
        /// Mọi lệnh ghi của gói đi cùng add-in qua đúng các cửa của lệnh lõi: xem trước chặn trước khi hỏi và trước Transaction; cổng từ chối
        /// thì mô hình không đổi; cho phép thì hỏi cổng đúng một lần và đúng một bước Ctrl+Z mang tên lệnh. Riêng lệnh chỉ ghi DỮ LIỆU DỰ ÁN (vẽ
        /// shop B1: danh sách tờ, sổ trình duyệt) không đổi mô hình nên không có bước Ctrl+Z: thay vào đó cổng phải hỏi khách trước khi ghi.
        /// </summary>
        [Fact]
        public void EveryShippedPackWriteTool_IsRefusedInPreview_AndGoesThroughTheGate()
        {
            var writes = ToolCatalog.CreateEverything().Where(t => t.Writes && ToolPacks.Default.IsPackTool(t.Name)).Select(t => t.Name).ToList();
            foreach (string name in writes)
            {
                using (var rig = new Rig(ToolPacks.Default))
                {
                    string sample = PackWriteSamples.All(rig.Revit)[name];
                    rig.Preview.StartChatTurn(true);
                    Assert.True(rig.Call(name, sample).IsError, name);
                    Assert.Empty(rig.Revit.Committed);
                    Assert.Empty(rig.Confirmation.Asked);
                    Assert.Equal(0, rig.Book.Writes);
                    bool dataOnly = name == "shop_sheet_list" || name == "shop_register";
                    if (dataOnly)
                    {
                        rig.Preview.StartChatTurn(false);
                        rig.Confirmation.Answer = false;
                        Assert.True(rig.Call(name, sample).IsError, name);
                        Assert.Equal(0, rig.Book.Writes);
                        Assert.Equal(CommandOutcome.DeclinedByUser, rig.Log.Last.Outcome);
                    }

                    rig.Preview.StartChatTurn(false);
                    rig.Confirmation.Answer = true;
                    int asked = rig.Confirmation.Asked.Count;
                    McpToolResult ran = rig.Call(name, sample);
                    Assert.False(ran.IsError, name + ": " + ran.Text);
                    if (dataOnly)
                    {
                        Assert.Empty(rig.Revit.Committed);
                        Assert.Equal(asked + 1, rig.Confirmation.Asked.Count);
                        Assert.True(rig.Confirmation.Asked[asked].IsProjectData);
                        Assert.Equal(1, rig.Book.Writes);
                    }
                    else
                    {
                        Assert.Equal(ToolNames.TransactionName(name), Assert.Single(rig.Revit.Committed));
                    }

                    Assert.Equal(name, rig.Log.Last.Tool);
                }
            }
        }

        /// <summary>Khách đổi file Revit trong lúc lệnh của gói đang chờ Revit: không chạy trên file kia. Lệnh lõi giữ như trước.</summary>
        [Theory]
        [InlineData(FakeCreate, false)]
        [InlineData(FakeCount, false)]
        [InlineData("run_steps", false)]
        [InlineData("create_level", true)]
        public void SwitchingTheFile_WhileAPackCommandWaits_RefusesIt(string tool, bool runs)
        {
            using (var rig = new Rig(Fake()))
            {
                rig.WhileWaiting = () => rig.Stamp = "b.rvt";
                string args = tool == FakeCount ? "{}"
                    : tool == "create_level" ? "{\"levels\":[{\"elevation_mm\":9000}]}"
                    : tool == "run_steps" ? "{\"steps\":[{\"tool\":\"" + FakeCreate + "\",\"args\":" + Names(1) + "},{\"tool\":\"create_level\",\"args\":{\"levels\":[{\"elevation_mm\":9000}]}}]}"
                    : Names(1);
                McpToolResult result = rig.Call(tool, args);
                Assert.Equal(runs, !result.IsError);
                Assert.Equal(runs ? 1 : 0, rig.Revit.Committed.Count);
                if (!runs)
                {
                    Assert.Contains("another Revit file", result.Text);
                    Assert.Equal(CommandOutcome.Refused, rig.Log.Last.Outcome);
                }
            }
        }

        [Fact]
        public void APackWhoseConditionThrows_IsOff_WithoutTurningOffTheOthers()
        {
            var good = Fake().Packs[0];
            var bad = new ToolPack("bad", "Gói hỏng", new[] { new ToolGroup("bad-x", new ToolEntry("bad_count", "x",
                () => new ToolSpec("bad_count", "x", new ObjectSchema(), false, false, args => context => JsonValue.NewObject()))) },
                _ => throw new InvalidOperationException("điều kiện hỏng"));
            using (var rig = new Rig(new ToolPackRegistry(bad, good)))
            {
                Assert.Contains(FakeCreate, rig.Names());
                Assert.DoesNotContain("bad_count", rig.Names());
                Assert.True(rig.Call("bad_count", "{}").IsError);
                Assert.False(rig.Call(FakeCreate, Names(1)).IsError);
            }
        }

        private static ToolPackRegistry OneTool(string name, bool writes, bool destructive, bool step = false) =>
            new ToolPackRegistry(new ToolPack("fake", "x", new[] { new ToolGroup("fake-x", new ToolEntry(name, "x",
                () => new ToolSpec(name, "x", new ObjectSchema(), writes, destructive, args => context => JsonValue.NewObject()))) },
                _ => true, steps: step ? new[] { PackStep.Create(name, "x") } : null));

        [Fact]
        public void PacksThatBreakTheRules_AreRejected_WhenTheAddinStarts()
        {
            using (var h = new ToolHarness())
            {
                // Lệnh phá trong gói (dù không khai làm bước).
                Assert.Throws<InvalidOperationException>(() => new ToolService(h.Dispatcher, h.Gate, packs: OneTool("fake_wipe", true, true)));
                // Lệnh xuất làm bước run_steps: lượt chạy thử sẽ ghi file thật.
                Assert.Throws<InvalidOperationException>(() => new ToolService(h.Dispatcher, h.Gate, packs: OneTool("export_fake", true, false, step: true)));
                // Trùng tên loại phần tử giữa lõi và gói, hay giữa hai gói.
                var parking = new ElementCategoryDef("fake_parking", "fake_parkings", "chỗ đỗ (giả)", new[] { "OST_Parking" });
                var wall = new ElementCategoryDef("wall", "walls", "tường giả", new[] { "OST_Parking" });
                ToolPack Kinds(string code, ElementCategoryDef kind) => new ToolPack(code, code, new IToolGroup[0], _ => true, elementKinds: new[] { kind });
                Assert.Throws<ArgumentException>(() => new ToolService(h.Dispatcher, h.Gate, packs: new ToolPackRegistry(Kinds("p1", wall))));
                Assert.Throws<ArgumentException>(() => new ToolService(h.Dispatcher, h.Gate, packs: new ToolPackRegistry(Kinds("p1", parking), Kinds("p2", parking))));
            }

            // Trùng tên lệnh đọc skill / hỏi đáp: sẽ che mất lệnh kia.
            using (var rig = new ToolHarness())
            {
                var tools = new ToolService(rig.Dispatcher, rig.Gate, packs: OneTool("ask_user", false, false));
                var dialogs = new CommandLoggedTools(new UserDialogTools(new QuestionBroker("x"), new ChoiceLog()), rig.Log);
                Assert.Throws<InvalidOperationException>(() => new PackToolProvider(new CompositeToolProvider(tools, dialogs), tools));
            }
        }

        [Fact]
        public void ShippedPackNames_DoNotClashWithSkillDialogOrProjectTools_AndInstructionsFit()
        {
            string[] reserved = { "list_skills", "read_skill", "ask_user", "record_choice", ProjectToolProvider.ListFilesName,
                ProjectToolProvider.ReadFilesName, ProjectToolProvider.ProposeIdeasName, ProjectToolProvider.ReadRulesName };
            foreach (ToolPack pack in ToolPacks.Default.Packs)
            {
                Assert.Empty(pack.ToolNames.Intersect(reserved));
            }

            string host = System.IO.File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "McpHost.cs"));
            Assert.Contains("tools.PackFileStamp = () => ProjectHost.Session?.FileStamp", host);
            int start = host.IndexOf("const string ServerInstructions", StringComparison.Ordinal);
            string declaration = host.Substring(start, host.IndexOf(';', host.IndexOf("Revit.\"", start, StringComparison.Ordinal)) - start);
            int server = System.Text.RegularExpressions.Regex.Matches(declaration, "\"([^\"]*)\"").Cast<System.Text.RegularExpressions.Match>().Sum(m => m.Groups[1].Length);
            Assert.InRange(server, 100, 4096);
            // Claude Code cắt lời dặn quá 4 096 ký tự: kiểm với gói thật (khi A5… thêm lệnh và lời dặn).
            Assert.InRange(server + PackInstructions.Suffix(ToolPacks.Default).Length, 0, ToolListBudget.DescriptionMax);
            Assert.InRange((OnDemandTools.Instructions + PackInstructions.OnDemandSuffix(ToolPacks.Default)).Length, 0, ToolListBudget.DescriptionMax);
        }

        [Fact]
        public void AsksRoom_FollowsTheCatalog()
        {
            Assert.True(ToolPacks.AsksRoom("OST_Doors"));
            Assert.True(ToolPacks.AsksRoom("OST_Windows"));
            Assert.False(ToolPacks.AsksRoom("OST_Walls"));
            Assert.False(ToolPacks.AsksRoom(null));
        }

        private sealed class NoConsent : IProjectReadConsent
        {
            public bool Ask(ProjectReadQuestion question, CancellationToken cancel) => false;
        }
    }
}
