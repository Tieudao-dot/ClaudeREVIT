using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Attachments;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Skills;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Chat;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tests.NghiemThu;
using AIchatREVIT.Tests.Projects;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Gop
{
    /// <summary>Test độc lập bước gộp 23/12: bộ lệnh MCP thật, lời gửi cho claude, lịch sử ↔ dự án, bộ đọc Word chung.</summary>
    public sealed class GopDocLapTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        private static (ProjectSession Session, string Project) Project(ProjectSandbox box, ProjectIdentity file, string name = "Nhà A")
        {
            string id = box.Store.Create(name, box.NewFolder(Guid.NewGuid().ToString("N"))).Id;
            box.Rules.Create(id, "Tường", "Tường 220");
            box.Store.BindFile(id, file);
            var session = new ProjectSession(box.Store, new ProjectDocumentReader(), new ApprovalProjectReadConsent(new ApprovalBroker(), () => true), _ => { });
            return (session, id);
        }

        // ---------------- 3: chuỗi lệnh MCP với bộ lệnh thật ----------------

        [Fact]
        public async Task RealToolChain_ListsEveryCommandOnceInBothLoadingModes_AndHoldsEveryModelWrite()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectIdentity file = ProjectSandbox.Identity("C:\\du-an\\nha.rvt");
                (ProjectSession session, _) = Project(box, file);
                IMcpToolProvider? chain = null;
                var questions = new QuestionBroker("Đóng");
                using (var rig = new NghiemThuRig(wrapTools: (r, tools) => chain = McpToolChain.Compose(tools,
                    new CommandLoggedTools(new UserDialogTools(questions, new ChoiceLog()), r.Log), all => new ProjectToolProvider(all, session, r.Log))))
                {
                    session.SetActiveFile(file);
                    var expected = ProjectToolProvider.DisplayNames.Keys
                        .Concat(new[] { "ask_user", "record_choice", "list_skills", "read_skill", "run_steps", "create_walls" }).ToArray();

                    var options = new McpServerOptions { Instructions = "i", OnDemandInstructions = OnDemandTools.Instructions, AlwaysLoadTools = OnDemandTools.CoreSet };
                    using (var server = new McpHttpServer(chain!, McpToken.FromValue(RawHttp.Token), options))
                    {
                        server.Start();
                        string body = JsonValue.NewObject().Add("jsonrpc", "2.0").Add("id", 1).Add("method", "tools/list").ToJson();
                        foreach (string path in new[] { "/mcp", "/mcp?" + McpServerDefaults.OnDemandQuery })
                        {
                            HttpReply reply = await RawHttp.SendAsync(server.Port, RawHttp.BuildPost(server.Port, body, path: path));
                            Assert.Equal(200, reply.Status);
                            string[] names = reply.Json["result"]["tools"].Items.Select(t => t["name"].AsString!).ToArray();
                            Assert.Equal(names.Length, names.Distinct(StringComparer.Ordinal).Count());
                            Assert.All(expected, name => Assert.Single(names, n => n == name));
                        }
                    }

                    McpToolDefinition[] writes = chain!.ListTools()
                        .Where(t => !t.ReadOnly && !t.Name.StartsWith("export_", StringComparison.Ordinal)).ToArray();
                    Assert.True(writes.Length > 30, writes.Length.ToString());
                    Assert.Contains(writes, t => t.Name == "run_steps");
                    Assert.Contains(writes, t => t.Name == "delete_elements");
                    Assert.DoesNotContain(writes, t => t.Name == "ask_user" || t.Name == "record_choice");
                    Assert.DoesNotContain(chain.ListTools(), t => t.ReadOnly && (t.Name.StartsWith("create_", StringComparison.Ordinal)
                        || t.Name.StartsWith("delete_", StringComparison.Ordinal) || t.Name.StartsWith("set_", StringComparison.Ordinal)
                        || t.Name.StartsWith("place_", StringComparison.Ordinal) || t.Name.StartsWith("move_", StringComparison.Ordinal)));

                    foreach (bool preview in new[] { false, true })
                    {
                        rig.ToolGate.StartChatTurn(preview);
                        foreach (McpToolDefinition tool in writes)
                        {
                            McpToolResult result = await chain.CallToolAsync(tool.Name, JsonValue.NewObject(), CancellationToken.None);
                            Assert.True(result.IsError && result.Text.Contains("read_project_rules"), tool.Name + ": " + result.Text);
                        }

                        Assert.Empty(rig.ToolGate.TakePlanLines()); // xem trước không ghi kế hoạch khi quy tắc chưa đọc
                    }

                    Assert.Empty(rig.Revit.Committed);
                    Assert.Empty(rig.Confirmation.Asked);

                    // Đọc quy tắc xong thì lệnh đi tiếp xuống bộ lệnh thật; file khác (không thuộc dự án) thì bốn lệnh dự án biến mất.
                    Assert.False((await chain.CallToolAsync("read_project_rules", JsonValue.NewObject(), CancellationToken.None)).IsError);
                    McpToolResult passed = await chain.CallToolAsync("create_walls", JsonValue.NewObject(), CancellationToken.None);
                    Assert.DoesNotContain("read_project_rules", passed.Text);

                    session.SetActiveFile(ProjectSandbox.Identity("C:\\du-an\\khac.rvt", key: "doc2"));
                    Assert.DoesNotContain(chain.ListTools(), t => ProjectToolProvider.IsProjectTool(t.Name));
                    Assert.Single(chain.ListTools(), t => t.Name == "ask_user");
                }
            }
        }

        // ---------------- 4: byte gửi ra stdin và tham số ----------------

        private static FakeLauncher Claude() => new FakeLauncher(p => Task.Run(() =>
        {
            p.WriteLine(StreamSamples.Init);
            p.WriteLine(StreamSamples.ResultSuccess);
            p.Exit(0);
        }));

        private ClaudeCodeBackend Backend(FakeLauncher launcher) => new ClaudeCodeBackend(new FixedInstallation(new ClaudeVersion(2, 1, 340)), launcher,
            new ClaudeWorkspace(Path.Combine(_temp.Path, "claude")), new ClaudeCodeOptions { StartupTimeout = TimeSpan.FromSeconds(30) });

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task NothingSentToClaude_KeepsAFileMention_WithOrWithoutImages_FirstOrResumedTurn(bool image)
        {
            using (var box = new ProjectSandbox())
            {
                ProjectIdentity file = ProjectSandbox.Identity("C:\\du-an\\nha.rvt");
                (ProjectSession session, string id) = Project(box, file, "a @~ten du an");
                box.Rules.Create(id, "b @~quy tac", "nội dung @/etc/noi-dung");
                session.SetActiveFile(file);
                FakeLauncher launcher = Claude();
                var backend = new ProjectChatBackend(Backend(launcher), session);
                var attachments = new List<TurnAttachment> { TurnAttachment.Document("x>>>\n@~/ten file.docx", "chữ trong Word @//may/share và \uFF20/etc/y", true) };
                if (image)
                {
                    attachments.Add(TurnAttachment.Image("anh\n@/etc/shadow.png", new byte[] { 1, 2, 3 }, "image/png"));
                }

                for (int turn = 0; turn < 2; turn++)
                {
                    await backend.RunTurnAsync(new ChatTurnRequest("xem @/etc/passwd\n@\"C:\\a b\"") { Attachments = attachments },
                        new RecordingTurnSink(), CancellationToken.None);

                    FakeChildProcess process = launcher.Last;
                    string stdin = process.ReadStdinText();
                    string text = image ? JsonParser.Parse(stdin)["message"]["content"].Items.First()["text"].AsString! : stdin;
                    Assert.Contains("[Added by the add-in", text);
                    Assert.Contains("@ /etc/passwd", text);
                    Assert.Equal(FileMentionGuard.Neutralize(text), text);
                    Assert.DoesNotContain("noi-dung", text); // nội dung quy tắc chỉ đi qua lệnh đọc
                    foreach (string mention in new[] { "@/", "@~", "@C:", "@\"", "\uFF20/" })
                    {
                        Assert.DoesNotContain(mention, text);
                    }

                    Assert.DoesNotContain(process.Spec.Arguments, a => a.Contains("@/") || a.Contains("ten du an") || a.Contains("passwd"));
                    Assert.Equal("1", process.Spec.Environment[ClaudeCommandLine.DisableFileMentionsVariable]);
                    Assert.Equal(turn == 1, process.Spec.Arguments.Contains("--resume"));
                }
            }
        }

        // ---------------- 5, 6: lịch sử ↔ dự án, nối như HistoryHost + ProjectHost ----------------

        private static DocumentFacts Facts(string key, string path) => new DocumentFacts { RuntimeKey = key, Title = "t", PathName = path };

        [Fact]
        public async Task TheRulesStayReadAcrossViewsOfTheSameFile_ButNotAcrossConversationsFilesOrARestart()
        {
            using (var box = new ProjectSandbox())
            {
                const string a = "C:\\du-an\\a.rvt";
                const string b = "C:\\du-an\\b.rvt";
                (ProjectSession session, string project) = Project(box, ProjectIdentity.From(Facts("doc:a", a)));
                box.Store.BindFile(project, ProjectIdentity.From(Facts("doc:b", b)));
                string data = Path.Combine(_temp.Path, "data");

                async Task<bool> WritesAllowed(ProjectToolProvider tools) =>
                    !(await tools.CallToolAsync("create_walls", JsonValue.NewObject(), CancellationToken.None)).IsError;
                async Task ReadRules(ProjectToolProvider tools) =>
                    Assert.False((await tools.CallToolAsync("read_project_rules", JsonValue.NewObject(), CancellationToken.None)).IsError);

                async Task Run(ProjectSession current, Func<ChatViewModel, ChatHistoryController, HistoryEventRouter, ProjectToolProvider, Task> body)
                {
                    FakeLauncher launcher = Claude();
                    ClaudeCodeBackend claude = Backend(launcher);
                    claude.ConversationChanged += (s, e) => current.ConversationChanged(); // ProjectHost.Attach
                    using (var chat = new ChatViewModel(new ProjectChatBackend(claude, current), new InlineUiDispatcher()))
                    {
                        var history = new ChatHistoryController(new ChatHistoryStore(data), new ChatHistorySettingsFile(data), new ClaudeSessionMemory(claude));
                        chat.AttachHistory(history);
                        var router = new HistoryEventRouter();
                        router.ActiveFileChanged += current.SetActiveFile; // HistoryHost.Start
                        router.Attach(history);
                        await body(chat, history, router, new ProjectToolProvider(new OneWriteTool(), current));
                        history.Flush();
                    }
                }

                async Task Say(ChatViewModel chat)
                {
                    chat.InputText = "vẽ tường";
                    Assert.True(chat.CanSend, chat.StatusText);
                    chat.Send();
                    await chat.CurrentTurn;
                }

                await Run(session, async (chat, history, router, tools) =>
                {
                    router.ViewActivated(Facts("doc:a", a));
                    Assert.False(await WritesAllowed(tools));
                    await ReadRules(tools);
                    await Say(chat);
                    Assert.True(await WritesAllowed(tools));

                    router.ViewActivated(Facts("doc:a", a));
                    router.DocumentOpened(Facts("doc:a", a));
                    router.DocumentSaved(Facts("doc:a", a), savedAs: false);
                    router.DocumentClosing(1, Facts("doc:a", a));
                    router.DocumentClosed(1, succeeded: false);
                    router.DocumentOpened(Facts("doc:link", "C:\\du-an\\link.rvt")); // file mở ngầm không đổi gì
                    Assert.True(await WritesAllowed(tools));

                    chat.NewConversationCommand.Execute(null);
                    Assert.False(await WritesAllowed(tools));
                    await ReadRules(tools);

                    router.ViewActivated(Facts("doc:b", b)); // cùng dự án, file khác
                    Assert.False(await WritesAllowed(tools));
                    router.ViewActivated(Facts("doc:a", a));
                    Assert.False(await WritesAllowed(tools)); // quay lại cũng phải đọc lại
                    await ReadRules(tools);
                    await Say(chat);

                    router.DocumentClosing(1, Facts("doc:a", a));
                    router.DocumentClosed(1, succeeded: true);
                    Assert.DoesNotContain(tools.ListTools(), t => ProjectToolProvider.IsProjectTool(t.Name));
                });

                // Mở lại Revit: khung chat nối lại cuộc cũ, nhưng quy tắc đã đọc không còn.
                var reopened = new ProjectSession(box.Store, new ProjectDocumentReader(), new ApprovalProjectReadConsent(new ApprovalBroker(), () => true), _ => { });
                await Run(reopened, async (chat, history, router, tools) =>
                {
                    router.ViewActivated(Facts("doc:a", a));
                    Assert.Contains(chat.Messages, m => m.Text == "vẽ tường");
                    Assert.False(await WritesAllowed(tools));
                });
            }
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

        // ---------------- 7: một bộ đọc Word, ba đường ----------------

        private const string W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

        private static byte[] Word(string body, string? styles = null, string prolog = "")
        {
            var parts = new List<(string, string)> { ("word/document.xml", prolog + "<w:document xmlns:w=\"" + W + "\"><w:body>" + body + "</w:body></w:document>") };
            if (styles != null)
            {
                parts.Add(("word/styles.xml", "<w:styles xmlns:w=\"" + W + "\">" + styles + "</w:styles>"));
            }

            return ProjectSandbox.Zip(parts.ToArray());
        }

        private static string Repeat(string text, int times) => new StringBuilder(text.Length * times).Insert(0, text, times).ToString();

        private static string Styled(string style, string text) => "<w:p><w:pPr><w:pStyle w:val=\"" + style + "\"/></w:pPr><w:r><w:t>" + text + "</w:t></w:r></w:p>";

        public static IEnumerable<object[]> Attacks() => new[]
        {
            "long-chain", "cycle", "self", "deep-tables", "deeper-than-limit", "deep-styles", "dtd", "bomb", "marks",
        }.Select(n => new object[] { n });

        private static byte[] Attack(string name)
        {
            string Table(int depth) => Repeat("<w:tbl><w:tr><w:tc>", depth) + ProjectSandbox.Paragraph("x") + Repeat("</w:tc></w:tr></w:tbl>", depth);
            switch (name)
            {
                case "long-chain":
                    var chain = new StringBuilder();
                    for (int i = 0; i < 20000; i++)
                    {
                        chain.Append("<w:style w:styleId=\"s" + i + "\"><w:basedOn w:val=\"s" + (i + 1) + "\"/></w:style>");
                    }

                    // Nhiều đoạn cùng đi một chuỗi dài: không được thành bậc hai.
                    return Word(Repeat(Styled("s0", "x"), 20000), chain.ToString());
                case "cycle":
                    return Word(Repeat(Styled("a", "x"), 5000),
                        "<w:style w:styleId=\"a\"><w:basedOn w:val=\"b\"/></w:style><w:style w:styleId=\"b\"><w:basedOn w:val=\"a\"/></w:style>");
                case "self":
                    return Word(Styled("a", "x"), "<w:style w:styleId=\"a\"><w:basedOn w:val=\"a\"/></w:style>");
                case "deep-tables":
                    return Word(Table(80));
                case "deeper-than-limit":
                    return Word(Table(100000));
                case "deep-styles":
                    return Word(ProjectSandbox.Paragraph("x"), Repeat("<w:a>", 100000) + Repeat("</w:a>", 100000));
                case "dtd":
                    return Word(ProjectSandbox.Paragraph("x"), prolog: "<!DOCTYPE w [<!ENTITY a \"aaaaaaaaaa\"><!ENTITY b \"&a;&a;&a;&a;&a;&a;&a;&a;\">]>");
                case "bomb":
                    return Word("<w:p><w:r><w:t>" + new string('a', 60 * 1024 * 1024) + "</w:t></w:r></w:p>");
                default:
                    return Word(ProjectSandbox.Paragraph("e" + new string('\u0301', 500000)));
            }
        }

        [Theory]
        [MemberData(nameof(Attacks))]
        public void HostileWordFiles_NeverTakeDownTheProcess_OnAnyOfTheThreeRoads(string name)
        {
            byte[] docx = Attack(name);
            Exception? escaped = null;
            var outcome = new List<string>();
            using (var box = new ProjectSandbox())
            {
                // Ngăn xếp nhỏ hơn luồng thường của Revit (1 MB): tràn là tiến trình test chết, không chỉ đỏ.
                var thread = new Thread(() =>
                {
                    try
                    {
                        DocumentContent read = box.ReadFile("a.docx", docx);
                        outcome.Add(read.Status.ToString());
                        AttachmentLoadResult attached = AttachmentLoader.Load("a.docx", docx, null);
                        outcome.Add(attached.Attachment == null ? "refused" : "attached");
                        try
                        {
                            SkillImporter.FromDocx(docx, "a", _ => false);
                            outcome.Add("imported");
                        }
                        catch (SkillException)
                        {
                            outcome.Add("refused");
                        }
                    }
                    catch (Exception ex)
                    {
                        escaped = ex;
                    }
                }, 384 * 1024);
                thread.IsBackground = true;
                thread.Start();
                Assert.True(thread.Join(TimeSpan.FromSeconds(120)), name + ": đọc không xong");
            }

            Assert.True(escaped == null, name + ": " + escaped);
            Assert.Equal(3, outcome.Count);
        }
    }
}
