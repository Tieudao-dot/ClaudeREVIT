using System;
using System.Windows;
using System.Windows.Controls;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>
    /// Nút "Lịch sử" của khung chat (đợt N7). Việc thật nằm ở <see cref="AIchatREVIT.Chat.History.ChatHistoryController"/>; ở đây
    /// chỉ ẩn nút khi không có lịch sử và đóng bảng sau khi bấm một mục.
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

        private void OnPopupOpened(object? sender, EventArgs e)
        {
            // Bảng đang mở: bấm lại nút chỉ để đóng bảng (StaysOpen=False đã đóng), không mở lại ngay.
            MenuButton.IsHitTestVisible = false;
        }

        private void OnPopupClosed(object? sender, EventArgs e)
        {
            MenuButton.IsHitTestVisible = true;
        }

        private void OnItemClick(object sender, RoutedEventArgs e)
        {
            MenuPopup.IsOpen = false;
        }
    }
}
