using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent.Processes;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Chẩn đoán khi một lượt chat của test nghiệm thu quá hạn (CI đỏ 23/12/2026 chỉ có câu "Lượt chat không xong"): gom từng mục,
    /// mục nào lỗi thì ghi lỗi của mục đó, mục nào đứng thì bỏ sau <see cref="Limit"/>; không bao giờ ném hay chờ vô hạn, để lỗi gốc
    /// vẫn hiện. Chỉ chạy khi test đã đỏ. Không đọc biến môi trường.
    /// </summary>
    internal static class TurnDiagnostics
    {
        /// <summary>Hạn gom chẩn đoán (số trong test).</summary>
        public static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

        public static string Collect(params (string Name, Func<string> Read)[] sections)
        {
            var text = new StringBuilder("\n--- Chẩn đoán ---");
            string current = "?";
            bool done = false;
            try
            {
                // Luồng riêng, không mượn ThreadPool: pool có thể chính là chỗ đang kẹt.
                var worker = new Thread(() =>
                {
                    foreach ((string name, Func<string> read) in sections)
                    {
                        Volatile.Write(ref current, name);
                        string value;
                        try
                        {
                            value = read();
                        }
                        catch (Exception ex)
                        {
                            value = "(không đọc được: " + ex.GetType().Name + ": " + ex.Message + ")";
                        }

                        lock (text)
                        {
                            text.Append("\n[").Append(name).Append("] ").Append(value);
                        }
                    }

                    Volatile.Write(ref done, true);
                })
                { IsBackground = true, Name = "chẩn đoán lượt chat" };
                worker.Start();
                worker.Join(Limit);
            }
            catch (Exception ex)
            {
                lock (text)
                {
                    text.Append("\n(không gom được chẩn đoán: ").Append(ex.GetType().Name).Append(')');
                }
            }

            lock (text)
            {
                if (!Volatile.Read(ref done))
                {
                    text.Append("\n(dừng gom sau ").Append(Limit).Append(", đang đứng ở mục: ").Append(Volatile.Read(ref current)).Append(')');
                }

                return text.ToString();
            }
        }

        /// <summary>Một dòng, cắt ngắn.</summary>
        public static string Cut(string? value, int max = 400)
        {
            string line = (value ?? "<null>").Replace("\r", "\\r").Replace("\n", "\\n");
            return line.Length <= max ? line : line.Substring(0, max) + "… (" + line.Length + " ký tự)";
        }

        /// <summary>Số mục và <paramref name="last"/> mục cuối, mỗi mục một dòng.</summary>
        public static string Lines<T>(IEnumerable<T> items, Func<T, string> show, int last = 15)
        {
            List<T> all = items.ToList();
            return all.Count + " mục" + string.Concat(all.Skip(Math.Max(0, all.Count - last)).Select(i => "\n    " + Cut(show(i))));
        }

        public static string ThreadPoolState()
        {
            ThreadPool.GetAvailableThreads(out int freeWorkers, out int freeIo);
            ThreadPool.GetMinThreads(out int minWorkers, out int minIo);
            ThreadPool.GetMaxThreads(out int maxWorkers, out int maxIo);

            // Hai số dưới không có trên .NET Framework 4.8: đọc bằng reflection để khỏi rẽ nhánh theo nền.
            object? Read(string property) => typeof(ThreadPool).GetProperty(property)?.GetValue(null);
            return "worker rảnh " + freeWorkers + " (min " + minWorkers + ", max " + maxWorkers + "), IO rảnh " + freeIo + " (min " + minIo + ", max " + maxIo
                + "), PendingWorkItemCount " + (Read("PendingWorkItemCount") ?? "không có trên nền này") + ", ThreadCount " + (Read("ThreadCount") ?? "không có trên nền này");
        }
    }

    /// <summary>Bọc bộ chạy tiến trình: nhớ tiến trình nào đã chạy, còn sống không, và đoạn cuối đã ghi / đọc qua ba ống.</summary>
    internal sealed class RecordingLauncher : IProcessLauncher
    {
        private readonly IProcessLauncher _inner;
        private readonly List<Child> _children = new List<Child>();

        public RecordingLauncher(IProcessLauncher inner) => _inner = inner;

        public IChildProcess Start(ProcessStartSpec spec)
        {
            var child = new Child(_inner.Start(spec), string.Join(" ", spec.Arguments.Where(a => a.StartsWith("-", StringComparison.Ordinal) || a == "auth" || a == "status")));
            lock (_children)
            {
                _children.Add(child);
            }

            return child;
        }

        public string Describe()
        {
            List<Child> children;
            lock (_children)
            {
                children = _children.ToList();
            }

            // Không qua Lines: mỗi tiến trình đã tự cắt ngắn và cần giữ xuống dòng.
            return children.Count + " tiến trình đã chạy" + string.Concat(children.Skip(Math.Max(0, children.Count - 3)).Select(c => "\n    " + c.Describe()));
        }

        private sealed class Child : IChildProcess
        {
            private readonly IChildProcess _inner;
            private readonly string _flags;
            private readonly DateTime _started = DateTime.UtcNow;
            private readonly TailStream? _in;
            private readonly TailStream? _out;
            private readonly TailStream? _err;

            public Child(IChildProcess inner, string flags)
            {
                _inner = inner;
                _flags = flags;
                _in = TailStream.Wrap(inner.StandardInput);
                _out = TailStream.Wrap(inner.StandardOutput);
                _err = TailStream.Wrap(inner.StandardError);
            }

            public int Id => _inner.Id;

            public Stream? StandardInput => _in;

            public Stream? StandardOutput => _out;

            public Stream? StandardError => _err;

            public Task<int> Exited => _inner.Exited;

            public void KillTree() => _inner.KillTree();

            public void Dispose() => _inner.Dispose();

            public string Describe() => "pid " + Id + " " + (Exited.IsCompleted ? "đã thoát (mã " + Exited.Result + ")" : "CÒN SỐNG")
                + ", chạy từ " + (DateTime.UtcNow - _started).TotalSeconds.ToString("0") + " giây trước, cờ: " + TurnDiagnostics.Cut(_flags)
                + "\n      stdin nhận: " + (_in?.Describe() ?? "-")
                + "\n      stdout gửi: " + (_out?.Describe() ?? "-")
                + "\n      stderr: " + (_err?.Describe() ?? "-");
        }

        /// <summary>Chuyển tiếp mọi thao tác tới ống thật, giữ lại <see cref="Kept"/> byte cuối đã đi qua.</summary>
        private sealed class TailStream : Stream
        {
            private const int Kept = 1500;
            private readonly Stream _inner;
            private readonly Queue<byte> _tail = new Queue<byte>();
            private long _total;

            private TailStream(Stream inner) => _inner = inner;

            public static TailStream? Wrap(Stream? inner) => inner == null ? null : new TailStream(inner);

            public override bool CanRead => _inner.CanRead;

            public override bool CanSeek => _inner.CanSeek;

            public override bool CanWrite => _inner.CanWrite;

            public override long Length => _inner.Length;

            public override long Position { get => _inner.Position; set => _inner.Position = value; }

            public override void Flush() => _inner.Flush();

            public override Task FlushAsync(CancellationToken cancellationToken) => _inner.FlushAsync(cancellationToken);

            public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);

            public override void SetLength(long value) => _inner.SetLength(value);

            public override int Read(byte[] buffer, int offset, int count)
            {
                int read = _inner.Read(buffer, offset, count);
                Keep(buffer, offset, read);
                return read;
            }

            public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                int read = await _inner.ReadAsync(buffer, offset, count, cancellationToken).ConfigureAwait(false);
                Keep(buffer, offset, read);
                return read;
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                Keep(buffer, offset, count); // ghi trước: ống đứng thì vẫn thấy đang gửi gì
                _inner.Write(buffer, offset, count);
            }

            public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                Keep(buffer, offset, count);
                return _inner.WriteAsync(buffer, offset, count, cancellationToken);
            }

            public string Describe()
            {
                lock (_tail)
                {
                    return _total + " byte" + (_total == 0 ? string.Empty : ", cuối: " + TurnDiagnostics.Cut(Encoding.UTF8.GetString(_tail.ToArray()), Kept));
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _inner.Dispose();
                }

                base.Dispose(disposing);
            }

            private void Keep(byte[] buffer, int offset, int count)
            {
                lock (_tail)
                {
                    for (int i = 0; i < count; i++)
                    {
                        _tail.Enqueue(buffer[offset + i]);
                        if (_tail.Count > Kept)
                        {
                            _tail.Dequeue();
                        }
                    }

                    _total += Math.Max(0, count);
                }
            }
        }
    }

    /// <summary>Bọc danh mục lệnh của MCP server: nhớ từng yêu cầu tới, và yêu cầu nào chưa trả lời.</summary>
    internal sealed class RecordingToolProvider : IMcpToolProvider
    {
        private readonly IMcpToolProvider _inner;
        private readonly List<(string Name, DateTime Start, Task<McpToolResult> Result)> _calls = new List<(string, DateTime, Task<McpToolResult>)>();
        private int _lists;

        public RecordingToolProvider(IMcpToolProvider inner) => _inner = inner;

        public IReadOnlyList<McpToolDefinition> ListTools()
        {
            Interlocked.Increment(ref _lists);
            return _inner.ListTools();
        }

        public Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation)
        {
            Task<McpToolResult> result = _inner.CallToolAsync(name, arguments, cancellation);
            lock (_calls)
            {
                _calls.Add((name, DateTime.UtcNow, result));
            }

            return result;
        }

        public string Describe()
        {
            List<(string Name, DateTime Start, Task<McpToolResult> Result)> calls;
            lock (_calls)
            {
                calls = _calls.ToList();
            }

            return "tools/list " + Volatile.Read(ref _lists) + " lần; tools/call " + TurnDiagnostics.Lines(calls, c => c.Name + ": " + c.Result.Status
                + (c.Result.IsCompleted ? string.Empty : " (CHƯA TRẢ LỜI, tới " + (DateTime.UtcNow - c.Start).TotalSeconds.ToString("0") + " giây trước)"));
        }
    }
}
