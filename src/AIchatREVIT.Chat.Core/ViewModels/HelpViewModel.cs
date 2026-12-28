using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Chat.Mvvm;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Một câu mẫu của bảng Trợ giúp: bấm thì điền vào ô nhập (không gửi).</summary>
    public sealed class HelpExampleViewModel
    {
        internal HelpExampleViewModel(string text, Action<string> fill)
        {
            Text = text;
            FillCommand = new RelayCommand(() => fill(text));
        }

        public string Text { get; }

        public RelayCommand FillCommand { get; }
    }

    /// <summary>Một phần của bảng Trợ giúp: tiêu đề và các dòng chữ.</summary>
    public sealed class HelpSectionViewModel
    {
        internal HelpSectionViewModel(string title, IReadOnlyList<string> lines)
        {
            Title = title;
            Lines = lines;
        }

        public string Title { get; }

        public IReadOnlyList<string> Lines { get; }
    }

    /// <summary>
    /// Bảng Trợ giúp trong khung chat (đợt UX 2, U6): chữ tĩnh của add-in (<c>ChatTexts.TroGiup.cs</c>). Không đọc gì từ máy chủ, không gọi
    /// Claude, không ghi gì ra đĩa. Câu mẫu chỉ điền vào ô nhập; gửi hay không là việc của khách. Không dính WPF.
    /// </summary>
    public sealed class HelpViewModel : ObservableObject
    {
        private readonly RelayCommand _toggleCommand;
        private readonly RelayCommand _closeCommand;
        private bool _isOpen;
        private bool _pointsToQuickStart;

        internal HelpViewModel(Action<string> fillInput, Action showQuickStart)
        {
            ShowQuickStartCommand = new RelayCommand(() =>
            {
                IsOpen = false;
                showQuickStart();
            });
            _toggleCommand = new RelayCommand(() => IsOpen = !IsOpen);
            _closeCommand = new RelayCommand(() => IsOpen = false);
            var examples = new List<HelpExampleViewModel>();
            foreach (string text in ChatTexts.HelpExamples)
            {
                examples.Add(new HelpExampleViewModel(text, t =>
                {
                    fillInput(t);
                    IsOpen = false;
                }));
            }

            Examples = examples;
            Sections = BuildSections(true);
        }

        private bool _projectLine = true;

        /// <summary>Dòng "Dự án: …" chỉ có trên máy được dùng tính năng (quyền theo máy).</summary>
        internal void ShowProjectLine(bool show)
        {
            if (show != _projectLine)
            {
                _projectLine = show;
                Sections = BuildSections(show);
                OnPropertyChanged(nameof(Sections));
            }
        }

        private static IReadOnlyList<HelpSectionViewModel> BuildSections(bool projectLine) => new[]
        {
            new HelpSectionViewModel(ChatTexts.HelpCanDoTitle,
                projectLine ? ChatTexts.HelpCanDoLines : ChatTexts.HelpCanDoLines.Where(l => l != ChatTexts.HelpProjectLine).ToList()),
            new HelpSectionViewModel(ChatTexts.HelpCannotTitle, ChatTexts.HelpCannotLines),
            new HelpSectionViewModel(ChatTexts.HelpShortcutsTitle, ChatTexts.HelpShortcutLines),
            new HelpSectionViewModel(ChatTexts.HelpSupportTitle, new[] { ChatTexts.HelpSupportLine }),
        };

        /// <summary>Bảng đang mở.</summary>
        public bool IsOpen
        {
            get => _isOpen;
            set => SetProperty(ref _isOpen, value);
        }

        /// <summary>
        /// Đợt UX 3 (ý 9): khối "Bắt đầu nhanh" đang hiện thì phần "5 phút đầu" chỉ còn trỏ về khối đó, không liệt kê câu mẫu nữa.
        /// </summary>
        public bool PointsToQuickStart
        {
            get => _pointsToQuickStart;
            internal set
            {
                if (SetProperty(ref _pointsToQuickStart, value))
                {
                    OnPropertyChanged(nameof(ShowExamples));
                }
            }
        }

        public bool ShowExamples => !_pointsToQuickStart;

        public RelayCommand ShowQuickStartCommand { get; }

        public IReadOnlyList<HelpExampleViewModel> Examples { get; }

        public IReadOnlyList<HelpSectionViewModel> Sections { get; private set; }

        public RelayCommand ToggleCommand => _toggleCommand;

        public RelayCommand CloseCommand => _closeCommand;

        public string FirstMinutesTitle => ChatTexts.HelpFirstMinutesTitle;

        public string FirstMinutesIntro => ChatTexts.HelpFirstMinutesIntro;

        /// <summary>
        /// Chữ khách gõ ở ô nhập có phải lệnh mở bảng Trợ giúp không (<c>/giup</c> hoặc <c>?</c>, không phân biệt hoa thường, bỏ khoảng trắng hai đầu).
        /// </summary>
        public static bool IsHelpCommand(string? text)
        {
            string trimmed = (text ?? string.Empty).Trim();
            return string.Equals(trimmed, ChatTexts.HelpCommandSlash, StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, ChatTexts.HelpCommandQuestion, StringComparison.Ordinal);
        }
    }
}
