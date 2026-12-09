using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Agent.Processes;

namespace AIchatREVIT.Tests.Agent
{
    /// <summary>Ống trong bộ nhớ: một bên ghi, một bên đọc (Read chờ tới khi có dữ liệu hoặc ống đóng).</summary>
    internal sealed class BlockingPipeStream : Stream
    {
        private readonly object _gate = new object();
        private readonly Queue<byte> _bytes = new Queue<byte>();
        private bool _completed;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public void Complete()
        {
            lock (_gate)
            {
                _completed = true;
                Monitor.PulseAll(_gate);
            }
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            lock (_gate)
            {
                while (_bytes.Count == 0 && !_completed)
                {
                    Monitor.Wait(_gate);
                }

                int n = 0;
                while (n < count && _bytes.Count > 0)
                {
                    buffer[offset + n] = _bytes.Dequeue();
                    n++;
                }

                return n;
            }
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            lock (_gate)
            {
                if (_completed)
                {
                    throw new IOException("Ống đã đóng.");
                }

                for (int i = 0; i < count; i++)
                {
                    _bytes.Enqueue(buffer[offset + i]);
                }

                Monitor.PulseAll(_gate);
            }
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }

    /// <summary>stdin giả: giữ lại mọi byte được ghi; biết đã bị đóng chưa.</summary>
    internal sealed class RecordingInputStream : MemoryStream
    {
        private readonly TaskCompletionSource<byte[]> _closed = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<byte[]> Closed => _closed.Task;

        protected override void Dispose(bool disposing)
        {
            _closed.TrySetResult(ToArray());
            base.Dispose(disposing);
        }
    }

    /// <summary>Tiến trình giả: test ghi dòng JSON vào stdout, cho thoát với mã tuỳ ý; ghi lại các lần tắt.</summary>
    internal sealed class FakeChildProcess : IChildProcess
    {
        private readonly BlockingPipeStream _stdout = new BlockingPipeStream();
        private readonly BlockingPipeStream _stderr = new BlockingPipeStream();
        private readonly RecordingInputStream _stdin = new RecordingInputStream();
        private readonly TaskCompletionSource<int> _exited = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _killCount;

        public FakeChildProcess(ProcessStartSpec spec)
        {
            Spec = spec;
        }

        public ProcessStartSpec Spec { get; }

        public int Id => 4242;

        public Stream? StandardInput => _stdin;

        public Stream? StandardOutput => _stdout;

        public Stream? StandardError => _stderr;

        public Task<int> Exited => _exited.Task;

        public int KillCount => Volatile.Read(ref _killCount);

        public bool Disposed { get; private set; }

        /// <summary>Khi bị tắt có đóng stdout không (false: giả một tiến trình cháu còn giữ ống).</summary>
        public bool CloseOutputOnKill { get; set; } = true;

        /// <summary>Bị tắt có thoát không (false: giả tiến trình không chịu thoát).</summary>
        public bool ExitOnKill { get; set; } = true;

        public Task<byte[]> StdinClosed => _stdin.Closed;

        /// <summary>Nội dung stdin sau khi bên chạy đóng stdin (lỗi nếu 5 giây chưa đóng: claude thật sẽ chờ mãi).</summary>
        public string ReadStdinText()
        {
            if (!_stdin.Closed.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("stdin chưa được đóng.");
            }

            return new UTF8Encoding(false).GetString(_stdin.Closed.Result);
        }

        public void WriteLine(string line) => WriteRaw(new UTF8Encoding(false).GetBytes(line + "\n"));

        public void WriteRaw(byte[] bytes)
        {
            try
            {
                _stdout.Write(bytes, 0, bytes.Length);
            }
            catch (IOException)
            {
                // Đã bị tắt.
            }
        }

        public void WriteError(string text)
        {
            byte[] bytes = new UTF8Encoding(false).GetBytes(text);
            try
            {
                _stderr.Write(bytes, 0, bytes.Length);
            }
            catch (IOException)
            {
            }
        }

        /// <summary>Đóng stdout, stderr rồi thoát với mã <paramref name="code"/>.</summary>
        public void Exit(int code)
        {
            _stdout.Complete();
            _stderr.Complete();
            _exited.TrySetResult(code);
        }

        /// <summary>Thoát với mã <paramref name="code"/> nhưng stdout vẫn mở (giả một tiến trình cháu còn giữ ống).</summary>
        public void ExitKeepingOutputOpen(int code)
        {
            _exited.TrySetResult(code);
        }

