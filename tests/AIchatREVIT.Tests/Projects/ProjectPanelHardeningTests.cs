using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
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
    /// <summary>TM4 test độc lập: các đường làm hỏng bảng "Dự án" và thẻ.</summary>
    public sealed class ProjectPanelHardeningTests
    {
        /// <summary>Chữ "tag" (U+E0041…) không nhìn thấy được, mỗi chữ là một cặp surrogate nên lọc theo từng ký tự bỏ sót.</summary>
        private static readonly string Smuggled = char.ConvertFromUtf32(0xE0064) + char.ConvertFromUtf32(0xE0065) + char.ConvertFromUtf32(0xE006C);

        [Fact]
        public async Task HiddenCharacters_NeverReachTheCardOrTheRuleFile()
        {
            using (var rig = new Rig())
            {
                ProjectInfo a = rig.Box.Store.Create("A", rig.Box.Folder);
                Assert.True(rig.Panel.Offer(Batch(a, "Tường" + Smuggled + " 220\u202E\u0007" + char.ConvertFromUtf32(0xE0100))));
                await rig.Drain();
                ProjectIdeaCardViewModel card = Assert.Single(rig.Panel.IdeaCards);
                Assert.Equal("Tường 220", card.Ideas[0].Text);
                card.Ideas[0].IsChosen = true;
                card.Ideas[0].Text += Smuggled; // khách dán chữ có ký tự ẩn
                card.NewName = "Q";
                card.AddCommand.Execute(null);
                await rig.Drain();
                string text = rig.Box.Rules.Read(a.Id, rig.Box.Store.Get(a.Id).RuleList.Single().Id).Text;
                Assert.DoesNotContain(text, c => char.IsSurrogate(c) || c == '\u202E' || c == '\u0007');
                Assert.StartsWith("- Tường 220 (", text);
            }
        }

        [Fact]
        public async Task ChosenRuleDisappearing_DoesNotSilentlyMoveTheCardToAnotherRule()
        {
            using (var rig = new Rig())
            {
                ProjectInfo a = rig.Box.Store.Create("A", rig.Box.Folder);
                RuleInfo one = rig.Box.Rules.Create(a.Id, "Một", "1").Rule;
                RuleInfo two = rig.Box.Rules.Create(a.Id, "Hai", "2").Rule;
                rig.Panel.Offer(Batch(a, "x"));
                await rig.Drain();
                ProjectIdeaCardViewModel card = Assert.Single(rig.Panel.IdeaCards);
                card.Target = card.Targets.Single(t => t.Id == two.Id);
                card.Ideas[0].IsChosen = true;
                rig.Box.Rules.Delete(a.Id, two.Id); // phiên Revit khác xoá
                rig.Panel.Refresh();
                await rig.Drain();
                Assert.True(card.IsNewTarget);
                Assert.False(card.CanAdd);
                Assert.Equal(ChatTexts.ProjectIdeasTargetGone, card.Message);
                card.AddCommand.Execute(null);
                await rig.Drain();
                Assert.Equal("1", rig.Box.Rules.Read(a.Id, one.Id).Text);
            }
        }

        [Fact]
        public async Task IdeaCard_PrefillsTheNewRuleName_AndSaysWhatIsMissing()
        {
            using (var rig = new Rig())
            {
                ProjectInfo a = rig.Box.Store.Create("A", rig.Box.Folder);
                rig.Panel.Offer(Batch(a, "x"));
                await rig.Drain();
                ProjectIdeaCardViewModel card = Assert.Single(rig.Panel.IdeaCards);
                Assert.True(card.IsNewTarget);
                Assert.Equal("Quy tắc dự án", card.NewName);
                Assert.Equal(ChatTexts.ProjectIdeasNeedTick, card.MissingText);
                card.Ideas[0].IsChosen = true;
                Assert.False(card.HasMissing);
                Assert.True(card.AddCommand.CanExecute(null));
                card.NewName = "  ";
                Assert.Equal(ChatTexts.ProjectIdeasNeedName, card.MissingText);

                // Tên mặc định đã có: báo trùng tên, thẻ còn nguyên.
                card.NewName = ChatTexts.ProjectIdeasDefaultRuleName;
                rig.Box.Rules.Create(a.Id, ChatTexts.ProjectIdeasDefaultRuleName, "cũ");
                card.AddCommand.Execute(null);
                await rig.Drain();
                Assert.Equal(ChatTexts.ProjectErrorText(ProjectError.NameTaken), card.Message);
                Assert.Single(rig.Panel.IdeaCards);
            }
        }

        [Fact]
        public async Task RenamingTheProject_UpdatesTheNameOnOpenCards()
        {
            using (var rig = new Rig())
            {
                (ProjectInfo project, RuleInfo _, string path) = rig.ProjectWithRule("một");
                File.WriteAllText(path, "hai");
                rig.Panel.SetActiveFile(rig.File);
                rig.Panel.Offer(Batch(project, "x"));
                rig.Panel.OnSavedAs(rig.File, ProjectSandbox.Identity("C:\\du-an\\moi.rvt"));
                await rig.Drain();
                rig.Box.Store.Rename(project.Id, "Nhà Mới");
                rig.Panel.Refresh();
                await rig.Drain();
                Assert.Contains("Nhà Mới", Assert.Single(rig.Panel.IdeaCards).Title);
                Assert.Contains("Nhà Mới", Assert.Single(rig.Panel.SaveAsCards).Question);
                Assert.Contains("Nhà Mới", Assert.Single(rig.Panel.Conflicts).Name);
                rig.Panel.SaveAsCards[0].YesCommand.Execute(null);
                await rig.Drain();
                Assert.Contains("Nhà Mới", rig.Panel.AreaMessage);
            }
        }

        [Fact]
        public async Task RuleOpenedForOneProject_DoesNotAppearUnderAnotherSelectedMeanwhile()
        {
            using (var rig = new Rig(queued: true))
            {
                (ProjectInfo a, RuleInfo _, string _) = rig.ProjectWithRule("của A");
                rig.Box.Store.Create("B", rig.Box.NewFolder("b"));
                rig.Panel.SetActiveFile(rig.File);
                await rig.Drain();
                rig.Panel.Rules[0].EditCommand.Execute(null);
                rig.Panel.Projects.Single(p => p.Name == "B").SelectCommand.Execute(null); // đổi dự án khi đang đọc
                await rig.Drain();
                Assert.Equal("B", rig.Panel.SelectedName);
                Assert.False(rig.Panel.IsEditing);
            }
        }

        [Fact]
        public async Task NewRuleOrEditAnotherRule_DoesNotThrowAwayTypedText()
        {
            using (var rig = new Rig())
            {
                (ProjectInfo a, RuleInfo _, string _) = rig.ProjectWithRule("một");
                rig.Box.Rules.Create(a.Id, "Khác", "khác");
                rig.Panel.SetActiveFile(rig.File);
                await rig.Drain();
                rig.Panel.Rules[0].EditCommand.Execute(null);
                await rig.Drain();
                rig.Panel.EditorText = "đang gõ";
                rig.Panel.Rules[1].EditCommand.Execute(null);
                await rig.Drain();
                rig.Panel.NewRuleCommand.Execute(null);
                await rig.Drain();
                Assert.Equal("đang gõ", rig.Panel.EditorText);
                Assert.Equal(ChatTexts.ProjectRuleFinishEditing, rig.Panel.Message);

                // Chưa sửa gì thì mở quy tắc khác được ngay.
                rig.Panel.CancelEditCommand.Execute(null);
                rig.Panel.Rules[0].EditCommand.Execute(null);
                await rig.Drain();
                rig.Panel.Rules[1].EditCommand.Execute(null);
                await rig.Drain();
                Assert.Equal("khác", rig.Panel.EditorText);
            }
        }

        [Fact]
        public async Task TextTypedWhileTheSaveIsRunning_IsKept()
        {
            using (var rig = new Rig(queued: true))
            {
                (ProjectInfo a, RuleInfo _, string _) = rig.ProjectWithRule("một");
                rig.Panel.SetActiveFile(rig.File);
                await rig.Drain();
                rig.Panel.NewRuleCommand.Execute(null);
                rig.Panel.EditorName = "Mới";
                rig.Panel.EditorText = "đã lưu";
                rig.Panel.SaveRuleCommand.Execute(null);
                rig.Panel.EditorText = "đã lưu, gõ thêm";
                await rig.Drain();
                Assert.True(rig.Panel.IsEditing);
                Assert.Equal("đã lưu, gõ thêm", rig.Panel.EditorText);
                Assert.False(rig.Panel.IsEditingNew);
                rig.Panel.SaveRuleCommand.Execute(null); // lưu tiếp vào đúng quy tắc vừa tạo, không báo "đã đổi"
                await rig.Drain();
                Assert.False(rig.Panel.IsEditing);
                RuleInfo made = rig.Box.Store.Get(a.Id).RuleList.Single(r => r.Name == "Mới");
                Assert.Equal("đã lưu, gõ thêm", rig.Box.Rules.Read(a.Id, made.Id).Text);
            }
        }

        [Fact]
        public async Task ImportRowsAndQuestions_AreDroppedWhenTheSelectionMoves()
        {
            using (var rig = new Rig())
            {
                (ProjectInfo a, RuleInfo _, string _) = rig.ProjectWithRule("một");
                ProjectInfo b = rig.Box.Store.Create("B", rig.Box.NewFolder("b"));
                rig.Box.Write("AIchatREVIT/Lạ.md", "lạ");
                rig.Panel.SetActiveFile(rig.File);
                await rig.Drain();
                rig.Panel.FindRulesCommand.Execute(null);
                await rig.Drain();
                Assert.True(rig.Panel.HasImport);
                rig.Panel.Rules[0].DeleteCommand.Execute(null);
                Assert.True(rig.Panel.HasConfirm);

                // Tạo dự án bằng thư mục của B: bảng chuyển sang B, việc đang chờ của A phải biến mất.
                rig.Picker.Folder = b.Folder;
                rig.Panel.PickFolderCommand.Execute(null);
                rig.Panel.NewName = "C";
                rig.Panel.CreateCommand.Execute(null);
                await rig.Drain();
                Assert.Equal("B", rig.Panel.SelectedName);
                Assert.False(rig.Panel.HasImport);
                Assert.False(rig.Panel.HasConfirm);
                rig.Panel.ConfirmYesCommand.Execute(null);
                await rig.Drain();
                Assert.Single(rig.Box.Store.Get(a.Id).RuleList);
            }
        }

        [Fact]
        public async Task UnreadableFolderFile_SaysSo_AndCannotBeTaken()
        {
            using (var rig = new Rig())
            {
                (ProjectInfo _, RuleInfo _, string path) = rig.ProjectWithRule("một");
                File.WriteAllText(path, new string('a', (ProjectLimits.MaxRuleChars * 4) + 100));
                rig.Panel.SetActiveFile(rig.File);
                await rig.Drain();
                ProjectConflictViewModel card = Assert.Single(rig.Panel.Conflicts);
                Assert.Equal(ChatTexts.ProjectConflictFolderUnreadable, card.FolderText);
                Assert.False(card.TakeFolderCommand.CanExecute(null));
                Assert.True(card.KeepAddinCommand.CanExecute(null));
            }
        }

        [Fact]
        public async Task HiddenCharactersInAFileCopy_AreShownToTheUser()
        {
            using (var rig = new Rig())
            {
                (ProjectInfo _, RuleInfo _, string path) = rig.ProjectWithRule("một");
                File.WriteAllText(path, "hai\u202E" + Smuggled + "\r\n\tba");
                rig.Panel.SetActiveFile(rig.File);
                await rig.Drain();
                Assert.Equal("hai\uFFFD\uFFFD\uFFFD\uFFFD\n\tba", Assert.Single(rig.Panel.Conflicts).FolderText.Replace("\r\n", "\n"));
            }
        }

        [Fact]
        public async Task Later_IsRememberedOnFileSwitches_AndShownAgainWhenThePanelOpens()
        {
            using (var rig = new Rig())
            {
                (ProjectInfo _, RuleInfo _, string path) = rig.ProjectWithRule("một");
                File.WriteAllText(path, "hai");
                rig.Panel.SetActiveFile(rig.File);
                await rig.Drain();
                Assert.Single(rig.Panel.Conflicts).LaterCommand.Execute(null);
                for (int i = 0; i < 3; i++)
                {
                    rig.Panel.SetActiveFile(ProjectSandbox.Identity("C:\\khac.rvt", key: "k2"));
                    await rig.Drain();
                    rig.Panel.SetActiveFile(rig.File);
                    await rig.Drain();
                }

                Assert.Empty(rig.Panel.Conflicts);
                File.WriteAllText(path, "ba"); // đổi tiếp thì hỏi lại
                rig.Panel.SetActiveFile(ProjectSandbox.Identity("C:\\khac.rvt", key: "k2"));
                rig.Panel.SetActiveFile(rig.File);
                await rig.Drain();
                Assert.Single(rig.Panel.Conflicts).LaterCommand.Execute(null);
                rig.Panel.IsOpen = true; // khách chủ động mở bảng
                await rig.Drain();
                Assert.Single(rig.Panel.Conflicts);
            }
        }

        [Fact]
        public async Task KeepingTheAddinCopy_DoesNotLockTheEditor_TakingTheFolderCopySaysWhy()
        {
            foreach (bool take in new[] { false, true })
            {
                using (var rig = new Rig())
                {
                    (ProjectInfo _, RuleInfo _, string path) = rig.ProjectWithRule("một");
                    rig.Panel.SetActiveFile(rig.File);
                    await rig.Drain();
                    rig.Panel.Rules[0].EditCommand.Execute(null);
                    await rig.Drain();
                    File.WriteAllText(path, "hai");
                    rig.Panel.IsOpen = true;
                    await rig.Drain();
                    ProjectConflictViewModel card = Assert.Single(rig.Panel.Conflicts);
                    (take ? card.TakeFolderCommand : card.KeepAddinCommand).Execute(null);
                    await rig.Drain();
                    Assert.Empty(rig.Panel.Conflicts);
                    Assert.Equal(take, rig.Panel.IsEditorStale);
                    if (take)
                    {
                        Assert.Equal(ChatTexts.ProjectRuleStale, rig.Panel.Message);
                    }
                }
            }
        }

        [Fact]
        public async Task StaleCheckResult_CannotBringBackTheOldCard_OrEatTheChangedMessage()
        {
            using (var rig = new Rig(queued: true))
            {
                (ProjectInfo _, RuleInfo _, string path) = rig.ProjectWithRule("một");
                File.WriteAllText(path, "hai");
                rig.Panel.SetActiveFile(rig.File);
                await rig.Drain();
                ProjectConflictViewModel card = Assert.Single(rig.Panel.Conflicts);
                rig.Panel.IsOpen = true; // lần kiểm mới đang chạy, kết quả (bản "hai") chờ trong hàng
                await rig.Panel.IdleAsync();
                File.WriteAllText(path, "ba");
                card.TakeFolderCommand.Execute(null); // bị từ chối vì đã đổi
                await rig.Panel.IdleAsync();
                rig.RunLastFirst(); // lời từ chối tới trước kết quả kiểm cũ
                Assert.Empty(rig.Panel.Conflicts);
                rig.RunNext();
                Assert.DoesNotContain(rig.Panel.Conflicts, c => c.FolderText == "hai");
                await rig.Drain();
                ProjectConflictViewModel fresh = Assert.Single(rig.Panel.Conflicts);
                Assert.Equal("ba", fresh.FolderText);
                Assert.Equal(ChatTexts.ProjectConflictAgain, fresh.Message);
            }
        }

        [Fact]
        public async Task SaveAsButton_IsDisabledWhileAnotherJobRuns()
        {
            using (var rig = new Rig(queued: true))
            {
                (ProjectInfo _, RuleInfo _, string _) = rig.ProjectWithRule("một");
                rig.Panel.OnSavedAs(rig.File, ProjectSandbox.Identity("C:\\du-an\\moi.rvt"));
                await rig.Drain();
                ProjectSaveAsViewModel card = Assert.Single(rig.Panel.SaveAsCards);
                rig.Panel.SetActiveFile(rig.File);
                await rig.Drain();
                rig.Panel.RenameText = "Khác";
                rig.Panel.RenameCommand.Execute(null);
                Assert.False(card.YesCommand.CanExecute(null));
                await rig.Drain();
                Assert.True(card.YesCommand.CanExecute(null));
            }
        }

        [Fact]
        public async Task SwitchThatCannotBeSaved_IsReportedEvenWithThePanelClosed()
        {
            using (var rig = new Rig())
            {
                rig.ProjectWithRule("một");
                rig.Panel.SetActiveFile(rig.File);
                await rig.Drain();
                File.WriteAllText(rig.Box.Locations.IndexFile, "{hỏng");
                rig.Panel.ApplyRules = false;
                await rig.Drain();
                Assert.Equal(ChatTexts.ProjectErrorText(ProjectError.StoreDamaged), rig.Panel.AreaMessage);
            }
        }

        [Fact]
        public async Task SwitchingViewsInsideTheSameFile_DoesNoWork()
        {
            using (var rig = new Rig(queued: true))
            {
                rig.ProjectWithRule("một");
                rig.Panel.SetActiveFile(rig.File);
                rig.Panel.IsOpen = true;
                await rig.Drain();
                for (int i = 0; i < 100; i++)
                {
                    rig.Panel.SetActiveFile(ProjectSandbox.Identity("C:\\du-an\\mo-hinh.rvt"));
                }

                await rig.Panel.IdleAsync();
                Assert.Equal(0, rig.Queued);
            }
        }

        [Fact]
        public async Task HungFolder_NeverBlocksTheCallingThread()
        {
            using (var box = new ProjectSandbox())
            using (var release = new ManualResetEventSlim())
            {
                bool hang = false;
                var cloud = new CloudFolders(realPath: path =>
                {
                    if (Volatile.Read(ref hang))
                    {
                        release.Wait(TimeSpan.FromSeconds(120));
                    }

                    return path;
                });
                var store = new ProjectStore(box.Locations, TimeSpan.FromSeconds(90), cloud);
                ProjectInfo a = store.Create("A", box.Folder);
                var file = ProjectSandbox.Identity("C:\\du-an\\mo-hinh.rvt");
                store.BindFile(a.Id, file);
                new ProjectRuleStore(store).Create(a.Id, "Q", "q");
                Volatile.Write(ref hang, true);
                var session = new ProjectSession(store, new ProjectDocumentReader(), new NoConsent());
                var picker = new FakePicker { Folder = box.NewFolder("treo") };
                var panel = new ProjectPanelViewModel(session, new InlineUiDispatcher(), picker);
                try
                {
                    var watch = Stopwatch.StartNew();
                    panel.SetActiveFile(file);
                    panel.IsOpen = true;
                    panel.PickFolderCommand.Execute(null);
                    panel.NewName = "B";
                    panel.CreateCommand.Execute(null);
                    Assert.True(panel.Offer(Batch(a, "x")));
                    panel.IsOpen = false;
                    panel.SetActiveFile(ProjectSandbox.Identity("C:\\khac.rvt", key: "k2"));
                    Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), watch.Elapsed.ToString());
                    panel.Dispose(); // đóng khung chat giữa chừng
                }
                finally
                {
                    release.Set();
                }

                Task idle = panel.IdleAsync();
                Assert.Same(idle, await Task.WhenAny(idle, Task.Delay(TimeSpan.FromSeconds(60))));
            }
        }

        [Fact]
        public void EveryBindingInTheProjectViews_NamesARealMember_AndTwoWayTargetsHaveASetter()
        {
            XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
            Assembly core = typeof(ProjectPanelViewModel).Assembly;
            var binding = new Regex(@"^\{Binding(?:\s+([^,}=]+))?(?=[,}\s])(.*)\}$", RegexOptions.CultureInvariant);
            var twoWayByDefault = new[] { "TextBox.Text", "CheckBox.IsChecked", "ToggleButton.IsChecked", "ComboBox.SelectedItem" };
            var problems = new List<string>();
            int checkedCount = 0;
            foreach (string file in new[] { "ProjectArea.xaml", "ProjectPanelView.xaml", "ProjectButton.xaml" })
            {
                XDocument doc = XDocument.Load(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", file));
                foreach (XElement element in doc.Descendants())
                {
                    XElement? template = element.AncestorsAndSelf().FirstOrDefault(e => e.Name.LocalName == "DataTemplate");
                    string? dataType = (string?)template?.Attribute("DataType");
                    if (template != null && dataType == null)
                    {
                        continue; // dòng chữ trần (BoundFileNames)
                    }

                    string typeName = dataType == null ? nameof(ProjectPanelViewModel) : Regex.Match(dataType, @"vm:(\w+)").Groups[1].Value;
                    Type type = core.GetType("AIchatREVIT.Chat.ViewModels." + typeName, true)!;
                    foreach (XAttribute attribute in element.Attributes())
                    {
                        Match match = binding.Match(attribute.Value);
                        if (!match.Success || !match.Groups[1].Success)
                        {
                            continue;
                        }

                        checkedCount++;
                        string path = match.Groups[1].Value.Trim();
                        PropertyInfo? property = type.GetProperty(path, BindingFlags.Instance | BindingFlags.Public);
                        string where = file + ": " + element.Name.LocalName + "." + attribute.Name.LocalName + " → " + type.Name + "." + path;
                        if (property == null || property.GetGetMethod() == null)
                        {
                            problems.Add("không có: " + where);
                            continue;
                        }

                        bool twoWay = match.Groups[2].Value.Contains("Mode=TwoWay")
                            || (!match.Groups[2].Value.Contains("Mode=OneWay") && twoWayByDefault.Contains(element.Name.LocalName + "." + attribute.Name.LocalName));
                        if (twoWay && property.GetSetMethod() == null)
                        {
                            problems.Add("TwoWay vào thuộc tính chỉ đọc: " + where);
                        }
                    }
                }
            }

            Assert.True(checkedCount > 60, checkedCount.ToString());
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }

        private static ProjectIdeaBatch Batch(ProjectInfo project, params string[] ideas) =>
            new ProjectIdeaBatch(project.Id, project.Name, ideas.Select(t => new ProjectIdea(t, 1, "hs.docx", string.Empty, false)).ToList());

        private sealed class NoConsent : IProjectReadConsent
        {
            public bool Ask(ProjectReadQuestion question, CancellationToken cancel) => false;
        }

        private sealed class FakePicker : IProjectFolderPicker
        {
            public string? Folder { get; set; }

            public string? PickFolder() => Folder;
        }

        private sealed class ListDispatcher : IUiDispatcher
        {
            public readonly List<Action> Actions = new List<Action>();

            public void Post(Action action)
            {
                lock (Actions)
                {
                    Actions.Add(action);
                }
            }
        }

        private sealed class Rig : IDisposable
        {
            private readonly ListDispatcher? _queue;

            public Rig(bool queued = false)
            {
                _queue = queued ? new ListDispatcher() : null;
                var session = new ProjectSession(Box.Store, new ProjectDocumentReader(), new NoConsent());
                Panel = new ProjectPanelViewModel(session, (IUiDispatcher?)_queue ?? new InlineUiDispatcher(), Picker);
                File = ProjectSandbox.Identity("C:\\du-an\\mo-hinh.rvt");
            }

            public ProjectSandbox Box { get; } = new ProjectSandbox();

            public FakePicker Picker { get; } = new FakePicker();

            public ProjectPanelViewModel Panel { get; }

            public ProjectIdentity File { get; }

            public int Queued => _queue!.Actions.Count;

            public (ProjectInfo, RuleInfo, string) ProjectWithRule(string text)
            {
                ProjectInfo project = Box.Store.Create("A", Box.Folder);
                Box.Store.BindFile(project.Id, File);
                RuleInfo rule = Box.Rules.Create(project.Id, "Quy chuẩn", text).Rule;
                return (project, rule, Path.Combine(Box.Folder, "AIchatREVIT", "Quy chuẩn.md"));
            }

            public void RunNext() => Run(0);

            public void RunLastFirst() => Run(_queue!.Actions.Count - 1);

            public async Task Drain()
            {
                while (true)
                {
                    await Panel.IdleAsync();
                    if (_queue == null || _queue.Actions.Count == 0)
                    {
                        return;
                    }

                    Run(0);
                }
            }

            public void Dispose()
            {
                Panel.Dispose();
                Box.Dispose();
            }

            private void Run(int index)
            {
                Action next;
                lock (_queue!.Actions)
                {
                    next = _queue.Actions[index];
                    _queue.Actions.RemoveAt(index);
                }

                next();
            }
        }
    }
}
