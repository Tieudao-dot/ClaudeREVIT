using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Settings;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Skills;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Skills;
using AIchatREVIT.Tests.Tools.Nc0;
using AIchatREVIT.Tools.Core;
using Xunit;
using Xunit.Abstractions;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>
    /// Bước 0 của đợt nâng cấp lệnh vẽ (LV1-0, 11/12/2026): nén toạ độ, hàm <c>Point</c>, bộ tham số Z dùng chung, ba trần chữ của
    /// <c>tools/list</c>, và chế độ "nạp lệnh theo nhu cầu" (công tắc tắt = như trước; bật = <c>_meta</c>, lời dặn, <c>--tools</c>).
    /// </summary>
    public sealed class Lv10NenTests
    {
        private readonly ITestOutputHelper _output;

        public Lv10NenTests(ITestOutputHelper output)
        {
            _output = output;
        }

        // ----- Point -----

        [Fact]
        public void PointForms_ReadBothShapes()
        {
            Assert.Equal(new XY(1200.5, -300), PointForms.Read(JsonParser.Parse("[1200.5, -300]")));
            Assert.Equal(new XY(1200.5, -300), PointForms.Read(JsonParser.Parse("{\"x_mm\":1200.5,\"y_mm\":-300}")));
            Assert.False(PointForms.TryRead(JsonParser.Parse("[1]"), out _));
            Assert.False(PointForms.TryRead(JsonParser.Parse("[1,2,3]"), out _));
            Assert.False(PointForms.TryRead(JsonParser.Parse("[1,\"2\"]"), out _));
            Assert.False(PointForms.TryRead(JsonParser.Parse("{\"x_mm\":1}"), out _));
            Assert.False(PointForms.TryRead(JsonParser.Parse("\"x\""), out _));
        }

        [Fact]
        public void PointForms_RandomPoints_RoundTripBetweenShapes()
        {
            var random = new Random(20261211);
            for (int i = 0; i < 500; i++)
            {
                var p = new XY(Math.Round((random.NextDouble() - 0.5) * 2e7, 3), Math.Round((random.NextDouble() - 0.5) * 2e7, 3));
                XY fromObject = PointForms.Read(PointForms.ToObject(p));
                XY fromArray = PointForms.Read(PointForms.ToArray(p));
                Assert.Equal(fromObject, fromArray);
                Assert.Equal(p.X, fromArray.X, 6);
                Assert.Equal(p.Y, fromArray.Y, 6);
                Assert.Equal(fromArray, PointForms.Read(JsonParser.Parse(PointForms.ToArray(fromArray).ToJson())));
            }
        }

        [Fact]
        public void PointSchema_AcceptsArray_AndObject_AndRejectsBadArrays()
        {
            ObjectSchema schema = new ObjectSchema().Required("at", Schema.Point("Where."));
            foreach (string ok in new[] { "{\"at\":[1,2]}", "{\"at\":{\"x_mm\":1,\"y_mm\":2}}" })
            {
                Schema.Check(schema, schema.Normalize(JsonParser.Parse(ok)));
                Schema.Check(schema, JsonParser.Parse(ok)); // mảng chưa chuẩn hoá vẫn qua bộ kiểm
            }

            foreach (string bad in new[] { "{\"at\":[1]}", "{\"at\":[1,2,3]}", "{\"at\":[1,\"a\"]}", "{\"at\":[1,2000000000]}", "{\"at\":[]}", "{\"at\":\"1,2\"}" })
            {
                Assert.Throws<ToolException>(() => Schema.Check(schema, schema.Normalize(JsonParser.Parse(bad))));
            }
        }

        [Fact]
        public void Normalize_TurnsArraysIntoObjects_InsideArraysAndObjects_AndKeepsTheRest()
        {
            ObjectSchema item = new ObjectSchema().Required("start", Schema.Point("s")).Required("end", Schema.Point("e")).Optional("name", Schema.Name("n"));
            var schema = new ObjectSchema().Required("items", new ArraySchema("i", item, 1, 10));
            JsonValue input = JsonParser.Parse("{\"items\":[{\"start\":[0,0],\"end\":{\"x_mm\":5,\"y_mm\":6},\"name\":\"a\"},{\"start\":[1,2],\"end\":[3,4]}]}");
            JsonValue output = schema.Normalize(input);

            Assert.Equal("{\"items\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5,\"y_mm\":6},\"name\":\"a\"},{\"start\":{\"x_mm\":1,\"y_mm\":2},\"end\":{\"x_mm\":3,\"y_mm\":4}}]}", output.ToJson());
            Assert.Contains("[0,0]", input.ToJson()); // đầu vào không bị sửa
            JsonValue legacy = JsonParser.Parse("{\"items\":[{\"start\":{\"x_mm\":1,\"y_mm\":2},\"end\":{\"x_mm\":3,\"y_mm\":4}}]}");
            Assert.Same(legacy, schema.Normalize(legacy)); // dạng cũ: không dựng lại gì
            Schema.Check(schema, output);
        }

        [Fact]
        public void CompactSchema_AdvertisesArrays_AndIsShorter_FullSchemaUnchanged()
        {
            ObjectSchema schema = new ObjectSchema().Required("at", Schema.Point("Where."));
            JsonValue full = schema.ToJson();
            JsonValue compact = schema.ToJson(true);
            Assert.Equal("object", full["properties"]["at"]["type"].AsString);
            Assert.Equal("array", compact["properties"]["at"]["type"].AsString);
            Assert.Equal(2, compact["properties"]["at"]["minItems"].AsInt64);
            Assert.Equal(2, compact["properties"]["at"]["maxItems"].AsInt64);
            Assert.Equal("number", compact["properties"]["at"]["items"]["type"].AsString);
            Assert.True(compact.ToJson().Length < full.ToJson().Length);
            Assert.Equal(full.ToJson(), schema.ToJson(false).ToJson());
        }

        [Fact]
        public void CreateWalls_AcceptsArrayPoints_AndLegacyPoints_WithTheSameResult()
        {
            string legacy;
            string compact;
            using (var h = new ToolHarness())
            {
                legacy = h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}").ToJson();
            }

            using (var h = new ToolHarness())
            {
                compact = h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,0],\"end\":[5000,0]}]}").ToJson();
            }

            Assert.Equal(legacy, compact);
        }

        [Fact]
        public void BadArrayPoint_IsRejectedWithAReadableMessage_AndNothingChanges()
        {
            using (var h = new ToolHarness())
            {
                string error = h.Fail(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":[0],\"end\":[5000,0]}]}");
                Assert.Contains("[x, y]", error);
                Assert.Empty(h.Revit.Committed);
            }
        }

        // ----- Bộ tham số Z -----

        [Fact]
        public void ZParameters_AddFiveOptionalProperties_AndReadThem()
        {
            ObjectSchema schema = ZParameters.AddTo(new ObjectSchema());
            Assert.Equal(new[] { "base_level", "base_offset_mm", "top_level", "top_offset_mm", "height_mm" }, schema.Properties.Select(p => p.Name));
            Assert.All(schema.Properties, p => Assert.False(p.IsRequired));

            ZSpec empty = ZParameters.Read(JsonParser.Parse("{}"));
            Assert.Null(empty.BaseLevel);
            Assert.Null(empty.TopLevel);
            Assert.Null(empty.HeightMm);
            Assert.Equal(ToolLimits.DefaultBaseOffsetMm, empty.BaseOffsetMm);
            Assert.Equal(ToolLimits.DefaultTopOffsetMm, empty.TopOffsetMm);

            ZSpec top = ZParameters.Read(JsonParser.Parse("{\"base_level\":\"L1\",\"base_offset_mm\":-100,\"top_level\":\"L2\",\"top_offset_mm\":250}"));
            Assert.Equal("L1", top.BaseLevel);
            Assert.Equal(-100, top.BaseOffsetMm);
            Assert.Equal("L2", top.TopLevel);
            Assert.Equal(250, top.TopOffsetMm);
            Assert.Null(top.HeightMm);

            Assert.Equal(3200, ZParameters.Read(JsonParser.Parse("{\"height_mm\":3200}")).HeightMm);
        }

        [Fact]
        public void ZParameters_HeightCannotBeCombinedWithATop_AndTheSchemaChecksRanges()
        {
            Assert.Throws<ToolException>(() => ZParameters.Read(JsonParser.Parse("{\"height_mm\":3000,\"top_level\":\"L2\"}")));
            Assert.Throws<ToolException>(() => ZParameters.Read(JsonParser.Parse("{\"height_mm\":3000,\"top_offset_mm\":10}")));

            ObjectSchema schema = ZParameters.AddTo(new ObjectSchema());
            Schema.Check(schema, JsonParser.Parse("{\"height_mm\":3000}"));
            Assert.Throws<ToolException>(() => Schema.Check(schema, JsonParser.Parse("{\"height_mm\":0}")));
            Assert.Throws<ToolException>(() => Schema.Check(schema, JsonParser.Parse("{\"height_mm\":-5}")));
            Assert.Throws<ToolException>(() => Schema.Check(schema, JsonParser.Parse("{\"base_offset_mm\":99999999}")));
            Assert.Throws<ToolException>(() => Schema.Check(schema, JsonParser.Parse("{\"unknown_mm\":1}")));
            Assert.Throws<ArgumentException>(() => ZParameters.AddTo(ZParameters.AddTo(new ObjectSchema()))); // trùng khoá: báo lỗi, không ghi đè
        }

        [Fact]
        public void ZParameters_RandomValues_ReadBackExactly()
        {
            var random = new Random(11122026);
            ObjectSchema schema = ZParameters.AddTo(new ObjectSchema());
            for (int i = 0; i < 300; i++)
            {
                double baseOffset = Math.Round((random.NextDouble() - 0.5) * 20000, 1);
                double topOffset = Math.Round((random.NextDouble() - 0.5) * 20000, 1);
                string json = "{\"base_level\":\"A" + i.ToString(CultureInfo.InvariantCulture) + "\",\"base_offset_mm\":" + baseOffset.ToString("R", CultureInfo.InvariantCulture)
                    + ",\"top_level\":\"B\",\"top_offset_mm\":" + topOffset.ToString("R", CultureInfo.InvariantCulture) + "}";
                JsonValue args = JsonParser.Parse(json);
                Schema.Check(schema, args);
                ZSpec spec = ZParameters.Read(args);
                Assert.Equal(baseOffset, spec.BaseOffsetMm);
                Assert.Equal(topOffset, spec.TopOffsetMm);
                Assert.Equal("A" + i.ToString(CultureInfo.InvariantCulture), spec.BaseLevel);
            }
        }

        // ----- Ba trần chữ và chế độ nạp theo nhu cầu -----

        private static IMcpToolProvider Provider(ToolHarness h, SkillSandbox box) =>
            new CompositeToolProvider(h.Service, new CommandLoggedTools(new SkillToolProvider(box.Library()), h.Log));

        [Fact]
        public void ThreeBudgets_HoldInBothModes_AndEveryDescriptionFits()
        {
            using (var box = new SkillSandbox())
            using (var h = new ToolHarness())
            {
                IReadOnlyList<McpToolDefinition> tools = Provider(h, box).ListTools();
                int eagerAll = tools.Sum(t => t.ToJson().ToJson().Length) + 2 * (tools.Count - 1) + 2;
                int onDemandAll = tools.Sum(t => t.ToJson(true, OnDemandTools.CoreSet.Contains(t.Name)).ToJson().Length);
                int onDemandEager = tools.Where(t => OnDemandTools.CoreSet.Contains(t.Name)).Sum(t => t.ToJson(true, true).ToJson().Length);
                int coreFound = tools.Count(t => OnDemandTools.CoreSet.Contains(t.Name));

                _output.WriteLine("tools/list: " + tools.Count + " lệnh; nạp hết (công tắc tắt) " + eagerAll + " ký tự; công tắc bật: tổng " + onDemandAll
                    + ", nạp sẵn " + onDemandEager + " (" + coreFound + " lệnh lõi); lời dặn " + OnDemandTools.Instructions.Length + " ký tự.");

                Assert.True(eagerAll <= ToolListBudget.EagerAllMax, "nạp hết dài " + eagerAll);
                Assert.True(onDemandEager <= ToolListBudget.OnDemandEagerMax, "phần nạp sẵn dài " + onDemandEager);
                Assert.True(onDemandAll <= ToolListBudget.AllToolsMax, "kho lệnh dài " + onDemandAll);
                Assert.True(onDemandAll < eagerAll, "schema gọn phải ngắn hơn");
                Assert.True(coreFound >= 9, "thiếu lệnh lõi: chỉ " + coreFound);
                foreach (McpToolDefinition tool in tools)
                {
                    Assert.True(tool.Description.Length <= ToolListBudget.DescriptionMax, tool.Name + " có mô tả dài " + tool.Description.Length);
                }

                Assert.True(OnDemandTools.Instructions.Length <= ToolListBudget.DescriptionMax);
                Assert.Equal(McpLimits.MaxInstructionsChars, ToolListBudget.DescriptionMax);
            }
        }

        [Fact]
        public void Instructions_NameEveryTool_AndNoGhostTool()
        {
            using (var box = new SkillSandbox())
            using (var h = new ToolHarness())
            {
                HashSet<string> names = Provider(h, box).ListTools().Select(t => t.Name).ToHashSet();
                var missing = names.Where(name => !System.Text.RegularExpressions.Regex.IsMatch(OnDemandTools.Instructions, @"(?<![a-z_])" + name + @"(?![a-z_])")).ToList();
                Assert.True(missing.Count == 0, "lời dặn của chế độ nạp theo nhu cầu thiếu tên lệnh " + string.Join(", ", missing) + ": thêm vào nhóm hợp ở OnDemandTools.Instructions");

                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(OnDemandTools.Instructions, @"\b[a-z]+(?:_[a-z]+)+\b"))
                {
                    Assert.True(names.Contains(m.Value) || m.Value == "run_steps", "lời dặn nhắc lệnh không có: " + m.Value);
                }
            }
        }

        [Fact]
        public async Task OverHttp_DefaultEndpointIsUnchanged_OnDemandEndpointMarksCoreTools()
        {
            using (var box = new SkillSandbox())
            using (var h = new ToolHarness())
            {
                var options = new McpServerOptions
                {
                    Instructions = "EAGER",
                    OnDemandInstructions = OnDemandTools.Instructions,
                    AlwaysLoadTools = OnDemandTools.CoreSet,
                };
                using (var server = new McpHttpServer(Provider(h, box), McpToken.FromValue(AIchatREVIT.Tests.Mcp.RawHttp.Token), options))
                {
                    server.Start();

                    // Đường dẫn cũ: không _meta, schema đầy đủ, lời dặn cũ.
                    JsonValue eager = (await AIchatREVIT.Tests.Mcp.RawHttp.RpcAsync(server.Port, "tools/list")).Json["result"]["tools"];
                    Assert.All(eager.Items, t => Assert.True(t["_meta"].IsMissing));
                    Assert.Equal(Provider(h, box).ListTools().Select(t => t.ToJson().ToJson()), eager.Items.Select(t => t.ToJson()));
                    JsonValue init = (await AIchatREVIT.Tests.Mcp.RawHttp.RpcAsync(server.Port, "initialize",
                        JsonParser.Parse("{\"protocolVersion\":\"2025-06-18\",\"capabilities\":{},\"clientInfo\":{\"name\":\"t\",\"version\":\"1\"}}"))).Json["result"];
                    Assert.Equal("EAGER", init["instructions"].AsString);

                    // Đường dẫn nạp theo nhu cầu.
                    string target = "/mcp?" + McpServerDefaults.OnDemandQuery;
                    JsonValue lazy = (await PostTo(server.Port, target, "tools/list")).Json["result"]["tools"];
                    var marked = lazy.Items.Where(t => !t["_meta"].IsMissing).Select(t => t["name"].AsString!).ToList();
                    Assert.NotEmpty(marked);
                    Assert.All(marked, name => Assert.Contains(name, OnDemandTools.CoreSet));
                    Assert.True(lazy.Items.Single(t => t["name"].AsString == ToolNames.CreateWalls)["_meta"]["anthropic/alwaysLoad"].AsBoolean);
                    Assert.True(lazy.ToJson().Length < eager.ToJson().Length);
                    JsonValue lazyInit = (await PostTo(server.Port, target, "initialize",
                        "{\"protocolVersion\":\"2025-06-18\",\"capabilities\":{},\"clientInfo\":{\"name\":\"t\",\"version\":\"1\"}}")).Json["result"];
                    Assert.Equal(OnDemandTools.Instructions, lazyInit["instructions"].AsString);

                    // Truy vấn lạ: coi như đường dẫn cũ.
                    JsonValue odd = (await PostTo(server.Port, "/mcp?load=other", "tools/list")).Json["result"]["tools"];
                    Assert.All(odd.Items, t => Assert.True(t["_meta"].IsMissing));
                }
            }
        }

        private static async Task<AIchatREVIT.Tests.Mcp.HttpReply> PostTo(int port, string target, string method, string? paramsJson = null)
        {
            string body = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"" + method + "\"" + (paramsJson == null ? string.Empty : ",\"params\":" + paramsJson) + "}";
            string request = "POST " + target + " HTTP/1.1\r\nHost: 127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture)
                + "\r\nAuthorization: Bearer " + AIchatREVIT.Tests.Mcp.RawHttp.Token + "\r\nContent-Type: application/json\r\nAccept: application/json, text/event-stream\r\nContent-Length: "
                + System.Text.Encoding.UTF8.GetByteCount(body).ToString(CultureInfo.InvariantCulture) + "\r\nConnection: close\r\n\r\n" + body;
            return await AIchatREVIT.Tests.Mcp.RawHttp.SendAsync(port, System.Text.Encoding.UTF8.GetBytes(request));
        }

        // ----- File cấu hình và dòng lệnh -----

        [Fact]
        public void Config_EagerKeepsAlwaysLoad_OnDemandDropsIt_AndBothFilesAreCleaned()
        {
            McpToken token = McpToken.FromValue("tok");
            JsonValue eager = JsonParser.Parse(McpClientConfigFile.BuildJson("http://127.0.0.1:5/mcp", token, TimeSpan.FromMinutes(5)))["mcpServers"]["aichatrevit"];
            JsonValue lazy = JsonParser.Parse(McpClientConfigFile.BuildJson("http://127.0.0.1:5/mcp?load=ondemand", token, TimeSpan.FromMinutes(5), true))["mcpServers"]["aichatrevit"];
            Assert.True(eager["alwaysLoad"].AsBoolean);
            Assert.True(lazy["alwaysLoad"].IsMissing);
            Assert.Equal("http://127.0.0.1:5/mcp?load=ondemand", lazy["url"].AsString);
            Assert.Equal(eager["headers"].ToJson(), lazy["headers"].ToJson());
            Assert.Equal(eager["timeout"].AsInt64, lazy["timeout"].AsInt64);

            string dir = Path.Combine(Path.GetTempPath(), "aichat-lv10-" + Guid.NewGuid().ToString("N"));
            try
            {
                McpClientConfigFile file = McpClientConfigFile.Write(dir, "http://127.0.0.1:1/mcp", "http://127.0.0.1:1/mcp?load=ondemand", token, TimeSpan.FromMinutes(5));
                Assert.NotNull(file.OnDemandPath);
                Assert.True(File.Exists(file.Path));
                Assert.True(File.Exists(file.OnDemandPath!));
                Assert.DoesNotContain("alwaysLoad", File.ReadAllText(file.OnDemandPath!));
                Assert.Empty(Directory.GetFiles(Path.Combine(dir, "mcp"), "*.tmp"));
                file.Dispose();
                Assert.Empty(Directory.GetFiles(Path.Combine(dir, "mcp")));

                McpClientConfigFile single = McpClientConfigFile.Write(dir, "http://127.0.0.1:2/mcp", token, TimeSpan.FromMinutes(5));
                Assert.Null(single.OnDemandPath);
                single.Dispose();
            }
            finally
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                }
            }
        }

        [Fact]
        public void CommandLine_SwitchOffIsExactlyAsBefore_SwitchOnUsesToolSearch()
        {
            IReadOnlyList<string> before = ClaudeCommandLine.ForTurn("rules.md", "c.json", "aichatrevit", null);
            IReadOnlyList<string> off = ClaudeCommandLine.ForTurn("rules.md", "c.json", "aichatrevit", null, ClaudeRunPreferences.Default, false);
            Assert.Equal(before, off);
            List<string> list = off.ToList();
            Assert.Equal(string.Empty, list[list.IndexOf("--tools") + 1]);
            Assert.Equal("mcp__aichatrevit__*", list[list.IndexOf("--allowedTools") + 1]);

            List<string> on = ClaudeCommandLine.ForTurn("rules.md", "c2.json", "aichatrevit", null, ClaudeRunPreferences.Default, true).ToList();
            Assert.Equal("ToolSearch", on[on.IndexOf("--tools") + 1]);
            Assert.Equal("mcp__aichatrevit__*,ToolSearch", on[on.IndexOf("--allowedTools") + 1]);
            Assert.Equal("c2.json", on[on.IndexOf("--mcp-config") + 1]);
            Assert.Contains("--strict-mcp-config", on);
            Assert.Equal("dontAsk", on[on.IndexOf("--permission-mode") + 1]);
            Assert.DoesNotContain("--bare", on);
        }

        [Fact]
        public void Preferences_OnDemandToggle_DefaultsOff_PersistsOnlyWhenOn_AndReachesTheRunPreferences()
        {
            Assert.False(ClaudeRunPreferences.Default.OnDemandTools);
            Assert.False(ChatPreferences.Default.OnDemandTools);
            Assert.True(ClaudeRunPreferences.Default.IsDefault);
            Assert.False(new ClaudeRunPreferences(null, ClaudeEffort.Default, true).IsDefault);

            string dir = Path.Combine(Path.GetTempPath(), "aichat-lv10p-" + Guid.NewGuid().ToString("N"));
            try
            {
                var file = new ChatPreferencesFile(dir);
                file.Save(new ChatPreferences("sonnet", ClaudeEffort.High));
                Assert.Equal("{\"model\":\"sonnet\",\"effort\":\"high\"}", File.ReadAllText(file.Path)); // khoá mới chỉ ghi khi bật
                file.Save(new ChatPreferences("sonnet", ClaudeEffort.High, true));
                Assert.Equal("{\"model\":\"sonnet\",\"effort\":\"high\",\"onDemandTools\":true}", File.ReadAllText(file.Path));
                Assert.True(file.Load().OnDemandTools);
                Assert.True(file.Load().ToRunPreferences().OnDemandTools);

                var chat = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher(), null, null);
                var store = new MemoryChatPreferencesStore();
                ClaudeRunPreferences? applied = null;
                chat.AttachSettings(store, run => applied = run);
                Assert.False(chat.Settings.OnDemandToolsEnabled);
                Assert.False(applied!.OnDemandTools);

                chat.Settings.OnDemandToolsEnabled = true;
                Assert.True(applied.OnDemandTools);
                Assert.True(store.Current.OnDemandTools);
                chat.Settings.OnDemandToolsEnabled = false;
                Assert.False(applied.OnDemandTools);
                Assert.False(store.Current.OnDemandTools);
            }
            finally
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                }
            }
        }

        [Fact]
        public void ChangingModelOrEffort_KeepsTheToggle()
        {
            var chat = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher(), null, null);
            var store = new MemoryChatPreferencesStore(new ChatPreferences(null, ClaudeEffort.Default, true));
            ClaudeRunPreferences? applied = null;
            chat.AttachSettings(store, run => applied = run);
            Assert.True(applied!.OnDemandTools);
            chat.Settings.Efforts.First(e => e.Key == "high").IsSelected = true;
            Assert.True(store.Current.OnDemandTools);
            Assert.Equal(ClaudeEffort.High, store.Current.Effort);
        }
    }
}
