using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AIchatREVIT.Tests
{
    /// <summary>
    /// CHỈ cho bộ test: mở sẵn đủ luồng nền. Bộ test chạy ba nền cùng lúc trên máy CI 4 nhân, nhiều bài giữ luồng nền trong lúc chờ;
    /// pool chỉ thêm khoảng một luồng mỗi giây nên bài vô can có thể chờ quá hạn 10 giây (CI 51173449368: Claude Code giả "không khởi
    /// động được sau 10 giây"). Đo trên 2 nhân, tổng thời gian chậm bất thường ngoài phần dự án: 10,9–17,4 giây khi chưa có, 7,7–9,1 giây khi
    /// mở sẵn 40 luồng; bỏ các bài của phần dự án thì không đỡ (15,6–16,7), nên không sửa riêng bài nào được.
    /// Mặt trái: có thể che lỗi nghẽn luồng nền thật của add-in; add-in không dùng cấu hình này (docs/ban-giao/tmda-4-test.md).
    /// </summary>
    internal static class TestThreadPool
    {
        private const int Workers = 40;

        [ModuleInitializer]
        internal static void Prepare()
        {
            ThreadPool.GetMinThreads(out int workers, out int io);
            ThreadPool.SetMinThreads(Math.Max(workers, Workers), io);
        }
    }
}

#if !NET5_0_OR_GREATER
namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    internal sealed class ModuleInitializerAttribute : Attribute
    {
    }
}
#endif
