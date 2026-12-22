using AIchatREVIT.Json;

namespace AIchatREVIT.Agent
{
    /// <summary>Bước của việc Claude Code tự nén (tóm tắt) phần trò chuyện cũ khi ngữ cảnh gần đầy.</summary>
    public enum CompactionPhase
    {
        /// <summary><c>system/status</c> với <c>status: "compacting"</c>.</summary>
        Started,

        /// <summary><c>system/compact_boundary</c>, hoặc <c>system/status</c> với <c>compact_result: "success"</c>.</summary>
        Completed,

        /// <summary><c>system/status</c> hết "compacting" mà không báo thành công (vd <c>compact_result: "failed"</c>).</summary>
        Ended,
    }

    /// <summary>
    /// Đọc và báo việc Claude Code tự nén. Add-in KHÔNG tự tóm tắt: <c>claude -p</c> cùng <c>--resume</c> đã tự nén (tài liệu
    /// headless, context-window, agent-sdk/typescript, đọc 22/12/2026); ở đây chỉ hiện cho khách biết. Trường
    /// <c>compact_error</c> (chữ tiếng Anh) không đưa lên khung chat: lượt hỏng vì quá dài đã có câu riêng.
    /// </summary>
    public static class ClaudeCompaction
    {
        /// <summary>Sự kiện <c>system/status</c>; trạng thái không liên quan (vd đổi chế độ quyền) cho ra <see cref="CompactionPhase.Ended"/>.</summary>
        public static ActivityEvent ParseStatus(JsonValue root)
        {
            CompactionPhase phase = root["status"].AsString == "compacting" ? CompactionPhase.Started
                : root["compact_result"].AsString == "success" ? CompactionPhase.Completed
                : CompactionPhase.Ended;
            return new ActivityEvent { Compaction = phase };
        }

        public static ActivityEvent Boundary() => new ActivityEvent { Compaction = CompactionPhase.Completed };
    }

    /// <summary>Đẩy việc nén của một lượt lên khung chat: dòng trạng thái lúc đang nén, một dòng tin khi đã nén xong.</summary>
    internal sealed class CompactionReporter
    {
        private readonly IChatTurnSink _sink;
        private bool _compacting;
        private bool _noticeShown;

        public CompactionReporter(IChatTurnSink sink) => _sink = sink;

        /// <returns>true nếu dòng trạng thái vừa bị đổi (bên gọi cho báo lại "đang trả lời" ở đoạn chữ kế tiếp).</returns>
        public bool Report(CompactionPhase phase)
        {
            if (phase == CompactionPhase.Started)
            {
                _compacting = true;
                _sink.ReportStatus(AgentTexts.StatusCompacting);
                return true;
            }

            // Một lượt nén nhiều lần, hay một lần nén báo hai sự kiện: chỉ một dòng.
            if (phase == CompactionPhase.Completed && !_noticeShown)
            {
                _noticeShown = true;
                _sink.ReportNotice(AgentTexts.NoticeCompacted);
            }

            if (!_compacting)
            {
                return false;
            }

            _compacting = false;
            _sink.ReportStatus(AgentTexts.StatusWaiting);
            return true;
        }
    }
}
