using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Mcp;
using AIchatREVIT.Json;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tools.Core;
using AIchatREVIT.Tests.Tools;
using Xunit;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>TM4: các điểm nhỏ còn lại sau test độc lập.</summary>
    public sealed class ProjectPanelLeftoverTests
    {
        [Fact]
        public void FolderDialogThatCannotOpen_SaysSo_ButCancelStaysQuiet()
        {
            using (var rig = new Rig())
            {
                rig.Panel.PickFolderCommand.Execute(null); // khách bấm Huỷ
                Assert.False(rig.Panel.HasMessage);
                rig.Picker.Fail = true;
                rig.Panel.PickFolderCommand.Execute(null);
                Assert.True(rig.Panel.IsError);
                Assert.Equal(ChatTexts.ProjectFolderPickerFailed, rig.Panel.Message);
            }
        }

        [Fact]
        public async Task SavingAsTwiceBeforeAnswering_StillAsksForTheLastFile()
        {
            using (var rig = new Rig())
            {
                ProjectInfo a = rig.Box.Store.Create("A", rig.Box.Folder);
                rig.Box.Store.BindFile(a.Id, rig.File);
                ProjectIdentity b = ProjectSandbox.Identity("C:\\du-an\\b.rvt");
                ProjectIdentity c = ProjectSandbox.Identity("C:\\du-an\\c.rvt");
                rig.Panel.OnSavedAs(rig.File, b);
                rig.Panel.OnSavedAs(b, c); // trước cả khi thẻ đầu kịp hiện
                await rig.Panel.IdleAsync();
                ProjectSaveAsViewModel last = Assert.Single(rig.Panel.SaveAsCards, x => x.Question.Contains("c.rvt"));
                last.YesCommand.Execute(null);
                await rig.Panel.IdleAsync();
                Assert.Equal(a.Id, rig.Box.Store.FindByFile(c)!.Id);
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task DeletingOrRemoving_WithUnsavedText_SaysTheTextWillBeLost(bool deleteRule)
        {
            using (var rig = new Rig())
            {
                await rig.ProjectWithRule("một");
                rig.Panel.Rules[0].EditCommand.Execute(null);
                await rig.Panel.IdleAsync();
                void Press()
                {
                    if (deleteRule)
                    {
                        rig.Panel.Rules[0].DeleteCommand.Execute(null);
                    }
                    else
                    {
                        rig.Panel.RemoveCommand.Execute(null);
                    }
                }

                Press();
                Assert.DoesNotContain(ChatTexts.ProjectConfirmLosesText, rig.Panel.ConfirmText);
                rig.Panel.EditorText = "đang gõ"; // gõ cả sau khi câu hỏi đã hiện
                Assert.EndsWith(ChatTexts.ProjectConfirmLosesText, rig.Panel.ConfirmText);
                rig.Panel.ConfirmNoCommand.Execute(null);
                Press();
                Assert.EndsWith(ChatTexts.ProjectConfirmLosesText, rig.Panel.ConfirmText);
            }
        }

        [Fact]
        public async Task Editor_CountsHiddenCharacters_AndKeepsThem()
        {
            using (var rig = new Rig())
            {
                string text = "Tường\u202E 220" + char.ConvertFromUtf32(0xE0064) + "\nsàn";
                await rig.ProjectWithRule(text);
                rig.Panel.Rules[0].EditCommand.Execute(null);
                await rig.Panel.IdleAsync();
                Assert.Equal(ChatTexts.ProjectRuleHidden(2), rig.Panel.EditorHiddenText);
                Assert.Equal(text, rig.Panel.EditorText);
                rig.Panel.EditorText = "sạch";
                Assert.False(rig.Panel.HasEditorHidden);
            }
        }

        [Fact]
        public async Task IdeaCard_IsLockedWhileWriting()
        {
            using (var rig = new Rig())
            {
                ProjectInfo a = rig.Box.Store.Create("A", rig.Box.Folder);
                rig.Panel.Offer(new ProjectIdeaBatch(a.Id, a.Name, new[] { new ProjectIdea("một", 1, "a.txt", string.Empty, false) }));
                await rig.Panel.IdleAsync();
                ProjectIdeaCardViewModel card = Assert.Single(rig.Panel.IdeaCards);
                card.Ideas[0].IsChosen = true;
                using (rig.Box.Store.Lock()) // giữ lần ghi lại
                {
                    card.AddCommand.Execute(null);
                    Assert.True(card.IsBusy);
                    card.Ideas[0].Text = "gõ lúc đang ghi";
                    card.Ideas[0].IsChosen = false;
                    card.NewName = "tên khác";
                    Assert.Equal("một", card.Ideas[0].Text);
                    Assert.True(card.Ideas[0].IsChosen);
                    Assert.Equal(ChatTexts.ProjectIdeasDefaultRuleName, card.NewName);
                }

                await rig.Panel.IdleAsync();
                Assert.Empty(rig.Panel.IdeaCards);
            }
        }

        [Fact]
        public void BusyRevit_IsNotARefusal()
        {
            var broker = new ApprovalBroker(TimeSpan.FromMilliseconds(200));
            broker.Attach(new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero), () => true);
            var consent = new ApprovalProjectReadConsent(broker, () => throw new TimeoutException());
            Assert.Throws<ProjectPaneBusyException>(() => consent.Ask(new ProjectReadQuestion("A", new[] { "1. a" }, 0), CancellationToken.None));
        }

        [Fact]
        public async Task BusyRevit_ReadsNothing_AndTheAssistantMayAskAgainInTheSameTurn()
        {
            using (var rig = new Rig())
            {
                ProjectInfo a = rig.Box.Store.Create("A", rig.Box.Folder);
                rig.Box.Store.BindFile(a.Id, rig.File);
                rig.Box.Write("a.txt", "BÍ MẬT");
                rig.Session.SetActiveFile(rig.File);
                var provider = new ProjectToolProvider(new NoTools(), rig.Session, new RecordingCommandLog());
                ProjectTurn turn = rig.Session.StartReadingTurn(CancellationToken.None);
                async Task<McpToolResult> Call(string tool, string arguments) =>
                    await provider.CallToolAsync(tool, JsonParser.Parse(arguments), CancellationToken.None);

                McpToolResult listed = await Call("list_project_files", "{}");
                string id = JsonParser.Parse(listed.Text)["list_id"].AsString!;
                string read = "{\"list_id\":\"" + id + "\",\"numbers\":[1]}";

                rig.Consent.Busy = true;
                McpToolResult busy = await Call("read_project_files", read);
                Assert.True(busy.IsError);
                Assert.Contains("Revit is busy", busy.Text);
                Assert.DoesNotContain("BÍ MẬT", busy.Text);
                Assert.False(turn.Declined);

                rig.Consent.Busy = false;
                rig.Consent.Agree = true;
                McpToolResult again = await Call("read_project_files", read);
                Assert.False(again.IsError, again.Text);
                Assert.Contains("BÍ MẬT", again.Text);
                Assert.Equal(2, rig.Consent.Asked);
            }
        }

        private sealed class NoTools : IMcpToolProvider
        {
            public IReadOnlyList<McpToolDefinition> ListTools() => new McpToolDefinition[0];

            public Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellationToken) =>
                Task.FromResult(McpToolResult.Error("no"));
        }

        private sealed class Consent : IProjectReadConsent
        {
            public bool Busy;
            public bool Agree;
            public int Asked;

            public bool Ask(ProjectReadQuestion question, CancellationToken cancel)
            {
                Asked++;
                return Busy ? throw new ProjectPaneBusyException() : Agree;
            }
        }

        private sealed class Picker : IProjectFolderPicker
        {
            public bool Fail;

            public string? PickFolder() => Fail ? throw new InvalidOperationException("com") : null;
        }

        private sealed class Rig : IDisposable
        {
            public Rig()
            {
                Session = new ProjectSession(Box.Store, new ProjectDocumentReader(), Consent);
                Panel = new ProjectPanelViewModel(Session, new InlineUiDispatcher(), Picker);
            }

            public ProjectSandbox Box { get; } = new ProjectSandbox();

            public Consent Consent { get; } = new Consent();

            public Picker Picker { get; } = new Picker();

            public ProjectSession Session { get; }

            public ProjectPanelViewModel Panel { get; }

            public ProjectIdentity File { get; } = ProjectSandbox.Identity("C:\\du-an\\a.rvt");

            public async Task ProjectWithRule(string text)
            {
                ProjectInfo project = Box.Store.Create("A", Box.Folder);
                Box.Store.BindFile(project.Id, File);
                Box.Rules.Create(project.Id, "Một", text);
                Panel.SetActiveFile(File);
                await Panel.IdleAsync();
            }

            public void Dispose()
            {
                Panel.Dispose();
                Box.Dispose();
            }
        }
    }
}
