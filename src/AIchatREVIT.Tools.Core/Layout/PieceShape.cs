using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Một cạnh của khối (toạ độ mô hình): hai đầu và điểm giữa (bắt được độ cong). <see cref="Straight"/> = đoạn thẳng.</summary>
    public struct PieceEdge
    {
        public PieceEdge(Vec3 start, Vec3 middle, Vec3 end, bool straight)
        {
            Start = start;
            Middle = middle;
            End = end;
            Straight = straight;
        }

        public Vec3 Start { get; }

        public Vec3 Middle { get; }

        public Vec3 End { get; }

        public bool Straight { get; }
    }

    /// <summary>Điểm có nhãn đi kèm khối: vị trí (và hướng) của cửa, lỗ mở, tấm… gắn trên nó. Nhãn khác nhau không khớp nhau.</summary>
    public struct PieceMark
    {
        public PieceMark(string label, Vec3 point)
        {
            Label = label;
            Point = point;
        }

        public string Label { get; }

        public Vec3 Point { get; }
    }

    /// <summary>
    /// Vẽ shop A6: "dấu hình" của một cấu kiện để biết hai cái có giống nhau thật không (đỉnh khối, điểm giữa cạnh, vị trí cửa /
    /// lỗ mở, vật liệu). So được sau khi quay quanh trục đứng và dời; KHÔNG lật gương, nên cấu kiện đối xứng gương hay đặt ngược
    /// mặt là khác nhau. Không đọc được hình khối thì <see cref="Known"/> = false và không giống cái nào. Hàm thuần, đơn vị nội bộ.
    /// </summary>
    public sealed class PieceShape
    {
        /// <summary>Số hướng tối đa thử cho một khối không có mặt trước (sàn, cột…).</summary>
        private const int MaxAxes = 32;

        private readonly List<PieceEdge> _edges;
        private readonly List<PieceMark> _marks;
        private readonly string _materials;
        private readonly XY? _front;
        private readonly XY? _fallbackAxis;

        private List<PieceMark>[]? _poses;
        private double _poseTolerance = -1;

        /// <param name="materials">Vật liệu (và điều khác phải trùng khít).</param>
        /// <param name="front">Pháp tuyến mặt ngoài trên mặt bằng (tường): chỉ quay sao cho mặt ngoài trùng nhau. Null: thử các hướng cạnh.</param>
        /// <param name="fallbackAxis">Hướng riêng của phần tử khi không có cạnh thẳng nằm ngang (cột tròn).</param>
        public PieceShape(IEnumerable<PieceEdge> edges, IEnumerable<PieceMark>? marks = null, string materials = "", XY? front = null, XY? fallbackAxis = null)
        {
            _edges = edges.ToList();
            _marks = (marks ?? new PieceMark[0]).ToList();
            _materials = materials;
            _front = front;
            _fallbackAxis = fallbackAxis;
        }

        public bool Known => _edges.Count > 0;

        public bool Matches(PieceShape other, double tolerance)
        {
            if (!Known || !other.Known || _edges.Count != other._edges.Count || _marks.Count != other._marks.Count
                || !string.Equals(_materials, other._materials, StringComparison.Ordinal) || _front.HasValue != other._front.HasValue)
            {
                return false;
            }

            List<PieceMark> mine = Poses(tolerance)[0];
            return other.Poses(tolerance).Any(theirs => Same(mine, theirs, tolerance));
        }

        private List<PieceMark>[] Poses(double tolerance)
        {
            if (_poses == null || _poseTolerance != tolerance)
            {
                var points = new List<PieceMark>((_edges.Count * 3) + _marks.Count);
                foreach (PieceEdge e in _edges)
                {
                    points.Add(new PieceMark(string.Empty, e.Start));
                    points.Add(new PieceMark(string.Empty, e.Middle));
                    points.Add(new PieceMark(string.Empty, e.End));
                }

                points.AddRange(_marks);
                _poses = Axes(tolerance).Select(axis => Pose(points, axis)).ToArray();
                _poseTolerance = tolerance;
            }

            return _poses;
        }

        private IEnumerable<XY> Axes(double tolerance)
        {
            if (_front is XY n)
            {
                return new[] { Unit(-n.Y, n.X) };
            }

            var flat = _edges.Where(e => e.Straight && Math.Abs(e.End.Z - e.Start.Z) <= tolerance)
                .Select(e => new { X = e.End.X - e.Start.X, Y = e.End.Y - e.Start.Y })
                .Select(d => new { d.X, d.Y, Length = Math.Sqrt((d.X * d.X) + (d.Y * d.Y)) })
                .Where(d => d.Length > tolerance)
                .ToList();
            var axes = new List<XY>();
            if (flat.Count > 0)
            {
                double longest = flat.Max(d => d.Length);
                foreach (var d in flat.Where(d => d.Length >= longest - tolerance))
                {
                    foreach (XY axis in new[] { Unit(d.X, d.Y), Unit(-d.X, -d.Y) })
                    {
                        if (axes.Count < MaxAxes && !axes.Any(a => (a.X * axis.X) + (a.Y * axis.Y) > 1 - 1e-9))
                        {
                            axes.Add(axis);
                        }
                    }
                }
            }

            if (axes.Count == 0)
            {
                XY own = _fallbackAxis ?? new XY(1, 0);
                axes.Add(Unit(own.X, own.Y));
            }

            return axes;
        }

        private static XY Unit(double x, double y)
        {
            double length = Math.Sqrt((x * x) + (y * y));
            return length <= 0 ? new XY(1, 0) : new XY(x / length, y / length);
        }

        /// <summary>Toạ độ trong hệ có trục X là <paramref name="axis"/>, gốc ở góc nhỏ nhất; xếp theo X để so nhanh.</summary>
        private static List<PieceMark> Pose(List<PieceMark> points, XY axis)
        {
            var turned = points.Select(p => new PieceMark(p.Label,
                new Vec3((p.Point.X * axis.X) + (p.Point.Y * axis.Y), (p.Point.Y * axis.X) - (p.Point.X * axis.Y), p.Point.Z))).ToList();
            double x = turned.Min(p => p.Point.X);
            double y = turned.Min(p => p.Point.Y);
            double z = turned.Min(p => p.Point.Z);
            return turned.Select(p => new PieceMark(p.Label, new Vec3(p.Point.X - x, p.Point.Y - y, p.Point.Z - z)))
                .OrderBy(p => p.Point.X).ToList();
        }

        /// <summary>Hai tập điểm khớp một đối một trong dung sai (cùng số phần tử, đã xếp theo X).</summary>
        private static bool Same(List<PieceMark> a, List<PieceMark> b, double tolerance)
        {
            var used = new bool[b.Count];
            int first = 0;
            foreach (PieceMark p in a)
            {
                while (first < b.Count && b[first].Point.X < p.Point.X - tolerance)
                {
                    first++;
                }

                bool found = false;
                for (int j = first; j < b.Count && b[j].Point.X <= p.Point.X + tolerance; j++)
                {
                    if (!used[j] && Math.Abs(b[j].Point.Y - p.Point.Y) <= tolerance && Math.Abs(b[j].Point.Z - p.Point.Z) <= tolerance
                        && string.Equals(b[j].Label, p.Label, StringComparison.Ordinal))
                    {
                        used[j] = found = true;
                        break;
                    }
                }

                if (!found)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
