using System;

namespace AIchatREVIT.Chat.Mvvm
{
    /// <summary>
    /// Chuyển việc về luồng giao diện. Bản WPF dùng Dispatcher của khung chat; test dùng <see cref="InlineUiDispatcher"/>.
    /// Việc gửi vào phải chạy đúng thứ tự gửi.
    /// </summary>
    public interface IUiDispatcher
    {
        void Post(Action action);
    }

    /// <summary>Chạy ngay trên luồng gọi. Dùng cho test và nơi không có luồng giao diện.</summary>
    public sealed class InlineUiDispatcher : IUiDispatcher
    {
        private readonly object _gate = new object();

        public void Post(Action action)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            // Khoá để các việc từ nhiều luồng không chạy chồng nhau, giống luồng giao diện thật.
            lock (_gate)
            {
                action();
            }
        }
    }
}
