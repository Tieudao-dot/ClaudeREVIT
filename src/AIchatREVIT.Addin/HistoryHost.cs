using System;
using System.Collections.Generic;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Nối lịch sử trò chuyện theo từng file dự án (đợt N7, lõi ở <see cref="ChatHistoryController"/>) với sự kiện của Revit:
    /// <list type="bullet">
    /// <item><c>ViewActivated</c>: khung chat theo file của view đang mở (đang có lượt chạy thì đổi sau khi lượt xong);</item>
    /// <item><c>DocumentSaved</c>, <c>DocumentSavedAs</c>: lưu lần đầu, Save As, lưu thành file trung tâm thì lịch sử đi theo danh tính
    /// mới của file;</item>
    /// <item><c>DocumentClosing</c> rồi <c>DocumentClosed</c>: file đóng xong thật (<c>Status</c> là <c>Succeeded</c>) mới ghi lịch sử và
    /// bỏ khỏi bộ nhớ. <c>DocumentClosing</c> huỷ được (khách bấm Cancel ở hộp "lưu thay đổi?", add-in khác huỷ) và theo tài liệu
    /// RevitAPI.xml, <c>DocumentClosed</c> vẫn được gọi cả khi việc đóng bị huỷ hay lỗi; hai sự kiện khớp nhau bằng
    /// <c>DocumentId</c> (bước test N7) qua <see cref="DocumentCloseTracker"/> (dùng chung cách với <c>PromptHost</c>, bước khép K3);</item>
    /// <item><c>ApplicationClosing</c>: ghi cuộc trò chuyện đang hiện, gỡ mọi đăng ký sự kiện.</item>
    /// </list>
    /// Sự kiện của Revit chạy trên luồng chính, cũng là luồng giao diện của khung chat. Không handler nào để lỗi lọt ra Revit:
    /// lịch sử lỗi thì khung chat vẫn chạy như trước (không nhớ qua lần mở Revit).
    /// </summary>
    internal static class HistoryHost
    {
        private static readonly Dictionary<string, ProjectIdentity> Identities = new Dictionary<string, ProjectIdentity>(StringComparer.Ordinal);

        /// <summary>Tài liệu đang đóng: <c>DocumentId</c> của cặp sự kiện DocumentClosing / DocumentClosed → mã tài liệu trong phiên.</summary>
        private static readonly DocumentCloseTracker Closing = new DocumentCloseTracker();
        private static UIControlledApplication? _application;
        private static ChatHistoryController? _controller;
        private static ProjectIdentity? _lastActive;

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
                application.ViewActivated += OnViewActivated;
                application.ApplicationClosing += OnApplicationClosing;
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
                viewModel.AttachHistory(controller);
                _controller = controller;
                if (_lastActive != null)
                {
                    controller.ActivateDocument(_lastActive);
                }
            }
            catch (Exception)
            {
                // Lịch sử lỗi: khung chat vẫn dùng được, chỉ không nhớ theo file.
            }
        }

        private static void OnViewActivated(object? sender, ViewActivatedEventArgs e)
        {
            Run(() =>
            {
                Document? document = e.CurrentActiveView?.Document;
                if (document == null)
                {
                    return;
                }

                ProjectIdentity identity = IdentityOf(document, refresh: false);
                _lastActive = identity;
                ProjectHost.SetActiveFile(identity);
                _controller?.ActivateDocument(identity);
            });
        }

        private static void OnDocumentSaved(object? sender, DocumentSavedEventArgs e)
        {
            if (e.Status == RevitAPIEventStatus.Succeeded)
            {
                Refresh(e.Document);
            }
        }

        private static void OnDocumentSavedAs(object? sender, DocumentSavedAsEventArgs e)
        {
            if (e.Status == RevitAPIEventStatus.Succeeded)
            {
                Refresh(e.Document, savedAs: true);
            }
        }

        private static void Refresh(Document? document, bool savedAs = false)
        {
            Run(() =>
            {
                if (document == null)
                {
                    return;
                }

                Identities.TryGetValue(RevitUiCompat.DocumentKey(document), out ProjectIdentity? before);
                ProjectIdentity identity = IdentityOf(document, refresh: true);
                if (_lastActive != null && string.Equals(_lastActive.RuntimeKey, identity.RuntimeKey, StringComparison.Ordinal))
                {
                    _lastActive = identity;
                    ProjectHost.SetActiveFile(identity);
                }

                _controller?.DocumentIdentityChanged(identity);
                if (savedAs && before != null)
                {
                    ProjectHost.SavedAs(before, identity);
                }
            });
        }

        private static void OnDocumentClosing(object? sender, DocumentClosingEventArgs e)
        {
            Run(() =>
            {
                // Chỉ ghi nhớ: việc đóng còn có thể bị huỷ. Tài liệu chỉ đọc được trong sự kiện này (DocumentClosed không còn Document).
                Document? document = e.Document;
                if (document != null)
                {
                    Closing.Closing(e.DocumentId, RevitUiCompat.DocumentKey(document));
                }
            });
        }

        private static void OnDocumentClosed(object? sender, DocumentClosedEventArgs e)
        {
            Run(() =>
            {
                // Đóng bị huỷ hoặc lỗi (Status khác Succeeded): file vẫn mở, khung chat giữ nguyên cuộc trò chuyện.
                string? key = Closing.Closed(e.DocumentId, e.Status == RevitAPIEventStatus.Succeeded);
                if (key == null)
                {
                    return;
                }

                Identities.Remove(key);
                if (_lastActive != null && string.Equals(_lastActive.RuntimeKey, key, StringComparison.Ordinal))
                {
                    _lastActive = null;
                    ProjectHost.SetActiveFile(null);
                }

                _controller?.CloseDocument(key);
            });
        }

        private static void OnApplicationClosing(object? sender, ApplicationClosingEventArgs e)
        {
            Run(() => _controller?.Flush());
            Run(Stop);
        }

        private static void Stop()
        {
            UIControlledApplication? application = _application;
            if (application == null)
            {
                return;
            }

            application.ViewActivated -= OnViewActivated;
            application.ApplicationClosing -= OnApplicationClosing;
            application.ControlledApplication.DocumentClosing -= OnDocumentClosing;
            application.ControlledApplication.DocumentClosed -= OnDocumentClosed;
            application.ControlledApplication.DocumentSaved -= OnDocumentSaved;
            application.ControlledApplication.DocumentSavedAs -= OnDocumentSavedAs;
            _application = null;
            Identities.Clear();
            Closing.Clear();
        }

        /// <summary>Danh tính đã đọc của tài liệu (đọc lại khi <paramref name="refresh"/>: vừa lưu, có thể đã đổi đường dẫn).</summary>
        private static ProjectIdentity IdentityOf(Document document, bool refresh)
        {
            if (!refresh && Identities.TryGetValue(RevitUiCompat.DocumentKey(document), out ProjectIdentity? known))
            {
                return known;
            }

            DocumentFacts facts = RevitUiCompat.ReadDocumentFacts(document);
            ProjectIdentity identity = ProjectIdentity.From(facts);
            Identities[facts.RuntimeKey] = identity;
            return identity;
        }

        private static void Run(Action action)
        {
            try
            {
                action();
            }
            catch (Exception)
            {
                // Sự kiện của Revit: không để lỗi của lịch sử lọt ra Revit.
            }
        }
    }
}
