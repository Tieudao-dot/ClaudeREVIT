using System;
using System.Threading.Tasks;
using System.Windows.Threading;
using Autodesk.Revit.UI;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Đợt LV1: phần Revit của thẻ xác nhận trong khung chat (<see cref="ApprovalBroker"/>): ngữ cảnh <see cref="UIApplication"/> của lượt
    /// ExternalEvent đang chạy lệnh, cách mở khung chat nếu đang đóng, và cách chờ khách bấm thẻ mà không đóng băng giao diện.
    /// </summary>
    internal static class ApprovalHost
    {
        [ThreadStatic]
        private static UIApplication? _current;

        [ThreadStatic]
        private static CardEnd _lastProblem;

        /// <summary>Vì sao <see cref="EnsureChatPaneShown"/> vừa trả false (chỉ để ghi nhật ký lệnh).</summary>
        public static CardEnd WhyNotShown() => _lastProblem;

        /// <summary>Đặt trong lúc Revit chạy hàng đợi lệnh (<c>McpHost</c>); chỉ có nghĩa trên luồng chính trong khoảng đó.</summary>
        public static IDisposable EnterRevitContext(UIApplication app)
        {
            UIApplication? previous = _current;
            _current = app;
            return new Scope(previous);
        }

        /// <summary>Ngữ cảnh Revit của lượt lệnh đang chạy (chỉ có nghĩa trên luồng chính trong lúc lệnh chạy / chờ thẻ); không có thì null.</summary>
        internal static UIApplication? CurrentApplication => _current;

        /// <summary>
        /// Khung chat đang hiện thì true; đang đóng thì mở lại, rồi true nếu hiện được. Không có ngữ cảnh Revit, hay mở không được: false
        /// (cổng từ chối an toàn, KHÔNG tự đồng ý).
        /// </summary>
        public static bool EnsureChatPaneShown()
        {
            UIApplication? app = _current;
            if (app == null)
            {
                _lastProblem = CardEnd.NoRevitContext;
                return false;
            }

            try
            {
                DockablePane pane = app.GetDockablePane(ChatPaneHost.PaneId);
                if (!pane.IsShown())
                {
                    pane.Show();
                }

                _lastProblem = CardEnd.PaneNotShown; // vẫn chưa hiện ngay sau Show()
                return pane.IsShown();
            }
            catch (Exception)
            {
                _lastProblem = CardEnd.PaneCheckFailed;
                return false;
            }
        }

        private sealed class Scope : IDisposable
        {
            private readonly UIApplication? _previous;

            public Scope(UIApplication? previous)
            {
                _previous = previous;
            }

            public void Dispose() => _current = _previous;
        }
    }

    /// <summary>
    /// Chờ khách bấm thẻ ngay trên luồng chính của Revit (cũng là luồng giao diện của khung chat): bơm tin nhắn của WPF
    /// (<see cref="Dispatcher.PushFrame"/>) tới khi có câu trả lời hoặc hết giờ, nên thẻ vẫn vẽ và nút vẫn bấm được trong lúc lệnh chờ.
    /// Gọi từ luồng khác thì chặn luồng như thường.
    /// </summary>
    internal sealed class DispatcherFrameWaiter : IApprovalWaiter
    {
        private readonly Dispatcher _dispatcher;

        public DispatcherFrameWaiter(Dispatcher dispatcher)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        }

        public bool Wait(Task task, TimeSpan timeout)
        {
            if (task.IsCompleted)
            {
                return true;
            }

            if (!_dispatcher.CheckAccess())
            {
                return new BlockingApprovalWaiter().Wait(task, timeout);
            }

            var frame = new DispatcherFrame();
            task.ContinueWith(_ => _dispatcher.BeginInvoke(new Action(() => frame.Continue = false)), TaskScheduler.Default);
            var timer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher) { Interval = timeout };
            timer.Tick += (sender, args) =>
            {
                timer.Stop();
                frame.Continue = false;
            };
            timer.Start();
            try
            {
                Dispatcher.PushFrame(frame);
            }
            finally
            {
                timer.Stop();
            }

            return task.IsCompleted;
        }
    }
}
