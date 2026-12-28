using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Chat.ViewModels;
using Xunit;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>TM4: view model của bảng "Dự án" và các thẻ, trên kho thật trong thư mục tạm.</summary>
    public sealed class ProjectPanelTests
    {
        [Fact]
        public void EveryErrorCodeAndFolderState_HasItsOwnSentence()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (ProjectError error in Enum.GetValues(typeof(ProjectError)))
            {
                string text = ChatTexts.ProjectErrorText(error);
                Assert.True(text.Length > 10, error.ToString());
                Assert.DoesNotContain("(mã ", text); // mã mới mà chưa có câu riêng
                Assert.True(seen.Add(text), "trùng câu: " + error);
            }

            foreach (RuleFolderState state in Enum.GetValues(typeof(RuleFolderState)))
            {
                string text = ChatTexts.ProjectRuleState(state);
                Assert.Equal(state == RuleFolderState.InSync, text.Length == 0);
                Assert.DoesNotContain("Chưa rõ tình trạng", text);
            }
        }

        [Fact]
        public async Task CreateThenBind_ShowsTheProjectLine_AndTheSwitchIsTheOneTheAssistantReads()
        {
            using (var rig = new Rig())
            {
                rig.Panel.SetActiveFile(rig.File);
                rig.Panel.IsOpen = true;
                await rig.Create("Nhà A");
                Assert.Equal("Đã tạo dự án «Nhà A».", rig.Panel.Message);
                Assert.True(rig.Panel.CanBind);
                Assert.False(rig.Panel.HasActiveProject);

                rig.Panel.BindCommand.Execute(null);
                await rig.Panel.IdleAsync();
                Assert.Equal("Dự án: Nhà A", rig.Panel.ActiveLine);
                Assert.True(rig.Panel.ApplyRules);
                Assert.True(rig.Panel.CanUnbind);
                ProjectRowViewModel row = Assert.Single(rig.Panel.Projects);
                Assert.Equal("1 file Revit đã gắn", row.BoundText);
                Assert.Equal(ChatTexts.ProjectFolderOk, row.FolderText);

                rig.Box.Rules.Create(rig.Box.Store.Load()[0].Id, "Quy chuẩn", "Tường ngoài 220");
                rig.Session.SetActiveFile(rig.File);
                Assert.NotNull(rig.Session.Outline());
                Assert.True(rig.Session.MustReadRulesFirst());

                rig.Panel.ApplyRules = false;
                await rig.Panel.IdleAsync();
                Assert.False(rig.Panel.ApplyRules);
                Assert.Null(rig.Session.Outline());
                Assert.False(rig.Session.MustReadRulesFirst());

                rig.Panel.UnbindCommand.Execute(null);
                await rig.Panel.IdleAsync();
                Assert.False(rig.Panel.HasActiveProject);
            }
        }

        [Fact]
        public async Task UnsavedFile_CannotBeBound_AndRefusedFoldersSayWhy()
        {
            using (var rig = new Rig())
            {
                rig.Panel.SetActiveFile(ProjectSandbox.Identity(null));
                await rig.Create("A");
                Assert.False(rig.Panel.CanBind);
                Assert.Equal(ChatTexts.ProjectBindNeedsSave, rig.Panel.BindHint);

                rig.Picker.Folder = Path.Combine(rig.Box.Root, "khong-co");
                rig.Panel.PickFolderCommand.Execute(null);
                rig.Panel.NewName = "B";
                rig.Panel.CreateCommand.Execute(null);
                await rig.Panel.IdleAsync();
                Assert.True(rig.Panel.IsError);
                Assert.Equal(ChatTexts.ProjectErrorText(ProjectError.FolderUnavailable), rig.Panel.Message);
                Assert.Equal("B", rig.Panel.NewName); // giữ chữ khách đã gõ
            }
        }

        [Fact]
        public async Task DoubleClickAndClosingThePanelWhileChecking_CreateExactlyOneProject()
        {
            using (var rig = new Rig(queued: true))
            {
                rig.Picker.Folder = rig.Box.Folder;
                rig.Panel.IsOpen = true;
                rig.Panel.PickFolderCommand.Execute(null);
                rig.Panel.NewName = "A";
                rig.Panel.CreateCommand.Execute(null);
                Assert.True(rig.Panel.IsBusy);
                Assert.Equal(ChatTexts.ProjectChecking, rig.Panel.BusyText);
                Assert.False(rig.Panel.CreateCommand.CanExecute(null));
                rig.Panel.CreateCommand.Execute(null);
                rig.Panel.IsOpen = false; // đóng bảng giữa lúc đang kiểm tra
                await rig.Drain();
                Assert.False(rig.Panel.IsBusy);
                Assert.Single(rig.Box.Store.Load());
                Assert.False(rig.Panel.IsOpen);
            }
        }

        [Fact]
        public async Task RemoveAndRuleDelete_AskFirst_AndKeepEverythingInTheCustomersFolder()
        {
            using (var rig = new Rig())
            {
                await rig.Create("A");
                rig.Panel.NewRuleCommand.Execute(null);
                rig.Panel.EditorName = "Quy chuẩn";
                rig.Panel.EditorText = "Cao tầng 3600";
                rig.Panel.SaveRuleCommand.Execute(null);
                await rig.Panel.IdleAsync();
                string inFolder = Path.Combine(rig.Box.Folder, "AIchatREVIT", "Quy chuẩn.md");
                Assert.True(File.Exists(inFolder));

                Assert.Single(rig.Panel.Rules).DeleteCommand.Execute(null);
                Assert.True(rig.Panel.HasConfirm);
                rig.Panel.ConfirmNoCommand.Execute(null);
                await rig.Panel.IdleAsync();
                Assert.Single(rig.Panel.Rules);
                rig.Panel.Rules[0].DeleteCommand.Execute(null);
                rig.Panel.ConfirmYesCommand.Execute(null);
                await rig.Panel.IdleAsync();
                Assert.Empty(rig.Panel.Rules);
                Assert.True(File.Exists(inFolder));

                rig.Panel.RemoveCommand.Execute(null);
                Assert.Single(rig.Box.Store.Load()); // chưa đồng ý thì chưa gỡ
                rig.Panel.ConfirmYesCommand.Execute(null);
                await rig.Panel.IdleAsync();
                Assert.Empty(rig.Box.Store.Load());
                Assert.True(File.Exists(inFolder));
            }
        }

        [Fact]
        public async Task ExistingRuleFiles_AreOfferedWithPreview_AndOnlyTickedOnesImported()
        {
            using (var rig = new Rig())
            {
                rig.Box.Write("AIchatREVIT/Một.md", "[liên kết](http://x) **đậm**");
                rig.Box.Write("AIchatREVIT/Hai.md", "hai");
                await rig.Create("A");
                Assert.Equal(2, rig.Panel.ImportRows.Count);
                Assert.All(rig.Panel.ImportRows, r => Assert.False(r.IsChosen));
                Assert.Empty(rig.Box.Store.Load()[0].RuleList);
                ProjectImportRowViewModel one = rig.Panel.ImportRows.Single(r => r.Name == "Một");
                Assert.Equal("[liên kết](http://x) **đậm**", one.Preview);
                one.IsChosen = true;
                rig.Panel.ImportCommand.Execute(null);
                await rig.Panel.IdleAsync();
                Assert.Equal("Một", Assert.Single(rig.Panel.Rules).Name);
                Assert.False(rig.Panel.HasImport);
            }
        }

        [Fact]
        public async Task IdeaCard_WritesIntoItsOwnProject_EvenAfterTheUserSwitchedFiles()
        {
            using (var rig = new Rig())
            {
                ProjectInfo a = rig.Box.Store.Create("A", rig.Box.Folder);
                ProjectInfo b = rig.Box.Store.Create("B", rig.Box.NewFolder("b"));
                ProjectIdentity other = ProjectSandbox.Identity("C:\\b.rvt", key: "other");
                rig.Box.Store.BindFile(b.Id, other);
                rig.Panel.SetActiveFile(rig.File);

                Assert.True(rig.Panel.Offer(Batch(a, "Tường 220", "Tường 220", "  Tường 220 ", "Sàn 150")));
                await rig.Panel.IdleAsync();
                ProjectIdeaCardViewModel card = Assert.Single(rig.Panel.IdeaCards);
                Assert.Equal(2, card.Ideas.Count);
                Assert.All(card.Ideas, i => Assert.False(i.IsChosen));
                Assert.False(card.AddCommand.CanExecute(null));

                rig.Panel.SetActiveFile(other);
                await rig.Panel.IdleAsync();
                card.Ideas[0].IsChosen = true;
                card.Ideas[0].Text = "Tường ngoài 220\nhai dòng";
                card.NewName = "Quy chuẩn";
                Assert.True(card.AddCommand.CanExecute(null));
                card.AddCommand.Execute(null);
                card.AddCommand.Execute(null); // bấm đúp
                await rig.Panel.IdleAsync();

                Assert.Empty(rig.Panel.IdeaCards);
                Assert.Empty(rig.Box.Store.Get(b.Id).RuleList);
                RuleInfo rule = Assert.Single(rig.Box.Store.Get(a.Id).RuleList);
                string text = rig.Box.Rules.Read(a.Id, rule.Id).Text;
                Assert.StartsWith("- Tường ngoài 220 hai dòng (Nguồn: hs.docx", text);
                Assert.Single(text.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries));
                Assert.Equal("Đã thêm 1 ý vào quy tắc «Quy chuẩn».", rig.Panel.AreaMessage);
            }
        }

        [Fact]
        public async Task Offer_ReturnsAtOnce_EvenWhenTheUiThreadNeverRuns_AndStopsAtTheCardLimit()
        {
            using (var rig = new Rig(queued: true))
            {
                ProjectInfo a = rig.Box.Store.Create("A", rig.Box.Folder);
                Task<bool> offer = Task.Run(() => rig.Panel.Offer(Batch(a, "x")));
                Assert.Same(offer, await Task.WhenAny(offer, Task.Delay(TimeSpan.FromSeconds(10))));
                Assert.True(await offer);
                Assert.Empty(rig.Panel.IdeaCards);
                for (int i = 1; i < ProjectLimits.MaxPendingIdeaCards; i++)
                {
                    Assert.True(rig.Panel.Offer(Batch(a, "x" + i)));
                }

                Assert.False(rig.Panel.Offer(Batch(a, "quá")));
                await rig.Drain();
                Assert.Equal(ProjectLimits.MaxPendingIdeaCards, rig.Panel.IdeaCards.Count);
                rig.Panel.IdeaCards[0].DismissCommand.Execute(null);
                Assert.True(rig.Panel.Offer(Batch(a, "lại được")));
                rig.Panel.Dispose();
                Assert.False(rig.Panel.Offer(Batch(a, "đã đóng")));
            }
        }

        [Fact]
        public async Task ChangedFolderCopy_ShowsBothTexts_AndNothingIsWrittenUntilTheUserChooses()
        {
            using (var rig = new Rig())
            {
                (ProjectInfo project, RuleInfo rule, string path) = rig.ProjectWithRule("bản add-in");
                File.WriteAllText(path, "bản thư mục");
                rig.Panel.SetActiveFile(rig.File);
                await rig.Panel.IdleAsync();
                ProjectConflictViewModel card = Assert.Single(rig.Panel.Conflicts);
                Assert.Equal("bản add-in", card.AddinText);
                Assert.Equal("bản thư mục", card.FolderText);
                Assert.Equal("bản add-in", rig.Box.Rules.Read(project.Id, rule.Id).Text);

                // Thư mục đổi tiếp sau lúc khách xem: không ghi gì, hiện lại thẻ với bản mới.
                File.WriteAllText(path, "bản thư mục mới");
                card.KeepAddinCommand.Execute(null);
                await rig.Panel.IdleAsync();
                Assert.Equal("bản thư mục mới", File.ReadAllText(path));
                ProjectConflictViewModel again = Assert.Single(rig.Panel.Conflicts);
                Assert.NotSame(card, again);
                Assert.Equal("bản thư mục mới", again.FolderText);
                Assert.Equal(ChatTexts.ProjectConflictAgain, again.Message);

                // Bản trong add-in đổi tiếp (phiên Revit khác lưu): cũng hiện lại.
                rig.Box.Rules.Save(project.Id, rule.Id, "add-in lần hai");
                File.WriteAllText(path, "bản thư mục mới");
                again.TakeFolderCommand.Execute(null);
                await rig.Panel.IdleAsync();
                Assert.Equal("add-in lần hai", rig.Box.Rules.Read(project.Id, rule.Id).Text);
                ProjectConflictViewModel third = Assert.Single(rig.Panel.Conflicts);
                Assert.Equal("add-in lần hai", third.AddinText);

                third.TakeFolderCommand.Execute(null);
                await rig.Panel.IdleAsync();
                Assert.Empty(rig.Panel.Conflicts);
                Assert.Equal("bản thư mục mới", rig.Box.Rules.Read(project.Id, rule.Id).Text);
            }
        }

        [Fact]
        public async Task SavingARuleThatChangedMeanwhile_KeepsTheTypedText_AndAsksToReload()
        {
            using (var rig = new Rig())
            {
                (ProjectInfo project, RuleInfo rule, string _) = rig.ProjectWithRule("một");
                rig.Panel.SetActiveFile(rig.File);
                await rig.Panel.IdleAsync();
                rig.Panel.Rules[0].EditCommand.Execute(null);
                await rig.Panel.IdleAsync();
                rig.Panel.EditorText = "khách đang gõ";
                rig.Box.Rules.Save(project.Id, rule.Id, "phiên khác");
                rig.Panel.SaveRuleCommand.Execute(null);
                await rig.Panel.IdleAsync();
                Assert.True(rig.Panel.IsEditorStale);
                Assert.Equal("khách đang gõ", rig.Panel.EditorText);
                Assert.False(rig.Panel.SaveRuleCommand.CanExecute(null));
                Assert.Equal("phiên khác", rig.Box.Rules.Read(project.Id, rule.Id).Text);
            }
        }

        [Fact]
        public async Task SaveAs_AsksInTheChat_AndBindsOnlyOnTheClick()
        {
            using (var rig = new Rig())
            {
                ProjectInfo a = rig.Box.Store.Create("A", rig.Box.Folder);
                rig.Box.Store.BindFile(a.Id, rig.File);
                ProjectIdentity copy = ProjectSandbox.Identity("C:\\du-an\\ban-moi.rvt");
                rig.Panel.OnSavedAs(rig.File, rig.File);
                rig.Panel.OnSavedAs(rig.File, copy);
                await rig.Panel.IdleAsync();
                ProjectSaveAsViewModel card = Assert.Single(rig.Panel.SaveAsCards);
                Assert.Null(rig.Box.Store.FindByFile(copy));
                card.YesCommand.Execute(null);
                await rig.Panel.IdleAsync();
                Assert.Empty(rig.Panel.SaveAsCards);
                Assert.Equal(a.Id, rig.Box.Store.FindByFile(copy)!.Id);

                rig.Panel.OnSavedAs(rig.File, copy); // đã gắn rồi thì không hỏi
                await rig.Panel.IdleAsync();
                Assert.Empty(rig.Panel.SaveAsCards);
            }
        }

        [Fact]
        public async Task SaveAsCard_DoesNotBindIntoAnotherProject_WhenTheOldFileMovedMeanwhile()
        {
            using (var rig = new Rig())
            {
                ProjectInfo a = rig.Box.Store.Create("A", rig.Box.Folder);
                ProjectInfo b = rig.Box.Store.Create("B", rig.Box.NewFolder("b"));
                rig.Box.Store.BindFile(a.Id, rig.File);
                ProjectIdentity copy = ProjectSandbox.Identity("C:\\du-an\\ban-moi.rvt");
                rig.Panel.OnSavedAs(rig.File, copy);
                await rig.Panel.IdleAsync();
                rig.Box.Store.UnbindFile(rig.File);
                rig.Box.Store.BindFile(b.Id, rig.File);
                Assert.Single(rig.Panel.SaveAsCards).YesCommand.Execute(null);
                await rig.Panel.IdleAsync();
                Assert.Null(rig.Box.Store.FindByFile(copy));
                Assert.Empty(rig.Panel.SaveAsCards);
                Assert.True(rig.Panel.HasAreaMessage);
            }
        }

        [Fact]
        public async Task TypedRuleText_IsNotThrownAway_BySelectingOrCreatingAnotherProject()
        {
            using (var rig = new Rig())
            {
                rig.Box.Store.Create("B", rig.Box.NewFolder("b"));
                await rig.Create("A");
                rig.Panel.NewRuleCommand.Execute(null);
                rig.Panel.EditorText = "đang gõ";
                rig.Panel.Projects.Single(p => p.Name == "B").SelectCommand.Execute(null);
                rig.Picker.Folder = rig.Box.NewFolder("c");
                rig.Panel.PickFolderCommand.Execute(null);
                rig.Panel.NewName = "C";
                rig.Panel.CreateCommand.Execute(null);
                await rig.Panel.IdleAsync();
                Assert.Equal("A", rig.Panel.SelectedName);
                Assert.Equal("đang gõ", rig.Panel.EditorText);
                Assert.Equal(2, rig.Box.Store.Load().Count);
            }
        }

        [Fact]
        public async Task DamagedList_OffersRestore_AfterAQuestion()
        {
            using (var rig = new Rig())
            {
                rig.Box.Store.Create("A", rig.Box.Folder);
                rig.Box.Store.Create("B", rig.Box.NewFolder("b"));
                File.WriteAllText(rig.Box.Locations.IndexFile, "{hỏng");
                rig.Panel.IsOpen = true;
                await rig.Panel.IdleAsync();
                Assert.True(rig.Panel.CanRestore);
                Assert.Equal(ChatTexts.ProjectErrorText(ProjectError.StoreDamaged), rig.Panel.Message);
                rig.Panel.RestoreCommand.Execute(null);
                rig.Panel.ConfirmYesCommand.Execute(null);
                await rig.Panel.IdleAsync();
                Assert.False(rig.Panel.CanRestore);
                Assert.NotEmpty(rig.Panel.Projects);
            }
        }

        [Fact]
        public void EscClosesOnlyTheProjectPanel_AndItIsOneOfThePanels()
        {
            using (var rig = new Rig())
            using (var chat = new ChatViewModel(new EchoBackend(), new InlineUiDispatcher()))
            {
                chat.AttachProjects(rig.Panel);
                chat.Help.IsOpen = true;
                rig.Panel.IsOpen = true;
                Assert.False(chat.Help.IsOpen);
                Assert.True(chat.HandleShortcut(ChatShortcutKey.Escape, false, false, false, false, false));
                Assert.False(rig.Panel.IsOpen);
                rig.Panel.IsOpen = true;
                chat.Help.IsOpen = true;
                Assert.False(rig.Panel.IsOpen);
            }
        }

        [Fact]
        public void Views_ShowDocumentTextAsPlainText_AndTheButtonSitsInTheToolbar()
        {
            foreach (string name in new[] { "ProjectArea.xaml", "ProjectPanelView.xaml" })
            {
                string xaml = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", name));
                Assert.DoesNotContain("MarkdownView", xaml);
                Assert.DoesNotContain("Hyperlink", xaml);
                Assert.DoesNotContain("IsDefault", xaml);
            }

            XDocument bar = XDocument.Load(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "SettingsBar.xaml"));
            Assert.Single(bar.Descendants(), e => e.Name.LocalName == "ProjectButton");
            string host = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "ChatPaneHost.cs"));
            Assert.True(host.IndexOf("ProjectHost.AttachPanel(viewModel", StringComparison.Ordinal) < host.IndexOf("_page = new ChatPane(", StringComparison.Ordinal));
        }

        private static ProjectIdeaBatch Batch(ProjectInfo project, params string[] ideas) =>
            new ProjectIdeaBatch(project.Id, project.Name, ideas.Select(t => new ProjectIdea(t, 1, "hs.docx", string.Empty, false)).ToList());

        private sealed class EchoBackend : AIchatREVIT.Agent.IChatBackend
        {
            public string ModeDescription => string.Empty;

            public Task RunTurnAsync(AIchatREVIT.Agent.ChatTurnRequest request, AIchatREVIT.Agent.IChatTurnSink sink, CancellationToken cancellationToken) =>
                Task.CompletedTask;

            public void ResetConversation()
            {
            }
        }

        private sealed class NoConsent : IProjectReadConsent
        {
            public bool Ask(ProjectReadQuestion question, CancellationToken cancel) => false;
        }

        private sealed class FakePicker : IProjectFolderPicker
        {
            public string? Folder { get; set; }

            public string? PickFolder() => Folder;
        }

        /// <summary>Luồng giao diện giả: chỉ chạy khi test gọi <see cref="Rig.Drain"/>.</summary>
        private sealed class QueuedDispatcher : IUiDispatcher
        {
            public readonly Queue<Action> Actions = new Queue<Action>();

            public void Post(Action action)
            {
                lock (Actions)
                {
                    Actions.Enqueue(action);
                }
            }
        }

        private sealed class Rig : IDisposable
        {
            private readonly QueuedDispatcher? _queue;

            public Rig(bool queued = false)
            {
                _queue = queued ? new QueuedDispatcher() : null;
                Session = new ProjectSession(Box.Store, new ProjectDocumentReader(), new NoConsent());
                Panel = new ProjectPanelViewModel(Session, (IUiDispatcher?)_queue ?? new InlineUiDispatcher(), Picker);
                File = ProjectSandbox.Identity("C:\\du-an\\mo-hinh.rvt");
            }

            public ProjectSandbox Box { get; } = new ProjectSandbox();

            public FakePicker Picker { get; } = new FakePicker();

            public ProjectSession Session { get; }

            public ProjectPanelViewModel Panel { get; }

            public ProjectIdentity File { get; }

            public async Task Create(string name)
            {
                Picker.Folder = Box.Folder;
                Panel.PickFolderCommand.Execute(null);
                Panel.NewName = name;
                Panel.CreateCommand.Execute(null);
                await Panel.IdleAsync();
            }

            public (ProjectInfo, RuleInfo, string) ProjectWithRule(string text)
            {
                ProjectInfo project = Box.Store.Create("A", Box.Folder);
                Box.Store.BindFile(project.Id, File);
                RuleInfo rule = Box.Rules.Create(project.Id, "Quy chuẩn", text).Rule;
                return (project, rule, Path.Combine(Box.Folder, "AIchatREVIT", "Quy chuẩn.md"));
            }

            /// <summary>Chạy hết việc nền và việc đã gửi về "luồng giao diện".</summary>
            public async Task Drain()
            {
                while (true)
                {
                    await Panel.IdleAsync();
                    Action? next = null;
                    if (_queue != null)
                    {
                        lock (_queue.Actions)
                        {
                            next = _queue.Actions.Count > 0 ? _queue.Actions.Dequeue() : null;
                        }
                    }

                    if (next == null)
                    {
                        return;
                    }

                    next();
                }
            }

            public void Dispose()
            {
                Panel.Dispose();
                Box.Dispose();
            }
        }
    }
}
