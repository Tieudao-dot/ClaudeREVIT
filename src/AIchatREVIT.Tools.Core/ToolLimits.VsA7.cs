using System;

namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // ĐỢT VẼ SHOP, VIỆC A7 "DÒ VA CHẠM": check_3d. Số đề xuất, chờ chủ dự án duyệt (bảng "Con số / câu chữ chờ chủ dự án
    // duyệt" trong docs/ban-giao/ve-shop-a7.md). Đổi số thì đổi ở đây.
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        /// <summary>Bề sâu giao (mm) từ đó trở xuống coi là chạm mặt, không phải va chạm (mặc định khi không nói <c>tolerance_mm</c>).</summary>
        public const double ClashToleranceMm = 5;

        /// <summary>Dung sai chạm mặt lớn nhất được xin (mm).</summary>
        public const double ClashMaxToleranceMm = 100;

        /// <summary>Khoảng hở tối thiểu lớn nhất được xin (<c>clearance_mm</c>).</summary>
        public const double ClashMaxClearanceMm = 2000;

        /// <summary>Số phần tử tối đa mỗi nhóm (đếm sau khi lọc); quá thì báo lỗi đòi lọc theo tầng / hộp.</summary>
        public const int ClashMaxElementsPerGroup = 5000;

        /// <summary>Số cặp hộp bao giao nhau tối đa; quá thì báo lỗi đòi thu hẹp.</summary>
        public const int ClashMaxCandidatePairs = 200000;

        /// <summary>Số cặp soát tối đa trong một lần gọi; còn lại đọc tiếp bằng <c>continue_from</c>.</summary>
        public const int ClashMaxPairsPerCall = 20000;

        /// <summary>Hạn soát một lần gọi (kể cả đọc phần tử), dưới hạn chờ chung của lệnh; hết thì trả phần đã soát.</summary>
        public static readonly TimeSpan ClashTimeBudget = TimeSpan.FromSeconds(90);

        /// <summary>
        /// Thời gian soát cặp tối thiểu mỗi lần gọi, kể cả khi đọc phần tử đã dùng hết <see cref="ClashTimeBudget"/> (nếu không
        /// <c>continue_from</c> không bao giờ tiến được).
        /// </summary>
        public static readonly TimeSpan ClashMinPairTime = TimeSpan.FromSeconds(20);

        /// <summary>Số va chạm trả về mỗi trang khi không nói <c>limit</c>.</summary>
        public const int ClashDefaultPageSize = 30;

        /// <summary>Số va chạm tối đa một trang (giữ kết quả dưới <see cref="MaxResultChars"/>).</summary>
        public const int ClashMaxPageSize = 100;

        /// <summary>Số nhóm loại tối đa mỗi bên.</summary>
        public const int ClashMaxCategories = 12;

        /// <summary>Số id tối đa mỗi bên.</summary>
        public const int ClashMaxIds = 500;

        /// <summary>Số phần tử / cặp "không soát được" liệt kê tối đa (luôn kèm tổng số).</summary>
        public const int ClashMaxNotCheckedListed = 20;

        /// <summary>Số tam giác tối đa một phần tử khi đo khoảng hở; quá thì cặp đó "không soát được".</summary>
        public const int ClashMaxMeshTriangles = 4000;

        /// <summary>Số ký tự tối đa một tên phần tử trong kết quả.</summary>
        public const int ClashMaxShownName = 60;
    }
}
