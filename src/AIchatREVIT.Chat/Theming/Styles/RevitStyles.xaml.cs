using System.Windows;

namespace AIchatREVIT.Chat.Theming.Styles
{
    /// <summary>
    /// Kiểu nút, ô nhập, thanh cuộn theo kiểu bảng của Revit. Màu và số lấy từ theme qua DynamicResource.
    /// Tạo bằng <c>new RevitStyles()</c> (không dùng đường dẫn pack URI) để chắc chắn nạp đúng assembly trong Revit.
    /// </summary>
    public partial class RevitStyles : ResourceDictionary
    {
        public RevitStyles()
        {
            InitializeComponent();
        }
    }
}
