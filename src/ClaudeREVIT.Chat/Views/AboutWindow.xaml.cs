using System;
using System.Windows;

namespace ClaudeREVIT.Chat.Views
{
    /// <summary>
    /// Cửa sổ WPF tối thiểu của giai đoạn 0: hiện thông tin chẩn đoán do add-in truyền vào.
    /// Dùng để kiểm giao diện WPF build được cho cả ba nền và chạy được trong Revit.
    /// </summary>
    public partial class AboutWindow : Window
    {
        public AboutWindow(string heading, string details)
        {
            InitializeComponent();
            HeadingText.Text = heading;
            DetailsBox.Text = details;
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
