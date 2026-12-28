using AIchatREVIT.Chat.Mvvm;
using Microsoft.Win32;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Nút "Đính kèm bảng" (đợt N8): hộp chọn file của Windows, chỉ chọn một file .csv / .txt / .tsv / .xlsx. Chỉ trả đường
    /// dẫn; đọc file là việc của <c>AIchatREVIT.Chat.Tables.TableFileReader</c> (không mở tiến trình, không chạy gì).
    /// </summary>
    public sealed class WpfTablePicker : ITablePicker
    {
        public string? PickTableFile()
        {
            var dialog = new OpenFileDialog
            {
                Title = ChatTexts.TablePickerTitle,
                Filter = ChatTexts.TableFileFilter,
                CheckFileExists = true,
                Multiselect = false,
                DereferenceLinks = true,
            };
            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }
    }
}
