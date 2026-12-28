using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Agent;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// MCP server của add-in trong một phiên Revit: mở lúc Revit khởi động, đóng lúc Revit đóng.
    /// <list type="number">
    /// <item>Tạo hàng đợi chuyển lệnh (<see cref="MainThreadDispatcher{TContext}"/>) và một <see cref="ExternalEvent"/> để
    /// Revit chạy lệnh trên luồng chính khi rảnh.</item>
    /// <item>Sinh mã Bearer mới, mở server HTTP trên 127.0.0.1 cổng ngẫu nhiên.</item>
    /// <item>Ghi file cấu hình MCP (tên server "aichatrevit", kèm mã) vào %LocalAppData%\AIchatREVIT\mcp\ — mỗi Revit một
    /// file riêng nên hai Revit cùng mở không đè nhau. Đường dẫn file đưa cho Claude Code qua <c>--mcp-config</c>.</item>
    /// </list>
    /// Mã Bearer không ghi vào nhật ký, không hiện ra giao diện; file cấu hình bị xoá khi Revit đóng.
    /// </summary>
    internal sealed class McpHost : IDisposable
    {
        private const string ServerInstructions =
            "Tools for the Autodesk Revit model that is open in AIchatREVIT. All lengths are millimetres. Read levels and types first "
            + "(get_model_info, list_levels, list_types), then draw with lists of elements; each change is one undo step in Revit.";

        private readonly MainThreadDispatcher<IRevitBackend> _dispatcher;
        private readonly ExternalEvent _event;
        private readonly McpHttpServer _server;
        private readonly McpClientConfigFile _configFile;
        private readonly int _toolCount;
        private bool _disposed;
        private ActiveDocumentTracker? _activeDocument;
        private UIControlledApplication? _application;

        private McpHost(MainThreadDispatcher<IRevitBackend> dispatcher, ExternalEvent externalEvent, McpHttpServer server, McpClientConfigFile configFile, int toolCount)
        {
            _toolCount = toolCount;
            _dispatcher = dispatcher;
            _event = externalEvent;
            _server = server;
            _configFile = configFile;
        }

        /// <summary>Server đang nghe và chưa gặp lỗi (đợt UX nhóm B: Kiểm tra hệ thống).</summary>
        public bool IsListening => !_disposed && _server.IsRunning;

        /// <summary>Lý do server dừng giữa chừng (nếu có).</summary>
        public string? FaultReason => _server.FaultReason;

        /// <summary>Số lệnh server đưa cho Claude (lệnh Revit và lệnh Skill vẽ).</summary>
        public int ToolCount => _toolCount;

        /// <summary>Gọi trong OnStartup: theo dõi file khách đang xem, để lệnh ghi biết nó được gửi cho file nào.</summary>
        public void Watch(UIControlledApplication application)
        {
            if (_activeDocument == null || _application != null)
            {
                return;
            }

            application.ViewActivated += _activeDocument.OnViewActivated;
            _application = application;
        }

        /// <summary>File khách đang xem lúc gọi (khung chat gọi khi khách bấm gửi, trên luồng chính); null khi không biết.</summary>
        public TurnDocument? DocumentNow() => _activeDocument?.Now();

        /// <summary>Đường dẫn file cấu hình MCP cho Claude Code.</summary>
        public string ConfigPath => _configFile.Path;

        /// <summary>File cấu hình cho thử nghiệm "nạp lệnh theo nhu cầu".</summary>
        public string? OnDemandConfigPath => _configFile.OnDemandPath;

        /// <summary>Gọi trong OnStartup (ngữ cảnh Revit API hợp lệ để tạo ExternalEvent). Lỗi thì ném; App bắt và báo trong khung chat.</summary>
        public static McpHost Start()
        {
            var signal = new ExternalEventSignal();
            var dispatcher = new MainThreadDispatcher<IRevitBackend>(signal, ToolLimits.BusyTimeout, ToolLimits.FinishTimeout);
            var handler = new DispatcherEventHandler(dispatcher);
            ExternalEvent externalEvent = ExternalEvent.Create(handler);
            signal.Event = externalEvent;
            var activeDocument = new ActiveDocumentTracker();
            handler.ActiveDocument = activeDocument;

            McpHttpServer? server = null;
            try
            {
                var tools = new ToolService(dispatcher, SafetyServices.ToolGate, log: SafetyServices.Log, images: RevitImageConsent.Session, progress: AddinServices.ToolProgress); // + hỏi trước khi gửi ảnh view (đợt N6); cổng Xem trước bọc cổng an toàn (đợt N10)
                // Việc B2: gói lệnh (vẽ shop) chỉ bật khi file đang mở thuộc một dự án của add-in.
                tools.PackContextSource = () => new PackContext(ProjectHost.Session?.FileBelongsToProject == true);
                tools.PackFeatureSource = () => ProjectHost.Session?.Allowed != false; // quyền theo máy "Thư mục dự án"
                tools.PackFileStamp = () => ProjectHost.Session?.FileStamp;
                tools.ShopBook = () => ShopStore.OpenFor(ProjectHost.Session); // vẽ shop B1: danh sách tờ, sổ trình duyệt của dự án
                tools.ActiveDocumentKey = () => activeDocument.Key; // lệnh ghi không chạy sang file khách đổi tới
                tools.FileSwitch = SafetyServices.FileSwitch; // đổi file sau khi gửi tin: thẻ "ghi vào file này?"
                tools.ElementViewer = new RevitElementViewer(); // vẽ shop A7: check_3d show
                var options = new McpServerOptions
                {
                    Instructions = ServerInstructions + PackInstructions.Suffix(tools.Packs),
                    OnDemandInstructions = OnDemandTools.Instructions + PackInstructions.OnDemandSuffix(tools.Packs), // chỉ dùng khi khách bật thử nghiệm "nạp lệnh theo nhu cầu"
                    AlwaysLoadTools = OnDemandTools.CoreSet,
                    ServerVersion = typeof(McpHost).Assembly.GetName().Version?.ToString() ?? "0.0.0",
                };
                McpToken token = McpToken.Generate();
                IMcpToolProvider provider = SkillHost.WithSkills(tools, SafetyServices.Log); // + lệnh đọc Skill vẽ (giai đoạn 5)
                // Feedback F3: ask_user, record_choice (không đụng mô hình, chạy trên luồng nền; chờ khách tối đa ApprovalAnswerTimeout).
                // Lớp dự án phải bọc NGOÀI CÙNG: danh sách lệnh của nó đổi theo file đang mở, CompositeToolProvider thì chụp danh sách
                // một lần lúc dựng (bọc ngược lại là mất bốn lệnh dự án). Hai lệnh hỏi đáp chỉ-đọc nên không bị chặn chờ quy tắc.
                provider = McpToolChain.Compose(provider,
                    new CommandLoggedTools(new UserDialogTools(SafetyServices.Questions, SafetyServices.Choices, SafetyServices.AutoTurn), SafetyServices.Log),
                    all => ProjectHost.WithProjects(all, SafetyServices.Log), // + lệnh thư mục dự án (chỉ hiện khi file đang mở thuộc dự án)
                    packs: tools); // lệnh của gói (vẽ shop) chỉ hiện khi gói bật
                int toolCount = provider.ListTools().Count;
                server = new McpHttpServer(provider, token, options);
                server.Faulted += SafetyServices.OnMcpFaulted;
                // Cổng có thể còn mở sau khi đóng Revit nếu tiến trình con còn sống: không chặn server, ghi vào nhật ký lệnh.
                server.InheritanceFailed += reason => SafetyServices.Log.Record(new CommandLogEntry(DateTimeOffset.Now, "mcp_server", "{}", CommandOutcome.Error, null, reason, TimeSpan.Zero));
                server.Start();
                McpClientConfigFile config = McpClientConfigFile.Write(ClaudeWorkspace.ForCurrentUser().DataDirectory, server.Url, server.OnDemandUrl, token, ToolLimits.ClaudeToolTimeout);
                return new McpHost(dispatcher, externalEvent, server, config, toolCount) { _activeDocument = activeDocument };
            }
            catch
            {
                dispatcher.Shutdown();
                server?.Dispose();
                externalEvent.Dispose();
                throw;
            }
        }

        /// <summary>Thiết lập cho Claude Code: file cấu hình MCP và tên tiếng Việt của lệnh.</summary>
        public static ClaudeCodeOptions CreateClaudeOptions(McpHost? host, string? startError)
        {
            return new ClaudeCodeOptions
            {
                McpConfigPath = host?.ConfigPath,
                McpOnDemandConfigPath = host?.OnDemandConfigPath,
                McpServerName = McpServerDefaults.ServerName,
                McpUnavailableReason = host == null ? (startError ?? "không rõ lý do") : null,
                ToolDisplayNames = ProjectHost.WithDisplayNames(ToolPacks.Default.WithDisplayNames(ToolNames.DisplayNames)),
                ToolHidden = ProjectHost.IsToolHidden,
            };
        }

        /// <summary>Revit đóng: không nhận lệnh mới, lệnh đang chờ nhận lỗi, server tắt, file cấu hình bị xoá.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_application != null && _activeDocument != null)
            {
                TryRun(() => _application.ViewActivated -= _activeDocument.OnViewActivated);
            }

            TryRun(_dispatcher.Shutdown);
            TryRun(_server.Dispose);
            TryRun(_configFile.Dispose);
            TryRun(_event.Dispose);
        }

        private static void TryRun(Action action)
        {
            try
            {
                action();
            }
            catch (Exception)
            {
                // Revit đang đóng: bỏ qua.
            }
        }

        /// <summary>Mã file khách đang xem: ghi trên luồng chính, đọc được từ luồng nền.</summary>
        private sealed class ActiveDocumentTracker
        {
            private volatile string? _key;

            public string? Key => _key;

            private volatile Document? _document;

            public void Set(Document? document)
            {
                _document = document;
                _key = RevitBackend.KeyOf(document);
            }

            /// <summary>
            /// File đang xem, để ghi vào tin vừa gửi. Đóng hết file thì Revit không báo ViewActivated: tài liệu cũ đã hết hiệu lực
            /// (<c>IsValidObject</c>) nên coi là không biết. Gọi trên luồng chính.
            /// </summary>
            public TurnDocument? Now()
            {
                try
                {
                    Document? document = _document;
                    return document == null || !document.IsValidObject ? null : new TurnDocument(RevitBackend.KeyOf(document), document.Title);
                }
                catch (Exception)
                {
                    return null; // không đọc được: lượt này không hỏi, chốt đổi file lúc lệnh chờ vẫn còn
                }
            }

            public void OnViewActivated(object? sender, ViewActivatedEventArgs e)
            {
                try
                {
                    Set(e.Document);
                }
                catch (Exception)
                {
                    _key = null; // đọc hỏng: chỉ còn đòi tài liệu sẽ ghi là tài liệu đang xem
                }
            }
        }

        /// <summary>Đánh thức luồng chính: <c>ExternalEvent.Raise()</c>.</summary>
        private sealed class ExternalEventSignal : IMainThreadSignal
        {
            public ExternalEvent? Event { get; set; }

            public void Raise() => Event?.Raise();
        }

        /// <summary>Revit gọi trên luồng chính khi rảnh: chạy mọi lệnh đang chờ. Không ném exception ra Revit.</summary>
        private sealed class DispatcherEventHandler : IExternalEventHandler
        {
            private readonly MainThreadDispatcher<IRevitBackend> _dispatcher;

            public DispatcherEventHandler(MainThreadDispatcher<IRevitBackend> dispatcher)
            {
                _dispatcher = dispatcher;
            }

            public ActiveDocumentTracker? ActiveDocument { get; set; }

            public void Execute(UIApplication app)
            {
                // Đợt LV1: thẻ xác nhận trong khung chat cần UIApplication của lượt này để mở lại khung chat nếu đang đóng.
                using (ApprovalHost.EnterRevitContext(app))
                {
                    ExecuteCore(app);
                }
            }

            private void ExecuteCore(UIApplication app)
            {
                if (BackgroundDocumentScope.Active)
                {
                    return; // đang mở ngầm một file (việc A4): lệnh còn trong hàng đợi, được gọi lại sau
                }

                try
                {
                    UIDocument? active = app.ActiveUIDocument;
                    ActiveDocument?.Set(active?.Document); // phòng khi lỡ một ViewActivated: lần gọi sau khớp lại
                    var backend = new RevitBackend(active?.Document, active == null ? null : new Func<ICollection<ElementId>>(() => active.Selection.GetElementIds()),
                        () => app.ActiveUIDocument?.Document);
                    _dispatcher.Drain(backend);
                }
                catch (Exception)
                {
                    // Drain đã tự bắt lỗi từng lệnh; đây là lưới an toàn cuối cùng.
                    try
                    {
                        _dispatcher.Drain(new RevitBackend(null, null));
                    }
                    catch (Exception)
                    {
                        // Bỏ qua: không ném gì ra Revit.
                    }
                }
            }

            public string GetName() => "AIchatREVIT: MCP";
        }
    }
}
