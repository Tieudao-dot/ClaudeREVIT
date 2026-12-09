using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using AIchatREVIT.Chat.ViewModels;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>Mục "Skill vẽ" trong khung chat. Việc thật nằm ở <see cref="SkillsPanelViewModel"/>; ở đây chỉ mở / đóng danh sách xuất và chọn "Mở bằng".</summary>
    public partial class SkillsPanelView : UserControl
    {
        public SkillsPanelView()
        {
            InitializeComponent();
        }

        private SkillsPanelViewModel? ViewModel => DataContext as SkillsPanelViewModel;

        private void OnOpenWithLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton radio && radio.DataContext is SkillOpenWithOption option && ViewModel != null)
            {
                radio.IsChecked = ReferenceEquals(option, ViewModel.SelectedOpenWith);
            }
        }

        private void OnOpenWithChecked(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton radio && radio.DataContext is SkillOpenWithOption option && ViewModel != null)
            {
                ViewModel.SelectedOpenWith = option;
                if (!ReferenceEquals(ViewModel.SelectedOpenWith, option))
                {
                    radio.IsChecked = false;
                }
            }
        }

        private void OnExportClick(object sender, RoutedEventArgs e)
        {
            // Popup nằm cùng khối với nút Xuất trong mẫu của từng dòng.
            DependencyObject? node = sender as DependencyObject;
            while (node != null && !(node is StackPanel panel && FindPopup(panel) != null))
            {
                node = VisualTreeHelper.GetParent(node);
            }

            if (node is StackPanel owner && FindPopup(owner) is Popup popup)
            {
                popup.IsOpen = true;
            }
        }

        private void OnExportChosen(object sender, RoutedEventArgs e)
        {
            DependencyObject? node = sender as DependencyObject;
            while (node != null && !(node is Popup))
            {
                node = LogicalTreeHelper.GetParent(node);
            }

            if (node is Popup popup)
            {
                popup.IsOpen = false;
            }
        }

        private static Popup? FindPopup(Panel panel)
        {
            foreach (UIElement child in panel.Children)
            {
                if (child is Popup popup)
                {
                    return popup;
                }
            }

            return null;
        }
    }
}
