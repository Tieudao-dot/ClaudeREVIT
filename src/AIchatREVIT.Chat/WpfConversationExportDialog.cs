using System;
using System.IO;
using AIchatREVIT.Chat.History;
using Microsoft.Win32;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Hộp lưu file của Windows cho nút "Xuất" của danh sách cuộc trò chuyện (đợt UX 2, đợt C, U16; được ở ngoài khung chat như mọi hộp chọn file).
    /// Mặc định thư mục Documents; file .md hoặc .txt. Khách bấm Huỷ thì trả null.
    /// </summary>
    public sealed class WpfConversationExportDialog : IConversationExportTarget
    {
        public string? ChoosePath(string suggestedFileName)
        {
            var dialog = new SaveFileDialog
            {
                Title = ChatTexts.ExportSaveTitle,
                FileName = suggestedFileName,
                Filter = ChatTexts.ExportSaveFilter,
                DefaultExt = ".md",
                AddExtension = true,
                OverwritePrompt = true,
            };
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (!string.IsNullOrEmpty(documents) && Directory.Exists(documents))
            {
                dialog.InitialDirectory = documents;
            }

            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }
    }
}
