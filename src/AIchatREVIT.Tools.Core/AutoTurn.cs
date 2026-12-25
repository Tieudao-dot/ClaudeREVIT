using System;
using System.Collections.Generic;
using System.Threading;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Một thẻ được tự đồng ý ở lượt "Tự động": loại (cũng là mã ghi nhật ký), nút coi như đã bấm và dữ liệu cho báo cáo.</summary>
    public sealed class AutoApproval
    {
        public AutoApproval(CardEnd kind, int choice, string text, int count = 0, IReadOnlyList<string>? names = null)
        {
            if (!CardEnds.IsAutoApproval(kind))
            {
                throw new ArgumentOutOfRangeException(nameof(kind));
            }

            Kind = kind;
            Choice = choice;
            Text = text ?? string.Empty;
            Count = count;
            Names = names ?? new string[0];
        }

        public CardEnd Kind { get; }

        /// <summary>Số thứ tự nút đồng ý của thẻ.</summary>
        public int Choice { get; }

        public string Text { get; }

        public int Count { get; }

        public IReadOnlyList<string> Names { get; }
    }

    /// <summary>Một dòng của báo cáo cuối lượt: một lần tự đồng ý, hoặc một lần không ghi vì khách đã đổi file.</summary>
    public sealed class AutoRecord
    {
        internal AutoRecord(AutoApproval? approval, string? refusedFile)
        {
            Approval = approval;
            RefusedFile = refusedFile;
        }

        /// <summary>Null khi là dòng từ chối vì đổi file.</summary>
        public AutoApproval? Approval { get; }

        public string? RefusedFile { get; }

        private volatile bool _failed;

        /// <summary>Lệnh được tự đồng ý rồi báo lỗi: báo cáo không được nói là việc đã làm xong.</summary>
        public bool Failed
        {
            get => _failed;
            internal set => _failed = value;
        }
    }

    /// <summary>
    /// Gom các lần tự đồng ý của MỘT lần chạy lệnh trên luồng này, để lệnh lỗi thì đánh dấu. Không đọc và không đổi công tắc.
    /// </summary>
    internal sealed class AutoRecordTrace : IDisposable
    {
        [ThreadStatic]
        private static AutoRecordTrace? _current;

        private readonly AutoRecordTrace? _previous;
        private readonly List<AutoRecord> _records = new List<AutoRecord>();

        private AutoRecordTrace()
        {
            _previous = _current;
            _current = this;
        }

        public static AutoRecordTrace Begin() => new AutoRecordTrace();

        internal static void Note(AutoRecord record) => _current?._records.Add(record);

        public void Failed()
        {
            foreach (AutoRecord record in _records)
            {
                record.Failed = true;
            }
        }

        public void Dispose() => _current = _previous;
    }

    /// <summary>
    /// CÔNG TẮC DUY NHẤT của chế độ "Tự động" (chủ dự án chốt 25/12/2026: tick thì add-in tự đồng ý các thẻ an toàn và xin đồng ý).
    /// <list type="bullet">
    /// <item>Chỉ khung chat bật, theo từng lượt (<c>AutoChatBackend</c>). Không lệnh, tham số, skill, file cấu hình hay yêu cầu MCP nào chạm tới.</item>
    /// <item>Chỉ bật khi lượt đang chạy: tắt khi lượt xong hay lỗi (<c>Dispose</c>), và ngay khi Dừng (token của lượt bị huỷ).</item>
    /// <item>Đọc ở: <see cref="ApprovalBroker.Ask"/> (chỗ duy nhất tự đồng ý), <see cref="FileSwitchGate"/> (không ghi sang file khác),
    /// <see cref="UserDialogTools"/> (không hỏi). <see cref="SafetyPolicyGate"/> không biết tới nó.</item>
    /// </list>
    /// </summary>
    public sealed class AutoTurn
    {
        /// <summary>Số dòng báo cáo giữ tối đa (số kỹ thuật; một lượt dài hơn thế thì bỏ dòng cũ nhất).</summary>
        private const int MaxRecords = 200;

        private readonly object _sync = new object();
        private readonly List<AutoRecord> _records = new List<AutoRecord>();
        private CancellationToken _stop;
        private bool _on;
        private int _generation;

        public bool IsOn
        {
            get
            {
                lock (_sync)
                {
                    return _on && !_stop.IsCancellationRequested;
                }
            }
        }

        /// <summary>Một lượt chat bắt đầu. Dispose khi lượt kết thúc. <paramref name="stop"/> là lệnh Dừng của lượt.</summary>
        public IDisposable StartChatTurn(bool auto, CancellationToken stop)
        {
            lock (_sync)
            {
                _generation++;
                _on = auto;
                _stop = stop;
                return new Scope(this, _generation);
            }
        }

        /// <summary>Đang tự động (và chưa Dừng) thì ghi lại và trả true; ngược lại false, thẻ hỏi khách như thường.</summary>
        internal bool TryApprove(AutoApproval approval, CancellationToken cancel)
        {
            lock (_sync)
            {
                if (!_on || _stop.IsCancellationRequested || cancel.IsCancellationRequested)
                {
                    return false;
                }

                var record = new AutoRecord(approval, null);
                Add(record);
                AutoRecordTrace.Note(record);
                return true;
            }
        }

        internal void NoteFileRefused(string? title)
        {
            lock (_sync)
            {
                Add(new AutoRecord(null, title ?? string.Empty));
            }
        }

        /// <summary>Lấy (và xoá) các dòng chưa báo cáo.</summary>
        public IReadOnlyList<AutoRecord> TakeRecords()
        {
            lock (_sync)
            {
                AutoRecord[] result = _records.ToArray();
                _records.Clear();
                return result;
            }
        }

        private void Add(AutoRecord record)
        {
            if (_records.Count == MaxRecords)
            {
                _records.RemoveAt(0);
            }

            _records.Add(record);
        }

        private void End(int generation)
        {
            lock (_sync)
            {
                if (generation == _generation)
                {
                    _on = false;
                }
            }
        }

        private sealed class Scope : IDisposable
        {
            private readonly AutoTurn _owner;
            private readonly int _number;

            public Scope(AutoTurn owner, int number)
            {
                _owner = owner;
                _number = number;
            }

            public void Dispose() => _owner.End(_number);
        }
    }
}
