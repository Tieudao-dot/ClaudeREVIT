using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>
    /// Đợt LV1, luồng L2: hình học thuần (không Revit) của <c>create_room_layout</c> (<see cref="RoomLayoutGeometry"/>) và của cửa / điểm theo phòng
    /// (<see cref="RoomSideGeometry"/>). Test thuộc tính: nhiều bố cục chữ nhật ngẫu nhiên (lưới và cắt đôi nhiều lần, có chữ T), kiểm các bất biến
    /// của việc gộp tường chung.
    /// </summary>
    public sealed class Lv1L2GeometryTests
    {
        private const double Te = 300;
        private const double Ti = 200;
        private const double Eps = 1e-6;

        // ---------------- bố cục ngẫu nhiên ----------------

        private static List<(double X0, double Y0, double X1, double Y1)> RandomGrid(Random random)
        {
            int cols = random.Next(1, 5);
            int rows = random.Next(1, 5);
            double[] xs = Cumulative(random, cols);
            double[] ys = Cumulative(random, rows);
            var cells = new List<(double, double, double, double)>();
            for (int c = 0; c < cols; c++)
            {
                for (int r = 0; r < rows; r++)
                {
                    cells.Add((xs[c], ys[r], xs[c + 1], ys[r + 1]));
                }
            }

            return cells;
        }

        private static double[] Cumulative(Random random, int count)
        {
            var values = new double[count + 1];
            values[0] = random.Next(-5, 6) * 1000;
            for (int i = 1; i <= count; i++)
            {
                values[i] = values[i - 1] + (random.Next(10, 61) * 100);
            }

            return values;
        }

        /// <summary>Cắt đôi chữ nhật ngẫu nhiên nhiều lần (có chữ T), mỗi nhát theo tim tường.</summary>
        private static List<(double X0, double Y0, double X1, double Y1)> RandomSplits(Random random)
        {
            var cells = new List<(double, double, double, double)> { (0, 0, random.Next(40, 120) * 100, random.Next(40, 100) * 100) };
            int cuts = random.Next(1, 7);
            for (int i = 0; i < cuts; i++)
            {
                int index = random.Next(cells.Count);
                var (x0, y0, x1, y1) = cells[index];
                bool vertical = random.Next(2) == 0;
                double size = vertical ? x1 - x0 : y1 - y0;
                if (size < 2400)
                {
                    continue;
                }

                double at = Math.Round((random.Next(12, (int)((size - 1200) / 100) + 1) * 100.0), 0);
                cells.RemoveAt(index);
                if (vertical)
                {
                    cells.Add((x0, y0, x0 + at, y1));
                    cells.Add((x0 + at, y0, x1, y1));
                }
                else
                {
                    cells.Add((x0, y0, x1, y0 + at));
                    cells.Add((x0, y0 + at, x1, y1));
                }
            }

            return cells;
        }

        private static List<LayoutRoom> AxisRooms(List<(double X0, double Y0, double X1, double Y1)> cells) =>
            cells.Select((c, i) => new LayoutRoom("R" + i, c.X0, c.Y0, c.X1 - c.X0, c.Y1 - c.Y0)).ToList();

        [Fact]
        public void Grid_Axis_WallCountsAndLengths_MatchTheClosedForm()
        {
            var random = new Random(20261211);
            for (int iteration = 0; iteration < 300; iteration++)
            {
                List<(double X0, double Y0, double X1, double Y1)> cells = RandomGrid(random);
                double w = cells.Max(c => c.X1) - cells.Min(c => c.X0);
                double h = cells.Max(c => c.Y1) - cells.Min(c => c.Y0);
                int cols = cells.Select(c => c.X0).Distinct().Count();
                int rows = cells.Select(c => c.Y0).Distinct().Count();

                LayoutResult result = RoomLayoutGeometry.Compute(AxisRooms(cells), LayoutBasis.Axis, Te, Ti);

                Assert.Equal(4, result.ExteriorCount); // bốn cạnh ngoài, mỗi cạnh nối các phòng thành một đoạn
                Assert.Equal(((cols - 1) * rows) + ((rows - 1) * cols), result.InteriorCount);
                Assert.Equal(2 * (w + h), result.Walls.Where(x => x.Exterior).Sum(x => x.Length), 3);
                Assert.Equal(((cols - 1) * h) + ((rows - 1) * w), result.Walls.Where(x => !x.Exterior).Sum(x => x.Length), 3);
            }
        }

        [Fact]
        public void RandomLayouts_EveryRoomEdgeIsCoveredExactlyOnce_AndNoWallsOverlap()
        {
            var random = new Random(77);
            for (int iteration = 0; iteration < 400; iteration++)
            {
                List<(double X0, double Y0, double X1, double Y1)> cells = iteration % 2 == 0 ? RandomGrid(random) : RandomSplits(random);
                List<LayoutRoom> rooms = AxisRooms(cells);
                LayoutResult result = RoomLayoutGeometry.Compute(rooms, LayoutBasis.Axis, Te, Ti);

                // Mỗi cạnh của mỗi phòng phủ kín bởi các đoạn tường trùng phương, mỗi chỗ đúng một đoạn (không chồng nhau).
                foreach (var cell in cells)
                {
                    foreach (var edge in Edges(cell))
                    {
                        double covered = result.Walls.Sum(wall => Overlap(wall, edge));
                        Assert.True(Math.Abs(covered - edge.Length) < 1e-3, "cạnh " + edge.A + "→" + edge.B + " phủ " + covered + " / " + edge.Length);
                    }
                }

                // Hai đoạn tường cùng đường không chồng nhau.
                foreach (LayoutWall a in result.Walls)
                {
                    foreach (LayoutWall b in result.Walls)
                    {
                        if (!ReferenceEquals(a, b) && a.IsHorizontal == b.IsHorizontal && SameLine(a, b))
                        {
                            Assert.True(OverlapLength(a, b) < 1e-6, "hai tường chồng nhau");
                        }
                    }
                }

                // Mỗi đoạn tường nằm trên cạnh của một phòng (không tường thừa).
                foreach (LayoutWall wall in result.Walls)
                {
                    Assert.True(cells.Sum(c => Edges(c).Sum(e => Overlap(wall, e))) >= wall.Length - 1e-6, "tường không nằm trên cạnh phòng nào (tường ngoài gộp có thể trải qua nhiều phòng)");
                    Assert.NotEmpty(wall.Rooms);
                }

                // Tường ngoài: một phòng; tường trong: hai phòng khác nhau.
                Assert.All(result.Walls.Where(x => x.Exterior), x => Assert.Null(x.RoomB));
                Assert.All(result.Walls.Where(x => !x.Exterior), x => Assert.NotEqual(x.RoomA, x.RoomB!.Value));
            }
        }

        [Fact]
        public void ClearBasis_GivesEveryRoomItsNetSize_OnRandomLayouts()
        {
            var random = new Random(4242);
            for (int iteration = 0; iteration < 300; iteration++)
            {
                List<(double X0, double Y0, double X1, double Y1)> axisCells = iteration % 2 == 0 ? RandomGrid(random) : RandomSplits(random);
                double minX = axisCells.Min(c => c.X0), maxX = axisCells.Max(c => c.X1), minY = axisCells.Min(c => c.Y0), maxY = axisCells.Max(c => c.Y1);

                // Chuyển sang thông thuỷ: lùi mỗi mép vào trong nửa bề dày tường ở đó (ngoài: Te / 2, giữa hai phòng: Ti / 2).
                bool Outer(double edge, double bound) => Math.Abs(edge - bound) < Eps;
                var clear = axisCells.Select((c, i) =>
                {
                    double l = Outer(c.X0, minX) ? Te / 2 : Ti / 2;
                    double r = Outer(c.X1, maxX) ? Te / 2 : Ti / 2;
                    double b = Outer(c.Y0, minY) ? Te / 2 : Ti / 2;
                    double t = Outer(c.Y1, maxY) ? Te / 2 : Ti / 2;
                    return new LayoutRoom("R" + i, c.X0 + l, c.Y0 + b, (c.X1 - c.X0) - l - r, (c.Y1 - c.Y0) - b - t);
                }).ToList();
                LayoutResult result = RoomLayoutGeometry.Compute(clear, LayoutBasis.Clear, Te, Ti);
                for (int i = 0; i < axisCells.Count; i++)
                {
                    LayoutAxisRect r = result.Rooms[i];
                    Assert.Equal(axisCells[i].X0, r.MinX, 6);
                    Assert.Equal(axisCells[i].Y0, r.MinY, 6);
                    Assert.Equal(axisCells[i].X1, r.MaxX, 6);
                    Assert.Equal(axisCells[i].Y1, r.MaxY, 6);
                }

                LayoutResult axis = RoomLayoutGeometry.Compute(AxisRooms(axisCells), LayoutBasis.Axis, Te, Ti);
                Assert.Equal(axis.Walls.Count, result.Walls.Count);
                Assert.Equal(axis.Walls.Sum(x => x.Length), result.Walls.Sum(x => x.Length), 3);
            }
        }

        // ---------------- ví dụ cụ thể và lỗi ----------------

        [Fact]
        public void TwoRooms_Clear_ShareOneInteriorWall_AndOuterWallsMerge()
        {
            // Hai phòng 3000 × 4000 thông thuỷ cách nhau 200 (tường trong 200); tường ngoài 300.
            var rooms = new[]
            {
                new LayoutRoom("A", 0, 0, 3000, 4000),
                new LayoutRoom("B", 3200, 0, 3000, 4000),
            };
            LayoutResult result = RoomLayoutGeometry.Compute(rooms, LayoutBasis.Clear, Te, Ti);
            Assert.Equal(5, result.Walls.Count); // trên, dưới (mỗi cạnh gộp qua hai phòng), trái, phải, giữa
            Assert.Equal(4, result.ExteriorCount);
            LayoutWall middle = Assert.Single(result.Walls, w => !w.Exterior);
            Assert.Equal(3100, middle.Start.X, 6);
            Assert.Equal(3100, middle.End.X, 6);
            Assert.Equal(4300, Math.Abs(middle.End.Y - middle.Start.Y), 6); // từ tim tường ngoài dưới tới tim tường ngoài trên: 4000 + 300
            Assert.Equal(new[] { 0, 1 }, middle.Rooms.OrderBy(x => x));
            Assert.Equal(-150, result.Rooms[0].MinX, 6);
            Assert.Equal(6350, result.Rooms[1].MaxX, 6);
        }

        [Fact]
        public void ExteriorWalls_AreDrawnSoTheHouseIsOnTheRight()
        {
            LayoutResult result = RoomLayoutGeometry.Compute(new[] { new LayoutRoom("A", 0, 0, 4000, 3000) }, LayoutBasis.Axis, Te, Ti);
            Assert.Equal(4, result.Walls.Count);
            foreach (LayoutWall wall in result.Walls)
            {
                // Tâm phòng nằm bên phải chiều vẽ: tích có hướng (cuối − đầu) × (tâm − đầu) < 0.
                XY centre = result.Rooms[0].Center;
                double cross = ((wall.End.X - wall.Start.X) * (centre.Y - wall.Start.Y)) - ((wall.End.Y - wall.Start.Y) * (centre.X - wall.Start.X));
                Assert.True(cross < 0, wall.Start + "→" + wall.End);
            }
        }

        [Fact]
        public void RoomsThatOverlap_AreRefused_NamingBoth()
        {
            ToolException e = Assert.Throws<ToolException>(() => RoomLayoutGeometry.Compute(new[]
            {
                new LayoutRoom("A", 0, 0, 3000, 3000), new LayoutRoom("B", 2000, 1000, 3000, 3000),
            }, LayoutBasis.Axis, Te, Ti));
            Assert.Contains("\"A\"", e.Message);
            Assert.Contains("\"B\"", e.Message);
            Assert.Contains("overlap", e.Message);
        }

        [Fact]
        public void Clear_RoomsTooCloseForTheWall_AreRefused_WithTheWayOut()
        {
            ToolException e = Assert.Throws<ToolException>(() => RoomLayoutGeometry.Compute(new[]
            {
                new LayoutRoom("A", 0, 0, 3000, 3000), new LayoutRoom("B", 3000, 0, 3000, 3000), // sát nhau: không chừa chỗ cho tường
            }, LayoutBasis.Clear, Te, Ti));
            Assert.Contains("200", e.Message);
            Assert.Contains("axis", e.Message);
        }

        [Fact]
        public void DuplicateNames_AndTinyRooms_AreRefused()
        {
            Assert.Contains("unique", Assert.Throws<ToolException>(() => RoomLayoutGeometry.Compute(new[]
            {
                new LayoutRoom("A", 0, 0, 3000, 3000), new LayoutRoom("a", 4000, 0, 3000, 3000),
            }, LayoutBasis.Axis, Te, Ti)).Message);
            Assert.Contains("at least", Assert.Throws<ToolException>(() => RoomLayoutGeometry.Compute(new[]
            {
                new LayoutRoom("A", 0, 0, 100, 3000),
            }, LayoutBasis.Axis, Te, Ti)).Message);
        }

        [Fact]
        public void ToleranceMerges_SnapsEdgesWithinFiveMillimetres()
        {
            LayoutResult result = RoomLayoutGeometry.Compute(new[]
            {
                new LayoutRoom("A", 0, 0, 3000, 3000), new LayoutRoom("B", 3003, 0, 3000, 3000), // lệch 3 mm: vẫn là một tường chung
            }, LayoutBasis.Axis, Te, Ti);
            Assert.Single(result.Walls, w => !w.Exterior);
        }

        [Fact]
        public void LShapedBoundary_TeeJunctionsSplitInteriorWalls_ByRoomPair()
        {
            // Phòng lớn ở trên, hai phòng nhỏ ở dưới: tường giữa hai phòng nhỏ kết thúc chữ T vào tường ngăn với phòng trên.
            LayoutResult result = RoomLayoutGeometry.Compute(new[]
            {
                new LayoutRoom("Top", 0, 4000, 8000, 3000),
                new LayoutRoom("L", 0, 0, 4000, 4000),
                new LayoutRoom("R", 4000, 0, 4000, 4000),
            }, LayoutBasis.Axis, Te, Ti);
            Assert.Equal(4, result.ExteriorCount);
            Assert.Equal(3, result.InteriorCount); // Top|L, Top|R, L|R
            Assert.Equal(4000 + 4000 + 4000, result.Walls.Where(w => !w.Exterior).Sum(w => w.Length), 6);
        }

        // ---------------- hình học quanh phòng ----------------

        [Fact]
        public void GridIntersection_FindsTheCrossing_AndRefusesParallelGrids()
        {
            XY? cross = RoomSideGeometry.GridIntersection(new XY(0, 0), new XY(10, 0), new XY(3, -5), new XY(3, 5));
            Assert.NotNull(cross);
            Assert.Equal(3, cross!.Value.X, 9);
            Assert.Equal(0, cross.Value.Y, 9);
            Assert.Null(RoomSideGeometry.GridIntersection(new XY(0, 0), new XY(10, 0), new XY(0, 5), new XY(10, 5)));
            XY? skew = RoomSideGeometry.GridIntersection(new XY(0, 0), new XY(10, 10), new XY(0, 10), new XY(10, 0));
            Assert.Equal(5, skew!.Value.X, 9);
            Assert.Equal(5, skew.Value.Y, 9);
        }

        [Fact]
        public void SimplifyPolygon_DropsCollinearVertices_AndCapsThePointCount()
        {
            var square = new[] { new XY(0, 0), new XY(5, 0), new XY(10, 0), new XY(10, 10), new XY(0, 10) };
            List<XY> simple = RoomSideGeometry.SimplifyPolygon(square, 10, out bool cut);
            Assert.Equal(4, simple.Count);
            Assert.False(cut);
            List<XY> capped = RoomSideGeometry.SimplifyPolygon(square, 3, out bool truncated);
            Assert.Equal(3, capped.Count);
            Assert.True(truncated);
        }

        // ---------------- trợ giúp ----------------

        private sealed class EdgeLine
        {
            public XY A;
            public XY B;
            public double Length => A.DistanceTo(B);
        }

        private static IEnumerable<EdgeLine> Edges((double X0, double Y0, double X1, double Y1) c)
        {
            yield return new EdgeLine { A = new XY(c.X0, c.Y0), B = new XY(c.X1, c.Y0) };
            yield return new EdgeLine { A = new XY(c.X1, c.Y0), B = new XY(c.X1, c.Y1) };
            yield return new EdgeLine { A = new XY(c.X1, c.Y1), B = new XY(c.X0, c.Y1) };
            yield return new EdgeLine { A = new XY(c.X0, c.Y1), B = new XY(c.X0, c.Y0) };
        }

        private static double Overlap(LayoutWall wall, EdgeLine edge)
        {
            bool edgeHorizontal = Math.Abs(edge.A.Y - edge.B.Y) < Eps;
            if (edgeHorizontal != wall.IsHorizontal)
            {
                return 0;
            }

            if (edgeHorizontal)
            {
                if (Math.Abs(wall.Start.Y - edge.A.Y) > 1e-3)
                {
                    return 0;
                }

                return Math.Max(0, Math.Min(Math.Max(wall.Start.X, wall.End.X), Math.Max(edge.A.X, edge.B.X)) - Math.Max(Math.Min(wall.Start.X, wall.End.X), Math.Min(edge.A.X, edge.B.X)));
            }

            if (Math.Abs(wall.Start.X - edge.A.X) > 1e-3)
            {
                return 0;
            }

            return Math.Max(0, Math.Min(Math.Max(wall.Start.Y, wall.End.Y), Math.Max(edge.A.Y, edge.B.Y)) - Math.Max(Math.Min(wall.Start.Y, wall.End.Y), Math.Min(edge.A.Y, edge.B.Y)));
        }

        private static bool SameLine(LayoutWall a, LayoutWall b) => a.IsHorizontal ? Math.Abs(a.Start.Y - b.Start.Y) < 1e-3 : Math.Abs(a.Start.X - b.Start.X) < 1e-3;

        private static double OverlapLength(LayoutWall a, LayoutWall b)
        {
            double a0 = a.IsHorizontal ? Math.Min(a.Start.X, a.End.X) : Math.Min(a.Start.Y, a.End.Y);
            double a1 = a.IsHorizontal ? Math.Max(a.Start.X, a.End.X) : Math.Max(a.Start.Y, a.End.Y);
            double b0 = b.IsHorizontal ? Math.Min(b.Start.X, b.End.X) : Math.Min(b.Start.Y, b.End.Y);
            double b1 = b.IsHorizontal ? Math.Max(b.Start.X, b.End.X) : Math.Max(b.Start.Y, b.End.Y);
            return Math.Max(0, Math.Min(a1, b1) - Math.Max(a0, b0));
        }
    }
}
