using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt LV1, luồng L2 "Thông minh": phần đọc Revit (lớp <see cref="RevitBackend"/> chia nhiều file). Chỉ đọc, chỉ trên luồng chính.
    /// Hàm Revit API dùng ở đây (<c>Room.GetBoundarySegments</c> với <c>SpatialElementBoundaryOptions</c>, <c>BoundarySegment.GetCurve()</c> /
    /// <c>ElementId</c>, <c>Document.get_PlanTopology(Level)</c>, <c>PlanCircuit.IsRoomLocated</c> / <c>Area</c>) có cùng chữ ký ở bốn đời
    /// 2024–2027 (đối chiếu RevitAPI.xml của gói Nice3point, 11/12/2026). Chưa chạy trên Revit thật.
    /// </summary>
    public sealed partial class RevitBackend
    {
        public IReadOnlyList<Lv1L2RoomBoundary> Lv1L2RoomBoundaries(long? levelId)
        {
            Document doc = Doc;
            var options = new SpatialElementBoundaryOptions { SpatialElementBoundaryLocation = SpatialElementBoundaryLocation.Finish };
            var result = new List<Lv1L2RoomBoundary>();
            foreach (Room room in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_Rooms).WhereElementIsNotElementType().OfType<Room>())
            {
                if (room.Location == null || room.Area <= 0 || room.LevelId == ElementId.InvalidElementId)
                {
                    continue;
                }

                long roomLevel = RevitCompat.IdValue(room.LevelId);
                if (levelId.HasValue && roomLevel != levelId.Value)
                {
                    continue;
                }

                IList<IList<BoundarySegment>>? loops = room.GetBoundarySegments(options);
                if (loops == null || loops.Count == 0)
                {
                    continue;
                }

                string name = room.get_Parameter(BuiltInParameter.ROOM_NAME)?.AsString() ?? room.Name;
                var boundary = new Lv1L2RoomBoundary(RevitCompat.IdValue(room.Id), name, room.Number ?? string.Empty, roomLevel, room.Area);
                var converted = loops.Select(loop => (IReadOnlyList<Lv1L2BoundarySegment>)loop.Select(segment => Lv1L2Segment(doc, segment)).Where(s => s != null).Select(s => s!).ToList()).ToList();

                // Vòng ngoài = vòng có diện tích lớn nhất (Revit trả vòng ngoài trước, nhưng không bảo đảm thứ tự).
                int outer = 0;
                double best = -1;
                for (int i = 0; i < converted.Count; i++)
                {
                    double area = System.Math.Abs(PlanGeometry.SignedArea(converted[i].Select(s => s.Start).ToList()));
                    if (area > best)
                    {
                        best = area;
                        outer = i;
                    }
                }

                boundary.Outer = converted[outer];
                boundary.Holes = converted.Where((_, i) => i != outer).ToList();
                result.Add(boundary);
            }

            return result;
        }

        private static Lv1L2BoundarySegment? Lv1L2Segment(Document doc, BoundarySegment segment)
        {
            Curve? curve = segment.GetCurve();
            if (curve == null)
            {
                return null;
            }

            XYZ start = curve.GetEndPoint(0);
            XYZ end = curve.GetEndPoint(1);
            long? wallId = null;
            ElementId id = segment.ElementId;
            if (id != ElementId.InvalidElementId && doc.GetElement(id) is Wall)
            {
                wallId = RevitCompat.IdValue(id);
            }

            return new Lv1L2BoundarySegment(new XY(start.X, start.Y), new XY(end.X, end.Y), wallId);
        }

        public int? Lv1L2CountOpenRoomCircuits(long levelId)
        {
            Document doc = Doc;
            if (!(doc.GetElement(RevitCompat.ToId(levelId)) is Level level))
            {
                return null;
            }

            PlanTopology? topology = doc.get_PlanTopology(level);
            if (topology == null)
            {
                return null;
            }

            int count = 0;
            foreach (PlanCircuit circuit in topology.Circuits)
            {
                // Vòng ngoài cùng (viền ngoài của cả công trình) không bao diện tích: bỏ.
                if (circuit.IsRoomLocated || circuit.Area <= 0)
                {
                    continue;
                }

                count++;
            }

            return count;
        }
    }
}
