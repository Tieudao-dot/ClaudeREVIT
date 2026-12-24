using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Hình học thuần của dò va chạm (việc A7): hộp bao, đổi hệ toạ độ, lọc cặp, bề sâu giao, khoảng cách lưới tam giác, gần trục, tầng.
    /// Không Revit, đơn vị bất kỳ (lệnh dùng đơn vị nội bộ). Có test ngẫu nhiên đối chiếu cách tính vét cạn.
    /// </summary>
    public static class ClashGeometry
    {
        /// <summary>Hộp mới bao tám góc của <paramref name="box"/> sau phép đổi.</summary>
        public static ViewBox3 TransformBox(ViewBox3 box, VsA7Transform transform)
        {
            var corners = new Vec3[8];
            for (int i = 0; i < 8; i++)
            {
                corners[i] = transform.Apply(new Vec3(
                    (i & 1) == 0 ? box.Min.X : box.Max.X,
                    (i & 2) == 0 ? box.Min.Y : box.Max.Y,
                    (i & 4) == 0 ? box.Min.Z : box.Max.Z));
            }

            return new ViewBox3(
                new Vec3(corners.Min(c => c.X), corners.Min(c => c.Y), corners.Min(c => c.Z)),
                new Vec3(corners.Max(c => c.X), corners.Max(c => c.Y), corners.Max(c => c.Z)));
        }

        /// <summary>Phần chồng theo ba trục (âm = khoảng hở theo trục đó).</summary>
        public static Vec3 Overlap(ViewBox3 a, ViewBox3 b) => new Vec3(
            Math.Min(a.Max.X, b.Max.X) - Math.Max(a.Min.X, b.Min.X),
            Math.Min(a.Max.Y, b.Max.Y) - Math.Max(a.Min.Y, b.Min.Y),
            Math.Min(a.Max.Z, b.Max.Z) - Math.Max(a.Min.Z, b.Min.Z));

        /// <summary>Khoảng cách Euclid giữa hai hộp (0 khi chạm hay chồng).</summary>
        public static double BoxDistance(ViewBox3 a, ViewBox3 b)
        {
            Vec3 o = Overlap(a, b);
            double x = Math.Max(0, -o.X);
            double y = Math.Max(0, -o.Y);
            double z = Math.Max(0, -o.Z);
            return Math.Sqrt((x * x) + (y * y) + (z * z));
        }

        /// <summary>
        /// Cặp (i trong <paramref name="a"/>, j trong <paramref name="b"/>) cần soát kỹ: khi <paramref name="clearance"/> = 0, hộp chồng sâu hơn
        /// <paramref name="tolerance"/> theo cả ba trục (phần giao khối không thể sâu hơn phần chồng hộp); khi &gt; 0, hộp cách nhau không quá
        /// khoảng đó. Quét theo trục X nên không so mọi cặp. Trả true nếu vượt <paramref name="maxPairs"/> (danh sách khi đó chưa đủ).
        /// <paramref name="touching"/>: số cặp hộp chạm nhau nhưng nông hơn dung sai (chỉ đếm khi không đòi khoảng hở).
        /// </summary>
        public static bool CandidatePairs(IReadOnlyList<ViewBox3> a, IReadOnlyList<ViewBox3> b, double tolerance, double clearance, int maxPairs,
            List<KeyValuePair<int, int>> pairs, out int touching)
        {
            touching = 0;
            var events = new List<(double Start, double End, int Index, bool First)>(a.Count + b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                events.Add((a[i].Min.X, a[i].Max.X, i, true));
            }

            for (int j = 0; j < b.Count; j++)
            {
                events.Add((b[j].Min.X, b[j].Max.X, j, false));
            }

            events.Sort((p, q) => p.Start.CompareTo(q.Start));
            var activeA = new List<int>();
            var activeB = new List<int>();
            foreach (var e in events)
            {
                List<int> others = e.First ? activeB : activeA;
                IReadOnlyList<ViewBox3> otherBoxes = e.First ? b : a;
                others.RemoveAll(k => otherBoxes[k].Max.X + clearance < e.Start);
                ViewBox3 own = e.First ? a[e.Index] : b[e.Index];
                foreach (int k in others)
                {
                    ViewBox3 other = otherBoxes[k];
                    Vec3 o = Overlap(own, other);
                    bool keep;
                    if (clearance > 0)
                    {
                        keep = BoxDistance(own, other) <= clearance;
                    }
                    else
                    {
                        keep = o.X > tolerance && o.Y > tolerance && o.Z > tolerance;
                        if (!keep && o.X >= 0 && o.Y >= 0 && o.Z >= 0)
                        {
                            touching++;
                        }
                    }

                    if (keep)
                    {
                        if (pairs.Count >= maxPairs)
                        {
                            return true;
                        }

                        pairs.Add(e.First ? new KeyValuePair<int, int>(e.Index, k) : new KeyValuePair<int, int>(k, e.Index));
                    }
                }

                (e.First ? activeA : activeB).Add(e.Index);
            }

            return false;
        }

        /// <summary>
        /// Bề sâu giao của một khối giao: cạnh nhỏ nhất của hộp bao, nhưng không quá bề rộng nhỏ nhất theo pháp tuyến các mặt phẳng của
        /// khối (<see cref="VsA7Piece.Width"/>: lát mỏng nằm nghiêng thì hộp bao phóng đại, bề rộng theo mặt thì không). Không dùng thể
        /// tích / diện tích: ống, máng thành mỏng xuyên hẳn qua dầm có thể tích nhỏ nhưng vẫn là va chạm.
        /// </summary>
        public static double Depth(VsA7Piece piece)
        {
            Vec3 size = piece.Box.Max - piece.Box.Min;
            double smallest = Math.Min(size.X, Math.Min(size.Y, size.Z));
            return piece.Width is double width ? Math.Min(smallest, width) : smallest;
        }

        /// <summary>
        /// Khoảng cách nhỏ nhất giữa hai lưới tam giác (0 khi cắt / chạm), chỉ tìm tới <paramref name="limit"/>: không có cặp nào gần hơn thì
        /// trả <paramref name="limit"/>. Không xét trường hợp một khối nằm trọn trong khối kia (phần giao khối đã bắt trước).
        /// </summary>
        public static double MeshDistance(IReadOnlyList<VsA7Triangle> a, IReadOnlyList<VsA7Triangle> b, double limit)
        {
            double best = limit;
            var boxesB = b.Select(TriangleBox).ToList();
            foreach (VsA7Triangle ta in a)
            {
                ViewBox3 boxA = TriangleBox(ta);
                for (int j = 0; j < b.Count; j++)
                {
                    if (BoxDistance(boxA, boxesB[j]) >= best)
                    {
                        continue;
                    }

                    best = Math.Min(best, TriangleDistance(ta, b[j]));
                    if (best <= 0)
                    {
                        return 0;
                    }
                }
            }

            return best;
        }

        public static double TriangleDistance(VsA7Triangle a, VsA7Triangle b)
        {
            var va = new[] { a.A, a.B, a.C };
            var vb = new[] { b.A, b.B, b.C };
            for (int i = 0; i < 3; i++)
            {
                if (SegmentCrosses(va[i], va[(i + 1) % 3], b) || SegmentCrosses(vb[i], vb[(i + 1) % 3], a))
                {
                    return 0;
                }
            }

            double best = double.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                best = Math.Min(best, PointTriangleDistance(va[i], b));
                best = Math.Min(best, PointTriangleDistance(vb[i], a));
                for (int j = 0; j < 3; j++)
                {
                    best = Math.Min(best, SegmentDistance(va[i], va[(i + 1) % 3], vb[j], vb[(j + 1) % 3]));
                }
            }

            return best;
        }

        /// <summary>Khoảng cách điểm tới tam giác (Ericson, "Real-Time Collision Detection" 5.1.5).</summary>
        public static double PointTriangleDistance(Vec3 p, VsA7Triangle t)
        {
            Vec3 ab = t.B - t.A;
            Vec3 ac = t.C - t.A;
            Vec3 ap = p - t.A;
            double d1 = ab.Dot(ap);
            double d2 = ac.Dot(ap);
            if (d1 <= 0 && d2 <= 0)
            {
                return ap.Length;
            }

            Vec3 bp = p - t.B;
            double d3 = ab.Dot(bp);
            double d4 = ac.Dot(bp);
            if (d3 >= 0 && d4 <= d3)
            {
                return bp.Length;
            }

            double vc = (d1 * d4) - (d3 * d2);
            if (vc <= 0 && d1 >= 0 && d3 <= 0)
            {
                return (p - (t.A + (ab * (d1 / (d1 - d3))))).Length;
            }

            Vec3 cp = p - t.C;
            double d5 = ab.Dot(cp);
            double d6 = ac.Dot(cp);
            if (d6 >= 0 && d5 <= d6)
            {
                return cp.Length;
            }

            double vb = (d5 * d2) - (d1 * d6);
            if (vb <= 0 && d2 >= 0 && d6 <= 0)
            {
                return (p - (t.A + (ac * (d2 / (d2 - d6))))).Length;
            }

            double va = (d3 * d6) - (d5 * d4);
            if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0)
            {
                return (p - (t.B + ((t.C - t.B) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)))))).Length;
            }

            double sum = va + vb + vc;
            if (Math.Abs(sum) < 1e-18)
            {
                // Tam giác suy biến: đã xét đỉnh, lấy ba cạnh.
                return Math.Min(SegmentDistance(p, p, t.A, t.B), Math.Min(SegmentDistance(p, p, t.B, t.C), SegmentDistance(p, p, t.C, t.A)));
            }

            return (p - (t.A + (ab * (vb / sum)) + (ac * (vc / sum)))).Length;
        }

        /// <summary>Khoảng cách giữa hai đoạn thẳng (Ericson 5.1.9).</summary>
        public static double SegmentDistance(Vec3 p1, Vec3 q1, Vec3 p2, Vec3 q2)
        {
            Vec3 d1 = q1 - p1;
            Vec3 d2 = q2 - p2;
            Vec3 r = p1 - p2;
            double a = d1.Dot(d1);
            double e = d2.Dot(d2);
            double f = d2.Dot(r);
            double s;
            double t;
            const double Tiny = 1e-18;
            if (a <= Tiny && e <= Tiny)
            {
                return r.Length;
            }

            if (a <= Tiny)
            {
                s = 0;
                t = Clamp01(f / e);
            }
            else
            {
                double c = d1.Dot(r);
                if (e <= Tiny)
                {
                    t = 0;
                    s = Clamp01(-c / a);
                }
                else
                {
                    double b = d1.Dot(d2);
                    double denom = (a * e) - (b * b);
                    s = denom > 1e-12 * a * e ? Clamp01(((b * f) - (c * e)) / denom) : 0;
                    t = ((b * s) + f) / e;
                    if (t < 0)
                    {
                        t = 0;
                        s = Clamp01(-c / a);
                    }
                    else if (t > 1)
                    {
                        t = 1;
                        s = Clamp01((b - c) / a);
                    }
                }
            }

            return ((p1 + (d1 * s)) - (p2 + (d2 * t))).Length;
        }

        /// <summary>Đoạn thẳng có đâm xuyên tam giác (không tính chỉ lướt trong mặt phẳng; chạm đã được khoảng cách bắt).</summary>
        private static bool SegmentCrosses(Vec3 p, Vec3 q, VsA7Triangle t)
        {
            Vec3 n = (t.B - t.A).Cross(t.C - t.A);
            double dp = n.Dot(p - t.A);
            double dq = n.Dot(q - t.A);
            if ((dp > 0 && dq > 0) || (dp < 0 && dq < 0) || dp == dq)
            {
                return false;
            }

            Vec3 x = p + ((q - p) * (dp / (dp - dq)));
            return n.Dot((t.B - t.A).Cross(x - t.A)) >= 0
                && n.Dot((t.C - t.B).Cross(x - t.B)) >= 0
                && n.Dot((t.A - t.C).Cross(x - t.C)) >= 0;
        }

        private static ViewBox3 TriangleBox(VsA7Triangle t) => new ViewBox3(
            new Vec3(Math.Min(t.A.X, Math.Min(t.B.X, t.C.X)), Math.Min(t.A.Y, Math.Min(t.B.Y, t.C.Y)), Math.Min(t.A.Z, Math.Min(t.B.Z, t.C.Z))),
            new Vec3(Math.Max(t.A.X, Math.Max(t.B.X, t.C.X)), Math.Max(t.A.Y, Math.Max(t.B.Y, t.C.Y)), Math.Max(t.A.Z, Math.Max(t.B.Z, t.C.Z))));

        private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        /// <summary>
        /// Trục gần điểm nhất và trục gần nhất KHÔNG song song với nó (để nói "gần giao trục A / 2"), khoảng cách trên mặt bằng tới đường
        /// kéo dài của trục thẳng. Trục cong và trục suy biến bỏ qua. Nhiều nhất hai phần tử, gần trước.
        /// </summary>
        public static IReadOnlyList<KeyValuePair<string, double>> NearestGrids(IReadOnlyList<Nc4Grid> grids, double x, double y)
        {
            var measured = new List<(string Name, double Distance, double Dx, double Dy)>();
            foreach (Nc4Grid grid in grids)
            {
                double dx = grid.End.X - grid.Start.X;
                double dy = grid.End.Y - grid.Start.Y;
                double length = Math.Sqrt((dx * dx) + (dy * dy));
                if (!grid.IsStraight || length < 1e-9)
                {
                    continue;
                }

                measured.Add((grid.Name, Math.Abs((dx * (y - grid.Start.Y)) - (dy * (x - grid.Start.X))) / length, dx / length, dy / length));
            }

            var result = new List<KeyValuePair<string, double>>();
            var ordered = measured.OrderBy(g => g.Distance).ThenBy(g => g.Name, StringComparer.Ordinal).ToList();
            if (ordered.Count == 0)
            {
                return result;
            }

            var first = ordered[0];
            result.Add(new KeyValuePair<string, double>(first.Name, first.Distance));
            foreach (var other in ordered.Skip(1))
            {
                if (Math.Abs((first.Dx * other.Dy) - (first.Dy * other.Dx)) > 0.1)
                {
                    result.Add(new KeyValuePair<string, double>(other.Name, other.Distance));
                    break;
                }
            }

            return result;
        }

        /// <summary>Tầng cao nhất có cao độ không quá <paramref name="z"/> (cộng dung sai); dưới mọi tầng thì tầng thấp nhất; không có tầng thì null.</summary>
        public static LevelInfo? LevelAt(IReadOnlyList<LevelInfo> levelsByElevation, double z, double tolerance)
        {
            LevelInfo? found = null;
            foreach (LevelInfo level in levelsByElevation)
            {
                if (level.ProjectElevation <= z + tolerance)
                {
                    found = level;
                }
            }

            return found ?? levelsByElevation.FirstOrDefault();
        }
    }
}
