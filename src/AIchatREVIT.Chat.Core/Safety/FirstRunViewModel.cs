using System;
using System.Collections.Generic;
using AIchatREVIT.Chat.Mvvm;

namespace AIchatREVIT.Chat.Safety
{
    /// <summary>
    /// View model của màn hình lần chạy đầu (che khung chat tới khi người dùng đồng ý hết các bước). Chữ lấy từ bước hiện tại;
    /// màu, cỡ chữ, khoảng cách ở file theme như mọi phần khác của khung chat.
    /// </summary>
    public sealed class FirstRunViewModel : ObservableObject
    {
        private readonly FirstRunState _state;
        private readonly RelayCommand _accept;
        private string? _notice;

        public FirstRunViewModel(FirstRunState state)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _accept = new RelayCommand(Accept, () => _state.Current != null);
            _state.Changed += OnStateChanged;
        }

        public string ScreenTitle => FirstRunTexts.ScreenTitle;

        public string Footer => FirstRunTexts.NotYetAcceptedFooter;

        /// <summary>Màn hình còn hiện (còn bước chưa đồng ý).</summary>
        public bool IsVisible => !_state.IsComplete;

        /// <summary>Bước đang hiện (null khi xong). Giao diện chọn mẫu hiển thị theo kiểu của bước.</summary>
        public FirstRunStep? Current => _state.Current;

        public string Title => Current?.Title ?? string.Empty;

        public IReadOnlyList<string> Paragraphs => Current?.Paragraphs ?? new string[0];

        public string AcceptText => Current?.AcceptText ?? string.Empty;

        public string AcceptToolTip => Current?.AcceptToolTip ?? string.Empty;

        public string StepCounter
        {
            get
            {
                FirstRunStep? current = Current;
                if (current == null)
                {
                    return string.Empty;
                }

                int index = 0;
                for (int i = 0; i < _state.Steps.Count; i++)
                {
                    if (ReferenceEquals(_state.Steps[i], current))
                    {
                        index = i;
                    }
                }

                return FirstRunTexts.StepCounter(index, _state.Steps.Count);
            }
        }

        /// <summary>Thông báo phụ (vd không lưu được lựa chọn), hoặc null.</summary>
        public string? Notice
        {
            get => _notice;
            private set => SetProperty(ref _notice, value);
        }

        public RelayCommand AcceptCommand => _accept;

        public void Accept()
        {
            FirstRunStep? step = _state.Current;
            if (step != null)
            {
                _state.Accept(step);
            }
        }

        private void OnStateChanged(object? sender, EventArgs e)
        {
            Notice = _state.LastSaveFailed ? FirstRunTexts.SaveFailed : null;
            OnPropertyChanged(nameof(IsVisible));
            OnPropertyChanged(nameof(Current));
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(Paragraphs));
            OnPropertyChanged(nameof(AcceptText));
            OnPropertyChanged(nameof(AcceptToolTip));
            OnPropertyChanged(nameof(StepCounter));
            _accept.RaiseCanExecuteChanged();
        }
    }
}
