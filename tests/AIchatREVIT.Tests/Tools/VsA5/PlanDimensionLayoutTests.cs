using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.VsA5
{
    /// <summary>Hình học thuần của A5: xếp chuỗi kích thước, đoạn ngắn, tránh chồng tag, đa giác; kể cả dữ liệu ngẫu nhiên.</summary>
    public sealed class PlanDimensionLayoutTests
    {
        private static readonly DimensionSide[] Sides = { DimensionSide.Bottom, DimensionSide.Top, DimensionSide.Left, DimensionSide.Right };

        private static readonly DimensionString[] Strings = { DimensionString.Openings, DimensionString.Walls, DimensionString.Grids, DimensionString.Overall };

        private static DimensionLayoutInput Input(IReadOnlyList<DimWall> walls, IReadOnlyList<DimOpening>? openings = null, IReadOnlyList<DimColumn>? columns = null,
            IReadOnlyList<DimGrid>? grids = null) => new DimensionLayoutInput
        {
            Walls = walls,
            Openings = openings ?? new DimOpening[0],
            Columns = columns ?? new DimColumn[0],
            Grids = grids ?? new DimGrid[0],
            FirstOffset = 1000,
            Spacing = 800,
            SideBand = 600,
            Tolerance = 1,
            MaxSine = 0.001,
        };

        [Fact]
        public void OpeningsOfInteriorWalls_AreNotOnTheOutsideChain()
        {
            var walls = new[]
            {
                new DimWall(1, new XY(0, 0), new XY(10000, 0), 200),
                new DimWall(2, new XY(0, 3000), new XY(10000, 3000), 100),
                new DimWall(3, new XY(0, 0), new XY(0, 6000), 200),
                new DimWall(4, new XY(10000, 0), new XY(10000, 6000), 200),
            };
            var openings = new[] { new DimOpening(9, 2, new XY(5000, 3000), 900) };
            IReadOnlyList<DimensionChain> chains = PlanDimensionLayout.Arrange(Input(walls, openings), new[] { DimensionSide.Bottom }, Strings);
            Assert.DoesNotContain(chains, c => c.Kind == DimensionString.Openings);
            Assert.DoesNotContain(chains.SelectMany(c => c.References), r => r.ElementId == 9);
        }

        [Fact]
        public void ColumnsOnASide_JoinTheWallChain()
        {
            var columns = new[] { new DimColumn(1, new XY(0, 0)), new DimColumn(2, new XY(5000, 0)), new DimColumn(3, new XY(5000, 9000)) };
            DimensionChain chain = PlanDimensionLayout.Arrange(Input(new DimWall[0], columns: columns), new[] { DimensionSide.Bottom }, new[] { DimensionString.Walls }).Single();
            Assert.Equal(new long[] { 1, 2 }, chain.References.Select(r => r.ElementId));
            Assert.Equal(-1000, chain.Across);
        }

        [Fact]
        public void RandomBuildings_GiveOrderedChains_OutsideTheBuilding_WithoutOverlap()
        {
            var random = new Random(20261224);
            for (int round = 0; round < 300; round++)
            {
                double w = 3000 + random.Next(20000);
                double h = 3000 + random.Next(20000);
                var walls = new List<DimWall>
                {
                    new DimWall(1, new XY(0, 0), new XY(w, 0), 200), new DimWall(2, new XY(0, h), new XY(w, h), 200),
                    new DimWall(3, new XY(0, 0), new XY(0, h), 200), new DimWall(4, new XY(w, 0), new XY(w, h), 200),
                };
                for (int i = 0; i < random.Next(5); i++)
                {
                    double x = random.Next((int)w);
                    walls.Add(random.Next(2) == 0 ? new DimWall(10 + i, new XY(x, 0), new XY(x, h), 100) : new DimWall(10 + i, new XY(0, random.Next((int)h)), new XY(w, random.Next((int)h)), 100));
                }

                var openings = Enumerable.Range(0, random.Next(4)).Select(i => new DimOpening(100 + i, 1 + random.Next(4), new XY(random.Next((int)w), random.Next((int)h)), 900)).ToList();
                var grids = new[] { new DimGrid(200, new XY(0, -500), new XY(0, h + 500)), new DimGrid(201, new XY(w, -500), new XY(w, h + 500)) };
                IReadOnlyList<DimensionChain> chains = PlanDimensionLayout.Arrange(Input(walls, openings, grids: grids), Sides, Strings);
                Assert.NotEmpty(chains);
                foreach (IGrouping<DimensionSide, DimensionChain> side in chains.GroupBy(c => c.Side))
                {
                    double sign = side.Key == DimensionSide.Top || side.Key == DimensionSide.Right ? 1 : -1;
                    double previous = double.NegativeInfinity;
                    foreach (DimensionChain chain in side)
                    {
                        Assert.True(chain.References.Count >= 2);
                        Assert.All(chain.Segments, s => Assert.True(s > 1, "đoạn trùng"));
                        Assert.True(sign * chain.Across >= previous + 800 - 1e-6, "hai chuỗi đè nhau");
                        previous = sign * chain.Across;
                    }

                    Assert.True(sign * side.First().Across > (sign > 0 ? (side.Key == DimensionSide.Top ? h : w) : 0), "chuỗi phải nằm ngoài nhà");
                    Assert.Equal(side.OrderBy(c => c.Kind).Select(c => c.Kind), side.Select(c => c.Kind));
                }
            }
        }

        [Fact]
        public void ShortSegments_AlternateSides()
        {
            IReadOnlyList<KeyValuePair<int, int>> moved = PlanDimensionLayout.ShortSegments(new double[] { 100, 3000, 100, 100 }, 600);
            Assert.Equal(new[] { 0, 2, 3 }, moved.Select(p => p.Key));
            Assert.Equal(new[] { 1, -1, 1 }, moved.Select(p => p.Value));
        }

        [Fact]
        public void RandomTags_DoNotOverlapAfterDeclutter_AndUntouchedOnesStay()
        {
            var random = new Random(7);
            for (int round = 0; round < 500; round++)
            {
                List<XY> points = Enumerable.Range(0, 1 + random.Next(6)).Select(_ => new XY(random.Next(40), random.Next(20))).ToList();
                IReadOnlyList<XY> result = TagDeclutter.Arrange(points, 12, 6);
                Assert.Equal(points.Count, result.Count);
                for (int i = 0; i < result.Count; i++)
                {
                    for (int j = i + 1; j < result.Count; j++)
                    {
                        Assert.False(TagDeclutter.Overlap(result[i], result[j], 12, 6), "vòng " + round);
                    }
                }

                if (!points.Any(p => points.Count(q => TagDeclutter.Overlap(p, q, 12, 6)) > 1))
                {
                    Assert.Equal(points, result);
                }
            }
        }

        [Fact]
        public void Polygons_ThatCrossOrAreFlat_AreRefused()
        {
            Assert.Null(PolygonCheck.Problem(new[] { new XY(0, 0), new XY(10, 0), new XY(10, 10), new XY(0, 10) }, 1));
            Assert.NotNull(PolygonCheck.Problem(new[] { new XY(0, 0), new XY(10, 0) }, 1));
            Assert.NotNull(PolygonCheck.Problem(new[] { new XY(0, 0), new XY(10, 0), new XY(20, 0) }, 1));
            Assert.NotNull(PolygonCheck.Problem(new[] { new XY(0, 0), new XY(10, 10), new XY(10, 0), new XY(0, 10) }, 1));
            Assert.NotNull(PolygonCheck.Problem(new[] { new XY(0, 0), new XY(10, 0), new XY(10, 10), new XY(0, 0) }, 1));
        }
    }
}
