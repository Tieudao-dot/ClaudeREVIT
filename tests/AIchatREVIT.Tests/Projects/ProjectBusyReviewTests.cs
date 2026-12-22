using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>TM4 soi lại "Revit bận khi xin đọc": từ chối vẫn là từ chối, bận không làm mất số liệu.</summary>
    public sealed class ProjectBusyReviewTests
    {
        [Theory]
        [InlineData("dong-khung")]
        [InlineData("het-gio")]
        [InlineData("dung")]
        [InlineData("khong-doc")]
        public void RefusalsAreRefusals_NeverBusy(string how)
        {
            using (var stop = new CancellationTokenSource())
            {
                var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
                var broker = new ApprovalBroker(TimeSpan.FromMilliseconds(how == "khong-doc" || how == "dung" ? 60000 : 200));
                broker.Attach(card, () => true);
                var consent = new ApprovalProjectReadConsent(broker, () => how != "dong-khung");
                Task<bool> asking = Task.Run(() => consent.Ask(new ProjectReadQuestion("A", new[] { "1. a" }, 0), stop.Token));
                if (how == "khong-doc" || how == "dung")
                {
                    Assert.True(SpinWait.SpinUntil(() => card.IsOpen && card.Choices.Count > 0, TimeSpan.FromSeconds(30)));
                    if (how == "dung")
                    {
                        stop.Cancel();
                    }
                    else
                    {
                        card.Choose(1);
                    }
                }

                Assert.False(asking.GetAwaiter().GetResult());
            }
        }

        [Fact]
        public void ATimeoutFromTheCardItself_IsARefusal_NotBusy()
        {
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(30));
            broker.Attach(new TimingOutSurface(), () => true);
            var consent = new ApprovalProjectReadConsent(broker, () => true);
            Assert.False(consent.Ask(new ProjectReadQuestion("A", new[] { "1. a" }, 0), CancellationToken.None));
        }

        [Fact]
        public async Task BusyOnAContinuation_KeepsTheFilesLeftOutOfTheLimitInTheReport_AndNeverRaisesTheLimit()
        {
            using (var box = new ProjectSandbox())
            {
                var consent = new Consent();
                var session = new ProjectSession(box.Store, new ProjectDocumentReader(), consent);
                ProjectInfo a = box.Store.Create("A", box.Folder);
                var file = ProjectSandbox.Identity("C:\\du-an\\a.rvt");
                box.Store.BindFile(a.Id, file);
                for (int i = 0; i < 10; i++)
                {
                    box.Write("a" + i + ".txt", new string('x', 25000));
                }

                for (int i = 0; i < 15; i++)
                {
                    box.Write("b" + i.ToString("00") + ".txt", "ngắn");
                }

                session.SetActiveFile(file);
                var provider = new ProjectToolProvider(new NoTools(), session, new RecordingCommandLog());
                async Task<McpToolResult> Call(string tool, string arguments) =>
                    await provider.CallToolAsync(tool, JsonParser.Parse(arguments), CancellationToken.None);
                session.StartReadingTurn(CancellationToken.None);
                JsonValue listed = JsonParser.Parse((await Call("list_project_files", "{}")).Text);
                string id = listed["list_id"].AsString!;

                JsonValue first = JsonParser.Parse((await Call("read_project_files",
                    "{\"list_id\":\"" + id + "\",\"numbers\":[1,2,3,4,5,6,7,8,9,10]}")).Text);
                string cursor = first["cursor"].AsString!;
                int left = first["files"].Items.Count(f => f["status"].AsString == "not_read");
                Assert.True(left > 5, left.ToString());

                session.StartReadingTurn(CancellationToken.None); // tin sau
                string others = string.Join(",", Enumerable.Range(11, 15));
                Assert.False((await Call("read_project_files", "{\"list_id\":\"" + id + "\",\"numbers\":[" + others + "]}")).IsError);
                consent.Busy = true;
                for (int i = 0; i < 3; i++)
                {
                    Assert.True((await Call("read_project_files", "{\"cursor\":\"" + cursor + "\"}")).IsError);
                }

                consent.Busy = false;
                McpToolResult read = await Call("read_project_files", "{\"cursor\":\"" + cursor + "\"}");
                Assert.False(read.IsError, read.Text);
                List<JsonValue> files = JsonParser.Parse(read.Text)["files"].Items.ToList();
                Assert.Equal(10, files.Count); // không file nào biến mất khỏi bảng cuối
                Assert.Equal(5, files.Count(f => f["why"].AsString == "over the file limit of one chat message"));
                Assert.Equal(5, consent.LastFiles);
            }
        }

        private sealed class TimingOutSurface : IApprovalSurface
        {
            public Task<ApprovalResponse> Present(ApprovalRequest request, CancellationToken cancel) => throw new TimeoutException();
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
            public int LastFiles;

            public bool Ask(ProjectReadQuestion question, CancellationToken cancel)
            {
                if (Busy)
                {
                    throw new ProjectPaneBusyException();
                }

                LastFiles = question.Files.Count;
                return true;
            }
        }
    }
}
