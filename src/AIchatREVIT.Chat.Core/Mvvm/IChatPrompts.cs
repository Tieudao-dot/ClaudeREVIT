namespace AIchatREVIT.Chat.Mvvm
{
    /// <summary>Hộp hỏi xác nhận (bản WPF theo bộ màu Revit; test dùng bản giả). Gọi trên luồng giao diện.</summary>
    public interface IChatPrompts
    {
        /// <summary>Hiện hộp hỏi; trả true nếu người dùng bấm nút đồng ý.</summary>
        bool Confirm(string title, string message, string confirmText, string cancelText);
    }
}
