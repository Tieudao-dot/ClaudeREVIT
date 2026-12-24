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

namespace AIchatREVIT.Tests.Tools.Nc4
{
    /// <summary>
    /// Đợt nâng cấp N4: danh mục, cổng an toàn, thử lách, đường HTTP thật, phần của N4 trong <c>tools/list</c> và quy tắc tĩnh của phần
    /// Revit (<c>IndependentTag.Create</c> chỉ gọi trong <c>RevitCompat.Nc4.cs</c>, bản có <c>TagOrientation</c>).
    /// </summary>
    public sealed class Nc4SafetyAndHttpTests : IDisposable
    {
        private static readonly string[] Nc4Tools = { AnnotationTools.CreateDimensions, AnnotationTools.TagElements };

        private readonly ToolHarness _h = new ToolHarness();
        private readonly Nc4Model _m;

        public Nc4SafetyAndHttpTests()
        {
            _m = Nc4Model.Build(_h.Revit);
        }

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        [Fact]
        public void Catalog_HasTheTwoTools_InTheirGroup_WithVietnameseNamesAndRightFlags()
        {
            IReadOnlyList<ToolSpec> all = ToolCatalog.CreateAll();
            Assert.Equal(Nc4Tools, ToolNames.All.Where(n => Nc4Tools.Contains(n)));
            Assert.Equal(new[] { "nc4-annotation" }, ToolGroups.All.Where(g => g.Name.StartsWith("nc4-", StringComparison.Ordinal)).Select(g => g.Name));
            foreach (string name in Nc4Tools)
            {
                ToolSpec spec = all.Single(t => t.Name == name);
                Assert.True(spec.Writes, name);
                Assert.False(spec.Destructive, name);
                Assert.Equal("AIchatREVIT: " + name, ToolNames.TransactionName(name));
                Assert.Contains("mm", spec.Description);
            }

            Assert.Equal("Ghi kích thước", ToolNames.DisplayNames[AnnotationTools.CreateDimensions]);
            Assert.Equal("Gắn tag", ToolNames.DisplayNames[AnnotationTools.TagElements]);
        }

        [Fact]
        public void Schemas_HaveNoConfirmForceOrSkipStyleParameters_AndUnknownKeysAreRefused()
        {
            var forbidden = new Regex("confirm|force|skip|bypass|no_?ask|unsafe|override|silent|quiet|yes|assume", RegexOptions.IgnoreCase);
            foreach (ToolSpec spec in ToolCatalog.CreateAll().Where(t => Nc4Tools.Contains(t.Name)))
            {
                string schema = spec.Schema.ToJson().ToJson();
                foreach (Match key in Regex.Matches(schema, "\"([a-z_0-9]+)\":"))
                {
                    Assert.False(forbidden.IsMatch(key.Groups[1].Value), spec.Name + " có tham số " + key.Groups[1].Value);
                }
            }

            Assert.Contains("confirmed", _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"grids\":[\"1\",\"2\"]}],\"confirmed\":true}"));
            Assert.Contains("force", _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"grids\":[\"1\",\"2\"],\"force\":true}]}"));
            Assert.Contains("skip_confirmation", _h.Fail(AnnotationTools.TagElements, "{\"categories\":[\"doors\"],\"skip_confirmation\":true}"));
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void WriteTools_TellTheGateWhatTheyDo_InVietnamese_CountingTheNewElements()
        {
            var gate = new RecordingGate();
            using (var g = new GateRig(gate))
            {
                Nc4Model m = Nc4Model.Build(g.Revit);
                Assert.False(g.Call(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"grids\":[\"1\",\"2\",\"3\"]},{\"wall_ids\":[" + m.WallA.Id + "," + m.WallE.Id + "]}]}").IsError);
                Assert.False(g.Call(AnnotationTools.TagElements, "{\"categories\":[\"doors\",\"windows\",\"rooms\"]}").IsError);

                Assert.Equal(Nc4Tools, gate.Seen.Select(i => i.ToolName));
                Assert.Equal("Ghi 2 đường kích thước ở view \"Level 1\".", gate.Seen[0].Summary);
                Assert.Equal(2, gate.Seen[0].ElementCount);
                Assert.Equal("Gắn tag cho 6 phần tử ở view \"Level 1\": 3 cửa đi, 1 cửa sổ, 2 phòng.", gate.Seen[1].Summary);
                Assert.Equal(6, gate.Seen[1].ElementCount);
                Assert.All(gate.Seen, i => Assert.False(i.Destructive));
                Assert.All(gate.Seen, i => Assert.Empty(i.ElementIds));
            }
        }

        [Fact]
        public void NoDocument_EveryToolSaysSo_AndNothingIsWrittenOnAReadOnlyDocument()
        {
            _h.Revit.Problem = ToolErrors.NoDocument;
            Assert.Equal(ToolErrors.NoDocument, _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"grids\":[\"1\",\"2\"]}]}"));
            Assert.Equal(ToolErrors.NoDocument, _h.Fail(AnnotationTools.TagElements, "{\"categories\":[\"doors\"]}"));

