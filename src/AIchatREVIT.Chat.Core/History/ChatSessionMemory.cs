using System;
using AIchatREVIT.Agent;

namespace AIchatREVIT.Chat.History
{
    /// <summary>
    /// Lớp "Claude nhớ ngữ cảnh" của lịch sử trò chuyện: đọc mã phiên Claude Code đang dùng và đặt lại mã phiên khi đổi / mở lại
    /// file dự án. Khung chat gọi bên trả lời qua lớp chặn (<c>GuardedChatBackend</c>), nên lịch sử nói chuyện thẳng với
    /// <see cref="ClaudeCodeBackend"/> qua giao diện này.
    /// </summary>
    public interface IChatSessionMemory
    {
        /// <summary>Mã phiên đang dùng (null: lượt sau mở phiên Claude mới).</summary>
        string? CurrentSessionId { get; }

        /// <summary>Mã "nối lại được": đổi khi bản add-in hay quy tắc gửi Claude đổi.</summary>
        string ResumeCode { get; }

        /// <summary>Đặt mã phiên cho lượt sau (null: phiên mới).</summary>
        void Restore(string? sessionId);
    }

    /// <summary>Bản dùng <see cref="ClaudeCodeBackend"/> (add-in và test nghiệm thu).</summary>
    public sealed class ClaudeSessionMemory : IChatSessionMemory
    {
        private readonly ClaudeCodeBackend _backend;

        public ClaudeSessionMemory(ClaudeCodeBackend backend)
        {
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        }

        public string? CurrentSessionId => _backend.CurrentSessionId;

        public string ResumeCode => _backend.ResumeCode;

        public void Restore(string? sessionId) => _backend.RestoreConversation(sessionId);
    }
}
