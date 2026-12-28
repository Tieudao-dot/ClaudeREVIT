using System;
using System.Threading;
using System.Threading.Tasks;

namespace AIchatREVIT.Agent
{
    /// <summary>Đồng hồ và chờ giờ, để test đăng nhập (chờ nhiều phút) chạy bằng đồng hồ giả, không chờ thật.</summary>
    public interface IAsyncClock
    {
        DateTimeOffset UtcNow { get; }

        Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken);
    }

    /// <summary>Đồng hồ thật.</summary>
    public sealed class SystemAsyncClock : IAsyncClock
    {
        public static readonly SystemAsyncClock Instance = new SystemAsyncClock();

        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

        public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) => Task.Delay(delay, cancellationToken);
    }
}
