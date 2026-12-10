namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M4 (tường kính, mái đùn, đường phân phòng): các con số khách gặp. Số đề xuất ở mục 6 của
    /// <c>docs/nang-cap-2/ke-hoach.md</c> (số 27–31), chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt" trong
    /// <c>docs/ban-giao/m4.md</c>). Đổi số thì đổi ở đây.
    /// </summary>
    public static partial class ToolLimits
    {
        /// <summary>Số tường kính tối đa một lần <c>create_curtain_walls</c> (số 27).</summary>
        public const int MaxCurtainWalls = 50;

        /// <summary>Khoảng chia lưới tường kính nhỏ nhất, mm (số 28). Nhỏ hơn bị từ chối: chặn nhập nhầm đơn vị.</summary>
        public const double MinCurtainSpacingMm = 300;

        /// <summary>Khoảng chia lưới tường kính lớn nhất, mm (số 28).</summary>
        public const double MaxCurtainSpacingMm = 12000;

        /// <summary>Số đường lưới tối đa trên một tường kính (đứng cộng ngang, số 29).</summary>
        public const int MaxCurtainGridLines = 200;

        /// <summary>Số điểm tối đa của biên dạng mái đùn (số 30).</summary>
        public const int MaxRoofProfilePoints = 50;

        /// <summary>Chiều dài đùn mái lớn nhất và giới hạn của <c>extrude_from_mm</c> / <c>extrude_to_mm</c>, mm (số 30).</summary>
        public const double MaxExtrusionMm = 300000;

        /// <summary>Số đường phân phòng tối đa một lần <c>create_room_separation_lines</c> (số 31; bằng trần tường).</summary>
        public const int MaxRoomSeparationLines = 200;
    }
}
