using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Mvvm;
using Xunit;

namespace AIchatREVIT.Tests.PoolGuard
{
    /// <summary>
    /// Làm nghẽn thread pool có chủ ý: hạ trần pool xuống <c>Cap</c> luồng (không cho pool đẻ thêm, kể cả khi thấy luồng bị chặn) rồi
    /// chiếm hết bằng việc chờ tín hiệu. <see cref="FreeOne"/> nhả đúng một luồng. Trong tình trạng đó mã add-in nào chặn một luồng
    /// nền để chờ việc khác cũng cần luồng nền sẽ kẹt chắc chắn (không phụ thuộc máy nhanh chậm), còn mã bất đồng bộ vẫn chạy xong.
    /// Dùng để <see cref="TestThreadPool"/> (mở sẵn 40 luồng cho cả bộ test) không che lỗi nghẽn thật của add-in.
    /// Chỉ dùng trong nhóm test chạy một mình; <see cref="Dispose"/> nhả hết và trả pool về như cũ.
    /// </summary>
    internal sealed class SaturatedPool : IDisposable
    {
        /// <summary>Hạn chờ của mọi bước: rộng để máy bận không làm đỏ oan, có hạn để lỗi nghẽn thành test đỏ chứ không treo.</summary>
        public static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

        private static readonly TimeSpan BlockerSafety = TimeSpan.FromMinutes(2);

        /// <summary>Mở một chỗ mà sau chừng này việc dò chưa chạy thì coi như chỗ đó đã bị việc của bộ chạy test giành.</summary>
        private static readonly TimeSpan StolenAfter = TimeSpan.FromSeconds(2);

        private readonly object _gate = new object();
        private readonly SemaphoreSlim _release = new SemaphoreSlim(0);
        private readonly int _minWorkers;
        private readonly int _minIo;
        private readonly int _maxWorkers;
        private readonly int _maxIo;
        private ManualResetEventSlim? _probe;
        private bool _closed;
        private int _started;
        private int _exited;

