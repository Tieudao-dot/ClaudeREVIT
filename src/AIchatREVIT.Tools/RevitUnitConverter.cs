using System;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Bộ đổi đơn vị thật: CHỖ DUY NHẤT gọi <c>UnitUtils</c>. mm ↔ feet, độ ↔ radian, m² ↔ ft², m³ ↔ ft³ do Revit tự tính;
    /// mã không tự nhân chia hệ số (test kiểm tĩnh). Chỉ gọi trên luồng chính của Revit.
    /// </summary>
    public sealed partial class RevitUnitConverter : IUnitConverter
    {
        public static readonly RevitUnitConverter Instance = new RevitUnitConverter();

        private RevitUnitConverter()
        {
        }

        public double ToInternal(double value, Quantity quantity) => UnitUtils.ConvertToInternalUnits(value, UnitOf(quantity));

        public double FromInternal(double value, Quantity quantity) => UnitUtils.ConvertFromInternalUnits(value, UnitOf(quantity));

        private static ForgeTypeId UnitOf(Quantity quantity)
        {
            switch (quantity)
            {
                case Quantity.Length: return UnitTypeId.Millimeters;
                case Quantity.Angle: return UnitTypeId.Degrees;
                case Quantity.Area: return UnitTypeId.SquareMeters;
                case Quantity.Volume: return UnitTypeId.CubicMeters;
                default: throw new ArgumentOutOfRangeException(nameof(quantity));
            }
        }
    }
}
