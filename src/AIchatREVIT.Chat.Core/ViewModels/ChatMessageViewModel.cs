using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using AIchatREVIT.Chat.Markdown;
using AIchatREVIT.Chat.Mvvm;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Ba loại tin nhắn trong khung chat.</summary>
    public enum ChatRole
    {
        User,
        Assistant,
        System,
    }

    /// <summary>Một skill Claude đã đọc trong lượt (đợt UX 2, U15): chữ "Tên (Nhãn)" và lệnh mở skill để xem.</summary>
    public sealed class UsedSkillViewModel
    {
        internal UsedSkillViewModel(string text, string toolTip, Action open)
        {
            Text = text;
            ToolTip = toolTip;
            OpenCommand = new RelayCommand(open);
        }

        public string Text { get; }

        public string ToolTip { get; }

        public RelayCommand OpenCommand { get; }
    }

    /// <summary>Một tin nhắn. Chữ đổi (hiện dần) thì phần markdown đã phân tích đổi theo.</summary>
    public sealed class ChatMessageViewModel : ObservableObject
    {
        private string _text;
        private IReadOnlyList<MarkdownBlock> _blocks;
        private bool _isStreaming;

        public ChatMessageViewModel(ChatRole role, string text, bool isError = false)
        {
            Role = role;
            IsError = isError;
            _text = text ?? string.Empty;
            _blocks = MarkdownParser.Parse(_text);
        }

        public ChatRole Role { get; }

        /// <summary>Các skill Claude đã đọc khi viết câu trả lời này (đợt UX 2, U15). Rỗng với tin khác.</summary>
        public ObservableCollection<UsedSkillViewModel> UsedSkills { get; } = new ObservableCollection<UsedSkillViewModel>();

        public bool HasUsedSkills => UsedSkills.Count > 0;

        public string UsedSkillsLabel => ChatTexts.UsedSkillsLabel;

        internal void AddUsedSkill(UsedSkillViewModel skill)
        {
            UsedSkills.Add(skill);
            OnPropertyChanged(nameof(HasUsedSkills));
        }

        public bool IsUser => Role == ChatRole.User;

        public bool IsAssistant => Role == ChatRole.Assistant;

        public bool IsSystem => Role == ChatRole.System;

        /// <summary>Tin hệ thống báo lỗi (hiện bằng màu báo lỗi).</summary>
        public bool IsError { get; }

        public string RoleLabel
        {
            get
            {
                switch (Role)
                {
                    case ChatRole.User:
                        return ChatTexts.RoleUser;
                    case ChatRole.Assistant:
                        return ChatTexts.RoleAssistant;
                    default:
                        return ChatTexts.RoleSystem;
                }
            }
        }

        /// <summary>Chữ gốc (markdown). Nút "Chép" chép đúng chữ này.</summary>
        public string Text
        {
            get => _text;
            private set
            {
                if (SetProperty(ref _text, value ?? string.Empty))
                {
                    Blocks = MarkdownParser.Parse(_text);
                }
            }
        }

        /// <summary>Chữ đã phân tích thành khối markdown để hiển thị.</summary>
        public IReadOnlyList<MarkdownBlock> Blocks
        {
            get => _blocks;
            private set => SetProperty(ref _blocks, value);
        }

        /// <summary>Câu trả lời đang hiện dần.</summary>
        public bool IsStreaming
        {
            get => _isStreaming;
            internal set => SetProperty(ref _isStreaming, value);
        }

        internal void Append(string delta)
        {
            if (!string.IsNullOrEmpty(delta))
            {
                Text = _text + delta;
            }
        }

        public override string ToString() => Role + ": " + Text;
    }
}
