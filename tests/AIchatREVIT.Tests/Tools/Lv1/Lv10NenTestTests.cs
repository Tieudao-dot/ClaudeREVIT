using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Settings;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Skills;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tests.Skills;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>
    /// Bước test LV1-0: thử phá phần nền (công tắc nạp lệnh theo nhu cầu, nén toạ độ, đường dẫn MCP). Chỉ thêm test, không đổi hành vi.
    /// </summary>
    public sealed class Lv10NenTestTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        private static ClaudeCodeOptions FastOptions(string dir, bool withOnDemand = true) => new ClaudeCodeOptions
        {
            StartupTimeout = TimeSpan.FromSeconds(10),
            SilenceNotice = TimeSpan.FromSeconds(30),
            TextFlushInterval = TimeSpan.FromMilliseconds(40),
            ExitAfterResultGrace = TimeSpan.FromSeconds(3),
            WatchInterval = TimeSpan.FromMilliseconds(20),
            McpConfigPath = Path.Combine(dir, "mcp-eager.json"),
            McpOnDemandConfigPath = withOnDemand ? Path.Combine(dir, "mcp-ondemand.json") : null,
        };

        private ClaudeCodeBackend Backend(FakeLauncher launcher, ClaudeCodeOptions options, ClaudeVersion version) =>
            new ClaudeCodeBackend(new FixedInstallation(version), launcher, new ClaudeWorkspace(_temp.Path), options);

        private static FakeLauncher QuickLauncher() => new FakeLauncher(p => Task.Run(() =>
        {
            p.WriteLine(StreamSamples.Init);
            p.WriteLine(StreamSamples.ResultSuccess);
            p.Exit(0);
        }));

        private static async Task Turn(ClaudeCodeBackend backend, RecordingTurnSink? sink = null)
        {
            Task task = backend.RunTurnAsync(new ChatTurnRequest("x"), sink ?? new RecordingTurnSink(), CancellationToken.None);
            Assert.Same(task, await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(20))));
            await task;
        }

        private static string ValueOf(IReadOnlyList<string> args, string flag)
        {
            List<string> list = args.ToList();
            return list[list.IndexOf(flag) + 1];
        }

        private static void AssertSafeFlags(IReadOnlyList<string> args)
        {
            Assert.Contains("--strict-mcp-config", args);
            Assert.Equal("dontAsk", ValueOf(args, "--permission-mode"));
            Assert.DoesNotContain("--bare", args);
            Assert.DoesNotContain("--dangerously-skip-permissions", args);
            Assert.DoesNotContain("--allow-dangerously-skip-permissions", args);
            Assert.Equal(1, args.Count(a => a == "--tools"));
            Assert.Equal(1, args.Count(a => a == "--allowedTools"));
            Assert.Equal(1, args.Count(a => a == "--mcp-config"));
            Assert.Contains("--disable-slash-commands", args);
        }

        // ----- Công tắc ở lớp Backend: tắt / bật / bản cũ / thiếu file / đổi giữa phiên -----

        [Fact]
        public async Task Backend_SwitchOff_UsesEagerConfig_EmptyTools_EvenWhenOnDemandFileExists()
        {
            ClaudeCodeOptions options = FastOptions(_temp.Path);
            FakeLauncher launcher = QuickLauncher();
            var sink = new RecordingTurnSink();
            await Turn(Backend(launcher, options, new ClaudeVersion(2, 1, 340)), sink);

            IReadOnlyList<string> args = launcher.Last.Spec.Arguments;
            Assert.Equal(options.McpConfigPath, ValueOf(args, "--mcp-config"));
            Assert.Equal(string.Empty, ValueOf(args, "--tools"));
            Assert.Equal("mcp__aichatrevit__*", ValueOf(args, "--allowedTools"));
            Assert.Empty(sink.Notices);
            AssertSafeFlags(args);
            // Giống từng ký tự dòng lệnh cũ.
            Assert.Equal(ClaudeCommandLine.ForTurn(launcher.Last.Spec.Arguments[launcher.Last.Spec.Arguments.ToList().IndexOf("--append-system-prompt-file") + 1],
                options.McpConfigPath, "aichatrevit", null), args);
        }

        [Fact]
        public async Task Backend_SwitchOn_NewClaude_UsesOnDemandConfig_ToolSearchOnly_NoOtherBuiltInTool()
        {
            ClaudeCodeOptions options = FastOptions(_temp.Path);
            options.RunPreferences = new ClaudeRunPreferences(null, ClaudeEffort.Default, true);
            FakeLauncher launcher = QuickLauncher();
            var sink = new RecordingTurnSink();
            await Turn(Backend(launcher, options, new ClaudeVersion(2, 1, 340)), sink);

            IReadOnlyList<string> args = launcher.Last.Spec.Arguments;
            Assert.Equal(options.McpOnDemandConfigPath, ValueOf(args, "--mcp-config"));
            Assert.Equal("ToolSearch", ValueOf(args, "--tools"));
            string[] allowed = ValueOf(args, "--allowedTools").Split(',');
            Assert.Equal(new[] { "mcp__aichatrevit__*", "ToolSearch" }, allowed);
            Assert.Empty(sink.Notices);
            AssertSafeFlags(args);
            // Không có công cụ có sẵn nào khác của Claude Code (Bash, Read, Edit, Write, WebFetch...) ở bất kỳ cờ nào.
            foreach (string banned in new[] { "Bash", "Read", "Edit", "Write", "WebFetch", "WebSearch", "Task", "Agent", "Glob", "Grep", "NotebookEdit", "default" })
            {
                Assert.DoesNotContain(args, a => a.Split(',').Contains(banned));
            }
        }

        [Theory]
        [InlineData(2, 1, 284, false)]
        [InlineData(2, 1, 285, true)]
        [InlineData(2, 1, 286, true)]
        [InlineData(2, 2, 0, true)]
        [InlineData(3, 0, 0, true)]
        [InlineData(2, 1, 248, false)]
        public async Task Backend_SwitchOn_VersionThreshold_Is_2_1_285(int major, int minor, int patch, bool expectOnDemand)
        {
            ClaudeCodeOptions options = FastOptions(_temp.Path);
            options.RunPreferences = new ClaudeRunPreferences(null, ClaudeEffort.Default, true);
            FakeLauncher launcher = QuickLauncher();
            var sink = new RecordingTurnSink();
            await Turn(Backend(launcher, options, new ClaudeVersion(major, minor, patch)), sink);

            IReadOnlyList<string> args = launcher.Last.Spec.Arguments;
            AssertSafeFlags(args);
            if (expectOnDemand)
            {
                Assert.Equal(options.McpOnDemandConfigPath, ValueOf(args, "--mcp-config"));
                Assert.Equal("ToolSearch", ValueOf(args, "--tools"));
            }
            else
            {
                // Bản cũ: tự nạp hết như trước, kèm đúng một dòng báo.
                Assert.Equal(options.McpConfigPath, ValueOf(args, "--mcp-config"));
                Assert.Equal(string.Empty, ValueOf(args, "--tools"));
                Assert.Equal("mcp__aichatrevit__*", ValueOf(args, "--allowedTools"));
                Assert.Single(sink.Notices);
            }
        }

        [Fact]
        public async Task Backend_SwitchOn_WithoutOnDemandFile_FallsBackToEager_AndNoticesOnce()
        {
            ClaudeCodeOptions options = FastOptions(_temp.Path, withOnDemand: false);
            options.RunPreferences = new ClaudeRunPreferences(null, ClaudeEffort.Default, true);
            FakeLauncher launcher = QuickLauncher();
            ClaudeCodeBackend backend = Backend(launcher, options, new ClaudeVersion(2, 1, 340));
            var first = new RecordingTurnSink();
            var second = new RecordingTurnSink();
            await Turn(backend, first);
            await Turn(backend, second);

            Assert.Single(first.Notices);
            Assert.Empty(second.Notices);
            foreach (FakeChildProcess process in launcher.Started)
            {
                Assert.Equal(options.McpConfigPath, ValueOf(process.Spec.Arguments, "--mcp-config"));
                Assert.Equal(string.Empty, ValueOf(process.Spec.Arguments, "--tools"));
                AssertSafeFlags(process.Spec.Arguments);
            }
        }

        [Fact]
        public async Task Backend_ToggleChangedBetweenTurns_EachTurnFollowsTheNewValue_NoMixedConfig()
        {
            ClaudeCodeOptions options = FastOptions(_temp.Path);
            FakeLauncher launcher = QuickLauncher();
            ClaudeCodeBackend backend = Backend(launcher, options, new ClaudeVersion(2, 1, 340));
            bool[] sequence = { false, true, true, false, true, false };
            foreach (bool on in sequence)
            {
                options.RunPreferences = new ClaudeRunPreferences("sonnet", ClaudeEffort.Medium, on);
                await Turn(backend);
                IReadOnlyList<string> args = launcher.Last.Spec.Arguments;
                AssertSafeFlags(args);
                Assert.Equal(on ? options.McpOnDemandConfigPath : options.McpConfigPath, ValueOf(args, "--mcp-config"));
                Assert.Equal(on ? "ToolSearch" : string.Empty, ValueOf(args, "--tools"));
                Assert.Equal(on ? "mcp__aichatrevit__*,ToolSearch" : "mcp__aichatrevit__*", ValueOf(args, "--allowedTools"));
                Assert.Equal("sonnet", ValueOf(args, "--model"));
            }

            Assert.Equal(sequence.Length, launcher.Started.Count);
        }

        [Fact]
        public void CommandLine_AllowedTools_WhenOn_IsExactlyMcpPatternPlusToolSearch_ForAnyServerName()
        {
            foreach (bool on in new[] { false, true })
            {
                IReadOnlyList<string> args = ClaudeCommandLine.ForTurn("r.md", "c.json", "aichatrevit", "00000000-0000-4000-8000-000000000000", new ClaudeRunPreferences("opus", ClaudeEffort.High, on), on);
                string allowed = ValueOf(args, "--allowedTools");
                Assert.Equal(on ? "mcp__aichatrevit__*,ToolSearch" : "mcp__aichatrevit__*", allowed);
                Assert.Equal(on ? "ToolSearch" : string.Empty, ValueOf(args, "--tools"));
                AssertSafeFlags(args);
            }
        }

        [Fact]
        public void RunPreferences_FromSaved_KeepsToggle_AndBadModelDoesNotDropIt()
        {
            ClaudeRunPreferences p = ClaudeRunPreferences.FromSaved("--tools", ClaudeEffort.High, true);
            Assert.Null(p.Model);
            Assert.True(p.OnDemandTools);
            Assert.Equal(ClaudeEffort.High, p.Effort);
            Assert.False(ClaudeRunPreferences.FromSaved("sonnet", ClaudeEffort.Default).OnDemandTools);
        }

        // ----- File cài đặt hỏng / thiếu / sai kiểu: mặc định TẮT -----

        [Theory]
        [InlineData("")]
        [InlineData("{")]
        [InlineData("not json")]
        [InlineData("[]")]
        [InlineData("null")]
        [InlineData("\"onDemandTools\"")]
        [InlineData("{}")]
        [InlineData("{\"model\":\"sonnet\"}")]
        [InlineData("{\"onDemandTools\":\"true\"}")]
        [InlineData("{\"onDemandTools\":1}")]
        [InlineData("{\"onDemandTools\":\"yes\"}")]
        [InlineData("{\"onDemandTools\":null}")]
        [InlineData("{\"onDemandTools\":[true]}")]
        [InlineData("{\"onDemandTools\":{\"v\":true}}")]
        [InlineData("{\"onDemandTools\":false}")]
        [InlineData("{\"ondemandtools\":true}")]
        [InlineData("{\"OnDemandTools\":true}")]
        [InlineData("{\"onDemandTools\":0}")]
        public void PreferencesFile_BadOrMissingToggle_LoadsAsOff(string content)
        {
            var file = new ChatPreferencesFile(_temp.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(file.Path)!);
            File.WriteAllText(file.Path, content);
            ChatPreferences loaded = file.Load();
            Assert.False(loaded.OnDemandTools, content);
            Assert.False(loaded.ToRunPreferences().OnDemandTools);
        }

        [Fact]
        public void PreferencesFile_Missing_LoadsAsOff()
        {
            var file = new ChatPreferencesFile(Path.Combine(_temp.Path, "none"));
            Assert.False(file.Load().OnDemandTools);
        }

        [Fact]
        public void PreferencesFile_OnlyTrueTurnsItOn_AndOversizeFileIsIgnored()
        {
            var file = new ChatPreferencesFile(_temp.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(file.Path)!);
            File.WriteAllText(file.Path, "{\"onDemandTools\":true}");
            Assert.True(file.Load().OnDemandTools);
            File.WriteAllText(file.Path, "{\"onDemandTools\":true,\"x\":\"" + new string('a', ChatPreferencesFile.MaxChars + 10) + "\"}");
            Assert.False(file.Load().OnDemandTools); // file quá lớn: về mặc định, không đọc nửa chừng
        }

        // ----- Toạ độ: thử phá qua đường gọi lệnh thật -----

        private const string WallStart = "{\"level\":\"Level 1\",\"segments\":[{\"start\":";

        [Theory]
        [InlineData("[]")]
        [InlineData("[1]")]
        [InlineData("[1,2,3]")]
        [InlineData("[1,2,3,4]")]
        [InlineData("[null,null]")]
        [InlineData("[1,null]")]
        [InlineData("[\"1\",\"2\"]")]
        [InlineData("[1,\"2\"]")]
        [InlineData("[true,false]")]
        [InlineData("[[1,2],[3,4]]")]
        [InlineData("[[1],2]")]
        [InlineData("[{\"x_mm\":1},2]")]
        [InlineData("[1e999,2]")]
        [InlineData("[-1e999,2]")]
        [InlineData("[1,1e308]")]
        [InlineData("[99999999999,2]")]
        [InlineData("[1,-99999999999]")]
        [InlineData("[1e30,2]")]
        [InlineData("null")]
        [InlineData("\"1,2\"")]
        [InlineData("5")]
        [InlineData("true")]
        [InlineData("{}")]
        [InlineData("{\"x_mm\":1}")]
        [InlineData("{\"x_mm\":1,\"y_mm\":\"2\"}")]
        [InlineData("{\"x_mm\":1,\"y_mm\":2,\"z_mm\":3}")]
        [InlineData("{\"x\":1,\"y\":2}")]
        public void BadPoints_AreRejected_AndNothingIsWritten(string badPoint)
        {
            using (var h = new ToolHarness())
            {
                string error = h.Fail(ToolNames.CreateWalls, WallStart + badPoint + ",\"end\":[5000,0]}]}");
                Assert.False(string.IsNullOrEmpty(error));
                Assert.Empty(h.Revit.Committed);
                string error2 = h.Fail(ToolNames.CreateWalls, WallStart + "[0,0],\"end\":" + badPoint + "}]}");
                Assert.False(string.IsNullOrEmpty(error2));
                Assert.Empty(h.Revit.Committed);
            }
        }

        /// <summary>
        /// Lệnh chỉ đọc đọc thẳng <c>x_mm</c> / <c>y_mm</c> (như mã đợt trước có thể làm): <c>ToolService</c> phải đưa nó dạng object
        /// kể cả khi Claude gửi mảng <c>[x, y]</c>. Nếu ai bỏ bước chuẩn hoá thì chỉ <c>Args.PointMm</c> còn chạy, lệnh đọc thẳng sẽ hỏng.
        /// </summary>
        [Fact]
        public void ToolService_HandsTheToolTheObjectForm_EvenWhenClaudeSentAnArray()
        {
            ObjectSchema schema = new ObjectSchema().Required("at", Schema.Point("Where.")).Optional("list", new ArraySchema("l", Schema.Point("p"), 1, 5));
            var probe = new ToolSpec("lv10_probe", "test", schema, false, false, args => context =>
                JsonValue.NewObject()
                    .Add("x", args["at"]["x_mm"])
                    .Add("y", args["at"]["y_mm"])
                    .Add("second", args["list"].IsMissing ? JsonValue.From(0) : args["list"][1]["y_mm"]));
            using (var h = new ToolHarness(tools: new[] { probe }))
            {
                JsonValue viaArray = h.Ok("lv10_probe", "{\"at\":[12.5,-7],\"list\":[[1,2],{\"x_mm\":3,\"y_mm\":4}]}");
                JsonValue viaObject = h.Ok("lv10_probe", "{\"at\":{\"x_mm\":12.5,\"y_mm\":-7},\"list\":[[1,2],{\"x_mm\":3,\"y_mm\":4}]}");
                Assert.Equal(viaObject.ToJson(), viaArray.ToJson());
                Assert.Equal(12.5, viaArray["x"].AsDouble);
                Assert.Equal(4, viaArray["second"].AsDouble);
            }
        }

        [Fact]
        public void MixedPointForms_InOneCommand_GiveTheSameResultAsAllLegacy()
        {
            string legacy;
            string mixed;
            using (var h = new ToolHarness())
            {
                legacy = h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":["
                    + "{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}},"
                    + "{\"start\":{\"x_mm\":5000,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":4000}}]}").ToJson();
            }

            using (var h = new ToolHarness())
            {
                mixed = h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":["
                    + "{\"start\":[0,0],\"end\":{\"x_mm\":5000,\"y_mm\":0}},"
                    + "{\"start\":{\"x_mm\":5000,\"y_mm\":0},\"end\":[5000,4000]}]}").ToJson();
            }

            Assert.Equal(legacy, mixed);
        }

        [Fact]
        public void ArrayPoint_BoundaryCoordinates_AreAcceptedOrRejectedLikeTheObjectForm()
        {
            double max = ToolLimits.MaxCoordinateMm;
            ObjectSchema schema = new ObjectSchema().Required("at", Schema.Point("Where."));
            foreach (double v in new[] { 0, -0.0, max, -max, max + 0.001, -max - 0.001, 1e-9 })
            {
                string num = v.ToString("R", CultureInfo.InvariantCulture);
                bool arrayOk = Passes(schema, "{\"at\":[" + num + "," + num + "]}");
                bool objectOk = Passes(schema, "{\"at\":{\"x_mm\":" + num + ",\"y_mm\":" + num + "}}");
                Assert.Equal(objectOk, arrayOk);
            }
        }

        private static bool Passes(ObjectSchema schema, string json)
        {
            try
            {
                Schema.Check(schema, schema.Normalize(JsonParser.Parse(json)));
                return true;
            }
            catch (ToolException)
            {
                return false;
            }
        }

        [Fact]
        public void PointForms_NeverThrows_OnAnyJsonShape()
        {
            foreach (string text in new[] { "null", "true", "1", "\"a\"", "[]", "[[]]", "{}", "[1e999,1]", "[1,1e999]", "{\"x_mm\":1e999,\"y_mm\":1}", "[\"a\",\"b\"]", "[null,1]" })
            {
                JsonValue v = JsonParser.Parse(text);
                bool ok = PointForms.TryRead(v, out XY p);
                if (ok)
                {
                    Assert.False(double.IsNaN(p.X) || double.IsInfinity(p.X) || double.IsNaN(p.Y) || double.IsInfinity(p.Y));
                }

                _ = PointForms.Read(v); // đường cũ không ném lỗi
            }
        }

        [Fact]
        public void Normalize_NeverMutatesTheInput_AndHandlesDeepAndWeirdShapes()
        {
            ObjectSchema item = new ObjectSchema().Required("start", Schema.Point("s")).Required("end", Schema.Point("e"));
            var schema = new ObjectSchema().Required("items", new ArraySchema("i", item, 1, 10));
            foreach (string text in new[]
            {
                "{\"items\":[{\"start\":[1],\"end\":[2,3]}]}",
                "{\"items\":[null]}",
                "{\"items\":[[]]}",
                "{\"items\":\"x\"}",
                "{\"items\":[{\"start\":[[1,2]],\"end\":[2,3]}]}",
                "[]",
                "null",
                "7",
            })
            {
                JsonValue input = JsonParser.Parse(text);
                string before = input.ToJson();
                JsonValue output = schema.Normalize(input);
                Assert.Equal(before, input.ToJson());
                Assert.NotNull(output);
            }
        }

        // ----- MCP qua HTTP thật: ?load=, Bearer, danh sách lệnh hai chế độ -----

        private static IMcpToolProvider Provider(ToolHarness h, SkillSandbox box) =>
            new CompositeToolProvider(h.Service, new CommandLoggedTools(new SkillToolProvider(box.Library()), h.Log));

        private static Task<HttpReply> Raw(int port, string target, string method, string? authorization, string? extraHeader = null, string? body = null)
        {
            body = body ?? "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"" + method + "\"}";
            string head = "POST " + target + " HTTP/1.1\r\nHost: 127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture)
                + (authorization != null ? "\r\nAuthorization: " + authorization : string.Empty)
                + (extraHeader != null ? "\r\n" + extraHeader : string.Empty)
                + "\r\nContent-Type: application/json\r\nAccept: application/json, text/event-stream\r\nContent-Length: "
                + System.Text.Encoding.UTF8.GetByteCount(body).ToString(CultureInfo.InvariantCulture) + "\r\nConnection: close\r\n\r\n" + body;
            return RawHttp.SendAsync(port, System.Text.Encoding.UTF8.GetBytes(head));
        }

        private static McpServerOptions Options() => new McpServerOptions
        {
            Instructions = "EAGER",
            OnDemandInstructions = OnDemandTools.Instructions,
            AlwaysLoadTools = OnDemandTools.CoreSet,
        };

        [Fact]
        public async Task OnDemandPath_WithoutBearerOrWrongBearer_IsRefused_AndLeaksNoToolName()
        {
            using (var box = new SkillSandbox())
            using (var h = new ToolHarness())
            using (var server = new McpHttpServer(Provider(h, box), McpToken.FromValue(RawHttp.Token), Options()))
            {
                server.Start();
                foreach (string target in new[] { "/mcp?load=ondemand", "/mcp", "/mcp?load=ondemand&x=1", "/mcp?load=other" })
                {
                    foreach (string? auth in new string?[] { null, "Bearer wrong", "Bearer ", "Bearer", "bearer " + RawHttp.Token + "x", "Basic " + RawHttp.Token, RawHttp.Token })
                    {
                        HttpReply reply = await Raw(server.Port, target, "tools/list", auth);
                        Assert.Equal(401, reply.Status);
                        Assert.DoesNotContain(ToolNames.CreateWalls, reply.Body);
                        Assert.DoesNotContain("anthropic/alwaysLoad", reply.Body);
                        Assert.DoesNotContain("EAGER", reply.Body);
                    }
                }

                // Hai Bearer: từ chối.
                HttpReply two = await Raw(server.Port, "/mcp?load=ondemand", "tools/list", "Bearer " + RawHttp.Token, "Authorization: Bearer " + RawHttp.Token);
                Assert.Equal(401, two.Status);
            }
        }

        [Fact]
        public async Task OnDemandQuery_VariantsOtherThanExact_BehaveAsTheDefaultEndpoint_OrAreNotFound()
        {
            using (var box = new SkillSandbox())
            using (var h = new ToolHarness())
            using (var server = new McpHttpServer(Provider(h, box), McpToken.FromValue(RawHttp.Token), Options()))
            {
                server.Start();
                string bearer = "Bearer " + RawHttp.Token;
                foreach (string target in new[] { "/mcp?load=ondemand&x=1", "/mcp?x=1&load=ondemand", "/mcp?LOAD=ondemand", "/mcp?load=OnDemand", "/mcp?load=ondemand%20", "/mcp?load=", "/mcp?", "/mcp?load=ondemand;load=x", "/mcp?load=ondemand#frag" })
                {
                    HttpReply reply = await Raw(server.Port, target, "tools/list", bearer);
                    if (reply.Status == 200)
                    {
                        // Chỉ "load=ondemand" đúng nguyên văn mới ra chế độ gọn; mọi biến thể khác phải là chế độ cũ (không _meta).
                        Assert.All(reply.Json["result"]["tools"].Items, t => Assert.True(t["_meta"].IsMissing, target));
                    }
                }

                foreach (string target in new[] { "/mcp/?load=ondemand", "/MCP?load=ondemand", "/mcp2?load=ondemand", "/?load=ondemand", "/mcp/../mcp?load=ondemand", "/x/mcp?load=ondemand" })
                {
                    HttpReply reply = await Raw(server.Port, target, "tools/list", bearer);
                    Assert.Equal(404, reply.Status);
                }
            }
        }

        [Fact]
        public async Task BothModes_ListTheSameTools_NoToolLostOrAdded_AndOnDemandOnlyAddsMetaForCoreTools()
        {
            using (var box = new SkillSandbox())
            using (var h = new ToolHarness())
            using (var server = new McpHttpServer(Provider(h, box), McpToken.FromValue(RawHttp.Token), Options()))
            {
                server.Start();
                string bearer = "Bearer " + RawHttp.Token;
                JsonValue eager = (await Raw(server.Port, "/mcp", "tools/list", bearer)).Json["result"]["tools"];
                JsonValue lazy = (await Raw(server.Port, "/mcp?load=ondemand", "tools/list", bearer)).Json["result"]["tools"];
                string[] eagerNames = eager.Items.Select(t => t["name"].AsString!).ToArray();
                string[] lazyNames = lazy.Items.Select(t => t["name"].AsString!).ToArray();
                Assert.Equal(eagerNames, lazyNames); // cùng tên, cùng thứ tự
                Assert.Equal(Provider(h, box).ListTools().Select(t => t.Name), lazyNames);
                Assert.Equal(lazyNames.Length, lazyNames.Distinct().Count());
                Assert.True(lazyNames.Length >= 50);

                for (int i = 0; i < eagerNames.Length; i++)
                {
                    JsonValue e = eager.Items[i];
                    JsonValue l = lazy.Items[i];
                    Assert.Equal(e["description"].AsString, l["description"].AsString);
                    Assert.Equal(e["title"].AsString, l["title"].AsString);
                    Assert.Equal(e["annotations"].ToJson(), l["annotations"].ToJson());
                    Assert.True(e["_meta"].IsMissing);
                    Assert.Equal(OnDemandTools.CoreSet.Contains(eagerNames[i]), !l["_meta"].IsMissing);
                    if (!l["_meta"].IsMissing)
                    {
                        Assert.Equal("{\"anthropic/alwaysLoad\":true}", l["_meta"].ToJson());
                    }
                }
            }
        }

        [Fact]
        public async Task ToolCalls_OnTheOnDemandPath_StillGoThroughTheSameChecks()
        {
            using (var box = new SkillSandbox())
            using (var h = new ToolHarness())
            using (var server = new McpHttpServer(Provider(h, box), McpToken.FromValue(RawHttp.Token), Options()))
            {
                server.Start();
                string bearer = "Bearer " + RawHttp.Token;

                // Lệnh không có trong danh sách: lỗi, ở cả hai đường dẫn.
                foreach (string target in new[] { "/mcp", "/mcp?load=ondemand" })
                {
                    string body = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"run_arbitrary_code\",\"arguments\":{}}}";
                    HttpReply reply = await Raw(server.Port, target, "tools/call", bearer, null, body);
                    JsonValue json = reply.Json;
                    Assert.True(!json["error"].IsMissing || json["result"]["isError"].AsBoolean == true, target + ": " + reply.Body);
                }

                // Điểm [x, y] đi qua cổng kiểm như dạng cũ: lệnh ghi trên đường dẫn gọn cho kết quả y như đường dẫn cũ.
                string call = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"create_walls\",\"arguments\":{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,0],\"end\":[3000,0]}]}}}";
                HttpReply ok = await Raw(server.Port, "/mcp?load=ondemand", "tools/call", bearer, null, call);
                Assert.Equal(200, ok.Status);
                Assert.True(ok.Json["result"]["isError"].AsBoolean != true, ok.Body);
                Assert.NotEmpty(h.Revit.Committed);
            }
        }

        [Fact]
        public void OnDemand_InstructionsAndMetaBudget_Protections()
        {
            Assert.True(OnDemandTools.Instructions.Length < McpLimits.MaxInstructionsChars);
            Assert.True(OnDemandTools.CoreToolNames.Count <= 10);
            Assert.Equal(OnDemandTools.CoreToolNames.Count, OnDemandTools.CoreSet.Count);
            using (var box = new SkillSandbox())
            using (var h = new ToolHarness())
            {
                HashSet<string> names = Provider(h, box).ListTools().Select(t => t.Name).ToHashSet();
                foreach (string core in OnDemandTools.CoreToolNames.Where(n => n != "run_steps"))
                {
                    Assert.Contains(core, names);
                }

                // Lệnh lõi không được là lệnh bỏ qua cổng: mọi lệnh ghi trong nhóm lõi vẫn là lệnh ghi của danh mục.
                foreach (McpToolDefinition tool in Provider(h, box).ListTools())
                {
                    JsonValue plain = tool.ToJson();
                    JsonValue marked = tool.ToJson(true, true);
                    Assert.Equal(plain["annotations"].ToJson(), marked["annotations"].ToJson()); // gợi ý chỉ-đọc / phá huỷ không đổi
                    Assert.Equal(plain["name"].AsString, marked["name"].AsString);
                    Assert.Equal(plain["description"].AsString, marked["description"].AsString);
                    Assert.True(plain["_meta"].IsMissing);
                }
            }
        }

        [Fact]
        public async Task LongInstructionsOption_IsPassedThrough_SoOnlyTheTestGuardProtectsTheLimit()
        {
            // Server không tự cắt lời dặn; trần 4 096 do test (ThreeBudgets...) giữ. Test này khoá hành vi đó: nếu sau này server tự cắt, đổi test.
            using (var box = new SkillSandbox())
            using (var h = new ToolHarness())
            {
                var options = Options();
                options.OnDemandInstructions = new string('x', McpLimits.MaxInstructionsChars + 100);
                using (var server = new McpHttpServer(Provider(h, box), McpToken.FromValue(RawHttp.Token), options))
                {
                    server.Start();
                    HttpReply reply = await Raw(server.Port, "/mcp?load=ondemand", "initialize", "Bearer " + RawHttp.Token, null,
                        "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-06-18\",\"capabilities\":{},\"clientInfo\":{\"name\":\"t\",\"version\":\"1\"}}}");
                    Assert.Equal(options.OnDemandInstructions, reply.Json["result"]["instructions"].AsString);
                    HttpReply plain = await Raw(server.Port, "/mcp", "initialize", "Bearer " + RawHttp.Token, null,
                        "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-06-18\",\"capabilities\":{},\"clientInfo\":{\"name\":\"t\",\"version\":\"1\"}}}");
                    Assert.Equal("EAGER", plain.Json["result"]["instructions"].AsString);
                }
            }
        }

        [Fact]
        public async Task OnDemandWithoutOnDemandInstructions_FallsBackToTheEagerInstructions()
        {
            using (var box = new SkillSandbox())
            using (var h = new ToolHarness())
            {
                var options = new McpServerOptions { Instructions = "EAGER" };
                using (var server = new McpHttpServer(Provider(h, box), McpToken.FromValue(RawHttp.Token), options))
                {
                    server.Start();
                    HttpReply reply = await Raw(server.Port, "/mcp?load=ondemand", "tools/list", "Bearer " + RawHttp.Token);
                    Assert.All(reply.Json["result"]["tools"].Items, t => Assert.True(t["_meta"].IsMissing)); // không có lệnh lõi khai: không đánh dấu gì
                }
            }
        }

        [Fact]
        public void ConfigFiles_BothCarryTheSameBearer_AndOnlyLocalhostUrls_AndNoToken_InFileNames()
        {
            McpToken token = McpToken.FromValue("secret-token-123");
            string dir = Path.Combine(_temp.Path, "cfg");
            McpClientConfigFile file = McpClientConfigFile.Write(dir, "http://127.0.0.1:7/mcp", "http://127.0.0.1:7/mcp?load=ondemand", token, TimeSpan.FromMinutes(5));
            try
            {
                foreach (string path in new[] { file.Path, file.OnDemandPath! })
                {
                    string text = File.ReadAllText(path);
                    JsonValue server = JsonParser.Parse(text)["mcpServers"]["aichatrevit"];
                    Assert.Equal("Bearer secret-token-123", server["headers"]["Authorization"].AsString);
                    Assert.StartsWith("http://127.0.0.1:7/mcp", server["url"].AsString);
                    Assert.DoesNotContain("secret-token-123", Path.GetFileName(path));
                    Assert.Equal("http", server["type"].AsString);
                }

                Assert.Equal(Path.GetDirectoryName(file.Path), Path.GetDirectoryName(file.OnDemandPath));
                Assert.NotEqual(file.Path, file.OnDemandPath);
                Assert.EndsWith("-ondemand.json", file.OnDemandPath);
            }
            finally
            {
                file.Dispose();
            }

            Assert.False(File.Exists(file.Path));
            Assert.False(File.Exists(file.OnDemandPath!));
        }

        [Fact]
        public void StaleCleanup_AlsoRemovesLeftoverOnDemandFiles()
        {
            string folder = Path.Combine(_temp.Path, "stale", McpClientConfigFile.FolderName);
            Directory.CreateDirectory(folder);
            string dead1 = Path.Combine(folder, "mcp-2000000000-abcdef123456.json");
            string dead2 = Path.Combine(folder, "mcp-2000000000-abcdef123456-ondemand.json");
            File.WriteAllText(dead1, "{}");
            File.WriteAllText(dead2, "{}");
            McpClientConfigFile file = McpClientConfigFile.Write(Path.Combine(_temp.Path, "stale"), "http://127.0.0.1:7/mcp", "http://127.0.0.1:7/mcp?load=ondemand", McpToken.FromValue("t"), TimeSpan.FromMinutes(1));
            try
            {
                Assert.False(File.Exists(dead1));
                Assert.False(File.Exists(dead2));
                Assert.True(File.Exists(file.Path));
                Assert.True(File.Exists(file.OnDemandPath!));
            }
            finally
            {
                file.Dispose();
            }
        }

        // ----- Nối add-in (kiểm mã nguồn) -----

        [Fact]
        public void Addin_WiresBothConfigFilesAndOnDemandOptions_AndKeepsDefaultsOff()
        {
            string root = FindRepoRoot();
            string host = File.ReadAllText(Path.Combine(root, "src", "AIchatREVIT.Addin", "McpHost.cs"));
            Assert.Contains("McpOnDemandConfigPath = host?.OnDemandConfigPath", host);
            Assert.Contains("OnDemandInstructions = OnDemandTools.Instructions", host);
            Assert.Contains("AlwaysLoadTools = OnDemandTools.CoreSet", host);
            Assert.Contains("server.OnDemandUrl", host);

            string prefs = File.ReadAllText(Path.Combine(root, "src", "AIchatREVIT.Chat.Core", "Settings", "ChatPreferences.cs"));
            Assert.Contains("bool onDemandTools = false", prefs);
            string run = File.ReadAllText(Path.Combine(root, "src", "AIchatREVIT.Agent", "ClaudeCode", "ClaudeRunPreferences.cs"));
            Assert.Contains("bool onDemandTools = false", run);
            string cmd = File.ReadAllText(Path.Combine(root, "src", "AIchatREVIT.Agent", "ClaudeCode", "ClaudeCommandLine.cs"));
            Assert.Contains("bool onDemandTools = false", cmd);
        }

        private static string FindRepoRoot()
        {
            string? dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "CLAUDE.md")))
            {
                dir = Path.GetDirectoryName(dir);
            }

            return dir ?? throw new InvalidOperationException("Không tìm thấy gốc repo.");
        }
    }
}
