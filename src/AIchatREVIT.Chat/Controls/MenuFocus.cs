using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace AIchatREVIT.Chat.Controls
{
    /// <summary>Bảng nổi mở bằng bàn phím thì đưa con trỏ bàn phím vào mục đầu (đợt UX 3).</summary>
    internal static class MenuFocus
    {
        public static void FirstItemWhenOpenedByKeyboard(FrameworkElement items)
        {
            if (InputManager.Current.MostRecentInputDevice is KeyboardDevice)
            {
                items.Dispatcher.BeginInvoke(DispatcherPriority.Input,
                    new Action(() => items.MoveFocus(new TraversalRequest(FocusNavigationDirection.First))));
            }
        }
    }
}
