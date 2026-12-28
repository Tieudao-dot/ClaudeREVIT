using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Hình chữ nhật trên giấy (cùng đơn vị với bên gọi).</summary>
    public struct SheetRect
    {
        public SheetRect(double minX, double minY, double maxX, double maxY)
        {
            MinX = minX;
            MinY = minY;
            MaxX = maxX;
            MaxY = maxY;
        }

        public double MinX { get; }

        public double MinY { get; }

        public double MaxX { get; }

        public double MaxY { get; }

        public static SheetRect Around(XY center, XY size) =>
            new SheetRect(center.X - (size.X / 2), center.Y - (size.Y / 2), center.X + (size.X / 2), center.Y + (size.Y / 2));

        public XY Center => new XY((MinX + MaxX) / 2, (MinY + MaxY) / 2);

        /// <summary>Chồng nhau, tính cả khoảng hở <paramref name="gap"/> (sai số làm tròn không tính).</summary>
        public bool Overlaps(SheetRect other, double gap)
        {
            double slack = 1e-9;
            return MinX < other.MaxX + gap - slack && other.MinX < MaxX + gap - slack && MinY < other.MaxY + gap - slack && other.MinY < MaxY + gap - slack;
        }

        public bool Inside(SheetRect area)
        {
            double slack = 1e-9;
            return MinX >= area.MinX - slack && MinY >= area.MinY - slack && MaxX <= area.MaxX + slack && MaxY <= area.MaxY + slack;
        }
    }

    /// <summary>
    /// Vẽ shop A6: xếp hộp view / bảng vào vùng vẽ của tờ, né những thứ đã có. Mỗi hộp đặt ở chỗ CAO nhất, rồi TRÁI nhất còn vừa
    /// (thử các mép phải / mép dưới của hộp đã đặt). Hàm thuần, không gọi Revit.
    /// </summary>
    public static class SheetPacking
    {
        /// <summary>Tâm cho một hộp cỡ <paramref name="size"/>, hoặc null khi không còn chỗ.</summary>
        public static XY? Find(SheetRect area, IReadOnlyList<SheetRect> occupied, XY size, double gap)
        {
            var xs = new List<double> { area.MinX };
            var tops = new List<double> { area.MaxY };
            foreach (SheetRect o in occupied)
            {
                xs.Add(o.MaxX + gap);
                tops.Add(o.MinY - gap);
            }

            foreach (double top in tops.Where(t => t <= area.MaxY + 1e-9).Distinct().OrderByDescending(t => t))
            {
                foreach (double x in xs.Where(v => v >= area.MinX - 1e-9).Distinct().OrderBy(v => v))
                {
                    var rect = new SheetRect(x, top - size.Y, x + size.X, top);
                    if (rect.Inside(area) && !occupied.Any(o => o.Overlaps(rect, gap)))
                    {
                        return rect.Center;
                    }
                }
            }

            return null;
        }
    }
}
