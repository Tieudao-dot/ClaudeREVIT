using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Thư mục dự án trong một phiên Revit: một <see cref="ProjectSession"/> dùng chung cho MCP server và khung chat. Lỗi ở đây không được
    /// làm hỏng MCP server hay khung chat: khi đó add-in chạy như không có dự án.
    /// </summary>
    internal static class ProjectHost
    {
        private static readonly object Sync = new object();
        private static ProjectSession? _session;
        private static bool _failed;
        private static volatile FrameworkElement? _pane;
        private static ProjectPanelViewModel? _panel;
        private static ProjectIdentity? _activeFile; // chỉ đụng trên luồng chính

        public static ProjectSession? Session
        {
            get
            {
                lock (Sync)
                {
                    if (_session == null && !_failed)
                    {
                        try
                        {
                            _session = new ProjectSession(
                                new ProjectStore(ProjectLocations.ForCurrentUser()),
                                ProjectDocumentReader.ForAddin(revit: RevitFileHost.Instance),
                                new ApprovalProjectReadConsent(SafetyServices.Approvals, PaneShown),
                                text => SafetyServices.Notices.Post(text),
                                allowed: () => DeviceHost.ProjectFolderAllowed); // quyền theo máy (phong bì có chữ ký)
                        }
                        catch (Exception)
                        {
                            _failed = true;
                        }
                    }

                    return _session;
                }
            }
        }

        public static IMcpToolProvider WithProjects(IMcpToolProvider tools, ICommandLog? log)
        {
            ProjectSession? session = Session;
            return session == null ? tools : new ProjectToolProvider(tools, session, log);
        }

        public static IChatBackend Wrap(IChatBackend backend)
        {
            ProjectSession? session = Session;
            return session == null ? backend : new ProjectChatBackend(backend, session);
        }

        public static IReadOnlyDictionary<string, string> WithDisplayNames(IReadOnlyDictionary<string, string> names)
        {
            var all = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> pair in names)
            {
                all[pair.Key] = pair.Value;
            }

            foreach (KeyValuePair<string, string> pair in ProjectToolProvider.DisplayNames)
            {
                all[pair.Key] = pair.Value;
            }

            return all;
        }

        /// <summary>Máy không được cấp quyền: lệnh dự án và lệnh của gói không hiện tên ở khung chat (quyền theo máy).</summary>
        public static bool IsToolHidden(string name) =>
            Session?.Allowed == false && (ProjectToolProvider.IsProjectTool(name) || ToolPacks.Default.IsPackTool(name));

        /// <summary>Khung chat vừa dựng.</summary>
        public static void Attach(ClaudeCodeBackend backend, FrameworkElement pane)
        {
            _pane = pane;
            ProjectSession? session = Session;
            if (session != null)
            {
                backend.ConversationChanged += (s, e) => session.ConversationChanged();
            }
        }

        /// <summary>
        /// Bảng "Dự án" và các thẻ (TM4): tạo một lần cùng khung chat và gắn làm nơi hiện thẻ ý. Lỗi ở đây thì khung chat chạy không có
        /// nút thư mục.
        /// </summary>
        public static void AttachPanel(ChatViewModel chat, IUiDispatcher dispatcher)
        {
            ProjectSession? session = Session;
            if (session == null || _panel != null)
            {
                return;
            }

            try
            {
                var panel = new ProjectPanelViewModel(session, dispatcher, new WpfProjectFolderPicker(AddinServices.RevitWindow));
                chat.AttachProjects(panel);
                DeviceHost.Service.Changed += (s, e) => session.NotifyAccessChanged(); // phong bì mới: ẩn / hiện lại
                session.IdeaSink = panel;
                _panel = panel;
                panel.SetActiveFile(_activeFile);
            }
            catch (Exception)
            {
                // Không dựng được: trợ lý báo "chưa hiện được thẻ ý".
            }
        }

        public static void SetActiveFile(ProjectIdentity? identity)
        {
            _activeFile = identity;
            Session?.SetActiveFile(identity);
            _panel?.SetActiveFile(identity);
        }

        /// <summary>Tài liệu đang hiện vừa lưu sang danh tính khác ("Lưu thành"): bảng Dự án hỏi có gắn file mới không.</summary>
        public static void SavedAs(ProjectIdentity oldFile, ProjectIdentity newFile) => _panel?.OnSavedAs(oldFile, newFile);

        /// <summary>
        /// Khung chat đang hiện (gọi từ luồng nền). Không chắc thì false: không hỏi, không đọc. Từ bước gộp, thẻ hỏi đọc file hiện ở cửa sổ
        /// thẻ (feedback F1) nên khách cần thấy được thẻ theo cả hai điều kiện: khung chat đang hiện (kiểm ở đây) VÀ cửa sổ thẻ mở được
        /// (không mở được thì <c>CardDeskViewModel.WindowFailed</c> trả lời "Không").
        /// </summary>
        private static bool PaneShown()
        {
            FrameworkElement? pane = _pane;
            if (pane == null)
            {
                return false;
            }

            try
            {
                return pane.Dispatcher.Invoke(() => pane.IsVisible, DispatcherPriority.Normal, CancellationToken.None, TimeSpan.FromSeconds(5));
            }
            catch (TimeoutException)
            {
                throw; // Revit đang bận: không phải khung đóng, cũng không phải khách từ chối (ApprovalProjectReadConsent lo)
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
