using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp N1 (xoay, mirror, lỗ mở, phòng): phần đọc Revit (lớp <see cref="RevitBackend"/> chia nhiều file, xem
    /// RevitBackend.cs). Chỉ đọc, chỉ trên luồng chính. Tên hàm Revit API dùng ở đây (<c>Document.GetRoomAtPoint(XYZ)</c>,
    /// <c>SpatialElement.Area</c> / <c>Perimeter</c> / <c>Number</c>, <c>ElementTransformUtils.CanMirrorElements</c>,
    /// <c>Grid.IsCurved</c>, <c>Wall.IsStackedWall</c>, <c>FamilyInstance.Host</c>, <c>Opening.Host</c>, <c>HostObject</c>) có cùng chữ ký ở cả bốn đời 2024–2027 (RevitAPI.xml của gói Nice3point
    /// 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0, đối chiếu 09/12/2026): không cần <c>RevitCompat.Nc1.cs</c>.
    /// </summary>
    public sealed partial class RevitBackend
    {
        /// <summary>
        /// Độ cao (mm) trên cao độ tầng của điểm dò phòng (<c>GetRoomAtPoint</c>): phòng là một khối từ tầng lên tới giới hạn trên,
        /// nên điểm dò đặt hơi cao hơn mặt tầng để không rơi đúng mặt đáy. Số kỹ thuật, khách không thấy.
        /// </summary>
        private const double Nc1RoomProbeHeightMm = 300;

        public IReadOnlyList<Nc1RoomInfo> Nc1ListRooms()
        {
            Document doc = Doc;
            return new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_Rooms).WhereElementIsNotElementType()
                .OfType<Room>()
                .Select(room => Nc1Room(doc, room))
                .ToList();
        }

        public Nc1RoomInfo? Nc1RoomAt(long levelId, XY point)
        {
            Document doc = Doc;
            if (!(doc.GetElement(RevitCompat.ToId(levelId)) is Level level))
            {
                return null;
            }

            Room? room = Nc1FindRoomAt(doc, level, point);
            return room == null ? null : Nc1Room(doc, room);
        }

        public Nc1PlanBox? Nc1PlanBounds(IReadOnlyList<long> ids)
        {
            Document doc = Doc;
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            bool any = false;
            foreach (long id in ids)
            {
                BoundingBoxXYZ? box = doc.GetElement(RevitCompat.ToId(id))?.get_BoundingBox(null);
                if (box == null)
                {
                    continue;
                }

                any = true;
                minX = System.Math.Min(minX, box.Min.X);
                minY = System.Math.Min(minY, box.Min.Y);
                maxX = System.Math.Max(maxX, box.Max.X);
                maxY = System.Math.Max(maxY, box.Max.Y);
            }

            return any ? new Nc1PlanBox(new XY(minX, minY), new XY(maxX, maxY)) : null;
        }

        public Nc1GridAxis? Nc1FindGrid(string name)
        {
            Grid? grid = new FilteredElementCollector(Doc).OfClass(typeof(Grid)).Cast<Grid>()
                .FirstOrDefault(g => string.Equals(g.Name, name.Trim(), System.StringComparison.OrdinalIgnoreCase));
            if (grid == null || grid.Curve == null)
            {
                return null;
            }

            XYZ start = grid.Curve.GetEndPoint(0);
            XYZ end = grid.Curve.GetEndPoint(1);
            return new Nc1GridAxis(grid.Name, new XY(start.X, start.Y), new XY(end.X, end.Y), !grid.IsCurved && grid.Curve is Line);
        }

        public string? Nc1MirrorProblem(IReadOnlyList<long> ids)
        {
            Document doc = Doc;
            List<Element> elements = ids.Select(id => doc.GetElement(RevitCompat.ToId(id))).Where(e => e != null).ToList();
            List<Element> viewOnly = elements.Where(e => e.ViewSpecific).ToList();
            if (viewOnly.Count > 0 && viewOnly.Count < elements.Count)
            {
                return "These elements belong to one view only (annotation such as text, tags or detail lines) and cannot be mirrored together "
                    + "with model elements: " + string.Join(", ", viewOnly.Take(20).Select(e => Id(RevitCompat.IdValue(e.Id))))
                    + ". Mirror the model elements and the annotation in separate calls.";
            }

            if (!ElementTransformUtils.CanMirrorElements(doc, ids.Select(RevitCompat.ToId).ToList()))
            {
                return "Revit cannot mirror this set of elements (for example elements of different views, or elements that cannot be copied).";
            }

            return null;
        }

        public Nc1OpeningHost? Nc1DescribeHost(long id)
        {
            Document doc = Doc;
            Element? element = doc.GetElement(RevitCompat.ToId(id));
            if (element == null)
            {
                return null;
            }

            ElementInfo info = Describe(doc, element);
            if (element is ElementType)
            {
                return new Nc1OpeningHost(info.Id, Nc1HostKind.Other, info.Category, info.Name);
            }

            if (element is Wall wall)
            {
                Curve? curve = (wall.Location as LocationCurve)?.Curve;
                XYZ start = curve?.GetEndPoint(0) ?? XYZ.Zero;
                XYZ end = curve?.GetEndPoint(1) ?? XYZ.Zero;
                Parameter? height = wall.get_Parameter(BuiltInParameter.WALL_USER_HEIGHT_PARAM);
                BoundingBoxXYZ? box = wall.get_BoundingBox(null);
                return new Nc1OpeningHost(info.Id, Nc1HostKind.Wall, info.Category, info.Name)
                {
                    IsStraightWall = curve is Line,
                    IsStacked = wall.IsStackedWall,
                    Start = new XY(start.X, start.Y),
                    End = new XY(end.X, end.Y),
                    Height = height != null && height.HasValue ? height.AsDouble() : (box != null ? box.Max.Z - box.Min.Z : 0),
                };
            }

            Nc1HostKind kind = RevitCompat.IsCategory(element.Category, BuiltInCategory.OST_Floors) ? Nc1HostKind.Floor
                : RevitCompat.IsCategory(element.Category, BuiltInCategory.OST_Roofs) ? Nc1HostKind.Roof
                : RevitCompat.IsCategory(element.Category, BuiltInCategory.OST_Ceilings) ? Nc1HostKind.Ceiling
                : Nc1HostKind.Other;
            return new Nc1OpeningHost(info.Id, kind, info.Category, info.Name);
        }

        public IReadOnlyList<long> Nc1HostsOf(IReadOnlyList<long> ids)
        {
            Document doc = Doc;
            var given = new HashSet<long>(ids);
            var hosts = new List<long>();
            foreach (long id in ids)
            {
                Element? element = doc.GetElement(RevitCompat.ToId(id));
                Element? host = element is FamilyInstance instance ? instance.Host : element is Opening opening ? opening.Host : null;

                // Chỉ tường, sàn, mái, trần: FamilyInstance.Host của phần tử đặt theo tầng là chính tầng đó, không bị sửa khi xoay.
                if (host is HostObject)
                {
                    long hostId = RevitCompat.IdValue(host.Id);
                    if (!given.Contains(hostId) && !hosts.Contains(hostId))
                    {
                        hosts.Add(hostId);
                    }
                }
            }

            return hosts;
        }

        /// <summary>Phòng (giai đoạn cuối của dự án) chứa điểm trên tầng, hoặc null. Dùng chung cho đọc và ghi (RevitWriter.Nc1.cs).</summary>
        internal static Room? Nc1FindRoomAt(Document doc, Level level, XY point)
        {
            XYZ probe = new XYZ(point.X, point.Y, level.ProjectElevation + RevitUnitConverter.Instance.Mm(Nc1RoomProbeHeightMm));
            Room? room = doc.GetRoomAtPoint(probe);
            return room != null && room.LevelId == level.Id ? room : null;
        }

        internal static Nc1RoomInfo Nc1Room(Document doc, Room room)
        {
            string name = room.get_Parameter(BuiltInParameter.ROOM_NAME)?.AsString() ?? room.Name;
            var info = new Nc1RoomInfo(RevitCompat.IdValue(room.Id), name, room.Number ?? string.Empty)
            {
                Area = room.Area,
                Perimeter = room.Perimeter,
            };
            if (doc.GetElement(room.LevelId) is Level level)
            {
                info.LevelId = RevitCompat.IdValue(level.Id);
                info.LevelName = level.Name;
            }

            if (room.Location is LocationPoint location)
            {
                info.Location = new XY(location.Point.X, location.Point.Y);
            }

            ElementId? phaseId = room.get_Parameter(BuiltInParameter.ROOM_PHASE)?.AsElementId();
            if (phaseId != null && doc.GetElement(phaseId) is Phase phase)
            {
                info.Phase = phase.Name;
            }

            return info;
        }
    }
}
