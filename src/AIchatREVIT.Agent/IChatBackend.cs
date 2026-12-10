using System;
using System.Threading;
using System.Threading.Tasks;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Lớp trung gian giữa khung chat và "bên trả lời". Add-in dùng <see cref="ClaudeCodeBackend"/> (chạy Claude Code,
    /// giai đoạn 2); test dùng <see cref="EchoChatBackend"/> (trả lời giả của giai đoạn 1).
    /// </summary>
    /// <remarks>
    /// Quy ước cho mọi bên trả lời:
    /// <list type="bullet">
    /// <item>Mỗi lượt là một lần gọi <see cref="RunTurnAsync"/>, trên luồng nền; khung chat không gọi lượt mới khi lượt
    /// cũ chưa trả về, kể cả khi người dùng đã bấm Dừng (lượt mới chờ lượt cũ trả về hẳn).</item>
    /// <item><see cref="ResetConversation"/> được gọi trên luồng giao diện, ngay khi người dùng bấm "Cuộc trò chuyện
    /// mới"; lúc đó lượt vừa bị huỷ có thể vẫn đang kết thúc trên luồng nền. Bên trả lời phải tự giữ an toàn giữa hai
    /// lời gọi này (vd khoá khi đọc / ghi mã phiên).</item>
    /// <item>Hàm đăng ký huỷ (<c>CancellationToken.Register</c>) chạy ngay trên luồng giao diện khi người dùng bấm
    /// Dừng: chỉ làm việc nhanh, không chờ tiến trình con kết thúc trong đó.</item>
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
        /// <param name="preview">
        /// Đợt nâng cấp N10: khách đang bật "Xem trước" — lượt này mọi lệnh ghi bị chặn và chỉ được ghi lại (cổng
        /// <c>PreviewGate</c>, do <c>PreviewChatBackend</c> báo khi lượt bắt đầu). Bên trả lời không đổi gì theo cờ này.
        /// </param>
        public ChatTurnRequest(string text, bool preview = false)
        {
            Text = text ?? throw new ArgumentNullException(nameof(text));
            Preview = preview;
        }

        /// <summary>Đúng câu người dùng gõ (giữ nguyên xuống dòng).</summary>
        public string Text { get; }

        /// <summary>Đợt nâng cấp N10: lượt xem trước (mặc định không).</summary>
        public bool Preview { get; }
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

        /// <summary>
        /// Lượt xong bình thường, kèm một tóm tắt ngắn (vd "xong sau 4,2 giây") để khung chat hiện sau chữ "Sẵn sàng" ở dòng
        /// trạng thái. Không gọi thì dòng trạng thái chỉ ghi "Sẵn sàng".
        /// </summary>
        void ReportCompleted(string summary);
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
