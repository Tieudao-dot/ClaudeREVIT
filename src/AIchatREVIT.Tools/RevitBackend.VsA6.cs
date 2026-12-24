using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

namespace AIchatREVIT.Tools
{
    /// <summary>Vẽ shop A6: đọc số đo để gom mã, phần tử trong bảng thống kê, tag trong view. Chỉ đọc, chỉ trên luồng chính.</summary>
    public sealed partial class RevitBackend
    {
        public IReadOnlyList<VsA6Measure> VsA6Measures(IReadOnlyList<long> ids)
        {
            Document doc = Doc;
            return ids.Select(id =>
            {
                var measure = new VsA6Measure();
                Element? element = doc.GetElement(RevitCompat.ToId(id));
                if (element == null)
                {
                    return measure;
                }

                // Dầm: chiều dài cắt thật (đã trừ chỗ nối) nếu Revit có; còn lại theo đường định vị.
                measure.Length = VsA6Number(element, BuiltInParameter.STRUCTURAL_FRAME_CUT_LENGTH)
                    ?? (element.Location is LocationCurve curve && curve.Curve != null && curve.Curve.IsBound ? curve.Curve.Length : (double?)null);
                BoundingBoxXYZ? box = element.get_BoundingBox(null);
                if (box != null)
                {
                    measure.Height = box.Max.Z - box.Min.Z;
                }

                measure.Area = VsA6Number(element, BuiltInParameter.HOST_AREA_COMPUTED);
                measure.Perimeter = VsA6Number(element, BuiltInParameter.HOST_PERIMETER_COMPUTED);
                measure.Volume = VsA6Number(element, BuiltInParameter.HOST_VOLUME_COMPUTED);
                return measure;
            }).ToList();
        }

        public IReadOnlyList<PieceShape> VsA6Shapes(IReadOnlyList<long> ids)
        {
            Document doc = Doc;
            return ids.Select(id => VsA6Shape(doc, doc.GetElement(RevitCompat.ToId(id)))).ToList();
        }

        public bool VsA6ScheduleIncludesLinks(long scheduleId) =>
            Doc.GetElement(RevitCompat.ToId(scheduleId)) is ViewSchedule schedule && schedule.Definition.IncludeLinkedFiles;

        /// <summary>
        /// Đỉnh và giữa cạnh của khối đã cắt (kể cả lỗ mở, cắt đầu), vị trí và hướng của cửa / thứ gắn trên nó, vật liệu. Đọc hỏng
        /// hay không có khối thì trả dấu "không biết" để phần tử nhận mã riêng.
        /// </summary>
        private static PieceShape VsA6Shape(Document doc, Element? element)
        {
            var edges = new List<PieceEdge>();
            var marks = new List<PieceMark>();
            if (element == null)
            {
                return new PieceShape(edges);
            }

            try
            {
                var options = new Options { DetailLevel = ViewDetailLevel.Fine };
                VsA6Edges(element.get_Geometry(options), edges);
                var materials = new List<string>();
                materials.AddRange(element.GetMaterialIds(false).Select(RevitCompat.IdValue).OrderBy(i => i).Select(i => "m" + Id(i)));
                materials.AddRange(element.GetMaterialIds(true).Select(RevitCompat.IdValue).OrderBy(i => i).Select(i => "p" + Id(i)));

                XY? front = null;
                XY? axis = null;
                if (element is Wall wall)
                {
                    Curve? curve = (wall.Location as LocationCurve)?.Curve;
                    if (curve is Line)
                    {
                        front = new XY(wall.Orientation.X, wall.Orientation.Y);
                    }
                    else if (curve != null && curve.IsBound)
                    {
                        // Tường cong: hướng theo dây cung, chiều mặt ngoài là điều phải trùng khít.
                        XYZ chord = curve.GetEndPoint(1) - curve.GetEndPoint(0);
                        axis = new XY(chord.X, chord.Y);
                        materials.Add(wall.Flipped ? "flipped" : "curved");
                    }

                    if (wall.CurtainGrid is CurtainGrid grid)
                    {
                        foreach (ElementId id in grid.GetPanelIds().Concat(grid.GetMullionIds()))
                        {
                            Element? part = doc.GetElement(id);
                            if (part != null)
                            {
                                VsA6Edges(part.get_Geometry(options), edges);
                                VsA6Mark(part, marks);
                            }
                        }
                    }
                }
                else if (element is FamilyInstance instance)
                {
                    XYZ x = instance.GetTransform().BasisX;
                    axis = new XY(x.X, x.Y);
                }

                if (element is HostObject host)
                {
                    foreach (ElementId id in host.FindInserts(true, false, true, true))
                    {
                        if (doc.GetElement(id) is Element insert)
                        {
                            VsA6Mark(insert, marks);
                        }
                    }
                }

                return new PieceShape(edges, marks, string.Join(",", materials), front, axis);
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException)
            {
                return new PieceShape(new PieceEdge[0]);
            }
        }

