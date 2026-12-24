namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // VẼ SHOP, VIỆC A6 "ĐÁNH SỐ VÀ BẢNG VẬT TƯ" (24/12/2026). Số đề xuất, chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án
    // duyệt" trong docs/ban-giao/ve-shop-a6.md). Đổi số thì đổi ở đây.
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        /// <summary>Số cột tối đa được định dạng / cộng tổng của <c>create_takeoff_schedule</c> là số cột của bảng (<see cref="MaxScheduleFields"/>); số bộ lọc tối đa.</summary>
        public const int MaxScheduleFilters = 8;

        /// <summary>Số chữ số thập phân tối đa của một cột.</summary>
        public const int MaxScheduleDecimals = 6;

        /// <summary>Số view và bảng tối đa một lần <c>place_on_sheet</c>.</summary>
        public const int MaxSheetItems = 16;

        /// <summary>Số ô khung tên tối đa một lần <c>place_on_sheet</c>.</summary>
        public const int MaxSheetInfoItems = 40;

        /// <summary>Số ký tự tối đa của một ô khung tên.</summary>
        public const int MaxSheetInfoChars = 500;

        /// <summary>Số view (hoặc tờ) tối đa một lần <c>check_drawing_codes</c>.</summary>
        public const int MaxCheckViews = 100;

        /// <summary>Số mã / nhóm / id liệt kê tối đa trong kết quả đánh số và đối chiếu.</summary>
        public const int MaxListedCodes = 200;

        /// <summary>Số id liệt kê cho mỗi mã.</summary>
        public const int MaxListedIdsPerCode = 10;

        /// <summary>Dung sai lớn nhất khi gom phần tử giống nhau (mm).</summary>
        public const double MaxSameCodeToleranceMm = 1000;

        /// <summary>Lề và vùng chừa của tờ: số mm lớn nhất.</summary>
        public const double MaxSheetMarginMm = 2000;
    }

    public static partial class ToolDefaults
    {
        /// <summary>Gom "giống nhau": lệch chiều dài, cao, chu vi không quá chừng này thì cùng mã (mm).</summary>
        public const double SameCodeToleranceMm = 1;

        /// <summary>So hình khối: vị trí đỉnh luôn được lệch ít nhất chừng này (mm), kể cả khi dung sai đặt 0.</summary>
        public const double SameCodeShapeFloorMm = 0.1;

        /// <summary>Diện tích lệch không quá chừng này (m²) thì coi là bằng.</summary>
        public const double SameCodeAreaM2 = 0.01;

        /// <summary>Thể tích lệch không quá chừng này (m³) thì coi là bằng.</summary>
        public const double SameCodeVolumeM3 = 0.001;
    }
}
