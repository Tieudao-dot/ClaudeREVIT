using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc0
{
    /// <summary>
    /// Đợt nâng cấp N0 (chuẩn bị chỗ cắm): một nhóm lệnh mới chỉ cần file nhóm của mình và một dòng đăng ký. Dùng nhóm lệnh
    /// thử <see cref="DemoMarkerTools"/> (chỉ có trong test): lệnh hiện trong <c>tools/list</c> với tên tiếng Việt, đi qua cổng
    /// an toàn và đúng một Transaction, mẫu ghi được gom, và <c>SafetyBypassTests</c> đòi mẫu cho lệnh ghi thiếu mẫu. Thêm các
    /// test giữ chỗ cắm khỏi hỏng (danh mục, chỗ giữ trong <c>ToolGroups.cs</c>, gom mẫu bằng reflection).
    /// </summary>
    public sealed class Nc0ChoCamTests
    {
        [Fact]
        public async Task NewGroup_OneRegistrationLine_ShowsInToolsList_WithVietnameseTitle_AndRunsLikeEveryTool()
        {
            IReadOnlyList<ToolSpec> catalog = DemoMarkerTools.CatalogWith(DemoMarkerTools.Group);
            Assert.Equal(ToolNames.All.Concat(new[] { DemoMarkerTools.ListMarkers, DemoMarkerTools.PlaceMarkers }), catalog.Select(t => t.Name));
            Assert.Equal("Đặt điểm đánh dấu (thử)", catalog.Single(t => t.Name == DemoMarkerTools.PlaceMarkers).Title);

            using (var h = new ToolHarness(tools: catalog))
            using (var server = new McpHttpServer(h.Service, McpToken.FromValue(RawHttp.Token)))
            {
                server.Start();
                HttpReply list = await RawHttp.RpcAsync(server.Port, "tools/list");
                Assert.Equal(200, list.Status);
                List<JsonValue> tools = list.Json["result"]["tools"].Items.ToList();
                Assert.Equal(catalog.Select(t => t.Name), tools.Select(t => t["name"].AsString));
                JsonValue place = tools.Single(t => t["name"].AsString == DemoMarkerTools.PlaceMarkers);
                Assert.Equal("Đặt điểm đánh dấu (thử)", place["title"].AsString);
                Assert.Equal(false, place["annotations"]["readOnlyHint"].AsBoolean);
                Assert.Equal("object", place["inputSchema"]["type"].AsString);
                Assert.Equal(true, tools.Single(t => t["name"].AsString == DemoMarkerTools.ListMarkers)["annotations"]["readOnlyHint"].AsBoolean);

                // Gọi qua HTTP thật: một Transaction đúng tên, một bước Ctrl+Z.
                JsonValue call = JsonValue.NewObject().Add("name", DemoMarkerTools.PlaceMarkers)
                    .Add("arguments", JsonParser.Parse("{\"level\":\"Level 1\",\"points\":[{\"x_mm\":1000,\"y_mm\":2000},{\"x_mm\":3000,\"y_mm\":2000}]}"));
                HttpReply reply = await RawHttp.ModernRpcAsync(server.Port, "tools/call", call);
                Assert.Equal(false, reply.Json["result"]["isError"].AsBoolean);
                Assert.Equal(2, JsonParser.Parse(reply.Json["result"]["content"][0]["text"].AsString!)["created"].AsInt64);
            }

            using (var h = new ToolHarness(tools: catalog))
            {
                string before = h.Revit.Fingerprint();
                JsonValue placed = h.Ok(DemoMarkerTools.PlaceMarkers, "{\"level\":\"Level 1\",\"points\":[{\"x_mm\":1000,\"y_mm\":2000}]}");
                Assert.Equal(1, placed["created"].AsInt64);
                Assert.Equal(new[] { ToolNames.TransactionName(DemoMarkerTools.PlaceMarkers) }, h.Revit.Committed);
                Assert.Equal(new[] { WriteScope.Normal }, h.Revit.CommittedScopes);
                Assert.Equal(DemoMarkerTools.PlaceMarkers, h.Log.Last.Tool);
                Assert.Equal(1000, h.Ok(DemoMarkerTools.ListMarkers, "{}")["markers"][0]["position"]["x_mm"].AsDouble);
                Assert.Equal(1, h.Revit.UndoSteps);
                h.Revit.Undo();
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        [Fact]
        public void NewWriteTool_GoesThroughTheSafetyGate_AboveTheThreshold_AndANoChangesNothing()
        {
            using (var h = new ToolHarness(tools: DemoMarkerTools.CatalogWith(DemoMarkerTools.Group)))
            {
                int count = SafetyLimits.ConfirmAboveElementCount + 1;
                string points = string.Join(",", Enumerable.Range(0, count).Select(i => "{\"x_mm\":" + (i * 100) + ",\"y_mm\":0}"));
                h.Confirmation.Answer = false;
                string before = h.Revit.Fingerprint();
                h.Fail(DemoMarkerTools.PlaceMarkers, "{\"level\":\"Level 1\",\"points\":[" + points + "]}");
                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(DemoMarkerTools.PlaceMarkers, asked.ToolName);
                Assert.Equal(count, asked.ElementCount);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);

                // Lệnh đọc của nhóm mới không chạm cổng.
                h.Ok(DemoMarkerTools.ListMarkers, "{}");
                Assert.Single(h.Confirmation.Asked);
            }
        }

        [Fact]
        public void NewWriteTool_SampleIsGathered_AndSafetyBypassTestsDemandASampleForEveryWriteTool()
        {
            // Cùng phép so của SafetyBypassTests.EveryWriteTool_HasASample_…, trên danh mục có thêm nhóm thử.
            IReadOnlyList<ToolSpec> withDemo = DemoMarkerTools.CatalogWith(DemoMarkerTools.Group);
            Assert.Equal(WriteNames(withDemo), WriteToolSamples.Create(new FakeRevit(), withDemo).Keys.OrderBy(n => n, StringComparer.Ordinal));
            Assert.Contains(DemoMarkerTools.PlaceMarkers, WriteToolSamples.Create(new FakeRevit(), withDemo).Keys);

            // Danh mục thật không có lệnh thử nên cũng không có mẫu của nó.
            Assert.DoesNotContain(DemoMarkerTools.PlaceMarkers, WriteToolSamples.Create(new FakeRevit()).Keys);

            // Lệnh ghi mới mà quên mẫu: phép so lệch đúng lệnh đó, nên SafetyBypassTests đỏ.
            IReadOnlyList<ToolSpec> withUnsampled = DemoMarkerTools.CatalogWith(DemoMarkerTools.Group, DemoMarkerTools.UnsampledGroup);
            List<string> missing = WriteNames(withUnsampled).Except(WriteToolSamples.Create(new FakeRevit(), withUnsampled).Keys).ToList();
            Assert.Equal(new[] { DemoMarkerTools.Unsampled }, missing);

            // Mẫu schema của nhóm mới cũng được gom, và qua được kiểm schema.
            Dictionary<string, string> schemaSamples = SchemaSamples.For(withDemo);
            foreach (ToolSpec tool in withDemo)
            {
                Schema.Check(tool.Schema, JsonParser.Parse(schemaSamples[tool.Name]));
            }
        }

        [Fact]
        public void EveryGatheredSample_BelongsToARealOrTestOnlyTool()
        {
            var known = new HashSet<string>(ToolNames.All.Concat(DemoMarkerTools.AllNames), StringComparer.Ordinal);
            Assert.All(WriteToolSamples.All(new FakeRevit()).Keys, name => Assert.Contains(name, known));
            Assert.All(SchemaSamples.All().Keys, name => Assert.Contains(name, known));
            Assert.All(WriteToolSamples.All(new FakeRevit()).Keys,
                name => Assert.True(DemoMarkerTools.AllNames.Contains(name) || ToolCatalog.CreateAll().Single(t => t.Name == name).Writes, name + " không phải lệnh ghi"));
        }

        [Fact]
        public void Reflection_GathersEverySampleSetWrittenInTheTests()
        {
            // Đếm thuộc tính trong mã nguồn bộ test và so với số hàm reflection tìm được: hàm mẫu khai sai chỗ (không static,
            // trong lớp lồng không quét tới…) thì số lệch, không lặng lẽ bị bỏ sót.
            string root = RepoLayout.PathOf("tests", "AIchatREVIT.Tests");
            string sep = Path.DirectorySeparatorChar.ToString();
            List<string> code = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains(sep + "obj" + sep) && !f.Contains(sep + "bin" + sep))
                .Select(f => string.Join("\n", File.ReadAllLines(f).Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal))))
                .ToList();
            int writeSets = code.Sum(c => Regex.Matches(c, @"^\s*\[WriteToolSampleSet(\(.*\))?\]\s*$", RegexOptions.Multiline).Count);
            int schemaSets = code.Sum(c => Regex.Matches(c, @"^\s*\[SchemaSampleSet\]\s*$", RegexOptions.Multiline).Count);

            IReadOnlyList<MethodInfo> writeMethods = WriteToolSamples.SampleSets();
            IReadOnlyList<MethodInfo> schemaMethods = SchemaSamples.SampleSets();
            Assert.Equal(writeSets, writeMethods.Count);
            Assert.Equal(schemaSets, schemaMethods.Count);
            Assert.True(writeSets >= 2 && schemaSets >= 2);

            // Bộ mẫu có từ trước đứng đầu (thứ tự chạy mẫu của các test cũ không đổi).
            Assert.Equal(nameof(WriteToolSamples.Core), writeMethods[0].Name);
            Assert.Equal(typeof(WriteToolSamples), writeMethods[0].DeclaringType);
            Assert.Equal(nameof(SchemaSamples.Core), schemaMethods[0].Name);
            Assert.Equal(new[] { ToolNames.CreateLevel, ToolNames.CreateGrids, ToolNames.CreateWalls }, WriteToolSamples.Create(new FakeRevit()).Keys.Take(3));

            // Lệnh "đếm phần tử đã có" khai cạnh mẫu; với các lệnh có từ trước đúng bốn lệnh Gd4AttackTests bỏ qua trước N0.
            Assert.Equal(
                new[] { ToolNames.CreateLevel, ToolNames.DeleteElements, ToolNames.MoveElements, ToolNames.SetParameter },
                writeMethods[0].GetCustomAttribute<WriteToolSampleSetAttribute>()!.CountsExistingElements.OrderBy(n => n, StringComparer.Ordinal));
            Assert.Subset(new HashSet<string>(WriteToolSamples.CountingExistingElements()), new HashSet<string>(writeMethods[0].GetCustomAttribute<WriteToolSampleSetAttribute>()!.CountsExistingElements));
        }

        [Fact]
        public void Catalog_RejectsDuplicateNames_AndToolsBuiltUnderAnotherName()
        {
            var duplicate = new ToolGroup("nc0-trung", new ToolEntry(ToolNames.ListLevels, "Trùng tên", () => ToolCatalog.CreateAll().Single(t => t.Name == ToolNames.ListLevels)));
            InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => ToolCatalog.Create(ToolGroups.All.Concat(new[] { duplicate })));
            Assert.Contains("list_levels", error.Message);
            Assert.Contains("nc0-trung", error.Message);

            var misnamed = new ToolGroup("nc0-sai-ten", new ToolEntry("demo_other_name", "Sai tên", () => ToolCatalog.CreateAll().Single(t => t.Name == ToolNames.ListLevels)));
            Assert.Throws<InvalidOperationException>(() => ToolCatalog.Create(new[] { misnamed }));

            Assert.Throws<ArgumentException>(() => new ToolEntry("demo_x", " ", () => ToolCatalog.CreateAll()[0]));
            Assert.Throws<ArgumentException>(() => new ToolEntry(" ", "Tên", () => ToolCatalog.CreateAll()[0]));
        }

        [Fact]
        public void ToolNamesAndDisplayNames_ComeFromTheRegisteredGroups()
        {
            Assert.Equal(ToolGroups.All.SelectMany(g => g.Tools).Select(t => t.Name), ToolNames.All);
            foreach (ToolEntry entry in ToolGroups.All.SelectMany(g => g.Tools))
            {
                Assert.Equal(entry.DisplayName, ToolNames.DisplayNames[entry.Name]);
            }

            Assert.Equal("core", ToolGroups.All[0].Name);
            Assert.Equal(SchemaTests.CoreToolNames, ToolGroups.All[0].Tools.Select(t => t.Name));
            Assert.Equal(ToolGroups.All.Count, ToolGroups.All.Select(g => g.Name).Distinct(StringComparer.Ordinal).Count());
            Assert.Equal("Xem danh sách skill vẽ", ToolNames.DisplayNames["list_skills"]);
            Assert.Equal("Đọc skill vẽ", ToolNames.DisplayNames["read_skill"]);
        }

        [Fact]
        public void ToolGroupsFile_HasTenPlaceholders_SpacedSoParallelWavesMergeWithoutConflict()
        {
            // Đợt nâng cấp 2 (M0): thêm năm chỗ giữ "// m1:" … "// m5:" sau "// nc10:", cùng kiểu: mười lăm chỗ giữ theo đúng thứ tự.
            string[] lines = File.ReadAllLines(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "ToolGroups.cs"));
            // Đợt LV1 (11/12/2026): các luồng của đợt thêm chỗ giữ "// lv1-<luồng>: " sau "// m5:" (cùng kiểu, mỗi chỗ một dòng trống ở trên).
            var marker = new Regex(@"^\s*// ((?:nc|m)\d+|lv1-[a-z0-9]+): ");
            List<int> markers = Enumerable.Range(0, lines.Length).Where(i => marker.IsMatch(lines[i])).ToList();
            List<string> slots = markers.Select(i => marker.Match(lines[i]).Groups[1].Value).ToList();
            Assert.Equal(
                Enumerable.Range(1, 10).Select(k => "nc" + k).Concat(Enumerable.Range(1, 5).Select(k => "m" + k)),
                slots.Take(15));
            Assert.All(slots.Skip(15), slot => Assert.StartsWith("lv1-", slot));

            int core = Array.FindIndex(lines, l => l.Trim() == "CoreTools.Group,");
            Assert.True(core >= 0 && core < markers[0], "nhóm có từ trước phải đứng trước mọi chỗ giữ");
            for (int k = 0; k < markers.Count; k++)
            {
                // Ngay trước mỗi chỗ giữ là một dòng trống: dòng đợt k thêm dưới chỗ giữ k không kề dòng đợt k + 1 thêm.
                Assert.True(lines[markers[k] - 1].Trim().Length == 0, "trước " + lines[markers[k]].Trim() + " phải có một dòng trống");
                int end = k + 1 < markers.Count ? markers[k + 1] - 1 : Array.FindIndex(lines, markers[k], l => l.Trim() == "};");
                for (int i = markers[k] + 1; i < end; i++)
                {
                    Assert.Matches(@"^\s*\w+\.Group,\s*$", lines[i]);
                }
            }
        }

        private static IEnumerable<string> WriteNames(IEnumerable<ToolSpec> tools) =>
            tools.Where(t => t.Writes).Select(t => t.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();
    }
}
