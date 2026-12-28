using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp N3 (view, sheet, bảng thống kê): khác biệt Revit API giữa các đời về vị trí view trên sheet.
    /// <list type="bullet">
    /// <item><c>Viewport.ViewportPositioning</c> có ở Revit 2024–2026 nhưng không còn trong RevitAPI.xml của Revit 2027;
    /// <c>Viewport.ViewPosition</c> / <c>ViewAnchor</c> chỉ có từ Revit 2026. Đợt N3 không dùng các thuộc tính đó; chỉ dùng
    /// <c>Viewport.SetBoxCenter</c>, <c>GetBoxCenter</c>, <c>GetBoxOutline</c> (hộp view, không kể nhãn tên view), có cùng chữ
    /// ký ở cả bốn đời (kiểm RevitAPI.xml của gói Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0, ngày 09/12/2026). Vì vậy
    /// hiện không cần <c>#if</c>; đời mới đổi các hàm này thì sửa ở đây.</item>
    /// <item>Các hàm tạo khác của đợt (<c>ViewPlan.Create</c>, <c>ViewSection.CreateSection</c>, <c>View3D.CreateIsometric</c>,
    /// <c>View3D.SetSectionBox</c>, <c>ViewSheet.Create</c>, <c>Viewport.Create</c> / <c>CanAddViewToSheet</c>,
    /// <c>ViewSchedule.CreateSchedule</c>, <c>ScheduleDefinition.AddField</c> / <c>AddSortGroupField</c> / <c>IsItemized</c>,
    /// <c>SchedulableField.GetName</c>) có cùng chữ ký ở cả bốn đời (kiểm cùng ngày).</item>
    /// </list>
    /// </summary>
    internal static partial class RevitCompat
    {
        /// <summary>Tâm hộp view trên sheet (toạ độ giấy, đơn vị nội bộ).</summary>
        public static XY ViewportCenter(Viewport viewport)
        {
            XYZ center = viewport.GetBoxCenter();
            return new XY(center.X, center.Y);
        }

        /// <summary>Dời hộp view để tâm nằm ở <paramref name="center"/> (toạ độ giấy).</summary>
        public static void SetViewportCenter(Viewport viewport, XY center) =>
            viewport.SetBoxCenter(new XYZ(center.X, center.Y, 0));

        /// <summary>Kích thước hộp view trên giấy (rộng X, cao Y), không kể nhãn tên view.</summary>
        public static XY ViewportSize(Viewport viewport)
        {
            Outline outline = viewport.GetBoxOutline();
            return new XY(outline.MaximumPoint.X - outline.MinimumPoint.X, outline.MaximumPoint.Y - outline.MinimumPoint.Y);
        }
    }
}
