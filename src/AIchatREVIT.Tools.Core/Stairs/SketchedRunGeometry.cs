using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Đợt nâng cấp 2, bước M3: một điểm của đường đi khách đưa (mm); <see cref="ArcThrough"/> = điểm giữa một cung.</summary>
    public struct PathPoint
    {
        public PathPoint(XY point, bool arcThrough)
        {
            Point = point;
            ArcThrough = arcThrough;
        }

        public XY Point { get; }

        public bool ArcThrough { get; }
    }

    /// <summary>
    /// Đợt nâng cấp 2, bước M3: đường đi các vế (đã cắt bớt chỗ chiếu nghỉ góc) và đa giác chiếu nghỉ dự phòng giữa hai vế liền
    /// nhau (dùng khi Revit không tự dựng được chiếu nghỉ).
    /// </summary>
    public sealed class SketchedLayout
    {
        public SketchedLayout(IReadOnlyList<IReadOnlyList<PlanCurve>> runs, IReadOnlyList<IReadOnlyList<XY>> landings, IReadOnlyList<bool> cornerJoints)
        {
            Runs = runs;
            Landings = landings;
            CornerJoints = cornerJoints;
        }

        /// <summary>Đường đi giữa vế của từng vế, từ dưới lên.</summary>
        public IReadOnlyList<IReadOnlyList<PlanCurve>> Runs { get; }

        /// <summary>
        /// Đa giác chiếu nghỉ dự phòng giữa vế i và vế i+1 (ngược chiều kim đồng hồ, không lặp điểm đầu); rỗng khi kiểu nối này không
        /// có đa giác nào tránh được cả hai thân vế (khi đó chỉ dựng được nếu Revit tự dựng chiếu nghỉ).
        /// </summary>
        public IReadOnlyList<IReadOnlyList<XY>> Landings { get; }

        /// <summary>true: vế sau bắt đầu đúng điểm cuối vế trước (chiếu nghỉ góc, hai vế đã bị cắt bớt nửa bề rộng).</summary>
        public IReadOnlyList<bool> CornerJoints { get; }

        public double RunLength(int run) => Runs[run].Sum(c => c.Length);

        /// <summary>Đổi toạ độ (mm sang đơn vị nội bộ).</summary>
        public SketchedLayout Map(Func<XY, XY> map) => new SketchedLayout(
            Runs.Select(r => (IReadOnlyList<PlanCurve>)r.Select(c => c.Map(map)).ToList()).ToList(),
            Landings.Select(l => (IReadOnlyList<XY>)l.Select(map).ToList()).ToList(),
            CornerJoints.ToList());
    }

    /// <summary>Đường của một vế theo nét gửi Revit (<c>StairsRun.CreateSketchedRun</c>).</summary>
    public sealed class SketchedRunCurves
    {
        public SketchedRunCurves(IReadOnlyList<PlanCurve> left, IReadOnlyList<PlanCurve> right, IReadOnlyList<PlanCurve> risers, IReadOnlyList<PlanCurve> path)
        {
            Left = left;
            Right = right;
            Risers = risers;
            Path = path;
        }

        /// <summary>Biên trái, biên phải (theo hướng đi lên): mỗi bên một chuỗi đường nối liền.</summary>
        public IReadOnlyList<PlanCurve> Left { get; }

        public IReadOnlyList<PlanCurve> Right { get; }

        /// <summary>Đường bậc (từ biên phải sang biên trái, vuông góc đường đi), từ dưới lên.</summary>
        public IReadOnlyList<PlanCurve> Risers { get; }

        /// <summary>Đường đi giữa vế.</summary>
        public IReadOnlyList<PlanCurve> Path { get; }

        public IEnumerable<PlanCurve> Boundaries => Left.Concat(Right);
    }

    /// <summary>
    /// Đợt nâng cấp 2, bước M3: hình học cầu thang theo nét (Đ13 phương án a). Thuần toán, không chạm Revit, test được. Khách (Claude)
    /// đưa đường đi giữa vế của từng vế; add-in tự dựng hai đường biên (lệch ± nửa bề rộng), các đường bậc vuông góc đường đi chia
    /// đều theo chiều dài, chia số bậc cho các vế theo chiều dài, và đa giác chiếu nghỉ dự phòng giữa hai vế. Lỗi là
    /// <see cref="ToolException"/> tiếng Anh nói rõ chỗ sai và cách sửa, kết thúc "Nothing was changed.".
    /// </summary>
    public static class SketchedRunGeometry
    {
        /// <summary>Số dây cung xấp xỉ một cung khi kiểm đường tự cắt (số kỹ thuật).</summary>
        private const int ArcPieces = 16;

        /// <summary>
        /// Kiểm và sắp đường đi các vế (mm). <paramref name="units"/> chỉ để đổi các góc giới hạn (độ) sang góc nội bộ và đọc lại
        /// góc báo lỗi. Trả đường đi đã cắt bớt ở chiếu nghỉ góc và chiếu nghỉ dự phòng, vẫn tính bằng mm.
        /// </summary>
        public static SketchedLayout Layout(IReadOnlyList<IReadOnlyList<PathPoint>> runs, double widthMm, IUnitConverter units)
        {
            double maxBend = units.ToInternal(ToolLimits.MaxRunBendDeg, Quantity.Angle);
            double maxCornerTurn = units.ToInternal(ToolLimits.MaxCornerTurnDeg, Quantity.Angle);
            double half = widthMm / 2;
            var paths = new List<List<PlanCurve>>();
            for (int i = 0; i < runs.Count; i++)
            {
                paths.Add(Curves(runs[i], i, half, maxBend, units));
            }

            var corners = new List<bool>();
            for (int i = 0; i + 1 < paths.Count; i++)
            {
                XY end = paths[i][paths[i].Count - 1].End;
                XY start = paths[i + 1][0].Start;
                double gap = end.DistanceTo(start);
                if (gap <= ToolLimits.PointToleranceMm)
                {
                    XY d1 = EndTangent(paths[i]);
                    XY d2 = paths[i + 1][0].TangentAt(0);
                    double turn = PlanCurve.AngleBetween(d1, d2);
                    if (turn > maxCornerTurn + 1e-9)
                    {
                        throw new ToolException(Run(i + 1) + " starts where " + Run(i) + " ends but turns back by " + Deg(units, turn) + "° (at most "
                            + N(ToolLimits.MaxCornerTurnDeg) + "° at a shared corner). For a U-shaped stair start the next run beside the previous one, about one width away. Nothing was changed.");
                    }

                    paths[i] = TrimEnd(paths[i], half, i);
                    paths[i + 1] = TrimStart(paths[i + 1], half, i + 1);
                    corners.Add(true);
                }
                else
                {
                    if (gap > (ToolLimits.MaxLandingGapWidths * widthMm) + 1e-9)
                    {
                        throw new ToolException(Run(i + 1) + " starts " + N(Math.Round(gap)) + " mm from the end of " + Run(i) + "; a landing can join runs at most "
                            + N(ToolLimits.MaxLandingGapWidths) + " widths (" + N(ToolLimits.MaxLandingGapWidths * widthMm) + " mm) apart. Start it at the end point (L turn) or beside it (U turn). Nothing was changed.");
                    }

                    corners.Add(false);
                }
            }

            for (int i = 0; i < paths.Count; i++)
            {
                for (int j = i + 1; j < paths.Count; j++)
                {
                    if (Crosses(Chain(paths[i]), Chain(paths[j]), skipAdjacent: false))
                    {
                        throw new ToolException(Run(i) + " and " + Run(j) + " cross or touch each other. Runs must not overlap: move one of them. Nothing was changed.");
                    }
                }
            }

            for (int i = 0; i < paths.Count; i++)
            {
                for (int j = i + 1; j < paths.Count; j++)
                {
                    // Thân vế (đường đi ± nửa bề rộng, co vào một chút để hai vế chạm mép, như chữ U sát nhau hay chữ L ở chiếu nghỉ
                    // góc, không tính là chồng) không được chồng lên nhau.
                    double inset = half - ToolLimits.PointToleranceMm;
                    if (Overlaps(Body(paths[i], inset), Body(paths[j], inset)))
                    {
                        throw new ToolException(Run(i) + " and " + Run(j) + " overlap: walking lines of runs side by side must be at least one width ("
                            + N(widthMm) + " mm) apart. Move one of them. Nothing was changed.");
                    }
                }
            }

            var landings = new List<IReadOnlyList<XY>>();
            for (int i = 0; i + 1 < paths.Count; i++)
            {
                landings.Add(Landing(paths[i], paths[i + 1], widthMm, corners[i]));
            }

            return new SketchedLayout(paths.Select(p => (IReadOnlyList<PlanCurve>)p).ToList(), landings, corners);
        }

        /// <summary>
        /// Chia <paramref name="totalRisers"/> bậc (số bậc Revit đặt cho loại thang giữa hai tầng) cho các vế theo chiều dài đường đi:
        /// vế có r bậc có r − 1 mặt bậc; tổng số mặt bậc (bậc − số vế) chia theo tỉ lệ chiều dài, phần lẻ lớn nhất được trước, mỗi vế ít
        /// nhất một mặt bậc. Vế ngắn hơn hai mặt bậc của loại thang (<paramref name="going"/>) bị từ chối. Đơn vị nội bộ.
        /// </summary>
        public static int[] AllocateRisers(IReadOnlyList<double> lengths, int totalRisers, double going, IUnitConverter units)
        {
            int runs = lengths.Count;
            for (int i = 0; i < runs; i++)
            {
                if (lengths[i] < 2 * going)
                {
                    throw new ToolException(Run(i) + " is " + N(units.ToMm(lengths[i])) + " mm long (after the landing), shorter than two treads of this stairs type ("
                        + N(units.ToMm(2 * going)) + " mm). Make the run longer or use fewer runs. Nothing was changed.");
                }
            }

            int treads = totalRisers - runs;
            if (treads < runs)
            {
                throw new ToolException("This stairs type needs only " + N(totalRisers) + " risers between the levels, too few for " + N(runs)
                    + " runs (each run needs at least 2). Use fewer runs. Nothing was changed.");
            }

            double total = lengths.Sum();
            var exact = lengths.Select(l => treads * l / total).ToArray();
            int[] share = exact.Select(e => Math.Max(1, (int)Math.Floor(e))).ToArray();
            while (share.Sum() < treads)
            {
                int best = Enumerable.Range(0, runs).OrderByDescending(i => exact[i] - share[i]).ThenBy(i => i).First();
                share[best]++;
            }

            while (share.Sum() > treads)
            {
                int best = Enumerable.Range(0, runs).Where(i => share[i] > 1).OrderBy(i => exact[i] - share[i]).ThenBy(i => i).First();
                share[best]--;
            }

            return share.Select(t => t + 1).ToArray();
        }

        /// <summary>
        /// Đường gửi Revit cho một vế: hai biên lệch ± <paramref name="width"/>/2 (chỗ nối hai đoạn khép kín), <paramref name="riserLines"/>
        /// đường bậc vuông góc đường đi, chia đều từ đầu tới cuối vế (đường đầu ở chân vế, đường cuối ở đỉnh vế).
        /// </summary>
        public static SketchedRunCurves RunCurves(IReadOnlyList<PlanCurve> path, double width, int riserLines)
        {
            double half = width / 2;
            List<PlanCurve> left = Joined(path.Select(c => c.Offset(half)).ToList());
            List<PlanCurve> right = Joined(path.Select(c => c.Offset(-half)).ToList());
            double length = path.Sum(c => c.Length);
            var risers = new List<PlanCurve>();
            for (int k = 0; k < riserLines; k++)
            {
                double s = riserLines == 1 ? 0 : length * k / (riserLines - 1);
                (XY point, XY tangent) = At(path, s);
                var normal = new XY(-tangent.Y, tangent.X);
                risers.Add(PlanCurve.Line(new XY(point.X - (normal.X * half), point.Y - (normal.Y * half)), new XY(point.X + (normal.X * half), point.Y + (normal.Y * half))));
            }

            return new SketchedRunCurves(left, right, risers, path.ToList());
        }

        /// <summary>Điểm và hướng đi tại quãng <paramref name="s"/> dọc đường nhiều đoạn.</summary>
        public static (XY Point, XY Tangent) At(IReadOnlyList<PlanCurve> path, double s)
        {
            foreach (PlanCurve curve in path)
            {
                if (s <= curve.Length || ReferenceEquals(curve, path[path.Count - 1]))
                {
                    double local = Math.Max(0, Math.Min(curve.Length, s));
                    return (curve.PointAt(local), curve.TangentAt(local));
                }

                s -= curve.Length;
            }

            throw new ArgumentException("empty path", nameof(path));
        }

        private static List<PlanCurve> Curves(IReadOnlyList<PathPoint> points, int run, double half, double maxBend, IUnitConverter units)
        {
            if (points.Count < 2)
            {
                throw new ToolException(Run(run) + " needs at least 2 points. Nothing was changed.");
            }

            if (points[0].ArcThrough || points[points.Count - 1].ArcThrough)
            {
                throw new ToolException(Point(run, points[0].ArcThrough ? 0 : points.Count - 1) + ": the first and last points of a run cannot be arc_through. Nothing was changed.");
            }

            for (int j = 0; j < points.Count; j++)
            {
                XY p = points[j].Point;
                if (double.IsNaN(p.X) || double.IsNaN(p.Y) || Math.Abs(p.X) > ToolLimits.MaxCoordinateMm || Math.Abs(p.Y) > ToolLimits.MaxCoordinateMm)
                {
                    throw new ToolException(Point(run, j) + ": coordinates must be within ±" + N(ToolLimits.MaxCoordinateMm) + " mm. Nothing was changed.");
                }

                if (j + 1 < points.Count && points[j].ArcThrough && points[j + 1].ArcThrough)
                {
                    throw new ToolException(Point(run, j + 1) + ": two arc_through points in a row. Put a normal point between two arcs. Nothing was changed.");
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
                    CheckSegment(run, index, index + 2, a, b);
                    if (a.DistanceTo(through) < ToolLimits.MinSegmentMm || b.DistanceTo(through) < ToolLimits.MinSegmentMm)
                    {
                        throw new ToolException(Point(run, index + 1) + ": the arc_through point is almost on an end of its arc. Nothing was changed.");
                    }

                    PlanCurve? arc = PlanCurve.Arc(a, through, b);
                    if (arc == null)
                    {
                        throw new ToolException(Point(run, index + 1) + " lies on the straight line between its neighbours, so it makes no arc. Remove arc_through. Nothing was changed.");
                    }

                    if (arc.Radius <= half + ToolLimits.MinSegmentMm)
                    {
                        throw new ToolException(Point(run, index + 1) + ": this arc has a radius of " + N(Math.Round(arc.Radius)) + " mm, too tight for a run "
                            + N(half * 2) + " mm wide (the inner edge needs a radius above half the width). Use a wider curve or a narrower width_mm. Nothing was changed.");
                    }

                    curves.Add(arc);
                    index += 2;
                }
                else
                {
                    XY b = points[index + 1].Point;
                    CheckSegment(run, index, index + 1, a, b);
                    curves.Add(PlanCurve.Line(a, b));
                    index += 1;
                }
            }

            for (int k = 0; k + 1 < curves.Count; k++)
            {
                double bend = PlanCurve.AngleBetween(curves[k].TangentAt(curves[k].Length), curves[k + 1].TangentAt(0));
                if (bend > maxBend + 1e-9)
                {
                    int at = PointIndex(points, curves, k + 1);
                    throw new ToolException(Run(run) + " bends by " + Deg(units, bend) + "° at point " + N(at) + " (at most " + N(ToolLimits.MaxRunBendDeg)
                        + "° inside a run). Split the run there into two runs (a landing is added between them), or make the turn a tangent arc with arc_through. Nothing was changed.");
                }
            }

            if (Crosses(Chain(curves), Chain(curves), skipAdjacent: true))
            {
                throw new ToolException(Run(run) + ": the walking line crosses itself. Nothing was changed.");
            }

            return curves;
        }

        private static void CheckSegment(int run, int from, int to, XY a, XY b)
        {
            if (a.DistanceTo(b) < ToolLimits.MinSegmentMm)
            {
                throw new ToolException(Point(run, from) + " and " + Point(run, to) + " are closer than " + N(ToolLimits.MinSegmentMm) + " mm. Remove the duplicate point. Nothing was changed.");
            }
        }

        /// <summary>Chỉ số điểm (trong tham số khách đưa) nơi đoạn thứ <paramref name="curve"/> bắt đầu.</summary>
        private static int PointIndex(IReadOnlyList<PathPoint> points, IReadOnlyList<PlanCurve> curves, int curve)
        {
            int index = 0;
            for (int k = 0; k < curve; k++)
            {
                index += curves[k].IsArc ? 2 : 1;
            }

            return index;
        }

        private static List<PlanCurve> TrimStart(List<PlanCurve> path, double length, int run)
        {
            PlanCurve first = path[0];
            if (first.Length <= length + ToolLimits.MinSegmentMm)
            {
                throw new ToolException(Run(run) + ": its first segment is " + N(Math.Round(first.Length)) + " mm, too short for the corner landing (which takes half the width, "
                    + N(Math.Round(length)) + " mm). Make the first segment longer. Nothing was changed.");
            }

            var result = new List<PlanCurve>(path);
            result[0] = first.Part(length, first.Length);
            return result;
        }

        private static List<PlanCurve> TrimEnd(List<PlanCurve> path, double length, int run)
        {
            PlanCurve last = path[path.Count - 1];
            if (last.Length <= length + ToolLimits.MinSegmentMm)
            {
                throw new ToolException(Run(run) + ": its last segment is " + N(Math.Round(last.Length)) + " mm, too short for the corner landing (which takes half the width, "
                    + N(Math.Round(length)) + " mm). Make the last segment longer. Nothing was changed.");
            }

            var result = new List<PlanCurve>(path);
            result[result.Count - 1] = last.Part(0, last.Length - length);
            return result;
        }

        /// <summary>
        /// Lỗi khi Revit không tự dựng được chiếu nghỉ giữa vế <paramref name="index"/> và vế sau, mà kiểu nối này không có chiếu nghỉ
        /// dự phòng an toàn (<see cref="SketchedLayout.Landings"/> rỗng). Dùng chung cho phần ghi Revit thật và Revit giả.
        /// </summary>
        public static ToolException NoLanding(int index) => new ToolException(
            "Revit could not build the landing between " + Run(index) + " and " + Run(index + 1) + " by itself, and for this joint the add-in has no landing "
            + "outline that stays clear of both runs. Start the next run at the previous end (L turn), beside it and going back (U turn), or straight ahead. Nothing was changed.");

        /// <summary>
        /// Chiếu nghỉ dự phòng (khi Revit không tự dựng được): bao lồi của đường bậc cuối vế dưới và đường bậc đầu vế trên, thêm
        /// <list type="bullet">
        /// <item>chiếu nghỉ góc (chữ L, vế đã cắt nửa bề rộng): chỗ gặp nhau của hai biên cùng phía kéo dài (ô vuông bề rộng × bề
        /// rộng ở góc 90°; góc nhọn hơn vẫn không lấn vào thân vế);</item>
        /// <item>vế trên quay ngược lại (chữ U): hai đường bậc đẩy thêm một bề rộng (vế dưới về phía trước, vế trên về phía sau);</item>
        /// <item>vế trên đi tiếp về phía trước (chiếu nghỉ thẳng): chỉ phần giữa hai đường bậc.</item>
        /// </list>
        /// Đa giác lấn vào thân vế dưới hay vế trên (co vào <see cref="ToolLimits.PointToleranceMm"/>, chạm mép thì được) hoặc không có
        /// diện tích thì trả danh sách rỗng: không có chiếu nghỉ dự phòng, phần ghi báo <see cref="NoLanding"/> nếu Revit cũng không tự dựng được.
        /// </summary>
        private static List<XY> Landing(IReadOnlyList<PlanCurve> lower, IReadOnlyList<PlanCurve> upper, double width, bool corner)
        {
            double half = width / 2;
            XY end = lower[lower.Count - 1].End;
            XY d1 = EndTangent(lower);
            XY start = upper[0].Start;
            XY d2 = upper[0].TangentAt(0);
            bool turnsBack = (d1.X * d2.X) + (d1.Y * d2.Y) < 0;
            var points = new List<XY>();
            foreach (double side in new[] { -half, half })
            {
                XY a = new XY(end.X - (d1.Y * side), end.Y + (d1.X * side));
                XY b = new XY(start.X - (d2.Y * side), start.Y + (d2.X * side));
                points.Add(a);
                points.Add(b);
                if (corner)
                {
                    // Biên vế dưới kéo về phía trước (a + t·d1) gặp biên cùng phía của vế trên kéo về phía sau (b − u·d2).
                    // t·d1 + u·d2 = b − a (Cramer).
                    double det = (d1.X * d2.Y) - (d1.Y * d2.X);
                    if (Math.Abs(det) > 1e-9)
                    {
                        double t = (((b.X - a.X) * d2.Y) - ((b.Y - a.Y) * d2.X)) / det;
                        double u = ((d1.X * (b.Y - a.Y)) - (d1.Y * (b.X - a.X))) / det;
                        if (t >= 0 && u >= 0 && t <= 2 * width && u <= 2 * width)
                        {
                            points.Add(new XY(a.X + (d1.X * t), a.Y + (d1.Y * t)));
                        }
                    }
                }
                else if (turnsBack)
                {
                    points.Add(new XY(a.X + (d1.X * width), a.Y + (d1.Y * width)));
                    points.Add(new XY(b.X - (d2.X * width), b.Y - (d2.Y * width)));
                }
            }

            List<XY> hull = ConvexHull(points);
            double inset = half - ToolLimits.PointToleranceMm;
            if (hull.Count < 3 || PlanGeometry.SignedArea(hull) < width * ToolLimits.PointToleranceMm
                || Overlaps(hull, Body(Shortened(lower, ToolLimits.PointToleranceMm), inset))
                || Overlaps(hull, Body(Shortened(upper, ToolLimits.PointToleranceMm), inset)))
            {
                return new List<XY>();
            }

            return hull;
        }

        /// <summary>Đường đi bớt <paramref name="by"/> ở hai đầu (để chiếu nghỉ chạm đường bậc đầu / cuối vế không tính là chồng).</summary>
        private static List<PlanCurve> Shortened(IReadOnlyList<PlanCurve> path, double by)
        {
            var result = new List<PlanCurve>(path);
            result[0] = result[0].Part(by, result[0].Length);
            PlanCurve last = result[result.Count - 1];
            result[result.Count - 1] = last.Part(0, last.Length - by);
            return result;
        }

        /// <summary>Bao lồi (Andrew), ngược chiều kim đồng hồ, bỏ điểm thẳng hàng và điểm trùng.</summary>
        internal static List<XY> ConvexHull(IEnumerable<XY> input)
        {
            List<XY> points = input.OrderBy(p => p.X).ThenBy(p => p.Y).ToList();
            var hull = new List<XY>();
            for (int pass = 0; pass < 2; pass++)
            {
                int floor = hull.Count;
                foreach (XY p in points)
                {
                    while (hull.Count >= floor + 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 1e-9 * Scale(hull[hull.Count - 2], p))
                    {
                        hull.RemoveAt(hull.Count - 1);
                    }

                    hull.Add(p);
                }

                hull.RemoveAt(hull.Count - 1);
                points.Reverse();
            }

            return hull;
        }

        private static double Scale(XY a, XY b) => Math.Max(1, a.DistanceTo(b) * a.DistanceTo(b));

        private static double Cross(XY a, XY b, XY c) => ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));

        /// <summary>Nối kín các đường lệch liền nhau: hai đầu gặp nhau lấy điểm giữa (đường đi chỉ gấp khúc rất nhỏ trong một vế).</summary>
        private static List<PlanCurve> Joined(List<PlanCurve> curves)
        {
            var result = new List<PlanCurve>(curves);
            for (int k = 0; k + 1 < result.Count; k++)
            {
                XY a = result[k].End, b = result[k + 1].Start;
                if (a.Equals(b))
                {
                    continue;
                }

                var mid = new XY((a.X + b.X) / 2, (a.Y + b.Y) / 2);
                result[k] = result[k].WithEnds(result[k].Start, mid);
                result[k + 1] = result[k + 1].WithEnds(mid, result[k + 1].End);
            }

            return result;
        }

        private static XY EndTangent(IReadOnlyList<PlanCurve> path)
        {
            PlanCurve last = path[path.Count - 1];
            return last.TangentAt(last.Length);
        }

        private static List<XY> Chain(IReadOnlyList<PlanCurve> path)
        {
            var points = new List<XY>();
            foreach (PlanCurve curve in path)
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

        /// <summary>Đa giác thân vế: biên trái đi xuôi, biên phải đi ngược (cung xấp xỉ bằng dây).</summary>
        private static List<XY> Body(IReadOnlyList<PlanCurve> path, double half)
        {
            List<XY> left = Chain(path.Select(c => c.Offset(half)).ToList());
            List<XY> right = Chain(path.Select(c => c.Offset(-half)).ToList());
            right.Reverse();
            left.AddRange(right);
            return left;
        }

        /// <summary>Hai đa giác chồng nhau: cạnh cắt nhau, hoặc một đa giác nằm trọn trong đa giác kia.</summary>
        private static bool Overlaps(List<XY> a, List<XY> b)
        {
            for (int i = 0; i < a.Count; i++)
            {
                for (int j = 0; j < b.Count; j++)
                {
                    if (PlanGeometry.SegmentsIntersect(a[i], a[(i + 1) % a.Count], b[j], b[(j + 1) % b.Count]))
                    {
                        return true;
                    }
                }
            }

            return Inside(a[0], b) || Inside(b[0], a);
        }

        private static bool Inside(XY point, List<XY> polygon)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                XY p = polygon[i];
                XY q = polygon[j];
                if ((p.Y > point.Y) != (q.Y > point.Y) && point.X < ((q.X - p.X) * (point.Y - p.Y) / (q.Y - p.Y)) + p.X)
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        private static bool Crosses(List<XY> a, List<XY> b, bool skipAdjacent)
        {
            for (int i = 0; i + 1 < a.Count; i++)
            {
                for (int j = skipAdjacent ? i + 2 : 0; j + 1 < b.Count; j++)
                {
                    if (PlanGeometry.SegmentsIntersect(a[i], a[i + 1], b[j], b[j + 1]))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static string Run(int run) => "runs[" + N(run) + "]";

        private static string Point(int run, int point) => "runs[" + N(run) + "][" + N(point) + "]";

        private static string Deg(IUnitConverter units, double radians) => N(UnitConverterExtensions.Round(units.FromInternal(radians, Quantity.Angle), 1));

        private static string N(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
