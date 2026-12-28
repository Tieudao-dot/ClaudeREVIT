using System;
using System.Windows;
using AIchatREVIT.Chat.Theming;
using AIchatREVIT.Chat.ViewModels;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>Cửa sổ sửa / xem skill theo bộ màu sáng / tối của Revit. Esc hay nút Huỷ / Đóng: đóng, không lưu gì.</summary>
    public partial class SkillEditorWindow : Window
    {
        private readonly IDisposable _theme;
        private readonly SkillEditorViewModel _viewModel;

        public SkillEditorWindow(SkillEditorViewModel viewModel, ThemeState themeState)
        {
            _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            InitializeComponent();
            _theme = ThemeResources.Attach(this, themeState);
            DataContext = viewModel;
            viewModel.Accepted += OnAccepted;
        }

        protected override void OnClosed(EventArgs e)
        {
            _viewModel.Accepted -= OnAccepted;
            _theme.Dispose();
            base.OnClosed(e);
        }

        private void OnAccepted(object? sender, EventArgs e)
        {
            DialogResult = true;
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
