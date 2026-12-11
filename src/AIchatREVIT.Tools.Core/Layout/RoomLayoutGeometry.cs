using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Một phòng chữ nhật khách khai cho <c>create_room_layout</c>, đơn vị mm.</summary>
    public sealed class LayoutRoom
    {
        public LayoutRoom(string name, double x, double y, double width, double height)
        {
            Name = name;
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public string Name { get; }

        /// <summary>Góc dưới trái (x nhỏ nhất, y nhỏ nhất).</summary>
        public double X { get; }

        public double Y { get; }

        public double Width { get; }

        public double Height { get; }
    }

    /// <summary>Cách hiểu kích thước phòng: thông thuỷ (mép trong tường) hay theo tim tường.</summary>
    public enum LayoutBasis
    {
        /// <summary>Hình chữ nhật khai là phần trống bên trong (mép hoàn thiện). Hai phòng chung tường cách nhau đúng một bề dày tường trong.</summary>
        Clear,

        /// <summary>Hình chữ nhật khai bị bao bởi tim các tường; hai phòng chung tường thì cạnh khai trùng nhau.</summary>
        Axis,
    }

    /// <summary>Hình chữ nhật theo tim tường của một phòng sau khi tính (mm).</summary>
    public sealed class LayoutAxisRect
    {
        internal LayoutAxisRect(string name, double minX, double minY, double maxX, double maxY)
        {
            Name = name;
            MinX = minX;
            MinY = minY;
            MaxX = maxX;
            MaxY = maxY;
        }

        public string Name { get; }

        public double MinX { get; }

        public double MinY { get; }

        public double MaxX { get; }

        public double MaxY { get; }

        public double Area => (MaxX - MinX) * (MaxY - MinY);

        public XY Center => new XY((MinX + MaxX) / 2, (MinY + MaxY) / 2);

        /// <summary>Bốn góc ngược chiều kim đồng hồ.</summary>
        public IReadOnlyList<XY> Corners => new[] { new XY(MinX, MinY), new XY(MaxX, MinY), new XY(MaxX, MaxY), new XY(MinX, MaxY) };
    }

    /// <summary>Một đoạn tường tính được: tường ngoài (một phía có phòng) hoặc tường trong (hai phòng hai phía).</summary>
    public sealed class LayoutWall
    {
        internal LayoutWall(XY start, XY end, bool exterior, int roomA, int? roomB)
        {
            Start = start;
            End = end;
            Exterior = exterior;
            RoomA = roomA;
            RoomB = roomB;
        }

        public XY Start { get; }

        public XY End { get; }

        /// <summary>Chỉ một phía có phòng (hoặc phía kia là phòng khác nhưng ngoài kết nối). Tường ngoài vẽ sao cho nhà nằm bên PHẢI chiều vẽ.</summary>
        public bool Exterior { get; }

        /// <summary>Chỉ số phòng (theo danh sách khai) ở một phía; với tường ngoài là phòng đầu tiên gặp.</summary>
        public int RoomA { get; }

        /// <summary>Chỉ số phòng ở phía bên kia; null với tường ngoài.</summary>
        public int? RoomB { get; }

        /// <summary>Chỉ số các phòng áp vào tường này (tường ngoài gộp nhiều phòng nối nhau thì có nhiều chỉ số).</summary>
        public IReadOnlyList<int> Rooms { get; internal set; } = new int[0];

        public double Length => Start.DistanceTo(End);

        public bool IsHorizontal => Math.Abs(Start.Y - End.Y) <= Math.Abs(Start.X - End.X);
    }

    /// <summary>Kết quả <see cref="RoomLayoutGeometry.Compute"/>.</summary>
    public sealed class LayoutResult
    {
        internal LayoutResult(IReadOnlyList<LayoutAxisRect> rooms, IReadOnlyList<LayoutWall> walls, IReadOnlyList<string> warnings)
        {
            Rooms = rooms;
            Walls = walls;
            Warnings = warnings;
        }

        /// <summary>Hình chữ nhật theo tim tường của từng phòng, cùng thứ tự với danh sách khai.</summary>
        public IReadOnlyList<LayoutAxisRect> Rooms { get; }

        public IReadOnlyList<LayoutWall> Walls { get; }

        /// <summary>Điều khách nên biết nhưng không chặn việc dựng.</summary>
        public IReadOnlyList<string> Warnings { get; }

        public int ExteriorCount => Walls.Count(w => w.Exterior);

        public int InteriorCount => Walls.Count(w => !w.Exterior);
    }

    /// <summary>
    /// Đợt LV1, luồng L2: hình học thuần của <c>create_room_layout</c> (không Revit, đơn vị mm). Từ danh sách phòng chữ nhật tính ra các
    /// đoạn tường theo tim: tường chung giữa hai phòng chỉ có MỘT đoạn (gộp, dung sai <see cref="ToolLimits.LayoutToleranceMm"/>), phần
    /// tiếp giáp ngoài là tường ngoài, tường ngoài nối tiếp thẳng hàng được gộp thành một đoạn. Phòng chồng nhau, hai phòng sát nhau
    /// không chừa chỗ cho tường thì báo lỗi nói rõ bằng chữ cho Claude sửa.
    /// </summary>
    public static class RoomLayoutGeometry
    {
        private sealed class Edge
        {
            public double Line;     // toạ độ cố định của cạnh (y với cạnh ngang, x với cạnh dọc)
            public double From;     // đầu nhỏ của đoạn theo phương chạy
            public double To;
            public int Room;
            public int Side;        // +1: phòng nằm phía lớn hơn của đường (trên / phải); -1: phía nhỏ hơn (dưới / trái)
        }

        /// <summary>
        /// Tính tường từ danh sách phòng. <paramref name="exteriorThicknessMm"/> / <paramref name="interiorThicknessMm"/>: bề dày hai
        /// loại tường (dùng khi <paramref name="basis"/> là <see cref="LayoutBasis.Clear"/> để dời tim tường ra khỏi mép trong).
        /// </summary>
        public static LayoutResult Compute(IReadOnlyList<LayoutRoom> rooms, LayoutBasis basis, double exteriorThicknessMm, double interiorThicknessMm)
        {
            if (rooms == null || rooms.Count == 0)
            {
                throw new ArgumentException("At least one room is needed.", nameof(rooms));
            }

            double tol = ToolLimits.LayoutToleranceMm;
            var warnings = new List<string>();
            for (int i = 0; i < rooms.Count; i++)
            {
                LayoutRoom r = rooms[i];
                if (r.Width < ToolLimits.MinRoomSideMm || r.Height < ToolLimits.MinRoomSideMm)
                {
                    throw new ToolException(Path(i) + ": room \"" + r.Name + "\" is " + Text(r.Width) + " x " + Text(r.Height) + " mm; each side must be at least "
                        + Text(ToolLimits.MinRoomSideMm) + " mm. Nothing was changed.");
                }
            }

            for (int i = 0; i < rooms.Count; i++)
            {
                for (int j = i + 1; j < rooms.Count; j++)
                {
                    if (string.Equals(rooms[i].Name, rooms[j].Name, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new ToolException("Invalid arguments: " + Path(j) + ".name \"" + rooms[j].Name + "\" is also used by " + Path(i)
                            + ". Room names must be unique (other commands find rooms by name). Nothing was changed.");
                    }
                }
            }

            // Hình chữ nhật theo tim tường.
            var axis = new double[rooms.Count][];
            if (basis == LayoutBasis.Axis)
            {
                for (int i = 0; i < rooms.Count; i++)
                {
                    axis[i] = new[] { rooms[i].X, rooms[i].Y, rooms[i].X + rooms[i].Width, rooms[i].Y + rooms[i].Height };
                }
            }
            else
            {
                axis = ClearToAxis(rooms, exteriorThicknessMm, interiorThicknessMm, warnings);
            }

            // Phòng không được chồng lên nhau (phần chung có diện tích dương quá dung sai).
            for (int i = 0; i < rooms.Count; i++)
            {
                for (int j = i + 1; j < rooms.Count; j++)
                {
                    double overlapX = Math.Min(axis[i][2], axis[j][2]) - Math.Max(axis[i][0], axis[j][0]);
                    double overlapY = Math.Min(axis[i][3], axis[j][3]) - Math.Max(axis[i][1], axis[j][1]);
                    if (overlapX > tol && overlapY > tol)
                    {
                        throw new ToolException("Rooms \"" + rooms[i].Name + "\" and \"" + rooms[j].Name + "\" overlap by " + Text(overlapX) + " x " + Text(overlapY)
                            + " mm. Rooms may share a wall but not an area: fix the x_mm / y_mm / w_mm / h_mm of one of them. Nothing was changed.");
                    }
                }
            }

            var rects = new List<LayoutAxisRect>();
            for (int i = 0; i < rooms.Count; i++)
            {
                rects.Add(new LayoutAxisRect(rooms[i].Name, axis[i][0], axis[i][1], axis[i][2], axis[i][3]));
            }

            // Cạnh ngang (y cố định, chạy theo x) và cạnh dọc (x cố định, chạy theo y).
            var horizontal = new List<Edge>();
            var vertical = new List<Edge>();
            for (int i = 0; i < rooms.Count; i++)
            {
                double[] a = axis[i];
                horizontal.Add(new Edge { Line = a[1], From = a[0], To = a[2], Room = i, Side = +1 });
                horizontal.Add(new Edge { Line = a[3], From = a[0], To = a[2], Room = i, Side = -1 });
                vertical.Add(new Edge { Line = a[0], From = a[1], To = a[3], Room = i, Side = +1 });
                vertical.Add(new Edge { Line = a[2], From = a[1], To = a[3], Room = i, Side = -1 });
            }

            var walls = new List<LayoutWall>();
            AddWalls(horizontal, true, rooms, walls, tol);
            AddWalls(vertical, false, rooms, walls, tol);
            return new LayoutResult(rects, walls, warnings);
        }

        private static double[][] ClearToAxis(IReadOnlyList<LayoutRoom> rooms, double te, double ti, List<string> warnings)
        {
            double tol = ToolLimits.LayoutToleranceMm;
            int n = rooms.Count;
            var result = new double[n][];
            for (int i = 0; i < n; i++)
            {
                LayoutRoom r = rooms[i];
                result[i] = new[] { r.X, r.Y, r.X + r.Width, r.Y + r.Height };
            }

            // Mỗi cạnh của mỗi phòng: tìm phòng đối diện cùng đoạn chạy; khe đúng một bề dày tường trong thì tim ở giữa khe.
            // Chỉ số cạnh: 0 trái, 1 dưới, 2 phải, 3 trên. Vị trí tim mỗi cạnh được tính một lần, từ dữ liệu khai (không từ kết quả dở).
            var shift = new double[n, 4];
            var shared = new bool[n, 4];
            for (int i = 0; i < n; i++)
            {
                LayoutRoom a = rooms[i];
                for (int side = 0; side < 4; side++)
                {
                    bool isVertical = side == 0 || side == 2;
                    bool positive = side == 2 || side == 3;
                    double edge = isVertical ? (positive ? a.X + a.Width : a.X) : (positive ? a.Y + a.Height : a.Y);
                    double spanFrom = isVertical ? a.Y : a.X;
                    double spanTo = isVertical ? a.Y + a.Height : a.X + a.Width;
                    double bestGap = double.MaxValue;
                    int bestRoom = -1;
                    for (int j = 0; j < n; j++)
                    {
                        if (j == i)
                        {
                            continue;
                        }

                        LayoutRoom b = rooms[j];
                        double otherEdge = isVertical ? (positive ? b.X : b.X + b.Width) : (positive ? b.Y : b.Y + b.Height);
                        double gap = positive ? otherEdge - edge : edge - otherEdge;
                        double bFrom = isVertical ? b.Y : b.X;
                        double bTo = isVertical ? b.Y + b.Height : b.X + b.Width;
                        double overlap = Math.Min(spanTo, bTo) - Math.Max(spanFrom, bFrom);
                        if (overlap > tol && gap >= -tol && gap < bestGap)
                        {
                            bestGap = gap;
                            bestRoom = j;
                        }
                    }

                    if (bestRoom >= 0 && bestGap < ti - tol)
                    {
                        throw new ToolException("Rooms \"" + a.Name + "\" and \"" + rooms[bestRoom].Name + "\" are only " + Text(Math.Max(0, bestGap)) + " mm apart, but the wall between them is "
                            + Text(ti) + " mm thick (interior_type). With size_basis \"clear\" the rooms' x_mm / y_mm / w_mm / h_mm are the empty space inside, so leave a gap of "
                            + Text(ti) + " mm between them, or pass size_basis \"axis\" to give the wall centre lines instead. Nothing was changed.");
                    }

                    if (bestRoom >= 0 && bestGap <= ti + tol)
                    {
                        shared[i, side] = true;
                        shift[i, side] = bestGap / 2; // tim ở giữa khe
                    }
                    else
                    {
                        shift[i, side] = te / 2;
                    }
                }
            }

            double maxIntrusion = 0;
            for (int i = 0; i < n; i++)
            {
                double[] r = result[i];
                r[0] -= shift[i, 0];
                r[1] -= shift[i, 1];
                r[2] += shift[i, 2];
                r[3] += shift[i, 3];
            }

            // Mép trong thật = tim − nửa bề dày của tường đặt ở đó. Cạnh dùng chung tường trong mà một phần của nó nhìn ra ngoài (phòng bên kia ngắn hơn)
            // thì phần đó vẫn là tường ngoài đặt theo tim tường trong: phòng hẹp đi một chút.
            for (int i = 0; i < n; i++)
            {
                for (int side = 0; side < 4; side++)
                {
                    if (shared[i, side] && te > ti + 0.01)
                    {
                        maxIntrusion = Math.Max(maxIntrusion, (te - ti) / 2);
                    }
                }
            }

            if (maxIntrusion > tol && AnyMixedSide(rooms, shared))
            {
                warnings.Add("A side of a room is shared with another room over only part of its length; the exterior part of that side sits on the interior wall's line, so the room "
                    + "is up to " + Text(maxIntrusion) + " mm narrower there than asked. Make shared walls span the whole side if exact clear sizes matter.");
            }

            return result;
        }

        private static bool AnyMixedSide(IReadOnlyList<LayoutRoom> rooms, bool[,] shared)
        {
            double tol = ToolLimits.LayoutToleranceMm;
            for (int i = 0; i < rooms.Count; i++)
            {
                LayoutRoom a = rooms[i];
                for (int side = 0; side < 4; side++)
                {
                    if (!shared[i, side])
                    {
                        continue;
                    }

                    bool isVertical = side == 0 || side == 2;
                    bool positive = side == 2 || side == 3;
                    double spanFrom = isVertical ? a.Y : a.X;
                    double spanTo = isVertical ? a.Y + a.Height : a.X + a.Width;
                    double covered = 0;
                    var spans = new List<double[]>();
                    for (int j = 0; j < rooms.Count; j++)
                    {
                        if (j == i)
                        {
                            continue;
                        }

                        LayoutRoom b = rooms[j];
                        double edge = isVertical ? (positive ? a.X + a.Width : a.X) : (positive ? a.Y + a.Height : a.Y);
                        double otherEdge = isVertical ? (positive ? b.X : b.X + b.Width) : (positive ? b.Y : b.Y + b.Height);
                        double gap = positive ? otherEdge - edge : edge - otherEdge;
                        if (gap < -tol || gap > 1e6)
                        {
                            continue;
                        }

                        double bFrom = isVertical ? b.Y : b.X;
                        double bTo = isVertical ? b.Y + b.Height : b.X + b.Width;
                        double from = Math.Max(spanFrom, bFrom);
                        double to = Math.Min(spanTo, bTo);
                        if (to - from > tol)
                        {
                            spans.Add(new[] { from, to });
                        }
                    }

                    foreach (double[] span in spans.OrderBy(s => s[0]))
                    {
                        covered += span[1] - span[0];
                    }

                    if (covered < (spanTo - spanFrom) - tol)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Từ các cạnh phòng (cùng phương) dựng các đoạn tường: gom cạnh theo đường (dung sai), cắt đường tại mọi đầu mút, mỗi khoảng
        /// ngắn có một hoặc hai phòng hai phía; gộp các khoảng liền nhau cùng loại.
        /// </summary>
        private static void AddWalls(List<Edge> edges, bool horizontal, IReadOnlyList<LayoutRoom> rooms, List<LayoutWall> walls, double tol)
        {
            foreach (List<Edge> line in ClusterLines(edges, tol))
            {
                double lineValue = line.Average(e => e.Line);
                var cuts = new List<double>();
                foreach (Edge e in line)
                {
                    cuts.Add(e.From);
                    cuts.Add(e.To);
                }

                List<double> points = SnapSorted(cuts, tol);
                var pieces = new List<(double From, double To, int Above, int Below)>();
                for (int k = 0; k + 1 < points.Count; k++)
                {
                    double a = points[k];
                    double b = points[k + 1];
                    int above = -1;
                    int below = -1;
                    foreach (Edge e in line)
                    {
                        if (e.From <= a + tol && e.To >= b - tol)
                        {
                            if (e.Side > 0)
                            {
                                if (above >= 0)
                                {
                                    throw new ToolException("Rooms \"" + rooms[above].Name + "\" and \"" + rooms[e.Room].Name + "\" lie on the same side of one wall line. Fix the room positions. Nothing was changed.");
                                }

                                above = e.Room;
                            }
                            else
                            {
                                if (below >= 0)
                                {
                                    throw new ToolException("Rooms \"" + rooms[below].Name + "\" and \"" + rooms[e.Room].Name + "\" lie on the same side of one wall line. Fix the room positions. Nothing was changed.");
                                }

                                below = e.Room;
                            }
                        }
                    }

                    if (above >= 0 || below >= 0)
                    {
                        pieces.Add((a, b, above, below));
                    }
                }

                // Gộp các khoảng liền nhau: tường trong cùng cặp phòng; tường ngoài cùng phía (cùng là "phòng ở trên" hoặc cùng "phòng ở dưới").
                int index = 0;
                while (index < pieces.Count)
                {
                    var first = pieces[index];
                    bool exterior = first.Above < 0 || first.Below < 0;
                    int end = index;
                    var roomSet = new List<int>();
                    AddRoom(roomSet, first.Above);
                    AddRoom(roomSet, first.Below);
                    while (end + 1 < pieces.Count)
                    {
                        var next = pieces[end + 1];
                        bool contiguous = Math.Abs(next.From - pieces[end].To) <= tol;
                        bool nextExterior = next.Above < 0 || next.Below < 0;
                        bool sameKind = exterior
                            ? nextExterior && ((first.Above >= 0) == (next.Above >= 0))
                            : !nextExterior && next.Above == first.Above && next.Below == first.Below;
                        if (!contiguous || !sameKind)
                        {
                            break;
                        }

                        AddRoom(roomSet, next.Above);
                        AddRoom(roomSet, next.Below);
                        end++;
                    }

                    double from = pieces[index].From;
                    double to = pieces[end].To;
                    bool roomAbove = first.Above >= 0;
                    walls.Add(MakeWall(horizontal, lineValue, from, to, exterior, roomAbove, first.Above, first.Below, roomSet));
                    index = end + 1;
                }
            }
        }

        private static void AddRoom(List<int> set, int room)
        {
            if (room >= 0 && !set.Contains(room))
            {
                set.Add(room);
            }
        }

        private static LayoutWall MakeWall(bool horizontal, double line, double from, double to, bool exterior, bool roomIsPositiveSide, int above, int below, List<int> roomSet)
        {
            XY start;
            XY end;
            if (horizontal)
            {
                // Tường ngoài vẽ sao cho nhà ở bên phải chiều vẽ (đi theo chiều kim đồng hồ quanh nhà, phía ngoài ở bên trái):
                // phòng ở trên đường → vẽ từ phải sang trái; phòng ở dưới đường → từ trái sang phải. Tường trong: trái sang phải.
                bool reverse = exterior && roomIsPositiveSide;
                start = reverse ? new XY(to, line) : new XY(from, line);
                end = reverse ? new XY(from, line) : new XY(to, line);
            }
            else
            {
                // Phòng ở phía lớn (bên phải đường dọc) → vẽ từ dưới lên; phòng ở phía nhỏ (bên trái) → từ trên xuống.
                bool reverse = exterior && !roomIsPositiveSide;
                start = reverse ? new XY(line, to) : new XY(line, from);
                end = reverse ? new XY(line, from) : new XY(line, to);
            }

            int a = above >= 0 ? above : below;
            int? b = exterior ? (int?)null : (above >= 0 && below >= 0 ? below : (int?)null);
            return new LayoutWall(start, end, exterior, a, b) { Rooms = roomSet.ToArray() };
        }

        private static List<List<Edge>> ClusterLines(List<Edge> edges, double tol)
        {
            var clusters = new List<List<Edge>>();
            foreach (Edge e in edges.OrderBy(x => x.Line))
            {
                List<Edge>? last = clusters.Count > 0 ? clusters[clusters.Count - 1] : null;
                if (last != null && Math.Abs(e.Line - last[0].Line) <= tol)
                {
                    last.Add(e);
                }
                else
                {
                    clusters.Add(new List<Edge> { e });
                }
            }

            return clusters;
        }

        private static List<double> SnapSorted(List<double> values, double tol)
        {
            var result = new List<double>();
            foreach (double v in values.OrderBy(x => x))
            {
                if (result.Count > 0 && Math.Abs(v - result[result.Count - 1]) <= tol)
                {
                    continue;
                }

                result.Add(v);
            }

            return result;
        }

        private static string Path(int index) => "rooms[" + index.ToString(CultureInfo.InvariantCulture) + "]";

        private static string Text(double value) => ToolContext.Text(value);
    }
}
