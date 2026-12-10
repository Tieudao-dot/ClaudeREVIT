using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Agent.Processes;
using Xunit;

namespace AIchatREVIT.Tests.Agent
{
    /// <summary>Đồng hồ giả: chờ là cộng thẳng vào giờ ảo, không chờ thật (test đăng nhập 5 phút chạy trong chớp mắt).</summary>
    internal sealed class FakeClock : IAsyncClock
    {
        private readonly object _gate = new object();
        private DateTimeOffset _now = new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);

        /// <summary>true: mọi lần chờ treo cho tới khi bị huỷ (giả một khách chưa làm gì).</summary>
        public bool Hold { get; set; }

        public DateTimeOffset UtcNow
        {
            get
            {
                lock (_gate)
                {
                    return _now;
                }
            }
        }

        public DateTimeOffset Start { get; } = new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);

        public TimeSpan Elapsed => UtcNow - Start;

        public async Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            if (Hold)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
            }

            await Task.Delay(1, cancellationToken).ConfigureAwait(false);
            lock (_gate)
            {
                _now += delay;
            }
        }
    }

    internal sealed class ListProgress<T> : IProgress<T>
    {
        public List<T> Items { get; } = new List<T>();

        public void Report(T value)
        {
            lock (Items)
            {
                Items.Add(value);
            }
        }
    }

    internal sealed class FakeInfoSource : IAccountInfoSource
    {
        public ClaudeAccountInfo? Info { get; set; }

        public int Calls { get; private set; }

        public Task<ClaudeAccountInfo?> GetAsync(ClaudeInstallation installation, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Info);
        }
    }

    internal sealed class FakeInstaller : IClaudeInstaller
    {
        private readonly Action? _onInstall;

        public FakeInstaller(ClaudeInstallResult result, Action? onInstall = null)
        {
            Result = result;
            _onInstall = onInstall;
        }

        public ClaudeInstallResult Result { get; }

        public int Calls { get; private set; }

        public Task<ClaudeInstallResult> InstallAsync(CancellationToken cancellationToken)
        {
            Calls++;
            if (Result.Succeeded)
            {
                _onInstall?.Invoke();
            }

            return Task.FromResult(Result);
        }
    }

    internal sealed class FakeBrowser : IBrowserOpener
    {
        public bool Result { get; set; } = true;

        public List<string> Opened { get; } = new List<string>();

        public bool TryOpen(string url)
        {
            Opened.Add(url);
            return Result;
        }
    }

    internal sealed class FakeVerifier : IClaudeSignatureVerifier
    {
        public bool Trusted { get; set; } = true;

        public List<string> Paths { get; } = new List<string>();

        public Task<SignatureCheck> VerifyAsync(string executablePath, CancellationToken cancellationToken)
        {
            Paths.Add(executablePath);
            return Task.FromResult(new SignatureCheck(Trusted, Trusted ? "Valid" : "NotSigned"));
        }
    }

    /// <summary>Máy chưa có Claude Code cho tới khi trình cài chạy xong.</summary>
    internal sealed class SwitchableInstallation : IClaudeInstallationProvider
    {
        private readonly ClaudeInstallation _installation = new ClaudeInstallation(
            new ClaudeProgram(@"C:\Users\u\.local\bin\claude.exe"),
            new ClaudeVersion(2, 1, 340),
            ClaudeVersionCheck.Verified);

        public bool Installed { get; set; }

        public int Refreshes { get; private set; }

        public Task<ClaudeInstallation> GetAsync(bool refresh, CancellationToken cancellationToken)
        {
            if (refresh)
            {
                Refreshes++;
            }

            return Installed
                ? Task.FromResult(_installation)
                : Task.FromException<ClaudeInstallation>(new ChatBackendException(AgentTexts.NotInstalled));
        }
    }

    public sealed class RunPreferencesTests
    {
        private static IReadOnlyList<string> Turn(ClaudeRunPreferences? preferences) =>
            ClaudeCommandLine.ForTurn(@"C:\x\rules.md", @"C:\x\mcp.json", "aichatrevit", null, preferences);

        [Fact]
        public void DefaultPreferences_AddNoModelOrEffortFlag()
        {
            Assert.Equal(Turn(null), Turn(ClaudeRunPreferences.Default));
            Assert.DoesNotContain("--model", Turn(ClaudeRunPreferences.Default));
            Assert.DoesNotContain("--effort", Turn(ClaudeRunPreferences.Default));
            Assert.True(ClaudeRunPreferences.Default.IsDefault);
        }

        [Theory]
        [InlineData(ClaudeEffort.Low, "low")]
        [InlineData(ClaudeEffort.Medium, "medium")]
        [InlineData(ClaudeEffort.High, "high")]
        public void ChosenEffort_BecomesEffortFlag_OnlyThat(ClaudeEffort effort, string flag)
        {
            IReadOnlyList<string> args = Turn(new ClaudeRunPreferences(null, effort));

            int at = args.ToList().IndexOf("--effort");
            Assert.True(at >= 0);
            Assert.Equal(flag, args[at + 1]);
            Assert.DoesNotContain("--model", args);
        }

        [Fact]
        public void ChosenModelAndEffort_KeepEverySafetyFlag()
        {
            IReadOnlyList<string> args = Turn(new ClaudeRunPreferences("opus[1m]", ClaudeEffort.High));
            List<string> list = args.ToList();

            Assert.Equal("opus[1m]", list[list.IndexOf("--model") + 1]);
            Assert.Equal("high", list[list.IndexOf("--effort") + 1]);
            Assert.Equal(string.Empty, list[list.IndexOf("--tools") + 1]);
            Assert.Contains("--strict-mcp-config", list);
            Assert.Equal("dontAsk", list[list.IndexOf("--permission-mode") + 1]);
            Assert.Equal("mcp__aichatrevit__*", list[list.IndexOf("--allowedTools") + 1]);
            Assert.DoesNotContain("--bare", list);
            // Nhóm cờ của lượt không đổi ngoài hai cờ thêm: so với dòng lệnh mặc định.
            var withoutExtra = list.ToList();
            withoutExtra.RemoveRange(withoutExtra.IndexOf("--model"), 2);
            withoutExtra.RemoveRange(withoutExtra.IndexOf("--effort"), 2);
            Assert.Equal(Turn(null), withoutExtra);
        }

        [Theory]
        [InlineData("sonnet")]
        [InlineData("opus")]
        [InlineData("claude-sonnet-5-5")]
        [InlineData("opus[1m]")]
        [InlineData("claude-3.5_x")]
        [InlineData("A1")]
        public void ValidModelNames_AreAccepted(string name)
        {
            Assert.True(ClaudeRunPreferences.IsValidModelName(name));
            Assert.Equal(name, new ClaudeRunPreferences(name, ClaudeEffort.Default).Model);
        }

        [Theory]
        [InlineData("--tools")]
        [InlineData("-x")]
        [InlineData("a b")]
        [InlineData("x;y")]
        [InlineData("a&b")]
        [InlineData("a|b")]
        [InlineData("a\"b")]
        [InlineData("a'b")]
        [InlineData("a$(b)")]
        [InlineData("opus\nsonnet")]
        [InlineData("mô-hình")]
        [InlineData("a=b")]
        [InlineData("a/b")]
        [InlineData("a\\b")]
        [InlineData("a,b")]
        public void StrangeModelNames_AreRejected_AndNeverReachTheCommandLine(string name)
        {
            Assert.False(ClaudeRunPreferences.IsValidModelName(name));
            Assert.Throws<ArgumentException>(() => new ClaudeRunPreferences(name, ClaudeEffort.Default));
            Assert.Equal(ClaudeRunPreferences.Default.Model, ClaudeRunPreferences.FromSaved(name, ClaudeEffort.Default).Model);
        }

        [Fact]
        public void TooLongModelName_IsRejected()
        {
            Assert.True(ClaudeRunPreferences.IsValidModelName(new string('a', ClaudeCodeLimits.MaxModelNameLength)));
            Assert.False(ClaudeRunPreferences.IsValidModelName(new string('a', ClaudeCodeLimits.MaxModelNameLength + 1)));
        }

        [Fact]
        public void EmptyModel_MeansFollowClaudeCode_AndFromSavedKeepsEffort()
        {
            Assert.Null(new ClaudeRunPreferences("   ", ClaudeEffort.Low).Model);
            ClaudeRunPreferences saved = ClaudeRunPreferences.FromSaved("--evil", ClaudeEffort.Medium);
            Assert.Null(saved.Model);
            Assert.Equal(ClaudeEffort.Medium, saved.Effort);
        }

        [Fact]
        public void ChildEnvironment_UnsetsEffortVariableOnlyWhenEffortChosen_AndModelVariableOnlyWhenModelChosen()
        {
            IReadOnlyDictionary<string, string?> byDefault = ClaudeCommandLine.ChildEnvironment(ClaudeRunPreferences.Default);
            Assert.False(byDefault.ContainsKey("CLAUDE_CODE_EFFORT_LEVEL"));
            Assert.False(byDefault.ContainsKey("ANTHROPIC_MODEL"));
            Assert.Equal(ClaudeCommandLine.ChildEnvironment().Keys.OrderBy(k => k), byDefault.Keys.OrderBy(k => k));

            IReadOnlyDictionary<string, string?> effortOnly = ClaudeCommandLine.ChildEnvironment(new ClaudeRunPreferences(null, ClaudeEffort.High));
            Assert.True(effortOnly.ContainsKey("CLAUDE_CODE_EFFORT_LEVEL"));
            Assert.Null(effortOnly["CLAUDE_CODE_EFFORT_LEVEL"]);
            Assert.False(effortOnly.ContainsKey("ANTHROPIC_MODEL"));

            IReadOnlyDictionary<string, string?> modelOnly = ClaudeCommandLine.ChildEnvironment(new ClaudeRunPreferences("sonnet", ClaudeEffort.Default));
            Assert.Null(modelOnly["ANTHROPIC_MODEL"]);
            Assert.False(modelOnly.ContainsKey("CLAUDE_CODE_EFFORT_LEVEL"));
        }

        [Fact]
        public void Options_DefaultsToFollowClaudeCode_AndSwapsAtomically()
        {
            var options = new ClaudeCodeOptions();
            Assert.True(options.RunPreferences.IsDefault);
            options.RunPreferences = new ClaudeRunPreferences("haiku", ClaudeEffort.Low);
            Assert.Equal("haiku", options.RunPreferences.Model);
            options.RunPreferences = null!;
            Assert.True(options.RunPreferences.IsDefault);
        }
    }

    public sealed class UxBackendTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        private static ClaudeCodeOptions Fast() => new ClaudeCodeOptions
        {
            StartupTimeout = TimeSpan.FromSeconds(10),
            TextFlushInterval = TimeSpan.FromMilliseconds(40),
            ExitAfterResultGrace = TimeSpan.FromSeconds(3),
            WatchInterval = TimeSpan.FromMilliseconds(20),
        };

        private ClaudeCodeBackend Backend(FakeLauncher launcher, ClaudeCodeOptions options) =>
            new ClaudeCodeBackend(new FixedInstallation(new ClaudeVersion(2, 1, 340)), launcher, new ClaudeWorkspace(_temp.Path), options);

        private static FakeLauncher Script(params string[] lines) => new FakeLauncher(p => Task.Run(() =>
        {
            foreach (string line in lines)
            {
                p.WriteLine(line);
            }

            p.Exit(0);
        }));

        private static async Task<ChatBackendException> Fails(ClaudeCodeBackend backend, IChatTurnSink sink)
        {
            Task turn = backend.RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None);
            Assert.Same(turn, await Task.WhenAny(turn, Task.Delay(TimeSpan.FromSeconds(20))));
            return await Assert.ThrowsAsync<ChatBackendException>(() => turn);
        }

        private const string Session = StreamSamples.SessionId;

        [Fact]
        public async Task Turn_UsesPreferencesChosenInSettings_AndClearsTheCompetingVariables()
        {
            FakeLauncher launcher = Script(StreamSamples.Init, StreamSamples.ResultSuccess);
            ClaudeCodeOptions options = Fast();
            options.RunPreferences = new ClaudeRunPreferences("sonnet", ClaudeEffort.Medium);
            ClaudeCodeBackend backend = Backend(launcher, options);

            await backend.RunTurnAsync(new ChatTurnRequest("x"), new RecordingTurnSink(), CancellationToken.None);

            IReadOnlyList<string> args = launcher.Last.Spec.Arguments;
            Assert.Equal("sonnet", args[args.ToList().IndexOf("--model") + 1]);
            Assert.Equal("medium", args[args.ToList().IndexOf("--effort") + 1]);
            Assert.True(launcher.Last.Spec.Environment.ContainsKey("CLAUDE_CODE_EFFORT_LEVEL"));
            Assert.Null(launcher.Last.Spec.Environment["CLAUDE_CODE_EFFORT_LEVEL"]);
            Assert.Null(launcher.Last.Spec.Environment["ANTHROPIC_MODEL"]);
        }

        [Fact]
        public async Task Turn_ReadsPreferencesAtEachTurn_SoLaterChangesApplyToLaterTurns()
        {
            FakeLauncher launcher = Script(StreamSamples.Init, StreamSamples.ResultSuccess);
            ClaudeCodeOptions options = Fast();
            ClaudeCodeBackend backend = Backend(launcher, options);

            await backend.RunTurnAsync(new ChatTurnRequest("a"), new RecordingTurnSink(), CancellationToken.None);
            options.RunPreferences = new ClaudeRunPreferences("haiku", ClaudeEffort.Default);
            await backend.RunTurnAsync(new ChatTurnRequest("b"), new RecordingTurnSink(), CancellationToken.None);

            Assert.DoesNotContain("--model", launcher.Started[0].Spec.Arguments);
            Assert.Contains("--model", launcher.Started[1].Spec.Arguments);
        }

        [Fact]
        public async Task ModelError_WithChosenModel_TellsToGoBackToFollowClaudeCode()
        {
            string result = "{\"type\":\"result\",\"subtype\":\"success\",\"session_id\":\"" + Session + "\",\"is_error\":true,\"duration_ms\":200,"
                + "\"result\":\"There's an issue with the selected model (opus-9). It may not exist or you may not have access to it.\"}";
            ClaudeCodeOptions options = Fast();
            options.RunPreferences = new ClaudeRunPreferences("opus-9", ClaudeEffort.Default);

            ChatBackendException error = await Fails(Backend(Script(StreamSamples.Init, result), options), new RecordingTurnSink());

            Assert.Equal(AgentTexts.ModelUnavailableChosen, error.Message);
            Assert.Equal(ChatFailureKind.ModelUnavailable, error.Kind);
            Assert.Contains("Theo Claude Code", error.Message);
        }

        [Fact]
        public async Task ModelError_WithoutChosenModel_UsesTheGeneralModelMessage()
        {
            string result = "{\"type\":\"result\",\"subtype\":\"success\",\"session_id\":\"" + Session + "\",\"is_error\":true,"
                + "\"result\":\"There's an issue with the selected model (default).\"}";

            ChatBackendException error = await Fails(Backend(Script(StreamSamples.Init, result), Fast()), new RecordingTurnSink());

            Assert.Equal(AgentTexts.ModelUnavailable, error.Message);
            Assert.Equal(ChatFailureKind.ModelUnavailable, error.Kind);
        }

        [Fact]
        public async Task ModelNotFoundCategory_IsAlsoRecognised()
        {
            string assistant = "{\"type\":\"assistant\",\"error\":\"model_not_found\",\"message\":{\"id\":\"m1\",\"content\":[{\"type\":\"text\",\"text\":\"x\"}]},\"session_id\":\"" + Session + "\"}";
            string result = "{\"type\":\"result\",\"subtype\":\"success\",\"session_id\":\"" + Session + "\",\"is_error\":true,\"result\":\"x\"}";

            ChatBackendException error = await Fails(Backend(Script(StreamSamples.Init, assistant, result), Fast()), new RecordingTurnSink());

            Assert.Equal(ChatFailureKind.ModelUnavailable, error.Kind);
        }

        [Fact]
        public async Task FreePlanRejection_HasItsOwnMessageAndKind()
        {
            string result = "{\"type\":\"result\",\"subtype\":\"success\",\"session_id\":\"" + Session + "\",\"is_error\":true,"
                + "\"result\":\"Claude Code requires a Pro, Max, Ultra, Team, Enterprise, or Console account. The free claude.ai plan does not include Claude Code access.\"}";

            ChatBackendException error = await Fails(Backend(Script(StreamSamples.Init, result), Fast()), new RecordingTurnSink());

            Assert.Equal(AgentTexts.PlanNotUsable, error.Message);
            Assert.Equal(ChatFailureKind.PlanNotUsable, error.Kind);
            Assert.Contains("Đăng xuất", error.Message);
        }

        [Fact]
        public async Task OrdinaryFailure_HasKindOther()
        {
            ChatBackendException error = await Fails(Backend(Script(StreamSamples.Init, StreamSamples.ResultNotLoggedIn), Fast()), new RecordingTurnSink());
            Assert.Equal(ChatFailureKind.Other, error.Kind);
        }

        // ---- Hạn mức (nhóm C) ----

        private static string Warning(string body) =>
            "{\"type\":\"rate_limit_event\",\"session_id\":\"" + Session + "\",\"rate_limit_info\":{" + body + "}}";

        private sealed class WarningSink : IChatTurnSink, IUsageWarningSink
        {
            public List<UsageWarning> Warnings { get; } = new List<UsageWarning>();

            public void AppendText(string delta)
            {
            }

            public void ReportStatus(string status)
            {
            }

            public void ReportNotice(string text)
            {
            }

            public void ReportCompleted(string summary)
            {
            }

            public void ReportUsageWarning(UsageWarning warning) => Warnings.Add(warning);
        }

        [Fact]
        public async Task AllowedWarning_BecomesOneUsageWarning_PerTurn()
        {
            FakeLauncher launcher = Script(
                StreamSamples.Init,
                Warning("\"status\":\"allowed_warning\",\"resetsAt\":1765296000,\"utilization\":0.82"),
                Warning("\"status\":\"allowed_warning\",\"resetsAt\":1765296000,\"utilization\":0.9"),
                StreamSamples.ResultSuccess);
            var sink = new WarningSink();

            await Backend(launcher, Fast()).RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None);

            UsageWarning warning = Assert.Single(sink.Warnings);
            Assert.Equal(82, warning.UsedPercent);
            Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1765296000), warning.ResetsAt);
            Assert.Equal(AgentTexts.UsageWarning(82, warning.ResetsAt), warning.Message);
            Assert.Contains("82%", warning.Message);
        }

        [Fact]
        public async Task AllowedStatus_And_UnknownFields_GiveNoWarning_AndRejectedStillMapsToLimitError()
        {
            var sink = new WarningSink();
            await Backend(Script(StreamSamples.Init, Warning("\"status\":\"allowed\",\"utilization\":0.1,\"brandNewField\":{\"x\":1}"), StreamSamples.ResultSuccess), Fast())
                .RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None);
            Assert.Empty(sink.Warnings);

            string failed = "{\"type\":\"result\",\"subtype\":\"success\",\"session_id\":\"" + Session + "\",\"is_error\":true,\"result\":\"limit\"}";
            ChatBackendException error = await Fails(Backend(Script(StreamSamples.Init, StreamSamples.RateLimitRejected, failed), Fast()), new WarningSink());
            Assert.Contains("hết hạn mức", error.Message);
        }

        [Fact]
        public async Task WarningWithoutPercentOrReset_StillSaysSoonOutOfQuota()
        {
            var sink = new WarningSink();
            await Backend(Script(StreamSamples.Init, Warning("\"status\":\"allowed_warning\""), StreamSamples.ResultSuccess), Fast())
                .RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None);

            UsageWarning warning = Assert.Single(sink.Warnings);
            Assert.Null(warning.UsedPercent);
            Assert.Null(warning.ResetsAt);
            Assert.StartsWith("Sắp hết hạn mức", warning.Message);
        }

        [Fact]
        public async Task SinkWithoutWarningInterface_IsSimplyIgnored()
        {
            var sink = new RecordingTurnSink();
            await Backend(Script(StreamSamples.Init, Warning("\"status\":\"allowed_warning\",\"utilization\":0.9"), StreamSamples.ResultSuccess), Fast())
                .RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None);
            Assert.NotNull(sink.Completed);
        }

        [Theory]
        [InlineData("0.8", 80)]
        [InlineData("1", 100)]
        [InlineData("0", 0)]
        [InlineData("85", 85)]
        [InlineData("1500", 100)]
        public void Utilization_IsReadAsFractionOrPercent(string raw, int expected)
        {
            var parsed = (RateLimitEvent)ClaudeStreamParser.Parse(Warning("\"status\":\"allowed_warning\",\"utilization\":" + raw))!;
            Assert.Equal(expected, parsed.UsedPercent);
        }

        [Theory]
        [InlineData("-3")]
        [InlineData("\"abc\"")]
        public void Utilization_NonsenseGivesNoPercent(string raw)
        {
            var parsed = (RateLimitEvent)ClaudeStreamParser.Parse(Warning("\"status\":\"allowed_warning\",\"utilization\":" + raw))!;
            Assert.Null(parsed.UsedPercent);
        }
    }

    public sealed class AccountInfoParsingTests
    {
        private static readonly string Email = "someone" + "@" + "example.invalid";

        private static string Response(string payload, string id = ControlProtocolAccountInfoSource.RequestId, string subtype = "success") =>
            "{\"type\":\"control_response\",\"response\":{\"subtype\":\"" + subtype + "\",\"request_id\":\"" + id + "\",\"response\":" + payload + "}}";

        [Theory]
        [InlineData("pro", AccountPlan.Pro)]
        [InlineData("Pro", AccountPlan.Pro)]
        [InlineData("max", AccountPlan.Max)]
        [InlineData("max_5x", AccountPlan.Max)]
        [InlineData("ultra", AccountPlan.Ultra)]
        [InlineData("team", AccountPlan.Team)]
        [InlineData("enterprise", AccountPlan.Enterprise)]
        [InlineData("free", AccountPlan.Free)]
        [InlineData("console", AccountPlan.Console)]
        [InlineData("zzz", AccountPlan.Other)]
        [InlineData("", AccountPlan.Unknown)]
        [InlineData(null, AccountPlan.Unknown)]
        public void SubscriptionType_MapsToPlan(string? value, AccountPlan plan)
        {
            Assert.Equal(plan, AccountPlanParser.FromSubscriptionType(value));
        }

        [Fact]
        public void OnlyFreeIsUnusable()
        {
            foreach (AccountPlan plan in Enum.GetValues(typeof(AccountPlan)))
            {
                Assert.Equal(plan != AccountPlan.Free, AccountPlanParser.IsUsable(plan));
            }
        }

        [Fact]
        public void ControlResponse_GivesPlanAndModels_ButNeverKeepsEmailOrOrganization()
        {
            string payload = "{\"account\":{\"email\":\"" + Email + "\",\"organization\":\"Cong ty ABC\",\"subscriptionType\":\"max\"},"
                + "\"models\":[{\"value\":\"default\",\"displayName\":\"Default\"},{\"value\":\"sonnet\",\"displayName\":\"Sonnet\",\"description\":\"English text\"},"
                + "{\"value\":\"opus[1m]\",\"displayName\":\"Opus (1M)\"},{\"value\":\"--evil\",\"displayName\":\"x\"},{\"value\":\"bad name\",\"displayName\":\"y\"}]}";

            ClaudeAccountInfo? info = ControlResponseParser.TryParse(Response(payload), ControlProtocolAccountInfoSource.RequestId);

            Assert.NotNull(info);
            Assert.Equal(AccountPlan.Max, info!.Plan);
            Assert.Equal(new[] { "sonnet", "opus[1m]" }, info.Models.Select(m => m.Id));
            Assert.Equal(ClaudeModelCatalog.Describe("sonnet"), info.Models[0].Description);
            Assert.DoesNotContain("English", string.Concat(info.Models.Select(m => m.Description)));
            string dump = info.Plan + string.Concat(info.Models.Select(m => m.Id + m.DisplayName + m.Description));
            Assert.DoesNotContain(Email, dump);
            Assert.DoesNotContain("Cong ty", dump);
        }

        [Fact]
        public void ControlResponse_ModelListIsCapped()
        {
            var models = string.Join(",", Enumerable.Range(0, 100).Select(i => "{\"value\":\"m" + i + "\",\"displayName\":\"M" + i + "\"}"));
            ClaudeAccountInfo? info = ControlResponseParser.TryParse(Response("{\"account\":{\"subscriptionType\":\"pro\"},\"models\":[" + models + "]}"), ControlProtocolAccountInfoSource.RequestId);
            Assert.Equal(ClaudeCodeLimits.MaxModelChoices, info!.Models.Count);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not json")]
        [InlineData("[]")]
        [InlineData("{\"type\":\"system\"}")]
        [InlineData("{\"type\":\"control_response\",\"response\":{\"subtype\":\"error\",\"request_id\":\"aichatrevit-init\",\"error\":\"boom\"}}")]
        [InlineData("{\"type\":\"control_response\",\"response\":{\"subtype\":\"success\",\"request_id\":\"other\",\"response\":{}}}")]
        [InlineData("{\"type\":\"control_response\",\"response\":{\"subtype\":\"success\",\"request_id\":\"aichatrevit-init\",\"response\":5}}")]
        public void NotOurAnswer_GivesNull(string line)
        {
            Assert.Null(ControlResponseParser.TryParse(line, ControlProtocolAccountInfoSource.RequestId));
        }

        [Fact]
        public void MissingAccount_IsUnknownPlan_NotAnError()
        {
            ClaudeAccountInfo? info = ControlResponseParser.TryParse(Response("{\"models\":[]}"), ControlProtocolAccountInfoSource.RequestId);
            Assert.Equal(AccountPlan.Unknown, info!.Plan);
            Assert.Empty(info.Models);
        }

        [Fact]
        public void RequestLine_IsOneJsonLine_WithInitializeSubtype()
        {
            string line = ControlProtocolAccountInfoSource.RequestLine;
            Assert.EndsWith("\n", line);
            Assert.DoesNotContain("\n", line.TrimEnd('\n'));
            var json = AIchatREVIT.Json.JsonParser.Parse(line.Trim());
            Assert.Equal("control_request", json["type"].AsString);
            Assert.Equal("initialize", json["request"]["subtype"].AsString);
            Assert.Equal(ControlProtocolAccountInfoSource.RequestId, json["request_id"].AsString);
        }

        [Fact]
        public void CommandLine_KeepsTheSafetyFlags_AndSendsNoPrompt()
        {
            IReadOnlyList<string> args = ControlProtocolAccountInfoSource.CommandLine;
            Assert.Contains("--strict-mcp-config", args);
            Assert.Equal(string.Empty, args[args.ToList().IndexOf("--tools") + 1]);
            Assert.Equal("dontAsk", args[args.ToList().IndexOf("--permission-mode") + 1]);
            Assert.DoesNotContain("--bare", args);
            Assert.Equal("stream-json", args[args.ToList().IndexOf("--input-format") + 1]);
        }

        [Fact]
        public void FallbackModels_AreValidNamesWithVietnameseDescriptions()
        {
            Assert.NotEmpty(ClaudeModelCatalog.Fallback);
            foreach (ModelChoice choice in ClaudeModelCatalog.Fallback)
            {
                Assert.True(ClaudeRunPreferences.IsValidModelName(choice.Id));
                Assert.NotEqual("default", choice.Id);
                Assert.NotEmpty(choice.Description);
            }
        }
    }

    public sealed class AccountInfoSourceProcessTests
    {
        private static ClaudeInstallation Installed() => new ClaudeInstallation(new ClaudeProgram(@"C:\c\claude.exe"), new ClaudeVersion(2, 1, 340), ClaudeVersionCheck.Verified);

        [Fact]
        public async Task SendsOneInitializeRequest_ReadsTheAnswer_ThenStopsTheProcess()
        {
            var launcher = new FakeLauncher(p => Task.Run(async () =>
            {
                string request = await ReadLine(p);
                Assert.Contains("\"initialize\"", request);
                p.WriteLine(StreamSamples.Init);
                p.WriteLine("{\"type\":\"control_response\",\"response\":{\"subtype\":\"success\",\"request_id\":\"" + ControlProtocolAccountInfoSource.RequestId
                    + "\",\"response\":{\"account\":{\"subscriptionType\":\"pro\"},\"models\":[{\"value\":\"opus\",\"displayName\":\"Opus\"}]}}}");
            }));
            var source = new ControlProtocolAccountInfoSource(launcher, new ClaudeCodeOptions { AccountInfoTimeout = TimeSpan.FromSeconds(10) });

            ClaudeAccountInfo? info = await source.GetAsync(Installed(), CancellationToken.None);

            Assert.Equal(AccountPlan.Pro, info!.Plan);
            Assert.Equal("opus", Assert.Single(info.Models).Id);
            FakeChildProcess process = launcher.Last;
            Assert.False(process.Spec.Interactive);
            Assert.Contains("stream-json", process.Spec.Arguments);
            Assert.True(process.KillCount >= 1);
            Assert.True(process.StdinClosed.IsCompleted);
            Assert.Equal(ControlProtocolAccountInfoSource.RequestLine, new UTF8Encoding(false).GetString(process.StdinClosed.Result));
        }

        private static Task<string> ReadLine(FakeChildProcess p) => Task.Run(() =>
        {
            // stdin giả giữ byte đã ghi; chờ tới khi có một dòng.
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < deadline)
            {
                string text = new UTF8Encoding(false).GetString(((MemoryStream)p.StandardInput!).ToArray());
                if (text.Contains("\n"))
                {
                    return text;
                }

                Thread.Sleep(5);
            }

            return string.Empty;
        });

        [Fact]
        public async Task NoAnswer_InTime_GivesNull_AndKills()
        {
            var launcher = new FakeLauncher(p => { });
            var source = new ControlProtocolAccountInfoSource(launcher, new ClaudeCodeOptions { AccountInfoTimeout = TimeSpan.FromMilliseconds(150) });

            Assert.Null(await source.GetAsync(Installed(), CancellationToken.None));
            Assert.True(launcher.Last.KillCount >= 1);
        }

        [Fact]
        public async Task GarbageAnswer_And_StartFailure_GiveNull()
        {
            var garbage = new FakeLauncher(p => Task.Run(() =>
            {
                p.WriteLine("hello");
                p.WriteLine("{\"type\":\"result\"}");
                p.Exit(1);
            }));
            var source = new ControlProtocolAccountInfoSource(garbage, new ClaudeCodeOptions { AccountInfoTimeout = TimeSpan.FromSeconds(5) });
            Assert.Null(await source.GetAsync(Installed(), CancellationToken.None));

            var broken = new FakeLauncher(p => { }) { StartError = new System.ComponentModel.Win32Exception("khong co file") };
            Assert.Null(await new ControlProtocolAccountInfoSource(broken, new ClaudeCodeOptions()).GetAsync(Installed(), CancellationToken.None));
        }

        [Fact]
        public async Task Cancellation_IsNotSwallowed()
        {
            var launcher = new FakeLauncher(p => { });
            var source = new ControlProtocolAccountInfoSource(launcher, new ClaudeCodeOptions { AccountInfoTimeout = TimeSpan.FromSeconds(30) });
            var cts = new CancellationTokenSource();
            Task<ClaudeAccountInfo?> task = source.GetAsync(Installed(), cts.Token);
            await Task.Delay(50);
            cts.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        }
    }
}
