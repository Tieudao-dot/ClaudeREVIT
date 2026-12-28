using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Device;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Projects;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Device
{
    /// <summary>
    /// Quyền "Thư mục dự án" theo máy (docs/quyen-tinh-nang/): nguồn quyền là phong bì có chữ ký; máy không được cấp thì ẩn, không đọc, không
    /// ghi, không báo; quyền chốt theo lượt chat. Khoá thử sinh lúc chạy, mọi thư mục là thư mục tạm.
    /// </summary>
    public sealed class ProjectPermissionTests
    {
        private const string Granted = "\"tinhNang\":{\"thuMucDuAn\":true}";

        private static string With(string machine, string extra) => machine.Substring(0, machine.Length - 1) + "," + extra + "}";

        private static async Task<DeviceStatus> Ask(DeviceRig rig, string machine)
        {
            rig.Server.Machine = machine;
            await rig.CheckAsync();
            return rig.Service.Status;
        }

        // ---------------- nguồn quyền ----------------

        [Fact]
        public void NotConnected_KeepsTheFeature()
        {
            var options = new DeviceServiceOptions(new DeviceServerConfig(null, null, null), new MemoryDeviceStateStore(),
                new FakeDeviceServer(new TestKey(), new FakeClock(DateTime.UtcNow)), DeviceTestKit.Machine());
            using (var service = new DeviceService(options))
            {
                Assert.Equal(DeviceStatusKind.NotConnected, service.Status.Kind);
                Assert.True(service.Status.ProjectFolderAllowed);
            }
        }

        [Theory]
        [InlineData(null, false)] // máy chủ cũ: không có trường
        [InlineData("\"tinhNang\":{\"thuMucDuAn\":true}", true)]
        [InlineData("\"tinhNang\":{\"thuMucDuAn\":false}", false)]
        [InlineData("\"tinhNang\":{\"thuMucDuAn\":\"true\"}", false)]
        [InlineData("\"tinhNang\":{\"thuMucDuAn\":1}", false)]
        [InlineData("\"tinhNang\":{}", false)]
        [InlineData("\"tinhNang\":null", false)]
        [InlineData("\"tinhNang\":true", false)]
        [InlineData("\"tinhNang\":[true]", false)]
        [InlineData("\"tinhNang\":{\"khac\":true,\"thuMucDuAn\":true}", true)]
        public async Task ActiveMachine_IsGrantedOnlyByABooleanTrue_AndABadFieldDoesNotBreakTheEnvelope(string? extra, bool allowed)
        {
            using (var rig = new DeviceRig())
            {
                DeviceStatus status = await Ask(rig, extra == null ? FakeDeviceServer.Active() : With(FakeDeviceServer.Active(), extra));
                Assert.Equal(DeviceStatusKind.Active, status.Kind);
                Assert.Equal(allowed, status.ProjectFolderAllowed);
            }
        }

        [Fact]
        public async Task OtherStates_NeverKeepTheFeature_EvenIfTheEnvelopeSaysSo()
        {
            using (var rig = new DeviceRig())
            {
                Assert.False(rig.Service.Status.ProjectFolderAllowed); // chưa hỏi lần nào
                Assert.False((await Ask(rig, With(FakeDeviceServer.Pending(), Granted))).ProjectFolderAllowed);
                Assert.False((await Ask(rig, With(FakeDeviceServer.Disabled(), Granted))).ProjectFolderAllowed);

                DeviceStatus expired = await Ask(rig, With(FakeDeviceServer.Active(rig.Clock.Now.AddDays(-1)), Granted));
                Assert.Equal(DeviceStatusKind.Expired, expired.Kind);
                Assert.False(expired.ProjectFolderAllowed);

                Assert.True((await Ask(rig, With(FakeDeviceServer.Active(), Granted))).ProjectFolderAllowed);
                rig.Clock.Advance(DeviceLimits.OfflineGrace + TimeSpan.FromMinutes(1));
                Assert.Equal(DeviceStatusKind.Stale, rig.Service.Status.Kind);
                Assert.False(rig.Service.Status.ProjectFolderAllowed);

                rig.Clock.Advance(-(DeviceLimits.OfflineGrace + TimeSpan.FromDays(30)));
                Assert.Equal(DeviceStatusKind.ClockBehind, rig.Service.Status.Kind);
                Assert.False(rig.Service.Status.ProjectFolderAllowed);
            }
        }

        [Fact]
        public async Task ForgedOrForeignEnvelopes_GrantNothing()
        {
            using (var rig = new DeviceRig())
            using (var other = new TestKey())
            {
                rig.Server.SigningKey = other;
                Assert.False((await Ask(rig, With(FakeDeviceServer.Active(), Granted))).ProjectFolderAllowed);

                rig.Server.SigningKey = null;
                rig.Server.Tamper = content => JsonParser.Parse(content.ToJson().Replace(DeviceTestKit.MachineCodeOfGuid, "RVT-0000-0000-0000"));
                Assert.False((await Ask(rig, With(FakeDeviceServer.Active(), Granted))).ProjectFolderAllowed);
            }
        }

        [Fact]
        public void OfflineCode_CarriesTheGrant()
        {
            using (var rig = new DeviceRig())
            {
                DateTime now = rig.Clock.Now;
                string code = rig.Key.OfflineCode("{\"v\":1,\"loai\":\"ngoaiTuyen\",\"ketQua\":\"ok\",\"maLoi\":null,\"maMay\":\""
                    + DeviceTestKit.MachineCodeOfGuid + "\",\"nonce\":null,\"lucMayChu\":\"" + DeviceTestKit.Utc(now) + "\",\"hieuLucDen\":\""
                    + DeviceTestKit.Utc(now.AddDays(10)) + "\",\"may\":" + With(FakeDeviceServer.Active(), Granted) + "}");
                Assert.Equal(DeviceActionOutcome.Done, rig.Service.ApplyOfflineCode(code).Outcome);
                Assert.True(rig.Service.Status.ProjectFolderAllowed);
            }
        }

        // ---------------- phiên dự án: chốt theo lượt ----------------

        [Fact]
        public void TheGrant_IsLatchedForTheTurn_BothWays_AndTheFollowUpKeepsIt()
        {
            using (var rig = new Rig())
            {
                rig.Allowed = true;
                ProjectTurn first = rig.Session.StartReadingTurn(CancellationToken.None);
                rig.Allowed = false;
                Assert.True(rig.Session.Allowed);
                Assert.NotNull(rig.Session.ActiveProject());
                rig.Session.FinishReadingTurn(first);
                Assert.False(rig.Session.Allowed); // ngoài lượt: theo mới nhất

                ProjectTurn followUp = rig.Session.StartReadingTurn(CancellationToken.None, continues: true);
                Assert.True(rig.Session.Allowed); // lượt tự làm tiếp giữ theo lượt đầu
                rig.Session.FinishReadingTurn(followUp);

                ProjectTurn next = rig.Session.StartReadingTurn(CancellationToken.None);
                Assert.False(rig.Session.Allowed);
                rig.Allowed = true;
                Assert.False(rig.Session.Allowed); // bật giữa lượt: lượt sau mới có
                Assert.Null(rig.Session.ActiveProject());
                rig.Session.FinishReadingTurn(next);
                Assert.True(rig.Session.Allowed);
            }
        }

        [Fact]
        public void AFailingCheck_MeansNotAllowed()
        {
            using (var box = new ProjectSandbox())
            {
                var session = new ProjectSession(box.Store, new ProjectDocumentReader(), new Decline(), allowed: () => throw new InvalidOperationException());
                Assert.False(session.Allowed);
            }
        }

        [Fact]
        public async Task Locked_NoRulesNoToolsNoNotices_WritesGoThrough_AndNothingOnDiskChanges()
        {
            using (var rig = new Rig())
            {
                rig.Box.Rules.Create(rig.ProjectId, "Quy chuẩn", "Tường 220");
                string[] before = rig.Snapshot();
                rig.Allowed = false;

                var inner = new Recorder();
                var backend = new ProjectChatBackend(inner, rig.Session);
                await backend.RunTurnAsync(new ChatTurnRequest("vẽ tường"), null!, CancellationToken.None);
                Assert.Equal(ProjectSession.UnavailableNote + "\n\nvẽ tường", inner.Last!.Text);
                Assert.DoesNotContain("Nhà A", inner.Last.Text);
                Assert.DoesNotContain("Quy chuẩn", inner.Last.Text);

                string[] names = rig.Provider.ListTools().Select(t => t.Name).ToArray();
                Assert.DoesNotContain(names, ProjectToolProvider.IsProjectTool);
                foreach (string tool in ProjectToolProvider.DisplayNames.Keys)
                {
                    Assert.Equal(PackInstructions.FeatureUnavailable, rig.Provider.ExplainUnlisted(tool));
                    McpToolResult result = await rig.Provider.CallToolAsync(tool, JsonValue.NewObject(), CancellationToken.None);
                    Assert.True(result.IsError);
                    Assert.Equal(PackInstructions.FeatureUnavailable, result.Text);
                }

                McpToolResult write = await rig.Provider.CallToolAsync("create_walls", JsonValue.NewObject(), CancellationToken.None);
                Assert.False(write.IsError); // không bị chặn "đọc quy tắc trước"
                Assert.Equal(new[] { "create_walls" }, rig.Inner.Calls);
                Assert.Empty(rig.Notices);
                Assert.Null(ShopStore.OpenFor(rig.Session));
                Assert.Equal(before, rig.Snapshot());

                rig.Allowed = true; // bật lại: dùng tiếp đúng dự án và quy tắc cũ
                Assert.Contains("Quy chuẩn", rig.Session.Outline());
                Assert.Contains(rig.Provider.ListTools(), t => ProjectToolProvider.IsProjectTool(t.Name));
            }
        }

        [Fact]
        public async Task Locked_DamagedProjectData_IsNotEvenMentioned()
        {
            using (var rig = new Rig())
            {
                foreach (string file in Directory.GetFiles(rig.Box.Locations.Directory, "*.json"))
                {
                    File.WriteAllText(file, "{hỏng");
                }

                string[] before = rig.Snapshot();
                rig.Allowed = false;
                var inner = new Recorder();
                await new ProjectChatBackend(inner, rig.Session).RunTurnAsync(new ChatTurnRequest("vẽ"), null!, CancellationToken.None);
                await rig.Provider.CallToolAsync("create_walls", JsonValue.NewObject(), CancellationToken.None);
                Assert.Empty(rig.Notices);
                Assert.Equal(before, rig.Snapshot());
            }
        }

        // ---------------- gói vẽ shop ----------------

        [Fact]
        public async Task Locked_ShopToolsAreHiddenAndRefused_AlsoInRunSteps_WithoutSayingHowToEnable()
        {
            var main = new FakeMainThread();
            var revit = new FakeRevit { MainThread = main.Thread };
            var dispatcher = new MainThreadDispatcher<IRevitBackend>(main, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(20));
            main.OnRaise = () => dispatcher.Drain(revit);
            var confirmation = new FakeConfirmation();
            bool allowed = true;
            var tools = new ToolService(dispatcher, new SafetyPolicyGate(confirmation), log: new RecordingCommandLog())
            {
                PackContextSource = () => new PackContext(true),
                PackFeatureSource = () => allowed,
            };
            try
            {
                string[] packTools = ToolPacks.Default.Packs.SelectMany(p => p.ToolNames).ToArray();
                Assert.NotEmpty(tools.ActivePacks());

                allowed = false;
                Assert.Empty(tools.ActivePacks());
                var provider = new PackToolProvider(new Nothing(), tools);
                Assert.DoesNotContain(provider.ListTools(), t => packTools.Contains(t.Name));
                foreach (string name in packTools)
                {
                    Assert.Equal(PackInstructions.FeatureUnavailable, provider.ExplainUnlisted(name));
                    McpToolResult result = await tools.CallToolAsync(name, JsonValue.NewObject(), CancellationToken.None);
                    Assert.True(result.IsError);
                    Assert.Equal(PackInstructions.FeatureUnavailable, result.Text);
                }

                string step = ToolPacks.Default.Packs.SelectMany(p => p.Steps).First().Tool;
                McpToolResult steps = await tools.CallToolAsync("run_steps",
                    JsonParser.Parse("{\"steps\":[{\"tool\":\"" + step + "\",\"args\":{}},{\"tool\":\"" + step + "\",\"args\":{}}]}"),
                    CancellationToken.None);
                Assert.True(steps.IsError);
                Assert.DoesNotContain("Dự án", steps.Text);
                Assert.Empty(confirmation.Asked);
            }
            finally
            {
                dispatcher.Shutdown();
                main.Dispose();
                revit.DeleteExportBaseFolder();
            }
        }

        // ---------------- giao diện ----------------

        [Fact]
        public async Task Locked_ThePanelHidesAndDoesNothing_AndComesBackWithTheSameProject()
        {
            using (var rig = new Rig())
            using (var panel = new ProjectPanelViewModel(rig.Session, new InlineUiDispatcher(), new Picker()))
            using (var chat = new ChatViewModel(new Recorder(), new InlineUiDispatcher()))
            {
                chat.AttachProjects(panel);
                panel.SetActiveFile(rig.File);
                await panel.IdleAsync();
                Assert.True(panel.IsAvailable);
                Assert.True(panel.HasActiveProject);
                Assert.Contains(HelpLines(chat), l => l == ChatTexts.HelpProjectLine);
                Assert.Equal(ChatTexts.AutoModeReminder, chat.AutoReminderText);

                panel.IsOpen = true;
                await panel.IdleAsync();
                rig.Box.Rules.Create(rig.ProjectId, "Quy chuẩn", "Tường 220");
                string[] before = rig.Snapshot();
                var changed = new List<string?>();
                panel.PropertyChanged += (s, e) => changed.Add(e.PropertyName);
                rig.Allowed = false;
                rig.Session.NotifyAccessChanged();
                await panel.IdleAsync();

                Assert.Contains(nameof(ProjectPanelViewModel.IsAvailable), changed);
                Assert.False(panel.IsAvailable);
                Assert.False(panel.IsOpen);
                Assert.False(panel.HasActiveProject);
                Assert.False(chat.ProjectFeatureAvailable);
                Assert.DoesNotContain(HelpLines(chat), l => l.StartsWith("Dự án", StringComparison.Ordinal));
                Assert.Equal(ChatTexts.AutoModeReminderNoProject, chat.AutoReminderText);

                panel.IsOpen = true;
                panel.ApplyRules = false;
                panel.OnSavedAs(rig.File, ProjectSandbox.Identity("C:\\du-an\\moi.rvt"));
                ProjectInfo project = rig.Box.Store.Get(rig.ProjectId);
                Assert.False(panel.Offer(new ProjectIdeaBatch(project.Id, project.Name,
                    new[] { new ProjectIdea("Tường 220", 1, "a.txt", string.Empty, false) })));
                panel.SetActiveFile(ProjectSandbox.Identity("C:\\du-an\\khac.rvt"));
                panel.SetActiveFile(rig.File);
                panel.Refresh();
                await panel.IdleAsync();

                Assert.False(panel.IsOpen);
                Assert.False(panel.HasActiveProject);
                Assert.Empty(panel.SaveAsCards);
                Assert.Empty(panel.IdeaCards);
                Assert.Empty(panel.Conflicts);
                Assert.False(panel.HasAreaMessage);
                Assert.Equal(before, rig.Snapshot());

                rig.Allowed = true;
                rig.Session.NotifyAccessChanged();
                await panel.IdleAsync();
                Assert.True(panel.HasActiveProject);
                Assert.Contains(HelpLines(chat), l => l == ChatTexts.HelpProjectLine);
            }
        }

        [Fact]
        public async Task ProjectCreation_DoesNothingWhileLocked()
        {
            using (var rig = new Rig())
            {
                var picker = new Picker { Folder = rig.Box.NewFolder("moi") };
                using (var panel = new ProjectPanelViewModel(rig.Session, new InlineUiDispatcher(), picker))
                {
                    rig.Allowed = false;
                    string[] before = rig.Snapshot();
                    panel.PickFolderCommand.Execute(null);
                    panel.NewName = "B";
                    panel.CreateCommand.Execute(null);
                    await panel.IdleAsync();
                    Assert.Equal(before, rig.Snapshot());
                    Assert.Single(rig.Box.Store.Load());
                }
            }
        }

        [Fact]
        public void LockedTexts_DoNotMentionTheFeature()
        {
            foreach (string text in new[] { ChatTexts.AutoModeReminderNoProject, ChatTexts.AutoWarningMessageNoProject })
            {
                Assert.DoesNotContain("dự án", text, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("đọc file", text, StringComparison.Ordinal);
                Assert.DoesNotContain("sổ trình duyệt", text, StringComparison.Ordinal);
            }
        }

        // ---------------- nối trong add-in (không build được WPF / Revit ở test) ----------------

        [Fact]
        public void TheAddin_TakesTheGrantOnlyFromTheDeviceStatus()
        {
            string Read(params string[] parts) => File.ReadAllText(RepoLayout.PathOf(parts));
            Assert.Contains("allowed: () => DeviceHost.ProjectFolderAllowed", Read("src", "AIchatREVIT.Addin", "ProjectHost.cs"));
            Assert.Contains("return Service.Status.ProjectFolderAllowed;", Read("src", "AIchatREVIT.Addin", "DeviceHost.cs"));
            Assert.Contains("if (service.Status.ProjectFolderAllowed)", Read("src", "AIchatREVIT.Addin", "DeviceHost.cs"));
            Assert.Contains("tools.PackFeatureSource = () => ProjectHost.Session?.Allowed != false;", Read("src", "AIchatREVIT.Addin", "McpHost.cs"));
            Assert.Contains("ToolHidden = ProjectHost.IsToolHidden,", Read("src", "AIchatREVIT.Addin", "McpHost.cs"));
            Assert.Contains("Session?.Allowed == false && (ProjectToolProvider.IsProjectTool(name) || ToolPacks.Default.IsPackTool(name))",
                Read("src", "AIchatREVIT.Addin", "ProjectHost.cs"));
            foreach (string name in new[] { "ProjectArea.xaml", "ProjectButton.xaml" })
            {
                Assert.Contains("{Binding IsAvailable,", Read("src", "AIchatREVIT.Chat", "Views", name));
            }

            // Cờ cấp quyền chỉ được đặt khi đọc phong bì đã kiểm chữ ký.
            string[] setters = Directory.GetFiles(RepoLayout.PathOf("src"), "*.cs", SearchOption.AllDirectories)
                .Where(f => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(f), @"ProjectFolderGranted\s*=(?![=>])"))
                .Select(Path.GetFileName).ToArray()!;
            Assert.Equal(new[] { "DeviceReply.cs" }, setters);
        }

        // ---------------- test độc lập: thử phá ----------------

        [Fact]
        public async Task Locked_TheWholeToolChain_OffersNoProjectOrPackCommand_AndAutoModeChangesNothing()
        {
            var main = new FakeMainThread();
            var revit = new FakeRevit { MainThread = main.Thread };
            var dispatcher = new MainThreadDispatcher<IRevitBackend>(main, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(20));
            main.OnRaise = () => dispatcher.Drain(revit);
            var confirmation = new FakeConfirmation();
            using (var rig = new Rig())
            {
                rig.Box.Rules.Create(rig.ProjectId, "Quy chuẩn", "Tường 220");
                var tools = new ToolService(dispatcher, new SafetyPolicyGate(confirmation), log: new RecordingCommandLog())
                {
                    PackContextSource = () => new PackContext(rig.Session.FileBelongsToProject),
                    PackFeatureSource = () => rig.Session.Allowed,
                    ShopBook = () => ShopStore.OpenFor(rig.Session),
                };
                try
                {
                    IMcpToolProvider chain = McpToolChain.Compose(tools, new Nothing(), all => new ProjectToolProvider(all, rig.Session), packs: tools);
                    string[] hidden = ToolPacks.Default.Packs.SelectMany(p => p.ToolNames).Concat(ProjectToolProvider.DisplayNames.Keys).ToArray();
                    Assert.Superset(new HashSet<string>(hidden), new HashSet<string>(chain.ListTools().Select(t => t.Name)));

                    string[] before = rig.Snapshot();
                    rig.Allowed = false;
                    var inner = new Recorder();
                    var backend = new ProjectChatBackend(inner, rig.Session);
                    await backend.RunTurnAsync(new ChatTurnRequest("làm hết") { Auto = true }, null!, CancellationToken.None);
                    string listed = string.Join("", chain.ListTools().Select(t => t.Name + t.Description + t.InputSchema.ToJson()));
                    Assert.All(hidden, name => Assert.DoesNotContain("\"" + name + "\"", listed));
                    Assert.DoesNotContain(chain.ListTools(), t => hidden.Contains(t.Name));
                    foreach (string name in hidden)
                    {
                        McpToolResult result = await chain.CallToolAsync(name, JsonValue.NewObject(), CancellationToken.None);
                        Assert.True(result.IsError, name);
                        Assert.Equal(PackInstructions.FeatureUnavailable, result.Text);
                    }

                    McpToolResult walls = await chain.CallToolAsync("create_walls", JsonParser.Parse(
                        "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":4000,\"y_mm\":0}}]}"), CancellationToken.None);
                    Assert.False(walls.IsError, walls.Text);
                    Assert.Empty(confirmation.Asked);
                    Assert.Empty(rig.Notices);
                    Assert.Equal(before, rig.Snapshot());
                }
                finally
                {
                    dispatcher.Shutdown();
                    main.Dispose();
                    revit.DeleteExportBaseFolder();
                }
            }
        }

        [Fact]
        public async Task Locked_CardsAlreadyOnScreen_CannotWriteAnything()
        {
            using (var rig = new Rig())
            using (var panel = new ProjectPanelViewModel(rig.Session, new InlineUiDispatcher(), new Picker()))
            {
                rig.Box.Rules.Create(rig.ProjectId, "Quy chuẩn", "Tường 220");
                // Một bản trong thư mục của khách bị sửa tay: có thẻ "hai bản lệch".
                string copy = Directory.GetFiles(rig.Box.Folder, "*.md", SearchOption.AllDirectories).Single();
                System.IO.File.AppendAllText(copy, "\nSửa tay");
                panel.SetActiveFile(rig.File);
                await panel.IdleAsync();
                panel.IsOpen = true;
                await panel.IdleAsync();
                ProjectConflictViewModel conflict = Assert.Single(panel.Conflicts);
                ProjectInfo project = rig.Box.Store.Get(rig.ProjectId);
                panel.OnSavedAs(rig.File, ProjectSandbox.Identity("C:\\du-an\\moi.rvt"));
                Assert.True(panel.Offer(new ProjectIdeaBatch(project.Id, project.Name,
                    new[] { new ProjectIdea("Sàn 120", 1, "a.txt", string.Empty, false) })));
                await panel.IdleAsync();
                ProjectSaveAsViewModel saveAs = Assert.Single(panel.SaveAsCards);
                ProjectIdeaCardViewModel ideas = Assert.Single(panel.IdeaCards);
                ProjectRuleRowViewModel rule = Assert.Single(panel.Rules);
                panel.NewRuleCommand.Execute(null);
                panel.EditorName = "Mới";
                panel.EditorText = "chữ";
                panel.NewName = "B";
                ideas.Ideas[0].IsChosen = true;
                // Trước khi khoá thì các nút này bấm được (không thì phần sau chỉ thử nút mờ).
                Assert.True(ideas.AddCommand.CanExecute(null));
                Assert.True(saveAs.YesCommand.CanExecute(null));
                Assert.True(panel.SaveRuleCommand.CanExecute(null));

                rig.Allowed = false; // chưa có sự kiện nào báo: mọi nút vẫn phải bị chặn
                string[] before = rig.Snapshot();
                conflict.TakeFolderCommand.Execute(null);
                conflict.KeepAddinCommand.Execute(null);
                saveAs.YesCommand.Execute(null);
                ideas.AddCommand.Execute(null);
                panel.SaveRuleCommand.Execute(null);
                panel.RemoveCommand.Execute(null);
                panel.ConfirmYesCommand.Execute(null);
                rule.DeleteCommand.Execute(null);
                panel.ConfirmYesCommand.Execute(null);
                rule.WriteBackCommand.Execute(null);
                rule.IsEnabled = !rule.IsEnabled;
                panel.UnbindCommand.Execute(null);
                panel.RenameText = "Tên khác";
                panel.RenameCommand.Execute(null);
                panel.FindRulesCommand.Execute(null);
                panel.ImportCommand.Execute(null);
                panel.RestoreCommand.Execute(null);
                panel.ConfirmYesCommand.Execute(null);
                panel.ApplyRules = false;
                await panel.IdleAsync();
                Assert.Equal(before, rig.Snapshot());

                rig.Session.NotifyAccessChanged();
                await panel.IdleAsync();
                Assert.False(panel.IsAvailable);
                Assert.False(panel.IsOpen);
                Assert.False(panel.HasConfirm);
                Assert.Equal(before, rig.Snapshot());
            }
        }

        [Fact]
        public async Task ThePanelFollowsTheTurn_NotTheNewEnvelope_UntilTheTurnEnds()
        {
            using (var rig = new Rig())
            using (var panel = new ProjectPanelViewModel(rig.Session, new InlineUiDispatcher(), new Picker()))
            {
                panel.SetActiveFile(rig.File);
                await panel.IdleAsync();
                ProjectTurn turn = rig.Session.StartReadingTurn(CancellationToken.None);
                rig.Allowed = false;
                rig.Session.NotifyAccessChanged();
                await panel.IdleAsync();
                Assert.True(panel.IsAvailable);
                Assert.True(panel.HasActiveProject);

                rig.Session.FinishReadingTurn(turn);
                await panel.IdleAsync();
                Assert.False(panel.IsAvailable);
                Assert.False(panel.HasActiveProject);
            }
        }

        [Fact]
        public async Task GrantFlippingOnAnotherThread_DoesNotBreakTurnsOrTheToolList()
        {
            using (var rig = new Rig())
            {
                bool stop = false;
                Task flip = Task.Run(() =>
                {
                    while (!Volatile.Read(ref stop))
                    {
                        rig.Allowed = !rig.Allowed;
                        rig.Session.NotifyAccessChanged();
                    }
                });
                try
                {
                    for (int i = 0; i < 200; i++)
                    {
                        ProjectTurn turn = rig.Session.StartReadingTurn(CancellationToken.None);
                        bool latched = rig.Session.Allowed;
                        Assert.Equal(latched, rig.Provider.ListTools().Any(t => ProjectToolProvider.IsProjectTool(t.Name)));
                        Assert.Equal(latched, rig.Session.Allowed);
                        rig.Session.FinishReadingTurn(turn);
                    }
                }
                finally
                {
                    Volatile.Write(ref stop, true);
                    await flip;
                }

                Assert.Empty(rig.Notices);
            }
        }

        // ---------------- đồ giả ----------------

        private static IReadOnlyList<string> HelpLines(ChatViewModel chat) => chat.Help.Sections.SelectMany(s => s.Lines).ToList();

        private sealed class Rig : IDisposable
        {
            public Rig()
            {
                ProjectId = Box.Store.Create("Nhà A", Box.Folder).Id;
                File = ProjectSandbox.Identity("C:\\du-an\\nha.rvt");
                Box.Store.BindFile(ProjectId, File);
                Session = new ProjectSession(Box.Store, new ProjectDocumentReader(), new Decline(), Notices.Add, allowed: () => Allowed);
                Session.SetActiveFile(File);
                Provider = new ProjectToolProvider(Inner, Session, new RecordingCommandLog());
            }

            public ProjectSandbox Box { get; } = new ProjectSandbox();

            public bool Allowed { get; set; } = true;

            public string ProjectId { get; }

            public ProjectIdentity File { get; }

            public ProjectSession Session { get; }

            public ProjectToolProvider Provider { get; }

            public Writes Inner { get; } = new Writes();

            public List<string> Notices { get; } = new List<string>();

            /// <summary>Mọi file trong sandbox (dữ liệu add-in và thư mục của khách) kèm nội dung.</summary>
            public string[] Snapshot() => Directory.GetFiles(Box.Root, "*", SearchOption.AllDirectories)
                .Where(f => !f.EndsWith(".lock", StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => f + "|" + Convert.ToBase64String(System.IO.File.ReadAllBytes(f)))
                .ToArray();

            public void Dispose() => Box.Dispose();
        }

        private sealed class Decline : IProjectReadConsent
        {
            public bool Ask(ProjectReadQuestion question, CancellationToken cancel) => false;
        }

        private sealed class Picker : IProjectFolderPicker
        {
            public string? Folder { get; set; }

            public string? PickFolder() => Folder;
        }

        private sealed class Writes : IMcpToolProvider
        {
            public List<string> Calls { get; } = new List<string>();

            public IReadOnlyList<McpToolDefinition> ListTools() => new[]
            {
                new McpToolDefinition("create_walls", "w", "w", JsonValue.NewObject().Add("type", "object"), readOnly: false, destructive: false),
            };

            public Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation)
            {
                Calls.Add(name);
                return Task.FromResult(McpToolResult.Success("{}"));
            }
        }

        private sealed class Nothing : IMcpToolProvider
        {
            public IReadOnlyList<McpToolDefinition> ListTools() => new McpToolDefinition[0];

            public Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation) =>
                Task.FromResult(McpToolResult.Error("none"));
        }

        private sealed class Recorder : IChatBackend
        {
            public ChatTurnRequest? Last { get; private set; }

            public string ModeDescription => string.Empty;

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                Last = request;
                return Task.CompletedTask;
            }

            public void ResetConversation()
            {
            }
        }
    }
}
