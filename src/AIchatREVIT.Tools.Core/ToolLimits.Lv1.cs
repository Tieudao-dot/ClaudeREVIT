namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // ĐỢT LV1, BƯỚC 0 (nâng cấp lệnh vẽ, 11/12/2026): bộ tham số Z dùng chung (các trần chữ tools/list là số trong test: ToolListBudget). Số đề xuất,
    // chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt" trong docs/ban-giao/lv1-0.md). Đổi số thì đổi ở đây.
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        // ----- Bộ tham số Z dùng chung (ZParameters) -----

        /// <summary>Lệch mặc định của chân so với tầng gốc (mm).</summary>
        public const double DefaultBaseOffsetMm = 0;

        /// <summary>Lệch mặc định của đỉnh so với tầng đỉnh (mm).</summary>
        public const double DefaultTopOffsetMm = 0;
    }
}
