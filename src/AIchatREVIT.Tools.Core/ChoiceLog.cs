using System;
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Kết quả ghi một điều tự chọn.</summary>
    public enum ChoiceRecordResult
    {
        Recorded,

        /// <summary>Không có lượt chat nào đang chạy.</summary>
        NoTurn,

        /// <summary>Đã đủ <see cref="ToolLimits.MaxChoicesPerTurn"/> điều.</summary>
        Full,
    }

    /// <summary>
    /// Feedback F3: những điều trợ lý báo là đã tự chọn (lệnh <c>record_choice</c>). Khung chat mở lượt (<see cref="OpenList"/>) và đóng lượt
    /// (<see cref="CloseList"/>); ghi ngoài lượt bị bỏ. Gọi được từ luồng bất kỳ. Danh sách do trợ lý khai, add-in không đảm bảo là đủ.
    /// </summary>
    public sealed class ChoiceLog
    {
        private readonly object _sync = new object();
        private readonly List<string> _current = new List<string>();
        private bool _inTurn;

        public void OpenList()
        {
            lock (_sync)
            {
                _current.Clear();
                _inTurn = true;
            }
        }

        public ChoiceRecordResult Record(string choice)
        {
            lock (_sync)
            {
                if (!_inTurn)
                {
                    return ChoiceRecordResult.NoTurn;
                }

                if (_current.Count >= ToolLimits.MaxChoicesPerTurn)
                {
                    return ChoiceRecordResult.Full;
                }

                _current.Add(choice ?? string.Empty);
                return ChoiceRecordResult.Recorded;
            }
        }

        /// <summary>Đóng lượt và trả những điều đã ghi trong lượt (rỗng nếu không có hay không có lượt).</summary>
        public IReadOnlyList<string> CloseList()
        {
            lock (_sync)
            {
                _inTurn = false;
                string[] result = _current.ToArray();
                _current.Clear();
                return result;
            }
        }
    }
}
