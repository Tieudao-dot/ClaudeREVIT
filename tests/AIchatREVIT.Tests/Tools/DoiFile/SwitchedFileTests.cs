using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.DoiFile
{
    /// <summary>
    /// Khách đổi sang file Revit khác lúc lệnh ghi (hay xuất) đang chờ: không file nào được ghi. Hai Revit giả là hai file; "khách đổi file" là
    /// đổi file đang xem giữa lúc lệnh được nhận và lúc Revit chạy nó (hay lúc thẻ xác nhận đang mở).
    /// </summary>
    public sealed class SwitchedFileTests : IDisposable
    {
        private readonly FakeMainThread _main = new FakeMainThread();
        private readonly MainThreadDispatcher<IRevitBackend> _dispatcher;
        private readonly HookedConfirmation _confirmation = new HookedConfirmation();
        private readonly RecordingCommandLog _log = new RecordingCommandLog();
        private readonly PreviewGate _gate;
        private readonly ToolService _service;
        private readonly FakeRevit _a;
        private readonly FakeRevit _b;
        private volatile FakeRevit _viewingNow = null!;
        private FakeRevit? _drain;  // tài liệu Revit đưa cho lượt ExternalEvent; null = file đang xem
        private volatile Action? _whileWaitingNow;

        private FakeRevit _viewing // file khách đang xem
        {
            get => _viewingNow;
            set => _main.WhenIdle(() => _viewingNow = value);
        }

        private Action? _whileWaiting
        {
            get => _whileWaitingNow;
            set => _main.WhenIdle(() => _whileWaitingNow = value);
        }

        public SwitchedFileTests()
        {
            _a = new FakeRevit { MainThread = _main.Thread };
            _b = new FakeRevit { MainThread = _main.Thread };
            _viewing = _a;
            _a.Viewing = _b.Viewing = () => _viewing.DocumentKey;
            _dispatcher = new MainThreadDispatcher<IRevitBackend>(_main, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(20));
            _main.OnRaise = () =>
            {
                _whileWaiting?.Invoke();
                _dispatcher.Drain(_drain ?? _viewing);
            };
            _gate = new PreviewGate(new SafetyPolicyGate(_confirmation));
            _service = new ToolService(_dispatcher, _gate, log: _log)
            {
                ActiveDocumentKey = () => _viewing.DocumentKey,
                PackContextSource = () => new PackContext(true),
            };
        }

        public void Dispose()
        {
            _dispatcher.Shutdown();
            _main.Dispose();
            _a.DeleteExportBaseFolder();
            _b.DeleteExportBaseFolder();
        }

        private sealed class Viewer : IElementViewer
        {
            public string? DocumentKey { get; set; } = "doc:a";

            public List<long> Asked { get; } = new List<long>();

            public ElementViewResult Show(IReadOnlyList<long> ids)
            {
                Asked.AddRange(ids);
                return ElementViewResult.Success(ids.Count, ids.Count, 0);
            }
        }

        [Fact]
        public void CheckShow_FileSwitchedWhileWaiting_SelectsNothing()
        {
            var viewer = new Viewer();
            _service.ElementViewer = viewer;
            _whileWaiting = () => _viewing = _b;
            McpToolResult result = Call("check_3d", "{\"show\":{\"ids\":[5]}}");
            Assert.True(result.IsError, result.Text);
            Assert.Contains("nothing was selected", result.Text);
            Assert.Empty(viewer.Asked);

            _viewing = _a;
            _whileWaiting = null;
            Assert.False(Call("check_3d", "{\"show\":{\"ids\":[5]}}").IsError);
            Assert.Equal(new long[] { 5 }, viewer.Asked);
        }

        [Fact]
        public void CardShowButton_AfterSwitchingFiles_SelectsNothing_AlsoForAQueuedCard()
        {
            var viewer = new Viewer();
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero) { ElementViewer = viewer };
            ApprovalRequest Request(long id) =>
                new ApprovalRequest(string.Empty, "Xoá?", "c", new string[0], new[] { "Đồng ý", "Không" }, declineIndex: 1, showElementIds: new[] { id });
            card.Present(Request(5), CancellationToken.None);
            card.Present(Request(6), CancellationToken.None); // chờ sau thẻ đầu

            viewer.DocumentKey = "doc:b";
            card.ShowElementsCommand.Execute(null);
            Assert.Empty(viewer.Asked);
            Assert.Equal(ChatTexts.ShowElementsResult(ElementViewResult.OtherFile(), 1), card.ShowFeedback);
            Assert.Contains("file khác", card.ShowFeedback);

            card.Choose(1); // thẻ chờ hiện ra lúc khách đang ở file kia: id của nó vẫn thuộc file cũ
            card.ShowElementsCommand.Execute(null);
            Assert.Empty(viewer.Asked);

            viewer.DocumentKey = "doc:a";
            card.ShowElementsCommand.Execute(null);
            Assert.Equal(new long[] { 6 }, viewer.Asked);
        }

        [Fact]
        public void EveryWriteAndExport_FileSwitchedWhileWaiting_WritesNeitherFile()
        {
            Dictionary<string, string> samples = null!;
            _main.RunAndWait(() =>
            {
                samples = WriteToolSamples.Create(_a);
                WriteToolSamples.Create(_b); // file kia cũng nhận được đúng các tham số đó
            });
            string before = Fingerprints();
            var bad = new List<string>();
            foreach (KeyValuePair<string, string> sample in samples)
            {
                _viewing = _a;
                _whileWaiting = () => _viewing = _b;
                McpToolResult result = Call(sample.Key, sample.Value);
                if (!result.IsError || !result.Text.Contains("switched to another Revit file") || !result.Text.Contains("Nothing was changed")
                    || _log.Last.Outcome != CommandOutcome.Refused)
                {
                    bad.Add(sample.Key + ": " + result.Text);
                }
            }

            Assert.Empty(bad);
            Assert.Empty(_a.Committed);
            Assert.Empty(_b.Committed);
            Assert.Empty(_confirmation.Asked); // không hỏi khách về một lệnh sẽ bị chặn
            Assert.Equal(before, Fingerprints());
        }

        [Fact]
        public void SameFile_WritesAsBefore_AndReadsStillRunAfterASwitch()
        {
            Ok("create_grids", Grids);
            Assert.Single(_a.Committed);

            _whileWaiting = () => _viewing = _b;
            Ok("list_levels", "{}"); // lệnh đọc giữ nguyên
            Assert.Empty(_b.Committed);
        }

        [Fact]
        public void SwitchedAwayAndBackBeforeRevitRuns_IsAllowed()
        {
            _whileWaiting = () =>
            {
                _viewing = _b;
                _viewing = _a;
            };
            Ok("create_grids", Grids);
            Assert.Single(_a.Committed);
        }

        [Fact]
        public void FirstSaveOrSaveAs_ChangesTheHistoryStamp_ButNotTheDocument_CoreCommandStillRuns()
        {
            string stamp = "doc:1|"; // chưa lưu
            _service.PackFileStamp = () => stamp;
            _whileWaiting = () => stamp = "doc:1|abc"; // vừa lưu lần đầu
            Ok("create_grids", Grids);
            Assert.Single(_a.Committed);
        }

        [Fact]
        public void FileSwitchedWhileTheConfirmationCardIsOpen_DeletesNothing()
        {
            string id = SeedGrid();
            _confirmation.OnAsk = () => _viewing = _b;
            string text = Fail("delete_elements", "{\"element_ids\":[" + id + "]}");
            Assert.Single(_confirmation.Asked);
            Assert.Contains("switched to another Revit file", text);
            Assert.Equal(CommandOutcome.Refused, _log.Last.Outcome);
            Assert.Single(_a.Committed); // chỉ lệnh tạo trục lúc đầu
            Assert.Empty(_b.Committed);
        }

        [Fact]
        public void RunSteps_FileSwitchedBetweenTheDryRunAndTheRealRun_WritesNeitherFile()
        {
            string before = Fingerprints();
            _confirmation.OnAsk = () => _viewing = _b;
            string text = Fail("run_steps", Steps(60)); // hơn 50 phần tử nên hỏi, sau lượt chạy thử
            Assert.Single(_confirmation.Asked);
            Assert.Contains("switched to another Revit file", text);
            Assert.Equal(CommandOutcome.Refused, _log.Last.Outcome);
            Assert.Empty(_a.Committed);
            Assert.Empty(_b.Committed);
            Assert.Equal(before, Fingerprints());
        }

        [Fact]
        public void RunSteps_FileSwitchedOnTheDeleteCardInTheMiddle_RollsTheWholeGroupBack()
        {
            string id = SeedGrid();
            string before = Fingerprints();
            _confirmation.OnAsk = () => _viewing = _b;
            string text = Fail("run_steps", "{\"steps\":[{\"tool\":\"create_level\",\"args\":{\"levels\":[{\"name\":\"T9\",\"elevation_mm\":30000}]}},"
                + "{\"tool\":\"delete_elements\",\"args\":{\"element_ids\":[" + id + "]}}]}");
            Assert.Single(_confirmation.Asked);
            Assert.Contains("switched to another Revit file", text);
            Assert.Single(_a.Committed); // chỉ lệnh tạo trục lúc đầu
            Assert.Empty(_b.Committed);
            Assert.Equal(before, Fingerprints());
        }

        /// <summary>Một lượt ExternalEvent chạy nhiều lệnh: tài liệu của lượt vẫn là A, khách đã sang B trước khi lệnh tới.</summary>
        [Fact]
        public void CommandSentWhileViewingAnotherFile_IsNotWrittenIntoTheDocumentOfThePreviousTurn()
        {
            _drain = _a;
            _viewing = _b;
            Assert.Contains("switched to another Revit file", Fail("create_grids", Grids));
            Assert.Empty(_a.Committed);
            Assert.Empty(_b.Committed);
        }

        [Fact]
        public void KeyUnknownWhenTheCommandArrives_StillRefusesADocumentThatIsNotTheOneOnScreen()
        {
            _service.ActiveDocumentKey = () => null;
            Ok("create_grids", Grids);
            _drain = _a;
            _viewing = _b;
            Assert.Contains("switched to another Revit file", Fail("create_grids", Grids.Replace("Z1", "Z9").Replace("-9000", "-12000")));
            Assert.Single(_a.Committed);
            Assert.Empty(_b.Committed);
        }

        [Fact]
        public void AddinWiresTheLiveDocumentFromRevit()
        {
            string host = string.Join("\n", StaticSources.Of("AIchatREVIT.Addin").Where(s => s.Rel.EndsWith("McpHost.cs", StringComparison.Ordinal)).Select(s => s.Code));
            Assert.Contains("tools.ActiveDocumentKey = () => activeDocument.Key", host);
            Assert.Contains("() => app.ActiveUIDocument?.Document", host);
            string app = StaticSources.Of("AIchatREVIT.Addin").Single(s => s.Rel.EndsWith("/App.cs", StringComparison.Ordinal)).Code;
            Assert.Contains("Mcp.Watch(application)", app);
        }

        private const string Grids = "{\"lines\":[{\"start\":[0,-9000],\"end\":[9000,-9000],\"name\":\"Z1\"}]}";

        /// <summary>Một bước tạo <paramref name="walls"/> tường (quá ngưỡng 50 thì khách được hỏi một lần cho cả nhóm) và một bước tạo tầng.</summary>
        private static string Steps(int walls) => "{\"steps\":[{\"tool\":\"create_walls\",\"args\":{\"level\":\"Level 1\",\"segments\":["
            + string.Join(",", Enumerable.Range(1, walls).Select(i => "{\"start\":[0," + (40000 + i * 1000) + "],\"end\":[5000," + (40000 + i * 1000) + "]}"))
            + "]}},{\"tool\":\"create_level\",\"args\":{\"levels\":[{\"name\":\"T9\",\"elevation_mm\":30000}]}}]}";

        private string SeedGrid()
        {
            JsonValue result = Ok("create_grids", Grids);
            return result["grids"].Items.First()["id"].ToJson();
        }

        private McpToolResult Call(string tool, string json) =>
            _service.CallToolAsync(tool, JsonParser.Parse(json), CancellationToken.None).GetAwaiter().GetResult();

        private JsonValue Ok(string tool, string json)
        {
            McpToolResult result = Call(tool, json);
            Assert.False(result.IsError, tool + ": " + result.Text);
            return JsonParser.Parse(result.Text);
        }

        private string Fail(string tool, string json)
        {
            McpToolResult result = Call(tool, json);
            Assert.True(result.IsError, tool + ": " + result.Text);
            return result.Text;
        }

        private string Fingerprints()
        {
            string value = string.Empty;
            _main.RunAndWait(() => value = _a.Fingerprint() + "\n--\n" + _b.Fingerprint());
            return value;
        }

        private sealed class HookedConfirmation : IUserConfirmation
        {
            public Action? OnAsk { get; set; }

            public List<WriteIntent> Asked { get; } = new List<WriteIntent>();

            public bool Confirm(WriteIntent intent)
            {
                Asked.Add(intent);
                OnAsk?.Invoke();
                return true;
            }
        }
    }
}
