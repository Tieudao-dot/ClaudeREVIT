namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // ĐỢT NÂNG CẤP N6 (Claude xem ảnh view, đọc đường nét CAD; 09/12/2026). Số đề xuất, chờ chủ dự án duyệt (bảng "Con số chờ
    // chủ dự án duyệt" trong docs/ban-giao/nc6.md; số 25–31 ở mục 6 của docs/nang-cap/ke-hoach.md). Đổi số thì đổi ở đây.
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        /// <summary>
        /// Cạnh dài ảnh view gửi Claude khi Claude không xin cỡ khác (kế hoạch số 25), điểm ảnh: đủ đọc một mặt bằng, khoảng
        /// 1 400 token mỗi ảnh.
        /// </summary>
        public const int ViewImageDefaultPx = 1024;

        /// <summary>Cạnh dài lớn nhất Claude được xin (kế hoạch số 26): ảnh to hơn cũng bị thu nhỏ khi tới Claude.</summary>
        public const int ViewImageMaxPx = 1568;

        /// <summary>Cạnh dài nhỏ nhất (số mới N6): nhỏ hơn thì nét và chữ của bản vẽ không đọc được.</summary>
        public const int ViewImageMinPx = 256;

        /// <summary>
        /// Cỡ file PNG lớn nhất gửi Claude (số mới N6, byte): mã base64 của ảnh (dài hơn 4/3) không quá khoảng 5 MB, giới hạn
        /// ảnh của Claude. View quá nhiều chi tiết thì lệnh báo lỗi và gợi ý xin ảnh nhỏ hơn.
        /// </summary>
        public const int ViewImageMaxBytes = 3750000;

        /// <summary>Số ảnh view tối đa trong một lượt chat (kế hoạch số 28): hạn chế tốn hạn mức.</summary>
        public const int MaxImagesPerTurn = 5;

        /// <summary>
        /// Số nét CAD tối đa một lần <c>read_cad_lines</c> (kế hoạch số 30), cũng là số mặc định; xin thêm bằng <c>offset</c>.
        /// Giữ kết quả dưới <see cref="MaxResultChars"/>.
        /// </summary>
        public const int MaxCadSegments = 500;

        /// <summary>Số lớp CAD tối đa được liệt kê một lần, cũng là số tên lớp tối đa trong bộ lọc <c>layers</c> (kế hoạch số 31).</summary>
        public const int MaxCadLayersListed = 200;

        /// <summary>
        /// Số nét tối đa đọc từ một file CAD (số mới N6): file lớn hơn chỉ đọc chừng này nét đầu, kết quả báo rõ. Giữ bộ nhớ của
        /// Revit và thời gian đọc trong mức chịu được.
        /// </summary>
        public const int MaxCadCurvesRead = 100000;

        /// <summary>
        /// Thư mục chụp ảnh sót lại (Revit sập giữa lúc chụp) chỉ bị dọn khi cũ hơn chừng này phút (số kỹ thuật, bước test N6; khách
        /// không thấy): hai Revit trên cùng máy dùng chung thư mục tạm, thư mục mới hơn có thể là lần chụp đang chạy của Revit kia.
        /// </summary>
        public const int ViewImageLeftoverMinutes = 10;
    }
}
