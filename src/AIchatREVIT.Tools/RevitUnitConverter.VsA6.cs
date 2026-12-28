using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>Vẽ shop A6: đơn vị hiện trong cột bảng thống kê (chỉ định dạng, không đổi số).</summary>
    public sealed partial class RevitUnitConverter
    {
        internal static ForgeTypeId DisplayUnit(string unit)
        {
            switch (unit)
            {
                case "mm": return UnitTypeId.Millimeters;
                case "m": return UnitTypeId.Meters;
                case "m2": return UnitTypeId.SquareMeters;
                default: return UnitTypeId.CubicMeters;
            }
        }
    }
}