            _h.Revit.Problem = ToolErrors.ReadOnlyDocument;
            _h.Revit.ProblemOnlyForWrite = true;
            Assert.Equal(ToolErrors.ReadOnlyDocument, _h.Fail(AnnotationTools.TagElements, "{\"categories\":[\"doors\"]}"));
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Revit.Nc4Tags());
        }

        [Fact]
        public void RevitFailingHalfway_RollsBackEveryTag()
        {
            string before = _h.Revit.Fingerprint();
            _h.Revit.FailAtWrite = 4;
            Assert.Contains("Revit giả từ chối", _h.Fail(AnnotationTools.TagElements, "{\"categories\":[\"doors\",\"rooms\"]}"));
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Nc4Tags());
            Assert.Equal(new[] { "AIchatREVIT: tag_elements" }, _h.Revit.RolledBack);
        }

        [Fact]
        public void ToolsList_N4Share_StaysSmall()
        {
            // Mười đợt nâng cấp chia nhau trần 80 000 ký tự của tools/list (ToolListSnapshotTests): hai lệnh N4 giữ dưới 8 000
            // (đo 09/12/2026: xem docs/ban-giao/nc4.md).
            int length = ToolCatalog.CreateAll().Where(t => Nc4Tools.Contains(t.Name)).Sum(t => t.ToDefinition().ToJson().ToJson().Length + 1);
            Assert.True(length < 8000, "hai lệnh N4 dài " + length + " ký tự");
        }

        // ---------------- HTTP thật ----------------

        [Fact]
        public async Task OverHttp_DimensionTheGrids_AndTagTheDoors()
        {
            using (var server = new McpHttpServer(_h.Service, McpToken.FromValue(RawHttp.Token)))
            {
                server.Start();
                HttpReply tools = await RawHttp.RpcAsync(server.Port, "tools/list");
                List<string> names = tools.Json["result"]["tools"].Items.Select(t => t["name"].AsString!).ToList();
                Assert.Subset(new HashSet<string>(names), new HashSet<string>(Nc4Tools));

                JsonValue dims = await CallAsync(server, AnnotationTools.CreateDimensions, "{\"view\":\"Level 1\",\"dimensions\":[{\"grids\":[\"A\",\"B\",\"C\"]}]}");
                Assert.Equal(new[] { 4500.0, 4500 }, dims["dimensions"][0]["segments_mm"].Items.Select(v => v.AsDouble!.Value));
                JsonValue tags = await CallAsync(server, AnnotationTools.TagElements, "{\"view_id\":" + _m.Plan1.Id + ",\"categories\":[\"doors\"]}");
                Assert.Equal(3, tags["created"].AsInt64);
                Assert.Equal(new[] { "AIchatREVIT: create_dimensions", "AIchatREVIT: tag_elements" }, _h.Revit.Committed);

                HttpReply bad = await RawHttp.RpcAsync(server.Port, "tools/call", JsonValue.NewObject().Add("name", AnnotationTools.CreateDimensions)
                    .Add("arguments", JsonParser.Parse("{\"dimensions\":[{\"grids\":[\"1\",\"A\"]}]}")));
                Assert.Equal(true, bad.Json["result"]["isError"].AsBoolean);
                Assert.Contains("not parallel", bad.Json["result"]["content"][0]["text"].AsString);
                Assert.Equal(2, _h.Revit.Committed.Count);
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
        public void RevitSide_TagsGoThroughRevitCompat_WithTheOverloadOfAllFourVersions()
        {
            string tools = RepoLayout.PathOf("src", "AIchatREVIT.Tools");
            foreach (string file in Directory.EnumerateFiles(tools, "*.cs"))
            {
                string code = Regex.Replace(File.ReadAllText(file), @"//.*|/\*[\s\S]*?\*/", string.Empty);
                bool isCompat = Path.GetFileName(file) == "RevitCompat.Nc4.cs";
                Assert.True(isCompat || !code.Contains("IndependentTag.Create"), Path.GetFileName(file) + " gọi IndependentTag.Create ngoài RevitCompat.Nc4.cs");
                Assert.True(Path.GetFileName(file) == "RevitWriter.Nc4.cs" || Path.GetFileName(file) == "RevitWriter.VsA5.cs" /* vẽ shop A5: kích thước mặt cắt, tự ghi kích thước */ || !Regex.IsMatch(code, @"\bNewDimension\b|\bNewRoomTag\b"), Path.GetFileName(file));
            }

            string compat = Regex.Replace(File.ReadAllText(Path.Combine(tools, "RevitCompat.Nc4.cs")), @"//.*", string.Empty);
            // Đúng một lời gọi, bản (doc, tagTypeId, viewId, reference, leader, TagOrientation, point); không dùng bản (…, XYZ, double) chỉ có ở 2024.
            Assert.Single(Regex.Matches(compat, @"IndependentTag\.Create\("));
            Assert.Matches(@"IndependentTag\.Create\(document, tagTypeId, viewId, reference, leader, TagOrientation\.Horizontal, head\)", compat);

            string writer = Regex.Replace(File.ReadAllText(Path.Combine(tools, "RevitWriter.Nc4.cs")), @"//.*", string.Empty);
            Assert.Contains("RevitCompat.Nc4CreateIndependentTag", writer);
            Assert.Contains("ProjectElevation", writer);
            Assert.DoesNotMatch(@"\.Elevation\b", writer);
            Assert.DoesNotContain("304.8", writer + compat);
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
