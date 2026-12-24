using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.VsA6
{
    /// <summary>Vẽ shop A6: dấu hình (thuần) và luật gom có so hình, đối chiếu với đáp án biết trước.</summary>
    public sealed class PieceShapeTests
    {
        /// <summary>Lăng trụ theo biên (ngược chiều kim đồng hồ), cao <paramref name="height"/>, có thể thêm lỗ.</summary>
        private static IEnumerable<PieceEdge> Prism(XY[] outline, double height)
        {
            for (int i = 0; i < outline.Length; i++)
            {
                XY a = outline[i];
                XY b = outline[(i + 1) % outline.Length];
                yield return Edge(new Vec3(a.X, a.Y, 0), new Vec3(b.X, b.Y, 0));
                yield return Edge(new Vec3(a.X, a.Y, height), new Vec3(b.X, b.Y, height));
                yield return Edge(new Vec3(a.X, a.Y, 0), new Vec3(a.X, a.Y, height));
            }
        }

        private static PieceEdge Edge(Vec3 a, Vec3 b) => new PieceEdge(a, (a + b) * 0.5, b, true);

        private static Func<XY, XY> Move(Random r, bool mirror)
        {
            double angle = r.NextDouble() * 2 * Math.PI;
            double tx = r.Next(-500, 500);
            double ty = r.Next(-500, 500);
            return p =>
            {
                double x = mirror ? -p.X : p.X;
                return new XY((x * Math.Cos(angle)) - (p.Y * Math.Sin(angle)) + tx, (x * Math.Sin(angle)) + (p.Y * Math.Cos(angle)) + ty);
            };
        }

        /// <summary>Đa giác chữ L lệch (không đối xứng gương) và chữ nhật có lỗ lệch tâm.</summary>
        private static XY[][] Bases(int which)
        {
            XY[] rect = { new XY(0, 0), new XY(10, 0), new XY(10, 6), new XY(0, 6) };
            switch (which)
            {
                case 0: return new[] { new[] { new XY(0, 0), new XY(10, 0), new XY(10, 3), new XY(4, 3), new XY(4, 8), new XY(0, 8) } };
                case 1: return new[] { rect, new[] { new XY(1, 1), new XY(3, 1), new XY(3, 2), new XY(1, 2) } };
                case 2: return new[] { rect, new[] { new XY(7, 1), new XY(9, 1), new XY(9, 2), new XY(7, 2) } }; // gương của 1
                case 3: return new[] { rect, new[] { new XY(1, 3), new XY(3, 3), new XY(3, 4), new XY(1, 4) } };
                default: return new[] { rect };
            }
        }

        private static PieceShape Shape(XY[][] loops, Func<XY, XY> move, Random r) =>
            new PieceShape(loops.SelectMany(l => Prism(l.Select(move).ToArray(), 2)).OrderBy(_ => r.Next()));

        [Fact]
        public void RandomTurnsAndMoves_MatchOnlyTheSamePiece()
        {
            for (int seed = 0; seed < 300; seed++)
            {
                var r = new Random(seed);
                int a = r.Next(5);
                int b = r.Next(5);
                bool mirrored = r.Next(3) == 0;
                PieceShape first = Shape(Bases(a), Move(r, false), r);
                PieceShape second = Shape(Bases(b), Move(r, mirrored), r);

                // Đáp án: chữ L lật gương là cấu kiện khác; lỗ lệch phải (2) là gương của lỗ lệch trái (1) và cũng là 3 quay 180 độ.
                // Trong hệ hình chữ nhật 10×6, lỗ (x 1..3, y 1..2) quay 180 độ thành (x 7..9, y 4..5).
                int[] plain = { 0, 1, 2, 3, 4 };
                int[] flipped = { -1, 2, 1, -2, 4 };
                int seenA = plain[a];
                int seenB = mirrored ? flipped[b] : plain[b];
                // Lỗ 3 (x 1..3, y 3..4) lật gương qua trục đứng = (x 7..9, y 3..4), quay 180 độ = (x 1..3, y 2..3): không trùng loại nào.
                bool expected = seenA == seenB;
                Assert.True(expected == first.Matches(second, 1e-6), "seed " + seed + " " + a + " " + b + " " + mirrored);
                Assert.True(expected == second.Matches(first, 1e-6), "đối xứng, seed " + seed);
            }
        }

        [Fact]
        public void FrontFace_Materials_AndMarks_Matter()
        {
            XY[] rect = { new XY(0, 0), new XY(10, 0), new XY(10, 1), new XY(0, 1) };
            var door = new[] { new PieceMark("7", new Vec3(2, 0.5, 0)) };
            var a = new PieceShape(Prism(rect, 3), door, "m1", new XY(0, 1));
            Assert.True(a.Matches(new PieceShape(Prism(rect, 3), door, "m1", new XY(0, 1)), 1e-6));
            Assert.False(a.Matches(new PieceShape(Prism(rect, 3), door, "m2", new XY(0, 1)), 1e-6));
            Assert.False(a.Matches(new PieceShape(Prism(rect, 3), door, "m1", new XY(0, -1)), 1e-6));
            Assert.False(a.Matches(new PieceShape(Prism(rect, 3), new[] { new PieceMark("8", new Vec3(2, 0.5, 0)) }, "m1", new XY(0, 1)), 1e-6));
            Assert.False(a.Matches(new PieceShape(Prism(rect, 3), new[] { new PieceMark("7", new Vec3(8, 0.5, 0)) }, "m1", new XY(0, 1)), 1e-6));
            // Vẽ ngược chiều: quay 180 độ cả tường, cửa và mặt ngoài.
            XY[] turned = rect.Select(p => new XY(10 - p.X, 1 - p.Y)).ToArray();
            Assert.True(a.Matches(new PieceShape(Prism(turned, 3), new[] { new PieceMark("7", new Vec3(8, 0.5, 0)) }, "m1", new XY(0, -1)), 1e-6));
        }

        [Fact]
        public void UnknownShape_MatchesNothing_NotEvenItself()
        {
            var none = new PieceShape(new PieceEdge[0]);
            Assert.False(none.Known);
            Assert.False(none.Matches(none, 1));
        }

        [Fact]
        public void Clusters_AgreeWithBruteForce()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var r = new Random(seed);
                var kinds = new Dictionary<long, int>();
                List<CodeItem> items = Enumerable.Range(0, r.Next(1, 25)).Select(i =>
                {
                    int kind = r.Next(5);
                    kinds[i + 1] = kind;
                    return new CodeItem { Id = i + 1, Order = i, Selected = true, Key = "k", Shape = Shape(Bases(kind), Move(r, false), r), ShapeTolerance = 1e-6 };
                }).ToList();
                CodePlan plan = CodeRules.Plan(items.OrderBy(_ => r.Next()).ToList(), new double[0], true, false, new CodeFormat());
                // Đáp án vét cạn: mỗi loại hình một nhóm.
                Assert.Equal(kinds.Values.Distinct().Count(), plan.Groups.Count);
                Assert.All(plan.Groups, g => Assert.Single(g.Items.Select(i => kinds[i.Id]).Distinct()));
                Assert.Equal(plan.Groups.Count, plan.Groups.Select(g => g.Code).Distinct().Count());
                Assert.Empty(plan.DuplicateCodes);
            }
        }
    }
}
