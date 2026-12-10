namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // ĐỢT NÂNG CẤP N3 (view, sheet, bảng thống kê; 09/12/2026). Số đề xuất, chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án
    // duyệt" trong docs/ban-giao/nc3.md; số 12–17 ở mục 6 của docs/nang-cap/ke-hoach.md). Đổi số thì đổi ở đây.
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        /// <summary>Số view tối đa một lần <c>create_views</c> (kế hoạch số 12): đủ một bộ mặt bằng các tầng.</summary>
        public const int MaxViews = 20;

        /// <summary>Số sheet tối đa một lần <c>create_sheets</c> (kế hoạch số 15).</summary>
        public const int MaxSheets = 20;

        /// <summary>Số view tối đa đặt lên một sheet (kế hoạch số 16): khổ A1 đặt nhiều hơn thì khó đọc.</summary>
        public const int MaxViewsPerSheet = 8;

        /// <summary>Số cột tối đa của một bảng thống kê (kế hoạch số 17).</summary>
        public const int MaxScheduleFields = 30;

        /// <summary>
        /// Số dòng mặc định và tối đa một lần <c>list_views</c> trả về (số mới của N3, như <see cref="DefaultListElements"/> /
        /// <see cref="MaxListElements"/>). Còn nhiều hơn thì kết quả báo còn bao nhiêu và gợi ý đọc trang sau (<c>offset</c>).
        /// </summary>
        public const int DefaultListViews = 100;
        public const int MaxListViews = 200;

        /// <summary>Chiều sâu nhìn lớn nhất của mặt cắt (mm), số mới của N3: 100 m, chặn nhập nhầm đơn vị.</summary>
        public const double MaxSectionDepthMm = 100000;
    }

    public static partial class ToolDefaults
    {
        /// <summary>Mặt cắt không nói chiều sâu nhìn thì nhìn xa chừng này (mm, kế hoạch số 13).</summary>
        public const double SectionDepthMm = 5000;

        /// <summary>
        /// Mặt cắt không nói tầng dưới / tầng trên / chiều cao thì lấy từ tầng thấp nhất trừ khoảng này tới tầng cao nhất cộng
        /// khoảng này (mm, kế hoạch số 14), để thấy đủ móng và mái. View 3D cắt theo một tầng dùng khoảng này làm lề mặt bằng
        /// quanh mô hình.
        /// </summary>
        public const double SectionMarginMm = 1000;

        /// <summary>Khoảng hở giữa hai view cạnh nhau trên sheet (mm trên giấy), số mới của N3.</summary>
        public const double SheetViewGapMm = 10;

        /// <summary>Lề trong khung tên: view không đặt sát mép khung (mm trên giấy), số mới của N3.</summary>
        public const double SheetMarginMm = 20;

        /// <summary>
        /// Sheet không có khung tên thì xếp view trong khổ này (mm trên giấy; A1 nằm ngang 841 × 594), số mới của N3.
        /// </summary>
        public const double SheetWidthMm = 841;
        public const double SheetHeightMm = 594;
    }
}
