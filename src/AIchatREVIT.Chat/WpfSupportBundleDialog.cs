using System;
using System.IO;
using AIchatREVIT.Chat.Diagnostics;
using Microsoft.Win32;

namespace AIchatREVIT.Chat
{
    /// <summary>Hộp chọn nơi lưu gói báo lỗi (hộp lưu file của Windows, mặc định thư mục Desktop). Khách bấm Huỷ thì trả null.</summary>
    public static class WpfSupportBundleDialog
    {
        public static string? ChooseSavePath(string suggestedFileName, string? desktopFolder)
        {
            var dialog = new SaveFileDialog
            {
                Title = ChatTexts.SaveBundleTitle,
                FileName = suggestedFileName,
                Filter = ChatTexts.SaveBundleFilter,
                DefaultExt = SupportBundleLimits.FileExtension,
                AddExtension = true,
                OverwritePrompt = true,
            };
            if (!string.IsNullOrEmpty(desktopFolder) && Directory.Exists(desktopFolder))
            {
                dialog.InitialDirectory = desktopFolder;
            }

            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }
    }
}
