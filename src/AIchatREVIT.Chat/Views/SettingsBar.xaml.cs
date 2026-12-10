using System;
using System.Windows.Controls;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>
    /// Nút "Cài đặt" của khung chat. Việc thật nằm ở <see cref="AIchatREVIT.Chat.ViewModels.SettingsViewModel"/>; ở đây chỉ đóng / mở bảng
    /// đúng kiểu <see cref="HistoryBar"/> (bảng đang mở thì bấm lại nút chỉ để đóng).
    /// </summary>
    public partial class SettingsBar : UserControl
    {
        public SettingsBar()
        {
            InitializeComponent();
        }

        private void OnPopupOpened(object? sender, EventArgs e)
        {
            // Bảng đang mở: bấm lại nút chỉ để đóng bảng (StaysOpen=False đã đóng), không mở lại ngay.
            SettingsButton.IsHitTestVisible = false;
        }

        private void OnPopupClosed(object? sender, EventArgs e)
        {
            SettingsButton.IsHitTestVisible = true;
        }
    }
}
