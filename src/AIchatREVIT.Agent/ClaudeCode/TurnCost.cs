using System;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Tiền ước tính của RIÊNG một lượt (chủ dự án chốt 23/12/2026: "chỉ hiện khi chắc"). Theo tài liệu cost-tracking và
    /// CHANGELOG 2.1.277 của Claude Code (đọc 23/12/2026; chưa thử trên Claude Code thật): từ 2.1.277, <c>total_cost_usd</c> của
    /// lượt <c>--resume</c> là cộng dồn cả cuộc (lưu lúc Claude Code thoát bình thường); bản cũ hơn chỉ tính lượt đó. Chắc khi:
    /// lượt không <c>--resume</c>; hoặc (không <c>--fork-session</c>) Claude Code của lượt này cũ hơn 2.1.277; hoặc trừ được tổng
    /// nhớ từ đúng lượt liền trước của cùng phiên (xem <see cref="CostBaseline"/>). Còn lại: null.
    /// </summary>
    public static class TurnCost
    {
        /// <param name="total"><c>total_cost_usd</c> của tin kết quả.</param>
        /// <param name="resumed">Mã phiên đã đưa vào <c>--resume</c>; null: lượt mở phiên mới.</param>
        /// <param name="forked">Lượt có <c>--fork-session</c>.</param>
        /// <param name="version">Phiên bản Claude Code đang chạy lượt này (sự kiện mở đầu); null: không biết.</param>
        /// <param name="sessionId">Mã phiên của tin kết quả.</param>
        /// <param name="baseline">Tổng nhớ từ lượt liền trước; null: không có.</param>
        public static double? Own(double? total, string? resumed, bool forked, ClaudeVersion? version, string? sessionId, CostBaseline? baseline)
        {
            if (!IsAmount(total))
            {
                return null;
            }

            if (resumed == null)
            {
                return total;
            }

            if (forked || version == null)
            {
                return null;
            }

            if (version.Value.CompareTo(ClaudeCodeLimits.CumulativeCostVersion) < 0)
            {
                return total;
            }

            // Tổng nhớ phải của bản Claude Code có lưu tổng: bản cũ không lưu nên bản mới không cộng phần đó vào.
            if (baseline == null
                || baseline.Version.CompareTo(ClaudeCodeLimits.CumulativeCostVersion) < 0
                || !string.Equals(baseline.SessionId, resumed, StringComparison.Ordinal)
                || !string.Equals(sessionId, resumed, StringComparison.Ordinal))
            {
                return null;
            }

            double difference = total!.Value - baseline.Total;
            return IsAmount(difference) ? difference : (double?)null;
        }

        internal static bool IsAmount(double? value) =>
            value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value) && value.Value >= 0;
    }

    /// <summary>
    /// <c>total_cost_usd</c> của một lượt vừa xong sạch (có kết quả thành công, tự thoát mã 0, không bị tắt, không fork). Chỉ nhớ
    /// trong bộ nhớ, bỏ ngay khi lượt sau bắt đầu: mọi lượt hỏng / bị Dừng / bị tắt làm mất nó.
    /// </summary>
    public sealed class CostBaseline
    {
        public CostBaseline(string sessionId, double total, ClaudeVersion version)
        {
            SessionId = sessionId;
            Total = total;
            Version = version;
        }

        public string SessionId { get; }

        public double Total { get; }

        public ClaudeVersion Version { get; }
    }
}
