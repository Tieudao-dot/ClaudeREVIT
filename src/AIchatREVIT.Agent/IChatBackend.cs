using System;
using System.Threading;
using System.Threading.Tasks;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Lớp trung gian giữa khung chat và "bên trả lời". Giai đoạn 1 dùng <see cref="EchoChatBackend"/> (trả lời giả);
    /// giai đoạn 2 thêm một lớp chạy Claude Code cài đặt interface này, khung chat không phải viết lại.
    /// </summary>
    /// <remarks>
    /// Quy ước cho mọi bên trả lời:
    /// <list type="bullet">
    /// <item>Mỗi lượt là một lần gọi <see cref="RunTurnAsync"/>; khung chat không gọi lượt mới khi lượt cũ chưa xong.</item>
    /// <item>Được gọi <see cref="IChatTurnSink"/> từ bất kỳ luồng nào; khung chat tự chuyển về luồng giao diện.</item>
    /// <item>Khi <c>cancellationToken</c> bị huỷ (người dùng bấm Dừng) phải dừng sớm nhất có thể (giai đoạn 2: kết
    /// thúc cả cây tiến trình claude.exe) rồi ném <see cref="OperationCanceledException"/> hoặc trả về bình thường.
    /// Khung chat không chờ: bấm Dừng là giao diện trở lại sẵn sàng ngay, sự kiện tới muộn bị bỏ qua.</item>
    /// <item>Lỗi mà người dùng cần đọc: ném <see cref="ChatBackendException"/> với câu tiếng Việt dễ hiểu.</item>
    /// </list>
    /// </remarks>
    public interface IChatBackend
    {
        /// <summary>Một dòng mô tả chế độ đang dùng, hiện ở dòng trạng thái (vd "Chế độ thử: ...").</summary>
        string ModeDescription { get; }

        /// <summary>Chạy một lượt: nhận câu người dùng gõ, đẩy dần câu trả lời vào <paramref name="sink"/>.</summary>
        Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken);

        /// <summary>Người dùng bấm "Cuộc trò chuyện mới": quên ngữ cảnh cũ (giai đoạn 2: bỏ mã phiên).</summary>
        void ResetConversation();
    }

    /// <summary>Nội dung một lượt gửi đi.</summary>
    public sealed class ChatTurnRequest
    {
        public ChatTurnRequest(string text)
        {
            Text = text ?? throw new ArgumentNullException(nameof(text));
        }

        /// <summary>Đúng câu người dùng gõ (giữ nguyên xuống dòng).</summary>
        public string Text { get; }
    }

    /// <summary>Nơi bên trả lời đẩy kết quả về khung chat.</summary>
    public interface IChatTurnSink
    {
        /// <summary>Thêm một đoạn chữ vào cuối câu trả lời đang hiện (chữ hiện dần).</summary>
        void AppendText(string delta);

        /// <summary>Đổi dòng trạng thái (vd "Đang trả lời…", giai đoạn 2: "Claude đang vẽ tường…").</summary>
        void ReportStatus(string status);

        /// <summary>Thêm một tin hệ thống (vd "Đang thử lại…").</summary>
        void ReportNotice(string text);
    }

    /// <summary>Lỗi có câu thông báo cho người dùng (tiếng Việt), hiện nguyên văn trong khung chat.</summary>
    public sealed class ChatBackendException : Exception
    {
        public ChatBackendException(string userMessage)
            : base(userMessage)
        {
        }

        public ChatBackendException(string userMessage, Exception innerException)
            : base(userMessage, innerException)
        {
        }
    }
}
