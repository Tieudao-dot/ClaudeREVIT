using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// CHỖ ĐĂNG KÝ DUY NHẤT các gói lệnh đi cùng add-in (việc B2). Lõi không biết gì về gói cụ thể: thêm gói thì thêm một mục ở
    /// <see cref="Default"/>. Lệnh mới của vẽ shop (A5, A7, A8, B1) thêm nhóm vào <see cref="Shop"/>, đúng chỗ giữ của việc mình.
    /// Cách làm ở <c>docs/ve-shop/goi-lenh.md</c>.
    /// </summary>
    public static class ToolPacks
    {
        public const string ShopCode = "shop";

        /// <summary>Gói vẽ shop: chỉ hiện khi file đang mở thuộc một dự án của add-in (nơi có quy tắc và số liệu của công trình).</summary>
        public static readonly ToolPack Shop = new ToolPack(
            ShopCode,
            "Vẽ shop",
            new IToolGroup[]
            {
                // a5: view và ghi chú (nhóm tên "shop-a5-…") thêm ngay dưới dòng này.
                ShopViewTools.Group,
                ShopAnnotateTools.Group,
                ShopDimensionTools.Group,

                // a6: đánh số, bảng vật tư, đặt lên tờ (nhóm tên "shop-a6-…") thêm ngay dưới dòng này.
                ShopNumberingTools.Group,
                ShopScheduleTools.Group,
                ShopSheetTools.Group,

                // a7: dò va chạm (nhóm tên "shop-a7-…") thêm ngay dưới dòng này.
                ClashTools.Group,

                // a8: lần sửa, xuất (nhóm tên "shop-a8-…") thêm ngay dưới dòng này.
                ShopRevisionTools.Group,
                ExportShopSetTools.Group,

                // b1: danh sách tờ, sổ trình duyệt, tự kiểm (nhóm tên "shop-b1-…") thêm ngay dưới dòng này.
                ShopRegisterTools.Group,
                ExportShopRegisterTools.Group,
                ShopCheckTools.Group,
            },
            context => context.FileBelongsToProject,
            guidance: "Shop-drawing commands follow the project rules: read them first and never invent a dimension, scale or numbering standard that is not there.",
            steps: new PackStep[]
            {
                // Lệnh của gói dùng được trong run_steps: PackStep.Create("create_…", "tên loại") hoặc PackStep.Edit("…").
                PackStep.Create(ShopAnnotateTools.CreateTextNotes, "ghi chú"),
                PackStep.Create(ShopAnnotateTools.CreateSpotElevations, "cao độ"),
                PackStep.Create(ShopAnnotateTools.CreateDetailItems, "nét chi tiết"),
                PackStep.Create(ShopDimensionTools.AutoDimensionPlan, "kích thước"),
                PackStep.Edit(ShopViewTools.SetViewSettings),
                PackStep.Edit(ShopViewTools.SetViewVisibility),
                PackStep.Edit(ShopNumberingTools.NumberByRule),
                PackStep.Create(ShopScheduleTools.CreateTakeoffSchedule, "bảng khối lượng"),
                PackStep.Edit(ShopSheetTools.PlaceOnSheet),
            },
            skills: new[] { "ve-shop" });

        public static readonly ToolPackRegistry Default = new ToolPackRegistry(Shop);

        /// <summary>
        /// Lớp Revit hỏi: category này có loại nào đánh số theo phòng không, kể cả loại do gói thêm (đọc dư cho gói chưa bật thì vô hại: kết quả
        /// chỉ được dùng khi lệnh chấp nhận loại đó).
        /// </summary>
        public static bool AsksRoom(string? revitCategory) =>
            ElementCatalog.Default.All.Concat(Default.Packs.SelectMany(p => p.ElementKinds)).Any(c => c.NumberByRoom && c.Has(revitCategory));
    }
}
