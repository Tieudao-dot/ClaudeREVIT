using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt cải thiện UX, nhóm D: báo tiến độ và nhận lệnh huỷ cho lệnh ghi hàng loạt. Lệnh chạy trên luồng chính của Revit gọi
    /// <see cref="Begin"/> một lần (biết tổng số phần tử) rồi <see cref="Checkpoint"/> trước mỗi phần tử; <see cref="Checkpoint"/>
    /// ném <see cref="ToolCancelledException"/> nếu người dùng đã bấm Dừng. Lệnh ghi ném lỗi này bên trong Transaction thì
    /// Transaction bị rollback nguyên (như mọi <see cref="ToolException"/>): mô hình về như trước lệnh. Huỷ đến từ người dùng, không
    /// phải từ Claude, nên không có tham số nào cho Claude.
    /// </summary>
    public interface IToolProgress
    {
        /// <summary>Lệnh sắp làm <paramref name="total"/> phần tử.</summary>
        void Begin(int total);

        /// <summary>
        /// Đã xong <paramref name="done"/> phần tử, sắp làm phần tử kế. Người dùng đã huỷ thì ném <see cref="ToolCancelledException"/>
        /// (điểm an toàn: chưa làm dở phần tử nào).
        /// </summary>
        void Checkpoint(int done);
    }

    /// <summary>Lệnh bị người dùng huỷ giữa chừng. Là <see cref="ToolException"/> nên Transaction của lệnh được rollback.</summary>
    public sealed class ToolCancelledException : ToolException
    {
        public ToolCancelledException(string toolName, int done, int total)
            : base(ToolErrors.CancelledByUser(toolName, done, total))
        {
            Done = done;
            Total = total;
        }

        /// <summary>Số phần tử đã làm tới lúc huỷ (đã được hoàn tác cùng cả lệnh).</summary>
        public int Done { get; }

        public int Total { get; }
    }

    /// <summary>Tiến độ của lệnh đang chạy, cho giao diện.</summary>
    public sealed class ToolProgressInfo
    {
        public ToolProgressInfo(string tool, int done, int total)
        {
            Tool = tool;
            Done = done;
            Total = total;
        }

        public string Tool { get; }

        public int Done { get; }

        public int Total { get; }

        /// <summary>Đủ lớn để hiện "Đang làm 12/40" (từ <see cref="ToolLimits.ProgressMinElements"/> phần tử).</summary>
        public bool IsLong => Total >= ToolLimits.ProgressMinElements;
    }

    /// <summary>
    /// Nơi gom tiến độ của lệnh đang chạy và nhận yêu cầu huỷ từ khung chat. Một cái cho cả phiên Revit. <see cref="Changed"/> được
    /// gọi trên luồng chính của Revit (người nghe tự chuyển sang luồng giao diện); <see cref="RequestCancel"/> gọi được từ luồng nào
    /// cũng được. Chỉ huỷ lệnh đang chạy lúc bấm: yêu cầu huỷ không "để dành" cho lệnh sau.
    /// </summary>
    public sealed class ToolProgressHub
    {
        private readonly object _gate = new object();
        private CallProgress? _current;

        /// <summary>Tiến độ đổi (đầu lệnh, mỗi phần tử); null khi lệnh kết thúc.</summary>
        public event Action<ToolProgressInfo?>? Changed;

        /// <summary>Có lệnh hàng loạt đang chạy.</summary>
        public bool IsActive
        {
            get
            {
                lock (_gate)
                {
                    return _current != null;
                }
            }
        }

        /// <summary>Người dùng bấm Dừng: lệnh đang chạy (nếu có) dừng ở điểm an toàn kế tiếp và rollback. Trả true nếu có lệnh để huỷ.</summary>
        public bool RequestCancel()
        {
            CallProgress? current;
            lock (_gate)
            {
                current = _current;
            }

            if (current == null)
            {
                return false;
            }

            current.Cancel();
            return true;
        }

        /// <summary>ToolService gọi khi bắt đầu một lệnh trên luồng chính; <see cref="IDisposable.Dispose"/> khi lệnh xong.</summary>
        internal ToolProgressScope BeginCall(string toolName)
        {
            var call = new CallProgress(this, toolName);
            lock (_gate)
            {
                _current = call;
            }

            return new ToolProgressScope(this, call);
        }

        private void EndCall(CallProgress call)
        {
            bool wasCurrent;
            lock (_gate)
            {
                wasCurrent = ReferenceEquals(_current, call);
                if (wasCurrent)
                {
                    _current = null;
                }
            }

            if (wasCurrent && call.Reported)
            {
                Raise(null);
            }
        }

        private void Raise(ToolProgressInfo? info)
        {
            try
            {
                Changed?.Invoke(info);
            }
            catch (Exception)
            {
                // Người nghe hỏng không được làm hỏng lệnh.
            }
        }

        internal sealed class ToolProgressScope : IDisposable
        {
            private readonly ToolProgressHub _hub;

            public ToolProgressScope(ToolProgressHub hub, CallProgress call)
            {
                _hub = hub;
                Call = call;
            }

            public CallProgress Call { get; }

            public void Dispose() => _hub.EndCall(Call);
        }

        internal sealed class CallProgress : IToolProgress
        {
            private readonly ToolProgressHub _hub;
            private readonly string _tool;
            private int _total;
            private volatile bool _cancelRequested;

            public CallProgress(ToolProgressHub hub, string tool)
            {
                _hub = hub;
                _tool = tool;
            }

            public bool Reported { get; private set; }

            public void Cancel() => _cancelRequested = true;

            public void Begin(int total)
            {
                _total = Math.Max(0, total);
                Reported = true;
                _hub.Raise(new ToolProgressInfo(_tool, 0, _total));
            }

            public void Checkpoint(int done)
            {
                // Báo trước rồi mới kiểm cờ huỷ: người dùng bấm Dừng khi thấy "12/40" thì lệnh dừng đúng ở 12.
                if (Reported)
                {
                    _hub.Raise(new ToolProgressInfo(_tool, done, _total));
                }

                if (_cancelRequested)
                {
                    throw new ToolCancelledException(_tool, done, _total);
                }
            }
        }
    }

    /// <summary>Không báo gì, không huỷ (lệnh chạy ngoài ToolService, vd test dựng <see cref="ToolContext"/> trực tiếp).</summary>
    internal sealed class NoToolProgress : IToolProgress
    {
        public static readonly NoToolProgress Instance = new NoToolProgress();

        public void Begin(int total)
        {
        }

        public void Checkpoint(int done)
        {
        }
    }
}
