using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using AIchatREVIT.Chat.Controls;
using AIchatREVIT.Chat.ViewModels;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>
    /// Thanh ngay trên ô nhập (đợt N8). Việc thật nằm ở <see cref="ChatViewModel"/> (<c>ChatViewModel.GoiY.cs</c>); ở đây chỉ:
    /// <list type="bullet">
    /// <item>bắt chữ dán vào ô nhập của khung chat (sự kiện dán đi ngược lên khối cha chung của thanh này và ô nhập): bảng
    /// chép từ Excel thì chèn bảng Markdown thay chữ gốc;</item>
    /// <item>đưa con trỏ về cuối ô nhập sau khi bấm gợi ý / "Làm lại câu trước" / "Chèn vào tin nhắn" (chỉ điền, không gửi).</item>
    /// </list>
    /// Gỡ đăng ký khi thanh rời khung chat.
    /// </summary>
    public partial class PromptBar : UserControl
    {
        private UIElement? _pasteScope;

        public PromptBar()
        {
            InitializeComponent();
            Line.MoreRequested += OnMoreRequested; // đợt UX 3 (ý 16)
            Line.Used += OnLineUsed;
            SuggestionListItems.Used += OnListUsed;
            SuggestionArea.IsVisibleChanged += OnSuggestionAreaVisibleChanged;
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            DetachPaste();
            _pasteScope = (Parent ?? VisualTreeHelper.GetParent(this)) as UIElement;
            if (_pasteScope != null)
            {
                DataObject.AddPastingHandler(_pasteScope, OnPasting);
            }
        }

        private void OnUnloaded(object sender, RoutedEventArgs e) => DetachPaste();

        private void DetachPaste()
        {
            if (_pasteScope != null)
            {
                DataObject.RemovePastingHandler(_pasteScope, OnPasting);
                _pasteScope = null;
            }
        }

        private void OnPasting(object sender, DataObjectPastingEventArgs e)
        {
            TextBox? box = InputBox(e.OriginalSource as DependencyObject);
            if (box == null || !(DataContext is ChatViewModel viewModel) || box.IsReadOnly)
            {
                return;
            }

            string? text;
            try
            {
                if (!e.SourceDataObject.GetDataPresent(DataFormats.UnicodeText, true))
                {
                    return;
                }

                text = e.SourceDataObject.GetData(DataFormats.UnicodeText, true) as string;
            }
            catch (Exception)
            {
                return; // Bộ nhớ tạm đang bị chương trình khác giữ: để WPF dán như thường.
            }

            if (!viewModel.TryConvertPastedTable(text, out string markdown))
            {
                return;
            }

            e.CancelCommand();
            int start = box.SelectionStart;
            box.SelectedText = markdown;
            box.Select(start + markdown.Length, 0);
        }

        /// <summary>Đóng danh sách đầy đủ của nút "+N" nếu đang mở (phím Esc).</summary>
        public bool TryCloseSuggestionList()
        {
            if (!SuggestionList.IsOpen)
            {
                return false;
            }

            SuggestionList.IsOpen = false;
            return true;
        }

        private void OnMoreRequested(object? sender, EventArgs e)
        {
            SuggestionList.PlacementTarget = sender as UIElement;
            SuggestionList.IsOpen = true;
        }

        private void OnSuggestionListOpened(object? sender, EventArgs e) => MenuFocus.FirstItemWhenOpenedByKeyboard(SuggestionListItems);

        private void OnLineUsed(object? sender, EventArgs e) => FocusInputLater();

        private void OnListUsed(object? sender, EventArgs e) => SuggestionList.IsOpen = false;

        private void OnSuggestionAreaVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!SuggestionArea.IsVisible)
            {
                SuggestionList.IsOpen = false;
            }
        }

        private void OnFillInputClick(object sender, RoutedEventArgs e) => FocusInputLater();

        /// <summary>Nút chạy lệnh (điền ô nhập) sau sự kiện Click: đặt con trỏ sau khi chữ đã vào ô.</summary>
        private void FocusInputLater()
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                TextBox? box = FindInputBox(_pasteScope);
                if (box != null)
                {
                    box.Focus();
                    box.CaretIndex = box.Text.Length;
                    box.ScrollToEnd();
                }
            }));
        }

        /// <summary>Ô nhập của khung chat: TextBox gắn với <see cref="ChatViewModel.InputText"/>.</summary>
        private static TextBox? InputBox(DependencyObject? node)
        {
            while (node != null && !(node is TextBox))
            {
                node = node is Visual ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
            }

            return node is TextBox box && IsChatInput(box) ? box : null;
        }

        private static bool IsChatInput(TextBox box) =>
            BindingOperations.GetBinding(box, TextBox.TextProperty)?.Path?.Path == nameof(ChatViewModel.InputText);

        private static TextBox? FindInputBox(DependencyObject? root)
        {
            if (root == null)
            {
                return null;
            }

            if (root is TextBox box && IsChatInput(box))
            {
                return box;
            }

            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                TextBox? found = FindInputBox(VisualTreeHelper.GetChild(root, i));
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
