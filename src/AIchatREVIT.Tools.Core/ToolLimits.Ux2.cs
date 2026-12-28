namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // ĐỢT UX 2, ĐỢT A (U3 nút "Cho tôi xem" trên thẻ xác nhận; 15/12/2026). Số do chủ dự án chốt ở mục 8 của
    // docs/cai-thien/de-xuat-ux.md. Đổi số thì đổi ở đây.
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        /// <summary>
        /// Nút "Cho tôi xem" trên thẻ xác nhận chọn và phóng tới tối đa chừng này phần tử một lần (chủ dự án chốt 500). Thẻ nhiều hơn thì chọn
        /// 500 phần tử đầu và nói rõ "500 trong N".
        /// </summary>
        public const int ShowElementsMax = 500;
    }
}
