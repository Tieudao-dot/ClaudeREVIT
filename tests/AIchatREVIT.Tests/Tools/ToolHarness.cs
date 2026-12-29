using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Luồng chính giả của Revit: một luồng riêng chạy <see cref="MainThreadDispatcher{TContext}.Drain"/> mỗi khi được
    /// đánh thức (như ExternalEvent). <see cref="Busy"/> = true giả cảnh Revit đang mở hộp thoại: Raise được ghi nhận nhưng
    /// không chạy gì.
    /// </summary>
    internal sealed class FakeMainThread : IMainThreadSignal, IDisposable
    {
        private readonly BlockingCollection<Action> _work = new BlockingCollection<Action>();
        private readonly Thread _thread;
        private int _raises;

        public FakeMainThread()
        {
            _thread = new Thread(Loop) { IsBackground = true, Name = "Revit giả" };
            _thread.Start();
        }

        public Thread Thread => _thread;

        public volatile bool Busy;

        public Action? OnRaise { get; set; }

        public int Raises => Volatile.Read(ref _raises);

        /// <summary>Số việc chưa được luồng nhận (chẩn đoán lượt chat quá hạn).</summary>
        public int QueuedWork => _work.Count;

        /// <summary>Luồng đang chạy một việc (chẩn đoán lượt chat quá hạn).</summary>
        public volatile bool IsWorking;

        public void Raise()
        {
            Interlocked.Increment(ref _raises);
            if (!Busy && OnRaise != null)
            {
                Action action = OnRaise;
                _work.Add(action);
            }
        }

        /// <summary>Chạy một việc trên luồng chính giả và chờ xong.</summary>
        public void RunAndWait(Action action)
        {
            using (var done = new ManualResetEventSlim())
            {
                _work.Add(() =>
                {
                    try
                    {
                        action();
                    }
                    finally
                    {
                        done.Set();
                    }
                });
                done.Wait(TimeSpan.FromSeconds(20));
            }
        }

        /// <summary>
        /// Test giả "khách đổi file": gán trên luồng Revit giả, tức sau khi vòng Drain trước đã xong. Revit thật không đổi file được giữa một
        /// lượt ExternalEvent; không chờ thì vòng Drain cũ còn chạy sẽ vớt lệnh mới bằng tài liệu cũ. Ngoại lệ: thẻ đang mở (hay đang ở
        /// chính luồng Revit giả) thì gán ngay, vì lúc đó khách đổi được và luồng Revit giả đang đứng chờ thẻ.
        /// </summary>
        public void WhenIdle(Action assign, Func<bool>? cardOpen = null)
        {
            if (Thread.CurrentThread == _thread || cardOpen?.Invoke() == true)
            {
                assign();
                return;
            }

            var done = new ManualResetEventSlim(); // không Dispose: quá hạn thì việc vẫn có thể chạy sau và gọi Set
            _work.Add(() =>
            {
                assign();
                done.Set();
            });
            if (!done.Wait(TimeSpan.FromSeconds(20)))
            {
                throw new TimeoutException("Luồng Revit giả bận quá 20 giây, chưa đổi được file đang xem.");
            }
        }

        public void Dispose()
        {
            _work.CompleteAdding();
            _thread.Join(TimeSpan.FromSeconds(5));
            _work.Dispose();
        }

        private void Loop()
        {
            foreach (Action action in _work.GetConsumingEnumerable())
            {
                IsWorking = true;
                action();
                IsWorking = false;
            }
        }
    }

    /// <summary>Hộp xác nhận giả: trả lời theo <see cref="Answer"/> và ghi lại câu hỏi.</summary>
    internal sealed class FakeConfirmation : IUserConfirmation
    {
        public bool Answer { get; set; } = true;

        /// <summary>Việc xảy ra trong lúc thẻ đang mở (vd khách gỡ dự án).</summary>
        public Action? OnAsk { get; set; }

        public List<WriteIntent> Asked { get; } = new List<WriteIntent>();

        public bool Confirm(WriteIntent intent)
        {
            // Nhiều luồng có thể hỏi cùng lúc (ConcurrentPlans_EachGetItsOwnCard): List không an toàn khi nhiều luồng cùng thêm, từng làm mất một câu hỏi
            // trên CI (bước LV1-RS). Khoá ghi; test đọc sau khi các luồng đã xong.
            lock (Asked)
            {
                Asked.Add(intent);
            }

            OnAsk?.Invoke();
            return Answer;
        }
    }

    /// <summary>Ráp đủ: Revit giả + luồng chính giả + hàng đợi + ToolService.</summary>
    internal sealed class ToolHarness : IDisposable
    {
        /// <param name="tools">Danh mục lệnh (đợt nâng cấp N0: test thêm nhóm lệnh thử); null = danh mục thật.</param>
        public ToolHarness(TimeSpan? startTimeout = null, TimeSpan? finishTimeout = null, IReadOnlyList<ToolSpec>? tools = null, ToolProgressHub? progress = null,
            ElementCatalog? elements = null)
        {
            Main = new FakeMainThread();
            Revit = new FakeRevit { MainThread = Main.Thread };
            Dispatcher = new MainThreadDispatcher<IRevitBackend>(Main, startTimeout ?? TimeSpan.FromSeconds(20), finishTimeout ?? TimeSpan.FromSeconds(20));
            Main.OnRaise = () => Dispatcher.Drain(Revit);
            Confirmation = new FakeConfirmation();
            Gate = new ConfirmDestructiveGate(Confirmation);
            Progress = progress;
            // Việc B2: coi file đang mở thuộc dự án để lệnh của gói gọi được (danh sách của ToolService vẫn chỉ là lõi).
            Service = new ToolService(Dispatcher, Gate, tools, log: Log, progress: progress, elements: elements) { PackContextSource = () => new PackContext(true) };
        }

        public FakeMainThread Main { get; }

        public FakeRevit Revit { get; }

        public MainThreadDispatcher<IRevitBackend> Dispatcher { get; }

        public FakeConfirmation Confirmation { get; }

        public ToolService Service { get; }

        /// <summary>Đợt UX nhóm D: nơi gom tiến độ và yêu cầu huỷ (null nếu test không dùng).</summary>
        public ToolProgressHub? Progress { get; }

        /// <summary>
        /// Cổng an toàn (đủ chính sách của SafetyPolicyGate). Bước test tổng thể: cổng cộng dồn số phần tử trong một lượt chat;
        /// harness không có khung chat nên mọi lệnh từ lúc dựng tính là một lượt, tới khi test gọi <see cref="NewTurn"/>.
        /// </summary>
        public ConfirmDestructiveGate Gate { get; }

        /// <summary>Như khách gửi tin mới trong khung chat: cổng đếm lại từ 0.</summary>
        public void NewTurn() => Gate.BeginTurn();

        /// <summary>Nhật ký lệnh (giai đoạn 4), ghi trong bộ nhớ.</summary>
        public RecordingCommandLog Log { get; } = new RecordingCommandLog();

        public McpToolResult Call(string tool, string argumentsJson)
        {
            JsonValue arguments = JsonParser.Parse(argumentsJson);
            return Service.CallToolAsync(tool, arguments, CancellationToken.None).GetAwaiter().GetResult();
        }

        /// <summary>Gọi lệnh, đòi thành công, trả JSON kết quả.</summary>
        public JsonValue Ok(string tool, string argumentsJson)
        {
            McpToolResult result = Call(tool, argumentsJson);
            if (result.IsError)
            {
                throw new Xunit.Sdk.XunitException(tool + " lỗi: " + result.Text);
            }

            return JsonParser.Parse(result.Text);
        }

        /// <summary>Gọi lệnh, đòi lỗi, trả câu lỗi.</summary>
        public string Fail(string tool, string argumentsJson)
        {
            McpToolResult result = Call(tool, argumentsJson);
            if (!result.IsError)
            {
                throw new Xunit.Sdk.XunitException(tool + " lẽ ra phải lỗi, nhưng trả: " + result.Text);
            }

            return result.Text;
        }

        public void Dispose()
        {
            Dispatcher.Shutdown();
            Main.Dispose();
            Revit.DeleteExportBaseFolder(); // đợt nâng cấp 2 (M0): thư mục xuất tạm của Revit giả, nếu có lệnh xuất đã ghi
        }
    }

    /// <summary>Nhật ký lệnh giả: giữ các dòng trong bộ nhớ (giai đoạn 4).</summary>
    internal sealed class RecordingCommandLog : ICommandLog
    {
        private readonly List<CommandLogEntry> _entries = new List<CommandLogEntry>();

        public IReadOnlyList<CommandLogEntry> Entries
        {
            get
            {
                lock (_entries)
                {
                    return _entries.ToList();
                }
            }
        }

        public CommandLogEntry Last => Entries.Last();

        public void Record(CommandLogEntry entry)
        {
            lock (_entries)
            {
                _entries.Add(entry);
            }
        }
    }

    /// <summary>Đồng hồ giả cho hàng đợi: Delay chỉ xong khi test gọi <see cref="Advance"/>.</summary>
    internal sealed class FakeClock
    {
        private readonly object _gate = new object();
        private readonly List<(TimeSpan Due, TaskCompletionSource<bool> Done)> _timers = new List<(TimeSpan, TaskCompletionSource<bool>)>();

        public TimeSpan Now { get; private set; }

        public int PendingTimers
        {
            get
            {
                lock (_gate)
                {
                    return _timers.Count;
                }
            }
        }

        public Task Delay(TimeSpan span, CancellationToken cancellation)
        {
            var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_gate)
            {
                _timers.Add((Now + span, done));
            }

            cancellation.Register(() =>
            {
                lock (_gate)
                {
                    _timers.RemoveAll(t => t.Done == done);
                }

                done.TrySetCanceled();
            });
            return done.Task;
        }

        public void Advance(TimeSpan span)
        {
            List<TaskCompletionSource<bool>> due;
            lock (_gate)
            {
                Now += span;
                due = new List<TaskCompletionSource<bool>>();
                for (int i = _timers.Count - 1; i >= 0; i--)
                {
                    if (_timers[i].Due <= Now)
                    {
                        due.Add(_timers[i].Done);
                        _timers.RemoveAt(i);
                    }
                }
            }

            foreach (TaskCompletionSource<bool> timer in due)
            {
                timer.TrySetResult(true);
            }
        }

        /// <summary>Chờ tới khi có một đồng hồ hết hạn từ <paramref name="minimumFromNow"/> trở lên (vd đồng hồ chờ xong 240 giây).</summary>
        public void WaitForTimerDueAfter(TimeSpan minimumFromNow)
        {
            DateTime limit = DateTime.UtcNow + TimeSpan.FromSeconds(20);
            while (true)
            {
                lock (_gate)
                {
                    if (_timers.Any(t => t.Due >= Now + minimumFromNow))
                    {
                        return;
                    }
                }

                if (DateTime.UtcNow > limit)
                {
                    throw new TimeoutException("Không có đồng hồ đủ dài đang chờ.");
                }

                Thread.Sleep(2);
            }
        }

        /// <summary>Chờ tới khi có ít nhất <paramref name="count"/> đồng hồ đang chạy (bên chờ đã tới bước Delay).</summary>
        public void WaitForTimers(int count = 1)
        {
            DateTime limit = DateTime.UtcNow + TimeSpan.FromSeconds(10);
            while (PendingTimers < count)
            {
                if (DateTime.UtcNow > limit)
                {
                    throw new TimeoutException("Không có đồng hồ nào đang chờ.");
                }

                Thread.Sleep(2);
            }
        }
    }
}
