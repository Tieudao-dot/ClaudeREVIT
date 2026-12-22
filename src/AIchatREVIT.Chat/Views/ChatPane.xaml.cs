using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AIchatREVIT.Chat.Controls;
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
        private readonly ThemeState _themeState;
        private readonly ScrollFollower _follower = new ScrollFollower(); // đợt UX 3 (ý 4)
        private readonly QuickStartFollow _quickStart; // đợt UX 3 (sửa L1)
        private readonly DispatcherTimer _elapsedTimer; // đợt UX 3 (ý 5): chỉ chạy khi đang có lượt
        private bool _disposed;

        public ChatPane(ChatViewModel viewModel, ThemeState themeState)
        {
            ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            _themeState = themeState ?? throw new ArgumentNullException(nameof(themeState));
            _themeState.SetFontScale(viewModel.Settings.FontScalePercent); // đợt UX 2 (U14): cỡ chữ khách đã chọn
            viewModel.Settings.FontScaleChanged += OnFontScaleChanged;
            InitializeComponent();
            _elapsedTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher) { Interval = Ux3Limits.ElapsedTick };
            _elapsedTimer.Tick += OnElapsedTick;
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _quickStart = new QuickStartFollow(viewModel.ShowQuickStart);
            _follower.Watch(viewModel.Messages);
            _follower.Changed += OnFollowerChanged;
            _theme = ThemeResources.Attach(this, themeState);
            SizeChanged += OnPaneSizeChanged; // đợt UX 3 (ý 3)
            SkillsPanel.SizeChanged += OnTopPanelSizeChanged;
            HelpArea.SizeChanged += OnTopPanelSizeChanged;
            ConversationsArea.SizeChanged += OnTopPanelSizeChanged;
            ProjectArea.PanelView.SizeChanged += OnTopPanelSizeChanged;
            viewModel.QuickStartRequested += OnQuickStartRequested; // đợt UX 3 (ý 9)
            DataContext = viewModel;
            viewModel.ClipboardWriter = text => Clipboard.SetText(text); // "Chép lệnh cài" trong Cài đặt
            Loaded += OnLoaded;
            MouseEnter += OnDayMayHaveChanged; // đợt UX 3 (ý 11): sang ngày mới thì tin hôm trước hiện thêm ngày
            IsVisibleChanged += OnPaneVisibleChanged;
            PreviewKeyDown += OnShortcutPreviewKeyDown; // đợt UX 2 (U13): phím tắt, tách khỏi OnPanePreviewKeyDown của thẻ xác nhận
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
            _elapsedTimer.Stop();
            _elapsedTimer.Tick -= OnElapsedTick;
            ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _follower.Changed -= OnFollowerChanged;
            _follower.Dispose();
            Loaded -= OnLoaded;
            MouseEnter -= OnDayMayHaveChanged;
            IsVisibleChanged -= OnPaneVisibleChanged;
            SizeChanged -= OnPaneSizeChanged;
            SkillsPanel.SizeChanged -= OnTopPanelSizeChanged;
            HelpArea.SizeChanged -= OnTopPanelSizeChanged;
            ConversationsArea.SizeChanged -= OnTopPanelSizeChanged;
            ProjectArea.PanelView.SizeChanged -= OnTopPanelSizeChanged;
            ViewModel.QuickStartRequested -= OnQuickStartRequested;
            MorePopup.IsOpen = false;
            PreviewKeyDown -= OnShortcutPreviewKeyDown;
            ViewModel.Settings.FontScaleChanged -= OnFontScaleChanged;
            if (ViewModel.Skills != null)
            {
                ViewModel.Skills.PropertyChanged -= OnSkillsPropertyChanged;
            }

            SkillSuggestionPopup.IsOpen = false;
            ViewModel.ClipboardWriter = null;
            _theme.Dispose();
            ViewModel.Dispose();
        }

        private void OnDayMayHaveChanged(object sender, MouseEventArgs e) => ViewModel.RefreshMessageTimes();

        private void OnPaneVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            ViewModel.NotePaneVisibility(e.NewValue is bool visible && visible); // feedback F4: đang ẩn thì chưa tính là đã nhắc
            ViewModel.RefreshMessageTimes();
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
            if (e.Key == Key.Escape && TryCloseMenus())
            {
                e.Handled = true;
                return;
            }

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

        /// <summary>
        /// Phím tắt của khung chat (đợt UX 2, U13): Esc Dừng, Ctrl+Shift+N cuộc trò chuyện mới, mũi tên lên ở ô nhập trống gọi lại câu trước,
        /// Ctrl+0 về cỡ chữ 100%. Chỉ chạy khi con trỏ bàn phím ở trong khung chat. Luật ở <see cref="ChatShortcuts"/> (test được không cần WPF).
        /// </summary>
        private void OnShortcutPreviewKeyDown(object sender, KeyEventArgs e) => HandleShortcutKey(e);

        private void HandleShortcutKey(KeyEventArgs e)
        {
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            ModifierKeys modifiers = Keyboard.Modifiers;
            bool shift = (modifiers & ModifierKeys.Shift) != 0;
            bool control = (modifiers & ModifierKeys.Control) != 0;
            bool alt = (modifiers & ModifierKeys.Alt) != 0;
            if (control && !shift && !alt && (key == Key.D0 || key == Key.NumPad0))
            {
                ViewModel.Settings.ResetFont();
                e.Handled = true;
                return;
            }

            ChatShortcutKey mapped;
            switch (key)
            {
                case Key.Escape:
                    mapped = ChatShortcutKey.Escape;
                    break;
                case Key.Up:
                    mapped = ChatShortcutKey.Up;
                    break;
                case Key.N:
                    mapped = ChatShortcutKey.N;
                    break;
                default:
                    return;
            }

            if (ViewModel.HandleShortcut(mapped, shift, control, alt, InputBox.IsKeyboardFocused, SkillSuggestionPopup.IsOpen))
            {
                e.Handled = true;
            }
        }

        /// <summary>Ctrl + lăn chuột đổi cỡ chữ một mức (đợt UX 2, U14); không giữ Ctrl thì cuộn như thường.</summary>
        private void OnPanePreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == 0 || e.Delta == 0)
            {
                return;
            }

            ViewModel.Settings.StepFont(e.Delta > 0 ? +1 : -1);
            e.Handled = true;
        }

        private void OnFontScaleChanged(object? sender, int percent)
        {
            _themeState.SetFontScale(percent);
        }

        // ---------------- feedback F2: kéo thả và dán file đính kèm ----------------

        private void OnPaneDragOver(object sender, DragEventArgs e)
        {
            if (ViewModel.CanAttachFiles && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            }
        }

        private void OnPaneDrop(object sender, DragEventArgs e)
        {
            if (!ViewModel.CanAttachFiles || !e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                return; // kéo chữ vào ô nhập: như thường
            }

            e.Handled = true;
            ViewModel.AddAttachmentFiles(e.Data.GetData(DataFormats.FileDrop) as string[]);
        }

        /// <summary>Ctrl+V khi bộ nhớ tạm là ảnh hoặc file (không có chữ): đính kèm. Có chữ thì dán như thường.</summary>
        private bool TryPasteAttachment()
        {
            if (!ViewModel.CanAttachFiles)
            {
                return false;
            }

            try
            {
                if (Clipboard.ContainsFileDropList())
                {
                    var files = new string[Clipboard.GetFileDropList().Count];
                    Clipboard.GetFileDropList().CopyTo(files, 0);
                    ViewModel.AddAttachmentFiles(files);
                    return true;
                }

                if (Clipboard.ContainsText() || !Clipboard.ContainsImage())
                {
                    return false;
                }

                System.Windows.Media.Imaging.BitmapSource? image = Clipboard.GetImage();
                if (image == null)
                {
                    return false;
                }

                ViewModel.AddPastedImage(WpfImagePreparer.ClipboardPng(image));
                return true;
            }
            catch (Exception)
            {
                return false; // bộ nhớ tạm đang bị chương trình khác giữ, hay ảnh quá lớn
            }
        }

        private void OnInputPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control && TryPasteAttachment())
            {
                e.Handled = true;
                return;
            }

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
                _follower.JumpToEnd();
                ViewModel.SendCommand.Execute(null);
            }
            else if (ViewModel.IsApprovalPending)
            {
                ViewModel.Send(); // đợt LV1: còn thẻ xác nhận đang mở, tin không được gửi; khung chat nhắc hoàn thành thẻ trước
            }
        }

        private void OnMessagesScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            // Sự kiện của khung cuộn con (bảng cuộn ngang, khối mã) cũng nổi lên đây: không phải của danh sách tin.
            if (!ReferenceEquals(e.OriginalSource, MessageScroller))
            {
                return;
            }

            if (_follower.ScrollChanged(MessageScroller.VerticalOffset, MessageScroller.ScrollableHeight, e.VerticalChange,
                    e.ExtentHeightChange, e.ViewportHeightChange)
                && !ViewModel.ShowQuickStart) // khối "Bắt đầu nhanh" đọc từ trên xuống, không bị đẩy xuống cuối
            {
                MessageScroller.ScrollToEnd();
            }
        }

        private void OnNewMessagesClick(object sender, RoutedEventArgs e)
        {
            _follower.JumpToEnd();
            MessageScroller.ScrollToEnd();
        }

        private void OnFollowerChanged(object? sender, EventArgs e) => UpdateNewMessagesButton();

        private void UpdateNewMessagesButton() =>
            NewMessagesButton.Visibility = QuickStartFollow.ShowNewMessagesButton(_follower.HasUnseen, ViewModel.ShowQuickStart)
                ? Visibility.Visible
                : Visibility.Collapsed;

        // ---------------- đợt UX 3, đợt B ----------------

        private void OnPaneSizeChanged(object sender, SizeChangedEventArgs e) => TopCards.MaxHeight = Ux3Layout.TopCardsMaxHeight(ActualHeight);

        /// <summary>Bảng vừa mở trong vùng thẻ (đang có giới hạn chiều cao) thì cuộn cho thấy; Trợ giúp thì thấy từ đầu.</summary>
        private void OnTopPanelSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (e.PreviousSize.Height == 0 && e.NewSize.Height > 0 && sender is FrameworkElement panel)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => ShowTopPanel(panel)));
            }
        }

        private void ShowTopPanel(FrameworkElement panel)
        {
            // Trợ giúp dài hơn vùng thẻ: BringIntoView có thể giữ chỗ giữa bảng, nên cuộn thẳng tới đầu bảng.
            if (ReferenceEquals(panel, HelpArea) && TopCards.Content is Visual content && content.IsAncestorOf(panel))
            {
                TopCards.ScrollToVerticalOffset(panel.TransformToAncestor(content).Transform(new Point()).Y);
                return;
            }

            panel.BringIntoView();
        }

        /// <summary>
        /// Lăn chuột trong vùng thẻ: khung cuộn bên trong (danh sách skill, cuộc trò chuyện) còn cuộn được thì để nó cuộn; hết chỗ thì
        /// cuộn cả vùng thẻ, chuột không bị kẹt.
        /// </summary>
        private void OnTopCardsPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            DependencyObject? node = e.OriginalSource as DependencyObject;
            while (node != null && !ReferenceEquals(node, TopCards))
            {
                if (node is ScrollViewer inner && Ux3Layout.CanScroll(inner.VerticalOffset, inner.ScrollableHeight, e.Delta))
                {
                    return;
                }

                node = node is Visual ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
            }

            if (!Ux3Layout.CanScroll(TopCards.VerticalOffset, TopCards.ScrollableHeight, e.Delta))
            {
                return;
            }

            for (int i = 0; i < SystemParameters.WheelScrollLines; i++)
            {
                if (e.Delta > 0)
                {
                    TopCards.LineUp();
                }
                else
                {
                    TopCards.LineDown();
                }
            }

            e.Handled = true;
        }

        private void OnMorePopupOpened(object? sender, EventArgs e)
        {
            // Như Cài đặt: bảng đang mở thì bấm lại nút chỉ để đóng.
            MoreButton.IsHitTestVisible = false;
            MenuFocus.FirstItemWhenOpenedByKeyboard(MoreItems);
        }

        private void OnMorePopupClosed(object? sender, EventArgs e) => MoreButton.IsHitTestVisible = true;

        private void OnMoreItemClick(object sender, RoutedEventArgs e) => MorePopup.IsOpen = false;

        private void OnMoreHistoryClick(object sender, RoutedEventArgs e)
        {
            MorePopup.IsOpen = false;
            // Mở sau khi "Thêm" đã đóng hẳn (không lồng bảng nổi trong bảng nổi).
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (!_disposed)
                {
                    HistoryMenu.Open(MoreButton);
                }
            }));
        }

        /// <summary>
        /// Esc đóng bảng nổi đang mở (danh sách xổ của ô chọn, "Thêm", Lịch sử, danh sách gợi ý) trước: không Dừng việc đang chạy, không
        /// trả lời thẻ xác nhận.
        /// </summary>
        private bool TryCloseMenus()
        {
            ComboBox? open = OpenComboBox(this);
            if (open != null)
            {
                open.IsDropDownOpen = false; // chữ đang gõ trong ô giữ nguyên, dòng đang trỏ trong danh sách không được chọn
                return true;
            }

            if (MorePopup.IsOpen)
            {
                MorePopup.IsOpen = false;
                MoreButton.Focus();
                return true;
            }

            if (HistoryMenu.TryClose())
            {
                MoreButton.Focus();
                return true;
            }

            return PromptTools.TryCloseSuggestionList();
        }

        /// <summary>
        /// Ô chọn đang xổ danh sách, null nếu không có. Đi theo cây hiển thị nên thấy cả ô nằm trong DataTemplate (ô chọn tầng),
        /// là chỗ <c>FindName</c> không tới được.
        /// </summary>
        private static ComboBox? OpenComboBox(DependencyObject root)
        {
            if (root is ComboBox box && box.IsDropDownOpen)
            {
                return box;
            }

            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                ComboBox? found = OpenComboBox(VisualTreeHelper.GetChild(root, i));
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private void OnQuickStartRequested(object? sender, EventArgs e) =>
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                if (!_disposed && QuickStart.IsVisible)
                {
                    QuickStart.BringIntoView();
                    QuickStart.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
                }
            }));

        /// <summary>Con trỏ về cuối ô nhập sau khi một câu đã được điền vào.</summary>
        internal void FocusInputLater() =>
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                InputBox.Focus();
                InputBox.CaretIndex = InputBox.Text.Length;
                InputBox.ScrollToEnd();
            }));

        private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ChatViewModel.ShowQuickStart))
            {
                if (_quickStart.Appeared(ViewModel.ShowQuickStart))
                {
                    MessageScroller.ScrollToTop(); // khối "Bắt đầu nhanh" đọc từ trên xuống; chỉ lúc vừa hiện
                }

                UpdateNewMessagesButton();
            }

            if (e.PropertyName == nameof(ChatViewModel.IsRunning))
            {
                if (ViewModel.IsRunning && !_disposed)
                {
                    _elapsedTimer.Start();
                }
                else
                {
                    _elapsedTimer.Stop();
                }
            }
        }

        private void OnElapsedTick(object? sender, EventArgs e) => ViewModel.RefreshElapsed();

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

        /// <summary>
        /// "Xem thêm" / "Thu gọn" (đợt UX 3, ý 12): giữ chỗ đang đọc, không nhảy xuống cuối khi tin dài ra. Sau khi bố cục xong,
        /// đang thấy cuối danh sách thì bám cuối tiếp.
        /// </summary>
        private void OnExpandClick(object sender, RoutedEventArgs e)
        {
            _follower.Hold();
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                if (!_disposed)
                {
                    _follower.UserScrolled(MessageScroller.VerticalOffset, MessageScroller.ScrollableHeight);
                }
            }));
        }

        private void OnSaveClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is ChatMessageViewModel message && message.IsUser)
            {
                ViewModel.SavePrompt(message.TypedText ?? message.Text);
            }
        }

        private void OnCopyClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.DataContext is ChatMessageViewModel message)
            {
                CopyFeedback.Copy(button, message.Text, ChatTexts.Copy);
            }
        }
    }
}
