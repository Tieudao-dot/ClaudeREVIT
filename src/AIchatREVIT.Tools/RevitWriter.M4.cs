using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M4: phần ghi Revit của tường kính, mái đùn, đường phân phòng (lớp RevitWriter chia nhiều file, xem
    /// RevitWriter.cs). Đã ở trong bước hoàn tác do RevitTransactions mở. Tên API đối chiếu <c>RevitAPI.xml</c> của gói Nice3point
    /// 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0 (10/12/2026): <c>Wall.Create</c>, <c>WallType.Kind</c>, <c>Wall.CurtainGrid</c>,
    /// <c>CurtainGrid.AddGridLine</c> / <c>GetUGridLineIds</c> / <c>GetVGridLineIds</c> / <c>GetMullionIds</c>,
    /// <c>CurtainGridLine.AddMullions</c> / <c>AllSegmentCurves</c> / <c>FullCurve</c>, <c>MullionType</c>,
    /// <c>ItemFactoryBase.NewReferencePlane</c>, <c>ReferencePlane.Normal</c> / <c>Name</c>, <c>Creation.Document.NewExtrusionRoof</c>,
    /// <c>SketchPlane.Create(Document, ElementId)</c>, <c>Creation.Document.NewRoomBoundaryLines</c>,
    /// <c>Document.get_PlanTopology(Level)</c>, <c>PlanCircuit.IsRoomLocated</c> / <c>Area</c> / <c>GetPointInside</c> có cùng chữ ký ở
    /// cả bốn đời: không cần <c>RevitCompat.M4.cs</c>. Chưa chạy trên Revit thật (<c>docs/checklist-m4.md</c>).
    /// </summary>
    internal sealed partial class RevitWriter
    {
        /// <summary>
        /// Đường lưới đứng của tường kính là đường V (<c>isUGridLine = false</c>), đường ngang là đường U. CHƯA KIỂM TRÊN REVIT THẬT:
        /// mỗi đường vừa thêm được đọc lại hướng (<see cref="M4CheckDirection"/>); sai hướng thì lệnh lỗi, rollback, mô hình không đổi.
        /// Thử tay thấy ngược thì chỉ đổi hằng này.
        /// </summary>
        private const bool M4VerticalIsU = false;

        public CreatedCurtainWall CreateCurtainWall(CurtainWallRequest request)
        {
            if (!(_doc.GetElement(RevitCompat.ToId(request.Wall.TypeId)) is WallType type) || type.Kind != WallKind.Curtain)
            {
                throw new ToolException("Wall type " + RevitBackend.Id(request.Wall.TypeId) + " is not a curtain wall type. Use list_types kind=curtain_wall, or create_walls "
                    + "for basic walls. Nothing was changed.");
            }

            CreatedWall created = CreateWall(request.Wall);
            var result = new CreatedCurtainWall { Id = created.Id, Length = created.Length, Height = created.Height };
            if (request.VerticalLines.Count == 0 && request.HorizontalLines.Count == 0)
            {
                return result;
            }

            Wall wall = (Wall)_doc.GetElement(RevitCompat.ToId(created.Id));
            CurtainGrid grid = wall.CurtainGrid
                ?? throw new ToolException("Revit gave no curtain grid for the new curtain wall " + RevitBackend.Id(created.Id) + ". Nothing was changed.");
            Curve location = (wall.Location as LocationCurve)?.Curve
                ?? throw new ToolException("The new curtain wall has no location line. Nothing was changed.");
            XYZ origin = location.GetEndPoint(0);
            XYZ along = (location.GetEndPoint(1) - origin).Normalize();
            double baseZ = BaseZ(GetLevel(request.Wall.LevelId)) + request.Wall.BaseOffset;

            // Điểm đặt đường lưới: đường đứng đi qua giữa ô ngang đầu tiên, đường ngang qua giữa ô đứng đầu tiên, để điểm không nằm
            // trên một đường lưới khác.
            double probeZ = baseZ + (request.HorizontalLines.Count > 0 ? request.HorizontalLines[0] / 2 : created.Height / 2);
            double probeAlong = request.VerticalLines.Count > 0 ? request.VerticalLines[0] / 2 : created.Length / 2;
            var added = new List<CurtainGridLine>();
            foreach (double distance in request.VerticalLines)
            {
                XYZ point = new XYZ(origin.X + (along.X * distance), origin.Y + (along.Y * distance), probeZ);
                added.Add(M4CheckDirection(grid.AddGridLine(M4VerticalIsU, point, false), vertical: true));
            }

            foreach (double height in request.HorizontalLines)
            {
                XYZ point = new XYZ(origin.X + (along.X * probeAlong), origin.Y + (along.Y * probeAlong), baseZ + height);
                added.Add(M4CheckDirection(grid.AddGridLine(!M4VerticalIsU, point, false), vertical: false));
            }

            _doc.Regenerate();
            result.VerticalLines = request.VerticalLines.Count;
            result.HorizontalLines = request.HorizontalLines.Count;
            if (request.MullionTypeId.HasValue)
            {
                MullionType mullionType = _doc.GetElement(RevitCompat.ToId(request.MullionTypeId.Value)) as MullionType
                    ?? throw new ToolException("Mullion type " + RevitBackend.Id(request.MullionTypeId.Value) + " no longer exists. Call list_types kind=mullion. Nothing was changed.");
                int before = grid.GetMullionIds().Count;
                foreach (CurtainGridLine line in added)
                {
                    CurveArray segments = line.AllSegmentCurves;
                    if (segments.Size > 0)
                    {
                        line.AddMullions(segments.get_Item(0), mullionType, false); // false: mọi đoạn của đường này
                    }
                }

                _doc.Regenerate();
                result.Mullions = grid.GetMullionIds().Count - before;
                if (result.Mullions > request.MaxMullions)
                {
                    throw new ToolException("Revit created " + result.Mullions.ToString(CultureInfo.InvariantCulture) + " mullions on curtain wall " + RevitBackend.Id(created.Id)
                        + ", more than the " + request.MaxMullions.ToString(CultureInfo.InvariantCulture) + " asked for. The whole command was rolled back; nothing was changed.");
                }
            }

            return result;
        }

        public CreatedExtrusionRoof CreateExtrusionRoof(ExtrusionRoofRequest request)
        {
            Level level = GetLevel(request.LevelId);
            RoofType type = _doc.GetElement(RevitCompat.ToId(request.TypeId)) as RoofType
                ?? throw new ToolException("Roof type " + RevitBackend.Id(request.TypeId) + " no longer exists. Call list_types kind=roof. Nothing was changed.");
            double z0 = BaseZ(level);
            XYZ start = new XYZ(request.PlaneStart.X, request.PlaneStart.Y, z0);
            XYZ end = new XYZ(request.PlaneEnd.X, request.PlaneEnd.Y, z0);
            XYZ along = (end - start).Normalize();
            XYZ left = new XYZ(-along.Y, along.X, 0);
            View? view = (request.ViewId.HasValue ? _doc.GetElement(RevitCompat.ToId(request.ViewId.Value)) as View : null) ?? _doc.ActiveView;

            ReferencePlane plane = _doc.Create.NewReferencePlane(start, end, XYZ.BasisZ, view)
                ?? throw new ToolException("Revit could not create the reference plane for the roof. Nothing was changed.");
            plane.Name = M4FreePlaneName(request.PlaneNamePrefix);

            // Revit đo đùn theo pháp tuyến của mặt phẳng; lệnh nhận "dương = bên trái". Pháp tuyến ngược bên trái thì đổi dấu.
            bool flipped = plane.Normal.DotProduct(left) < 0;
            double from = flipped ? -request.ExtrudeTo : request.ExtrudeFrom;
            double to = flipped ? -request.ExtrudeFrom : request.ExtrudeTo;

            XYZ At(XY p) => new XYZ(start.X + (along.X * p.X), start.Y + (along.Y * p.X), z0 + p.Y);
            var profile = new CurveArray();
            foreach (PlanCurve curve in request.Profile)
            {
                profile.Append(curve.IsArc
                    ? (Curve)Arc.Create(At(curve.Start), At(curve.End), At(curve.Through!.Value))
                    : Line.CreateBound(At(curve.Start), At(curve.End)));
            }

            ExtrusionRoof roof = _doc.Create.NewExtrusionRoof(profile, plane, level, type, from, to)
                ?? throw new ToolException("Revit could not create an extrusion roof from this profile. Check that it is open and does not cross itself. Nothing was changed.");
            _doc.Regenerate();
            return new CreatedExtrusionRoof
            {
                Id = RevitCompat.IdValue(roof.Id),
                PlaneId = RevitCompat.IdValue(plane.Id),
                PlaneName = plane.Name,
                Thickness = type.GetCompoundStructure()?.GetWidth(),
            };
        }

        public CreatedRoomSeparation CreateRoomSeparationLines(RoomSeparationRequest request)
        {
            Level level = GetLevel(request.LevelId);
            View view = _doc.GetElement(RevitCompat.ToId(request.ViewId)) as View
                ?? throw new ToolException("The floor plan " + RevitBackend.Id(request.ViewId) + " no longer exists. Call list_views. Nothing was changed.");
            var result = new CreatedRoomSeparation
            {
                RoomsBefore = M4Rooms(level),
                OpenBefore = M4OpenRegions(level),
            };

            double z = BaseZ(level);
            SketchPlane sketch = SketchPlane.Create(_doc, level.Id);
            var curves = new CurveArray();
            for (int i = 0; i < request.Starts.Count; i++)
            {
                curves.Append(Line.CreateBound(new XYZ(request.Starts[i].X, request.Starts[i].Y, z), new XYZ(request.Ends[i].X, request.Ends[i].Y, z)));
            }

            ModelCurveArray lines = _doc.Create.NewRoomBoundaryLines(sketch, curves, view);
            if (lines == null || lines.Size != request.Starts.Count)
            {
                throw new ToolException("Revit created " + (lines?.Size ?? 0).ToString(CultureInfo.InvariantCulture) + " room separation lines instead of "
                    + request.Starts.Count.ToString(CultureInfo.InvariantCulture) + ". The whole command was rolled back; nothing was changed.");
            }

            _doc.Regenerate();
            result.LineIds = lines.Cast<ModelCurve>().Select(c => RevitCompat.IdValue(c.Id)).ToList();
            result.SketchPlaneId = RevitCompat.IdValue(sketch.Id);
            result.RoomsAfter = M4Rooms(level);
            result.OpenAfter = M4OpenRegions(level);
            return result;
        }

        /// <summary>Đường lưới vừa thêm phải có (Revit trả null khi điểm nằm ngoài tường) và đúng hướng đứng / ngang.</summary>
        private static CurtainGridLine M4CheckDirection(CurtainGridLine? line, bool vertical)
        {
            if (line == null)
            {
                throw new ToolException("Revit did not add a curtain grid line (the position is outside the wall). The whole command was rolled back; nothing was changed.");
            }

            Curve curve = line.FullCurve;
            XYZ direction = (curve.GetEndPoint(1) - curve.GetEndPoint(0)).Normalize();
            bool isVertical = Math.Abs(direction.Z) > 0.99;
            if (isVertical != vertical)
            {
                throw new ToolException("Revit placed a curtain grid line " + (isVertical ? "vertically" : "horizontally") + " where the add-in expected the other direction. "
                    + "The whole command was rolled back; nothing was changed. Create the wall without grid and tell the user to report this.");
            }

            return line;
        }

        /// <summary>Tên mặt phẳng tham chiếu chưa dùng: đầu tên + số nhỏ nhất lớn hơn mọi số đã có (Đ12).</summary>
        private string M4FreePlaneName(string prefix)
        {
            int max = 0;
            foreach (ReferencePlane existing in new FilteredElementCollector(_doc).OfClass(typeof(ReferencePlane)).Cast<ReferencePlane>())
            {
                string name = existing.Name ?? string.Empty;
                if (name.StartsWith(prefix, StringComparison.Ordinal)
                    && int.TryParse(name.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int number))
                {
                    max = Math.Max(max, number);
                }
            }

            return prefix + (max + 1).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Phòng đã đặt trên tầng và diện tích (0 = không kín).</summary>
        private List<M4RoomArea> M4Rooms(Level level) => new FilteredElementCollector(_doc).OfCategory(BuiltInCategory.OST_Rooms).WhereElementIsNotElementType()
            .OfType<Room>()
            .Where(r => r.LevelId == level.Id && r.Location != null)
            .Select(r => new M4RoomArea(RevitCompat.IdValue(r.Id), r.Number ?? string.Empty, r.get_Parameter(BuiltInParameter.ROOM_NAME)?.AsString() ?? r.Name, r.Area))
            .ToList();

        /// <summary>Vùng kín chưa có phòng trên tầng (PlanTopology: chỉ đọc được khi tài liệu đang sửa, tức bên trong bước hoàn tác).</summary>
        private List<M4Region> M4OpenRegions(Level level)
        {
            var regions = new List<M4Region>();
            PlanTopology topology = _doc.get_PlanTopology(level);
            foreach (PlanCircuit circuit in topology.Circuits)
            {
                if (circuit.IsRoomLocated)
                {
                    continue;
                }

                UV inside;
                try
                {
                    inside = circuit.GetPointInside();
                }
                catch (Autodesk.Revit.Exceptions.InvalidOperationException)
                {
                    continue; // Revit không tìm được điểm trong vùng: bỏ, chỉ là thông tin thêm cho Claude
                }

                regions.Add(new M4Region(circuit.Area, new XY(inside.U, inside.V)));
            }

            return regions;
        }
    }
}
