using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>La bàn trên mặt bằng dự án: Bắc là +Y, Đông là +X.</summary>
    public enum PlanCompass
    {
        North,
        East,
        South,
        West,
    }

    /// <summary>
    /// Một đoạn liền của biên phòng nằm trên một tường: tường nào, nằm ở đâu dọc tường (tính từ điểm Start của đường định vị tường),
    /// và phía ngoài của phòng quay về đâu. Đơn vị tuỳ nơi gọi (mm hoặc đơn vị nội bộ): hàm chỉ co giãn.
    /// </summary>
    public sealed class RoomWallRun
    {
        internal RoomWallRun(long wallId, XY wallStart, XY wallEnd, double from, double to, XY outward)
        {
            WallId = wallId;
            WallStart = wallStart;
            WallEnd = wallEnd;
            From = from;
            To = to;
            Outward = outward;
        }

        public long WallId { get; }

        public XY WallStart { get; }

        public XY WallEnd { get; }

        /// <summary>Đoạn nằm từ <see cref="From"/> tới <see cref="To"/> (From &lt; To) dọc tường, đo từ <see cref="WallStart"/>.</summary>
        public double From { get; }

        public double To { get; }

        /// <summary>Véc-tơ đơn vị vuông góc với tường, quay RA KHỎI phòng.</summary>
        public XY Outward { get; }

        public double Length => To - From;

        public double WallLength => WallStart.DistanceTo(WallEnd);

        /// <summary>Véc-tơ đơn vị theo chiều tường (Start → End).</summary>
        public XY Direction
        {
            get
            {
                double l = WallLength;
                return l < 1e-12 ? new XY(1, 0) : new XY((WallEnd.X - WallStart.X) / l, (WallEnd.Y - WallStart.Y) / l);
            }
        }

        /// <summary>Phía la bàn mà mặt ngoài của đoạn quay về.</summary>
        public PlanCompass Facing
        {
            get
            {
                if (Math.Abs(Outward.X) >= Math.Abs(Outward.Y))
                {
                    return Outward.X >= 0 ? PlanCompass.East : PlanCompass.West;
                }

                return Outward.Y >= 0 ? PlanCompass.North : PlanCompass.South;
            }
        }
    }

    /// <summary>Chỗ đặt một cửa tính từ quan hệ giữa các phòng: tường nào, tâm cách đầu tường bao nhiêu, mặt ngoài của phòng quay về đâu.</summary>
    public sealed class OpeningSite
    {
        internal OpeningSite(RoomWallRun run, double offsetAlongWall, double spanFrom, double spanTo)
        {
            Run = run;
            OffsetAlongWall = offsetAlongWall;
            SpanFrom = spanFrom;
            SpanTo = spanTo;
        }

        public RoomWallRun Run { get; }

        /// <summary>Khoảng cách từ đầu tường (Start) tới tâm cửa.</summary>
        public double OffsetAlongWall { get; }

        /// <summary>Đoạn tường mà cửa được đặt trong đó (chung giữa hai phòng, hoặc đoạn của phòng với phía ngoài).</summary>
        public double SpanFrom { get; }

        public double SpanTo { get; }

        public long WallId => Run.WallId;

        public XY Point => new XY(Run.WallStart.X + (Run.Direction.X * OffsetAlongWall), Run.WallStart.Y + (Run.Direction.Y * OffsetAlongWall));
    }

    /// <summary>
    /// Đợt LV1, luồng L2: hình học thuần quanh biên phòng cho <c>place_openings_by_room</c>, <c>resolve_points</c> và
    /// <c>place_door_window</c>: đoạn biên nằm trên tường nào, hai phòng chung đoạn tường nào, phía nào của phòng quay ra ngoài.
    /// Không phụ thuộc Revit.
    /// </summary>
    public static class RoomSideGeometry
    {
        /// <summary>Tra đường định vị của tường (hai đầu) theo id; null nếu không thẳng hoặc không tồn tại.</summary>
        public delegate (XY Start, XY End)? WallLine(long wallId);

        /// <summary>
        /// Các đoạn liền của vòng ngoài của phòng nằm trên tường thẳng. Đoạn không do tường tạo (đường phân phòng, cột) bị bỏ. Các
        /// đoạn cùng tường nối nhau được gộp.
        /// </summary>
        public static List<RoomWallRun> Runs(Lv1L2RoomBoundary room, WallLine wallLine)
        {
            var runs = new List<RoomWallRun>();
            IReadOnlyList<XY> points = room.OuterPoints;
            if (points.Count < 3)
            {
                return runs;
            }

            double area = PlanGeometry.SignedArea(points);
            double orient = area >= 0 ? 1 : -1;
            foreach (Lv1L2BoundarySegment segment in room.Outer)
            {
                if (!segment.WallId.HasValue)
                {
                    continue;
                }

                (XY Start, XY End)? wall = wallLine(segment.WallId.Value);
                if (wall == null)
                {
                    continue;
                }

                double wl = wall.Value.Start.DistanceTo(wall.Value.End);
                double sl = segment.Length;
                if (wl < 1e-12 || sl < 1e-12)
                {
                    continue;
                }

                double dx = (wall.Value.End.X - wall.Value.Start.X) / wl;
                double dy = (wall.Value.End.Y - wall.Value.Start.Y) / wl;
                double sx = (segment.End.X - segment.Start.X) / sl;
                double sy = (segment.End.Y - segment.Start.Y) / sl;
                double along = Math.Abs((dx * sx) + (dy * sy));
                if (along < 0.99)
                {
                    continue; // đoạn biên không song song với tường (tường cong, đoạn chéo): bỏ
                }

                double s1 = ((segment.Start.X - wall.Value.Start.X) * dx) + ((segment.Start.Y - wall.Value.Start.Y) * dy);
                double s2 = ((segment.End.X - wall.Value.Start.X) * dx) + ((segment.End.Y - wall.Value.Start.Y) * dy);
                // Pháp tuyến ra ngoài: với đa giác ngược chiều kim đồng hồ là bên phải hướng đi (dy, -dx); thuận chiều kim đồng hồ thì ngược lại.
                XY outward = new XY(sy * orient, -sx * orient);
                runs.Add(new RoomWallRun(segment.WallId.Value, wall.Value.Start, wall.Value.End, Math.Min(s1, s2), Math.Max(s1, s2), outward));
            }

            return MergeTouching(runs);
        }

        private static List<RoomWallRun> MergeTouching(List<RoomWallRun> runs)
        {
            var result = new List<RoomWallRun>();
            foreach (IGrouping<long, RoomWallRun> group in runs.GroupBy(r => r.WallId))
            {
                RoomWallRun? current = null;
                foreach (RoomWallRun run in group.OrderBy(r => r.From))
                {
                    if (current != null && run.From <= current.To + 1e-6 && Same(run.Outward, current.Outward))
                    {
                        current = new RoomWallRun(current.WallId, current.WallStart, current.WallEnd, current.From, Math.Max(current.To, run.To), current.Outward);
                    }
                    else
                    {
                        if (current != null)
                        {
                            result.Add(current);
                        }

                        current = run;
                    }
                }

                if (current != null)
                {
                    result.Add(current);
                }
            }

            return result;
        }

        private static bool Same(XY a, XY b) => Math.Abs(a.X - b.X) < 1e-6 && Math.Abs(a.Y - b.Y) < 1e-6;

        /// <summary>Đoạn tường chung dài nhất giữa hai phòng (cùng tường, hai đoạn biên chồng nhau). Null nếu hai phòng không chung tường.</summary>
        public static (RoomWallRun RunA, double From, double To)? SharedSpan(IReadOnlyList<RoomWallRun> a, IReadOnlyList<RoomWallRun> b)
        {
            (RoomWallRun, double, double)? best = null;
            double bestLength = 0;
            foreach (RoomWallRun ra in a)
            {
                foreach (RoomWallRun rb in b)
                {
                    if (ra.WallId != rb.WallId)
                    {
                        continue;
                    }

                    double from = Math.Max(ra.From, rb.From);
                    double to = Math.Min(ra.To, rb.To);
                    if (to - from > bestLength)
                    {
                        bestLength = to - from;
                        best = (ra, from, to);
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// Các đoạn của phòng không chung tường với phòng nào khác (nhìn ra ngoài, hoặc ra vùng không có phòng), dài nhất trước. Một tường có thể
        /// gộp nhiều phòng nối thẳng hàng (tường ngoài), nên "chung" tính theo đoạn chồng nhau trên cùng một tường, không theo id tường.
        /// </summary>
        public static List<RoomWallRun> ExteriorRuns(IReadOnlyList<RoomWallRun> room, IEnumerable<IReadOnlyList<RoomWallRun>> others, PlanCompass? facing)
        {
            List<RoomWallRun> otherRuns = others.SelectMany(o => o).ToList();
            return room
                .Where(r => (!facing.HasValue || r.Facing == facing.Value)
                    && !otherRuns.Any(o => o.WallId == r.WallId && Math.Min(o.To, r.To) - Math.Max(o.From, r.From) > 1e-6))
                .OrderByDescending(r => r.Length).ToList();
        }

        /// <summary>
        /// Vị trí tâm cửa trong đoạn <paramref name="from"/>…<paramref name="to"/> (dọc tường). <paramref name="fromLeft"/> / <paramref name="fromRight"/>:
        /// khoảng cách từ đầu bên trái / bên phải của đoạn, NHÌN VÀO TƯỜNG TỪ TRONG PHÒNG, tới tâm cửa; cả hai null = giữa đoạn.
        /// Ném <see cref="ToolException"/> nếu đoạn quá ngắn hay tâm cửa rơi ra ngoài đoạn trừ <paramref name="clearance"/> mỗi đầu.
        /// </summary>
        public static OpeningSite Site(RoomWallRun run, double from, double to, double? fromLeft, double? fromRight, double clearance, Func<double, string> text)
        {
            double length = to - from;
            if (length < 2 * clearance)
            {
                throw new ToolException("the wall span is only " + text(length) + " mm long; too short for an opening (keep " + text(clearance) + " mm clear at each end).");
            }

            double offset;
            if (!fromLeft.HasValue && !fromRight.HasValue)
            {
                offset = (from + to) / 2;
            }
            else
            {
                // Đứng trong phòng nhìn ra tường (hướng nhìn = Outward): bên trái là hướng nhìn xoay +90°.
                XY look = new XY(run.Outward.X, run.Outward.Y);
                XY left = new XY(-look.Y, look.X);
                bool leftIsHigh = ((run.Direction.X * left.X) + (run.Direction.Y * left.Y)) > 0;
                double distance = fromLeft ?? fromRight!.Value;
                bool measureFromHigh = fromLeft.HasValue ? leftIsHigh : !leftIsHigh;
                offset = measureFromHigh ? to - distance : from + distance;
            }

            if (offset < from + clearance - 1e-9 || offset > to - clearance + 1e-9)
            {
                throw new ToolException("the opening centre would be " + text(offset - from) + " mm from the low end of a wall span that is " + text(length)
                    + " mm long; keep it within " + text(clearance) + " mm of both ends.");
            }

            return new OpeningSite(run, offset, from, to);
        }

        /// <summary>Hướng cánh cửa mở về phía phòng ở bên <paramref name="intoOutside"/> (true = phía ngoài của phòng chủ, false = vào phòng chủ).</summary>
        public static XY SwingDirection(RoomWallRun run, bool intoOutside) => intoOutside ? run.Outward : new XY(-run.Outward.X, -run.Outward.Y);

        /// <summary>Giao điểm hai đường thẳng (kéo dài) qua hai trục lưới; null nếu song song.</summary>
        public static XY? GridIntersection(XY a1, XY a2, XY b1, XY b2)
        {
            double rx = a2.X - a1.X;
            double ry = a2.Y - a1.Y;
            double sx = b2.X - b1.X;
            double sy = b2.Y - b1.Y;
            double denominator = (rx * sy) - (ry * sx);
            double scale = Math.Sqrt(((rx * rx) + (ry * ry)) * ((sx * sx) + (sy * sy)));
            if (scale < 1e-12 || Math.Abs(denominator) < 1e-9 * scale)
            {
                return null;
            }

            double t = (((b1.X - a1.X) * sy) - ((b1.Y - a1.Y) * sx)) / denominator;
            return new XY(a1.X + (t * rx), a1.Y + (t * ry));
        }

        /// <summary>Hộp bao mặt bằng của một danh sách điểm: nhỏ nhất và lớn nhất.</summary>
        public static (XY Min, XY Max) Bounds(IEnumerable<XY> points)
        {
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (XY p in points)
            {
                minX = Math.Min(minX, p.X);
                minY = Math.Min(minY, p.Y);
                maxX = Math.Max(maxX, p.X);
                maxY = Math.Max(maxY, p.Y);
            }

            return (new XY(minX, minY), new XY(maxX, maxY));
        }

        /// <summary>Bỏ đỉnh thẳng hàng (đoạn nối nhau cùng phương) và cắt còn nhiều nhất <paramref name="maxPoints"/> điểm (trả <paramref name="truncated"/>).</summary>
        public static List<XY> SimplifyPolygon(IReadOnlyList<XY> points, int maxPoints, out bool truncated)
        {
            var kept = new List<XY>();
            int n = points.Count;
            for (int i = 0; i < n; i++)
            {
                XY prev = points[(i + n - 1) % n];
                XY cur = points[i];
                XY next = points[(i + 1) % n];
                double cross = ((cur.X - prev.X) * (next.Y - cur.Y)) - ((cur.Y - prev.Y) * (next.X - cur.X));
                double scale = prev.DistanceTo(cur) * cur.DistanceTo(next);
                if (scale > 1e-12 && Math.Abs(cross) / scale < 1e-6)
                {
                    continue;
                }

                kept.Add(cur);
            }

            truncated = kept.Count > maxPoints;
            return truncated ? kept.Take(maxPoints).ToList() : kept;
        }
    }
}
