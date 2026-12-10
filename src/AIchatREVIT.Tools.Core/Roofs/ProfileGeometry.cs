using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M4: biên dạng mái đùn trong mặt phẳng đứng. Thuần toán, không chạm Revit. Toạ độ là (u, z): u dọc đường
    /// mặt phẳng tính từ điểm đầu, z cao hơn tầng; dùng lại <see cref="PlanCurve"/> của M3 với X = u, Y = z. Revit
    /// (<c>NewExtrusionRoof</c>) đòi biên dạng liền, MỘT đường hở (không khép), không tự cắt, nằm trong mặt phẳng: kiểm hết ở đây
    /// trước cổng an toàn, sai thì từ chối, mô hình không đổi.
    /// </summary>
    public static class ProfileGeometry
    {
        /// <summary>Số dây cung xấp xỉ một cung khi kiểm tự cắt và tìm điểm cao nhất (số kỹ thuật, khách không thấy).</summary>
        private const int ArcPieces = 32;

        /// <summary>
        /// Dựng biên dạng từ các điểm (mm). Điểm có <see cref="PathPoint.ArcThrough"/> là điểm giữa cung qua hai điểm kề nó. Từ chối:
        /// dưới 2 điểm, điểm đầu / cuối là <c>arc_through</c>, hai <c>arc_through</c> liền nhau, hai điểm liền nhau trùng, cung qua ba
        /// điểm thẳng hàng, biên dạng khép (điểm cuối trùng điểm đầu), tự cắt, toàn đường đứng (không có bề ngang).
        /// </summary>
        public static List<PlanCurve> Build(IReadOnlyList<PathPoint> points)
        {
            if (points.Count < 2)
            {
                throw Bad("shape needs at least 2 points");
            }

            if (points[0].ArcThrough || points[points.Count - 1].ArcThrough)
            {
                throw Bad(P(points[0].ArcThrough ? 0 : points.Count - 1) + ": the first and last points cannot be arc_through");
            }

            for (int i = 0; i < points.Count; i++)
            {
                XY p = points[i].Point;
                if (double.IsNaN(p.X) || double.IsNaN(p.Y) || Math.Abs(p.X) > ToolLimits.MaxExtrusionMm || Math.Abs(p.Y) > ToolLimits.MaxHeightMm)
                {
                    throw Bad(P(i) + ": u_mm must be within ±" + N(ToolLimits.MaxExtrusionMm) + " and z_mm within ±" + N(ToolLimits.MaxHeightMm));
                }

                if (i + 1 < points.Count && points[i].ArcThrough && points[i + 1].ArcThrough)
                {
                    throw Bad(P(i + 1) + ": two arc_through points in a row; put a normal point between two arcs");
                }
            }

            var curves = new List<PlanCurve>();
            int index = 0;
            while (index < points.Count - 1)
            {
                XY a = points[index].Point;
                if (points[index + 1].ArcThrough)
                {
                    XY through = points[index + 1].Point;
                    XY b = points[index + 2].Point;
                    Distinct(a, through, index, index + 1);
                    Distinct(through, b, index + 1, index + 2);
                    Distinct(a, b, index, index + 2);
                    PlanCurve? arc = PlanCurve.Arc(a, through, b);
                    if (arc == null)
                    {
                        throw Bad(P(index + 1) + " lies on the straight line between its neighbours, so it makes no arc; remove arc_through");
                    }

                    curves.Add(arc);
                    index += 2;
                }
                else
                {
                    XY b = points[index + 1].Point;
                    Distinct(a, b, index, index + 1);
                    curves.Add(PlanCurve.Line(a, b));
                    index += 1;
                }
            }

            if (points[0].Point.DistanceTo(points[points.Count - 1].Point) < ToolLimits.MinSegmentMm)
            {
                throw Bad("the shape is closed (last point = first point); an extrusion roof needs an open shape, e.g. eave, ridge, eave");
            }

            List<XY> chain = Chain(curves);
            for (int i = 0; i + 1 < chain.Count; i++)
            {
                if (i + 2 < chain.Count && FoldsBack(chain[i], chain[i + 1], chain[i + 2]))
                {
                    throw Bad("the shape turns back on itself at " + N(chain[i + 1].X) + ", " + N(chain[i + 1].Y) + " (u, z)");
                }

                for (int j = i + 2; j + 1 < chain.Count; j++)
                {
                    if (PlanGeometry.SegmentsIntersect(chain[i], chain[i + 1], chain[j], chain[j + 1]))
                    {
                        throw Bad("the shape crosses or touches itself");
                    }
                }
            }

            if (chain.Max(p => p.X) - chain.Min(p => p.X) < ToolLimits.MinSegmentMm)
            {
                throw Bad("the shape is vertical (all u_mm equal); give points along the plane line");
            }

            return curves;
        }

        /// <summary>Cao độ cao nhất của biên dạng (z lớn nhất, tính cả đỉnh cung).</summary>
        public static double TopZ(IReadOnlyList<PlanCurve> profile)
        {
            double top = double.MinValue;
            foreach (PlanCurve curve in profile)
            {
                top = Math.Max(top, Math.Max(curve.Start.Y, curve.End.Y));
                if (curve.IsArc)
                {
                    // Đỉnh cung (góc 90°) nằm trong góc quét thì z cao nhất là tâm + bán kính.
                    double toTop = Normalize((Math.PI / 2) - curve.StartAngle);
                    bool inside = curve.Sweep >= 0 ? toTop <= curve.Sweep : Normalize(curve.StartAngle - (Math.PI / 2)) <= -curve.Sweep;
                    if (inside)
                    {
                        top = Math.Max(top, curve.Center.Y + curve.Radius);
                    }
                }
            }

            return top;
        }

        /// <summary>Gãy khúc xấp xỉ cả biên dạng (cung chia <see cref="ArcPieces"/> dây).</summary>
        internal static List<XY> Chain(IReadOnlyList<PlanCurve> curves)
        {
            var points = new List<XY>();
            foreach (PlanCurve curve in curves)
            {
                foreach (XY p in curve.Polyline(ArcPieces))
                {
                    if (points.Count == 0 || !points[points.Count - 1].Equals(p))
                    {
                        points.Add(p);
                    }
                }
            }

            return points;
        }

        /// <summary>Hai đoạn liền nhau chồng lên nhau (đi tới rồi quay ngược cùng đường): ba điểm thẳng hàng, điểm giữa không nằm giữa.</summary>
        private static bool FoldsBack(XY a, XY b, XY c)
        {
            double ux = b.X - a.X, uy = b.Y - a.Y, vx = c.X - b.X, vy = c.Y - b.Y;
            double cross = (ux * vy) - (uy * vx);
            double dot = (ux * vx) + (uy * vy);
            return dot < 0 && Math.Abs(cross) <= 1e-9 * Math.Max(1, Math.Sqrt((ux * ux) + (uy * uy)) * Math.Sqrt((vx * vx) + (vy * vy)));
        }

        private static void Distinct(XY a, XY b, int i, int j)
        {
            if (a.DistanceTo(b) < ToolLimits.MinSegmentMm)
            {
                throw Bad(P(i) + " and " + P(j) + " are closer than " + N(ToolLimits.MinSegmentMm) + " mm; remove the duplicate point");
            }
        }

        private static double Normalize(double angle)
        {
            angle %= 2 * Math.PI;
            return angle < 0 ? angle + (2 * Math.PI) : angle;
        }

        private static ToolException Bad(string problem) => new ToolException("Invalid arguments: " + problem + ". Nothing was changed.");

        private static string P(int i) => "shape[" + i.ToString(CultureInfo.InvariantCulture) + "]";

        private static string N(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
