using System;
using System.Collections.Specialized;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Giờ trên từng tin (đợt UX 3, ý 11): tin mới lấy giờ của máy; tin từ lịch sử giữ giờ đã lưu (bản cũ không lưu thì để trống).
    /// Giờ chỉ để hiện và lưu lịch sử: không vào lời gửi Claude, nút Chép hay file xuất.
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private Func<DateTimeOffset> _messageClock = () => DateTimeOffset.Now;
        private DateTime _timesShownFor;

        /// <summary>Đồng hồ cho giờ của tin; test và ảnh giao diện thay bằng đồng hồ cố định.</summary>
        internal Func<DateTimeOffset> MessageClock
        {
            get => _messageClock;
            set => _messageClock = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>Sang ngày mới thì tính lại chữ giờ của mọi tin (khung chat gọi khi hiện lại hay rê chuột vào).</summary>
        public void RefreshMessageTimes()
        {
            DateTimeOffset now = _messageClock();
            if (now.ToLocalTime().Date == _timesShownFor)
            {
                return;
            }

            _timesShownFor = now.ToLocalTime().Date;
            foreach (ChatMessageViewModel message in Messages)
            {
                message.UpdateTimeText(now);
            }
        }

        private ChatMessageViewModel NewMessage(ChatRole role, string text, bool isError = false) =>
            new ChatMessageViewModel(role, text, isError, _messageClock());

        private void OnMessagesChangedTime(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems != null)
            {
                DateTimeOffset now = _messageClock();
                foreach (ChatMessageViewModel message in e.NewItems)
                {
                    message.UpdateTimeText(now);
                }

                RefreshMessageTimes();
            }
        }
    }
}
