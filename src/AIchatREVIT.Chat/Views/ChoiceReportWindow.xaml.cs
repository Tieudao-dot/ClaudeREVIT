using System;
using System.Windows;
using AIchatREVIT.Chat.Theming;
using AIchatREVIT.Chat.ViewModels;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>Cửa sổ báo cáo điều tự chọn; chỉ xem, đóng bằng nút "Đóng" hay Esc.</summary>
    public partial class ChoiceReportWindow : Window
    {
        private readonly IDisposable _theme;

        public ChoiceReportWindow(CardDeskViewModel desk, ThemeState themeState)
        {
            if (desk == null)
            {
                throw new ArgumentNullException(nameof(desk));
            }

            InitializeComponent();
            _theme = ThemeResources.Attach(this, themeState);
            DataContext = desk;
        }

        protected override void OnClosed(EventArgs e)
        {
            _theme.Dispose();
            base.OnClosed(e);
        }

        private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
    }
}
