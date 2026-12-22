using System;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Con số khách gặp của đợt UX 3, để ở một chỗ cho dễ đổi (chủ dự án chốt 22/12/2026, <c>docs/cai-thien/ke-hoach-ux3.md</c>).
    /// Cỡ ô bảng và độ mờ của nút nằm ở <c>Theming/RevitTheme.cs</c>.
    /// </summary>
    public static class Ux3Limits
    {
        /// <summary>Ý 1: bảng trong câu trả lời hiện tối đa ngần này hàng dữ liệu (không tính hàng tiêu đề) (chốt: 30).</summary>
        public const int TableMaxRows = 30;

        /// <summary>Ý 1: tối đa ngần này cột (chốt: 8).</summary>
        public const int TableMaxColumns = 8;

        /// <summary>Ý 2: chữ "Đã chép" hiện ngần này rồi trở lại (chốt: 2 giây).</summary>
        public static readonly TimeSpan CopiedFeedback = TimeSpan.FromSeconds(2);

        /// <summary>Ý 3: vùng thẻ ghim phía trên cao tối đa ngần này phần chiều cao khung chat, vượt thì cuộn (chốt: 40 %).</summary>
        public const double TopCardsMaxHeightRatio = 0.4;

        /// <summary>Ý 12: tin của khách dài hơn ngần này dòng thấy được (kể cả dòng tự xuống) thì gập (chốt: 12).</summary>
        public const int MessageCollapseLines = 12;

        /// <summary>Ý 5: nhịp đọc lại đồng hồ. Số kỹ thuật, khách không thấy (đồng hồ đổi mỗi giây).</summary>
        public static readonly TimeSpan ElapsedTick = TimeSpan.FromMilliseconds(250);
    }
}