        private static void VsA6Edges(GeometryElement? geometry, List<PieceEdge> edges)
        {
            if (geometry == null)
            {
                return;
            }

            foreach (GeometryObject item in geometry)
            {
                if (item is GeometryInstance nested)
                {
                    VsA6Edges(nested.GetInstanceGeometry(), edges);
                }
                else if (item is Solid solid && solid.Volume > 0)
                {
                    foreach (Edge edge in solid.Edges)
                    {
                        Curve curve = edge.AsCurve();
                        edges.Add(new PieceEdge(VsA6Vec(curve.Evaluate(0, true)), VsA6Vec(curve.Evaluate(0.5, true)), VsA6Vec(curve.Evaluate(1, true)),
                            curve is Line));
                    }
                }
            }
        }

        /// <summary>Cửa, lỗ mở, tấm…: loại, chỗ đặt, hướng bản lề và hướng mở.</summary>
        private static void VsA6Mark(Element part, List<PieceMark> marks)
        {
            string label = Id(RevitCompat.IdValue(part.GetTypeId()));
            XYZ? at = (part.Location as LocationPoint)?.Point;
            if (at == null && part.get_BoundingBox(null) is BoundingBoxXYZ box)
            {
                at = (box.Min + box.Max) / 2;
            }

            if (at == null)
            {
                return;
            }

            marks.Add(new PieceMark(label, VsA6Vec(at)));
            if (part is FamilyInstance instance)
            {
                marks.Add(new PieceMark(label + ":hand", VsA6Vec(at + instance.HandOrientation)));
                marks.Add(new PieceMark(label + ":facing", VsA6Vec(at + instance.FacingOrientation)));
            }
        }

        private static Vec3 VsA6Vec(XYZ p) => new Vec3(p.X, p.Y, p.Z);

        public IReadOnlyList<long>? VsA6ScheduleElements(long scheduleId)
        {
            Document doc = Doc;
            if (!(doc.GetElement(RevitCompat.ToId(scheduleId)) is ViewSchedule schedule))
            {
                return null;
            }

            return new FilteredElementCollector(doc, schedule.Id).WhereElementIsNotElementType().ToElementIds()
                .Select(RevitCompat.IdValue).ToList();
        }

        public IReadOnlyList<VsA6Tag> VsA6TagsInView(long viewId)
        {
            Document doc = Doc;
            if (!(doc.GetElement(RevitCompat.ToId(viewId)) is View view) || view.IsTemplate || view is ViewSheet || view is ViewSchedule)
            {
                return new VsA6Tag[0];
            }

            var result = new List<VsA6Tag>();
            foreach (IndependentTag tag in new FilteredElementCollector(doc, view.Id).OfClass(typeof(IndependentTag)).Cast<IndependentTag>())
            {
                foreach (ElementId id in tag.GetTaggedLocalElementIds())
                {
                    result.Add(new VsA6Tag { Id = RevitCompat.IdValue(tag.Id), ElementId = RevitCompat.IdValue(id), Text = tag.TagText });
                }
            }

            foreach (RoomTag tag in new FilteredElementCollector(doc, view.Id).OfCategory(BuiltInCategory.OST_RoomTags).WhereElementIsNotElementType().OfType<RoomTag>())
            {
                result.Add(new VsA6Tag { Id = RevitCompat.IdValue(tag.Id), ElementId = RevitCompat.IdValue(tag.TaggedLocalRoomId), Text = tag.TagText });
            }

            return result;
        }

        private static double? VsA6Number(Element element, BuiltInParameter builtIn)
        {
            Parameter? parameter = element.get_Parameter(builtIn);
            return parameter != null && parameter.HasValue && parameter.StorageType == StorageType.Double ? parameter.AsDouble() : (double?)null;
        }
    }
}
