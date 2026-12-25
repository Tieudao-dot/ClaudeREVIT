using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Agent.Processes;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Skills;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Skills;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Giai đoạn 7: ráp AIchatREVIT như trong Revit, chỉ thay ba thứ không có trên máy test bằng bản giả:
    /// <list type="bullet">
    /// <item>Revit → <see cref="FakeRevit"/> (mô hình trong bộ nhớ, giống dự án mới từ template mặc định: Level 1 ở 0, Level 2
    /// ở 4000 mm) và <see cref="FakeMainThread"/> (luồng chính, nhận việc qua "ExternalEvent");</item>
    /// <item>hộp xác nhận của Revit → <see cref="FakeConfirmation"/> (bấm Có / Không theo kịch bản);</item>
    /// <item>claude.exe → chương trình <c>AIchatREVIT.FakeClaude</c> chạy thành tiến trình thật. Nó đọc file <c>--mcp-config</c>
    /// add-in ghi, rồi gọi lệnh MCP qua HTTP thật trên 127.0.0.1 với mã Bearer, đúng như Claude Code. "Suy nghĩ" của Claude là
    /// kịch bản test viết cho từng lượt.</item>
    /// </list>
    /// Phần còn lại là mã thật: khung chat (<see cref="ChatViewModel"/>), lớp chặn lần chạy đầu và thông báo
    /// (<see cref="GuardedChatBackend"/>, <see cref="ChatNoticeHub"/>), <see cref="ClaudeCodeBackend"/> và dòng lệnh, MCP server,
    /// 16 lệnh + 2 lệnh Skill vẽ, hàng đợi sang luồng chính, cổng an toàn thật (<see cref="SafetyPolicyGate"/>), nhật ký lệnh
    /// ghi file (<see cref="CommandLogFile"/>), kho Skill vẽ.
    /// </summary>
    internal sealed class NghiemThuRig : IDisposable
    {
        /// <summary>Thời gian chờ tối đa một lượt trong test (số trong test).</summary>
        public static readonly TimeSpan TurnTimeout = TimeSpan.FromSeconds(90);

        private readonly TempDirectory _temp = new TempDirectory();
        private readonly string _scenarioFile;
        private readonly string _memoryFile;
        private readonly McpClientConfigFile _config;
        private readonly RecordingLauncher _launcher = new RecordingLauncher(new SystemProcessLauncher());
        private readonly RecordingToolProvider _mcpRequests;
        private int _memoryLinesRead;

        /// <param name="imageConsent">Đợt N6: hộp hỏi xem ảnh view giả; null = không hỏi được (như ToolService không có luật ảnh).</param>
        /// <param name="extraTools">Bước gộp N10: lệnh thử thêm vào sau danh mục thật (null = chỉ danh mục thật).</param>
        /// <param name="chatCards">Đợt LV1: cổng an toàn và hỏi xem ảnh view hỏi bằng THẺ trong khung chat (<see cref="ApprovalBroker"/> + <see cref="ApprovalCardViewModel"/>
        /// thật, như SafetyServices / ChatPaneHost) thay cho <see cref="Confirmation"/> giả; test đóng vai khách bấm thẻ (<see cref="Card"/>).</param>
        /// <param name="approvalTimeout">Đợt LV1: hạn chờ khách bấm thẻ (mặc định 30 giây, ngắn cho test).</param>
        /// <param name="progress">Đợt LV1 (gộp bước): nơi gom tiến độ và nhận yêu cầu Dừng của lệnh nhiều bước (<c>run_steps</c>); null = không báo tiến độ.</param>
        /// <param name="rulesText">Bước NT: quy tắc gửi Claude khác <see cref="RevitRules.Text"/> (như bản add-in đổi quy tắc); null = quy tắc thật.</param>
        public NghiemThuRig(TimeSpan? busyTimeout = null, bool acceptFirstRun = true, Func<ClaudeProgram?>? locateClaude = null, ISkillPdfRenderer? pdf = null,
            IImageConsent? imageConsent = null, IReadOnlyList<ToolSpec>? extraTools = null, string? rulesText = null, bool chatCards = false,
            TimeSpan? approvalTimeout = null, ToolProgressHub? progress = null,
            Func<NghiemThuRig, IMcpToolProvider, IMcpToolProvider>? wrapTools = null, Func<NghiemThuRig, IChatBackend, IChatBackend>? wrapBackend = null,
            AutoTurn? auto = null)
        {
            DataDirectory = Path.Combine(_temp.Path, "LocalAppData", "AIchatREVIT");
            Directory.CreateDirectory(DataDirectory);
            _scenarioFile = Path.Combine(_temp.Path, "claude-script.txt");
            _memoryFile = Path.Combine(_temp.Path, "claude-memory.jsonl");
            File.WriteAllText(_scenarioFile, string.Empty);

            // Revit giả + luồng chính giả + hàng đợi (như McpHost.Start, với thời gian chờ "Revit đang bận" đổi được cho test).
            Main = new FakeMainThread();
            Revit = new FakeRevit { MainThread = Main.Thread };
            Dispatcher = new MainThreadDispatcher<IRevitBackend>(Main, busyTimeout ?? ToolLimits.BusyTimeout, ToolLimits.FinishTimeout);
            Main.OnRaise = () => Dispatcher.Drain(Revit);

            // Phần an toàn (như SafetyServices): cổng thật, nhật ký ghi file thật, thông báo sang khung chat.
            Confirmation = new FakeConfirmation();
            var events = new CommandEvents();
            events.Recorded += entry =>
            {
                string? notice = SafetyTexts.ChatNotice(entry);
                if (notice != null)
                {
                    Notices.Post(notice);
                }
            };
            LogDirectory = Path.Combine(DataDirectory, "logs");
            Log = new CommandLogFanOut(new CommandLogFile(LogDirectory, SensitiveText.Redact), events, Recorded);
            if (chatCards)
            {
                Card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
                Approvals = new ApprovalBroker(approvalTimeout ?? TimeSpan.FromSeconds(30), auto: auto);
                Approvals.Attach(Card, () => PaneShown);
                imageConsent = imageConsent ?? Approvals;
            }

            Gate = new SafetyPolicyGate(chatCards ? (IUserConfirmation)Approvals! : Confirmation);
            ToolGate = new PreviewGate(Gate); // đợt N10, như SafetyServices.ToolGate: cổng Xem trước bọc ngoài cổng an toàn
            PreviewSession = new DelegateChatPreviewSession(ToolGate.StartChatTurn, ToolGate.TakePlanLines); // như SafetyServices.Preview
            Images = new ViewImagePolicy(imageConsent, DataDirectory); // đợt N6, như RevitImageConsent.Session
            Service = new ToolService(Dispatcher, ToolGate, extraTools == null ? null : ToolCatalog.CreateAll().Concat(extraTools).ToList(), log: Log, images: Images, progress: progress);

            // Skill vẽ (như SkillHost.WithSkills): 16 lệnh + list_skills / read_skill, lệnh skill cũng vào nhật ký.
            // Skill mẫu (nhãn Default) là đúng các skill đi theo bộ cài, chép từ src/AIchatREVIT.Addin/DefaultSkills.
            Skills = new SkillSandbox();
            foreach (string folder in Directory.GetDirectories(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "DefaultSkills")))
            {
                string name = Path.GetFileName(folder);
                SkillSandbox.WriteSkill(Skills.DefaultDirectory, name, File.ReadAllText(Path.Combine(folder, SkillLocations.SkillFileName), new UTF8Encoding(false)));
            }

            Library = Skills.Library();
            SkillTools = new SkillToolProvider(Library);
            IMcpToolProvider tools = new CompositeToolProvider(Service, new CommandLoggedTools(SkillTools, Log));

            tools = wrapTools?.Invoke(this, tools) ?? tools; // thư mục dự án (TM3), như McpHost

            tools = _mcpRequests = new RecordingToolProvider(tools); // chỉ để chẩn đoán khi lượt chat quá hạn

            // MCP server: 127.0.0.1, cổng ngẫu nhiên, mã Bearer mới; file cấu hình cho Claude Code (như McpHost).
            Token = McpToken.Generate();
            Server = new McpHttpServer(tools, Token);
            Server.Start();
            _config = McpClientConfigFile.Write(DataDirectory, Server.Url, Token, ToolLimits.ClaudeToolTimeout);

            // Claude Code (như ClaudeCodeServices.CreateDefault + McpHost.CreateClaudeOptions).
            var options = new ClaudeCodeOptions
            {
                McpConfigPath = _config.Path,
                McpServerName = McpServerDefaults.ServerName,
                ToolDisplayNames = ToolNames.DisplayNames,
                StartupTimeout = TimeSpan.FromSeconds(60),
                ExitAfterResultGrace = TimeSpan.FromSeconds(10),
            };
            var installation = new ClaudeInstallationProvider(locateClaude ?? (() => FakeClaudeProgram(_scenarioFile)), _launcher, options);
            Backend = new ClaudeCodeBackend(installation, _launcher, new ClaudeWorkspace(DataDirectory, rulesText ?? RevitRules.Text), options);

            // Màn hình lần chạy đầu thật (đúng bước của SafetyServices.FirstRun), nhớ trong thư mục dữ liệu tạm.
            FirstRun = new FirstRunState(new[] { PrivacyStep(LogDirectory) }, new FirstRunFileStore(DataDirectory));
            if (acceptFirstRun)
            {
                FirstRun.Accept(FirstRun.Current!);
            }

            Dialogs = new NghiemThuDialogs();
            Opener = new NghiemThuOpener();
            // Như SafetyServices.Guard: lượt mới thì cổng an toàn đếm lại số phần tử cộng dồn (bước test tổng thể).
            // Đợt N6: lượt mới thì số ảnh view cũng đếm lại (add-in: RevitImageConsent.CountImageTurns bọc ngoài GuardedChatBackend).
            // Đợt N10: lớp báo cổng Xem trước nằm BÊN TRONG lớp chặn lần chạy đầu (như SafetyServices.Guard).
            IChatBackend guarded = new GuardedChatBackend(new PreviewChatBackend(wrapBackend?.Invoke(this, Backend) ?? Backend, PreviewSession), () => FirstRun.IsComplete, Notices, () =>
            {
                Images.NewChatTurn();
                Gate.BeginTurn();
                Revit.FamilyLibrary.NewChatMessage(); // bước gộp GB: như SafetyServices.Guard, số lần nạp family (M5) đếm theo lượt chat
            });
            // Chế độ "Tự động": như ChatPaneHost, AutoChatBackend bọc NGOÀI lớp chặn lần chạy đầu.
            Chat = new ChatViewModel(auto == null ? guarded : new AutoChatBackend(guarded, auto), new InlineUiDispatcher());
            if (auto != null)
            {
                Chat.AttachSettings(new AIchatREVIT.Chat.Settings.MemoryChatPreferencesStore(AIchatREVIT.Chat.Settings.ChatPreferences.Default.WithAutoWarningSeen()), _ => { });
                Chat.AttachAuto(auto);
            }

            Panel = new SkillsPanelViewModel(Library, new InlineUiDispatcher(), Dialogs, Opener, pdf, TimeSpan.FromMilliseconds(300));
            Chat.AttachSkills(Panel);
            Chat.AttachPreview(PreviewSession); // đợt N10, như ChatPaneHost
            if (Card != null)
            {
                Chat.AttachApproval(Card); // đợt LV1, như ChatPaneHost
            }

            SkillTools.SkillUsed += (_, e) => Panel.OnSkillUsed(e.Id); // như SkillHost.CreatePanel
        }

        public SkillToolProvider SkillTools { get; }

        /// <summary>Đợt LV1: thẻ xác nhận trong khung chat (null nếu rig không dựng bằng <c>chatCards</c>).</summary>
        public ApprovalCardViewModel? Card { get; }

        /// <summary>Đợt LV1: người trung gian giữa cổng an toàn và <see cref="Card"/>.</summary>
        public ApprovalBroker? Approvals { get; }

        /// <summary>Đợt LV1: khung chat đang hiện (giả dockable pane); false thì cổng từ chối an toàn, trừ khi test đặt lại.</summary>
        public volatile bool PaneShown = true;

        /// <summary>Đợt N6: luật ảnh view (hộp hỏi, công tắc trong thư mục dữ liệu tạm, số ảnh mỗi lượt).</summary>
        public ViewImagePolicy Images { get; }

        public string DataDirectory { get; }

        public string LogDirectory { get; }

        public FakeMainThread Main { get; }

        public FakeRevit Revit { get; }

        public MainThreadDispatcher<IRevitBackend> Dispatcher { get; }

        public FakeConfirmation Confirmation { get; }

        public ChatNoticeHub Notices { get; } = new ChatNoticeHub();

        public RecordingCommandLog Recorded { get; } = new RecordingCommandLog();

        public ICommandLog Log { get; }

        public ToolService Service { get; }

        /// <summary>Đợt N10: cổng Xem trước (bọc <see cref="Gate"/>), cổng ToolService dùng.</summary>
        public PreviewGate ToolGate { get; }

        /// <summary>Đợt N10: phía khung chat của <see cref="ToolGate"/>.</summary>
        public IChatPreviewSession PreviewSession { get; }

        /// <summary>Cổng an toàn thật (cộng dồn số phần tử trong một lượt chat).</summary>
        public SafetyPolicyGate Gate { get; }

        public SkillSandbox Skills { get; }

        public SkillLibrary Library { get; }

        public McpToken Token { get; }

        public McpHttpServer Server { get; }

        public ClaudeCodeBackend Backend { get; }

        public FirstRunState FirstRun { get; }

        public NghiemThuDialogs Dialogs { get; }

        public NghiemThuOpener Opener { get; }

        public ChatViewModel Chat { get; }

        public SkillsPanelViewModel Panel { get; }

        /// <summary>Bước màn hình giới thiệu (15/12/2026: thay bước đồng ý dữ liệu đã bỏ); <paramref name="logDirectory"/> giữ cho đúng chữ ký cũ.</summary>
        public static FirstRunStep PrivacyStep(string logDirectory) => new FirstRunStep(
            FirstRunTexts.IntroStepId,
            FirstRunTexts.IntroVersion,
            AIchatREVIT.Chat.AddinInfo.ProductName,
            AIchatREVIT.Chat.AddinInfo.IntroLines("26.12.3"),
            FirstRunTexts.IntroAccept,
            FirstRunTexts.IntroAcceptToolTip);

        /// <summary>Đường dẫn chương trình Claude giả đã build (cùng cấu hình và nền với test).</summary>
        public static ClaudeProgram FakeClaudeProgram(string scenarioFile)
        {
            var baseDir = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            string output = RepoLayout.PathOf("tests", "AIchatREVIT.FakeClaude", "bin", baseDir.Parent!.Name, baseDir.Name);
            string exe = Path.Combine(output, "AIchatREVIT.FakeClaude.exe");
            string dll = Path.Combine(output, "AIchatREVIT.FakeClaude.dll");
            var scenario = new[] { "--scenario", scenarioFile };
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && File.Exists(exe))
            {
                return new ClaudeProgram(exe, scenario);
            }

            Assert.True(File.Exists(dll), "Chưa build chương trình giả: " + dll);
            return new ClaudeProgram("dotnet", new[] { dll }.Concat(scenario).ToArray());
        }

        /// <summary>
        /// Người dùng gõ <paramref name="userText"/> rồi bấm Gửi; Claude giả làm theo <paramref name="claudeScript"/> (dòng
        /// stream-json hoặc lệnh <c>@mcp-call</c>, <c>@say</c>…). Mặc định thêm dòng init đầu và dòng result thành công cuối.
        /// </summary>
        public Task<Turn> SayAsync(string userText, IEnumerable<string> claudeScript, bool wrap = true) => RunTurnAsync(() =>
        {
            Chat.InputText = userText;
            Assert.True(Chat.CanSend, "Khung chat không cho gửi: " + Chat.StatusText);
            Chat.Send();
        }, claudeScript, wrap);

        /// <summary>
        /// Đợt N10: khách bấm một nút gửi lượt mới (vd "Làm thật" của thẻ "Sẽ làm"); Claude giả làm theo <paramref name="claudeScript"/>
        /// như <see cref="SayAsync(string, IEnumerable{string}, bool)"/>.
        /// </summary>
        public Task<Turn> PressAsync(Action press, params string[] claudeScript) => RunTurnAsync(() =>
        {
            Task before = Chat.CurrentTurn;
            press();
            Assert.False(ReferenceEquals(before, Chat.CurrentTurn), "Bấm nút mà khung chat không gửi lượt mới: " + Chat.StatusText);
        }, claudeScript, true);

        /// <summary>
        /// Bước test N10: người dùng gõ <paramref name="userText"/> rồi bấm Gửi, KHÔNG chờ lượt xong (để test bấm Dừng giữa lượt).
        /// Kết quả lệnh của lượt này không ghi vào trí nhớ của Claude giả (lượt bị Dừng thì tiến trình bị tắt giữa chừng); test
        /// theo dõi bằng nhật ký lệnh (<see cref="Recorded"/>). Trả về lượt đang chạy.
        /// </summary>
        public Task BeginSay(string userText, params string[] claudeScript)
        {
            var lines = new List<string> { StreamSamples.Init };
            lines.AddRange(claudeScript);
            lines.Add(StreamSamples.ResultSuccess);
            File.WriteAllText(_scenarioFile, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            Chat.InputText = userText;
            Assert.True(Chat.CanSend, "Khung chat không cho gửi: " + Chat.StatusText);
            Chat.Send();
            return Chat.CurrentTurn;
        }

        private async Task<Turn> RunTurnAsync(Action start, IEnumerable<string> claudeScript, bool wrap)
        {
            var lines = new List<string>();
            if (wrap)
            {
                lines.Add(StreamSamples.Init);
            }

            lines.Add("@record " + _memoryFile);
            lines.AddRange(claudeScript);
            if (wrap)
            {
                lines.Add(StreamSamples.ResultSuccess);
            }

            File.WriteAllText(_scenarioFile, string.Join("\n", lines) + "\n", new UTF8Encoding(false));

            int messagesBefore = Chat.Messages.Count;
            int committedBefore = Revit.Committed.Count;
            int rolledBackBefore = Revit.RolledBack.Count;
            int askedBefore = Confirmation.Asked.Count;
            int logBefore = Recorded.Entries.Count;

            start();
            Task turn = Chat.CurrentTurn;
            Task finished = await Task.WhenAny(turn, Task.Delay(TurnTimeout)).ConfigureAwait(false);
            if (!ReferenceEquals(turn, finished))
            {
                // Gom chẩn đoán chỉ khi đã quá hạn (Assert.True sẽ dựng chuỗi ở mọi lượt).
                Assert.Fail("Lượt chat không xong sau " + TurnTimeout + " (khung chat bị treo)." + Diagnose(turn));
            }

            await turn.ConfigureAwait(false);
            Assert.False(Chat.IsRunning);

            List<ToolMemory> memory = ReadMemory();
            return new Turn(
                Chat.Messages.Skip(messagesBefore).ToList(),
                Revit.Committed.Skip(committedBefore).ToList(),
                Revit.RolledBack.Skip(rolledBackBefore).ToList(),
                Confirmation.Asked.Skip(askedBefore).ToList(),
                Recorded.Entries.Skip(logBefore).ToList(),
                memory,
                Chat.StatusText);
        }

        public Task<Turn> SayAsync(string userText, params string[] claudeScript) => SayAsync(userText, claudeScript, true);

        /// <summary>Lượt đang chờ gì: trạng thái mọi khâu trên đường của một lượt. Chỉ đọc, không chạy gì trên luồng chính giả.</summary>
        private string Diagnose(Task turn) => TurnDiagnostics.Collect(
            ("khung chat", () => "lượt " + turn.Status + ", IsRunning " + Chat.IsRunning + ", CanSend " + Chat.CanSend + ", chờ thẻ " + Chat.IsApprovalPending
                + ", trạng thái: " + Chat.StatusText),
            ("tin trong khung chat", () => TurnDiagnostics.Lines(Chat.Messages.ToList(), m => m + (m.IsStreaming ? " (đang chảy)" : string.Empty))),
            ("kịch bản Claude giả", () => TurnDiagnostics.Lines(File.ReadAllLines(_scenarioFile, new UTF8Encoding(false)), l => l, 40)),
            ("tiến trình Claude giả", () => _launcher.Describe()),
            ("yêu cầu MCP", () => _mcpRequests.Describe()),
            ("luồng chính giả", () => "hàng đợi lệnh chờ " + Dispatcher.PendingCount + ", Raise " + Main.Raises + " lần, Busy " + Main.Busy
                + ", việc chờ trên luồng " + Main.QueuedWork + ", đang chạy một việc " + Main.IsWorking + ", luồng " + Main.Thread.ThreadState),
            ("Revit giả đã commit", () => TurnDiagnostics.Lines(Revit.Committed.ToList(), t => t)),
            ("Revit giả đã rollback", () => TurnDiagnostics.Lines(Revit.RolledBack.ToList(), t => t)),
            ("nhật ký lệnh", () => TurnDiagnostics.Lines(Recorded.Entries, e => e.Tool + " " + e.Outcome + " " + e.Duration.TotalMilliseconds.ToString("0") + " ms " + e.Message)),
            ("kết quả lệnh Claude giả đã nhận", () => TurnDiagnostics.Lines(File.Exists(_memoryFile) ? File.ReadAllLines(_memoryFile, new UTF8Encoding(false)) : new string[0], l => l, 5)),
            ("cổng xác nhận", () => Card == null
                ? "hộp hỏi giả: đã hỏi " + Confirmation.Asked.Count + " lần"
                : "thẻ đang mở " + Card.IsOpen + ", số thẻ chờ " + Card.PendingCount + ", tiêu đề: " + TurnDiagnostics.Cut(Card.Title) + ", khung chat đang hiện " + PaneShown),
            ("ThreadPool", TurnDiagnostics.ThreadPoolState));

        /// <summary>Như bấm Ctrl+Z trong Revit (trên luồng chính).</summary>
        public string? Undo()
        {
            string? undone = null;
            Main.RunAndWait(() => undone = Revit.Undo());
            return undone;
        }

        /// <summary>Đọc trên luồng chính giả (FakeRevit kiểm mọi lời gọi ở đúng luồng).</summary>
        public T OnMain<T>(Func<FakeRevit, T> read)
        {
            T value = default!;
            Main.RunAndWait(() => value = read(Revit));
            return value;
        }

        /// <summary>Lệnh MCP dạng một dòng kịch bản.</summary>
        public static string Call(string tool, JsonValue arguments) => "@mcp-call " + tool + " " + arguments.ToJson();

        public static string Call(string tool, string argumentsJson) => "@mcp-call " + tool + " " + JsonParser.Parse(argumentsJson).ToJson();

        public double ToMm(double internalLength) => internalLength / FakeUnits.Length;

        public void Dispose()
        {
            Chat.Dispose();
            Server.Dispose();
            _config.Dispose();
            Dispatcher.Shutdown();
            Main.Dispose();
            Skills.Dispose();
            _temp.Dispose();
        }

        private List<ToolMemory> ReadMemory()
        {
            if (!File.Exists(_memoryFile))
            {
                return new List<ToolMemory>();
            }

            string[] all = File.ReadAllLines(_memoryFile, new UTF8Encoding(false));
            var result = all.Skip(_memoryLinesRead).Where(l => l.Length > 0).Select(l =>
            {
                JsonValue json = JsonParser.Parse(l);
                return new ToolMemory(json["tool"].AsString!, json["isError"].AsBoolean == true, json["text"].AsString!);
            }).ToList();
            _memoryLinesRead = all.Length;
            return result;
        }
    }

    /// <summary>Một kết quả lệnh MCP như Claude nhận được (trí nhớ của Claude giả trong cuộc trò chuyện).</summary>
    internal sealed class ToolMemory
    {
        public ToolMemory(string tool, bool isError, string text)
        {
            Tool = tool;
            IsError = isError;
            Text = text;
        }

        public string Tool { get; }

        public bool IsError { get; }

        public string Text { get; }

        public JsonValue Json => JsonParser.Parse(Text);

        public override string ToString() => Tool + (IsError ? " (lỗi): " : ": ") + Text;
    }

    /// <summary>Kết quả một lượt chat: tin mới trong khung chat, Transaction, câu hỏi xác nhận, nhật ký, kết quả lệnh.</summary>
    internal sealed class Turn
    {
        public Turn(List<ChatMessageViewModel> messages, List<string> committed, List<string> rolledBack, List<WriteIntent> asked,
            List<CommandLogEntry> log, List<ToolMemory> tools, string status)
        {
            Messages = messages;
            Committed = committed;
            RolledBack = rolledBack;
            Asked = asked;
            Log = log;
            Tools = tools;
            Status = status;
        }

        public List<ChatMessageViewModel> Messages { get; }

        public List<string> Committed { get; }

        public List<string> RolledBack { get; }

        public List<WriteIntent> Asked { get; }

        public List<CommandLogEntry> Log { get; }

        public List<ToolMemory> Tools { get; }

        public string Status { get; }

        public ChatMessageViewModel Answer => Messages.Single(m => m.IsAssistant);

        public IEnumerable<ChatMessageViewModel> Errors => Messages.Where(m => m.IsError);

        public IEnumerable<string> Notices => Messages.Where(m => m.IsSystem && !m.IsError).Select(m => m.Text);

        public ToolMemory Tool(string name) => Tools.Single(t => t.Tool == name);

        public override string ToString() =>
            "Tin: " + string.Join(" | ", Messages.Select(m => m.ToString())) + "\nLệnh: " + string.Join(" | ", Tools.Select(t => t.ToString()))
            + "\nTransaction: " + string.Join(", ", Committed) + "\nTrạng thái: " + Status;
    }

    /// <summary>Hộp thoại của mục Skill vẽ (bản giả): chọn file, trả lời cửa sổ soạn / xem lại, ghi lại thông báo.</summary>
    internal sealed class NghiemThuDialogs : ISkillDialogs
    {
        public string? ImportFile { get; set; }

        public bool ConfirmAnswer { get; set; } = true;

        public Queue<Func<SkillEditorRequest, SkillEditorResult?>> EditorAnswers { get; } = new Queue<Func<SkillEditorRequest, SkillEditorResult?>>();

        public List<SkillEditorRequest> EditorRequests { get; } = new List<SkillEditorRequest>();

        public List<string> Messages { get; } = new List<string>();

        public List<string> Confirms { get; } = new List<string>();

        public string? PickImportFile() => ImportFile;

        public string? PickExportPath(string suggestedFileName, SkillExportFormat format) => null;

        public SkillEditorResult? ShowEditor(SkillEditorRequest request)
        {
            EditorRequests.Add(request);
            return EditorAnswers.Count == 0 ? null : EditorAnswers.Dequeue()(request);
        }

        public bool Confirm(string title, string message, string confirmText, string cancelText)
        {
            Confirms.Add(message);
            return ConfirmAnswer;
        }

        public void ShowMessage(string title, string message) => Messages.Add(message);
    }

    /// <summary>"Mở bằng" ứng dụng ngoài (bản giả): ghi lại file được mở.</summary>
    internal sealed class NghiemThuOpener : ISkillFileOpener
    {
        public List<string> Opened { get; } = new List<string>();

        public bool CanOpen(string extension, out string reason)
        {
            reason = string.Empty;
            return true;
        }

        public void Open(string path) => Opened.Add(path);
    }
}
