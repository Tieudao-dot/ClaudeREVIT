using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Phía của mặt bằng mà một chuỗi kích thước đứng: dưới / trên đo theo X, trái / phải đo theo Y.</summary>
    public enum DimensionSide
    {
        Bottom,
        Top,
        Left,
        Right,
    }

    /// <summary>Chuỗi kích thước, liệt kê theo thứ tự từ trong (gần nhà) ra ngoài.</summary>
    public enum DimensionString
    {
        Openings,
        Walls,
        Grids,
        Overall,
    }

    /// <summary>Tường thẳng thấy trong view (đường tim, bề dày) cho <see cref="PlanDimensionLayout"/>.</summary>
    public sealed class DimWall
    {
        public DimWall(long id, XY start, XY end, double width)
        {
            Id = id;
            Start = start;
            End = end;
            Width = width;
        }

        public long Id { get; }

        public XY Start { get; }

        public XY End { get; }

        public double Width { get; }
    }

    /// <summary>Cửa đi / cửa sổ trên tường: tâm và bề rộng lỗ theo phương của tường chủ.</summary>
    public sealed class DimOpening
    {
        public DimOpening(long id, long hostWallId, XY center, double width)
        {
            Id = id;
            HostWallId = hostWallId;
            Center = center;
            Width = width;
        }

        public long Id { get; }

        public long HostWallId { get; }

        public XY Center { get; }

        public double Width { get; }
    }

    public sealed class DimColumn
    {
        public DimColumn(long id, XY point, XY? facing = null)
        {
            Id = id;
            Point = point;
            Facing = facing ?? new XY(1, 0);
        }

        /// <summary>Phương X của family: cột xoay lệch trục không có mặt phẳng tâm vuông góc phương đo.</summary>
        public XY Facing { get; }

        public long Id { get; }

        public XY Point { get; }
    }

    public sealed class DimGrid
    {
        public DimGrid(long id, XY start, XY end)
        {
            Id = id;
            Start = start;
            End = end;
        }

        public long Id { get; }

        public XY Start { get; }

        public XY End { get; }
    }

    /// <summary>Đầu vào của bộ xếp chuỗi (mọi số đo cùng một đơn vị, thường là đơn vị nội bộ).</summary>
    public sealed class DimensionLayoutInput
    {
        public IReadOnlyList<DimWall> Walls { get; set; } = new DimWall[0];

        public IReadOnlyList<DimOpening> Openings { get; set; } = new DimOpening[0];

        public IReadOnlyList<DimColumn> Columns { get; set; } = new DimColumn[0];

        public IReadOnlyList<DimGrid> Grids { get; set; } = new DimGrid[0];

        /// <summary>Khoảng từ mép ngoài nhà tới chuỗi trong cùng.</summary>
        public double FirstOffset { get; set; }

        /// <summary>Khoảng giữa hai chuỗi.</summary>
        public double Spacing { get; set; }

        /// <summary>Dải "thuộc phía này" tính từ mép ngoài cùng.</summary>
        public double SideBand { get; set; }

        /// <summary>Hai vị trí gần hơn chừng này coi là một.</summary>
        public double Tolerance { get; set; }

        /// <summary>Sin của góc lệch tối đa để coi là song song / vuông góc.</summary>
        public double MaxSine { get; set; }
    }

    /// <summary>Một chuỗi đã xếp: các tham chiếu (tăng dần theo phương đo) và vị trí đường kích thước.</summary>
    public sealed class DimensionChain
    {
        public DimensionChain(DimensionSide side, DimensionString kind, IReadOnlyList<Nc4DimensionReference> references, double across)
        {
            Side = side;
            Kind = kind;
            References = references;
            Across = across;
        }

        public DimensionSide Side { get; }

        public DimensionString Kind { get; }

        public IReadOnlyList<Nc4DimensionReference> References { get; }

        /// <summary>Toạ độ của đường kích thước theo phương vuông góc với phương đo (Y cho dưới / trên, X cho trái / phải).</summary>
        public double Across { get; }

        /// <summary>Phương đo.</summary>
        public XY Axis => PlanDimensionLayout.AxisOf(Side);

        /// <summary>Điểm trên mặt bằng ứng với vị trí <paramref name="along"/> theo phương đo.</summary>
        public XY PointAt(double along) => Side == DimensionSide.Bottom || Side == DimensionSide.Top ? new XY(along, Across) : new XY(Across, along);

        public XY LineStart => PointAt(References[0].Position);

        public XY LineEnd => PointAt(References[References.Count - 1].Position);

        /// <summary>Các khoảng giữa hai tham chiếu liền nhau.</summary>
        public IReadOnlyList<double> Segments => Enumerable.Range(1, References.Count - 1).Select(i => References[i].Position - References[i - 1].Position).ToList();
    }

    /// <summary>
    /// Vẽ shop A5: xếp các chuỗi kích thước mặt bằng (cửa, tường / cột, trục, tổng) quanh nhà. Hàm thuần, không gọi Revit: chọn
    /// tham chiếu theo phía, gộp vị trí trùng, bỏ chuỗi không đủ hai tham chiếu, đặt các đường cách đều ra ngoài nên không chuỗi nào
    /// đè chuỗi khác.
    /// </summary>
    public static class PlanDimensionLayout
    {
        public static XY AxisOf(DimensionSide side) => side == DimensionSide.Bottom || side == DimensionSide.Top ? new XY(1, 0) : new XY(0, 1);

        public static IReadOnlyList<DimensionChain> Arrange(DimensionLayoutInput input, IReadOnlyList<DimensionSide> sides, IReadOnlyList<DimensionString> strings)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            var result = new List<DimensionChain>();
            foreach (DimensionSide side in sides.Distinct())
            {
                result.AddRange(ArrangeSide(input, side, strings));
            }

            return result;
        }

        private static IEnumerable<DimensionChain> ArrangeSide(DimensionLayoutInput input, DimensionSide side, IReadOnlyList<DimensionString> strings)
        {
            XY axis = AxisOf(side);
            XY across = new XY(Math.Abs(axis.Y), Math.Abs(axis.X));
            double sign = side == DimensionSide.Top || side == DimensionSide.Right ? 1 : -1;
            Func<XY, double> along = p => (p.X * axis.X) + (p.Y * axis.Y);
            Func<XY, double> off = p => (p.X * across.X) + (p.Y * across.Y);

            List<DimWall> perpendicular = input.Walls.Where(w => IsAlong(w.Start, w.End, across, input.MaxSine)).ToList();
            List<DimWall> parallel = input.Walls.Where(w => IsAlong(w.Start, w.End, axis, input.MaxSine)).ToList();

            // Mép ngoài cùng của nhà ở phía này (theo trục vuông góc, nhân dấu cho "càng lớn càng ngoài").
            var edges = new List<double>();
            foreach (DimWall wall in input.Walls)
            {
                double half = IsAlong(wall.Start, wall.End, axis, input.MaxSine) ? wall.Width / 2 : 0;
                edges.Add((sign * off(wall.Start)) + half);
                edges.Add((sign * off(wall.End)) + half);
            }

            edges.AddRange(input.Columns.Select(c => sign * off(c.Point)));
            if (edges.Count == 0)
            {
                edges.AddRange(input.Grids.SelectMany(g => new[] { sign * off(g.Start), sign * off(g.End) }));
            }

            if (edges.Count == 0)
            {
                yield break;
            }

            double edge = edges.Max();
            bool Reaches(XY a, XY b) => Math.Max(sign * off(a), sign * off(b)) >= edge - input.SideBand;

            var wallRefs = new List<Nc4DimensionReference>();
            foreach (DimWall wall in perpendicular.Where(w => Reaches(w.Start, w.End)))
            {
                double center = along(wall.Start);
                wallRefs.Add(new Nc4DimensionReference(wall.Id, Nc4ReferenceKind.WallFace, center - (wall.Width / 2)));
                wallRefs.Add(new Nc4DimensionReference(wall.Id, Nc4ReferenceKind.WallFace, center + (wall.Width / 2)));
            }

            wallRefs.AddRange(input.Columns.Where(c => Reaches(c.Point, c.Point)).Select(c => new Nc4DimensionReference(c.Id, Nc4ReferenceKind.ColumnCenter, along(c.Point))));
            wallRefs = Distinct(wallRefs, input.Tolerance);

            var exterior = new HashSet<long>(parallel.Where(w => Reaches(w.Start, w.End)).Select(w => w.Id));
            var openingRefs = new List<Nc4DimensionReference>();
            foreach (DimOpening opening in input.Openings.Where(o => exterior.Contains(o.HostWallId)))
            {
                double center = along(opening.Center);
                openingRefs.Add(new Nc4DimensionReference(opening.Id, Nc4ReferenceKind.OpeningSide, center - (opening.Width / 2)));
                openingRefs.Add(new Nc4DimensionReference(opening.Id, Nc4ReferenceKind.OpeningSide, center + (opening.Width / 2)));
            }

            if (openingRefs.Count > 0)
            {
                openingRefs = Distinct(wallRefs.Concat(openingRefs).ToList(), input.Tolerance);
            }

            List<Nc4DimensionReference> gridRefs = Distinct(input.Grids.Where(g => IsAlong(g.Start, g.End, across, input.MaxSine))
                .Select(g => new Nc4DimensionReference(g.Id, Nc4ReferenceKind.Grid, along(g.Start))).ToList(), input.Tolerance);

            // Tổng: hai mặt ngoài cùng của mọi tường / cột; không có thì hai trục ngoài cùng.
            List<Nc4DimensionReference> all = Distinct(perpendicular.SelectMany(w => new[]
            {
                new Nc4DimensionReference(w.Id, Nc4ReferenceKind.WallFace, along(w.Start) - (w.Width / 2)),
                new Nc4DimensionReference(w.Id, Nc4ReferenceKind.WallFace, along(w.Start) + (w.Width / 2)),
            }).Concat(input.Columns.Select(c => new Nc4DimensionReference(c.Id, Nc4ReferenceKind.ColumnCenter, along(c.Point)))).ToList(), input.Tolerance);
            if (all.Count < 2)
            {
                all = gridRefs;
            }

            var overall = all.Count >= 2 ? new List<Nc4DimensionReference> { all[0], all[all.Count - 1] } : new List<Nc4DimensionReference>();

            int line = 0;
            var emitted = new List<List<Nc4DimensionReference>>();
            foreach (DimensionString kind in strings.Distinct().OrderBy(k => (int)k))
            {
                List<Nc4DimensionReference> refs = kind == DimensionString.Openings ? openingRefs
                    : kind == DimensionString.Walls ? wallRefs
                    : kind == DimensionString.Grids ? gridRefs : overall;
                if (refs.Count < 2 || emitted.Any(e => SamePositions(e, refs, input.Tolerance)))
                {
                    continue;
                }

                emitted.Add(refs);
                double position = sign * (edge + input.FirstOffset + (line * input.Spacing));
                line++;
                yield return new DimensionChain(side, kind, refs, position);
            }
        }

        private static bool SamePositions(List<Nc4DimensionReference> a, List<Nc4DimensionReference> b, double tolerance) =>
            a.Count == b.Count && a.Zip(b, (x, y) => Math.Abs(x.Position - y.Position) <= tolerance).All(same => same);

        /// <summary>Đoạn chạy theo trục X hoặc Y của dự án (trong dung sai góc).</summary>
        public static bool IsSquare(XY start, XY end, double maxSine) =>
            IsAlong(start, end, new XY(1, 0), maxSine) || IsAlong(start, end, new XY(0, 1), maxSine);

        private static bool IsAlong(XY start, XY end, XY axis, double maxSine)
        {
            double dx = end.X - start.X;
            double dy = end.Y - start.Y;
            double length = Math.Sqrt((dx * dx) + (dy * dy));
            return length > 0 && Math.Abs((dx * axis.Y) - (dy * axis.X)) / length <= maxSine;
        }

        /// <summary>Sắp theo vị trí và bỏ vị trí trùng (giữ tham chiếu đứng trước: tường trước cột, cửa).</summary>
        public static List<Nc4DimensionReference> Distinct(IReadOnlyList<Nc4DimensionReference> references, double tolerance)
        {
            var result = new List<Nc4DimensionReference>();
            foreach (Nc4DimensionReference reference in references.Select((r, i) => new { r, i }).OrderBy(x => x.r.Position).ThenBy(x => x.i).Select(x => x.r))
            {
                if (result.Count == 0 || reference.Position - result[result.Count - 1].Position > tolerance)
                {
                    result.Add(reference);
                }
            }

            return result;
        }

        /// <summary>
        /// Đoạn ngắn hơn <paramref name="minimum"/> (chữ sẽ chồng): trả chỉ số đoạn và phía dời (+1 / -1 so le giữa các đoạn ngắn liền nhau).
        /// </summary>
        public static IReadOnlyList<KeyValuePair<int, int>> ShortSegments(IReadOnlyList<double> segments, double minimum)
        {
            var result = new List<KeyValuePair<int, int>>();
            int direction = 1;
            for (int i = 0; i < segments.Count; i++)
            {
                if (Math.Abs(segments[i]) < minimum)
                {
                    result.Add(new KeyValuePair<int, int>(i, direction));
                    direction = -direction;
                }
            }

            return result;
        }
    }

    /// <summary>
    /// Vẽ shop A5: dời điểm đặt tag để các tag mới không chồng nhau. Mỗi tag coi là hộp <c>width × height</c>; xếp từ trên xuống,
    /// trái sang phải; hộp đè lên hộp đã xếp thì thử dời xuống, lên, phải, trái theo từng vòng; hết vòng thì giữ chỗ cũ.
    /// </summary>
    public static class TagDeclutter
    {
        private const int Rings = 4;

        public static IReadOnlyList<XY> Arrange(IReadOnlyList<XY> points, double width, double height)
        {
            var result = points.ToArray();
            var placed = new List<XY>();
            foreach (int i in Enumerable.Range(0, points.Count).OrderByDescending(i => points[i].Y).ThenBy(i => points[i].X).ThenBy(i => i))
            {
                XY best = points[i];
                if (Hits(placed, best, width, height))
                {
                    foreach (XY candidate in Candidates(points[i], width, height))
                    {
                        if (!Hits(placed, candidate, width, height))
                        {
                            best = candidate;
                            break;
                        }
                    }
                }

                result[i] = best;
                placed.Add(best);
            }

            return result;
        }

        public static bool Overlap(XY a, XY b, double width, double height) =>
            Math.Abs(a.X - b.X) < width - 1e-9 && Math.Abs(a.Y - b.Y) < height - 1e-9;

        private static bool Hits(List<XY> placed, XY point, double width, double height) => placed.Any(p => Overlap(p, point, width, height));

        private static IEnumerable<XY> Candidates(XY p, double width, double height)
        {
            for (int ring = 1; ring <= Rings; ring++)
            {
                yield return new XY(p.X, p.Y - (ring * height));
                yield return new XY(p.X, p.Y + (ring * height));
                yield return new XY(p.X + (ring * width), p.Y);
                yield return new XY(p.X - (ring * width), p.Y);
            }
        }
    }
}
