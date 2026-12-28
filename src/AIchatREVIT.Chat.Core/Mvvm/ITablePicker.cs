namespace AIchatREVIT.Chat.Mvvm
{
    /// <summary>
    /// Hộp chọn file bảng (.csv, .txt, .xlsx) cho nút "Đính kèm bảng" (đợt N8). Add-in: hộp chọn file của Windows
    /// (<c>WpfTablePicker</c>, không mở tiến trình nào); test: trả đường dẫn sẵn.
    /// </summary>
    public interface ITablePicker
    {
        /// <summary>Đường dẫn file khách chọn; null nếu khách bấm Huỷ.</summary>
        string? PickTableFile();
    }
}
