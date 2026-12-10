using System.Collections.Generic;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M4: phần đọc Revit của tường kính (lớp RevitBackend chia nhiều file, xem RevitBackend.cs). Thông số
    /// <c>BuiltInParameter.SPACING_LAYOUT_VERT</c> / <c>SPACING_LAYOUT_HORIZ</c> ("Layout" của lưới đứng / ngang trên loại tường kính)
    /// có ở cả bốn đời (<c>RevitAPI.xml</c> của gói Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0, đối chiếu 10/12/2026). Giá trị
    /// 0 = None; khác 0 = loại tự chia lưới (Fixed Distance, Fixed Number, Maximum / Minimum Spacing). Chưa chạy trên Revit thật.
    /// </summary>
    public sealed partial class RevitBackend
    {
        public string? M4CurtainAutoGrid(long typeId)
        {
            if (!(Doc.GetElement(RevitCompat.ToId(typeId)) is WallType type))
            {
                return null;
            }

            var parts = new List<string>();
            foreach ((BuiltInParameter id, string what) in new[] { (BuiltInParameter.SPACING_LAYOUT_VERT, "vertical grid"), (BuiltInParameter.SPACING_LAYOUT_HORIZ, "horizontal grid") })
            {
                Parameter? layout = type.get_Parameter(id);
                if (layout != null && layout.HasValue && layout.StorageType == StorageType.Integer && layout.AsInteger() != 0)
                {
                    parts.Add(what + ": " + (layout.AsValueString() ?? "automatic"));
                }
            }

            return parts.Count == 0 ? null : string.Join(", ", parts);
        }
    }
}
