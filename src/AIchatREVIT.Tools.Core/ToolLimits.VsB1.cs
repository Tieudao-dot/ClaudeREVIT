namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop, việc B1 (danh sách tờ, sổ trình duyệt, tự kiểm): con số khách gặp. Đề xuất, chờ chủ dự án duyệt (bảng trong
    /// <c>docs/ban-giao/ve-shop-b1.md</c>).
    /// </summary>
    public static partial class ToolLimits
    {
        /// <summary>Số tờ tối đa trong danh sách tờ của một dự án.</summary>
        public const int MaxShopSheetRows = 200;

        /// <summary>Mẫu số tỷ lệ lớn nhất nhận vào danh sách (1:N).</summary>
        public const int MaxShopScale = 100000;

        /// <summary>Số tờ tối đa thêm, sửa hay bỏ trong một lần gọi (thẻ duyệt nêu đủ từng tờ).</summary>
        public const int MaxShopRowsPerCall = 60;

        /// <summary>Số lần trình tối đa trong sổ.</summary>
        public const int MaxShopSubmissions = 200;

        /// <summary>Số góp ý tối đa của một lần trình.</summary>
        public const int MaxShopComments = 500;

        /// <summary>Số góp ý tối đa thêm hay đổi trong một lần gọi.</summary>
        public const int MaxShopCommentsPerCall = 60;

        /// <summary>Số ô khung tên bắt buộc khai tối đa.</summary>
        public const int MaxShopTitleFields = 20;

        /// <summary>Số mục "số liệu còn thiếu" của một tờ, và số file đã xuất của một lần trình.</summary>
        public const int MaxShopMissing = 10;

        public const int MaxShopPage = 100000;

        public const int MaxShopFiles = 100;

        /// <summary>Độ dài tối đa của một ô chữ ngắn (tên, nội dung, ghi chú) và của lời một góp ý.</summary>
        public const int MaxShopTextChars = 200;

        public const int MaxShopCommentChars = 500;

        /// <summary>Số lỗi tối đa liệt kê trong một lần tự kiểm (còn lại chỉ đếm).</summary>
        public const int MaxShopFindings = 60;

        /// <summary>Số lần trình mới nhất và số góp ý chưa sửa liệt kê khi xem sổ.</summary>
        public const int MaxShopListedSubmissions = 10;

        public const int MaxShopListedComments = 60;

        /// <summary>Dung lượng tối đa của file dữ liệu shop của một dự án (byte). Đầy thì không ghi thêm, không tự xoá lịch sử.</summary>
        public const int MaxShopDataBytes = 2 * 1024 * 1024;
    }
}
