using System.Windows.Controls;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>Vùng thư mục dự án của khung chat (TM4). Việc thật nằm ở <c>ProjectPanelViewModel</c>; ở đây chỉ có giao diện.</summary>
    public partial class ProjectArea : UserControl
    {
        public ProjectArea()
        {
            InitializeComponent();
        }

        /// <summary>Bảng "Dự án", để khung chat cuộn tới khi vừa mở.</summary>
        internal ProjectPanelView PanelView => Panel;
    }
}
