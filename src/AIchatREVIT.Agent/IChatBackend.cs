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
        public string Text { get; private set; }

        /// <summary>Cùng lượt, lời gửi khác (thư mục dự án thêm dòng mục lục quy tắc); mọi thứ khác, kể cả cờ xem trước, giữ nguyên.</summary>
        public ChatTurnRequest WithText(string text)
        {
            var copy = (ChatTurnRequest)MemberwiseClone();
            copy.Text = text ?? throw new ArgumentNullException(nameof(text));
            return copy;
        }

        /// <summary>Feedback F2: file khách đính kèm vào đúng tin này (rỗng: như trước).</summary>
        public System.Collections.Generic.IReadOnlyList<TurnAttachment> Attachments { get; set; } = Array.Empty<TurnAttachment>();

        /// <summary>
        /// File khách đang xem lúc bấm gửi (<c>TurnDocument</c> của Tools.Core, dự án này không tham chiếu); null = không biết. Bên trả lời
        /// không đọc; <c>TurnDocumentChatBackend</c> báo cho thẻ "ghi vào file này?".
        /// </summary>
        public object? Document { get; set; }

        /// <summary>Lượt "Tự động" (mặc định không). Chỉ khung chat đặt.</summary>
        public bool Auto { get; set; }

        /// <summary>
        /// Lượt add-in tự gửi để làm tiếp tin trước của khách (chế độ "Tự động"): các bộ đếm theo tin (số phần tử cộng dồn, ảnh, nạp family,
        /// đọc file) KHÔNG được đặt lại. Chỉ khung chat đặt.
        /// </summary>
        public bool ContinuesTurn { get; set; }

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

    /// <summary>
    /// Loại lỗi mà khung chat có thể xử lý riêng (đợt UX): ngoài câu báo, khung chat có thể mở thẳng phần Cài đặt tương ứng.
    /// </summary>
    public enum ChatFailureKind
    {
        Other = 0,

        /// <summary>Gói tài khoản Claude không dùng được Claude Code (vd gói Free).</summary>
        PlanNotUsable,

        /// <summary>Model khách chọn trong Cài đặt (hoặc model mặc định) không dùng được với tài khoản này.</summary>
        ModelUnavailable,

        /// <summary>Hết hạn mức sử dụng của gói (đợt UX 2, đợt C, U12): khung chat hiện nút "Tiếp tục việc dở".</summary>
        UsageLimit,

        /// <summary>Claude Code trên máy cũ hơn bản tối thiểu.</summary>
        ClaudeTooOld,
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

        public ChatBackendException(string userMessage, ChatFailureKind kind)
            : base(userMessage)
        {
            Kind = kind;
        }

        /// <summary>Loại lỗi (mặc định <see cref="ChatFailureKind.Other"/>).</summary>
        public ChatFailureKind Kind { get; }
    }

    /// <summary>
    /// Cảnh báo sắp hết hạn mức (đợt UX, nhóm C): Claude Code gửi sự kiện <c>rate_limit_event</c> với trạng thái
    /// <c>allowed_warning</c> trong luồng JSON. Add-in không tự đặt ngưỡng nào: Claude Code quyết định khi nào cảnh báo.
    /// </summary>
    public sealed class UsageWarning
    {
        public UsageWarning(int? usedPercent, DateTimeOffset? resetsAt, string message)
        {
            UsedPercent = usedPercent;
            ResetsAt = resetsAt;
            Message = message ?? throw new ArgumentNullException(nameof(message));
        }

        /// <summary>Đã dùng khoảng bao nhiêu phần trăm (0 đến 100), nếu Claude Code có báo.</summary>
        public int? UsedPercent { get; }

        /// <summary>Giờ hạn mức làm mới, nếu Claude Code có báo.</summary>
        public DateTimeOffset? ResetsAt { get; }

        /// <summary>Câu nhắc tiếng Việt, sẵn để hiện.</summary>
        public string Message { get; }
    }

    /// <summary>
    /// Nơi nhận cảnh báo hạn mức. Bên nhận <see cref="IChatTurnSink"/> cài thêm giao diện này nếu muốn nhận cảnh báo (bên không
    /// cài thì bỏ qua): giữ <see cref="IChatTurnSink"/> nguyên để không làm hỏng các bên cài đặt có sẵn. Mỗi lượt báo nhiều nhất một lần.
    /// </summary>
    public interface IUsageWarningSink
    {
        void ReportUsageWarning(UsageWarning warning);
    }

    /// <summary>
    /// Nơi nhận danh sách việc Claude đã làm trong lượt (đợt UX 2, đợt B, U11): mỗi lệnh của add-in Claude gọi là một bước. Bên nhận
    /// <see cref="IChatTurnSink"/> cài thêm giao diện này nếu muốn nhận (bên không cài thì bỏ qua). Chỉ lệnh của add-in (tên có tiền tố MCP của
    /// add-in) được báo; công cụ nội bộ của Claude Code (vd tìm lệnh) không phải một bước.
    /// </summary>
    public interface IToolStepSink
    {
        /// <summary>Claude bắt đầu một lệnh. <paramref name="id"/> khớp với <see cref="ReportToolFinished"/>; <paramref name="displayName"/> là tên tiếng Việt (nếu có) của lệnh.</summary>
        void ReportToolStarted(string id, string displayName);

        /// <summary>Lệnh có mã <paramref name="id"/> đã có kết quả; <paramref name="failed"/>: kết quả báo lỗi.</summary>
        void ReportToolFinished(string id, bool failed);
    }
}
