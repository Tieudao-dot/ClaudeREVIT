namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // ĐỢT NÂNG CẤP N1 (xoay, mirror, lỗ mở, phòng; 09/12/2026). Số đề xuất ở mục 6 của docs/nang-cap/ke-hoach.md, chờ chủ dự
    // án duyệt (bảng "Con số chờ chủ dự án duyệt" trong docs/ban-giao/nc1.md). Đổi số thì đổi ở đây.
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        /// <summary>Số phần tử tối đa một lần <c>rotate_elements</c> / <c>mirror_elements</c> (số 1 của kế hoạch; bằng trần xoá).</summary>
        public const int MaxTransformIds = 500;

        /// <summary>Số lỗ mở tối đa một lần <c>create_openings</c> (số 3 của kế hoạch).</summary>
        public const int MaxCutOpenings = 100;

        /// <summary>
        /// Cạnh nhỏ nhất (mm) của lỗ mở: bề rộng, chiều cao lỗ tường; hai cạnh khung bao của đường bao lỗ sàn / shaft (số 4 của kế
        /// hoạch). Chặn nhập nhầm đơn vị (vd gõ 2 thay cho 2000).
        /// </summary>
        public const double MinOpeningSizeMm = 50;

        /// <summary>Số phòng tối đa một lần <c>create_rooms</c> (số 5 của kế hoạch).</summary>
        public const int MaxRooms = 200;
    }

    public static partial class ToolDefaults
    {
        /// <summary>
        /// <c>rotate_elements</c> không nói tâm xoay thì xoay quanh tâm khung bao chung của các phần tử (số 2 của kế hoạch).
        /// Đặt false thì Claude buộc phải nói tâm (<c>center</c>).
        /// </summary>
        public const bool RotateAboutSelectionCenter = true;

        /// <summary>
        /// <c>mirror_elements</c> không nói <c>keep_original</c> thì giữ bản gốc và tạo bản đối xứng, như ô "Copy" Revit tích sẵn
        /// (số 44 của kế hoạch, điểm Đ5).
        /// </summary>
        public const bool MirrorKeepOriginal = true;
    }
}
