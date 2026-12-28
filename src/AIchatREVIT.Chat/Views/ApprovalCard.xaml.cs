using System.Windows.Controls;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>
    /// Đợt LV1: thẻ xác nhận của cổng an toàn ngay trên ô nhập (Đồng ý / Không, kế hoạch tạo mới, hỏi xem ảnh view). Việc thật nằm ở
    /// <c>ApprovalCardViewModel</c> và <c>ApprovalBroker</c>; ở đây chỉ có giao diện.
    /// </summary>
    public partial class ApprovalCard : UserControl
    {
        public ApprovalCard()
        {
            InitializeComponent();
        }
    }
}
