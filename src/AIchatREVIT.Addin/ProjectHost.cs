using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.History;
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
                                ProjectDocumentReader.ForAddin(),
                                new ApprovalProjectReadConsent(SafetyServices.Approvals, PaneShown),
                                text => SafetyServices.Notices.Post(text));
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

        public static void SetActiveFile(ProjectIdentity? identity) => Session?.SetActiveFile(identity);

        /// <summary>Khung chat đang hiện (gọi từ luồng nền). Không chắc thì false: không hỏi, không đọc.</summary>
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
            catch (Exception)
            {
                return false;
            }
        }
    }
}
