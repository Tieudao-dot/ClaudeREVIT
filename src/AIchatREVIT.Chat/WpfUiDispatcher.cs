using System;
using System.Windows.Threading;
using AIchatREVIT.Chat.Mvvm;

namespace AIchatREVIT.Chat
{
    /// <summary>Chuyển việc về luồng giao diện của khung chat (luồng chính của Revit), giữ đúng thứ tự.</summary>
    public sealed class WpfUiDispatcher : IUiDispatcher
    {
        private readonly Dispatcher _dispatcher;

        public WpfUiDispatcher(Dispatcher dispatcher)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        }

        public void Post(Action action)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            if (_dispatcher.HasShutdownStarted)
            {
                return; // Revit đang đóng: bỏ qua.
            }

            _dispatcher.BeginInvoke(DispatcherPriority.Normal, action);
        }
    }
}
