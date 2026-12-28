using System;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Đồng hồ "đang làm" (đợt UX 3, ý 5): thời gian đã chạy của lượt, hiện ngay từ đầu cạnh dòng trạng thái. Lõi chỉ giữ mốc và
    /// chữ; khung chat gọi <see cref="RefreshElapsed"/> theo nhịp khi đang chạy và ngừng hẹn giờ khi lượt xong.
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private DateTimeOffset? _turnStartedAt;
        private string _elapsedText = string.Empty;

        /// <summary>Đồng hồ của máy; test thay bằng đồng hồ giả.</summary>
        internal Func<DateTimeOffset> ElapsedClock { get; set; } = () => DateTimeOffset.UtcNow;

        /// <summary>" · 0:42" khi đang có lượt; rỗng khi rảnh.</summary>
        public string ElapsedText
        {
            get => _elapsedText;
            private set => SetProperty(ref _elapsedText, value);
        }

        /// <summary>Đọc lại đồng hồ (luồng giao diện).</summary>
        public void RefreshElapsed()
        {
            if (_turnStartedAt is DateTimeOffset started)
            {
                ElapsedText = ChatTexts.Elapsed(ElapsedClock() - started);
            }
        }

        private void StartElapsed()
        {
            _turnStartedAt = ElapsedClock();
            RefreshElapsed();
        }

        private void ClearElapsed()
        {
            _turnStartedAt = null;
            ElapsedText = string.Empty;
        }
    }
}
