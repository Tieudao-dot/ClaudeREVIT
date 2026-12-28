using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AIchatREVIT.Chat.History
{
    /// <summary>
    /// Nhật ký chẩn đoán lịch sử trò chuyện (lỗi F5, S5): sự kiện Revit, loại danh tính, mã băm, kết quả đọc / ghi, tên loại lỗi bị
    /// nuốt. KHÔNG tên file, đường dẫn, nội dung trò chuyện, tài khoản, tên máy hay tên người dùng: chỉ nhận các giá trị đã băm, tên
    /// enum và tên lớp. Lỗi ghi nhật ký không ảnh hưởng lịch sử.
    /// </summary>
    public sealed class HistoryJournal
    {
        public const string FilePrefix = "history";

        /// <summary>Dòng đầu mỗi file.</summary>
        public const string Header =
            "# Nhật ký chẩn đoán lịch sử trò chuyện AIchatREVIT: thời điểm | tiến trình Revit | việc | chi tiết (mã đã băm). "
            + "Không ghi tên file, đường dẫn, nội dung chat hay tài khoản.";

        private readonly Action<string> _write;
        private readonly Dictionary<string, string> _last = new Dictionary<string, string>(StringComparer.Ordinal);

        public HistoryJournal(Action<string> write) => _write = write ?? throw new ArgumentNullException(nameof(write));

        /// <summary>Một lỗi bị nuốt: chỉ tên loại (thông điệp có thể chứa đường dẫn).</summary>
        public void Failed(string where, Exception error) => Always("error", "where=" + where + " | type=" + error.GetType().Name);

        internal void Always(string what, string details)
        {
            try
            {
                _write(what + " | " + details);
            }
            catch (Exception)
            {
                // Nhật ký không bao giờ làm hỏng lịch sử.
            }
        }

        /// <summary>Chỉ ghi khi khác lần ghi trước của cùng <paramref name="subject"/> (ViewActivated xảy ra liên tục).</summary>
        internal void Changed(string subject, string what, string details)
        {
            if (_last.TryGetValue(subject, out string? before) && before == details)
            {
                return;
            }

            _last[subject] = details;
            Always(what, details);
        }

        internal void Reset() => _last.Clear();

        internal static string Describe(ProjectIdentity identity) =>
            "doc=" + identity.RuntimeKey + " | kind=" + identity.Kind + " | key=" + (identity.HistoryCode ?? "-") + " | file=" + ShortCode(identity.CreationGuid);

        /// <summary>Mã tạo file băm ngắn (8 chữ số hex), đủ để so hai lần đọc; "-" khi không có.</summary>
        internal static string ShortCode(string? creationGuid)
        {
            if (string.IsNullOrEmpty(creationGuid))
            {
                return "-";
            }

            uint hash = 2166136261u;
            foreach (byte b in Encoding.UTF8.GetBytes(creationGuid!.ToLowerInvariant()))
            {
                hash = unchecked((hash ^ b) * 16777619u);
            }

            return hash.ToString("x8", CultureInfo.InvariantCulture);
        }
    }
}
