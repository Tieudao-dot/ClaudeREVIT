namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // ĐỢT NÂNG CẤP N5 (kiểm lỗi mô hình; 09/12/2026). Số đề xuất ở mục 6 của docs/nang-cap/ke-hoach.md (số 22, 23, 24), chờ
    // chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt" trong docs/ban-giao/nc5.md). Đổi số thì đổi ở đây.
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        /// <summary>
        /// <c>check_model</c>, kiểm tường hở: đầu tường không nối với tường nào mà cách một tường khác cùng tầng lớn hơn
        /// <see cref="PointToleranceMm"/> và không quá số này (mm, tính cả biên) thì báo "tường hở" (số 22 của kế hoạch). Xa hơn
        /// thường là cố ý (lối đi), nên không báo.
        /// </summary>
        public const double WallGapMaxMm = 100;

        /// <summary>
        /// <c>check_model</c>, kiểm phần tử trùng: hai phần tử cùng nhóm, cùng loại, cùng tầng mà vị trí (điểm đặt, hoặc hai đầu
        /// đường định vị) cách nhau dưới số này (mm) thì coi là trùng (số 23 của kế hoạch; bằng sai số điểm đang dùng).
        /// </summary>
        public const double DuplicateToleranceMm = 1;

        /// <summary>
        /// <c>check_model</c>: mỗi loại lỗi liệt kê tối đa bấy nhiêu dòng (mặc định và trần của tham số <c>limit</c>); kết quả
        /// vẫn báo tổng số lỗi mỗi loại, kể cả phần bị cắt (số 24 của kế hoạch).
        /// </summary>
        public const int MaxFindingsPerCheck = 100;
    }
}
