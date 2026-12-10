using System;
using System.Collections.Generic;

namespace AIchatREVIT.Chat.History
{
    /// <summary>
    /// Khớp cặp sự kiện đóng file của Revit (bước khép K3, theo cách bước test N7 sửa <c>HistoryHost</c>): <c>DocumentClosing</c>
    /// huỷ được (khách bấm Cancel ở hộp "lưu thay đổi?", add-in khác huỷ) nên chỉ ghi nhớ; <c>DocumentClosed</c> được gọi cả khi việc
    /// đóng bị huỷ hay lỗi, nên chỉ coi file đã đóng khi Revit báo <c>Succeeded</c>. Hai sự kiện khớp nhau bằng <c>DocumentId</c>
    /// (số Revit đưa trong cả hai sự kiện); tài liệu chỉ đọc được trong <c>DocumentClosing</c>, nên mã tài liệu lấy ở đó.
    /// </summary>
    /// <remarks>
    /// Dùng ở <c>HistoryHost</c> (lịch sử trò chuyện, N7) và <c>PromptHost</c> (tình trạng mô hình cho gợi ý, N8), mỗi nơi một bản.
    /// Không phụ thuộc Revit để test được. Sự kiện của Revit chạy trên luồng chính; khoá chỉ để chắc khi gọi từ nơi khác.
    /// </remarks>
    public sealed class DocumentCloseTracker
    {
        private readonly object _gate = new object();
        private readonly Dictionary<int, string> _closing = new Dictionary<int, string>();

        /// <summary><c>DocumentClosing</c>: ghi nhớ mã tài liệu đang đóng; việc đóng còn có thể bị huỷ.</summary>
        public void Closing(int documentId, string documentKey)
        {
            if (documentKey == null)
            {
                throw new ArgumentNullException(nameof(documentKey));
            }

            lock (_gate)
            {
                _closing[documentId] = documentKey;
            }
        }

        /// <summary>
        /// <c>DocumentClosed</c>: quên cặp sự kiện này; trả mã tài liệu nếu Revit đóng xong thật (<paramref name="succeeded"/>),
        /// null nếu việc đóng bị huỷ / lỗi (file vẫn mở) hay không thấy <c>DocumentClosing</c> tương ứng.
        /// </summary>
        public string? Closed(int documentId, bool succeeded)
        {
            lock (_gate)
            {
                if (!_closing.TryGetValue(documentId, out string? key))
                {
                    return null;
                }

                _closing.Remove(documentId);
                return succeeded ? key : null;
            }
        }

        /// <summary>Số tài liệu đang chờ <c>DocumentClosed</c> (cho test).</summary>
        public int PendingCount
        {
            get
            {
                lock (_gate)
                {
                    return _closing.Count;
                }
            }
        }

        /// <summary>Revit đóng: quên mọi cặp đang chờ.</summary>
        public void Clear()
        {
            lock (_gate)
            {
                _closing.Clear();
            }
        }
    }
}
