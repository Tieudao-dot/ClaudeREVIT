using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.VsA7
{
    /// <summary>Việc A7: hình học thuần của dò va chạm, đối chiếu cách tính vét cạn trên dữ liệu ngẫu nhiên (hạt cố định).</summary>
    public sealed class ClashGeometryTests
    {
        private static ViewBox3 Box(Random r, double world = 100, double size = 20)
        {
            var min = new Vec3(r.NextDouble() * world, r.NextDouble() * world, r.NextDouble() * world);
            return new ViewBox3(min, min + new Vec3(0.5 + (r.NextDouble() * size), 0.5 + (r.NextDouble() * size), 0.5 + (r.NextDouble() * size)));
        }

        [Theory]
        [InlineData(1, 0, 0)]
        [InlineData(2, 2, 0)]
        [InlineData(3, 0, 5)]
        [InlineData(4, 0.5, 12)]
        public void CandidatePairs_MatchBruteForce(int seed, double tolerance, double clearance)
        {
            var r = new Random(seed);
            for (int round = 0; round < 40; round++)
            {
                List<ViewBox3> a = Enumerable.Range(0, r.Next(0, 40)).Select(_ => Box(r)).ToList();
                List<ViewBox3> b = Enumerable.Range(0, r.Next(0, 40)).Select(_ => Box(r)).ToList();
                var pairs = new List<KeyValuePair<int, int>>();
                Assert.False(ClashGeometry.CandidatePairs(a, b, tolerance, clearance, int.MaxValue, pairs, out int touching));
                var expected = new HashSet<(int, int)>();
                int expectedTouching = 0;
                for (int i = 0; i < a.Count; i++)
                {
                    for (int j = 0; j < b.Count; j++)
                    {
                        Vec3 o = ClashGeometry.Overlap(a[i], b[j]);
                        bool keep = clearance > 0 ? ClashGeometry.BoxDistance(a[i], b[j]) <= clearance : o.X > tolerance && o.Y > tolerance && o.Z > tolerance;
                        if (keep)
                        {
                            expected.Add((i, j));
                        }
                        else if (clearance <= 0 && o.X >= 0 && o.Y >= 0 && o.Z >= 0)
                        {
                            expectedTouching++;
                        }
                    }
                }

                Assert.Equal(expected.OrderBy(x => x), pairs.Select(p => (p.Key, p.Value)).OrderBy(x => x));
                Assert.Equal(pairs.Count, pairs.Distinct().Count());
                Assert.Equal(expectedTouching, touching);
            }
        }

        [Fact]
        public void CandidatePairs_StopsAtTheCap()
        {
            var boxes = Enumerable.Range(0, 10).Select(_ => new ViewBox3(new Vec3(0, 0, 0), new Vec3(1, 1, 1))).ToList();
            var pairs = new List<KeyValuePair<int, int>>();
            Assert.True(ClashGeometry.CandidatePairs(boxes, boxes, 0, 0, 7, pairs, out _));
            Assert.Equal(7, pairs.Count);
        }

        [Fact]
        public void TransformBox_ContainsEveryTransformedPoint_AndIsTight()
        {
            var r = new Random(7);
            for (int round = 0; round < 200; round++)
            {
                ViewBox3 box = Box(r);
                double angle = r.NextDouble() * Math.PI * 2;
                var t = new VsA7Transform(new Vec3(r.NextDouble() * 50, r.NextDouble() * 50, r.NextDouble() * 50),
                    new Vec3(Math.Cos(angle), Math.Sin(angle), 0), new Vec3(-Math.Sin(angle), Math.Cos(angle), 0), new Vec3(0, 0, 1));
                ViewBox3 moved = ClashGeometry.TransformBox(box, t);
                var seen = new List<Vec3>();
                for (int k = 0; k < 8; k++)
                {
                    seen.Add(t.Apply(new Vec3((k & 1) == 0 ? box.Min.X : box.Max.X, (k & 2) == 0 ? box.Min.Y : box.Max.Y, (k & 4) == 0 ? box.Min.Z : box.Max.Z)));
                }

                for (int k = 0; k < 20; k++)
                {
                    Vec3 p = t.Apply(box.Min + new Vec3((box.Max.X - box.Min.X) * r.NextDouble(), (box.Max.Y - box.Min.Y) * r.NextDouble(), (box.Max.Z - box.Min.Z) * r.NextDouble()));
                    Assert.InRange(p.X, moved.Min.X - 1e-9, moved.Max.X + 1e-9);
                    Assert.InRange(p.Y, moved.Min.Y - 1e-9, moved.Max.Y + 1e-9);
                    Assert.InRange(p.Z, moved.Min.Z - 1e-9, moved.Max.Z + 1e-9);
                }

                Assert.Equal(seen.Min(p => p.X), moved.Min.X, 9);
                Assert.Equal(seen.Max(p => p.Y), moved.Max.Y, 9);
            }
        }

        /// <summary>Hai hộp rời nhau: khoảng cách lưới phải bằng khoảng cách hộp tính giải tích.</summary>
        [Fact]
        public void MeshDistance_EqualsAnalyticBoxDistance_ForSeparateBoxes()
        {
            var r = new Random(11);
            int compared = 0;
            for (int round = 0; round < 400; round++)
            {
                ViewBox3 a = Box(r, 40, 15);
                ViewBox3 b = Box(r, 40, 15);
                double expected = ClashGeometry.BoxDistance(a, b);
                if (expected <= 0)
                {
                    continue;
                }

                compared++;
                double measured = ClashGeometry.MeshDistance(FakeRevit.VsA7BoxMesh(a), FakeRevit.VsA7BoxMesh(b), 1000);
                Assert.Equal(expected, measured, 6);
                Assert.Equal(expected / 2, ClashGeometry.MeshDistance(FakeRevit.VsA7BoxMesh(a), FakeRevit.VsA7BoxMesh(b), expected / 2), 9);
            }

            Assert.True(compared > 100);
        }

        /// <summary>Tam giác ngẫu nhiên: không xa hơn mọi cặp điểm lấy mẫu, và gần bằng cặp gần nhất.</summary>
        [Fact]
        public void TriangleDistance_AgreesWithSampling()
        {
            var r = new Random(5);
            Vec3 P() => new Vec3(r.NextDouble() * 10, r.NextDouble() * 10, r.NextDouble() * 10);
            for (int round = 0; round < 60; round++)
            {
                var a = new VsA7Triangle(P(), P(), P());
                var b = new VsA7Triangle(P(), P(), P());
                double exact = ClashGeometry.TriangleDistance(a, b);
                double sampled = double.MaxValue;
                const int N = 30;
                List<Vec3> Samples(VsA7Triangle t)
                {
                    var list = new List<Vec3>();
                    for (int i = 0; i <= N; i++)
                    {
                        for (int j = 0; j <= N - i; j++)
                        {
                            list.Add(t.A + ((t.B - t.A) * ((double)i / N)) + ((t.C - t.A) * ((double)j / N)));
                        }
                    }

                    return list;
                }

                List<Vec3> sb = Samples(b);
                foreach (Vec3 x in Samples(a))
                {
                    foreach (Vec3 y in sb)
                    {
                        sampled = Math.Min(sampled, (x - y).Length);
                    }
                }

                Assert.True(exact <= sampled + 1e-9, exact + " > " + sampled);
                Assert.True(sampled - exact < 0.7, sampled + " - " + exact);
            }
        }

        [Fact]
        public void Depth_IsTheSmallestSideForABox_AndSmallForATiltedSliver()
        {
            var r = new Random(13);
            for (int i = 0; i < 100; i++)
            {
                double x = 0.1 + (r.NextDouble() * 10), y = 0.1 + (r.NextDouble() * 10), z = 0.1 + (r.NextDouble() * 10);
                var piece = new VsA7Piece(x * y * z, 2 * ((x * y) + (y * z) + (z * x)), new ViewBox3(default, new Vec3(x, y, z)));
                Assert.Equal(Math.Min(x, Math.Min(y, z)), ClashGeometry.Depth(piece), 9);
            }

            // Lát dày 0,01 nằm nghiêng 45 độ: hộp bao rộng nhưng bề sâu vẫn nhỏ.
            var sliver = new VsA7Piece(10 * 10 * 0.01, 2 * 100 + 0.4, new ViewBox3(default, new Vec3(7, 7, 10))) { Width = 0.01 };
            Assert.True(ClashGeometry.Depth(sliver) < 0.04);
        }

        [Fact]
        public void NearestGrids_GivesTheClosestAndTheClosestCrossingOne()
        {
            var grids = new[]
            {
                new Nc4Grid(1, "A", new XY(0, 0), new XY(0, 10), true),
                new Nc4Grid(2, "B", new XY(5, 0), new XY(5, 10), true),
                new Nc4Grid(3, "1", new XY(0, 0), new XY(10, 0), true),
                new Nc4Grid(4, "cong", new XY(1, 1), new XY(2, 2), false),
            };
            var near = ClashGeometry.NearestGrids(grids, 4, 3);
            Assert.Equal(new[] { "B", "1" }, near.Select(g => g.Key));
            Assert.Equal(1, near[0].Value, 9);
            Assert.Equal(3, near[1].Value, 9);
            Assert.Empty(ClashGeometry.NearestGrids(new Nc4Grid[0], 0, 0));
        }

        [Fact]
        public void LevelAt_PicksTheLevelBelow()
        {
            var levels = new[] { new LevelInfo(1, "L1", 0), new LevelInfo(2, "L2", 10) };
            Assert.Equal("L1", ClashGeometry.LevelAt(levels, 9.9, 0.001)!.Name);
            Assert.Equal("L2", ClashGeometry.LevelAt(levels, 10, 0.001)!.Name);
            Assert.Equal("L1", ClashGeometry.LevelAt(levels, -5, 0.001)!.Name);
            Assert.Null(ClashGeometry.LevelAt(new LevelInfo[0], 0, 0));
        }
    }
}
