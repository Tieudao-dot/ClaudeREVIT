using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt LV1, luồng L2 "Thông minh": phần ghi Revit (trần, phòng tự động, lật cửa). Đã ở trong Transaction do
    /// <see cref="RevitTransactions"/> mở; không mở Transaction, không gọi <c>UnitUtils</c>, không <c>#if</c>. Hàm Revit API dùng ở đây
    /// (<c>Ceiling.Create(Document, IList&lt;CurveLoop&gt;, ElementId, ElementId)</c>, <c>Document.Create.NewRooms2(Level)</c>,
    /// <c>FamilyInstance.flipFacing / flipHand / CanFlipFacing / CanFlipHand / FacingOrientation / HandOrientation</c>) có cùng chữ ký ở bốn đời
    /// (đối chiếu RevitAPI.xml 11/12/2026). Chưa chạy trên Revit thật.
    /// </summary>
    internal sealed partial class RevitWriter
    {
        /// <summary>
        /// Quy ước chiều mở cửa (CHƯA xác minh trên Revit thật): cánh cửa mở về phía NGƯỢC với hướng mặt trước (<c>FacingOrientation</c>).
        /// Nếu thử thấy ngược thì đổi một chữ này; không nơi nào khác giả định chiều mở.
        /// </summary>
        private const bool DoorSwingsAgainstFacing = true;

        public Lv1L2CreatedCeiling Lv1L2CreateCeiling(Lv1L2CeilingRequest request)
        {
            Level level = GetLevel(request.LevelId);
            double z = BaseZ(level);
            var points = request.Boundary.ToList();
            var loop = new CurveLoop();
            for (int i = 0; i < points.Count; i++)
            {
                XY a = points[i];
                XY b = points[(i + 1) % points.Count];
                loop.Append(Line.CreateBound(new XYZ(a.X, a.Y, z), new XYZ(b.X, b.Y, z)));
            }

            Ceiling ceiling = Ceiling.Create(_doc, new List<CurveLoop> { loop }, RevitCompat.ToId(request.TypeId), level.Id);
            Parameter? height = Writable(ceiling, BuiltInParameter.CEILING_HEIGHTABOVELEVEL_PARAM);
            if (height == null || !height.Set(request.HeightAboveLevel))
            {
                throw new ToolException("Revit did not accept the ceiling height. The whole command was rolled back; nothing was changed.");
            }

            _doc.Regenerate();
            Parameter? area = ceiling.get_Parameter(BuiltInParameter.HOST_AREA_COMPUTED);
            Parameter? actual = ceiling.get_Parameter(BuiltInParameter.CEILING_HEIGHTABOVELEVEL_PARAM);
            return new Lv1L2CreatedCeiling
            {
                Id = RevitCompat.IdValue(ceiling.Id),
                Area = area != null && area.HasValue ? area.AsDouble() : (double?)null,
                HeightAboveLevel = actual != null && actual.HasValue ? actual.AsDouble() : (double?)null,
            };
        }

        public AutoRooms Lv1L2CreateRoomsAuto(long levelId)
        {
            Level level = GetLevel(levelId);
            var before = new HashSet<long>(new FilteredElementCollector(_doc).OfCategory(BuiltInCategory.OST_Rooms).WhereElementIsNotElementType()
                .ToElementIds().Select(RevitCompat.IdValue));
            ICollection<ElementId> ids = _doc.Create.NewRooms2(level);
            _doc.Regenerate();
            var created = new List<Nc1CreatedRoom>();
            foreach (ElementId id in ids)
            {
                if (_doc.GetElement(id) is Room room)
                {
                    Nc1RoomInfo info = RevitBackend.Nc1Room(_doc, room);
                    created.Add(new Nc1CreatedRoom
                    {
                        Id = info.Id,
                        Name = info.Name,
                        Number = info.Number,
                        Area = info.Area,
                        Perimeter = info.Perimeter,
                        Location = info.Location ?? new XY(0, 0),
                    });
                }
            }

            // Lỗi dùng thử S9: bỏ riêng phòng diện tích 0 do CHÍNH lần gọi này sinh ra (không có trong danh sách trước khi tạo).
            RoomAutoCleanup cleanup = RoomAutoCleanup.Plan(created, before);
            if (cleanup.Remove.Count > 0)
            {
                Delete(cleanup.Remove);
                _doc.Regenerate();
                created.RemoveAll(r => cleanup.Remove.Contains(r.Id));
                foreach (KeyValuePair<long, string> change in cleanup.Renumber)
                {
                    if (_doc.GetElement(RevitCompat.ToId(change.Key)) is Room room)
                    {
                        room.Number = change.Value;
                        created.First(r => r.Id == change.Key).Number = change.Value;
                    }
                }
            }

            return new AutoRooms(created, cleanup.Remove.Count);
        }

        /// <summary>
        /// Sau khi đặt cửa: lật mặt trước cho cánh mở về hướng khách muốn (<paramref name="request"/>.SwingToward), rồi áp lật mặt trước / tay
        /// nắm khách xin thêm. Cửa không lật được mà phải lật thì lỗi (cả lệnh rollback). Trả hướng mặt trước và tay nắm cuối cùng.
        /// </summary>
        private void Lv1L2OrientOpening(FamilyInstance opening, OpeningRequest request, out XY? facing, out XY? hand)
        {
            if (request.SwingToward.HasValue)
            {
                XYZ current = opening.FacingOrientation;
                XY swing = request.SwingToward.Value;
                double dot = (current.X * swing.X) + (current.Y * swing.Y);
                bool facingWrong = DoorSwingsAgainstFacing ? dot > 0 : dot < 0;
                if (facingWrong)
                {
                    FlipFacingOrThrow(opening, "open towards the chosen room");
                }
            }

            if (request.FlipFacing)
            {
                FlipFacingOrThrow(opening, "flip_facing");
            }

            if (request.FlipHand)
            {
                if (!opening.CanFlipHand)
                {
                    throw new ToolException("This door family cannot be mirrored (flip_hand). Choose another door type or leave flip_hand out. The whole command was rolled back; nothing was changed.");
                }

                opening.flipHand();
            }

            _doc.Regenerate();
            XYZ f = opening.FacingOrientation;
            XYZ h = opening.HandOrientation;
            facing = f == null ? (XY?)null : new XY(f.X, f.Y);
            hand = h == null ? (XY?)null : new XY(h.X, h.Y);
        }

        private static void FlipFacingOrThrow(FamilyInstance opening, string why)
        {
            if (!opening.CanFlipFacing)
            {
                throw new ToolException("This family cannot be turned to the other side of the wall (" + why + "). Choose another type, or leave that option out. The whole command was rolled back; nothing was changed.");
            }

            opening.flipFacing();
        }
    }
}
