using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Danh sách tin có đang bám theo cuối không, và có chữ mới khách chưa thấy không (đợt UX 3, ý 4). Tách khỏi WPF để test được:
    /// khung chat chỉ báo vị trí cuộn và hiện nút theo <see cref="HasUnseen"/>. "Chữ mới" là tin thêm vào hay chữ của tin đổi;
    /// mở "Việc đã làm", đổi cỡ chữ hay đổi bề rộng khung không tính.
    /// </summary>
    public sealed class ScrollFollower : IDisposable
    {
        private readonly List<ChatMessageViewModel> _watched = new List<ChatMessageViewModel>();
        private ObservableCollection<ChatMessageViewModel>? _messages;
        private bool _hasUnseen;

        public event EventHandler? Changed;

        public bool IsFollowing { get; private set; } = true;

        public bool HasUnseen
        {
            get => _hasUnseen;
            private set
            {
                if (_hasUnseen != value)
                {
                    _hasUnseen = value;
                    Changed?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        public void Watch(ObservableCollection<ChatMessageViewModel> messages)
        {
            Dispose();
            _messages = messages ?? throw new ArgumentNullException(nameof(messages));
            messages.CollectionChanged += OnCollectionChanged;
            WatchAll();
        }

        /// <summary>
        /// Danh sách vừa báo đổi vị trí hay kích thước (số liệu của đúng khung cuộn danh sách tin). Chỉ coi là khách tự cuộn khi vị
        /// trí đổi mà nội dung và vùng tin không đổi cỡ: thẻ hiện ra làm vùng tin thấp đi, hay vị trí bị kẹp lại vì nội dung ngắn đi /
        /// vùng tin cao lên, đều không làm mất việc bám cuối. Nội dung ngắn lại mà sau đó đang ở cuối thì coi như đã tới cuối: bám lại,
        /// hết "có tin mới". Trả về true khi khung chat cần cuộn xuống cuối.
        /// </summary>
        public bool ScrollChanged(double offset, double scrollable, double offsetChange, double extentChange, double viewportChange)
        {
            bool atEnd = offset >= scrollable - 1;
            bool byUser = offsetChange != 0 && extentChange == 0 && viewportChange == 0;
            if (scrollable <= 0 || byUser || (atEnd && extentChange <= 0))
            {
                UserScrolled(offset, scrollable); // khách cuộn, hoặc đang thấy cuối danh sách
                return false;
            }

            return IsFollowing && !atEnd;
        }

        /// <summary>Khách tự cuộn (hoặc danh sách ngắn lại tới mức không còn cuộn được).</summary>
        public void UserScrolled(double offset, double scrollable)
        {
            IsFollowing = offset >= scrollable - 1;
            if (IsFollowing)
            {
                HasUnseen = false;
            }
        }

        /// <summary>Thôi bám cuối vì khách đang xem một chỗ (mở / gập một tin dài, đợt UX 3, ý 12).</summary>
        public void Hold() => IsFollowing = false;

        public void JumpToEnd()
        {
            IsFollowing = true;
            HasUnseen = false;
        }

        public void Dispose()
        {
            if (_messages != null)
            {
                _messages.CollectionChanged -= OnCollectionChanged;
                _messages = null;
            }

            UnwatchAll();
        }

        private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            // Tin bị bớt không phải chữ mới. Danh sách xoá sạch (cuộc trò chuyện khác): về cuối.
            UnwatchAll();
            WatchAll();
            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                JumpToEnd();
            }
            else if (e.Action == NotifyCollectionChangedAction.Add)
            {
                ContentArrived();
            }
        }

        private void OnMessageChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ChatMessageViewModel.Text))
            {
                ContentArrived();
            }
        }

        private void ContentArrived()
        {
            if (!IsFollowing)
            {
                HasUnseen = true;
            }
        }

        private void WatchAll()
        {
            if (_messages == null)
            {
                return;
            }

            foreach (ChatMessageViewModel message in _messages)
            {
                message.PropertyChanged += OnMessageChanged;
                _watched.Add(message);
            }
        }

        private void UnwatchAll()
        {
            foreach (ChatMessageViewModel message in _watched)
            {
                message.PropertyChanged -= OnMessageChanged;
            }

            _watched.Clear();
        }
    }
}