        public void KillTree()
        {
            Interlocked.Increment(ref _killCount);
            if (CloseOutputOnKill)
            {
                _stdout.Complete();
                _stderr.Complete();
            }

            if (ExitOnKill)
            {
                _exited.TrySetResult(-1);
            }
        }

        public void Dispose()
        {
            Disposed = true;
        }
    }

    /// <summary>Bộ chạy giả: mỗi lần Start tạo một <see cref="FakeChildProcess"/> và gọi kịch bản của test.</summary>
    internal sealed class FakeLauncher : IProcessLauncher
    {
        private readonly Action<FakeChildProcess> _script;
        private readonly object _gate = new object();

        public FakeLauncher(Action<FakeChildProcess> script)
        {
            _script = script;
        }

        public List<FakeChildProcess> Started { get; } = new List<FakeChildProcess>();

        public Exception? StartError { get; set; }

        public FakeChildProcess Last
        {
            get
            {
                lock (_gate)
                {
                    return Started[Started.Count - 1];
                }
            }
        }

        public IChildProcess Start(ProcessStartSpec spec)
        {
            if (StartError != null)
            {
                throw StartError;
            }

            var process = new FakeChildProcess(spec);
            lock (_gate)
            {
                Started.Add(process);
            }

            _script(process);
            return process;
        }
    }

    /// <summary>Claude Code "đã cài" với phiên bản cho trước, không chạy gì.</summary>
    internal sealed class FixedInstallation : IClaudeInstallationProvider
    {
        private readonly ClaudeInstallation? _installation;
        private readonly string? _error;

        public FixedInstallation(ClaudeVersion version, string fileName = @"C:\Users\u\.local\bin\claude.exe")
        {
            _installation = new ClaudeInstallation(
                new ClaudeProgram(fileName),
                version,
                ClaudeVersionPolicy.Check(version, ClaudeCodeLimits.MinimumVersion, ClaudeCodeLimits.VerifiedVersion));
        }

        public FixedInstallation(string error)
        {
            _error = error;
        }

        public int Calls { get; private set; }

        public int Refreshes { get; private set; }

        public Task<ClaudeInstallation> GetAsync(bool refresh, CancellationToken cancellationToken)
        {
            Calls++;
            if (refresh)
            {
                Refreshes++;
            }

            if (_error != null)
            {
                return Task.FromException<ClaudeInstallation>(new ChatBackendException(_error));
            }

            return Task.FromResult(_installation!);
        }
    }

    /// <summary>Nơi nhận kết quả một lượt, ghi lại mọi lời gọi (luồng an toàn).</summary>
    internal sealed class RecordingTurnSink : IChatTurnSink
    {
        private readonly object _gate = new object();
        private readonly List<string> _events = new List<string>();
        private readonly StringBuilder _text = new StringBuilder();

        public string Text
        {
            get
            {
                lock (_gate)
                {
                    return _text.ToString();
                }
            }
        }

        public int AppendCount { get; private set; }

        public List<string> Events
        {
            get
            {
                lock (_gate)
                {
                    return new List<string>(_events);
                }
            }
        }

        public List<string> Notices => Events.FindAll(e => e.StartsWith("notice:", StringComparison.Ordinal)).ConvertAll(e => e.Substring(7));

        public List<string> Statuses => Events.FindAll(e => e.StartsWith("status:", StringComparison.Ordinal)).ConvertAll(e => e.Substring(7));

        public string? Completed { get; private set; }

        public void AppendText(string delta)
        {
            lock (_gate)
            {
                AppendCount++;
                _text.Append(delta);
                _events.Add("text:" + delta);
            }
        }

        public void ReportStatus(string status)
        {
            lock (_gate)
            {
                _events.Add("status:" + status);
            }
        }

        public void ReportNotice(string text)
        {
            lock (_gate)
            {
                _events.Add("notice:" + text);
            }
        }

        public void ReportCompleted(string summary)
        {
            lock (_gate)
            {
                Completed = summary;
                _events.Add("completed:" + summary);
            }
        }
    }

    /// <summary>Thư mục tạm riêng cho một test, tự xoá.</summary>
    internal sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "aichatrevit-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, true);
            }
            catch (Exception)
            {
                // Tiến trình con còn giữ file: bỏ qua.
            }
        }
    }
}
