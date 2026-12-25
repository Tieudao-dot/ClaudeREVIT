using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.TuDong
{
    /// <summary>Bài canh của công tắc "Tự động": không tick thì mọi thẻ vẫn hỏi; chỉ khung chat bật được.</summary>
    public sealed class AutoApprovalTests
    {
        /// <summary>Nơi hiện thẻ giả: đếm thẻ và luôn bấm nút từ chối.</summary>
        private sealed class Refusing : IApprovalSurface
        {
            public int Shown;

            public Task<ApprovalResponse>? Present(ApprovalRequest request, CancellationToken cancel)
            {
                Shown++;
                return Task.FromResult(new ApprovalResponse(request.DeclineIndex, false));
            }
        }

        private static (ApprovalBroker Broker, Refusing Surface, AutoTurn Auto) Make()
        {
            var auto = new AutoTurn();
            var surface = new Refusing();
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(5), auto: auto);
            broker.Attach(surface, () => true);
            return (broker, surface, auto);
        }

        /// <summary>Mỗi loại thẻ một lần hỏi; true = được đồng ý.</summary>
        private static IEnumerable<(CardEnd Kind, Func<ApprovalBroker, bool> Ask)> Cards()
        {
            yield return (CardEnd.AutoApprovedDelete, b => b.Confirm(new WriteIntent(ToolNames.DeleteElements, 3, true, "Xoá 3 phần tử.")));
            yield return (CardEnd.AutoApprovedManyElements, b => b.Confirm(new WriteIntent(ToolNames.CreateWalls, SafetyLimits.ConfirmAboveElementCount + 1, false, "Vẽ tường.")));
            yield return (CardEnd.AutoApprovedTurnTotal, b => b.Confirm(new WriteIntent(ToolNames.CreateWalls, 2, false, "Vẽ tường.")));
            yield return (CardEnd.AutoApprovedProjectData, b => b.Confirm(WriteIntent.ForProjectData("shop_register", "Ghi sổ.", new[] { "1" })));
            yield return (CardEnd.AutoApprovedIrreversible, b => b.Confirm(new WriteIntent("create_revisions", 1, false, "Phát hành.").RequiringConfirmation("Không lùi được.")));
            yield return (CardEnd.AutoApprovedExport, b => b.Confirm(WriteIntent.ForExport("export_ifc", 1, "Xuất IFC.", "IFC", "x")));
            yield return (CardEnd.AutoApprovedViewImage, b => b.Ask(new ImageConsentRequest("Mặt bằng", 1024)) == ImageConsentAnswer.ThisTime);
            yield return (CardEnd.AutoApprovedReadFiles,
                b => new ApprovalProjectReadConsent(b, () => true).Ask(new ProjectReadQuestion("Dự án", new[] { "a.txt" }, 0), CancellationToken.None));
        }

        [Fact]
        public void NotAutomatic_EveryCardIsShown_AndARefusalStands()
        {
            var (broker, surface, auto) = Make();
            int expected = 0;
            foreach ((CardEnd kind, Func<ApprovalBroker, bool> ask) in Cards())
            {
                Assert.False(ask(broker), kind.ToString());
                Assert.Equal(++expected, surface.Shown);
            }

            using (auto.StartChatTurn(false, CancellationToken.None))
            {
                Assert.False(Cards().First().Ask(broker));
                Assert.Equal(expected + 1, surface.Shown);
            }

            Assert.Empty(auto.TakeRecords());
        }

        [Fact]
        public void Automatic_ApprovesEveryMarkedCard_WithItsOwnLogCode_WithoutShowingIt()
        {
            var (broker, surface, auto) = Make();
            using (auto.StartChatTurn(true, CancellationToken.None))
            {
                foreach ((CardEnd kind, Func<ApprovalBroker, bool> ask) in Cards())
                {
                    var log = new CardLog();
                    using (CardTrace.Into(log))
                    {
                        Assert.True(ask(broker), kind.ToString());
                    }

                    Assert.Equal(new[] { kind }, log.Ends);
                    Assert.False(log.CouldNotAsk);
                }
            }

            Assert.Equal(0, surface.Shown);
            Assert.Equal(Cards().Select(c => c.Kind), auto.TakeRecords().Select(r => r.Approval!.Kind));
        }

        [Fact]
        public void TheSwitchIsOff_AfterTheTurnEnds_AndTheMomentTheUserStops()
        {
            var (broker, surface, auto) = Make();
            (CardEnd _, Func<ApprovalBroker, bool> delete) = Cards().First();

            using (auto.StartChatTurn(true, CancellationToken.None))
            {
            }

            Assert.False(delete(broker));
            Assert.Equal(1, surface.Shown);

            using (var stop = new CancellationTokenSource())
            using (auto.StartChatTurn(true, stop.Token))
            {
                Assert.True(auto.IsOn);
                stop.Cancel();
                Assert.False(auto.IsOn);
                Assert.False(delete(broker));
                Assert.Equal(2, surface.Shown);
            }
        }

        [Fact]
        public void AnOlderTurnEndingLate_DoesNotTurnTheNewerOneOff_AndANewUntickedTurnIsOff()
        {
            var auto = new AutoTurn();
            IDisposable older = auto.StartChatTurn(true, CancellationToken.None);
            IDisposable newer = auto.StartChatTurn(true, CancellationToken.None);
            older.Dispose();
            Assert.True(auto.IsOn);
            using (auto.StartChatTurn(false, CancellationToken.None))
            {
                Assert.False(auto.IsOn);
            }

            newer.Dispose();
            Assert.False(auto.IsOn);
        }

        [Fact]
        public void TheFileSwitchCard_IsNeverAutoApproved()
        {
            var (broker, surface, auto) = Make();
            using (auto.StartChatTurn(true, CancellationToken.None))
            {
                Assert.False(broker.ConfirmFileSwitch("B", "A"));
            }

            Assert.Equal(1, surface.Shown);
        }

        [Fact]
        public async Task AskUser_IsNotShownInAnAutomaticTurn_AndIsShownOtherwise()
        {
            var surface = new Refusing();
            var questions = new QuestionBroker("Đóng");
            questions.Attach(surface);
            var auto = new AutoTurn();
            var tools = new UserDialogTools(questions, new ChoiceLog(), auto);
            JsonValue args = JsonParser.Parse("{\"question\":\"?\",\"options\":[\"a\",\"b\"]}");

            using (auto.StartChatTurn(true, CancellationToken.None))
            {
                McpToolResult result = await tools.CallToolAsync("ask_user", args, CancellationToken.None);
                Assert.Equal(UserDialogTools.AutomaticAnswerText, result.Text);
                Assert.Equal(0, surface.Shown);
            }

            McpToolResult after = await tools.CallToolAsync("ask_user", args, CancellationToken.None);
            Assert.Equal(UserDialogTools.NoAnswerText, after.Text);
            Assert.Equal(1, surface.Shown);
        }

        [Fact]
        public void TheFollowUp_KeepsWhatTheProjectFolderAlreadyCounted()
        {
            string folder = Path.Combine(Path.GetTempPath(), "aichat-auto-project-" + Guid.NewGuid().ToString("N"));
            var session = new ProjectSession(new ProjectStore(new ProjectLocations(folder)), new ProjectDocumentReader(),
                new ApprovalProjectReadConsent(new ApprovalBroker(), () => true), _ => { });
            var first = session.StartReadingTurn(CancellationToken.None);
            first.ApprovedRevit.Add("a/1");
            first.CharsSinceConsent = 123;
            session.FinishReadingTurn(first);

            var next = session.StartReadingTurn(CancellationToken.None, continues: true);
            Assert.Contains("a/1", next.ApprovedRevit);
            Assert.Equal(123, next.CharsSinceConsent);
            session.FinishReadingTurn(next);
            Assert.Empty(session.StartReadingTurn(CancellationToken.None).ApprovedRevit);
        }

        // ---------------- quét mã: chỉ khung chat bật được ----------------

        private static string[] Using(string pattern) =>
            StaticSources.Of(StaticSources.AllProjects).Where(s => Regex.IsMatch(s.Code, pattern)).Select(s => s.Rel).OrderBy(r => r, StringComparer.Ordinal).ToArray();

        [Fact]
        public void Static_OnlyTheChatPanelCanTurnTheSwitchOn()
        {
            const string Chat = "src/AIchatREVIT.Chat.Core/";
            Assert.Equal(new[] { Chat + "Safety/AutoChatBackend.cs" }, Using(@"\.StartChatTurn\(auto,"));
            Assert.Equal(new[] { "src/AIchatREVIT.Addin/SafetyServices.cs" }, Using(@"new AutoTurn\("));
            Assert.Equal(new[] { "src/AIchatREVIT.Addin/ChatPaneHost.cs" }, Using(@"new AutoChatBackend\("));
            Assert.Equal(new[] { "src/AIchatREVIT.Addin/ChatPaneHost.cs" }, Using(@"\.AttachAuto\("));
            Assert.Equal(new[] { Chat + "ViewModels/ChatViewModel.cs" }, Using(@"\bContinuesTurn = |\bAuto = turn\.Auto"));
            Assert.Equal(new[] { "src/AIchatREVIT.Tools.Core/ApprovalBroker.cs" }, Using(@"\.TryApprove\("));
            Assert.Equal(new[] { Chat + "Projects/ProjectReadConsent.cs", "src/AIchatREVIT.Tools.Core/ApprovalBroker.cs" }, Using(@"new AutoApproval\("));
            Assert.Equal(new[] { "src/AIchatREVIT.Addin/SafetyServices.cs" }, Using(@"new ApprovalBroker\([^)]*auto:"));

            // Lệnh, MCP server, skill, bộ cài cài đặt: không chạm tới công tắc. Cổng an toàn không biết tới nó.
            Assert.DoesNotContain(StaticSources.Of("AIchatREVIT.Mcp", "AIchatREVIT.Skills", "AIchatREVIT.Tools", "AIchatREVIT.Device", "AIchatREVIT.Json"),
                s => s.Code.Contains("AutoTurn"));
            Assert.DoesNotContain(StaticSources.Of("AIchatREVIT.Tools.Core").Where(s => s.Rel.Contains("/Groups/") || s.Rel.EndsWith("SafetyPolicy.cs", StringComparison.Ordinal)
                || s.Rel.EndsWith("ToolService.cs", StringComparison.Ordinal) || s.Rel.EndsWith("ToolContext.cs", StringComparison.Ordinal)), s => s.Code.Contains("AutoTurn"));
        }

        [Fact]
        public void Static_TheAddinKeepsItsPerMessageCounts_ForTheFollowUp()
        {
            string images = StaticSources.Of("AIchatREVIT.Addin").Single(s => s.Rel.EndsWith("RevitImageConsent.cs", StringComparison.Ordinal)).Code;
            Assert.Matches(@"ContinuesTurn != true[^\n]*\n\s*\{\s*\n\s*_images\.NewChatTurn\(\);", images);
            string services = StaticSources.Of("AIchatREVIT.Addin").Single(s => s.Rel.EndsWith("SafetyServices.cs", StringComparison.Ordinal)).Code;
            Assert.Contains("new ApprovalBroker(auto: AutoTurn)", services);
            string host = StaticSources.Of("AIchatREVIT.Addin").Single(s => s.Rel.EndsWith("McpHost.cs", StringComparison.Ordinal)).Code;
            Assert.Contains("new UserDialogTools(SafetyServices.Questions, SafetyServices.Choices, SafetyServices.AutoTurn)", host);
            string pane = StaticSources.Of("AIchatREVIT.Addin").Single(s => s.Rel.EndsWith("ChatPaneHost.cs", StringComparison.Ordinal)).Code;
            Assert.Contains("new AutoChatBackend(SafetyServices.Guard(claude.Backend), SafetyServices.AutoTurn)", pane);
            Assert.Contains("viewModel.AttachAuto(SafetyServices.AutoTurn);", pane);
        }
    }
}
