namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // ĐỢT NÂNG CẤP N4 (kích thước, tag; 09/12/2026). Số đề xuất, chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt" trong
    // docs/ban-giao/nc4.md; số 18–21 ở mục 6 của docs/nang-cap/ke-hoach.md). Đổi số thì đổi ở đây.
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        /// <summary>Số đường kích thước tối đa một lần <c>create_dimensions</c> (kế hoạch số 18): đủ một mặt bằng.</summary>
        public const int MaxDimensions = 50;

        /// <summary>
        /// Số trục (hoặc tường) tối đa trong một đường kích thước nối tiếp (số mới của N4): lưới trục công trình lớn vẫn dưới số này.
        /// </summary>
        public const int MaxDimensionReferences = 50;

        /// <summary>Số tag tối đa một lần <c>tag_elements</c> (kế hoạch số 20); quá 50 thì cổng an toàn vẫn hỏi như mọi lệnh ghi.</summary>
        public const int MaxTags = 500;

        /// <summary>
        /// Độ nghiêng lớn nhất (độ) giữa các trục / tường vẫn coi là song song khi ghi kích thước (số mới của N4). Lệch hơn thì lệnh
        /// từ chối thay vì để Revit đo một khoảng cách xiên.
        /// </summary>
        public const double DimensionParallelToleranceDeg = 0.1;
    }

    public static partial class ToolDefaults
    {
        /// <summary>
        /// Kích thước trục đặt cách đầu trục chừng này, đo vào phía trong (mm, kế hoạch số 19): nằm ngoài nhà, trong phần trục dư
        /// <see cref="GridOverhangMm"/> mà lệnh vẽ lưới trục đang để.
        /// </summary>
        public const double GridDimensionOffsetMm = 800;

        /// <summary>Tag không có đường dẫn (leader) khi Claude không nói (kế hoạch số 21): bản vẽ gọn.</summary>
        public const bool TagLeader = false;
    }
}
