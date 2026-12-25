using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.Theming;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Chat.Views;
using AIchatREVIT.Skills;
using Microsoft.Win32;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Hộp thoại của mục "Skill vẽ". Đợt LV1-TB (11/12/2026): hỏi xác nhận và thông báo là THẺ trong khung chat (<see cref="CardPrompts"/>), không
    /// còn cửa sổ riêng. Còn cửa sổ của Windows: hộp mở / lưu file (hộp của hệ điều hành), và cửa sổ sửa skill (<see cref="SkillEditorWindow"/>:
    /// trình soạn chữ nhiều dòng với ba ô, không phải thông báo; lý do ở <c>docs/ban-giao/lv1-tb.md</c>). Còn thẻ chưa trả lời trong
    /// khung chat thì không mở hộp file hay cửa sổ sửa: thẻ nhắc khách hoàn thành thẻ trước.
    /// </summary>
    public sealed class WpfSkillDialogs : ISkillDialogs
    {
        private readonly ThemeState _theme;
        private readonly OwnerWindow _revit;
        private readonly CardPrompts _prompts;

        public WpfSkillDialogs(ThemeState theme, OwnerWindow revitWindow, CardPrompts prompts)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _revit = revitWindow ?? throw new ArgumentNullException(nameof(revitWindow));
            _prompts = prompts ?? throw new ArgumentNullException(nameof(prompts));
        }

        /// <summary>Còn thẻ chưa trả lời: nhắc hoàn thành thẻ trước, việc vừa bấm chưa làm.</summary>
        private bool CardIsOpen()
        {
            if (!_prompts.HasOpenCard)
            {
                return false;
            }

            _prompts.NudgeOpenCard();
            return true;
        }

        public string? PickImportFile()
        {
            if (CardIsOpen())
            {
                return null;
            }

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
            if (CardIsOpen())
            {
                return null;
            }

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
            if (CardIsOpen())
            {
                return null;
            }

            var viewModel = new SkillEditorViewModel(request);
            var window = new SkillEditorWindow(viewModel, _theme);
            SetOwner(window);
            try
            {
                return window.ShowDialog() == true ? viewModel.Result : null;
            }
            catch (Exception)
            {
                _revit.Forget(); // có thể do cửa sổ chủ không còn hợp lệ: lần sau hỏi lại Revit
                throw;
            }
        }

        public bool Confirm(string title, string message, string confirmText, string cancelText) =>
            _prompts.Confirm(title, message, confirmText, cancelText);

        public void ShowMessage(string title, string message) => _prompts.Notify(title, message);

        private void SetOwner(Window window)
        {
            IntPtr owner = _revit.Handle; // 0: không lấy được cửa sổ Revit, hiện giữa màn hình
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
