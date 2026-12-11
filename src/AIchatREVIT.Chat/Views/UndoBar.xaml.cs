using System.Windows.Controls;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>
    /// Đợt LV1-HT: thanh nút Hoàn tác ngay trên ô nhập. Việc thật nằm ở <c>UndoController</c> (Chat.Core) và <c>UndoHost</c> (add-in); ở đây chỉ có giao diện.
    /// </summary>
    public partial class UndoBar : UserControl
    {
        public UndoBar()
        {
            InitializeComponent();
        }
    }
}
