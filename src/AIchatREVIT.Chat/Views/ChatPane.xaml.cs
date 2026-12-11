using System;
using System.ComponentModel;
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
            viewModel.ClipboardWriter = text => Clipboard.SetText(text); // "Chép lệnh cài" trong Cài đặt
            Loaded += OnLoaded;
            if (viewModel.Skills != null)
            {
                viewModel.Skills.PropertyChanged += OnSkillsPropertyChanged;
            }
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
            if (ViewModel.Skills != null)
            {
                ViewModel.Skills.PropertyChanged -= OnSkillsPropertyChanged;
            }

            SkillSuggestionPopup.IsOpen = false;
            ViewModel.ClipboardWriter = null;
            _theme.Dispose();
            ViewModel.Dispose();
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            // Khung chat hiện lên lần đầu: kiểm Claude Code và tài khoản (không làm lúc Revit khởi động cho nhanh).
            ViewModel.EnsureAccountChecked();
        }

        /// <summary>
        /// Bàn phím và thẻ xác nhận (bước gộp LV1): Esc = "Không" / "Đóng" của thẻ đang mở (ở đâu trong khung chat cũng được, trừ lúc Esc đang
        /// đóng gợi ý skill); Enter KHÔNG BAO GIỜ là "Đồng ý": thẻ không có nút mặc định, và Enter trên một nút khác "Không" không làm gì
        /// (muốn đồng ý thì bấm chuột hoặc Space vào đúng nút).
        /// </summary>
        private void OnPanePreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!ViewModel.IsApprovalPending)
            {
                return;
            }

            if (e.Key == Key.Escape && !SkillSuggestionPopup.IsOpen)
            {
                if (ViewModel.Approval?.Dismiss() == true)
                {
                    e.Handled = true;
                }

                return;
            }

            if (e.Key == Key.Enter
                && e.OriginalSource is FrameworkElement source
                && source.DataContext is AIchatREVIT.Chat.Safety.ApprovalChoiceViewModel choice
                && !choice.IsDecline)
            {
                e.Handled = true;
            }
        }

        private void OnInputPreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Tab khi đang có gợi ý skill: chèn gợi ý đầu tiên.
            if (e.Key == Key.Tab && SkillSuggestionPopup.IsOpen && ViewModel.Skills != null && ViewModel.Skills.Suggestions.Count > 0)
            {
                e.Handled = true;
                InsertSuggestion(ViewModel.Skills.Suggestions[0]);
                return;
            }

            if (e.Key == Key.Escape && SkillSuggestionPopup.IsOpen)
            {
                e.Handled = true;
                SkillSuggestionPopup.IsOpen = false;
                return;
            }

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
            else if (ViewModel.IsApprovalPending)
            {
                ViewModel.Send(); // đợt LV1: còn thẻ xác nhận đang mở, tin không được gửi; khung chat nhắc hoàn thành thẻ trước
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

        private void OnSkillsPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SkillsPanelViewModel.HasSuggestions))
            {
                UpdateSuggestionPopup();
            }
        }

        private void OnInputFocusChanged(object sender, KeyboardFocusChangedEventArgs e)
        {
            UpdateSuggestionPopup();
        }

        private void OnSuggestionClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is SkillSuggestion suggestion)
            {
                InsertSuggestion(suggestion);
            }
        }

        private void InsertSuggestion(SkillSuggestion suggestion)
        {
            ViewModel.InputText = suggestion.InsertText;
            InputBox.Focus();
            InputBox.CaretIndex = InputBox.Text.Length;
            UpdateSuggestionPopup();
        }

        /// <summary>Gợi ý skill chỉ hiện khi ô nhập đang được gõ (Popup là cửa sổ nổi: không để nó nằm đè lên ứng dụng khác).</summary>
        private void UpdateSuggestionPopup()
        {
            bool show = !_disposed && ViewModel.Skills != null && ViewModel.Skills.HasSuggestions && InputBox.IsKeyboardFocused;
            if (SkillSuggestionPopup.IsOpen != show)
            {
                SkillSuggestionPopup.IsOpen = show;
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
