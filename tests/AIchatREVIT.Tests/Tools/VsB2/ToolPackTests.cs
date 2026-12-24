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
                _main.OnRaise = () => Dispatcher.Drain(Revit);
                Safety = new SafetyPolicyGate(Confirmation);
                Preview = new PreviewGate(Safety);
                Tools = new ToolService(Dispatcher, Preview, log: Log, packs: packs)
                {
                    PackContextSource = () => new PackContext(session != null ? session.FileBelongsToProject : InProject),
                };
                Provider = McpToolChain.Compose(Tools, new EmptyTools(), inner => session == null ? inner : new ProjectToolProvider(inner, session, Log), Tools);
            }

            public bool InProject { get; set; } = true;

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
        /// thì mô hình không đổi; cho phép thì hỏi cổng đúng một lần và đúng một bước Ctrl+Z mang tên lệnh.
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

                    rig.Preview.StartChatTurn(false);
                    rig.Confirmation.Answer = true;
                    McpToolResult ran = rig.Call(name, sample);
                    Assert.False(ran.IsError, name + ": " + ran.Text);
                    Assert.Equal(ToolNames.TransactionName(name), Assert.Single(rig.Revit.Committed));
                    Assert.Equal(name, rig.Log.Last.Tool);
                }
            }
        }

        private sealed class NoConsent : IProjectReadConsent
        {
            public bool Ask(ProjectReadQuestion question, CancellationToken cancel) => false;
        }
    }
}
