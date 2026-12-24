using System;
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Vẽ shop A5: kiểm đa giác của vùng tô trước khi gọi Revit (lỗi rõ thay vì ngoại lệ của Revit).</summary>
    public static class PolygonCheck
    {
        /// <summary>Lý do đa giác không dùng được (tiếng Anh), hoặc null nếu dùng được. Đỉnh cuối tự nối về đỉnh đầu.</summary>
        public static string? Problem(IReadOnlyList<XY> points, double minEdge)
        {
            if (points.Count < 3)
            {
                return "needs at least 3 points";
            }

            int n = points.Count;
            for (int i = 0; i < n; i++)
            {
                if (points[i].DistanceTo(points[(i + 1) % n]) < minEdge)
                {
                    return "two consecutive points are the same (do not repeat the first point at the end)";
                }
            }

            double area = 0;
            for (int i = 0; i < n; i++)
            {
                XY a = points[i];
                XY b = points[(i + 1) % n];
                area += (a.X * b.Y) - (b.X * a.Y);
            }

            if (Math.Abs(area) / 2 < minEdge * minEdge)
            {
                return "has no area (the points are on one line)";
            }

            for (int i = 0; i < n; i++)
            {
                for (int j = i + 1; j < n; j++)
                {
                    bool adjacent = j == i + 1 || (i == 0 && j == n - 1);
                    if (!adjacent && Cross(points[i], points[(i + 1) % n], points[j], points[(j + 1) % n]))
                    {
                        return "its edges cross each other";
                    }
                }
            }

            return null;
        }

        private static bool Cross(XY a, XY b, XY c, XY d)
        {
            double d1 = Side(c, d, a);
            double d2 = Side(c, d, b);
            double d3 = Side(a, b, c);
            double d4 = Side(a, b, d);
            if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0)))
            {
                return true;
            }

            return (d1 == 0 && On(c, d, a)) || (d2 == 0 && On(c, d, b)) || (d3 == 0 && On(a, b, c)) || (d4 == 0 && On(a, b, d));
        }

        private static double Side(XY a, XY b, XY p) => ((b.X - a.X) * (p.Y - a.Y)) - ((b.Y - a.Y) * (p.X - a.X));

        private static bool On(XY a, XY b, XY p) =>
            p.X >= Math.Min(a.X, b.X) && p.X <= Math.Max(a.X, b.X) && p.Y >= Math.Min(a.Y, b.Y) && p.Y <= Math.Max(a.Y, b.Y);
    }
}
