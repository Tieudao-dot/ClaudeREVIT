namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // ĐỢT LV1, LUỒNG L2 "Thông minh" (11/12/2026): các con số khách gặp của create_room_layout, place_openings_by_room,
    // resolve_points, create_ceiling và phần nâng cấp place_door_window / list_rooms / create_rooms. Số đề xuất, chờ chủ dự án
    // duyệt (bảng "Con số chờ chủ dự án duyệt" trong docs/ban-giao/lv1-l2.md). Đổi số thì đổi ở đây.
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        /// <summary>Số phòng tối đa của một lệnh <c>create_room_layout</c> (kế hoạch mục 7: 60).</summary>
        public const int MaxLayoutRooms = 60;

        /// <summary>
        /// Dung sai gộp tường chung, mm (kế hoạch mục 7: 5 mm): hai mép / hai đầu cách nhau không quá số này coi là một. Cũng là sai số
        /// cho phép khi một khe giữa hai phòng "bằng một bề dày tường trong".
        /// </summary>
        public const double LayoutToleranceMm = 5;

        /// <summary>Cạnh phòng ngắn nhất nhận được, mm (chặn nhập nhầm đơn vị; phòng WC nhỏ nhất cỡ 800 mm).</summary>
        public const double MinRoomSideMm = 500;

        /// <summary>Trần: cao trần mặc định = cao tầng − số này (kế hoạch mục 7: 500 mm).</summary>
        public const double CeilingBelowStoreyMm = 500;

        /// <summary>Trần: cao trần mặc định không thấp hơn số này (kế hoạch mục 7: 2 600 mm).</summary>
        public const double MinDefaultCeilingHeightMm = 2600;

        /// <summary>Trần: cao trần khách khai (<c>height_mm</c>) không thấp hơn số này, mm (chặn nhập nhầm đơn vị).</summary>
        public const double MinCeilingHeightMm = 2000;

        /// <summary>Số trần tối đa một lệnh <c>create_ceiling</c> (mỗi phòng một trần).</summary>
        public const int MaxCeilings = 60;

        /// <summary>Số tham chiếu tối đa của một lệnh <c>resolve_points</c>.</summary>
        public const int MaxResolveRefs = 60;

        /// <summary>Số điểm tối đa của biên một phòng trong kết quả <c>list_rooms</c> (biên dài hơn thì bỏ bớt điểm thẳng hàng rồi cắt).</summary>
        public const int MaxRoomBoundaryPoints = 60;

        /// <summary>Số cửa tối đa một lệnh <c>place_openings_by_room</c>.</summary>
        public const int MaxRoomOpenings = 100;

        /// <summary>Cửa đặt giữa hai phòng: khoảng chừa hai bên mép đoạn tường chung (mm) để cửa không chạm tường vuông góc.</summary>
        public const double OpeningEdgeClearanceMm = 100;
    }
}
