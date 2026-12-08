using System;
using System.Collections.Generic;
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
