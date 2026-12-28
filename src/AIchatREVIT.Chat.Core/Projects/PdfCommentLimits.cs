namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Đọc góp ý trên PDF (vẽ shop A9): mọi con số, để MỘT chỗ (bảng chờ chủ dự án duyệt ở <c>docs/ban-giao/ve-shop-a9.md</c>).
    /// File này được biên dịch kèm cả vào chương trình phụ (<c>src/AIchatREVIT.PdfReader</c>), nên không tham chiếu gì khác của add-in.
    /// </summary>
    internal static class PdfCommentLimits
    {
        /// <summary>Số ghi chú, đánh dấu lấy ra của một file; còn nữa thì báo "chưa đọc hết góp ý".</summary>
        internal const int MaxMarkups = 1000;

        /// <summary>Tổng ký tự của góp ý một file.</summary>
        internal const int MaxTotalChars = 200000;

        /// <summary>Độ dài lời một góp ý.</summary>
        internal const int MaxTextChars = 2000;

        /// <summary>Chữ bị đánh dấu (tô, gạch).</summary>
        internal const int MaxQuotedChars = 500;

        /// <summary>Chữ trên bản vẽ gần chỗ đánh dấu.</summary>
        internal const int MaxNearbyChars = 200;

        internal const int MaxNearbyWords = 12;

        internal const int MaxNameChars = 100;

        // ---------------- số kỹ thuật ----------------

        /// <summary>Số mục /Annots xét tối đa của cả file (kể cả liên kết, ô biểu mẫu).</summary>
        internal const int MaxExamined = 50000;

        /// <summary>Tổng thời gian dành cho ghi chú; quá thì thôi, chữ của trang vẫn đủ.</summary>
        internal const int TimeBudgetMilliseconds = 20000;

        /// <summary>Số khung tô / gạch xét mỗi ghi chú.</summary>
        internal const int MaxQuads = 100;
    }
}
