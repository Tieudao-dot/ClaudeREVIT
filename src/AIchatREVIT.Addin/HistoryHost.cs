using System;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Nối lịch sử trò chuyện theo từng file dự án (đợt N7, lõi ở <see cref="ChatHistoryController"/>) với sự kiện của Revit. Lớp này
    /// chỉ đăng ký sự kiện và đọc tài liệu; mọi quyết định nằm ở <see cref="HistoryEventRouter"/> (test được không cần Revit):
    /// <list type="bullet">
    /// <item><c>ViewActivated</c>: khung chat theo file của view đang mở (đang có lượt chạy thì đổi sau khi lượt xong);</item>
    /// <item><c>DocumentOpened</c>: chỉ đọc lại tài liệu đã xem (đường dẫn có thể đến muộn); không đổi khung chat;</item>
    /// <item><c>DocumentSaved</c>, <c>DocumentSavedAs</c>: lưu lần đầu, Save As, lưu thành file trung tâm thì lịch sử đi theo danh tính
    /// mới của file;</item>
    /// <item><c>DocumentClosing</c> rồi <c>DocumentClosed</c>: file đóng xong thật (<c>Status</c> là <c>Succeeded</c>) mới ghi lịch sử và
    /// bỏ khỏi bộ nhớ. <c>DocumentClosing</c> huỷ được (khách bấm Cancel ở hộp "lưu thay đổi?", add-in khác huỷ) và theo tài liệu
    /// RevitAPI.xml, <c>DocumentClosed</c> vẫn được gọi cả khi việc đóng bị huỷ hay lỗi; hai sự kiện khớp nhau bằng
    /// <c>DocumentId</c> (bước test N7);</item>
    /// <item><c>ApplicationClosing</c>: chỉ ghi. Vẫn nghe tiếp (còn lưu ở hộp hỏi, hay huỷ thoát); gỡ đăng ký ở
    /// <see cref="Shutdown"/> (<c>OnShutdown</c>).</item>
    /// </list>
    /// Sự kiện của Revit chạy trên luồng chính, cũng là luồng giao diện của khung chat. Không handler nào để lỗi lọt ra Revit:
    /// lịch sử lỗi thì khung chat vẫn chạy như trước (không nhớ qua lần mở Revit).
    /// </summary>
    internal static class HistoryHost
    {
        private static readonly HistoryJournal? Journal = CreateJournal();
        private static readonly HistoryEventRouter Router = new HistoryEventRouter(Journal);
        private static UIControlledApplication? _application;
        private static ChatHistoryController? _controller;

        /// <summary>Nhật ký chẩn đoán <c>logs\history.log</c>, cùng thư mục và giới hạn cỡ / số file với nhật ký lệnh.</summary>
        private static HistoryJournal? CreateJournal()
        {
            try
            {
                var file = new CommandLogFile(SafetyServices.LogDirectory, SensitiveText.Redact,
                    filePrefix: HistoryJournal.FilePrefix, header: HistoryJournal.Header);
                return new HistoryJournal(file.AppendLine);
            }
            catch (Exception)
            {
                return null; // không có nhật ký thì thôi: lịch sử vẫn chạy
            }
        }

        /// <summary>Revit khởi động (gọi khi đăng ký khung chat): nghe sự kiện tài liệu, chưa đọc gì trên đĩa.</summary>
        public static void Start(UIControlledApplication application)
        {
            try
            {
                if (_application != null)
                {
                    return;
                }

                _application = application;
                // Thư mục dự án đi theo đúng danh tính file mà lịch sử dùng (bước gộp): file đang xem, file đóng, "Lưu thành".
                Router.ActiveFileChanged += ProjectHost.SetActiveFile;
                Router.SavedAs += ProjectHost.SavedAs;
                application.ViewActivated += OnViewActivated;
                application.ApplicationClosing += OnApplicationClosing;
                application.ControlledApplication.DocumentOpened += OnDocumentOpened;
                application.ControlledApplication.DocumentClosing += OnDocumentClosing;
                application.ControlledApplication.DocumentClosed += OnDocumentClosed;
                application.ControlledApplication.DocumentSaved += OnDocumentSaved;
                application.ControlledApplication.DocumentSavedAs += OnDocumentSavedAs;
            }
            catch (Exception)
            {
                // Không nghe được sự kiện: khung chat chạy không có lịch sử theo file.
            }
        }

        /// <summary>Add-in tắt hẳn (<c>OnShutdown</c>): ghi lần cuối và gỡ đăng ký.</summary>
        public static void Shutdown()
        {
            UIControlledApplication? application = _application;
            if (application == null)
            {
                return;
            }

            _application = null;
            Router.ActiveFileChanged -= ProjectHost.SetActiveFile;
            Router.SavedAs -= ProjectHost.SavedAs;
            Run("Shutdown", Router.Shutdown);
            Run("Unsubscribe", () =>
            {
                application.ViewActivated -= OnViewActivated;
                application.ApplicationClosing -= OnApplicationClosing;
                application.ControlledApplication.DocumentOpened -= OnDocumentOpened;
                application.ControlledApplication.DocumentClosing -= OnDocumentClosing;
                application.ControlledApplication.DocumentClosed -= OnDocumentClosed;
                application.ControlledApplication.DocumentSaved -= OnDocumentSaved;
                application.ControlledApplication.DocumentSavedAs -= OnDocumentSavedAs;
            });
        }

        private static IAssistantDataCleaner? _cleaner;

        /// <summary>Phần dọn bản ghi Claude Code tự giữ, cho "Xoá toàn bộ lịch sử". Gọi trước <see cref="Attach"/>.</summary>
        public static void UseAssistantData(IAssistantDataCleaner? cleaner) => _cleaner = cleaner;

        /// <summary>Khung chat vừa dựng: gắn lịch sử (thư mục <c>%LocalAppData%\AIchatREVIT\history\</c>) và theo file đang mở.</summary>
        public static void Attach(ChatViewModel viewModel, ClaudeCodeBackend backend, IUiDispatcher dispatcher)
        {
            try
            {
                if (_application == null || _controller != null)
                {
                    return;
                }

                string dataDirectory = ClaudeWorkspace.ForCurrentUser().DataDirectory;
                var controller = new ChatHistoryController(
                    new ChatHistoryStore(dataDirectory),
                    new ChatHistorySettingsFile(dataDirectory),
                    new ClaudeSessionMemory(backend));
                controller.AttachExportTarget(new AIchatREVIT.Chat.WpfConversationExportDialog()); // đợt UX 2, đợt C (U16): nút Xuất
                controller.AttachAssistantData(_cleaner, SafetyServices.Log);
                if (Journal != null)
                {
                    controller.AttachJournal(Journal);
                }

                viewModel.AttachHistory(controller);
                _controller = controller;
                Router.Attach(controller);
            }
            catch (Exception ex)
            {
                Journal?.Failed("Attach", ex);
                // Lịch sử lỗi: khung chat vẫn dùng được, chỉ không nhớ theo file.
            }
        }

        private static void OnViewActivated(object? sender, ViewActivatedEventArgs e)
        {
            Run("ViewActivated", () =>
            {
                Document? document = e.CurrentActiveView?.Document;
                if (document != null)
                {
                    Router.ViewActivated(RevitUiCompat.ReadDocumentFacts(document));
                }
            });
        }

        private static void OnDocumentOpened(object? sender, DocumentOpenedEventArgs e)
        {
            Run("DocumentOpened", () =>
            {
                if (e.Status == RevitAPIEventStatus.Succeeded && e.Document != null)
                {
                    Router.DocumentOpened(RevitUiCompat.ReadDocumentFacts(e.Document));
                }
                else
                {
                    Router.Ignored("DocumentOpened", e.Status.ToString());
                }
            });
        }

        private static void OnDocumentSaved(object? sender, DocumentSavedEventArgs e) =>
            Saved("DocumentSaved", e.Status, () => e.Document, savedAs: false);

        private static void OnDocumentSavedAs(object? sender, DocumentSavedAsEventArgs e) =>
            Saved("DocumentSavedAs", e.Status, () => e.Document, savedAs: true);

        private static void Saved(string eventName, RevitAPIEventStatus status, Func<Document?> read, bool savedAs)
        {
            Run(eventName, () =>
            {
                Document? document = status == RevitAPIEventStatus.Succeeded ? read() : null;
                if (document != null)
                {
                    Router.DocumentSaved(RevitUiCompat.ReadDocumentFacts(document), savedAs);
                }
                else
                {
                    Router.Ignored(eventName, status.ToString());
                }
            });
        }

        private static void OnDocumentClosing(object? sender, DocumentClosingEventArgs e)
        {
            Run("DocumentClosing", () =>
            {
                // Tài liệu chỉ đọc được trong sự kiện này (DocumentClosed không còn Document).
                Document? document = e.Document;
                if (document != null)
                {
                    Router.DocumentClosing(e.DocumentId, RevitUiCompat.ReadDocumentFacts(document));
                }
            });
        }

        private static void OnDocumentClosed(object? sender, DocumentClosedEventArgs e)
        {
            // Đóng bị huỷ hoặc lỗi (Status khác Succeeded): file vẫn mở, khung chat giữ nguyên cuộc trò chuyện.
            Run("DocumentClosed", () => Router.DocumentClosed(e.DocumentId, e.Status == RevitAPIEventStatus.Succeeded));
        }

        private static void OnApplicationClosing(object? sender, ApplicationClosingEventArgs e) => Run("ApplicationClosing", Router.ApplicationClosing);

        private static void Run(string where, Action action)
        {
            if (BackgroundDocumentScope.Active && where != "Shutdown" && where != "Unsubscribe" && where != "ApplicationClosing")
            {
                return; // tài liệu mở ngầm (việc A4) không phải file khách đang vẽ
            }

            try
            {
                action();
            }
            catch (Exception ex)
            {
                Journal?.Failed(where, ex); // chỉ tên loại lỗi
                // Sự kiện của Revit: không để lỗi của lịch sử lọt ra Revit.
            }
        }
    }
}
