namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M0 (đường "lệnh xuất"): các con số khách gặp khi Claude xuất file (PDF, DWG, IFC, Excel). Số đề xuất ở
    /// mục 6 của <c>docs/nang-cap-2/ke-hoach.md</c>, chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt" trong
    /// <c>docs/ban-giao/m0.md</c>). Đổi số thì đổi ở đây.
    /// </summary>
    public static partial class ToolLimits
    {
        /// <summary>
        /// Một lần xuất NHIỀU HƠN số sheet / view / bảng này thì Revit hỏi khách trước (số 1 của kế hoạch đợt 2). Xuất IFC luôn hỏi
        /// (số 2), bất kể số này. Xuất lớn làm Revit đứng vài phút; 20 sheet vừa một bộ hồ sơ nhỏ.
        /// </summary>
        public const int ConfirmAboveExportItems = 20;

        /// <summary>Ổ chứa thư mục xuất còn ít hơn số MB này thì không xuất, Claude báo (số 3). Tránh đầy ổ hệ thống giữa chừng.</summary>
        public const long ExportMinFreeDiskMb = 1024;

        /// <summary>
        /// Tên file / thư mục do add-in đặt khi xuất (tên dự án, tên sheet đã làm sạch) dài hơn số ký tự này thì bị cắt (số 4).
        /// Đường dẫn Windows dài quá 260 ký tự hay lỗi.
        /// </summary>
        public const int MaxExportFileNameChars = 80;

        /// <summary>
        /// Trong một lượt chat (từ tin khách gửi tới khi Claude trả lời xong) Claude chạy tối đa số lệnh xuất này; lệnh xuất tiếp theo
        /// bị từ chối kèm lời giải thích (số 5). Chặn Claude lặp xuất đầy ổ.
        /// </summary>
        public const int MaxExportsPerTurn = 10;
    }
}
