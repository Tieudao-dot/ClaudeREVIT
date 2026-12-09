using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc3
{
    /// <summary>
    /// Đợt nâng cấp N3: danh mục, cổng an toàn, thử lách, đường HTTP thật và quy tắc tĩnh của phần Revit (vị trí view trên sheet
    /// gom ở <c>RevitCompat.Nc3.cs</c>).
    /// </summary>
    public sealed class Nc3SafetyAndHttpTests : IDisposable
    {
        private static readonly string[] Nc3Tools = { ViewTools.ListViews, ViewTools.CreateViews, SheetTools.CreateSheets, ScheduleTools.CreateSchedule };

        private readonly ToolHarness _h = new ToolHarness();

        public Nc3SafetyAndHttpTests()
        {
            _h.Revit.Nc3SeedTemplateViews();
        }

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        [Fact]
        public void Catalog_HasTheFourTools_InTheirGroups_WithVietnameseNamesAndRightFlags()
        {
            IReadOnlyList<ToolSpec> all = ToolCatalog.CreateAll();
            Assert.Equal(Nc3Tools, ToolNames.All.Where(n => Nc3Tools.Contains(n)));
            Assert.Equal(new[] { "nc3-view", "nc3-sheet", "nc3-schedule" }, ToolGroups.All.Where(g => g.Name.StartsWith("nc3-", StringComparison.Ordinal)).Select(g => g.Name));

            ToolSpec list = all.Single(t => t.Name == ViewTools.ListViews);
            Assert.False(list.Writes);
            foreach (string write in Nc3Tools.Skip(1))
            {
                ToolSpec spec = all.Single(t => t.Name == write);
                Assert.True(spec.Writes, write);
                Assert.False(spec.Destructive, write);
                Assert.Equal("AIchatREVIT: " + write, ToolNames.TransactionName(write));
            }

            Assert.Equal("Xem danh sách view", ToolNames.DisplayNames[ViewTools.ListViews]);
            Assert.Equal("Tạo view", ToolNames.DisplayNames[ViewTools.CreateViews]);
            Assert.Equal("Tạo sheet", ToolNames.DisplayNames[SheetTools.CreateSheets]);
            Assert.Equal("Lập bảng thống kê", ToolNames.DisplayNames[ScheduleTools.CreateSchedule]);

            // Mô tả tiếng Anh nói đơn vị (mm) cho lệnh có số đo.
            Assert.Contains("mm", all.Single(t => t.Name == ViewTools.CreateViews).Description);
            Assert.Contains("mm", all.Single(t => t.Name == SheetTools.CreateSheets).Description);
        }

        [Fact]
        public void Schemas_HaveNoConfirmForceOrSkipStyleParameters()
        {
            var forbidden = new Regex("confirm|force|skip|bypass|no_?ask|unsafe|override|silent|yes", RegexOptions.IgnoreCase);
            foreach (ToolSpec spec in ToolCatalog.CreateAll().Where(t => Nc3Tools.Contains(t.Name)))
            {
                string schema = spec.Schema.ToJson().ToJson();
                foreach (Match key in Regex.Matches(schema, "\"([a-z_0-9]+)\":"))
                {
                    Assert.False(forbidden.IsMatch(key.Groups[1].Value), spec.Name + " có tham số " + key.Groups[1].Value);
                }
            }
        }

        [Fact]
        public void UnknownKeys_AreRefused_SoAHiddenSwitchCannotSlipThrough()
        {
            Assert.Contains("confirmed", _h.Fail(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"3d\"}],\"confirmed\":true}"));
            Assert.Contains("force", _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A1\",\"name\":\"X\",\"force\":true}]}"));
            Assert.Contains("skip_confirmation", _h.Fail(ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"Type\"],\"skip_confirmation\":true}"));
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void WriteTools_TellTheGateWhatTheyDo_InVietnamese_AndSheetsDeclareTheirViewsForWorksharing()
        {
            var gate = new RecordingGate();
            using (var g = new GateRig(gate))
            {
                g.Revit.Nc3SeedTemplateViews();
                FakeElement plan = g.Revit.Nc3Views().First();
                Assert.False(g.Call(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 1\",\"name\":\"P\"},{\"kind\":\"section\","
                    + "\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}},{\"kind\":\"3d\"},{\"kind\":\"3d\"}]}").IsError);
                Assert.False(g.Call(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A101\",\"name\":\"Plan\",\"view_ids\":[" + plan.Id + "]}]}").IsError);
                Assert.False(g.Call(ScheduleTools.CreateSchedule, "{\"category\":\"windows\",\"fields\":[\"Type\",\"Width\",\"Count\"]}").IsError);
                Assert.False(g.Call(ViewTools.ListViews, "{}").IsError);

                Assert.Equal(new[] { ViewTools.CreateViews, SheetTools.CreateSheets, ScheduleTools.CreateSchedule }, gate.Seen.Select(i => i.ToolName));
                Assert.Equal("Tạo 4 view: 1 mặt bằng, 1 mặt cắt, 2 view 3D.", gate.Seen[0].Summary);
                Assert.Equal(4, gate.Seen[0].ElementCount);
                Assert.Equal("Tạo 1 sheet, đặt 1 view lên sheet.", gate.Seen[1].Summary);
                Assert.Equal(2, gate.Seen[1].ElementCount);
                Assert.Equal(new[] { plan.Id }, gate.Seen[1].ElementIds);
                Assert.Equal("Lập bảng thống kê cửa sổ gồm 3 cột: Type, Width, Count.", gate.Seen[2].Summary);
                Assert.Equal(1, gate.Seen[2].ElementCount);
                Assert.All(gate.Seen, i => Assert.False(i.Destructive));
            }
        }

        [Fact]
        public void SheetOfAViewOwnedByAnotherUser_IsRefused_ModelUnchanged()
        {
            FakeElement plan = _h.Revit.Nc3Views().First();
            _h.Revit.OwnedByOthers[plan.Id] = "colleague";
            string before = _h.Revit.Fingerprint();
            string error = _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A101\",\"name\":\"Plan\",\"view_ids\":[" + plan.Id + "]}]}");
            Assert.Contains("colleague", error);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void ManyViewsInOneTurn_AreCountedTogether_AndAskTheUser()
        {
            // create_views tối đa 20 view một lần (dưới ngưỡng 50), nhưng gọi nhiều lần trong một lượt chat thì cổng cộng dồn.
            _h.NewTurn();
            string twenty = "{\"views\":[" + string.Join(",", Enumerable.Range(0, ToolLimits.MaxViews).Select(i => "{\"kind\":\"3d\"}")) + "]}";
            _h.Ok(ViewTools.CreateViews, twenty);
            _h.Ok(ViewTools.CreateViews, twenty);
            Assert.Empty(_h.Confirmation.Asked);
            _h.Confirmation.Answer = false;
            Assert.Contains("declined", _h.Fail(ViewTools.CreateViews, twenty));
            Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(2, _h.Revit.Committed.Count);
        }

        [Fact]
        public void ListViews_NeverOpensATransaction_OrAsksTheGate_EvenOnAReadOnlyDocument()
        {
            _h.Revit.Problem = ToolErrors.ReadOnlyDocument;
            _h.Revit.ProblemOnlyForWrite = true;
            _h.Ok(ViewTools.ListViews, "{\"kind\":\"floor_plan\"}");
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Revit.RolledBack);
            Assert.Empty(_h.Confirmation.Asked);
            Assert.False(_h.Revit.InTransaction);
        }

        [Fact]
        public void NoDocument_EveryToolSaysSo()
        {
            _h.Revit.Problem = ToolErrors.NoDocument;
            Assert.Equal(ToolErrors.NoDocument, _h.Fail(ViewTools.ListViews, "{}"));
            Assert.Equal(ToolErrors.NoDocument, _h.Fail(ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"Type\"]}"));
        }

        [Fact]
        public void ToolsList_N3Share_StaysSmall()
        {
            // Mười đợt nâng cấp chia nhau trần 80 000 ký tự của tools/list (ToolListSnapshotTests): bốn lệnh N3 giữ dưới 12 000 (đo 09/12/2026: 7 831).
            int length = ToolCatalog.CreateAll().Where(t => Nc3Tools.Contains(t.Name)).Sum(t => t.ToDefinition().ToJson().ToJson().Length + 1);
            Assert.True(length < 12000, "bốn lệnh N3 dài " + length + " ký tự");
        }

        // ---------------- HTTP thật ----------------

        [Fact]
        public async Task OverHttp_ListPlans_MakeASheet_AndASchedule()
        {
            using (var server = new McpHttpServer(_h.Service, McpToken.FromValue(RawHttp.Token)))
            {
                server.Start();
                HttpReply tools = await RawHttp.RpcAsync(server.Port, "tools/list");
                List<string> names = tools.Json["result"]["tools"].Items.Select(t => t["name"].AsString!).ToList();
                Assert.Subset(new HashSet<string>(names), new HashSet<string>(Nc3Tools));
                Assert.Equal(true, tools.Json["result"]["tools"].Items.Single(t => t["name"].AsString == ViewTools.ListViews)["annotations"]["readOnlyHint"].AsBoolean);

                JsonValue plans = await CallAsync(server, ViewTools.ListViews, "{\"kind\":\"floor_plan\",\"name_contains\":\"Level 1\"}");
                long planId = plans["views"][0]["id"].AsInt64!.Value;
                JsonValue sheet = await CallAsync(server, SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A101\",\"name\":\"Level 1\",\"view_ids\":[" + planId + "]}]}");
                Assert.Equal(planId, sheet["sheets"][0]["viewports"][0]["view_id"].AsInt64);
                JsonValue schedule = await CallAsync(server, ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"Type\",\"Count\"]}");
                Assert.Equal("Door Schedule", schedule["name"].AsString);
                Assert.Equal(new[] { "AIchatREVIT: create_sheets", "AIchatREVIT: create_schedule" }, _h.Revit.Committed);
            }
        }

        private static async Task<JsonValue> CallAsync(McpHttpServer server, string tool, string arguments)
        {
            HttpReply reply = await RawHttp.RpcAsync(server.Port, "tools/call", JsonValue.NewObject().Add("name", tool).Add("arguments", JsonParser.Parse(arguments)));
            Assert.Equal(200, reply.Status);
            JsonValue result = reply.Json["result"];
            Assert.Equal(false, result["isError"].AsBoolean);
            return JsonParser.Parse(result["content"][0]["text"].AsString!);
        }

        // ---------------- Quy tắc tĩnh của phần Revit ----------------

        [Fact]
        public void RevitSide_ViewportPositionGoesThroughRevitCompat_AndUsesOnlyApisOfAllFourVersions()
        {
            string tools = RepoLayout.PathOf("src", "AIchatREVIT.Tools");
            string writer = File.ReadAllText(Path.Combine(tools, "RevitWriter.Nc3.cs"));
            string compat = File.ReadAllText(Path.Combine(tools, "RevitCompat.Nc3.cs"));

            // Viewport.ViewportPositioning (bỏ ở Revit 2027) và ViewPosition / ViewAnchor (chỉ có từ 2026) không dùng ở đâu.
            foreach (string file in Directory.EnumerateFiles(tools, "*.cs"))
            {
                string code = Regex.Replace(File.ReadAllText(file), @"//.*|/\*[\s\S]*?\*/", string.Empty);
                Assert.DoesNotMatch(@"\.ViewportPositioning\b|\.ViewPosition\b|\.ViewAnchor\b", code);
            }

            Assert.DoesNotMatch(@"\bSetBoxCenter\b|\bGetBoxCenter\b|\bGetBoxOutline\b", Regex.Replace(writer, @"//.*", string.Empty));
            Assert.Contains("SetBoxCenter", compat);
            Assert.Contains("GetBoxOutline", compat);
            Assert.Contains("RevitCompat.SetViewportCenter", writer);
            Assert.Contains("Nc3SheetLayout.Arrange", writer);

            // Hướng nhìn mặt cắt: đọc lại View.ViewDirection sau khi tạo (rủi ro "mặt cắt hướng ngược" của kế hoạch).
            Assert.Contains("ViewDirection.DotProduct(towardViewer)", writer);
            Assert.DoesNotContain(".Elevation", Regex.Replace(writer, @"//.*|///.*", string.Empty));
        }

        private sealed class RecordingGate : ISafetyGate
        {
            public List<WriteIntent> Seen { get; } = new List<WriteIntent>();

            public SafetyDecision Review(WriteIntent intent)
            {
                Seen.Add(intent);
                return SafetyDecision.Allow;
            }
        }

        /// <summary>Như <see cref="ToolHarness"/> nhưng với cổng ghi lại ý định.</summary>
        private sealed class GateRig : IDisposable
        {
            private readonly FakeMainThread _main = new FakeMainThread();
            private readonly MainThreadDispatcher<IRevitBackend> _dispatcher;
            private readonly ToolService _service;

            public GateRig(ISafetyGate gate)
            {
                Revit = new FakeRevit { MainThread = _main.Thread };
                _dispatcher = new MainThreadDispatcher<IRevitBackend>(_main, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(20));
                _main.OnRaise = () => _dispatcher.Drain(Revit);
                _service = new ToolService(_dispatcher, gate);
            }

            public FakeRevit Revit { get; }

            public McpToolResult Call(string tool, string json) =>
                _service.CallToolAsync(tool, JsonParser.Parse(json), CancellationToken.None).GetAwaiter().GetResult();

            public void Dispose()
            {
                _dispatcher.Shutdown();
                _main.Dispose();
            }
        }
    }
}
