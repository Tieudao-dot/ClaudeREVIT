using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M3
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M3: hình học thuần toán (<see cref="PlanCurve"/>, <see cref="SketchedRunGeometry"/>,
    /// <see cref="SpiralRunGeometry"/>), không cần Revit. Đơn vị: mm, góc nội bộ là radian thật (<see cref="RadianUnits"/>).
    /// </summary>
    public sealed class M3GeometryTests
    {
        private const double Eps = 1e-6;

        private static readonly IUnitConverter Units = new RadianUnits();

        private static PathPoint P(double x, double y, bool arc = false) => new PathPoint(new XY(x, y), arc);

        private static IReadOnlyList<IReadOnlyList<PathPoint>> Runs(params PathPoint[][] runs) => runs.Select(r => (IReadOnlyList<PathPoint>)r).ToList();

        private static string Refused(IReadOnlyList<IReadOnlyList<PathPoint>> runs, double width = 1100)
        {
            ToolException error = Assert.Throws<ToolException>(() => SketchedRunGeometry.Layout(runs, width, Units));
            Assert.EndsWith("Nothing was changed.", error.Message);
            return error.Message;
        }

        [Fact]
        public void ArcThroughThreePoints_HasTheRightCentreRadiusDirectionAndLength()
        {
            PlanCurve ccw = PlanCurve.Arc(new XY(1000, 0), new XY(0, 1000), new XY(-1000, 0))!;
            Assert.Equal(0, ccw.Center.X, 6);
            Assert.Equal(0, ccw.Center.Y, 6);
            Assert.Equal(1000, ccw.Radius, 6);
            Assert.True(ccw.Sweep > 0);
            Assert.Equal(Math.PI * 1000, ccw.Length, 6);
            Assert.Equal(1000, ccw.PointAt(ccw.Length / 2).Y, 6);

            // Cùng hai đầu, điểm giữa phía dưới: cung đi theo chiều kim đồng hồ qua (0, -1000).
            PlanCurve cw = PlanCurve.Arc(new XY(1000, 0), new XY(0, -1000), new XY(-1000, 0))!;
            Assert.True(cw.Sweep < 0);
            Assert.Equal(-1000, cw.Through!.Value.Y, 6);

            // Cung ngắn 90°: tâm đúng, điểm giữa nằm trên cung.
            PlanCurve quarter = PlanCurve.Arc(new XY(0, 0), new XY(1000 - (1000 * Math.Cos(Math.PI / 4)), 1000 * Math.Sin(Math.PI / 4)), new XY(1000, 1000))!;
            Assert.Equal(1000, quarter.Center.X, 6);
            Assert.Equal(0, quarter.Center.Y, 6);
            Assert.Equal(Math.PI / 2 * 1000, quarter.Length, 6);

            Assert.Null(PlanCurve.Arc(new XY(0, 0), new XY(500, 0), new XY(1000, 0)));
        }

        [Fact]
        public void Boundaries_AreParallelAtHalfTheWidth_AndRisersAreSquareToTheWalkingLine()
        {
            // Đoạn thẳng rồi cung tiếp tuyến (quay trái 90°, bán kính 2000): thang cong.
            IReadOnlyList<PlanCurve> path = new List<PlanCurve>
            {
                PlanCurve.Line(new XY(0, 0), new XY(0, 2000)),
                PlanCurve.Arc(new XY(0, 2000), new XY(-2000 + (2000 * Math.Cos(Math.PI / 4)), 2000 + (2000 * Math.Sin(Math.PI / 4))), new XY(-2000, 4000))!,
            };
            SketchedRunCurves run = SketchedRunGeometry.RunCurves(path, 1000, 12);

            Assert.Equal(2, run.Left.Count);
            Assert.Equal(2, run.Right.Count);
            Assert.Equal(new XY(-500, 0), run.Left[0].Start);
            Assert.Equal(new XY(500, 0), run.Right[0].Start);
            Assert.Equal(1500, run.Left[1].Radius, 6);   // trái = phía tâm cung
            Assert.Equal(2500, run.Right[1].Radius, 6);
            Assert.Equal(run.Left[0].End, run.Left[1].Start);   // mỗi biên một chuỗi liền
            Assert.Equal(run.Right[0].End, run.Right[1].Start);

            // Đường bậc: số đường đúng, đều nhau theo chiều dài, dài đúng bề rộng, vuông góc với đường đi, hai đầu nằm trên hai biên.
            Assert.Equal(12, run.Risers.Count);
            double length = path.Sum(c => c.Length);
            for (int k = 0; k < run.Risers.Count; k++)
            {
                PlanCurve riser = run.Risers[k];
                Assert.Equal(1000, riser.Length, 6);
                (XY point, XY tangent) = SketchedRunGeometry.At(path, length * k / 11);
                XY mid = riser.PointAt(500);
                Assert.Equal(point.X, mid.X, 6);
                Assert.Equal(point.Y, mid.Y, 6);
                XY dir = riser.TangentAt(0);
                Assert.Equal(0, (dir.X * tangent.X) + (dir.Y * tangent.Y), 6);
                Assert.True(DistanceToChain(riser.End, run.Left) < Eps, "đầu trái đường bậc " + k);
                Assert.True(DistanceToChain(riser.Start, run.Right) < Eps, "đầu phải đường bậc " + k);
            }

            Assert.Equal(new XY(0, 0), run.Risers[0].PointAt(500));
            Assert.Equal(-2000, run.Risers[11].PointAt(500).X, 6);
            Assert.Equal(4000, run.Risers[11].PointAt(500).Y, 6);
        }

        [Fact]
        public void Risers_AreSharedByRunLength_EachRunAtLeastOneTread()
        {
            // 22 bậc, 2 vế: 20 mặt bậc chia theo chiều dài 3000 : 1000.
            Assert.Equal(new[] { 16, 6 }, SketchedRunGeometry.AllocateRisers(new[] { 3000.0, 1000.0 }, 22, 250, Units));
            Assert.Equal(new[] { 11, 11 }, SketchedRunGeometry.AllocateRisers(new[] { 2000.0, 2000.0 }, 22, 250, Units));
            int[] three = SketchedRunGeometry.AllocateRisers(new[] { 2450.0, 1000.0, 2450.0 }, 22, 250, Units);
            Assert.Equal(22, three.Sum());
            Assert.Equal(three[0], three[2]);
            Assert.All(SketchedRunGeometry.AllocateRisers(new[] { 9000.0, 500.0 }, 22, 250, Units), r => Assert.True(r >= 2));

            string tooShort = Assert.Throws<ToolException>(() => SketchedRunGeometry.AllocateRisers(new[] { 3000.0, 400.0 }, 22, 250, Units)).Message;
            Assert.Contains("runs[1] is 400 mm long", tooShort);
            Assert.Contains("shorter than two treads", tooShort);
            Assert.Contains("500 mm", tooShort);
            string fewRisers = Assert.Throws<ToolException>(() => SketchedRunGeometry.AllocateRisers(new[] { 3000.0, 3000.0, 3000.0, 3000.0 }, 6, 250, Units)).Message;
            Assert.Contains("too few for 4 runs", fewRisers);
        }

        [Fact]
        public void CornerJoint_ShortensBothRunsByHalfTheWidth_AndTheLandingIsAWidthSquare()
        {
            // Chữ L rộng 1100: vế 1 (0,0) → (0,3000), quay phải tới (2500,3000).
            SketchedLayout layout = SketchedRunGeometry.Layout(Runs(new[] { P(0, 0), P(0, 3000) }, new[] { P(0, 3000), P(2500, 3000) }), 1100, Units);
            Assert.Equal(new[] { true }, layout.CornerJoints);
            Assert.Equal(2450, layout.RunLength(0), 6);
            Assert.Equal(1950, layout.RunLength(1), 6);
            Assert.Equal(new XY(0, 2450), layout.Runs[0][0].End);
            Assert.Equal(new XY(550, 3000), layout.Runs[1][0].Start);
            IReadOnlyList<XY> landing = Assert.Single(layout.Landings);
            Assert.Equal(4, landing.Count);
            Assert.Equal(1100 * 1100, Math.Abs(PlanGeometry.SignedArea(landing)), 3);
            Assert.True(PlanGeometry.SignedArea(landing) > 0, "ngược chiều kim đồng hồ");
            Assert.Equal(-550, landing.Min(p => p.X), 6);
            Assert.Equal(550, landing.Max(p => p.X), 6);
            Assert.Equal(2450, landing.Min(p => p.Y), 6);
            Assert.Equal(3550, landing.Max(p => p.Y), 6);
        }

        [Fact]
        public void SideJoint_KeepsTheRuns_AndTheLandingCoversBothEnds()
        {
            // Chữ U: vế 1 đi lên theo +Y, vế 2 bên cạnh (cách 1200) đi xuống.
            SketchedLayout layout = SketchedRunGeometry.Layout(Runs(new[] { P(0, 0), P(0, 3000) }, new[] { P(1200, 3000), P(1200, 0) }), 1100, Units);
            Assert.Equal(new[] { false }, layout.CornerJoints);
            Assert.Equal(3000, layout.RunLength(0), 6);
            Assert.Equal(3000, layout.RunLength(1), 6);
            IReadOnlyList<XY> landing = Assert.Single(layout.Landings);
            Assert.Equal(-550, landing.Min(p => p.X), 6);
            Assert.Equal(1750, landing.Max(p => p.X), 6);
            Assert.Equal(3000, landing.Min(p => p.Y), 6);
            Assert.Equal(4100, landing.Max(p => p.Y), 6);
            Assert.Equal(4, landing.Count);
        }

        [Fact]
        public void BadWalkingLines_AreRefused_WithTheReason()
        {
            // Góc gấp trong một vế.
            string bend = Refused(Runs(new[] { P(0, 0), P(0, 3000), P(2500, 3000) }));
            Assert.Contains("runs[0] bends by 90° at point 1", bend);
            Assert.Contains("Split the run there into two runs", bend);

            // Gấp rất nhỏ (dưới giới hạn) thì được.
            SketchedRunGeometry.Layout(Runs(new[] { P(0, 0), P(0, 2000), P(50, 4000) }), 1100, Units);

            // Đường tự cắt: hai cung tiếp tuyến nhau vẽ thành vòng tròn chồng lên đoạn đầu.
            string crosses = Refused(Runs(new[] { P(0, 0), P(0, 3000), P(-1500, 4500, true), P(-3000, 3000), P(-1500, 1500, true), P(0, 3000), P(0, 5000) }), 900);
            Assert.Contains("crosses itself", crosses);
            // Vòng chữ O trơn (thẳng, nửa vòng, thẳng xuống, nửa vòng) chạy lại lên đoạn đầu.
            string loop = Refused(Runs(new[] { P(0, 0), P(0, 3000), P(-1500, 4500, true), P(-3000, 3000), P(-3000, 1000), P(-1500, -500, true), P(0, 1000), P(0, 2000) }), 900);
            Assert.Contains("runs[0]: the walking line crosses itself", loop);

            // Cung quá gắt so với bề rộng; ba điểm thẳng hàng; điểm trùng; arc_through ở đầu / cuối / liền nhau.
            Assert.Contains("too tight for a run 1100 mm wide", Refused(Runs(new[] { P(0, 0), P(400, 400, true), P(800, 0) })));
            Assert.Contains("runs[0][1] lies on the straight line", Refused(Runs(new[] { P(0, 0), P(0, 1500, true), P(0, 3000) })));
            Assert.Contains("closer than 10 mm", Refused(Runs(new[] { P(0, 0), P(0, 5) })));
            Assert.Contains("first and last points", Refused(Runs(new[] { P(0, 0, true), P(0, 3000) })));
            Assert.Contains("two arc_through points in a row", Refused(Runs(new[] { P(0, 0), P(1000, 1000, true), P(2000, 1500, true), P(3000, 0) })));
            Assert.Contains("coordinates must be within", Refused(Runs(new[] { P(0, 0), P(0, 2e9) })));
        }

        [Fact]
        public void BadJoints_AreRefused_WithTheReason()
        {
            // Vế sau quay ngược ở cùng điểm (hai vế chồng nhau).
            string back = Refused(Runs(new[] { P(0, 0), P(0, 3000) }, new[] { P(0, 3000), P(0, 0) }));
            Assert.Contains("turns back by 180°", back);
            Assert.Contains("U-shaped", back);

            // Vế sau bắt đầu quá xa.
            string far = Refused(Runs(new[] { P(0, 0), P(0, 3000) }, new[] { P(5000, 3000), P(5000, 6000) }));
            Assert.Contains("2 widths (2200 mm)", far);

            // Đoạn cuối quá ngắn cho chiếu nghỉ góc.
            Assert.Contains("too short for the corner landing", Refused(Runs(new[] { P(0, 0), P(0, 3000) }, new[] { P(0, 3000), P(400, 3000) })));

            // Hai vế cắt nhau.
            Assert.Contains("cross or touch", Refused(Runs(new[] { P(0, 0), P(0, 3000) }, new[] { P(1000, 3000), P(1000, 1500) }, new[] { P(2000, 1500), P(-2000, 1500) })));

            // Hai vế cạnh nhau gần hơn một bề rộng: thân vế chồng nhau dù đường đi không cắt.
            Assert.Contains("at least one width (1100 mm) apart", Refused(Runs(new[] { P(0, 0), P(0, 3000) }, new[] { P(1050, 3000), P(1050, 0) })));
            Assert.Contains("at least one width (1100 mm) apart", Refused(Runs(new[] { P(0, 0), P(0, 3000) }, new[] { P(1300, 3000), P(500, 0) })));

            // Chạm mép thì được: chữ U sát đúng một bề rộng, chữ L quay 45° hay 90° ở chiếu nghỉ góc, chiếu nghỉ thẳng giữa hai vế nối tiếp.
            SketchedRunGeometry.Layout(Runs(new[] { P(0, 0), P(0, 3000) }, new[] { P(1100, 3000), P(1100, 0) }), 1100, Units);
            SketchedRunGeometry.Layout(Runs(new[] { P(0, 0), P(0, 3000) }, new[] { P(0, 3000), P(2000, 5000) }), 1100, Units);
            SketchedRunGeometry.Layout(Runs(new[] { P(0, 0), P(0, 3000) }, new[] { P(0, 3000), P(3000, 3000) }), 1100, Units);
            SketchedRunGeometry.Layout(Runs(new[] { P(0, 0), P(0, 3000) }, new[] { P(0, 4000), P(0, 7000) }), 1100, Units);
        }

        [Fact]
        public void LayoutInMm_MapsToInternalUnits_Uniformly()
        {
            SketchedLayout mm = SketchedRunGeometry.Layout(Runs(new[] { P(0, 0), P(1000, 1000, true), P(2000, 0) }), 900, Units);
            SketchedLayout scaled = mm.Map(p => new XY(p.X * 0.004, p.Y * 0.004));
            Assert.Equal(mm.RunLength(0) * 0.004, scaled.RunLength(0), 9);
            Assert.True(scaled.Runs[0][0].IsArc);
            Assert.Equal(4, scaled.Runs[0][0].Radius, 9);
        }

        [Fact]
        public void SpiralAngle_FollowsTheRisers_AndTheMinimumRadius()
        {
            // 22 bậc, mặt bậc 250, bán kính 1000: 21 × 250 / 1000 = 5,25 rad.
            Assert.Equal(5.25, SpiralRunGeometry.IncludedAngle(22, 250, 1000), 9);
            Assert.Equal(21 * 250 / (2 * Math.PI), SpiralRunGeometry.MinRadius(22, 250, 2 * Math.PI), 9);
            Assert.Equal(1.5, SpiralRunGeometry.EndAngle(1, 0.5, false), 9);
            Assert.Equal(0.5, SpiralRunGeometry.EndAngle(1, 0.5, true), 9);
            XY p = SpiralRunGeometry.PointAt(new XY(5000, 5000), 1000, Math.PI / 2);
            Assert.Equal(5000, p.X, 6);
            Assert.Equal(6000, p.Y, 6);
            string error = SpiralRunGeometry.TooManyTurns(22, 250, 500, 2 * Math.PI, Units).Message;
            Assert.Contains("turn 601.6°", error);
            Assert.Contains("at least 836 mm", error);
        }

        private static double DistanceToChain(XY point, IReadOnlyList<PlanCurve> chain) =>
            chain.Min(c => c.IsArc ? Math.Abs(point.DistanceTo(c.Center) - c.Radius) : DistanceToSegment(point, c.Start, c.End));

        private static double DistanceToSegment(XY p, XY a, XY b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double t = Math.Max(0, Math.Min(1, (((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / ((dx * dx) + (dy * dy))));
            return p.DistanceTo(new XY(a.X + (t * dx), a.Y + (t * dy)));
        }

        /// <summary>Bộ đổi đơn vị cho test hình học: chiều dài giữ nguyên (mm), góc độ ↔ radian thật.</summary>
        internal sealed class RadianUnits : IUnitConverter
        {
            public double ToInternal(double value, Quantity quantity) => quantity == Quantity.Angle ? value / 180 * Math.PI : value;

            public double FromInternal(double value, Quantity quantity) => quantity == Quantity.Angle ? value / Math.PI * 180 : value;
        }
    }
}
