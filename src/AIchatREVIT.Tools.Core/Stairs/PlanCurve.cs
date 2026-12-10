using System;
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M3: một đoạn đường trên mặt bằng, thẳng hoặc cung tròn (cung khai bằng ba điểm: đầu, một điểm trên cung,
    /// cuối). Thuần toán, không chạm Revit; đơn vị là đơn vị của toạ độ đưa vào (mm khi kiểm tham số, đơn vị nội bộ khi dựng).
    /// Góc trong lớp này là radian toán học (tỉ số độ dài cung / bán kính), không phải góc khách nhập.
    /// </summary>
    public sealed class PlanCurve
    {
        private const double FullTurn = 2 * Math.PI;

        private PlanCurve(XY start, XY end, XY? through)
        {
            Start = start;
            End = end;
            if (through.HasValue)
            {
                XY a = start, b = through.Value, c = end;
                double d = 2 * ((a.X * (b.Y - c.Y)) + (b.X * (c.Y - a.Y)) + (c.X * (a.Y - b.Y)));
                double scale = Math.Max(start.DistanceTo(end), Math.Max(start.DistanceTo(b), end.DistanceTo(b)));
                if (Math.Abs(d) <= 1e-9 * scale * scale)
                {
                    throw new ArgumentException("collinear");
                }

                double a2 = (a.X * a.X) + (a.Y * a.Y), b2 = (b.X * b.X) + (b.Y * b.Y), c2 = (c.X * c.X) + (c.Y * c.Y);
                Center = new XY(((a2 * (b.Y - c.Y)) + (b2 * (c.Y - a.Y)) + (c2 * (a.Y - b.Y))) / d, ((a2 * (c.X - b.X)) + (b2 * (a.X - c.X)) + (c2 * (b.X - a.X))) / d);
                Radius = Center.DistanceTo(a);
                StartAngle = Math.Atan2(a.Y - Center.Y, a.X - Center.X);
                double ccw = Normalize(Math.Atan2(c.Y - Center.Y, c.X - Center.X) - StartAngle);
                double toThrough = Normalize(Math.Atan2(b.Y - Center.Y, b.X - Center.X) - StartAngle);
                Sweep = toThrough <= ccw ? ccw : ccw - FullTurn;
                IsArc = true;
                Length = Radius * Math.Abs(Sweep);
                Through = PointAt(Length / 2);
            }
            else
            {
                Length = start.DistanceTo(end);
            }
        }

        public XY Start { get; }

        public XY End { get; }

        /// <summary>Điểm giữa cung (null nếu đoạn thẳng).</summary>
        public XY? Through { get; }

        public bool IsArc { get; }

        public XY Center { get; }

        public double Radius { get; }

        /// <summary>Góc (radian) của điểm đầu nhìn từ tâm.</summary>
        public double StartAngle { get; }

        /// <summary>Góc quét có dấu (radian): dương là ngược chiều kim đồng hồ.</summary>
        public double Sweep { get; }

        public double Length { get; }

        public static PlanCurve Line(XY start, XY end) => new PlanCurve(start, end, null);

        /// <summary>Cung qua ba điểm; null nếu ba điểm thẳng hàng.</summary>
        public static PlanCurve? Arc(XY start, XY through, XY end)
        {
            try
            {
                return new PlanCurve(start, end, through);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        /// <summary>Điểm cách điểm đầu một quãng <paramref name="s"/> đo dọc đường.</summary>
        public XY PointAt(double s)
        {
            if (!IsArc)
            {
                double t = Length <= 0 ? 0 : s / Length;
                return new XY(Start.X + ((End.X - Start.X) * t), Start.Y + ((End.Y - Start.Y) * t));
            }

            double angle = StartAngle + (Math.Sign(Sweep) * s / Radius);
            return new XY(Center.X + (Radius * Math.Cos(angle)), Center.Y + (Radius * Math.Sin(angle)));
        }

        /// <summary>Hướng đi (véc-tơ đơn vị) tại quãng <paramref name="s"/>.</summary>
        public XY TangentAt(double s)
        {
            if (!IsArc)
            {
                return new XY((End.X - Start.X) / Length, (End.Y - Start.Y) / Length);
            }

            double angle = StartAngle + (Math.Sign(Sweep) * s / Radius);
            double sign = Math.Sign(Sweep);
            return new XY(-Math.Sin(angle) * sign, Math.Cos(angle) * sign);
        }

        /// <summary>Phần đường từ quãng <paramref name="from"/> tới quãng <paramref name="to"/> (0 ≤ from &lt; to ≤ Length).</summary>
        public PlanCurve Part(double from, double to)
        {
            XY a = from <= 0 ? Start : PointAt(from);
            XY b = to >= Length ? End : PointAt(to);
            return IsArc ? new PlanCurve(a, b, PointAt((from + to) / 2)) : Line(a, b);
        }

        /// <summary>Đường song song lệch <paramref name="distance"/> sang trái (âm: sang phải) theo hướng đi.</summary>
        public PlanCurve Offset(double distance)
        {
            XY a = Shift(Start, TangentAt(0), distance);
            XY b = Shift(End, TangentAt(Length), distance);
            if (!IsArc)
            {
                return Line(a, b);
            }

            return new PlanCurve(a, b, Shift(PointAt(Length / 2), TangentAt(Length / 2), distance));
        }

        /// <summary>Bán kính của đường lệch <paramref name="distance"/> sang trái (cung); đường thẳng trả vô cực.</summary>
        public double OffsetRadius(double distance) => !IsArc ? double.PositiveInfinity : Radius - (Math.Sign(Sweep) * distance);

        /// <summary>Đổi toạ độ (ví dụ mm sang đơn vị nội bộ, phép đổi đồng dạng).</summary>
        public PlanCurve Map(Func<XY, XY> map) => IsArc ? new PlanCurve(map(Start), map(End), map(Through!.Value)) : Line(map(Start), map(End));

        /// <summary>Thay hai đầu (giữ điểm giữa nếu là cung) — để nối kín hai đường lệch liền nhau.</summary>
        public PlanCurve WithEnds(XY start, XY end) => IsArc ? (Arc(start, Through!.Value, end) ?? Line(start, end)) : Line(start, end);

        /// <summary>Gãy khúc xấp xỉ: đoạn thẳng giữ nguyên, cung chia <paramref name="pieces"/> dây cung.</summary>
        public IEnumerable<XY> Polyline(int pieces)
        {
            yield return Start;
            if (IsArc)
            {
                for (int i = 1; i < pieces; i++)
                {
                    yield return PointAt(Length * i / pieces);
                }
            }

            yield return End;
        }

        /// <summary>Góc (radian, 0…π) giữa hai hướng đơn vị.</summary>
        public static double AngleBetween(XY a, XY b)
        {
            double cross = (a.X * b.Y) - (a.Y * b.X);
            double dot = (a.X * b.X) + (a.Y * b.Y);
            return Math.Abs(Math.Atan2(cross, dot));
        }

        private static XY Shift(XY point, XY tangent, double distance) => new XY(point.X - (tangent.Y * distance), point.Y + (tangent.X * distance));

        private static double Normalize(double angle)
        {
            angle %= FullTurn;
            return angle < 0 ? angle + FullTurn : angle;
        }
    }
}
