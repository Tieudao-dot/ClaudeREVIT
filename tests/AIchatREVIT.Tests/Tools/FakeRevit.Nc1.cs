using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt nâng cấp N1: phần giả của xoay, mirror, lỗ mở, phòng (cài phần <see cref="IRevitBackend"/> / <see cref="IRevitWriter"/>
    /// khai ở <c>Backend.Nc1.cs</c>). Đọc gọi <c>Touch</c> đầu tiên, ghi gọi <c>WriteOp</c> đầu tiên.
    /// <para>
    /// Phòng giả: phần tử nhóm "Rooms" (không hiện trong <c>list_elements</c>), <see cref="FakeElement.Start"/> là điểm đặt,
    /// <see cref="FakeElement.Boundary"/> là vùng kín Revit giả tìm được từ đường định vị các tường cùng tầng (đường bao rỗng =
    /// phòng không kín), số phòng ở <c>Extra["nc1.number"]</c>, phòng chưa đặt có <c>Extra["nc1.unplaced"] = true</c>. Vùng kín
    /// tính bằng cách dựng đồ thị phẳng từ các đoạn tường (cắt nhau ở giao điểm và chỗ chữ T) rồi lần các mặt; phòng nằm trong
    /// mặt nhỏ nhất chứa điểm. Revit thật đo tới mặt hoàn thiện của tường; bản giả đo tới tim tường.
    /// </para>
    /// <para>
    /// Cờ cho test (đặt trong <see cref="FakeElement.Extra"/> trước khi gọi lệnh): <c>nc1.curved</c> (tường / trục cong),
    /// <c>nc1.stacked</c> (tường xếp chồng), <c>nc1.viewSpecific</c> (ghi chú của một view), <c>nc1.cannotMirror</c>,
    /// <c>nc1.mirrorCopiesAnyway</c> (lật tại chỗ mà Revit lại tạo bản sao; bước test N1).
    /// </para>
    /// </summary>
    internal sealed partial class FakeRevit
    {
        public const string Nc1RoomCategory = "Rooms";

        /// <summary>Đơn vị nội bộ giả → mm (cho test so vị trí).</summary>
        public double Nc1ToMm(double internalLength) => internalLength / FakeUnits.Length;

        public IReadOnlyList<Nc1RoomInfo> Nc1ListRooms()
        {
            Touch("Nc1ListRooms");
            return ElementsOf(Nc1RoomCategory).Select(Nc1RoomInfoOf).ToList();
        }

        public Nc1RoomInfo? Nc1RoomAt(long levelId, XY point)
        {
            Touch("Nc1RoomAt");
            FakeElement? room = Nc1PlacedRoomAt(levelId, point);
            return room == null ? null : Nc1RoomInfoOf(room);
        }

        public Nc1PlanBox? Nc1PlanBounds(IReadOnlyList<long> ids)
        {
            Touch("Nc1PlanBounds");
            List<XY> points = ids.Select(Find).Where(e => e != null).SelectMany(e => Nc1Points(e!)).ToList();
            return points.Count == 0 ? null
                : new Nc1PlanBox(new XY(points.Min(p => p.X), points.Min(p => p.Y)), new XY(points.Max(p => p.X), points.Max(p => p.Y)));
        }

        public Nc1GridAxis? Nc1FindGrid(string name)
        {
            Touch("Nc1FindGrid");
            FakeElement? grid = ElementsOf("Grids").FirstOrDefault(g => string.Equals(g.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
            return grid == null ? null : new Nc1GridAxis(grid.Name, grid.Start, grid.End, !Nc1Flag(grid, "nc1.curved"));
        }

        public string? Nc1MirrorProblem(IReadOnlyList<long> ids)
        {
            Touch("Nc1MirrorProblem");
            List<FakeElement> elements = ids.Select(Find).Where(e => e != null).Select(e => e!).ToList();
            int viewOnly = elements.Count(e => Nc1Flag(e, "nc1.viewSpecific"));
            if (viewOnly > 0 && viewOnly < elements.Count)
            {
                return "These elements belong to one view only (annotation) and cannot be mirrored together with model elements.";
            }

            return elements.Any(e => Nc1Flag(e, "nc1.cannotMirror")) ? "Revit cannot mirror this set of elements." : null;
        }

        public Nc1OpeningHost? Nc1DescribeHost(long id)
        {
            Touch("Nc1DescribeHost");
            FakeElement? element = Find(id);
            if (element == null)
            {
                return null;
            }

            Nc1HostKind kind = element.IsType ? Nc1HostKind.Other
                : element.Category == "Walls" ? Nc1HostKind.Wall
                : element.Category == "Floors" ? Nc1HostKind.Floor
                : element.Category == "Roofs" ? Nc1HostKind.Roof
                : element.Category == "Ceilings" ? Nc1HostKind.Ceiling
                : Nc1HostKind.Other;
            var host = new Nc1OpeningHost(element.Id, kind, element.Category, element.Name);
            if (kind == Nc1HostKind.Wall)
            {
                host.Start = element.Start;
                host.End = element.End;
                host.IsStraightWall = !Nc1Flag(element, "nc1.curved");
                host.IsStacked = Nc1Flag(element, "nc1.stacked");
                host.Height = element.Value > 0 ? element.Value
                    : element.Params.TryGetValue("Unconnected Height", out FakeParam? height) && height.Value is double h ? h : 0;
            }

            return host;
        }

        public void Nc1Rotate(IReadOnlyList<long> ids, XY center, double angle)
        {
            WriteOp();
            double radians = angle / FakeUnits.Angle * Math.PI / 180;
            foreach (FakeElement element in Nc1WithHosted(ids))
            {
                if (element.Pinned)
                {
                    throw new ToolException("Revit giả: phần tử " + element.Id + " bị ghim.");
                }

                Nc1Transform(element, p => Nc1RotatePoint(p, center, radians));
                element.Extra["nc1.rotation"] = (element.Extra.TryGetValue("nc1.rotation", out object? old) && old is double before ? before : 0) + angle;
            }
        }

        public IReadOnlyList<long> Nc1Mirror(IReadOnlyList<long> ids, XY axisStart, XY axisEnd, bool keepOriginal)
        {
            WriteOp();
            List<FakeElement> sources = Nc1WithHosted(ids);

            // Cờ thử của bước test N1: Revit "lật tại chỗ" mà lại tạo bản sao (giữ bản gốc) — lớp lệnh phải rollback.
            bool copiesAnyway = sources.Any(e => Nc1Flag(e, "nc1.mirrorCopiesAnyway"));
            if (!keepOriginal && !copiesAnyway)
            {
                foreach (FakeElement element in sources)
                {
                    if (element.Pinned)
                    {
                        throw new ToolException("Revit giả: phần tử " + element.Id + " bị ghim.");
                    }

                    Nc1Transform(element, p => Nc1Reflect(p, axisStart, axisEnd));
                    element.Extra["nc1.mirrored"] = !Nc1Flag(element, "nc1.mirrored");
                }

                return new long[0];
            }

            var map = new Dictionary<long, long>();
            var created = new List<FakeElement>();
            foreach (FakeElement source in sources)
            {
                FakeElement copy = source.Clone();
                copy.Id = NewId();
                copy.Pinned = false;
                map[source.Id] = copy.Id;
                Nc1Transform(copy, p => Nc1Reflect(p, axisStart, axisEnd));
                copy.Extra["nc1.mirrored"] = !Nc1Flag(source, "nc1.mirrored");
                created.Add(copy);
            }

            foreach (FakeElement copy in created)
            {
                if (copy.HostId.HasValue && map.TryGetValue(copy.HostId.Value, out long newHost))
                {
                    copy.HostId = newHost;
                }

                Add(copy);
            }

            return created.Select(c => c.Id).ToList();
        }

        public Nc1CreatedOpening Nc1CreateOpening(Nc1OpeningRequest request)
        {
            WriteOp();
            FakeElement opening;
            switch (request.Kind)
            {
                case Nc1OpeningKind.Shaft:
                    opening = AddElement("Shaft Openings", "Shaft Opening", Level(request.BaseLevelId).Id);
                    opening.TopLevelId = Level(request.TopLevelId).Id;
                    opening.Boundary = request.Boundary.ToList();
                    break;
                case Nc1OpeningKind.Floor:
                {
                    FakeElement host = Find(request.HostId) ?? throw new ToolException("Revit giả: không có phần tử " + request.HostId);
                    opening = AddElement(host.Category == "Roofs" ? "Roof Openings" : host.Category == "Ceilings" ? "Ceiling Openings" : "Floor Openings",
                        "Opening Cut", host.LevelId, hostId: host.Id);
                    opening.Boundary = request.Boundary.ToList();
                    break;
                }

                default:
                {
                    FakeElement wall = Find(request.HostId) ?? throw new ToolException("Revit giả: không có tường " + request.HostId);
                    double length = wall.Start.DistanceTo(wall.End);
                    XY at(double distance) => new XY(wall.Start.X + ((wall.End.X - wall.Start.X) * distance / length), wall.Start.Y + ((wall.End.Y - wall.Start.Y) * distance / length));
                    opening = AddElement("Rectangular Straight Wall Opening", "Wall Opening", wall.LevelId,
                        at(request.OffsetAlongWall - (request.Width / 2)), at(request.OffsetAlongWall + (request.Width / 2)), hostId: wall.Id);
                    opening.Value = request.Height;
                    opening.Extra["nc1.sill"] = request.Sill;
                    break;
                }
            }

            opening.InListElements = false;
            return new Nc1CreatedOpening
            {
                Id = opening.Id,
                Width = request.Kind == Nc1OpeningKind.Wall ? opening.Start.DistanceTo(opening.End) : (double?)null,
                Height = request.Kind == Nc1OpeningKind.Wall ? request.Height : (double?)null,
            };
        }

        /// <summary>
        /// Bước test N1: true thì Revit giả tạo phòng ở vùng hở với diện tích 0 (không ném lỗi), như <c>NewRoom</c> của Revit thật có
        /// thể làm; lớp lệnh phải tự bắt và rollback.
        /// </summary>
        public bool Nc1SilentOpenRooms { get; set; }

        public Nc1CreatedRoom Nc1CreateRoom(long levelId, XY point, string? name, string? number, int index)
        {
            WriteOp();
            LevelInfo level = Level(levelId);
            string where = "rooms[" + index.ToString(CultureInfo.InvariantCulture) + "].point";
            if (Nc1PlacedRoomAt(level.Id, point) is FakeElement existing)
            {
                throw new ToolException(where + " is in an area that already has room " + existing.Id + ". The whole command was rolled back; nothing was changed.");
            }

            List<XY>? region = Nc1EnclosedRegion(level.Id, point);
            if (region == null && Nc1SilentOpenRooms)
            {
                region = new List<XY>(); // như Revit thật: tạo phòng "không kín" diện tích 0 mà không báo lỗi
            }

            if (region == null)
            {
                throw new ToolException(where + " is not inside an area fully enclosed by room-bounding walls (Revit would make a room with area 0 there). "
                    + "The whole command was rolled back; nothing was changed.");
            }

            FakeElement room = AddElement(Nc1RoomCategory, string.IsNullOrEmpty(name) ? "Room" : name!, level.Id, point, point);
            room.InListElements = false;
            room.Boundary = region;
            room.Extra["nc1.number"] = string.IsNullOrEmpty(number) ? Nc1NextNumber() : number;
            Nc1RoomInfo info = Nc1RoomInfoOf(room);
            return new Nc1CreatedRoom { Id = room.Id, Name = info.Name, Number = info.Number, Area = Lv1L2ForceOpenRoomResult ? 0 : info.Area, Perimeter = info.Perimeter, Location = point };
        }

        /// <summary>Test dựng sẵn một phòng giả (kín nếu điểm nằm trong vùng kín, không kín nếu không; <paramref name="placed"/> = false: chưa đặt).</summary>
        public FakeElement Nc1AddRoom(long levelId, XY pointMm, string name, string number, bool placed = true)
        {
            XY point = new XY(Mm(pointMm.X), Mm(pointMm.Y));
            FakeElement room = AddElement(Nc1RoomCategory, name, levelId, point, point);
            room.InListElements = false;
            room.Extra["nc1.number"] = number;
            if (placed)
            {
                room.Boundary = Nc1EnclosedRegion(levelId, point) ?? new List<XY>();
            }
            else
            {
                room.Extra["nc1.unplaced"] = true;
            }

            return room;
        }

        /// <summary>Vùng kín (đa giác, đơn vị nội bộ, ngược chiều kim đồng hồ) nhỏ nhất chứa điểm, dựng từ tường cùng tầng; null nếu hở.</summary>
        public List<XY>? Nc1EnclosedRegion(long levelId, XY point, List<List<XY>>? allFaces = null)
        {
            double eps = Mm(ToolLimits.PointToleranceMm);
            List<(XY A, XY B)> segments = _elements
                .Where(e => !e.IsType && (e.Category == "Walls" || e.Category == M4RoomSeparationCategory) && e.LevelId == levelId && e.Start.DistanceTo(e.End) > eps)
                .Select(e => (e.Start, e.End))
                .ToList();

            var vertices = new List<XY>();
            int VertexOf(XY p)
            {
                for (int i = 0; i < vertices.Count; i++)
                {
                    if (vertices[i].DistanceTo(p) <= eps)
                    {
                        return i;
                    }
                }

                vertices.Add(p);
                return vertices.Count - 1;
            }

            var edges = new HashSet<(int, int)>();
            foreach ((XY a, XY b) in segments)
            {
                double length = a.DistanceTo(b);
                var cuts = new List<double> { 0, 1 };
                foreach ((XY c, XY d) in segments)
                {
                    foreach (XY end in new[] { c, d })
                    {
                        double t = Nc1Project(a, b, end);
                        if (t > 0 && t < 1 && Nc1At(a, b, t).DistanceTo(end) <= eps)
                        {
                            cuts.Add(t);
                        }
                    }

                    double rx = b.X - a.X, ry = b.Y - a.Y, sx = d.X - c.X, sy = d.Y - c.Y;
                    double denominator = (rx * sy) - (ry * sx);
                    if (Math.Abs(denominator) > 1e-12 * length * c.DistanceTo(d))
                    {
                        double t = (((c.X - a.X) * sy) - ((c.Y - a.Y) * sx)) / denominator;
                        double u = (((c.X - a.X) * ry) - ((c.Y - a.Y) * rx)) / denominator;
                        if (t > 0 && t < 1 && u >= 0 && u <= 1)
                        {
                            cuts.Add(t);
                        }
                    }
                }

                List<int> chain = cuts.OrderBy(t => t).Select(t => VertexOf(Nc1At(a, b, t))).ToList();
                for (int i = 1; i < chain.Count; i++)
                {
                    if (chain[i] != chain[i - 1])
                    {
                        edges.Add((Math.Min(chain[i], chain[i - 1]), Math.Max(chain[i], chain[i - 1])));
                    }
                }
            }

            var neighbours = Enumerable.Range(0, vertices.Count).Select(_ => new List<int>()).ToList();
            foreach ((int u, int v) in edges)
            {
                neighbours[u].Add(v);
                neighbours[v].Add(u);
            }

            // Bỏ dần đầu tường cụt (đỉnh chỉ nối một cạnh): không bao vùng nào.
            bool pruned = true;
            while (pruned)
            {
                pruned = false;
                for (int v = 0; v < vertices.Count; v++)
                {
                    if (neighbours[v].Count == 1)
                    {
                        int other = neighbours[v][0];
                        neighbours[other].Remove(v);
                        neighbours[v].Clear();
                        pruned = true;
                    }
                }
            }

            for (int v = 0; v < vertices.Count; v++)
            {
                XY origin = vertices[v];
                neighbours[v] = neighbours[v].OrderBy(w => Math.Atan2(vertices[w].Y - origin.Y, vertices[w].X - origin.X)).ToList();
            }

            // Lần các mặt: tới đỉnh v theo cạnh u→v thì đi tiếp theo cạnh liền sau (v→u) theo chiều kim đồng hồ: mặt nằm bên trái.
            var visited = new HashSet<(int, int)>();
            List<XY>? best = null;
            double bestArea = double.MaxValue;
            for (int u0 = 0; u0 < vertices.Count; u0++)
            {
                foreach (int v0 in neighbours[u0])
                {
                    if (visited.Contains((u0, v0)))
                    {
                        continue;
                    }

                    var face = new List<XY>();
                    int u = u0, v = v0;
                    while (visited.Add((u, v)))
                    {
                        face.Add(vertices[u]);
                        List<int> around = neighbours[v];
                        int back = around.IndexOf(u);
                        int next = around[(back - 1 + around.Count) % around.Count];
                        u = v;
                        v = next;
                    }

                    double area = PlanGeometry.SignedArea(face);
                    if (area > eps * eps)
                    {
                        // Đợt LV1 (L2): đỉnh đầu tiên là đỉnh thấp nhất bên trái, để cùng một vùng luôn có cùng thứ tự đỉnh (số thứ tự đỉnh
                        // trong đồ thị đổi khi có thêm tường ở nơi khác, và đổi thứ tự biên làm "Fingerprint" của phòng đổi oan).
                        int first = 0;
                        for (int k = 1; k < face.Count; k++)
                        {
                            if (face[k].X < face[first].X || (face[k].X == face[first].X && face[k].Y < face[first].Y))
                            {
                                first = k;
                            }
                        }

                        face = face.Skip(first).Concat(face.Take(first)).ToList();
                        allFaces?.Add(face);
                    }

                    if (area > eps * eps && area < bestArea && Nc1Inside(face, point))
                    {
                        best = face;
                        bestArea = area;
                    }
                }
            }

            return best;
        }

        private Nc1RoomInfo Nc1RoomInfoOf(FakeElement room)
        {
            bool placed = !Nc1Flag(room, "nc1.unplaced");
            bool enclosed = placed && room.Boundary.Count >= 3;
            return new Nc1RoomInfo(room.Id, room.Name, room.Extra.TryGetValue("nc1.number", out object? number) ? Convert.ToString(number, CultureInfo.InvariantCulture) ?? string.Empty : string.Empty)
            {
                LevelId = room.LevelId,
                LevelName = room.LevelId.HasValue ? Levels.FirstOrDefault(l => l.Id == room.LevelId.Value)?.Name : null,
                Area = enclosed ? Math.Abs(PlanGeometry.SignedArea(room.Boundary)) : 0,
                Perimeter = enclosed ? PlanGeometry.Perimeter(room.Boundary) : 0,
                Location = placed ? room.Start : (XY?)null,
                Phase = "New Construction",
            };
        }

        private FakeElement? Nc1PlacedRoomAt(long levelId, XY point) => ElementsOf(Nc1RoomCategory)
            .FirstOrDefault(r => r.LevelId == levelId && !Nc1Flag(r, "nc1.unplaced") && r.Boundary.Count >= 3 && Nc1Inside(r.Boundary, point));

        private string Nc1NextNumber()
        {
            int max = ElementsOf(Nc1RoomCategory)
                .Select(r => r.Extra.TryGetValue("nc1.number", out object? n) && int.TryParse(Convert.ToString(n, CultureInfo.InvariantCulture), out int k) ? k : 0)
                .DefaultIfEmpty(0).Max();
            return (max + 1).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Phần tử theo id cộng phần tử gắn trên chúng (cửa trên tường), mỗi phần tử một lần.</summary>
        private List<FakeElement> Nc1WithHosted(IReadOnlyList<long> ids)
        {
            var set = new HashSet<long>(ids);
            return _elements.Where(e => set.Contains(e.Id) || (e.HostId.HasValue && set.Contains(e.HostId.Value))).ToList();
        }

        private static IEnumerable<XY> Nc1Points(FakeElement element) =>
            element.Boundary.Count > 0 ? element.Boundary
            : element.Category == "Walls" || element.Category == "Grids" || element.Category == "Rectangular Straight Wall Opening" ? new[] { element.Start, element.End }
            : new[] { element.Start }; // phần tử đặt theo điểm (cột, cửa, family): End không dùng

        private static void Nc1Transform(FakeElement element, Func<XY, XY> map)
        {
            element.Start = map(element.Start);
            element.End = map(element.End);
            element.Boundary = element.Boundary.Select(map).ToList();
        }

        private static XY Nc1RotatePoint(XY p, XY center, double radians)
        {
            double cos = Math.Cos(radians), sin = Math.Sin(radians);
            double dx = p.X - center.X, dy = p.Y - center.Y;
            return new XY(center.X + (dx * cos) - (dy * sin), center.Y + (dx * sin) + (dy * cos));
        }

        private static XY Nc1Reflect(XY p, XY a, XY b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double t = (((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / ((dx * dx) + (dy * dy));
            var foot = new XY(a.X + (t * dx), a.Y + (t * dy));
            return new XY((2 * foot.X) - p.X, (2 * foot.Y) - p.Y);
        }

        private static double Nc1Project(XY a, XY b, XY p)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            return (((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / ((dx * dx) + (dy * dy));
        }

        private static XY Nc1At(XY a, XY b, double t) => new XY(a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t));

        private static bool Nc1Inside(IReadOnlyList<XY> polygon, XY p)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                XY a = polygon[i], b = polygon[j];
                if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < ((b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y)) + a.X)
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        private static bool Nc1Flag(FakeElement element, string key) => element.Extra.TryGetValue(key, out object? value) && value is bool flag && flag;
    }
}
