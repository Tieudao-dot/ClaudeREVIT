namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // ĐỢT NÂNG CẤP 2, BƯỚC M2 (xuất PDF, DWG, IFC, Excel; 09/12/2026). Số đề xuất ở mục 6 của docs/nang-cap-2/ke-hoach.md
    // (số 15–21), chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt" trong docs/ban-giao/m2.md). Đổi số thì đổi ở đây.
    // Số chung của đường lệnh xuất (hỏi khi quá 20 mục, 10 lệnh xuất mỗi lượt, 1 024 MB, 80 ký tự) ở ToolLimits.M0.cs.
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        /// <summary>Một lần <c>export_sheets</c> ra PDF tối đa chừng này sheet + view (số 15): giữ mỗi lần dưới khoảng 4 phút.</summary>
        public const int MaxExportSheetsPdf = 50;

        /// <summary>Một lần <c>export_sheets</c> ra DWG tối đa chừng này sheet + view (số 16): DWG chậm hơn PDF.</summary>
        public const int MaxExportSheetsDwg = 20;

        /// <summary>Một file Excel của <c>export_schedules</c> tối đa chừng này trang bảng (số 20).</summary>
        public const int MaxSchedulesPerWorkbook = 20;

        /// <summary>
        /// Mỗi bảng thống kê ghi tối đa chừng này dòng dữ liệu (số 21); dài hơn thì cắt và Claude báo. Đọc ô trên luồng chính, giữ
        /// Revit không đứng lâu.
        /// </summary>
        public const int MaxScheduleRows = 20000;
    }

    public static partial class ToolDefaults
    {
        /// <summary>In nhiều sheet ra PDF thì gộp một file, trừ khi khách nói "mỗi sheet một file" (số 17, Đ4).</summary>
        public const bool PdfCombine = true;

        /// <summary>DWG: mỗi sheet một file, không kèm file xref rời (số 18; <c>DWGExportOptions.MergedViews</c>).</summary>
        public const bool DwgMergedViews = true;

        /// <summary>Không nói phiên bản thì xuất IFC2x3 Coordination View 2.0 (số 19, Đ5). Giá trị <c>version</c> của <c>export_ifc</c>.</summary>
        public const string IfcVersion = "ifc2x3_cv2";
    }
}
