using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Theming;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Chat.Views;
using AIchatREVIT.Skills;
using Microsoft.Win32;

namespace AIchatREVIT.Chat
{
    /// <summary>Hộp thoại của mục "Skill vẽ": chọn file (của Windows), cửa sổ sửa skill và hộp hỏi theo bộ màu Revit.</summary>
    public sealed class WpfSkillDialogs : ISkillDialogs
    {
        private readonly ThemeState _theme;
        private readonly Func<IntPtr> _ownerHandle;
        private readonly IChatPrompts _prompts;

        public WpfSkillDialogs(ThemeState theme, Func<IntPtr> ownerHandle)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _ownerHandle = ownerHandle ?? throw new ArgumentNullException(nameof(ownerHandle));
            _prompts = new WpfChatPrompts(theme, ownerHandle);
        }

        public string? PickImportFile()
        {
            var dialog = new OpenFileDialog
            {
                Title = SkillTexts.TitleImport,
                Filter = SkillTexts.ImportFilter,
                CheckFileExists = true,
                Multiselect = false,
                DereferenceLinks = true,
            };
            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }

        public string? PickExportPath(string suggestedFileName, SkillExportFormat format)
        {
            var dialog = new SaveFileDialog
            {
                Title = SkillTexts.Export,
                FileName = format == SkillExportFormat.Folder ? SkillLocations.SkillFileName : suggestedFileName,
                Filter = SkillTexts.ExportFilter(format),
                OverwritePrompt = format != SkillExportFormat.Folder,
                AddExtension = true,
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            };
            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }

        public SkillEditorResult? ShowEditor(SkillEditorRequest request)
        {
            var viewModel = new SkillEditorViewModel(request);
            var window = new SkillEditorWindow(viewModel, _theme);
            SetOwner(window);
            return window.ShowDialog() == true ? viewModel.Result : null;
        }

        public bool Confirm(string title, string message, string confirmText, string cancelText) =>
            _prompts.Confirm(title, message, confirmText, cancelText);

        public void ShowMessage(string title, string message)
        {
            var window = new ConfirmWindow(title, message, SkillTexts.EditorClose, SkillTexts.EditorClose, _theme);
            window.ConfirmButton.Visibility = Visibility.Collapsed; // chỉ một nút Đóng
            SetOwner(window);
            window.ShowDialog();
        }

        private void SetOwner(Window window)
        {
            IntPtr owner = IntPtr.Zero;
            try
            {
                owner = _ownerHandle();
            }
            catch (Exception)
            {
                // Không lấy được cửa sổ Revit: hiện giữa màn hình.
            }

            if (owner != IntPtr.Zero)
            {
                new WindowInteropHelper(window).Owner = owner;
            }
            else
            {
                window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
        }
    }
}
