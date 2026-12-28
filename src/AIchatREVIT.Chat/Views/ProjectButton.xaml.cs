using System.Windows;
using System.Windows.Controls;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>Nút thư mục của khung chat (TM4). Không có bảng Dự án thì ẩn.</summary>
    public partial class ProjectButton : UserControl
    {
        public ProjectButton()
        {
            InitializeComponent();
            DataContextChanged += (s, e) => Visibility = DataContext is AIchatREVIT.Chat.ViewModels.ProjectPanelViewModel ? Visibility.Visible : Visibility.Collapsed;
            Visibility = Visibility.Collapsed;
        }
    }
}
