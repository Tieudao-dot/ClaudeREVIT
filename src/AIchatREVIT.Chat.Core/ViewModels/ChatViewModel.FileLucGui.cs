using System;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// File Revit khách đang xem lúc BẤM GỬI (thẻ "ghi vào file này?"). Mỗi đường bắt đầu lượt lấy một lần lúc khách bấm: Gửi, xếp
    /// hàng tin chờ, "Lưu cách vẽ". "Làm thật" và "Tiếp tục việc dở" làm tiếp việc của lượt trước nên theo file của lượt đó.
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private TurnDocument? _lastTurnDocument;

        /// <summary>Add-in đặt: file đang xem (null khi không biết). Chưa đặt thì không lượt nào hỏi.</summary>
        public Func<TurnDocument?>? DocumentAtSend { get; set; }

        private TurnDocument? CaptureDocument()
        {
            try
            {
                return DocumentAtSend?.Invoke();
            }
            catch (Exception)
            {
                return null; // đọc hỏng không được làm hỏng việc gửi tin
            }
        }
    }
}
