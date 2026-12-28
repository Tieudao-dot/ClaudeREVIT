namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // VẼ SHOP, VIỆC A8 "BỘ BẢN VẼ VÀ LẦN SỬA" (24/12/2026). Số đề xuất, chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt"
    // trong docs/ban-giao/ve-shop-a8.md). Đổi số thì đổi ở đây. Trần số tờ mỗi lần xuất dùng chung với export_sheets (ToolLimits.M2.cs).
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        /// <summary>Số tờ tối đa một lần <c>create_revisions</c> được gắn lần sửa.</summary>
        public const int MaxRevisionSheets = 100;

        /// <summary>Số mây sửa đổi tối đa một lần <c>create_revisions</c>.</summary>
        public const int MaxRevisionClouds = 20;

        /// <summary>Số đỉnh tối đa của một mây theo điểm.</summary>
        public const int MaxCloudPoints = 50;

        /// <summary>Số ký tự tối đa của mô tả lần sửa và ghi chú mây.</summary>
        public const int MaxRevisionTextChars = 250;

        /// <summary>Màu layer DWG theo bảng màu AutoCAD (ACI) lớn nhất.</summary>
        public const int MaxAciColor = 255;

        /// <summary>Số dòng ánh xạ layer tối đa một lần xuất DWG.</summary>
        public const int MaxShopLayers = 40;

        /// <summary><c>list_revisions</c> trả tối đa chừng này lần sửa (mới nhất trước) và chừng này số tờ cho mỗi lần sửa.</summary>
        public const int MaxListedRevisions = 100;

        /// <summary>Kết quả <c>export_shop_set</c> nêu tối đa chừng này tờ của dự án nằm ngoài danh sách (kèm tổng số).</summary>
        public const int MaxNotListedSheets = 20;
    }

    public static partial class ToolDefaults
    {
        /// <summary>Mây quanh phần tử cách phần tử chừng này (mm trên giấy).</summary>
        public const double CloudMarginPaperMm = 5;

        /// <summary>Tên file mỗi tờ khi <c>export_shop_set</c> không nói (số tờ, tên, lần sửa).</summary>
        public const string ShopFileName = "{number} - {name} - {rev}";
    }
}
