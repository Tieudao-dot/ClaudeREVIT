namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // ĐỢT CẢI THIỆN UX, NHÓM D (tiến độ và nút Dừng cho lệnh dài; 10/12/2026). Số đề xuất, chờ chủ dự án duyệt (bảng "Con số chờ
    // chủ dự án duyệt" trong docs/ban-giao/ux-tien-do.md). Đổi số thì đổi ở đây.
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        /// <summary>
        /// Lệnh ghi hàng loạt có từ chừng này phần tử trở lên thì khung chat hiện "Đang làm 12/40" và nút Dừng (đề xuất 10). Dưới
        /// ngưỡng lệnh xong gần như tức thì nên không hiện gì; nút Dừng của lượt chat vẫn dừng được lệnh ở điểm an toàn kế tiếp.
        /// </summary>
        public const int ProgressMinElements = 10;
    }
}
