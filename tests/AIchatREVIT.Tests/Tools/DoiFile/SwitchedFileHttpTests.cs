using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Skills;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tests.Projects;
using AIchatREVIT.Tests.Skills;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.DoiFile
{
    /// <summary>
    /// Test độc lập: đổi file trong lúc lệnh chờ, qua đường thật nhất chạy được không cần Revit (MCP HTTP → các lớp bọc như McpHost → hàng đợi →
    /// cổng an toàn + xem trước → thẻ xác nhận thật). Hai Revit giả là hai file.
    /// </summary>
    public sealed class SwitchedFileHttpTests : IDisposable
    {
        private const string PackCreate = "kiem_create_levels";

        private readonly FakeMainThread _main = new FakeMainThread();
        private readonly MainThreadDispatcher<IRevitBackend> _dispatcher;
        private readonly ApprovalCardViewModel _card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
        private readonly RecordingCommandLog _log = new RecordingCommandLog();
        private readonly PreviewGate _gate;
        private readonly ToolService _service;
        private readonly ToolProgressHub _progress = new ToolProgressHub();
        private readonly ProjectSandbox _projects = new ProjectSandbox();
        private readonly SkillSandbox _skills = new SkillSandbox();
        private readonly McpHttpServer _server;
        private readonly FakeRevit _a;
        private readonly FakeRevit _b;
        private volatile FakeRevit _viewingNow = null!;
        private volatile Action? _whileQueuedNow;

        private FakeRevit _viewing
        {
            get => _viewingNow;
            set => _main.WhenIdle(() => _viewingNow = value, () => _card.HasPendingCard);
        }

        private Action? _whileQueued
        {
            get => _whileQueuedNow;
            set => _main.WhenIdle(() => _whileQueuedNow = value, () => _card.HasPendingCard);
        }

        public SwitchedFileHttpTests()
        {
            _a = new FakeRevit { MainThread = _main.Thread };
            _b = new FakeRevit { MainThread = _main.Thread };
            _viewing = _a;
            _a.Viewing = _b.Viewing = () => _viewing.DocumentKey;
            _dispatcher = new MainThreadDispatcher<IRevitBackend>(_main, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
            _main.OnRaise = () =>
            {
                _whileQueued?.Invoke();
                _dispatcher.Drain(_viewing);
            };
            var approvals = new ApprovalBroker(TimeSpan.FromSeconds(30));
            approvals.Attach(_card, () => true);
            _gate = new PreviewGate(new SafetyPolicyGate(approvals));
            var packs = new ToolPackRegistry(new ToolPack("kiem", "Gói kiểm", new[] { PackGroup() }, c => c.FileBelongsToProject,
                guidance: "Test pack.", steps: new[] { PackStep.Create(PackCreate, "tầng thử") }));
            _service = new ToolService(_dispatcher, _gate, log: _log, progress: _progress, packs: packs)
            {
                ActiveDocumentKey = () => _viewing.DocumentKey,
                PackContextSource = () => new PackContext(true),
                PackFileStamp = () => "stamp", // dấu cũ của gói đứng yên: chỉ chốt mới chặn được
            };

            var session = new ProjectSession(_projects.Store, new ProjectDocumentReader(), new NoConsent(), _ => { }, true);
            AIchatREVIT.Chat.History.ProjectIdentity file = ProjectSandbox.Identity("C:\\du-an\\nha.rvt");
            session.SetActiveFile(file);
            string id = _projects.Store.Create("Nhà A", _projects.Folder).Id;
            _projects.Store.BindFile(id, file);
            IMcpToolProvider chain = McpToolChain.Compose(
                new CompositeToolProvider(_service, new CommandLoggedTools(new SkillToolProvider(_skills.Library()), _log)),
                new CommandLoggedTools(new UserDialogTools(new QuestionBroker("x"), new ChoiceLog()), _log),
                all => new ProjectToolProvider(all, session, _log), _service);
            _server = new McpHttpServer(chain, McpToken.FromValue(RawHttp.Token), new McpServerOptions());
            _server.Start();
        }

        public void Dispose()
        {
            _server.Dispose();
            _card.DeclineAll();
            _dispatcher.Shutdown();
            _main.Dispose();
            _a.DeleteExportBaseFolder();
            _b.DeleteExportBaseFolder();
            _projects.Dispose();
        }

        [Fact]
        public async Task EverySampleAndPackWrite_SwitchedWhileQueued_NothingWrittenOrExported()
        {
            Dictionary<string, string> samples = Samples();
            samples.Add(PackCreate, "{\"names\":[\"G1\"]}");
            Assert.Contains(samples.Keys, k => k.StartsWith("export_", StringComparison.Ordinal));
            Assert.Contains("delete_elements", samples.Keys);
            Assert.Contains("run_steps", samples.Keys);
            string before = State();
            var bad = new List<string>();
            foreach (KeyValuePair<string, string> sample in samples)
            {
                _viewing = _a;
                _whileQueued = () => _viewing = _b;
                (bool error, string text) = await Call(sample.Key, sample.Value);
                if (!error || !text.Contains("switched to another Revit file") || _log.Last.Outcome != CommandOutcome.Refused || _log.Last.Tool != sample.Key
                    || State() != before)
                {
                    bad.Add(sample.Key + ": " + text);
                }
            }

            Assert.Empty(bad);
            Assert.Empty(_a.Committed);
            Assert.Empty(_b.Committed);
            Assert.False(_card.IsOpen);
        }

        [Theory]
        [InlineData("delete_elements")]
        [InlineData("export_ifc")]
        [InlineData("run_steps")]
        [InlineData(PackCreate)]
        public async Task SwitchedWhileTheRealCardIsOpen_ThenAccepted_NothingWrittenOrExported(string tool)
        {
            string arguments;
            if (tool == "delete_elements")
            {
                (bool failed, string made) = await Call("create_grids", Grid);
                Assert.False(failed, made);
                arguments = "{\"element_ids\":[" + JsonParser.Parse(made)["grids"].Items.First()["id"].ToJson() + "]}";
            }
            else if (tool == "run_steps")
            {
                arguments = "{\"steps\":[{\"tool\":\"create_walls\",\"args\":{\"level\":\"Level 1\",\"segments\":["
                    + string.Join(",", Enumerable.Range(1, 60).Select(i => "{\"start\":[0," + (40000 + i * 1000) + "],\"end\":[5000," + (40000 + i * 1000) + "]}"))
                    + "]}},{\"tool\":\"create_level\",\"args\":{\"levels\":[{\"name\":\"T9\",\"elevation_mm\":30000}]}}]}";
            }
            else if (tool == PackCreate)
            {
                Assert.False((await Call(ProjectToolProvider.ReadRulesName, "{}")).Error);
                arguments = "{\"names\":[" + string.Join(",", Enumerable.Range(1, 60).Select(i => "\"G" + i + "\"")) + "]}";
            }
            else
            {
                arguments = Samples()[tool];
            }

            string before = State();
            int committed = _a.Committed.Count;
            Task<(bool Error, string Text)> call = Call(tool, arguments);
            Assert.True(SpinWait.SpinUntil(() => _card.IsOpen || call.IsCompleted, TimeSpan.FromSeconds(30)));
            Assert.True(_card.IsOpen, "không có thẻ: " + (call.IsCompleted ? call.Result.Text : string.Empty));
            _viewing = _b;
            _card.Choose(0); // Đồng ý

            (bool error, string text) = await call;
            Assert.True(error, text);
            Assert.Contains("switched to another Revit file", text);
            Assert.Equal(CommandOutcome.Refused, _log.Last.Outcome);
            Assert.Equal(committed, _a.Committed.Count);
            Assert.Empty(_b.Committed);
            Assert.Equal(before, State());
        }

        [Fact]
        public async Task RunSteps_SwitchedAtEveryProgressPoint_NeverWritesTheOtherFile_AndRefusalRollsAllBack()
        {
            const string Steps = "{\"steps\":[{\"tool\":\"create_level\",\"args\":{\"levels\":[{\"name\":\"T8\",\"elevation_mm\":27000}]}},"
                + "{\"tool\":\"create_level\",\"args\":{\"levels\":[{\"name\":\"T9\",\"elevation_mm\":30000}]}},"
                + "{\"tool\":\"create_level\",\"args\":{\"levels\":[{\"name\":\"T10\",\"elevation_mm\":33000}]}}]}";
            int refusedAfterStart = 0;
            for (int at = 1; ; at++)
            {
                _viewing = _a;
                int seen = 0;
                bool switched = false;
                Action<ToolProgressInfo?> watch = info =>
                {
                    if (info != null && ++seen == at)
                    {
                        _viewing = _b;
                        switched = true;
                    }
                };
                _progress.Changed += watch;
                string before = State();
                int committed = _a.Committed.Count;
                (bool error, string text) = await Call("run_steps", Steps.Replace("T8", "T8-" + at).Replace("T9", "T9-" + at).Replace("T10", "T10-" + at)
                    .Replace("27000", (27000 + at * 10).ToString()).Replace("30000", (30000 + at * 10).ToString()).Replace("33000", (33000 + at * 10).ToString()));
                _progress.Changed -= watch;
                Assert.Empty(_b.Committed);
                if (!switched)
                {
                    Assert.False(error, text);
                    break;
                }

                if (error)
                {
                    Assert.Contains("switched to another Revit file", text);
                    Assert.Equal(before, State());
                    Assert.Equal(committed, _a.Committed.Count);
                    refusedAfterStart++;
                }
            }

            Assert.True(refusedAfterStart >= 3, "chỉ " + refusedAfterStart + " thời điểm bị chặn");
        }

        /// <summary>Đã đổi file giữa hai bước thì bước xoá kế tiếp không được hỏi khách nữa (kiểm trước cổng an toàn).</summary>
        [Fact]
        public async Task RunSteps_SwitchedBetweenSteps_NeverAsksTheUserAboutTheOtherFile()
        {
            (bool failed, string made) = await Call("create_grids", Grid);
            Assert.False(failed, made);
            string steps = "{\"steps\":[{\"tool\":\"create_level\",\"args\":{\"levels\":[{\"name\":\"T9\",\"elevation_mm\":30000}]}},"
                + "{\"tool\":\"delete_elements\",\"args\":{\"element_ids\":[" + JsonParser.Parse(made)["grids"].Items.First()["id"].ToJson() + "]}}]}";
            int cards = 0;
            bool switched = false;
            _progress.Changed += info =>
            {
                if (info != null && info.Done == 1 && info.Label != null && !info.Label.StartsWith("kiểm tra", StringComparison.Ordinal))
                {
                    _viewing = _b;
                    switched = true;
                }
            };
            _card.PropertyChanged += (_, e) =>
            {
                if (_card.IsOpen && Interlocked.CompareExchange(ref cards, 1, 0) == 0)
                {
                    Task.Run(() => _card.Choose(0));
                }
            };
            string before = State();

            (bool error, string text) = await Call("run_steps", steps);

            Assert.True(switched);
            Assert.True(error, text);
            Assert.Contains("switched to another Revit file", text);
            Assert.Equal(0, cards);
            Assert.Equal(before, State());
        }

        [Fact]
        public async Task ReadSkillDialogAndProjectCommands_AreNotAffected()
        {
            _whileQueued = () => _viewing = _b;
            foreach ((string tool, string arguments) in new[]
            {
                ("list_levels", "{}"), ("list_skills", "{}"), (ProjectToolProvider.ReadRulesName, "{}"),
                (UserDialogTools.RecordChoiceName, "{\"choice\":\"Tường 220\",\"reason\":\"mặc định\"}"),
            })
            {
                _viewing = _a;
                (bool error, string text) = await Call(tool, arguments);
                Assert.DoesNotContain("switched to another", text);
                Assert.True(!error || tool == UserDialogTools.RecordChoiceName, tool + ": " + text);
            }
        }

        [Fact]
        public async Task Preview_SameFileBehavesAsBefore_AndSwitchedFileRecordsNoPlan()
        {
            _gate.StartChatTurn(true);
            (bool error, string text) = await Call("create_grids", Grid);
            Assert.True(error);
            Assert.DoesNotContain("switched to another", text);
            Assert.NotEmpty(_gate.TakePlanLines());

            _gate.StartChatTurn(true);
            _whileQueued = () => _viewing = _b;
            (error, text) = await Call("create_grids", Grid);
            Assert.Contains("switched to another", text);
            Assert.Empty(_gate.TakePlanLines());
            Assert.Empty(_a.Committed);
            Assert.Empty(_b.Committed);
        }

        private const string Grid = "{\"lines\":[{\"start\":[0,-9000],\"end\":[9000,-9000],\"name\":\"Z1\"}]}";

        private Dictionary<string, string> Samples()
        {
            Dictionary<string, string> samples = null!;
            _main.RunAndWait(() =>
            {
                samples = WriteToolSamples.Create(_a);
                WriteToolSamples.Create(_b);
            });
            return samples;
        }

        private string State()
        {
            string value = string.Empty;
            _main.RunAndWait(() => value = _a.Fingerprint() + "\n--\n" + _b.Fingerprint() + "\n" + Files(_a) + "|" + Files(_b));
            return value;
        }

        private static string Files(FakeRevit revit) =>
            Directory.Exists(revit.ExportBaseFolder) ? Directory.GetFiles(revit.ExportBaseFolder, "*", SearchOption.AllDirectories).Length.ToString() : "0";

        private async Task<(bool Error, string Text)> Call(string tool, string arguments)
        {
            HttpReply reply = await RawHttp.RpcAsync(_server.Port, "tools/call",
                JsonValue.NewObject().Add("name", tool).Add("arguments", JsonParser.Parse(arguments)));
            Assert.Equal(200, reply.Status);
            JsonValue result = reply.Json["result"];
            return (result["isError"].AsBoolean == true, result["content"].Items.First()["text"].AsString!);
        }

        private static IToolGroup PackGroup() => new ToolGroup("kiem-levels", new ToolEntry(PackCreate, "Tạo tầng (gói kiểm)", () =>
        {
            var schema = new ObjectSchema().Required("names", new ArraySchema("Level names.", Schema.Name("Name."), 1, 200));
            return new ToolSpec(PackCreate, "Test pack: create levels.", schema, true, false, args =>
            {
                List<string> names = args["names"].Items.Select(i => i.AsString!).ToList();
                return context =>
                {
                    var intent = new WriteIntent(PackCreate, names.Count, false, "Tạo " + names.Count + " tầng.");
                    context.Write(intent, writer => names.Select((n, i) => writer.CreateLevel(context.Units.Mm(3000 * (i + 2)), n, false).Id).ToList());
                    return JsonValue.NewObject();
                };
            });
        }));

        private sealed class NoConsent : IProjectReadConsent
        {
            public bool Ask(ProjectReadQuestion question, CancellationToken cancel) => false;
        }
    }
}
