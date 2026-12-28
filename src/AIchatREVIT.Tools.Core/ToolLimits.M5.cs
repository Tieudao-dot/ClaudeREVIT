namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M5 (đặt family gắn chủ, thư viện family): các con số khách gặp. Số đề xuất ở mục 6 của
    /// <c>docs/nang-cap-2/ke-hoach.md</c> (số 32–35) và hai số mới của M5, chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt"
    /// trong <c>docs/ban-giao/m5.md</c>). Đổi số thì đổi ở đây.
    /// </summary>
    public static partial class ToolLimits
    {
        /// <summary>Số family gắn chủ tối đa mỗi lần đặt (số 32). Quá 50 vẫn hỏi lại như mọi lệnh ghi.</summary>
        public const int MaxHostedInstances = 200;

        /// <summary>Số family tối đa một trang kết quả tìm trong thư viện (số 33).</summary>
        public const int MaxLibraryResults = 50;

        /// <summary>Số tầng thư mục con tối đa khi quét một thư viện (số 33); sâu hơn thì không quét.</summary>
        public const int MaxLibrarySearchDepth = 8;

        /// <summary>Số file tối đa xem qua trong một lần tìm (số 33); quá thì dừng và báo "chưa tìm hết".</summary>
        public const int MaxLibraryFilesScanned = 50000;

        /// <summary>File family lớn hơn chừng này MB thì không nạp (số 34).</summary>
        public const int MaxFamilyFileMb = 50;

        /// <summary>Số lần nạp family tối đa trong một lượt chat (số 35).</summary>
        public const int MaxFamilyLoadsPerTurn = 10;

        /// <summary>Số mới của M5: số loại (type) tối đa nêu tên trong một lần nạp (<c>types</c> của <c>load_family</c>).</summary>
        public const int MaxFamilyTypesPerLoad = 20;

        /// <summary>
        /// Số mới của M5: độ dài tối đa của đường dẫn tương đối trong thư viện mà Claude gửi lại (<c>path</c> của
        /// <c>load_family</c>); bằng giới hạn đường dẫn cũ của Windows.
        /// </summary>
        public const int MaxLibraryPathChars = 260;

        /// <summary>Số kỹ thuật (khách không thấy): số kết quả tìm add-in nhớ trong phiên để <c>load_family</c> kiểm lại.</summary>
        public const int MaxRememberedLibraryResults = 2000;
    }
}
