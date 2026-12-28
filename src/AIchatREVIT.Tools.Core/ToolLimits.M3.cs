namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M3 (cầu thang xoắn, cầu thang theo nét): các con số khách gặp. Số đề xuất ở mục 6 của
    /// <c>docs/nang-cap-2/ke-hoach.md</c> (số 23–26) và ba số mới của M3, chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt"
    /// trong <c>docs/ban-giao/m3.md</c>). Đổi số thì đổi ở đây.
    /// <para>
    /// Số 22 của kế hoạch (<c>MaxSpiralStairs</c> = 5 thang xoắn mỗi lần) KHÔNG dùng: mỗi lệnh chỉ dựng một cầu thang (một
    /// <c>StairsEditScope</c>, một bước Ctrl+Z; gộp nhiều thang cần <c>TransactionGroup</c>, test của N2 cấm). Claude gọi lệnh
    /// nhiều lần. Ghi ở "Quyết định tự chọn" của bàn giao M3.
    /// </para>
    /// </summary>
    public static partial class ToolLimits
    {
        /// <summary>Bán kính đường đi giữa vế của thang xoắn nhỏ nhất, mm (số 23). Nhỏ hơn bị từ chối.</summary>
        public const double MinSpiralRadiusMm = 500;

        /// <summary>Bán kính đường đi giữa vế của thang xoắn lớn nhất, mm (số 23). Lớn hơn bị từ chối (chặn nhập nhầm đơn vị).</summary>
        public const double MaxSpiralRadiusMm = 10000;

        /// <summary>
        /// Góc quay lớn nhất của thang xoắn, độ (số 24). Quá một vòng thì thang chồng lên chính nó: từ chối, gợi ý tăng bán kính.
        /// </summary>
        public const double MaxSpiralAngleDeg = 360;

        /// <summary>Số vế tối đa của một cầu thang theo nét (số 26). Đủ chữ L (2), chữ U (2–3), thang cong.</summary>
        public const int MaxSketchedRuns = 4;

        /// <summary>Số điểm tối đa của đường đi một vế (số 26).</summary>
        public const int MaxStairsPathPoints = 50;

        /// <summary>
        /// Số mới của M3: trong một vế, đường đi chỉ được gấp khúc tối đa chừng này độ ở mỗi điểm (đường đi phải trơn; chỗ gấp
        /// thật sự thì tách thành hai vế, add-in đặt chiếu nghỉ giữa). Cho phép sai lệch nhỏ khi Claude làm tròn điểm giữa cung.
        /// </summary>
        public const double MaxRunBendDeg = 3;

        /// <summary>
        /// Số mới của M3: vế sau bắt đầu đúng điểm cuối vế trước (chiếu nghỉ góc, thang chữ L) thì hai vế chỉ được lệch nhau tối đa
        /// chừng này độ. Quay ngược hơn thế thì hai vế chồng nhau: Claude phải đặt vế sau bên cạnh (thang chữ U).
        /// </summary>
        public const double MaxCornerTurnDeg = 90;

        /// <summary>
        /// Số mới của M3: vế sau bắt đầu ở điểm khác (chiếu nghỉ bên cạnh, thang chữ U) thì điểm đầu vế sau cách điểm cuối vế trước
        /// tối đa chừng này lần bề rộng vế. Xa hơn thì chiếu nghỉ quá lớn: từ chối.
        /// </summary>
        public const double MaxLandingGapWidths = 2;
    }

    /// <summary>Đợt nâng cấp 2, bước M3: giá trị mặc định khi khách không nói (số 25 của kế hoạch).</summary>
    public static partial class ToolDefaults
    {
        /// <summary>Không nói chiều thì thang xoắn đi lên ngược chiều kim đồng hồ (nhìn từ trên xuống); kết quả lệnh ghi rõ.</summary>
        public const bool SpiralClockwise = false;
    }
}
