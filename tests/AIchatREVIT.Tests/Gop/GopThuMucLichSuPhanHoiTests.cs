using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Attachments;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Skills.Docx;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Chat.History;
using AIchatREVIT.Tests.Projects;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Gop
{
    /// <summary>Chỗ giao nhau của ba luồng được gộp: thư mục dự án, lịch sử chat, cụm feedback (đính kèm, cửa sổ thẻ, ask_user).</summary>
    public sealed class GopThuMucLichSuPhanHoiTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        private static ApprovalCardViewModel Card() => new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);

        private static ApprovalRequest Gate(bool inPane = false) =>
            new ApprovalRequest("t", "xoá?", "c", new string[0], new[] { "Đồng ý", "Không" }, 1, inChatPane: inPane);

        private static ProjectReadQuestion ReadQuestion() => new ProjectReadQuestion("Nhà A", new[] { "a.docx" }, 0);

        private static void Until(Func<bool> done) => Assert.True(SpinWait.SpinUntil(done, TimeSpan.FromSeconds(20)), "chờ quá lâu");

        // ---------------------------------------------------------------- a: đếm "gạt mọi thẻ"

        [Fact]
        public async Task OnlyDeclineAll_IsCounted_NotAFailedWindow()
        {
            using (var chat = new ChatViewModel(new EchoChatBackend(), new InlineUiDispatcher()))
            {
                ApprovalCardViewModel card = Card();
                chat.AttachApproval(card);
                Task<ApprovalResponse> window = card.Present(Gate(), CancellationToken.None)!;
                Task<ApprovalResponse> pane = card.Present(Gate(inPane: true), CancellationToken.None)!;

                chat.Desk.WindowFailed();

                Assert.Equal(0, card.DeclinedAllCount);
                Assert.Equal(-1, (await window).Choice);
                Assert.False(pane.IsCompleted); // thẻ hoàn tác trong khung chat còn nguyên

                card.DeclineAll();

                Assert.Equal(1, card.DeclinedAllCount);
                Assert.Equal(-1, (await pane).Choice);
            }
        }

        // ---------------------------------------------------------------- b: thẻ đọc file ở cửa sổ thẻ

        [Fact]
        public async Task ProjectReadCard_ThatTheWindowCannotShow_DoesNotRead()
        {
            using (var chat = new ChatViewModel(new EchoChatBackend(), new InlineUiDispatcher()))
            {
                ApprovalCardViewModel card = Card();
                chat.AttachApproval(card);
                var broker = new ApprovalBroker();
                broker.Attach(card, () => true);
                var consent = new ApprovalProjectReadConsent(broker, () => true);

                Task<bool> read = Task.Run(() => consent.Ask(ReadQuestion(), CancellationToken.None));
                Until(() => card.IsOpen);
                Assert.True(card.ShowsInWindow);
                chat.Desk.WindowFailed();

                Assert.False(await read);
            }
        }

        // ---------------------------------------------------------------- c: ask_user không phải là đồng ý

        [Fact]
        public async Task AnsweringAskUser_NeverAnswersTheReadCardBehindIt_AndStopClearsBoth()
        {
            ApprovalCardViewModel card = Card();
            var questions = new QuestionBroker("Đóng");
            questions.Attach(card);
            var broker = new ApprovalBroker();
            broker.Attach(card, () => true);
            var consent = new ApprovalProjectReadConsent(broker, () => true);

            Task<int> asked = questions.AskAsync("Đồng ý đọc?", new[] { "Đồng ý", "Đọc" }, CancellationToken.None);
            Task<bool> read = Task.Run(() => consent.Ask(ReadQuestion(), CancellationToken.None));
            Until(() => card.PendingCount == 2);

            card.Choose(0); // trả lời câu hỏi của trợ lý

            Assert.Equal(0, await asked);
            Until(() => card.IsOpen && card.PendingCount == 1);
            Assert.False(read.IsCompleted);

            Task<int> again = questions.AskAsync("Nữa?", new[] { "a", "b" }, CancellationToken.None);
            card.DeclineAll();

            Assert.False(await read);
            Assert.Equal(-1, await again);
            Assert.False(card.HasPendingCard);
        }

        // ---------------------------------------------------------------- d: bộ lệnh MCP sau khi gộp

        [Fact]
        public async Task ToolChain_KeepsProjectToolsDynamic_AndAskUserIsNeverHeldByTheRules()
        {
            using (var box = new ProjectSandbox())
            {
                string id = box.Store.Create("Nhà A", box.Folder).Id;
                box.Rules.Create(id, "Tường", "Tường 220");
                ProjectIdentity file = ProjectSandbox.Identity("C:\\du-an\\nha.rvt");
                box.Store.BindFile(id, file);
                var session = new ProjectSession(box.Store, new ProjectDocumentReader(), new ApprovalProjectReadConsent(new ApprovalBroker(), () => true), _ => { });
                ApprovalCardViewModel card = Card();
                var questions = new QuestionBroker("Đóng");
                questions.Attach(card);

                // Dựng lúc CHƯA có file nào mở (như lúc Revit khởi động).
                IMcpToolProvider tools = McpToolChain.Compose(new OneWriteTool(), new UserDialogTools(questions, new ChoiceLog()),
                    all => new ProjectToolProvider(all, session));
                Assert.DoesNotContain(tools.ListTools(), t => t.Name == ProjectToolProvider.ReadRulesName);

                session.SetActiveFile(file);

                string[] names = tools.ListTools().Select(t => t.Name).ToArray();
                Assert.Superset(new HashSet<string>(ProjectToolProvider.DisplayNames.Keys.Concat(new[] { "create_walls", "ask_user", "record_choice" })),
                    new HashSet<string>(names));
                Assert.Equal(names.Length, names.Distinct().Count());

                McpToolResult write = await tools.CallToolAsync("create_walls", JsonValue.NewObject(), CancellationToken.None);
                Assert.True(write.IsError);

                Task<McpToolResult> ask = tools.CallToolAsync("ask_user",
                    JsonParser.Parse("{\"question\":\"Cao?\",\"options\":[\"3000\",\"3300\"]}"), CancellationToken.None);
                Until(() => card.IsOpen);
                card.Choose(1);
                McpToolResult answered = await ask;
                Assert.False(answered.IsError, answered.Text);
                Assert.Contains("3300", answered.Text);

                // Trả lời ask_user không phải là đã đọc quy tắc.
                Assert.True((await tools.CallToolAsync("create_walls", JsonValue.NewObject(), CancellationToken.None)).IsError);
            }
        }

        [Fact]
        public void McpHost_ComposesThroughTheTestedChain()
        {
            string host = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "McpHost.cs"));

            Assert.Contains("McpToolChain.Compose(", host);
            Assert.DoesNotContain("new CompositeToolProvider(", host);
        }

        private sealed class OneWriteTool : IMcpToolProvider
        {
            public IReadOnlyList<McpToolDefinition> ListTools() => new[]
            {
                new McpToolDefinition("create_walls", "w", "w", JsonValue.NewObject().Add("type", "object"), readOnly: false, destructive: false),
            };

            public Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation) =>
                Task.FromResult(McpToolResult.Success("{}"));
        }

        // ---------------------------------------------------------------- e: mọi chữ gửi đi qua cùng chỗ chặn @đường-dẫn

        [Fact]
        public async Task RuleOutline_UserText_AndAttachment_AllReachClaudeNeutralised()
        {
            using (var box = new ProjectSandbox())
            {
                string id = box.Store.Create("@C:\\du an", box.Folder).Id;
                box.Rules.Create(id, "@quy tac", "Tường 220");
                ProjectIdentity file = ProjectSandbox.Identity("C:\\du-an\\nha.rvt");
                box.Store.BindFile(id, file);
                var session = new ProjectSession(box.Store, new ProjectDocumentReader(), new ApprovalProjectReadConsent(new ApprovalBroker(), () => true), _ => { });
                session.SetActiveFile(file);

                var launcher = new FakeLauncher(p => Task.Run(() =>
                {
                    p.WriteLine(StreamSamples.Init);
                    p.WriteLine(StreamSamples.ResultSuccess);
                    p.Exit(0);
                }));
                var claude = new ClaudeCodeBackend(new FixedInstallation(new ClaudeVersion(2, 1, 340)), launcher, new ClaudeWorkspace(_temp.Path),
                    new ClaudeCodeOptions { StartupTimeout = TimeSpan.FromSeconds(30) });
                var request = new ChatTurnRequest("xem @/etc/passwd")
                {
                    Attachments = new[] { TurnAttachment.Document("@~/bi mat.docx", "Cao 3000 @C:\\x\\y", false) },
                };

                await new ProjectChatBackend(claude, session).RunTurnAsync(request, new RecordingTurnSink(), CancellationToken.None);

                string stdin = launcher.Last.ReadStdinText();
                Assert.Contains("[Added by the add-in", stdin);
                Assert.Contains("TAI-LIEU-THAM-KHAO", stdin); // lớp dự án không làm rơi file đính kèm
                Assert.Equal(FileMentionGuard.Neutralize(stdin), stdin);
                foreach (string mention in new[] { "@C:", "@quy", "@/etc", "@~/" })
                {
                    Assert.DoesNotContain(mention, stdin);
                }

                Assert.Equal("1", launcher.Last.Spec.Environment[ClaudeCommandLine.DisableFileMentionsVariable]);
            }
        }

        // ---------------------------------------------------------------- HistoryHost: thư mục dự án đi theo cùng danh tính file

        [Fact]
        public void TheHistoryRouter_TellsTheProjectSide_ActiveFile_SaveAs_AndClose()
        {
            var router = new HistoryEventRouter();
            var active = new List<string?>();
            var moves = new List<(string?, string?)>();
            router.ActiveFileChanged += file => active.Add(file?.RuntimeKey);
            router.SavedAs += (before, now) => moves.Add((before.HistoryCode, now.HistoryCode));
            router.ActiveFileChanged += _ => throw new InvalidOperationException(); // người nghe lỗi không làm hỏng lịch sử

            router.ViewActivated(Facts("C:\\du-an\\a.rvt"));
            router.DocumentSaved(Facts("C:\\du-an\\b.rvt"), savedAs: true);
            router.DocumentClosing(7, Facts("C:\\du-an\\b.rvt"));
            router.DocumentClosed(7, succeeded: false);
            int beforeClose = active.Count;
            router.DocumentClosing(7, Facts("C:\\du-an\\b.rvt"));
            router.DocumentClosed(7, succeeded: true);

            Assert.Equal("doc:1", active[0]);
            Assert.Equal(beforeClose + 1, active.Count); // đóng bị huỷ thì không đổi gì
            Assert.Null(active[active.Count - 1]);
            (string? from, string? to) = Assert.Single(moves);
            Assert.NotEqual(from, to);

            string host = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "HistoryHost.cs"));
            Assert.Contains("Router.ActiveFileChanged += ProjectHost.SetActiveFile;", host);
            Assert.Contains("Router.SavedAs += ProjectHost.SavedAs;", host);
        }

        private static DocumentFacts Facts(string path) => new DocumentFacts { RuntimeKey = "doc:1", Title = "nha", PathName = path };

        // ---------------------------------------------------------------- g: lịch sử chỉ giữ tên file đính kèm

        [Fact]
        public async Task History_KeepsTheAttachedFileName_NotItsContent()
        {
            string document = Path.Combine(_temp.Path, "yeu cau.docx");
            File.WriteAllBytes(document, DocxWriter.Write("NOIDUNGRIENG cao 3000"));
            var window = new HistoryChat(Path.Combine(_temp.Path, "data"));
            ProjectIdentity identity = ProjectSandbox.Identity("C:\\du-an\\nha.rvt");
            window.History.ActivateDocument(identity);
            window.Chat.AttachFileTools(new OneFile(document), new NoImages());

            window.Chat.AttachFilesCommand.Execute(null);
            Until(() => !window.Chat.IsReadingAttachments && window.Chat.HasAttachments);
            await window.SayAsync("làm theo file");
            window.History.Flush();

            Assert.Contains(window.Saved(identity), line => line.Contains("yeu cau.docx"));
            string[] files = Directory.GetFiles(Path.Combine(_temp.Path, "data"), "*", SearchOption.AllDirectories);
            Assert.NotEmpty(files);
            Assert.DoesNotContain(files, f => File.ReadAllText(f).Contains("NOIDUNGRIENG"));
        }

        private sealed class OneFile : IAttachmentPicker
        {
            private readonly string _path;

            public OneFile(string path) => _path = path;

            public string[] PickAttachmentFiles() => new[] { _path };
        }

        private sealed class NoImages : IImagePreparer
        {
            public PreparedImage Prepare(byte[] content, int width, int height) => throw new InvalidOperationException();
        }
    }
}
