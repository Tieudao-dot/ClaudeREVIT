namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp N2 (dầm, mái, cầu thang): các con số khách gặp. Số đề xuất ở mục 6 của <c>docs/nang-cap/ke-hoach.md</c>,
    /// chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt" trong <c>docs/ban-giao/nc2.md</c>). Đổi số thì đổi ở đây.
    /// </summary>
    public static partial class ToolLimits
    {
        /// <summary>Số dầm tối đa một lần <c>create_beams</c> (số 6 của kế hoạch; bằng trần tường).</summary>
        public const int MaxBeams = 200;

        /// <summary>Độ dốc mái lớn nhất nhận được, tính bằng độ (số 8). Dốc hơn bị từ chối: chặn số vô lý.</summary>
        public const double MaxRoofSlopeDeg = 75;

        /// <summary>Đua mái (phần mái thò ra ngoài đường bao) lớn nhất, mm (số 9). Chặn nhập nhầm đơn vị.</summary>
        public const double MaxRoofOverhangMm = 3000;

        /// <summary>Bề rộng vế thang nhỏ nhất và lớn nhất nhận được, mm (số 11).</summary>
        public const double MinStairsWidthMm = 600;

        public const double MaxStairsWidthMm = 3000;
    }

    /// <summary>Đợt nâng cấp N2: giá trị mặc định khi khách không nói (số 7 của kế hoạch).</summary>
    public static partial class ToolDefaults
    {
        /// <summary>Không nói độ dốc thì mái bằng (không cạnh nào tạo dốc); kết quả lệnh ghi rõ.</summary>
        public const double RoofSlopeDeg = 0;

        /// <summary>Không nói đua mái thì mái không thò ra ngoài đường bao.</summary>
        public const double RoofOverhangMm = 0;
    }
}
