using System;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Loại đại lượng gửi qua lệnh và đơn vị Claude dùng cho nó.</summary>
    public enum Quantity
    {
        /// <summary>Chiều dài, milimét.</summary>
        Length,

        /// <summary>Góc, độ.</summary>
        Angle,

        /// <summary>Diện tích, mét vuông.</summary>
        Area,

        /// <summary>Thể tích, mét khối.</summary>
        Volume,
    }

    /// <summary>
    /// Lớp đổi đơn vị duy nhất giữa đơn vị Claude dùng (mm, độ, m², m³) và đơn vị nội bộ của Revit. Bản thật
    /// (AIchatREVIT.Tools/RevitUnitConverter.cs) gọi <c>UnitUtils.ConvertToInternalUnits</c> /
    /// <c>ConvertFromInternalUnits</c>; mã không tự nhân chia hệ số đổi đơn vị ở đâu cả (test kiểm tĩnh). Test dùng bản
    /// giả có hệ số lạ để chắc mọi chiều dài đều đi qua lớp này.
    /// <para>Bản thật chỉ được gọi trên luồng chính của Revit (nó là Revit API).</para>
    /// </summary>
    public interface IUnitConverter
    {
        double ToInternal(double value, Quantity quantity);

        double FromInternal(double value, Quantity quantity);
    }

    /// <summary>Tiện ích đổi và làm tròn số trả cho Claude.</summary>
    public static class UnitConverterExtensions
    {
        public static double Mm(this IUnitConverter units, double millimetres) => units.ToInternal(millimetres, Quantity.Length);

        /// <summary>Đổi về mm và làm tròn 0,1 mm (số kỹ thuật: đủ cho kiểm tra kích thước, dễ đọc).</summary>
        public static double ToMm(this IUnitConverter units, double internalValue) => Round(units.FromInternal(internalValue, Quantity.Length), 1);

        public static double Round(double value, int decimals)
        {
            double rounded = Math.Round(value, decimals, MidpointRounding.AwayFromZero);
            return rounded == 0 ? 0 : rounded; // không trả "-0"
        }
    }
}
