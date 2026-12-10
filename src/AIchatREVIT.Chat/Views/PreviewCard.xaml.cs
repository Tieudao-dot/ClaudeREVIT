using System.Windows.Controls;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>
    /// Đợt N10: thẻ nhắc "Đang bật Xem trước" và thẻ "Sẽ làm" (Làm thật / Thôi) ngay trên ô nhập. Việc thật nằm ở
    /// <c>ChatViewModel.XemTruoc.cs</c>; ở đây chỉ có giao diện.
    /// </summary>
    public partial class PreviewCard : UserControl
    {
        public PreviewCard()
        {
            InitializeComponent();
        }
    }
}
