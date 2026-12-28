namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // ĐỢT LV1, LUỒNG L3 "NHÌN 3D" (11/12/2026): set_view_3d, get_view_image nhiều góc, create_views 3D đặt sẵn, inspect_element.
    // Số đề xuất, chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt" trong docs/ban-giao/lv1-l3.md). Đổi số thì đổi ở đây.
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        /// <summary>Số góc tối đa một lần <c>get_view_image</c> với <c>angles</c> (kế hoạch mặt 6: 4 góc một lệnh). Mỗi góc tính một ảnh trong <see cref="MaxImagesPerTurn"/>.</summary>
        public const int MaxAnglesPerImageCall = 4;

        /// <summary>Số tầng tối đa trong <c>section_box.levels</c> (hai tầng: từ tầng này tới tầng kia).</summary>
        public const int MaxSectionBoxLevels = 2;

        /// <summary>Số phần tử tối đa trong <c>section_box.element_ids</c> (hộp cắt bao các phần tử đó).</summary>
        public const int MaxSectionBoxElements = 200;

        /// <summary>Số nhóm phần tử tối đa ẩn / hiện lại một lần (có 14 nhóm).</summary>
        public const int MaxHiddenCategories = 14;

        /// <summary>Máy ảnh đặt cách tâm mô hình chừng này lần đường chéo hộp bao (view trục đo chỉ dùng hướng nhìn).</summary>
        public const double ViewEyeDistanceFactor = 1.5;

        /// <summary>Khoảng cách tối thiểu giữa mắt và đích của view phối cảnh (mm): gần hơn thì không có hướng nhìn rõ.</summary>
        public const double MinEyeTargetDistanceMm = 100;

        /// <summary>Số phần tử nối hình học tối đa liệt kê trong <c>inspect_element</c> (kèm tổng số nếu còn nhiều hơn).</summary>
        public const int MaxInspectJoined = 30;

        /// <summary>Số id tối đa liệt kê ở mỗi danh sách "cắt / bị cắt" của <c>inspect_element</c>.</summary>
        public const int MaxInspectCuts = 30;

        /// <summary>Số vật liệu tối đa liệt kê trong <c>inspect_element</c>.</summary>
        public const int MaxInspectMaterials = 10;
    }

    public static partial class ToolDefaults
    {
        /// <summary>Hộp cắt bao các phần tử (<c>section_box.element_ids</c>) nở ra mỗi phía chừng này (mm) để không cắt sát mép.</summary>
        public const double SectionBoxElementMarginMm = 300;
    }
}
