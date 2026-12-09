using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AIchatREVIT.Chat.Theming;
using AIchatREVIT.Chat.ViewModels;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>
    /// Khung chat (WPF) đặt trong dockable pane của Revit. Revit giữ một bản duy nhất suốt phiên làm việc: ẩn / hiện
    /// khung không tạo lại trang này. Add-in gọi <see cref="Dispose"/> khi Revit đóng để gỡ mọi đăng ký sự kiện.
    /// </summary>
    public partial class ChatPane : Page, IDisposable
    {
        private readonly IDisposable _theme;
        private bool _followOutput = true;
        private bool _disposed;

        public ChatPane(ChatViewModel viewModel, ThemeState themeState)
        {
            ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            InitializeComponent();
            _theme = ThemeResources.Attach(this, themeState);
            DataContext = viewModel;
            Loaded += OnLoaded;
        }

        public ChatViewModel ViewModel { get; }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Loaded -= OnLoaded;
            _theme.Dispose();
            ViewModel.Dispose();
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            // Khung chat hiện lên lần đầu: kiểm Claude Code và tài khoản (không làm lúc Revit khởi động cho nhanh).
            ViewModel.EnsureAccountChecked();
        }

        private void OnInputPreviewKeyDown(object sender, KeyEventArgs e)
        {
            ModifierKeys modifiers = Keyboard.Modifiers;
            ChatInputKeyAction action = ChatInputKeys.Decide(
                e.Key == Key.Enter,
                (modifiers & ModifierKeys.Shift) != 0,
                (modifiers & ModifierKeys.Control) != 0,
                (modifiers & ModifierKeys.Alt) != 0);

            if (action != ChatInputKeyAction.Submit)
            {
                return;
            }

            // Enter không bao giờ chèn dòng mới; gửi được thì gửi (đang chạy thì không làm gì, không dừng).
            e.Handled = true;
            if (ViewModel.SendCommand.CanExecute(null))
            {
                _followOutput = true;
                ViewModel.SendCommand.Execute(null);
            }
        }

        private void OnMessagesScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (e.ExtentHeightChange == 0)
            {
                // Người dùng tự cuộn: chỉ tự cuộn theo chữ mới khi đang ở cuối danh sách.
                _followOutput = MessageScroller.VerticalOffset >= MessageScroller.ScrollableHeight - 1;
            }
            else if (_followOutput)
            {
                MessageScroller.ScrollToEnd();
            }
        }

        private void OnCopyClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is ChatMessageViewModel message)
            {
                try
                {
                    Clipboard.SetText(message.Text);
                }
                catch (Exception)
                {
                    // Clipboard đang bị chương trình khác giữ: bỏ qua, người dùng bấm lại.
                }
            }
        }
    }
}
