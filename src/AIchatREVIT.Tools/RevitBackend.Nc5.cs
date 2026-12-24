using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp N5 (kiểm lỗi mô hình, lệnh <c>check_model</c>): phần đọc Revit (lớp <see cref="RevitBackend"/> chia nhiều file,
    /// xem RevitBackend.cs). Chỉ đọc: không mở Transaction, không sửa gì; chỉ trên luồng chính. Phòng đọc bằng hàm riêng
    /// (<see cref="Nc5ListRooms"/>), không dùng <c>Nc1ListRooms</c>.
    /// <para>
    /// Tên hàm Revit API dùng ở đây có cùng chữ ký ở cả bốn đời 2024–2027 (RevitAPI.xml của gói Nice3point 2024.0.0, 2025.0.2,
    /// 2026.0.4, 2027.0.0, đối chiếu 09/12/2026): <c>Document.GetWarnings</c>, <c>FailureMessage.GetFailureDefinitionId</c> /
    /// <c>GetFailingElements</c> / <c>GetDescriptionText</c>, <c>BuiltInFailures.OverlapFailures.DuplicateInstances</c>,
    /// <c>BuiltInFailures.RoomFailures.RoomNotEnclosed</c> / <c>RoomNotEnclosedRooms</c> (cùng câu "[Room] is not in a properly
    /// enclosed region"), toán tử <c>==</c> của <c>FailureDefinitionId</c>, <c>LocationCurve.ElementsAtJoin(int)</c>,
    /// <c>Wall.Width</c>, <c>Wall.IsStackedWallMember</c>, <c>Curve.Tessellate</c>, <c>Curve.Evaluate(double, bool)</c>,
    /// <c>FamilyInstance.Host</c>, <c>ElementLevelFilter(ElementId)</c>, <c>SpatialElement.Area</c> / <c>Number</c>; bước test N5 thêm
    /// <c>FailureMessage.GetAdditionalElements</c>, <c>RoomFailures.RoomsInSameRegion</c> / <c>RoomsInSameRegionRooms</c>,
    /// <c>Element.ViewSpecific</c>, <c>Element.get_BoundingBox(View)</c>, <c>Element.DesignOption</c> (cả bốn đời). Không cần
    /// <c>RevitCompat.Nc5.cs</c>. Hành vi thật (nhất là <c>ElementsAtJoin</c> có kể chính tường đó không) chưa thử trên Revit.
    /// </para>
    /// </summary>
    public sealed partial class RevitBackend
    {
        public IReadOnlyList<Nc5Wall> Nc5ListWalls(long? levelId)
        {
            Document doc = Doc;
            var walls = new List<Nc5Wall>();
            foreach (Wall wall in Nc5Collector(doc, levelId).OfClass(typeof(Wall)).Cast<Wall>())
            {
                // Tường con của tường xếp chồng: tường cha đã đại diện.
                if (wall.IsStackedWallMember || !(wall.Location is LocationCurve location) || location.Curve == null)
                {
                    continue;
                }

                List<XY> path = Nc5Path(location.Curve);
                if (path.Count < 2)
                {
                    continue;
                }

                walls.Add(new Nc5Wall(RevitCompat.IdValue(wall.Id), Nc5LevelId(wall.LevelId), path, wall.Width)
                {
                    JoinedAtStart = Nc5Joined(wall, location, 0),
                    JoinedAtEnd = Nc5Joined(wall, location, 1),
                });
            }

            return walls;
        }

        public IReadOnlyList<Nc5Placed> Nc5ListPlaced(long? levelId)
        {
            Document doc = Doc;
            var placed = new List<Nc5Placed>();
            foreach (Wall wall in Nc5Collector(doc, levelId).OfClass(typeof(Wall)).Cast<Wall>())
            {
                if (!wall.IsStackedWallMember && wall.Location is LocationCurve location && location.Curve != null)
                {
                    placed.Add(Nc5Curve(doc, wall, location.Curve));
                }
            }

            // Chỉ FamilyInstance thuộc nhóm mô hình: tag (IndependentTag, RoomTag), kích thước, CAD đã link không phải FamilyInstance.
            // Bỏ phần tử chỉ thuộc một view (Detail Items là nhóm mô hình nhưng vẽ riêng từng view, nhiều view có thể cùng toạ độ;
            // bước test N5): trùng trong cùng một view vẫn đến từ cảnh báo của Revit.
            foreach (FamilyInstance instance in Nc5Collector(doc, levelId).OfClass(typeof(FamilyInstance)).WhereElementIsNotElementType().Cast<FamilyInstance>())
            {
                if (instance.Category == null || instance.Category.CategoryType != CategoryType.Model || instance.ViewSpecific)
                {
                    continue;
                }

                if (RevitCompat.IsPartOfAnother(instance))
                {
                    continue; // như Nc5Placed.IsPart; bỏ ngay ở đây để không đọc khung bao của hàng nghìn thanh lan can
                }

                if (instance.Location is LocationPoint point)
                {
                    placed.Add(Nc5Where(instance, new Nc5Placed(RevitCompat.IdValue(instance.Id), instance.Category.Name, Nc5Name(doc, instance),
                        RevitCompat.IdValue(instance.GetTypeId()).ToString(System.Globalization.CultureInfo.InvariantCulture), Nc5LevelId(instance.LevelId),
                        new XY(point.Point.X, point.Point.Y))));
                }
                else if (instance.Location is LocationCurve curve && curve.Curve != null)
                {
                    placed.Add(Nc5Curve(doc, instance, curve.Curve));
                }
            }

            return placed;
        }

        public IReadOnlyList<Nc5DoorWindow> Nc5ListDoorsAndWindows(long? levelId)
        {
            Document doc = Doc;
            var result = new List<Nc5DoorWindow>();
            foreach (BuiltInCategory category in new[] { BuiltInCategory.OST_Doors, BuiltInCategory.OST_Windows })
            {
                foreach (FamilyInstance instance in Nc5Collector(doc, levelId).OfCategory(category).WhereElementIsNotElementType().OfType<FamilyInstance>())
                {
                    Element? host = instance.Host;
                    var item = new Nc5DoorWindow(RevitCompat.IdValue(instance.Id), category == BuiltInCategory.OST_Doors, Nc5Name(doc, instance), Nc5LevelId(instance.LevelId))
                    {
                        HostId = host != null ? RevitCompat.IdValue(host.Id) : (long?)null,
                        HostCategory = host?.Category?.Name,
                        HostIsWall = host is Wall,
                    };
                    if (instance.Location is LocationPoint point)
                    {
                        item.Point = new XY(point.Point.X, point.Point.Y);
                    }

                    result.Add(item);
                }
            }

            return result;
        }

        public IReadOnlyList<Nc5Room> Nc5ListRooms(long? levelId)
        {
            Document doc = Doc;
            var rooms = new List<Nc5Room>();
            foreach (Room room in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_Rooms).WhereElementIsNotElementType().OfType<Room>())
            {
                long? roomLevel = doc.GetElement(room.LevelId) is Level level ? RevitCompat.IdValue(level.Id) : (long?)null;
                if (levelId.HasValue && roomLevel != levelId)
                {
                    continue;
                }

                string name = room.get_Parameter(BuiltInParameter.ROOM_NAME)?.AsString() ?? room.Name;
                var info = new Nc5Room(RevitCompat.IdValue(room.Id), name, room.Number ?? string.Empty, roomLevel) { Area = room.Area };
                if (room.Location is LocationPoint point)
                {
                    info.Location = new XY(point.Point.X, point.Point.Y);
                }

                rooms.Add(info);
            }

            return rooms;
        }

        public IReadOnlyList<Nc5Warning> Nc5GetWarnings()
        {
            var warnings = new List<Nc5Warning>();
            foreach (FailureMessage message in Doc.GetWarnings())
            {
                FailureDefinitionId id = message.GetFailureDefinitionId();
                Nc5WarningKind kind;
                if (id == BuiltInFailures.OverlapFailures.DuplicateInstances)
                {
                    kind = Nc5WarningKind.DuplicateInstances;
                }
                else if (id == BuiltInFailures.RoomFailures.RoomNotEnclosed || id == BuiltInFailures.RoomFailures.RoomNotEnclosedRooms)
                {
                    kind = Nc5WarningKind.RoomNotEnclosed;
                }
                else if (id == BuiltInFailures.RoomFailures.RoomsInSameRegion || id == BuiltInFailures.RoomFailures.RoomsInSameRegionRooms)
                {
                    kind = Nc5WarningKind.RoomsInSameRegion;
                }
                else
                {
                    continue;
                }

                // Revit có thể để một phần tử là "failing", phần tử kia là "additional": lấy cả hai (bước test N5).
                List<long> ids = message.GetFailingElements().Concat(message.GetAdditionalElements()).Select(RevitCompat.IdValue).Distinct().ToList();
                warnings.Add(new Nc5Warning(kind, ids, message.GetDescriptionText() ?? string.Empty));
            }

            return warnings;
        }

        /// <summary>Bộ lọc phần tử, lọc theo tầng ngay trong Revit khi có tầng (đọc ít hơn trên mô hình lớn).</summary>
        private static FilteredElementCollector Nc5Collector(Document doc, long? levelId) =>
            levelId.HasValue
                ? new FilteredElementCollector(doc).WherePasses(new ElementLevelFilter(RevitCompat.ToId(levelId.Value)))
                : new FilteredElementCollector(doc);

        private static long? Nc5LevelId(ElementId id) => id == ElementId.InvalidElementId ? (long?)null : RevitCompat.IdValue(id);

        /// <summary>Đầu <paramref name="end"/> của tường đã nối với phần tử khác (danh sách Revit trả có thể kể cả chính tường đó).</summary>
        private static bool Nc5Joined(Wall wall, LocationCurve location, int end)
        {
            try
            {
                foreach (Element element in location.get_ElementsAtJoin(end))
                {
                    if (element != null && element.Id != wall.Id)
                    {
                        return true;
                    }
                }

                return false;
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException)
            {
                // Revit không đọc được chỗ nối: coi như đã nối, để không báo nhầm "tường hở".
                return true;
            }
        }

        private static List<XY> Nc5Path(Curve curve)
        {
            if (curve is Line)
            {
                XYZ start = curve.GetEndPoint(0);
                XYZ end = curve.GetEndPoint(1);
                return new List<XY> { new XY(start.X, start.Y), new XY(end.X, end.Y) };
            }

            return curve.Tessellate().Select(p => new XY(p.X, p.Y)).ToList();
        }

        private static Nc5Placed Nc5Curve(Document doc, Element element, Curve curve)
        {
            XYZ start = curve.GetEndPoint(0);
            XYZ end = curve.GetEndPoint(1);
            XYZ mid = curve.Evaluate(0.5, true);
            return Nc5Where(element, new Nc5Placed(RevitCompat.IdValue(element.Id), element.Category?.Name ?? "(no category)", Nc5Name(doc, element),
                RevitCompat.IdValue(element.GetTypeId()).ToString(System.Globalization.CultureInfo.InvariantCulture), Nc5LevelId(element.LevelId),
                new XY(start.X, start.Y))
            {
                End = new XY(end.X, end.Y),
                Mid = new XY(mid.X, mid.Y),
            });
        }

        /// <summary>
        /// Cao độ đáy (đáy khung bao trong mô hình) và phương án thiết kế của phần tử, để không coi là trùng hai phần tử chồng nhau theo
        /// phương đứng hay ở hai phương án khác nhau (bước test N5).
        /// </summary>
        private static Nc5Placed Nc5Where(Element element, Nc5Placed placed)
        {
            BoundingBoxXYZ? box = element.get_BoundingBox(null);
            placed.Z = box != null ? box.Min.Z : (double?)null;
            placed.DesignOptionId = element.DesignOption != null ? RevitCompat.IdValue(element.DesignOption.Id) : (long?)null;
            return placed;
        }

        private static string Nc5Name(Document doc, Element element)
        {
            if (element is FamilyInstance instance && instance.Symbol != null)
            {
                return instance.Symbol.FamilyName + ": " + instance.Symbol.Name;
            }

            return doc.GetElement(element.GetTypeId()) is ElementType type ? type.FamilyName + ": " + type.Name : element.Name;
        }
    }
}
