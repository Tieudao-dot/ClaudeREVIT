using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt nâng cấp N5: phần giả của kiểm lỗi mô hình (cài phần <see cref="IRevitBackend"/> khai ở <c>Backend.Nc5.cs</c>). Chỉ đọc,
    /// mỗi hàm gọi <c>Touch</c> đầu tiên.
    /// <para>
    /// Tường giả nối nhau như Revit tự nối khi vẽ: một đầu tường coi là đã nối nếu nằm (trong <see cref="ToolLimits.PointToleranceMm"/>)
    /// trên đường định vị của một tường khác cùng tầng; <c>Extra["nc5.joinDisallowed"] = true</c> giả "Disallow Join" (hai đầu không
    /// nối). Bề dày tường lấy theo loại cùng tên (<see cref="FakeRevit.Types"/>), không có thì 200 mm. Phòng đọc thẳng từ kho (nhóm
    /// "Rooms", cùng cách đợt N1 dựng phòng giả: <c>Boundary</c> rỗng = không kín, <c>Extra["nc1.unplaced"]</c> = chưa đặt), không gọi
    /// hàm của N1. Cảnh báo Revit giả: test thêm vào <see cref="Nc5Warnings"/>; phần tử đã bị xoá thì cảnh báo tự bỏ id đó (Revit thật
    /// cũng tự cập nhật danh sách cảnh báo).
    /// </para>
    /// <para>
    /// Bước test N5 thêm: <c>Extra["nc5.path"]</c> (tường cong, mảng điểm mm), <c>Extra["nc5.mid"]</c> (điểm giữa mm khác trung điểm hai
    /// đầu), <c>Extra["nc5.designOption"]</c> (id phương án, kiểu long); cao độ đáy lấy theo <see cref="FakeElement.Z"/>.
    /// </para>
    /// </summary>
    internal sealed partial class FakeRevit
    {
        /// <summary>Cảnh báo Revit giả mà <c>Document.GetWarnings</c> sẽ trả (test thêm).</summary>
        public List<Nc5Warning> Nc5Warnings { get; } = new List<Nc5Warning>();

        /// <summary>
        /// Bước test N5: backend giả bỏ qua tầng được hỏi (trả mọi tầng), để thử lớp kiểm tự lọc lại theo tầng chứ không chỉ tin backend.
        /// </summary>
        public bool Nc5IgnoreLevelFilter { get; set; }

        public IReadOnlyList<Nc5Wall> Nc5ListWalls(long? levelId)
        {
            Touch("Nc5ListWalls");
            levelId = Nc5IgnoreLevelFilter ? null : levelId;
            List<FakeElement> walls = Nc5Walls(levelId).ToList();
            double eps = Mm(ToolLimits.PointToleranceMm);
            return walls.Select(w =>
            {
                bool disallowed = w.Extra.TryGetValue("nc5.joinDisallowed", out object? flag) && flag is bool b && b;
                return new Nc5Wall(w.Id, w.LevelId, Nc5PathOf(w), Nc5Width(w))
                {
                    JoinedAtStart = !disallowed && walls.Any(o => o.Id != w.Id && o.LevelId == w.LevelId && Nc5DistanceToSegment(w.Start, o.Start, o.End) <= eps),
                    JoinedAtEnd = !disallowed && walls.Any(o => o.Id != w.Id && o.LevelId == w.LevelId && Nc5DistanceToSegment(w.End, o.Start, o.End) <= eps),
                };
            }).ToList();
        }

        public IReadOnlyList<Nc5Placed> Nc5ListPlaced(long? levelId)
        {
            Touch("Nc5ListPlaced");
            levelId = Nc5IgnoreLevelFilter ? null : levelId;
            return _elements
                .Where(e => !e.IsType && e.InListElements && e.Boundary.Count == 0 && (!levelId.HasValue || e.LevelId == levelId))
                .Where(e => e.Category != "Floors" && e.Category != "Grids" && e.Category != "Levels")
                .Select(e =>
                {
                    var placed = new Nc5Placed(e.Id, e.Category, e.Name, e.TypeId?.ToString(CultureInfo.InvariantCulture) ?? e.Name, e.LevelId, e.Start);
                    if (e.Category == "Walls" || e.Category == "Structural Framing")
                    {
                        placed.End = e.End;
                        IReadOnlyList<XY> path = Nc5PathOf(e);
                        placed.Mid = e.Extra.TryGetValue("nc5.mid", out object? mid) && mid is XY m ? new XY(Mm(m.X), Mm(m.Y))
                            : path.Count > 2 ? path[path.Count / 2] : new XY((e.Start.X + e.End.X) / 2, (e.Start.Y + e.End.Y) / 2);
                    }

                    placed.IsPartOfAnother = PlacedParts.IsPartOfAnother(FbOstOf(e.Category), e.Extra.ContainsKey(FbNestedKey));
                    placed.Z = e.Z;
                    placed.DesignOptionId = e.Extra.TryGetValue("nc5.designOption", out object? option) && option is long o ? o : (long?)null;
                    return placed;
                })
                .ToList();
        }

        public IReadOnlyList<Nc5DoorWindow> Nc5ListDoorsAndWindows(long? levelId)
        {
            Touch("Nc5ListDoorsAndWindows");
            levelId = Nc5IgnoreLevelFilter ? null : levelId;
            return _elements
                .Where(e => !e.IsType && (e.Category == "Doors" || e.Category == "Windows") && (!levelId.HasValue || e.LevelId == levelId))
                .Select(e =>
                {
                    FakeElement? host = e.HostId.HasValue ? Find(e.HostId.Value) : null;
                    return new Nc5DoorWindow(e.Id, e.Category == "Doors", e.Name, e.LevelId)
                    {
                        Point = e.Start,
                        HostId = host?.Id,
                        HostCategory = host?.Category,
                        HostIsWall = host?.Category == "Walls",
                    };
                })
                .ToList();
        }

        public IReadOnlyList<Nc5Room> Nc5ListRooms(long? levelId)
        {
            Touch("Nc5ListRooms");
            levelId = Nc5IgnoreLevelFilter ? null : levelId;
            return ElementsOf("Rooms")
                .Where(r => !levelId.HasValue || r.LevelId == levelId)
                .Select(r =>
                {
                    bool placed = !(r.Extra.TryGetValue("nc1.unplaced", out object? flag) && flag is bool b && b);
                    string number = r.Extra.TryGetValue("nc1.number", out object? n) ? Convert.ToString(n, CultureInfo.InvariantCulture) ?? string.Empty : string.Empty;
                    return new Nc5Room(r.Id, r.Name, number, r.LevelId)
                    {
                        Area = placed && r.Boundary.Count >= 3 ? Math.Abs(PlanGeometry.SignedArea(r.Boundary)) : 0,
                        Location = placed ? r.Start : (XY?)null,
                    };
                })
                .ToList();
        }

        public IReadOnlyList<Nc5Warning> Nc5GetWarnings()
        {
            Touch("Nc5GetWarnings");
            return Nc5Warnings
                .Select(w => new Nc5Warning(w.Kind, w.ElementIds.Where(id => Find(id) != null).ToList(), w.Text))
                .Where(w => w.ElementIds.Count > 0)
                .ToList();
        }

        /// <summary>Test dựng tường giả trên tầng <paramref name="levelId"/> theo mm (khác <see cref="AddWall"/>: chọn được tầng).</summary>
        public FakeElement Nc5AddWall(XY startMm, XY endMm, long levelId = 1)
        {
            FakeElement wall = AddWall(startMm, endMm);
            wall.LevelId = levelId;
            return wall;
        }

        /// <summary>Test đặt một phần tử theo điểm (cột, đồ đạc…) theo mm, cùng loại thì cùng <paramref name="typeId"/>.</summary>
        public FakeElement Nc5AddPoint(string category, string name, XY pointMm, long typeId, long levelId = 1, long? hostId = null)
        {
            return AddElement(category, name, levelId, new XY(Mm(pointMm.X), Mm(pointMm.Y)), hostId: hostId, typeId: typeId);
        }

        /// <summary>
        /// Đường định vị của tường giả: hai đầu, hoặc các điểm của <c>Extra["nc5.path"]</c> (mảng <see cref="XY"/> theo mm, giả tường cong
        /// Revit chia đoạn bằng <c>Tessellate</c>; bước test N5).
        /// </summary>
        private IReadOnlyList<XY> Nc5PathOf(FakeElement wall) =>
            wall.Extra.TryGetValue("nc5.path", out object? path) && path is XY[] points && points.Length >= 2
                ? points.Select(p => new XY(Mm(p.X), Mm(p.Y))).ToArray()
                : new[] { wall.Start, wall.End };

        private IEnumerable<FakeElement> Nc5Walls(long? levelId) =>
            _elements.Where(e => !e.IsType && e.Category == "Walls" && (!levelId.HasValue || e.LevelId == levelId));

        private double Nc5Width(FakeElement wall) =>
            Types.FirstOrDefault(t => t.Kind == TypeKind.Wall && t.FullName == wall.Name)?.Thickness ?? Mm(200);

        private static double Nc5DistanceToSegment(XY p, XY a, XY b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double lengthSquared = (dx * dx) + (dy * dy);
            double t = lengthSquared > 0 ? Math.Max(0, Math.Min(1, (((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / lengthSquared)) : 0;
            return p.DistanceTo(new XY(a.X + (t * dx), a.Y + (t * dy)));
        }
    }
}
