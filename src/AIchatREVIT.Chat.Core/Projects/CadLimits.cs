using System;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Đọc DWG, DXF trong thư mục dự án: mọi con số, để MỘT chỗ (bảng chờ chủ dự án duyệt ở <c>docs/ban-giao/ve-shop-a3.md</c>).
    /// File này được biên dịch kèm cả vào chương trình phụ (<c>src/AIchatREVIT.CadReader</c>), nên không tham chiếu gì khác của add-in.
    /// </summary>
    internal static class CadLimits
    {
        // ---------------- khách gặp ----------------

        /// <summary>Dung lượng một file DWG hay DXF.</summary>
        internal const long MaxBytes = 30L * 1024 * 1024;

        /// <summary>Thời gian chờ đọc một file.</summary>
        internal static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(60);

        /// <summary>Số mục mỗi phần của bản tóm tắt. Còn nữa thì bản tóm tắt ghi "còn N".</summary>
        internal const int MaxLayers = 200;

        internal const int MaxStyles = 40;

        internal const int MaxTexts = 300;

        internal const int MaxTextsPerLayer = 30;

        internal const int MaxTextChars = 160;

        internal const int MaxNameChars = 80;

        internal const int MaxBlocks = 80;

        internal const int MaxTitleBlocks = 8;

        internal const int MaxInsertsPerTitleBlock = 3;

        internal const int MaxAttributesPerInsert = 40;

        internal const int MaxLayouts = 60;

        internal const int MaxViewports = 8;

        internal const int MaxDimensionValues = 20;

        internal const int MaxDimensionOverrides = 60;

        internal const int MaxExternalFiles = 40;

        internal const int MaxUnknownClasses = 20;

        // ---------------- số kỹ thuật, khách không thấy ----------------

        /// <summary>Số đối tượng tối đa chương trình phụ đi qua.</summary>
        internal const int MaxEntities = 2000000;

        /// <summary>Chương trình phụ tự tắt sau ngần này, phòng khi add-in mất trước khi kịp tắt nó.</summary>
        internal const int HelperSelfExitMilliseconds = 75000;

        /// <summary>Trần bộ nhớ của chương trình đọc DWG.</summary>
        internal const long HelperMemoryBytes = 1024L * 1024 * 1024;

        /// <summary>Trần đầu ra của chương trình đọc DWG.</summary>
        internal const int MaxOutputBytes = 8 * 1024 * 1024;
    }
}
