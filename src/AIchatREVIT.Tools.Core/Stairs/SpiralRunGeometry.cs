using System;
using System.Globalization;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M3: tính toán của cầu thang xoắn (một vế cung quanh tâm), dùng chung cho phần ghi Revit thật và Revit giả.
    /// Thuần toán. Độ dài theo đơn vị nội bộ; góc là góc nội bộ, coi như radian khi tính độ dài cung (như <c>create_stairs</c> của N2
    /// tính hướng bằng <c>Math.Cos</c> của góc nội bộ).
    /// </summary>
    public static class SpiralRunGeometry
    {
        /// <summary>
        /// Góc quay cần để đi hết <paramref name="risers"/> bậc: vế có r bậc có r − 1 mặt bậc, mỗi mặt bậc dài <paramref name="going"/>
        /// đo trên đường đi giữa vế bán kính <paramref name="radius"/> (như vế thẳng của N2 dài (r − 1) × mặt bậc).
        /// </summary>
        public static double IncludedAngle(int risers, double going, double radius) => (risers - 1) * going / radius;

        /// <summary>Bán kính nhỏ nhất để <paramref name="risers"/> bậc không quay quá <paramref name="maxAngle"/>.</summary>
        public static double MinRadius(int risers, double going, double maxAngle) => (risers - 1) * going / maxAngle;

        /// <summary>Điểm trên đường đi giữa vế ở góc <paramref name="angle"/> (đo ngược chiều kim đồng hồ từ +X).</summary>
        public static XY PointAt(XY center, double radius, double angle) => new XY(center.X + (radius * Math.Cos(angle)), center.Y + (radius * Math.Sin(angle)));

        /// <summary>Góc của điểm cuối: quay theo chiều kim đồng hồ thì trừ, ngược chiều thì cộng.</summary>
        public static double EndAngle(double startAngle, double includedAngle, bool clockwise) => clockwise ? startAngle - includedAngle : startAngle + includedAngle;

        /// <summary>
        /// Lỗi khi góc tự tính vượt giới hạn: nói số bậc, góc cần, bán kính tối thiểu (mm). <paramref name="units"/> để đọc lại mm, độ.
        /// </summary>
        public static ToolException TooManyTurns(int risers, double going, double radius, double maxAngle, IUnitConverter units) => new ToolException(
            "This stairs type needs " + N(risers) + " risers between the levels, which at radius " + N(units.ToMm(radius)) + " mm turn "
            + N(UnitConverterExtensions.Round(units.FromInternal(IncludedAngle(risers, going, radius), Quantity.Angle), 1)) + "°, more than "
            + N(ToolLimits.MaxSpiralAngleDeg) + "°. Use a radius of at least " + N(Math.Ceiling(units.ToMm(MinRadius(risers, going, maxAngle)))) + " mm. Nothing was changed.");

        /// <summary>
        /// Lỗi khi giữa hai tầng chỉ có chưa tới 2 bậc theo loại thang (tầng quá gần): vế xoắn cần ít nhất một mặt bậc, góc quay 0 thì
        /// Revit từ chối (<c>includedAngle</c> phải dương). Kiểm trước khi gọi <c>CreateSpiralRun</c>.
        /// </summary>
        public static ToolException TooFewRisers(int risers, double height, IUnitConverter units) => new ToolException(
            "This stairs type fits only " + N(risers) + " riser" + (risers == 1 ? string.Empty : "s") + " between the levels (" + N(Math.Round(units.ToMm(height)))
            + " mm apart); a spiral stair needs at least 2. Choose a top_level further above base_level. Nothing was changed.");

        private static string N(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
