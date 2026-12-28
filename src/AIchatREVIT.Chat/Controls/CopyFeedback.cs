using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace AIchatREVIT.Chat.Controls
{
    /// <summary>Chép chữ vào bộ nhớ tạm rồi đổi nút thành "Đã chép" trong <see cref="Ux3Limits.CopiedFeedback"/> (đợt UX 3, ý 2).</summary>
    internal static class CopyFeedback
    {
        /// <summary>Hẹn giờ trả chữ của từng nút; bấm lại thì đếm lại từ đầu.</summary>
        private static readonly DependencyProperty TimerProperty =
            DependencyProperty.RegisterAttached("Timer", typeof(DispatcherTimer), typeof(CopyFeedback));

        public static void Copy(Button button, string text, string label)
        {
            try
            {
                Clipboard.SetText(text);
            }
            catch (Exception)
            {
                // Clipboard đang bị chương trình khác giữ: bỏ qua, không báo "Đã chép", người dùng bấm lại.
                return;
            }

            (button.GetValue(TimerProperty) as DispatcherTimer)?.Stop();
            Show(button, ChatTexts.Copied);

            var timer = new DispatcherTimer(DispatcherPriority.Normal, button.Dispatcher) { Interval = Ux3Limits.CopiedFeedback };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                button.ClearValue(TimerProperty);
                Show(button, label);
            };
            button.SetValue(TimerProperty, timer);
            timer.Start();
        }

        private static void Show(Button button, string label)
        {
            button.Content = label;
            AutomationProperties.SetName(button, label);
        }
    }
}
