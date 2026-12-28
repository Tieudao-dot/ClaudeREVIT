using System;
using System.Windows;
using System.Windows.Controls;
using AIchatREVIT.Chat.Controls;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>
    /// Bảng "Lịch sử" của khung chat (đợt N7). Việc thật nằm ở <see cref="AIchatREVIT.Chat.History.ChatHistoryController"/>; ở đây
    /// chỉ mở / đóng bảng, ẩn khi không có lịch sử và đóng bảng sau khi bấm một mục.
    /// </summary>
    public partial class HistoryBar : UserControl
    {
        public HistoryBar()
        {
            InitializeComponent();
            DataContextChanged += (s, e) => UpdateVisibility();
            UpdateVisibility();
        }

        private void UpdateVisibility()
        {
            Visibility = DataContext == null ? Visibility.Collapsed : Visibility.Visible;
            if (DataContext == null)
            {
                MenuPopup.IsOpen = false;
            }
        }

        /// <summary>Mở bảng ngay dưới <paramref name="anchor"/> (nút "Thêm ▾").</summary>
        public void Open(UIElement anchor)
        {
            if (DataContext != null)
            {
                MenuPopup.PlacementTarget = anchor;
                MenuPopup.IsOpen = true;
            }
        }

        /// <summary>Đóng bảng nếu đang mở (phím Esc).</summary>
        public bool TryClose()
        {
            if (!MenuPopup.IsOpen)
            {
                return false;
            }

            MenuPopup.IsOpen = false;
            return true;
        }

        private void OnPopupOpened(object? sender, EventArgs e) => MenuFocus.FirstItemWhenOpenedByKeyboard(MenuItems);

        private void OnItemClick(object sender, RoutedEventArgs e)
        {
            MenuPopup.IsOpen = false;
        }
    }
}
