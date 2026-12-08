using System;
using System.Windows;
using ClaudeREVIT.Chat.Theming;

namespace ClaudeREVIT.Chat.Views
{
    /// <summary>
    /// Cửa sổ "Giới thiệu": hiện thông tin chẩn đoán do add-in truyền vào, theo bộ màu sáng / tối của Revit.
    /// </summary>
    public partial class AboutWindow : Window
    {
        private readonly IDisposable _theme;

        public AboutWindow(string heading, string details, ThemeState themeState)
        {
            InitializeComponent();
            _theme = ThemeResources.Attach(this, themeState);
            HeadingText.Text = heading;
            DetailsBox.Text = details;
        }

        protected override void OnClosed(EventArgs e)
        {
            _theme.Dispose();
            base.OnClosed(e);
        }

        private void OnCopyClick(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(DetailsBox.Text);
            }
            catch (Exception)
            {
                // Clipboard đang bị chương trình khác giữ: người dùng tự bôi đen và chép.
            }
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
