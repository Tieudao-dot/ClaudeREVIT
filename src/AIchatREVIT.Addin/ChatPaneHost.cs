using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Autodesk.Revit.UI;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.Settings;
using AIchatREVIT.Chat.Theming;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Chat.Views;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Đăng ký khung chat làm dockable pane của Revit và bật / tắt nó.
    /// </summary>
    /// <remarks>
    /// Theo tài liệu Revit API (09/12/2026, xem docs/ban-giao/gd1.md): đăng ký bằng
    /// <c>UIControlledApplication.RegisterDockablePane</c> trong <c>OnStartup</c>; Revit gọi <c>SetupDockablePane</c> lúc
    /// dựng giao diện để lấy nội dung WPF và vị trí ban đầu; đăng ký trùng mã thì Revit ném ArgumentException.
    /// Sau lần đầu, Revit tự nhớ vị trí (neo, thả nổi, gộp tab) của khung; <c>Show()</c> mở lại ở chỗ cũ.
    /// Nội dung (trang WPF) tạo một lần và giữ suốt phiên: ẩn / hiện không tạo lại gì, nên không rò tài nguyên.
    /// </remarks>
    internal sealed class ChatPaneHost : IDockablePaneProvider, IDisposable
    {
        /// <summary>Mã cố định của khung chat: đổi thì Revit coi là khung khác và quên vị trí đã nhớ.</summary>
        public static readonly Guid PaneGuid = new Guid("6B0E6A8E-3C1F-4F55-9A43-2D6C3A1B7E21");

        private readonly ThemeState _theme;
        private ChatPane? _page;
        private FirstRunPanel? _firstRun;
        private CardPrompts? _prompts;
        private CardWindows? _cardWindows;
        private bool _disposed;

        private ChatPaneHost(ThemeState theme)
        {
            _theme = theme;
        }

        public static DockablePaneId PaneId => new DockablePaneId(PaneGuid);

        /// <summary>Lỗi khi tạo nội dung khung (nếu có), để nút Chat báo cho người dùng.</summary>
        public Exception? ContentError { get; private set; }

        public static ChatPaneHost Register(UIControlledApplication application, ThemeState theme)
        {
            var host = new ChatPaneHost(theme);
            application.RegisterDockablePane(PaneId, ChatTexts.PaneTitle, host);
            // Thứ tự (bước gộp G3): lịch sử đăng ký trước nên khi đổi view, khung chat đổi sang cuộc trò chuyện của file đó rồi
            // phần gợi ý mới đọc tình trạng mô hình của file.
            HistoryHost.Start(application); // Lịch sử trò chuyện theo từng file dự án (đợt N7): nghe sự kiện tài liệu.
            PromptHost.Register(application); // đợt N8: đếm bước Ctrl+Z, tình trạng mô hình cho gợi ý (PromptHost.cs)
            UndoHost.Register(application); // đợt LV1-HT: sổ bước hoàn tác và nút Hoàn tác (UndoHost.cs)
            SelectionHost.Register(application); // đợt UX 2, đợt B (U2): nhãn "Đang chọn N phần tử" (SelectionHost.cs)
            CreatedElementsHost.Register(); // đợt UX 2, đợt B (U4): thẻ "Đã tạo" (CreatedElementsHost.cs)
            return host;
        }

        public void SetupDockablePane(DockablePaneProviderData data)
        {
            // Revit gọi hàm này lúc dựng giao diện: không được để lỗi lọt ra ngoài.
            try
            {
                data.FrameworkElement = GetOrCreateContent();
                data.InitialState = new DockablePaneState
                {
                    DockPosition = DockPosition.Right,
                    MinimumWidth = (int)RevitTheme.PaneMinWidth,
                };
                data.VisibleByDefault = false;
            }
            catch (Exception ex)
            {
                ContentError = ex;
                try
                {
                    data.FrameworkElement = CreateErrorContent(ex);
                }
                catch (Exception)
                {
                    // Không còn cách hiện lỗi trong khung; nút Chat sẽ báo bằng hộp thoại.
                }
            }
        }

        /// <summary>
        /// Nút Giới thiệu: hiện khung chat (nếu đang ẩn) rồi mở Cài đặt tới phần Kiểm tra hệ thống. False nếu khung chat chưa dựng / chưa hiện
        /// được (chưa mở dự án nên Revit không hiện bảng, lỗi dựng khung): nơi gọi đi đường thông báo dự phòng.
        /// </summary>
        public static bool OpenDiagnostics(UIApplication uiApplication)
        {
            ChatPaneHost? host = AddinServices.ChatPane;
            if (host == null)
            {
                return false;
            }

            DockablePane pane = uiApplication.GetDockablePane(PaneId);
            if (!pane.IsShown())
            {
                pane.Show();
            }

            ChatPane? page = host._page;
            if (!pane.IsShown() || page == null)
            {
                return false;
            }

            page.ViewModel.Settings.Open(SettingsSection.Diagnostics);
            return true;
        }

        /// <summary>Bấm nút Chat: đang hiện thì ẩn, đang ẩn thì hiện. Trả false nếu bấm hiện mà khung không hiện.</summary>
        public static bool Toggle(UIApplication uiApplication)
        {
            DockablePane pane = uiApplication.GetDockablePane(PaneId);
            if (pane.IsShown())
            {
                pane.Hide();
                return true;
            }

            pane.Show();
            return pane.IsShown();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            SafetyServices.Approvals.Attach(null, null); // khung chat đóng: mọi câu hỏi của cổng từ đây là "Không"
            SafetyServices.Questions.Attach(null);
            _cardWindows?.Dispose(); // trước khung chat: đóng cửa sổ thẻ, rồi thẻ còn chờ thành "Không" khi view model đóng
            _cardWindows = null;
            ChatNotice.Detach(_prompts);
            _prompts?.Attach(null);
            _prompts = null;
            _firstRun?.Dispose();
            _firstRun = null;
            _page?.Dispose();
            _page = null;
        }

        private FrameworkElement GetOrCreateContent()
        {
            if (_page == null)
            {
                // Bên trả lời thật: chạy Claude Code đã cài trên máy (giai đoạn 2). Tìm claude.exe và kiểm phiên bản chỉ làm
                // khi khung chat hiện lên lần đầu hoặc khi gửi tin, không làm lúc Revit khởi động. Claude Code nạp MCP server
                // của add-in (giai đoạn 3) qua file cấu hình McpHost đã ghi.
                ClaudeCodeServices claude = ClaudeCodeServices.CreateDefault(McpHost.CreateClaudeOptions(AddinServices.Mcp, AddinServices.McpStartError));
                DeviceHost.UseClaudeInstallation(claude.Installation);
                // Đợt LV1-TB: hỏi xác nhận (xoá skill, đăng xuất, xoá lịch sử…) và thông báo cũng là thẻ trong khung chat, không còn cửa sổ ngoài.
                var prompts = new CardPrompts();
                var uiDispatcher = new WpfUiDispatcher(Dispatcher.CurrentDispatcher);
                var viewModel = new ChatViewModel(
                    new AutoChatBackend(SafetyServices.Guard(claude.Backend), SafetyServices.AutoTurn), // ô "Tự động": công tắc theo lượt và lời dặn
                    uiDispatcher,
                    claude.Account,
                    prompts);

                // Đợt LV1: thẻ xác nhận của cổng an toàn nằm trong khung chat (thay hộp TaskDialog của Revit). Lệnh chờ khách bấm thẻ bằng
                // cách bơm tin nhắn của luồng giao diện; khung chat đang đóng thì mở lại, không mở được thì từ chối (không tự đồng ý).
                viewModel.DocumentAtSend = () => AddinServices.Mcp?.DocumentNow(); // thẻ "ghi vào file này?"
                var approval = new ApprovalCardViewModel(uiDispatcher) { ElementViewer = new RevitElementViewer() }; // đợt UX 2 (U3): nút "Cho tôi xem"
                viewModel.AttachApproval(approval);
                // Feedback F1 / F3: thẻ và câu hỏi hiện ở cửa sổ riêng thuộc cửa sổ Revit; báo cáo điều tự chọn lấy từ sổ chung.
                viewModel.Desk.AttachChoices(SafetyServices.Choices);
                _cardWindows = new CardWindows(viewModel, _theme, AddinServices.RevitWindow);
                SafetyServices.Questions.Attach(approval);
                SafetyServices.Approvals.UseWaiter(new DispatcherFrameWaiter(Dispatcher.CurrentDispatcher));
                SafetyServices.Approvals.Attach(approval, ApprovalHost.EnsureChatPaneShown, ApprovalHost.WhyNotShown);
                prompts.Attach(approval, new DispatcherFrameWaiter(Dispatcher.CurrentDispatcher));
                ChatNotice.Attach(prompts);
                _prompts = prompts;

                // Mục "Skill vẽ" (giai đoạn 5); kho skill lỗi thì khung chat vẫn chạy, chỉ không có mục này.
                SkillsPanelViewModel? skills = SkillHost.CreatePanel(uiDispatcher, _theme, AddinServices.RevitWindow, prompts);
                if (skills != null)
                {
                    viewModel.AttachSkills(skills);
                    viewModel.AttachAdminCardMemory(SeenMarks("admin-skill-card.json")); // feedback F4: mỗi bộ skill Admin mới chỉ nhắc một lần
                }

                // Thẻ quản lý thiết bị (kích hoạt, thời hạn, thông báo) ghim ở đầu khung chat.
                viewModel.AttachDevice(DeviceHost.CreateCards(uiDispatcher));
                viewModel.AttachGreeting(new GreetingViewModel(DeviceHost.Service, uiDispatcher, SeenMarks("greeting.json"))); // lời chào: chỉ lần đầu trên máy (feedback F4)

                // Cài đặt: model và mức suy nghĩ khách chọn đặt vào lượt chạy sau; lưu ở %LocalAppData%\AIchatREVIT\settings\.
                IChatPreferencesStore preferences;
                try
                {
                    preferences = new ChatPreferencesFile(SafetyServices.DataDirectory);
                }
                catch (Exception)
                {
                    preferences = new MemoryChatPreferencesStore(); // Không có thư mục dữ liệu: lựa chọn chỉ giữ tới khi đóng Revit.
                }

                ClaudeCodeOptions? claudeOptions = claude.Options;
                viewModel.AttachSettings(preferences, run =>
                {
                    if (claudeOptions != null)
                    {
                        claudeOptions.RunPreferences = run;
                    }
                });
                // Feedback F4 (22/12/2026): không gắn thẻ "Bắt đầu" nữa; chưa cài / chưa đăng nhập thì chỉ còn dòng nhắc gọn kèm một nút
                // (ShowAccountNag). Muốn đưa thẻ về: gọi viewModel.AttachGettingStarted(new GettingStartedFile(SafetyServices.DataDirectory)).

                // Đợt UX 2, đợt B (U10): "Câu của tôi" ở %LocalAppData%\AIchatREVIT\settings\saved-prompts.json.
                try
                {
                    viewModel.AttachSavedPrompts(new SavedPromptsFile(SafetyServices.DataDirectory));
                }
                catch (Exception)
                {
                    viewModel.AttachSavedPrompts(new MemorySavedPromptsStore());
                }

                viewModel.AttachToolProgress(new ToolProgressFeed(AddinServices.ToolProgress)); // đợt UX nhóm D: tiến độ lệnh dài và nút Dừng
                // Đợt UX nhóm B: Kiểm tra hệ thống và Xuất gói báo lỗi (hộp chọn nơi lưu mặc định Desktop).
                var checkHost = new SystemCheckHost(claude.Installation, claude.Account,
                    name => WpfSupportBundleDialog.ChooseSavePath(name, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)));
                viewModel.AttachDiagnostics(checkHost);
                viewModel.AttachContextUsage(() => claude.Backend.LastContextUsage);
                ContextUsageLog.Attach(claude.Backend); // logs\context.log: chỉ có số
                viewModel.AttachIntro(SafetyServices.IntroLines); // 15/12/2026: mục Cài đặt > Giới thiệu
                viewModel.AttachPreview(SafetyServices.Preview); // đợt N10: nút Xem trước, thẻ Sẽ làm
                viewModel.AttachAuto(SafetyServices.AutoTurn); // ô tick "Tự động" (bên trả lời đã bọc AutoChatBackend ở trên)
                viewModel.AttachFileTools(new WpfAttachmentPicker(), new WpfImagePreparer()); // feedback F2: đính kèm ảnh, Word theo tin
                PromptHost.Attach(viewModel); // đợt N8: gợi ý câu lệnh, Làm lại câu trước, Đính kèm bảng
                UndoHost.Attach(viewModel, uiDispatcher); // đợt LV1-HT: nút Hoàn tác (sau thẻ xác nhận và Cài đặt; công tắc mặc định tắt)
                CreatedElementsHost.Attach(viewModel); // đợt UX 2, đợt B (U4): thẻ "Đã tạo" (sau nút Hoàn tác: số liệu lấy từ sổ bước của nó)
                SelectionHost.Attach(viewModel); // đợt UX 2, đợt B (U2)

                HistoryHost.UseAssistantData(claude.Cleaner);
                HistoryHost.Attach(viewModel, claude.Backend, uiDispatcher); // Lịch sử trò chuyện theo từng file dự án (đợt N7).
                ProjectHost.AttachPanel(viewModel, uiDispatcher); // TM4: nút thư mục, bảng Dự án, thẻ ý (trước khi dựng trang để nút buộc được)
                _page = new ChatPane(viewModel, _theme);
                ProjectHost.Attach(claude.Backend, _page); // thư mục dự án: thẻ hỏi đọc chỉ khi khung đang hiện; cuộc trò chuyện mới thì tính lại
                _firstRun = FirstRunPanel.Attach(_page, new FirstRunViewModel(SafetyServices.FirstRun));
            }

            return _page;
        }

        /// <summary>Nơi nhớ "đã hiện rồi" của một thông báo, ở %LocalAppData%\AIchatREVIT\settings\; không có thư mục thì chỉ nhớ trong phiên.</summary>
        private static IFirstRunStore SeenMarks(string fileName)
        {
            try
            {
                return new FirstRunFileStore(SafetyServices.DataDirectory, fileName);
            }
            catch (Exception)
            {
                return new MemoryFirstRunStore();
            }
        }

        private static FrameworkElement CreateErrorContent(Exception ex)
        {
            // Không dùng theme ở đây: chính phần dựng giao diện có thể là chỗ hỏng.
            return new TextBlock
            {
                Text = ChatTexts.PaneLoadFailed + "\n\n" + ex.GetType().Name + ": " + ex.Message,
                TextWrapping = TextWrapping.Wrap,
            };
        }
    }
}
