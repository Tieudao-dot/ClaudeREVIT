using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp N4 (kích thước, tag): phần đọc Revit. Chỉ đọc, chỉ trên luồng chính. Tim tường và bề dày lấy từ hai mặt bên phẳng
    /// (<see cref="RevitCompat.Nc4WallSideFaces"/>), không lấy từ đường định vị (đường định vị có thể là mặt hoàn thiện); không đọc được
    /// thì ghi lý do vào <see cref="Nc4Wall.Problem"/> để lệnh từ chối, không đoán.
    /// </summary>
    public sealed partial class RevitBackend
    {
        /// <summary>Nhóm Revit của phần tử gắn tag được và nhóm tag tương ứng.</summary>
        private static readonly (BuiltInCategory Element, BuiltInCategory Tag, Nc4TagTarget Target)[] Nc4TagMap =
        {
            (BuiltInCategory.OST_Doors, BuiltInCategory.OST_DoorTags, Nc4TagTarget.Door),
            (BuiltInCategory.OST_Windows, BuiltInCategory.OST_WindowTags, Nc4TagTarget.Window),
            (BuiltInCategory.OST_Rooms, BuiltInCategory.OST_RoomTags, Nc4TagTarget.Room),
            (BuiltInCategory.OST_Walls, BuiltInCategory.OST_WallTags, Nc4TagTarget.Wall),
            (BuiltInCategory.OST_Columns, BuiltInCategory.OST_ColumnTags, Nc4TagTarget.Column),
            (BuiltInCategory.OST_StructuralColumns, BuiltInCategory.OST_StructuralColumnTags, Nc4TagTarget.StructuralColumn),
            (BuiltInCategory.OST_StructuralFraming, BuiltInCategory.OST_StructuralFramingTags, Nc4TagTarget.Beam),
        };

        public IReadOnlyList<Nc4Grid> Nc4ListGrids() =>
            new FilteredElementCollector(Doc).OfClass(typeof(Grid)).Cast<Grid>()
                .Where(g => g.Curve != null)
                .Select(g =>
                {
                    XYZ start = g.Curve.GetEndPoint(0);
                    XYZ end = g.Curve.GetEndPoint(1);
                    return new Nc4Grid(RevitCompat.IdValue(g.Id), g.Name, new XY(start.X, start.Y), new XY(end.X, end.Y), !g.IsCurved && g.Curve is Line);
                })
                .ToList();

        public IReadOnlyList<Nc4Wall?> Nc4DescribeWalls(IReadOnlyList<long> ids)
        {
            Document doc = Doc;
            double tolerance = Units.Mm(ToolLimits.PointToleranceMm);
            return ids.Select(id => doc.GetElement(RevitCompat.ToId(id)) is Wall wall ? Nc4Describe(wall, tolerance) : null).ToList();
        }

        public IReadOnlyList<Nc4Taggable> Nc4TaggablesInView(long viewId)
        {
            Document doc = Doc;
            if (!(doc.GetElement(RevitCompat.ToId(viewId)) is View view) || view.IsTemplate)
            {
                return new Nc4Taggable[0];
            }

            var tagged = new HashSet<long>();
            foreach (IndependentTag tag in new FilteredElementCollector(doc, view.Id).OfClass(typeof(IndependentTag)).Cast<IndependentTag>())
            {
                foreach (ElementId id in tag.GetTaggedLocalElementIds())
                {
                    tagged.Add(RevitCompat.IdValue(id));
                }
            }

            foreach (RoomTag tag in new FilteredElementCollector(doc, view.Id).OfCategory(BuiltInCategory.OST_RoomTags).WhereElementIsNotElementType().OfType<RoomTag>())
            {
                tagged.Add(RevitCompat.IdValue(tag.TaggedLocalRoomId));
            }

            var result = new List<Nc4Taggable>();
            foreach (var map in Nc4TagMap)
            {
                foreach (Element element in new FilteredElementCollector(doc, view.Id).OfCategory(map.Element).WhereElementIsNotElementType())
                {
                    if (element is Room room && room.Area <= 0)
                    {
                        continue;
                    }

                    XY? point = Nc4AnchorPoint(element, view);
                    if (point == null)
                    {
                        continue;
                    }

                    long id = RevitCompat.IdValue(element.Id);
                    result.Add(new Nc4Taggable(id, map.Target, element.Name, point.Value) { IsTagged = tagged.Contains(id) });
                }
            }

            return result;
        }

        public IReadOnlyList<Nc4TagType> Nc4TagTypes()
        {
            Document doc = Doc;
            var result = new List<Nc4TagType>();
            foreach (var map in Nc4TagMap)
            {
                ElementId defaultId = doc.GetDefaultFamilyTypeId(new ElementId(map.Tag));
                foreach (ElementType type in new FilteredElementCollector(doc).OfCategory(map.Tag).WhereElementIsElementType().OfType<ElementType>())
                {
                    result.Add(new Nc4TagType(RevitCompat.IdValue(type.Id), type.FamilyName + ": " + type.Name, map.Target) { IsDefault = type.Id == defaultId });
                }
            }

            return result;
        }

        private static Nc4Wall Nc4Describe(Wall wall, double tolerance)
        {
            var info = new Nc4Wall(RevitCompat.IdValue(wall.Id), wall.Name);
            if (wall.WallType?.Kind == WallKind.Curtain || wall.WallType?.Kind == WallKind.Stacked)
            {
                info.Problem = "wall " + info.Id + " is a " + (wall.WallType.Kind == WallKind.Curtain ? "curtain" : "stacked")
                    + " wall; it has no single pair of faces to dimension. Ask the user to dimension it by hand.";
                return info;
            }

            if (!(wall.Location is LocationCurve location) || location.Curve == null)
            {
                info.Problem = "wall " + info.Id + " has no location line. Ask the user to dimension it by hand.";
                return info;
            }

            XYZ start = location.Curve.GetEndPoint(0);
            XYZ end = location.Curve.GetEndPoint(1);
            info.Start = new XY(start.X, start.Y);
            info.End = new XY(end.X, end.Y);
            info.IsStraight = location.Curve is Line;
            if (!info.IsStraight)
            {
                return info;
            }

            XYZ direction = (end - start).Normalize();
            var normal = new XYZ(-direction.Y, direction.X, 0);
            var positions = new List<double>();
            foreach (KeyValuePair<Reference, PlanarFace> face in RevitCompat.Nc4WallSideFaces(wall))
            {
                XYZ faceNormal = face.Value.FaceNormal;
                if (Math.Abs(faceNormal.Z) > tolerance || Math.Abs((faceNormal.X * normal.Y) - (faceNormal.Y * normal.X)) > tolerance)
                {
                    continue;
                }

                positions.Add((face.Value.Origin.X * normal.X) + (face.Value.Origin.Y * normal.Y));
            }

            List<double> planes = Nc4Distinct(positions, tolerance);
            if (planes.Count != 2)
            {
                info.Problem = "Revit does not give two flat side faces for wall " + info.Id + " (" + (planes.Count == 0 ? "none" : planes.Count.ToString(System.Globalization.CultureInfo.InvariantCulture))
                    + " found; layered, joined, sloped or edited-profile wall). Ask the user to dimension it by hand.";
                return info;
            }

            double center = (planes[0] + planes[1]) / 2;
            double shift = center - ((start.X * normal.X) + (start.Y * normal.Y));
            info.Start = new XY(start.X + (normal.X * shift), start.Y + (normal.Y * shift));
            info.End = new XY(end.X + (normal.X * shift), end.Y + (normal.Y * shift));
            info.Width = planes[1] - planes[0];
            return info;
        }

        private static List<double> Nc4Distinct(IEnumerable<double> values, double tolerance)
        {
            var result = new List<double>();
            foreach (double value in values.OrderBy(v => v))
            {
                if (result.Count == 0 || value - result[result.Count - 1] > tolerance)
                {
                    result.Add(value);
                }
            }

            return result;
        }

        /// <summary>Điểm đặt tag: điểm định vị, giữa đường định vị, hoặc tâm hộp bao trong view.</summary>
        private static XY? Nc4AnchorPoint(Element element, View view)
        {
            switch (element.Location)
            {
                case LocationPoint point:
                    return new XY(point.Point.X, point.Point.Y);
                case LocationCurve curve when curve.Curve != null:
                    XYZ middle = curve.Curve.Evaluate(0.5, true);
                    return new XY(middle.X, middle.Y);
            }

            BoundingBoxXYZ? box = element.get_BoundingBox(view);
            return box == null ? (XY?)null : new XY((box.Min.X + box.Max.X) / 2, (box.Min.Y + box.Max.Y) / 2);
        }
    }
}
