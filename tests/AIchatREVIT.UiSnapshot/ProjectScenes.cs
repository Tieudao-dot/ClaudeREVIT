using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows.Threading;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Chat.Theming;
using AIchatREVIT.Chat.ViewModels;

namespace AIchatREVIT.UiSnapshot
{
    /// <summary>TM4: bảng "Dự án", thẻ "Các ý rút ra" và thẻ hai bản quy tắc lệch, trên kho dự án trong thư mục tạm. Dữ liệu mẫu.</summary>
    internal static partial class Program
    {
        private static IEnumerable<Scene> ProjectScenes()
        {
            yield return PaneScene("40-du-an", "Bảng Dự án: danh sách, dự án đang chọn, quy tắc", PaneWidth, true, false, chat =>
            {
                chat.WaitAccount();
                ProjectPanelViewModel panel = SampleProject(chat, out _, out _);
                panel.IsOpen = true;
                Require(Renderer.PumpUntil(() => panel.Rules.Count == 1, StepTimeout), "project panel not shown");
            });
            yield return PaneScene("41-cac-y", "Thẻ Các ý rút ra", NarrowWidth, true, false, chat =>
            {
                chat.WaitAccount();
                ProjectPanelViewModel panel = SampleProject(chat, out ProjectInfo project, out _);
                panel.Offer(new ProjectIdeaBatch(project.Id, project.Name, new[]
                {
                    new ProjectIdea("Tường ngoài dày 220 mm", 1, "Thuyet-minh.docx", "mục 2", false),
                    new ProjectIdea("Cao độ tầng điển hình 3 300 mm", 2, "Ho-so.pdf", "Trang 4", true),
                }));
                Require(Renderer.PumpUntil(() => panel.IdeaCards.Count == 1 && panel.IdeaCards[0].Targets.Count == 2, StepTimeout), "idea card not shown");
            });
            yield return PaneScene("42-hai-ban-lech", "Thẻ Quy tắc trong thư mục đã đổi", PaneWidth, true, false, chat =>
            {
                chat.WaitAccount();
                ProjectPanelViewModel panel = SampleProject(chat, out _, out string ruleFile);
                File.WriteAllText(ruleFile, "Tường ngoài 200");
                panel.IsOpen = true;
                Require(Renderer.PumpUntil(() => panel.Conflicts.Count == 1, StepTimeout), "conflict card not shown");
                panel.IsOpen = false;
                panel.Conflicts[0].IsOpen = true;
            });
        }

        private static ProjectPanelViewModel SampleProject(ChatSetup chat, out ProjectInfo project, out string ruleFile)
        {
            string root = Path.Combine(Path.GetTempPath(), "aichatrevit-ui-" + Guid.NewGuid().ToString("N"));
            string folder = Path.Combine(root, "Ho so du an");
            Directory.CreateDirectory(folder);
            var store = new ProjectStore(new ProjectLocations(Path.Combine(root, "data")));
            project = store.Create("Nhà văn phòng", folder);
            ProjectIdentity file = ProjectIdentity.From(new DocumentFacts { RuntimeKey = "1", Title = "Mo-hinh", PathName = Path.Combine(root, "Mo-hinh.rvt") });
            store.BindFile(project.Id, file);
            new ProjectRuleStore(store).Create(project.Id, "Quy chuẩn", "Tường ngoài 220");
            ruleFile = Path.Combine(folder, ProjectRuleStore.FolderName, "Quy chuẩn.md");
            var session = new ProjectSession(store, new ProjectDocumentReader(), new DeclineRead());
            var panel = new ProjectPanelViewModel(session, new WpfUiDispatcher(Dispatcher.CurrentDispatcher), new NoFolder());
            chat.ViewModel.AttachProjects(panel);
            panel.SetActiveFile(file);
            Require(Renderer.PumpUntil(() => panel.HasActiveProject, StepTimeout), "project line not shown");
            return panel;
        }

        private sealed class DeclineRead : IProjectReadConsent
        {
            public bool Ask(ProjectReadQuestion question, CancellationToken cancel) => false;
        }

        private sealed class NoFolder : IProjectFolderPicker
        {
            public string? PickFolder() => null;
        }
    }
}
