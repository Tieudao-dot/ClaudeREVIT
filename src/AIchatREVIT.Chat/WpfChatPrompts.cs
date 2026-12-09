using System;
using System.Windows;
using System.Windows.Interop;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Theming;
using AIchatREVIT.Chat.Views;

namespace AIchatREVIT.Chat
{
    /// <summary>Hộp hỏi xác nhận bằng <see cref="ConfirmWindow"/>, nằm trên cửa sổ chính của Revit.</summary>
    public sealed class WpfChatPrompts : IChatPrompts
    {
        private readonly ThemeState _theme;
        private readonly Func<IntPtr> _ownerHandle;

        /// <param name="theme">Bộ màu hiện tại.</param>
        /// <param name="ownerHandle">Cửa sổ chính của Revit (để hộp hỏi nằm giữa và trên Revit); IntPtr.Zero nếu không có.</param>
        public WpfChatPrompts(ThemeState theme, Func<IntPtr> ownerHandle)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _ownerHandle = ownerHandle ?? throw new ArgumentNullException(nameof(ownerHandle));
        }

        public bool Confirm(string title, string message, string confirmText, string cancelText)
        {
            var window = new ConfirmWindow(title, message, confirmText, cancelText, _theme);
            IntPtr owner = IntPtr.Zero;
            try
            {
                owner = _ownerHandle();
            }
            catch (Exception)
            {
                // Không lấy được cửa sổ Revit: hộp hỏi hiện giữa màn hình.
            }

            if (owner != IntPtr.Zero)
            {
                new WindowInteropHelper(window).Owner = owner;
            }
            else
            {
                window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            return window.ShowDialog() == true;
        }
    }
}
