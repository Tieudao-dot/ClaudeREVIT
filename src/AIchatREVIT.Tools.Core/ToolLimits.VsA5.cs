namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // VẼ SHOP, VIỆC A5 "BẢN VẼ 2D" (24/12/2026). Số đề xuất, chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt" trong
    // docs/ban-giao/ve-shop-a5.md). Đổi số thì đổi ở đây. Số "trên giấy" nhân tỷ lệ của view mới ra khoảng cách trong mô hình;
    // lệnh nhận tham số để ghi đè theo quy tắc dự án.
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        /// <summary>Độ dài chữ màu "#RRGGBB".</summary>
        public const int ColorTextLength = 7;

        /// <summary>Số view tối đa một lần <c>set_view_settings</c> / <c>manage_view_templates</c> (áp mẫu).</summary>
        public const int MaxViewSettings = 50;

        /// <summary>Số phần tử ẩn / hiện / đổi nét tối đa một lần <c>set_view_visibility</c>.</summary>
        public const int MaxVisibilityElements = 500;

        /// <summary>Số ghi chú chữ tối đa một lần <c>create_text_notes</c>.</summary>
        public const int MaxTextNotes = 100;

        /// <summary>Số ký tự tối đa của một ghi chú chữ.</summary>
        public const int MaxTextNoteChars = 1000;

        /// <summary>Số ký hiệu cao độ tối đa một lần <c>create_spot_elevations</c>.</summary>
        public const int MaxSpotElevations = 100;

        /// <summary>Số nét, vùng tô, chi tiết có sẵn tối đa (mỗi loại) một lần <c>create_detail_items</c>.</summary>
        public const int MaxDetailItems = 200;

        /// <summary>Số đỉnh tối đa của một vùng tô.</summary>
        public const int MaxRegionPoints = 100;

        /// <summary>Mẫu số tỷ lệ view nhỏ nhất và lớn nhất (1:1 đến 1:5000).</summary>
        public const int MaxViewScale = 5000;

        /// <summary>Độ lệch tối đa (mm) của hệ số nét: Revit cho độ dày nét 1–16.</summary>
        public const int MaxLineWeight = 16;
    }

    public static partial class ToolDefaults
    {
        /// <summary><c>auto_dimension_plan</c>: chuỗi trong cùng cách mép ngoài nhà chừng này (mm trên giấy).</summary>
        public const double DimensionFirstOffsetPaperMm = 10;

        /// <summary><c>auto_dimension_plan</c>: khoảng cách giữa hai chuỗi (mm trên giấy).</summary>
        public const double DimensionSpacingPaperMm = 8;

        /// <summary>Đoạn kích thước ngắn hơn chừng này (mm trên giấy) thì dời chữ sang so le để không chồng.</summary>
        public const double ShortSegmentPaperMm = 6;

        /// <summary>Khoảng dời chữ của đoạn ngắn (mm trên giấy).</summary>
        public const double ShortSegmentShiftPaperMm = 4;

        /// <summary>
        /// Chuỗi cửa và tường của một mặt chỉ tính tường song song nằm trong dải này (mm trong mô hình) tính từ tường ngoài cùng của mặt đó.
        /// </summary>
        public const double SideBandMm = 600;

        /// <summary>Chỗ một tag chiếm khi tránh chồng (mm trên giấy): rộng, cao.</summary>
        public const double TagPaperWidthMm = 12;
        public const double TagPaperHeightMm = 6;

        /// <summary>Tỷ lệ của mặt đứng khi không nói (mẫu số; 100 = 1:100).</summary>
        public const int ElevationScale = 100;

        /// <summary>Lề quanh các phần tử khi cắt vùng nhìn theo phần tử (mm trong mô hình).</summary>
        public const double CropMarginMm = 500;
    }
}
