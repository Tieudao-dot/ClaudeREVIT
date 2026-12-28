using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp N4: ghi kích thước và gắn tag trong một view mặt bằng. Lớp lệnh đã tính vị trí từng tham chiếu (đơn vị nội bộ, theo
    /// pháp tuyến của dãy); ở đây chỉ tìm đúng tham chiếu hình học Revit có ở vị trí đó. Không tìm được thì lỗi, cả lệnh rollback, không
    /// thay bằng tham chiếu gần đúng. Cao độ đường kích thước và điểm tag lấy từ <c>Level.ProjectElevation</c> của tầng của view. Tag theo
    /// nhóm đi qua <see cref="RevitCompat.Nc4CreateIndependentTag"/>.
    /// </summary>
    internal sealed partial class RevitWriter
    {
        public Nc4CreatedDimension Nc4CreateDimension(Nc4DimensionRequest request)
        {
            View view = Nc4View(request.ViewId);
            double z = Nc4Z(view);
            var references = new ReferenceArray();
            foreach (Nc4DimensionReference wanted in request.References)
            {
                references.Append(Nc4Reference(view, wanted, request.Normal, request.Tolerance));
            }

            Line line = Line.CreateBound(new XYZ(request.LineStart.X, request.LineStart.Y, z), new XYZ(request.LineEnd.X, request.LineEnd.Y, z));
            Dimension? dimension;
            if (request.TypeId.HasValue)
            {
                DimensionType type = _doc.GetElement(RevitCompat.ToId(request.TypeId.Value)) as DimensionType
                    ?? throw new ToolException("Dimension type " + request.TypeId.Value + " no longer exists. Call list_types with kind=dimension.");
                dimension = _doc.Create.NewDimension(view, line, references, type);
            }
            else
            {
                dimension = _doc.Create.NewDimension(view, line, references);
            }

            if (dimension == null)
            {
                throw new ToolException("Revit refused to create the dimension in view \"" + view.Name + "\". Ask the user to dimension it by hand.");
            }

            _doc.Regenerate();
            var values = new List<double>();
            var texts = new List<string>();
            if (dimension.NumberOfSegments > 0)
            {
                foreach (DimensionSegment segment in dimension.Segments)
                {
                    values.Add(segment.Value ?? 0);
                    texts.Add(segment.ValueString ?? string.Empty);
                }
            }
            else
            {
                values.Add(dimension.Value ?? 0);
                texts.Add(dimension.ValueString ?? string.Empty);
            }

            return new Nc4CreatedDimension { Id = RevitCompat.IdValue(dimension.Id), Values = values, Texts = texts };
        }

        public Nc4CreatedTag Nc4CreateTag(Nc4TagRequest request)
        {
            View view = Nc4View(request.ViewId);
            Element element = _doc.GetElement(RevitCompat.ToId(request.ElementId))
                ?? throw new ToolException("Element " + request.ElementId + " no longer exists.");
            ElementId typeId = RevitCompat.ToId(request.TypeId);
            var head = request.Head is Vec3 point ? new XYZ(point.X, point.Y, point.Z) : new XYZ(request.Point.X, request.Point.Y, Nc4Z(view));
            if (request.Target.ElementCategory == "OST_Rooms")
            {
                RoomTag roomTag = _doc.Create.NewRoomTag(new LinkElementId(element.Id), new UV(head.X, head.Y), view.Id)
                    ?? throw new ToolException("Revit refused to tag room " + request.ElementId + " in view \"" + view.Name + "\" (the room may not be placed or visible).");
                if (roomTag.GetTypeId() != typeId)
                {
                    roomTag.ChangeTypeId(typeId);
                }

                roomTag.HasLeader = request.Leader;
                _doc.Regenerate();
                return new Nc4CreatedTag { Id = RevitCompat.IdValue(roomTag.Id), Text = roomTag.TagText, Point = request.Point };
            }

            IndependentTag tag = RevitCompat.Nc4CreateIndependentTag(_doc, typeId, view.Id, new Reference(element), request.Leader, head)
                ?? throw new ToolException("Revit refused to tag element " + request.ElementId + " in view \"" + view.Name + "\".");
            _doc.Regenerate();
            XYZ at = tag.TagHeadPosition;
            return new Nc4CreatedTag { Id = RevitCompat.IdValue(tag.Id), Text = tag.TagText, Point = new XY(at.X, at.Y) };
        }

        private View Nc4View(long id) => _doc.GetElement(RevitCompat.ToId(id)) as View
            ?? throw new ToolException("View " + id + " no longer exists. Call list_views.");

        private static double Nc4Z(View view) => view.GenLevel?.ProjectElevation ?? 0;

        /// <summary>Tham chiếu Revit đúng vị trí <paramref name="wanted"/> (đo theo <paramref name="normal"/>); không có thì lỗi.</summary>
        private Reference Nc4Reference(View view, Nc4DimensionReference wanted, XY normal, double tolerance)
        {
            Element element = _doc.GetElement(RevitCompat.ToId(wanted.ElementId))
                ?? throw new ToolException("Element " + wanted.ElementId + " no longer exists.");
            if (wanted.Kind == Nc4ReferenceKind.Grid)
            {
                return new Reference(element);
            }

            if (!(element is Wall wall))
            {
                throw new ToolException("Element " + wanted.ElementId + " is not a wall.");
            }

            if (wanted.Kind == Nc4ReferenceKind.WallFace)
            {
                foreach (KeyValuePair<Reference, PlanarFace> face in RevitCompat.Nc4WallSideFaces(wall))
                {
                    if (Math.Abs(Nc4Across(face.Value.Origin, normal) - wanted.Position) <= tolerance)
                    {
                        return face.Key;
                    }
                }

                throw new ToolException("Revit gives no face reference of wall " + wanted.ElementId + " at the expected place (layered or joined wall). "
                    + "Ask the user to dimension it by hand.");
            }

            var options = new Options { ComputeReferences = true, IncludeNonVisibleObjects = true, View = view };
            foreach (Line candidate in Nc4Lines(wall.get_Geometry(options)))
            {
                XYZ start = candidate.GetEndPoint(0);
                XYZ end = candidate.GetEndPoint(1);
                if (candidate.Reference != null
                    && Math.Abs(Nc4Across(start, normal) - wanted.Position) <= tolerance
                    && Math.Abs(Nc4Across(end, normal) - wanted.Position) <= tolerance)
                {
                    return candidate.Reference;
                }
            }

            throw new ToolException("Revit gives no centerline reference for wall " + wanted.ElementId + " in this view. Use measure=faces instead, "
                + "or ask the user to dimension it by hand.");
        }

        private static IEnumerable<Line> Nc4Lines(GeometryElement? geometry)
        {
            if (geometry == null)
            {
                yield break;
            }

            foreach (GeometryObject item in geometry)
            {
                if (item is Line line)
                {
                    yield return line;
                }
            }
        }

        private static double Nc4Across(XYZ point, XY normal) => (point.X * normal.X) + (point.Y * normal.Y);
    }
}
