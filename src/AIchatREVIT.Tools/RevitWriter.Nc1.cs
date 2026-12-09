using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp N1 (xoay, mirror, lỗ mở, phòng): phần ghi Revit (lớp <see cref="RevitWriter"/> chia nhiều file, xem
    /// RevitWriter.cs). Đã ở trong Transaction do <see cref="RevitTransactions"/> mở; không mở Transaction, không gọi
    /// <c>UnitUtils</c>, không <c>#if</c>. Hàm Revit API dùng ở đây (<c>ElementTransformUtils.RotateElements</c> /
    /// <c>MirrorElements</c> / <c>CanMirrorElements</c>, <c>Plane.CreateByNormalAndOrigin</c>, ba dạng
    /// <c>Document.Create.NewOpening</c>, <c>NewRoom(Level, UV)</c>) có cùng chữ ký ở cả bốn đời (đối chiếu RevitAPI.xml 09/12/2026).
    /// </summary>
    internal sealed partial class RevitWriter
    {
        public void Nc1Rotate(IReadOnlyList<long> ids, XY center, double angle)
        {
            Nc1RejectPinned(ids, "rotated");
            Line axis = Line.CreateBound(new XYZ(center.X, center.Y, 0), new XYZ(center.X, center.Y, 0) + XYZ.BasisZ);
            ElementTransformUtils.RotateElements(_doc, ids.Select(RevitCompat.ToId).ToList(), axis, angle);
            _doc.Regenerate();
        }

        public IReadOnlyList<long> Nc1Mirror(IReadOnlyList<long> ids, XY axisStart, XY axisEnd, bool keepOriginal)
        {
            if (!keepOriginal)
            {
                Nc1RejectPinned(ids, "mirrored");
            }

            List<ElementId> elementIds = ids.Select(RevitCompat.ToId).ToList();
            if (!ElementTransformUtils.CanMirrorElements(_doc, elementIds))
            {
                throw new ToolException("Revit cannot mirror this set of elements (for example elements of different views, or elements that cannot be "
                    + "copied). The whole command was rolled back; nothing was changed.");
            }

            XYZ direction = new XYZ(axisEnd.X - axisStart.X, axisEnd.Y - axisStart.Y, 0).Normalize();
            Plane plane = Plane.CreateByNormalAndOrigin(new XYZ(direction.Y, -direction.X, 0), new XYZ(axisStart.X, axisStart.Y, 0));
            ICollection<ElementId> created;
            try
            {
                created = ElementTransformUtils.MirrorElements(_doc, elementIds, plane, keepOriginal);
            }
            catch (Autodesk.Revit.Exceptions.ArgumentException ex)
            {
                // Vd lẫn ghi chú của một view với phần tử mô hình: Revit ném lỗi thay vì lật một phần.
                throw new ToolException("Revit refused to mirror these elements: " + ex.Message + " Mirror model elements and annotation of one view in "
                    + "separate calls. The whole command was rolled back; nothing was changed.", ex);
            }

            _doc.Regenerate();
            if (!keepOriginal)
            {
                // Lật tại chỗ phải giữ nguyên các phần tử gốc (cùng id). Revit thay bằng phần tử mới thì không còn là "lật", mà là
                // xoá rồi tạo: rollback cả lệnh (bước test N1). Bản sao ngoài ý (danh sách trả về khác rỗng) lớp lệnh tự bắt.
                List<long> gone = ids.Where(id => _doc.GetElement(RevitCompat.ToId(id)) == null).ToList();
                if (gone.Count > 0)
                {
                    throw new ToolException("Revit replaced elements " + string.Join(", ", gone.Take(20).Select(RevitBackend.Id)) + " with new ones instead of "
                        + "flipping them. The whole command was rolled back; nothing was changed. Use keep_original=true to make mirrored copies instead.");
                }
            }

            return (created ?? new List<ElementId>()).Select(RevitCompat.IdValue).ToList();
        }

        public Nc1CreatedOpening Nc1CreateOpening(Nc1OpeningRequest request)
        {
            Opening opening;
            switch (request.Kind)
            {
                case Nc1OpeningKind.Shaft:
                {
                    Level bottom = GetLevel(request.BaseLevelId);
                    Level top = GetLevel(request.TopLevelId);
                    opening = _doc.Create.NewOpening(bottom, top, Nc1Profile(request.Boundary, BaseZ(bottom)));
                    break;
                }

                case Nc1OpeningKind.Floor:
                {
                    Element host = RevitBackend.FindElement(_doc, request.HostId);
                    double z = _doc.GetElement(host.LevelId) is Level level ? BaseZ(level) : 0;
                    opening = _doc.Create.NewOpening(host, Nc1Profile(request.Boundary, z), false);
                    break;
                }

                default:
                {
                    if (!(RevitBackend.FindElement(_doc, request.HostId) is Wall wall) || !((wall.Location as LocationCurve)?.Curve is Line line))
                    {
                        throw new ToolException("Element " + RevitBackend.Id(request.HostId) + " is not a straight wall. The whole command was rolled back; nothing was changed.");
                    }

                    XYZ start = line.GetEndPoint(0);
                    XYZ along = (line.GetEndPoint(1) - start).Normalize();
                    double baseZ = (_doc.GetElement(wall.LevelId) is Level level ? BaseZ(level) : start.Z)
                        + (wall.get_Parameter(BuiltInParameter.WALL_BASE_OFFSET)?.AsDouble() ?? 0);
                    double from = request.OffsetAlongWall - (request.Width / 2);
                    double to = request.OffsetAlongWall + (request.Width / 2);
                    var low = new XYZ(start.X + (along.X * from), start.Y + (along.Y * from), baseZ + request.Sill);
                    var high = new XYZ(start.X + (along.X * to), start.Y + (along.Y * to), baseZ + request.Sill + request.Height);
                    opening = _doc.Create.NewOpening(wall, low, high);
                    break;
                }
            }

            if (opening == null)
            {
                throw new ToolException("Revit did not create the opening. The whole command was rolled back; nothing was changed.");
            }

            _doc.Regenerate();
            var result = new Nc1CreatedOpening { Id = RevitCompat.IdValue(opening.Id) };
            if (request.Kind == Nc1OpeningKind.Wall && opening.IsRectBoundary && opening.BoundaryRect is IList<XYZ> rect && rect.Count == 2)
            {
                result.Width = new XY(rect[0].X, rect[0].Y).DistanceTo(new XY(rect[1].X, rect[1].Y));
                result.Height = System.Math.Abs(rect[1].Z - rect[0].Z);
            }

            return result;
        }

        public Nc1CreatedRoom Nc1CreateRoom(long levelId, XY point, string? name, string? number, int index)
        {
            Level level = GetLevel(levelId);
            string where = "rooms[" + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + "].point (" + Mm(point.X) + ", " + Mm(point.Y) + " mm)";

            // Hai điểm trong cùng một vùng kín ở cùng một lần gọi: phòng thứ nhất đã có (NewRoom tự regenerate).
            if (RevitBackend.Nc1FindRoomAt(_doc, level, point) is Room existing)
            {
                throw new ToolException(where + " is in an area that already has room " + RevitBackend.Id(RevitCompat.IdValue(existing.Id)) + " (\"" + existing.Number
                    + "\"). One enclosed area holds one room. The whole command was rolled back; nothing was changed.");
            }

            Room? room = _doc.Create.NewRoom(level, new UV(point.X, point.Y));
            if (room == null)
            {
                throw new ToolException("Revit did not create a room at " + where + ". The whole command was rolled back; nothing was changed.");
            }

            if (room.Location == null || room.Area <= 0)
            {
                // Điểm Đ7 (đề xuất): không để lại phòng "không kín"; cả lệnh rollback.
                throw new ToolException(where + " is not inside an area fully enclosed by room-bounding walls (Revit would make a room with area 0 there). "
                    + "The whole command was rolled back; nothing was changed. Close the gaps between the walls around that area, or pick a point inside a "
                    + "closed area (check the walls with list_elements category=wall).");
            }

            if (!string.IsNullOrEmpty(name))
            {
                Parameter? roomName = room.get_Parameter(BuiltInParameter.ROOM_NAME);
                if (roomName == null || roomName.IsReadOnly || !roomName.Set(name))
                {
                    throw new ToolException("Revit did not accept the name \"" + name + "\" for the room at " + where + ". The whole command was rolled back; nothing was changed.");
                }
            }

            if (!string.IsNullOrEmpty(number))
            {
                room.Number = number;
            }

            Nc1RoomInfo info = RevitBackend.Nc1Room(_doc, room);
            return new Nc1CreatedRoom
            {
                Id = info.Id,
                Name = info.Name,
                Number = info.Number,
                Area = info.Area,
                Perimeter = info.Perimeter,
                Location = info.Location ?? point,
            };
        }

        private void Nc1RejectPinned(IReadOnlyList<long> ids, string verb)
        {
            foreach (long id in ids)
            {
                if (RevitBackend.FindElement(_doc, id).Pinned)
                {
                    throw new ToolException("Element " + RevitBackend.Id(id) + " is pinned in Revit and cannot be " + verb + ". Nothing was changed.");
                }
            }
        }

        /// <summary>Đường bao lỗ mở (đa giác đã kiểm ở lớp lệnh) thành CurveArray ở cao độ <paramref name="z"/>.</summary>
        private static CurveArray Nc1Profile(IReadOnlyList<XY> boundary, double z)
        {
            var curves = new CurveArray();
            for (int i = 0; i < boundary.Count; i++)
            {
                XY a = boundary[i];
                XY b = boundary[(i + 1) % boundary.Count];
                curves.Append(Line.CreateBound(new XYZ(a.X, a.Y, z), new XYZ(b.X, b.Y, z)));
            }

            return curves;
        }
    }
}