        public SaturatedPool()
        {
            ThreadPool.GetMinThreads(out _minWorkers, out _minIo);
            ThreadPool.GetMaxThreads(out _maxWorkers, out _maxIo);
            int cap = Math.Max(Environment.ProcessorCount, 4);
            try
            {
                Assert.True(ThreadPool.SetMinThreads(cap, _minIo), "không hạ được số luồng tối thiểu");
                Assert.True(ThreadPool.SetMaxThreads(cap, _maxIo), "không hạ được trần pool");
                for (int i = 0; i < cap; i++)
                {
                    ThreadPool.UnsafeQueueUserWorkItem(Block, null);
                }

                // Việc dò xếp ngay sau các việc chờ, trước mọi việc add-in xếp trong lúc nghẽn: nó chạy được tức là đã có chỗ trống.
                var probe = new ManualResetEventSlim();
                ThreadPool.UnsafeQueueUserWorkItem(_ => probe.Set(), null);
                _probe = probe;

                // Đủ cap việc chờ đang chạy; hoặc (còn việc khác đang giữ luồng) pool đã hết chỗ.
                var clock = Stopwatch.StartNew();
                int full = 0;
                while (Volatile.Read(ref _started) < cap && full < 50)
                {
                    Assert.True(clock.Elapsed < Limit, "không làm nghẽn được pool");
                    ThreadPool.GetAvailableThreads(out int available, out _);
                    full = available == 0 ? full + 1 : 0;
                    Thread.Sleep(5);
                }

                // Tự kiểm: đã nghẽn thật thì việc mới không được chạy (nếu chạy thì mọi canh gác dưới đây vô nghĩa).
                Assert.False(probe.Wait(TimeSpan.FromMilliseconds(300)), "pool chưa nghẽn: việc mới vẫn chạy được");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>
        /// Mở đúng một chỗ cho việc đang xếp hàng. Bộ chạy test cũng dùng pool: testhost có việc nền chặn một luồng rồi tự xếp lại
        /// vào hàng riêng của luồng đó (chờ tin từ vstest), nên nó có thể giành mất chỗ vừa nhả và giữ luôn (đo khi máy bận: 5/38 lượt).
        /// Khi đó mở thêm từng chỗ cho tới khi việc dò chạy được, tức là còn thừa đúng chỗ đã chạy nó.
        /// </summary>
        public void FreeOne()
        {
            lock (_gate)
            {
                _closed = true; // việc chờ chưa kịp chạy thì thôi, không giành lại luồng vừa nhả
            }

            var clock = Stopwatch.StartNew();
            int released = 0;
            do
            {
                Assert.True(clock.Elapsed < Limit, "mở chỗ trong pool mà việc đang xếp hàng vẫn không chạy");
                if (released < Volatile.Read(ref _started))
                {
                    released++;
                    _release.Release();
                }
                else
                {
                    ThreadPool.GetMaxThreads(out int workers, out int io);
                    Assert.True(ThreadPool.SetMaxThreads(workers + 1, io), "không nâng được trần pool");
                }
            }
            while (!_probe!.Wait(StolenAfter));
        }

        /// <summary>
        /// Luồng vừa nhả phải còn rảnh trong lúc add-in đang chờ (Claude Code, máy chủ…): việc xếp vào pool phải chạy được. Bắt cả
        /// lỗi "giữ một luồng nền để chờ" mà phần việc còn lại tình cờ không cần luồng nào khác nên không tự kẹt.
        /// </summary>
        public void AssertStillFree(string what)
        {
            var ran = new ManualResetEventSlim();
            ThreadPool.UnsafeQueueUserWorkItem(_ => ran.Set(), null);
            Assert.True(ran.Wait(Limit), what + ": add-in đang giữ một luồng nền để chờ");
        }

        public void Dispose()
        {
            int started;
            lock (_gate)
            {
                _closed = true;
                started = _started;
            }

            _release.Release(started + 1);
            var clock = Stopwatch.StartNew();
            while (Volatile.Read(ref _exited) < started && clock.Elapsed < Limit)
            {
                Thread.Sleep(5);
            }

            ThreadPool.SetMaxThreads(_maxWorkers, _maxIo);
            ThreadPool.SetMinThreads(_minWorkers, _minIo);
        }

        /// <summary>Chờ một việc xong trong hạn, không chạy ké việc đó trên luồng đang chờ.</summary>
        public static void Done(Task task, string what)
        {
            Assert.True(((IAsyncResult)task).AsyncWaitHandle.WaitOne(Limit), what + ": không xong khi pool chỉ còn một luồng (add-in chặn luồng nền?)");
            task.GetAwaiter().GetResult();
        }

        public static T Done<T>(Task<T> task, string what)
        {
            Done((Task)task, what);
            return task.Result;
        }

        public static void Until(Func<bool> condition, string what)
        {
            var clock = Stopwatch.StartNew();
            while (!condition())
            {
                Assert.True(clock.Elapsed < Limit, what);
                Thread.Sleep(5);
            }
        }

        private void Block(object? state)
        {
            lock (_gate)
            {
                if (_closed)
                {
                    return;
                }

                _started++;
            }

            _release.Wait(BlockerSafety);
            Interlocked.Increment(ref _exited);
        }
    }

    /// <summary>
    /// Luồng giao diện giả (một luồng riêng, không thuộc pool). <see cref="Run"/> đòi việc trả về trong hạn: hàm mà khách bấm
    /// (Gửi, Dừng…) không được chờ luồng nền.
    /// </summary>
    internal sealed class GuardUiThread : IUiDispatcher, IDisposable
    {
        private readonly BlockingCollection<Action> _queue = new BlockingCollection<Action>();
        private readonly Thread _thread;
        private Exception? _postError;

        public GuardUiThread()
        {
            _thread = new Thread(() =>
            {
                foreach (Action action in _queue.GetConsumingEnumerable())
                {
                    try
                    {
                        action();
                    }
                    catch (Exception ex)
                    {
                        _postError = ex;
                    }
                }
            })
            {
                IsBackground = true,
                Name = "Luồng giao diện giả (canh pool)",
            };
            _thread.Start();
        }

        /// <summary>
        /// Việc đẩy vào sau <see cref="Dispose"/> (vd từ callback hẹn giờ còn sót) bị bỏ qua: ném lỗi trên luồng hẹn giờ thì sập
        /// cả testhost, mọi test sau đó mất kết quả.
        /// </summary>
        public void Post(Action action)
        {
            try
            {
                _queue.Add(action);
            }
            catch (InvalidOperationException) when (_queue.IsAddingCompleted)
            {
            }
        }

        public void Run(Action action, string what)
        {
            var done = new ManualResetEventSlim();
            Exception? error = null;
            Post(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    error = ex;
                }
                finally
                {
                    done.Set();
                }
            });
            Assert.True(done.Wait(SaturatedPool.Limit), what + ": luồng giao diện đứng (chờ luồng nền)");
            Assert.Null(error);
            Assert.Null(_postError);
        }

        public void Dispose()
        {
            _queue.CompleteAdding();
            _thread.Join(SaturatedPool.Limit);
        }
    }
}
