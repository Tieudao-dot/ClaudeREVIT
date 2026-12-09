using System;
using System.Windows;
using AIchatREVIT.Chat.Theming;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>
    /// Hộp hỏi xác nhận theo bộ màu sáng / tối của Revit. Nút mặc định (Enter, Esc) là nút Huỷ, để bấm nhầm không làm gì.
    /// </summary>
    public partial class ConfirmWindow : Window
    {
        private readonly IDisposable _theme;

        public ConfirmWindow(string title, string message, string confirmText, string cancelText, ThemeState themeState)
        {
            InitializeComponent();
            _theme = ThemeResources.Attach(this, themeState);
            Title = title;
            HeadingText.Text = title;
            MessageText.Text = message;
            ConfirmButton.Content = confirmText;
            CancelButton.Content = cancelText;
        }

        protected override void OnClosed(EventArgs e)
        {
            _theme.Dispose();
            base.OnClosed(e);
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
