using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using AIchatREVIT.Chat.Safety;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>
    /// Màn hình lần chạy đầu, đặt ĐÈ lên nội dung khung chat (<see cref="Attach"/>): khung chat không phải sửa, chỉ thêm một lớp
    /// che. Còn bước chưa đồng ý thì lớp che hiện và phần chat bên dưới bị tắt (không bấm, không gõ, không Tab vào được).
    /// Theme sáng / tối đi theo trang chứa (tài nguyên CR.… gắn ở trang khung chat).
    /// </summary>
    public partial class FirstRunPanel : UserControl, IDisposable
    {
        private readonly FirstRunViewModel _viewModel;
        private readonly UIElement _covered;
        private bool _disposed;

        private FirstRunPanel(FirstRunViewModel viewModel, UIElement covered)
        {
            _viewModel = viewModel;
            _covered = covered;
            InitializeComponent();
            DataContext = viewModel;
            viewModel.PropertyChanged += OnViewModelChanged;
            Apply();
        }

        /// <summary>
        /// Đặt màn hình lần chạy đầu đè lên nội dung của <paramref name="page"/> (khung chat). Gọi một lần, trên luồng giao
        /// diện, sau khi trang đã dựng xong nội dung. Dispose kết quả khi Revit đóng.
        /// </summary>
        public static FirstRunPanel Attach(Page page, FirstRunViewModel viewModel)
        {
            if (page == null)
            {
                throw new ArgumentNullException(nameof(page));
            }

            if (viewModel == null)
            {
                throw new ArgumentNullException(nameof(viewModel));
            }

            if (!(page.Content is UIElement content))
            {
                throw new InvalidOperationException("Trang khung chat chưa có nội dung.");
            }

            page.Content = null;
            var layers = new Grid();
            layers.Children.Add(content);
            var panel = new FirstRunPanel(viewModel, content);
            layers.Children.Add(panel);
            page.Content = layers;
            return panel;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _viewModel.PropertyChanged -= OnViewModelChanged;
        }

        private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(FirstRunViewModel.IsVisible))
            {
                if (Dispatcher.CheckAccess())
                {
                    Apply();
                }
                else
                {
                    Dispatcher.BeginInvoke(new Action(Apply));
                }
            }
        }

        private void Apply()
        {
            bool show = _viewModel.IsVisible;
            Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            _covered.IsEnabled = !show;
            if (show)
            {
                AcceptButton.Focus();
            }
        }
    }
}
