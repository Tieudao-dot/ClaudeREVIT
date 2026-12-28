using System;
using System.Threading;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đánh dấu khoảng thời gian add-in đang mở ngầm một file Revit (từ lúc mở tới lúc đóng, trên luồng chính). Mọi chỗ nghe
    /// sự kiện tài liệu của Revit (lịch sử trò chuyện, nút Hoàn tác, gợi ý câu lệnh…) bỏ qua sự kiện khi đang trong khoảng này:
    /// tài liệu mở ngầm không phải file khách đang vẽ. Lệnh MCP cũng không chạy chen vào khoảng này.
    /// </summary>
    public static class BackgroundDocumentScope
    {
        private static int _depth;

        public static bool Active => Volatile.Read(ref _depth) > 0;

        public static IDisposable Enter()
        {
            Interlocked.Increment(ref _depth);
            return new Token();
        }

        private sealed class Token : IDisposable
        {
            private int _done;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _done, 1) == 0)
                {
                    Interlocked.Decrement(ref _depth);
                }
            }
        }
    }
}
