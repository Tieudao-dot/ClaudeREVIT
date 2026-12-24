using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Thao tác ghi bằng Revit API. Chỉ dùng bên trong <see cref="RevitTransactions.Run{T}"/> (Transaction đã mở), trên
    /// luồng chính. Số đo vào là đơn vị nội bộ (lớp lệnh đã đổi qua <see cref="RevitUnitConverter"/>). Lỗi có lời giải
    /// thích thì ném <see cref="ToolException"/>; Transaction rollback toàn bộ.
    /// <para>
    /// Đợt nâng cấp N0: lớp chia nhiều file (<c>partial</c>). File này giữ thao tác ghi có từ trước; đợt nâng cấp N&lt;N&gt; cài
    /// thao tác ghi mới ở <c>RevitWriter.Nc&lt;N&gt;.cs</c>. Quy tắc cho mọi file: toạ độ hình học dùng
    /// <c>Level.ProjectElevation</c> (không dùng <c>Level.Elevation</c>), không mở Transaction, không gọi <c>UnitUtils</c>, chỉ
    /// <see cref="RevitBackend.RunWrite{T}"/> tạo lớp này.
    /// </para>
    /// </summary>
    internal sealed partial class RevitWriter : IRevitWriter
    {
        private readonly Document _doc;

        public RevitWriter(Document document)
        {
            _doc = document;
        }

        private static IUnitConverter Units => RevitUnitConverter.Instance;

        public CreatedLevel CreateLevel(double elevation, string? name, bool createPlanView)
        {
            Level level = Level.Create(_doc, elevation);

            // list_levels báo Level.Elevation (theo "Elevation Base" của loại tầng); đặt lại đúng thước đo đó để tầng mới khớp số
            // Claude đã đọc, kể cả khi Project Base Point / Survey Point không nằm ở cao độ gốc nội bộ.
            if (level.Elevation != elevation)
            {
                level.Elevation = elevation;
            }
            if (!string.IsNullOrEmpty(name))
            {
                level.Name = name!;
            }

            string? planName = null;
            if (createPlanView)
            {
                ViewFamilyType? planType = new FilteredElementCollector(_doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>()
                    .FirstOrDefault(t => t.ViewFamily == ViewFamily.FloorPlan);
                if (planType != null)
                {
                    planName = ViewPlan.Create(_doc, planType.Id, level.Id).Name;
                }
            }

            return new CreatedLevel { Id = RevitCompat.IdValue(level.Id), Name = level.Name, Elevation = level.Elevation, PlanViewName = planName };
        }

        public CreatedGrid CreateGrid(XY start, XY end, string? name)
        {
            Line line = Line.CreateBound(new XYZ(start.X, start.Y, 0), new XYZ(end.X, end.Y, 0));
            Grid grid = Grid.Create(_doc, line);
            if (!string.IsNullOrEmpty(name))
            {
                grid.Name = name!;
            }

            return new CreatedGrid { Id = RevitCompat.IdValue(grid.Id), Name = grid.Name, Length = line.Length };
        }

        public CreatedWall CreateWall(WallRequest request)
        {
            Level level = GetLevel(request.LevelId);
            double z = BaseZ(level);
            var start = new XYZ(request.Start.X, request.Start.Y, z);
            var end = new XYZ(request.End.X, request.End.Y, z);
            Curve curve = request.ArcThrough.HasValue
                ? Arc.Create(start, end, new XYZ(request.ArcThrough.Value.X, request.ArcThrough.Value.Y, z))
                : (Curve)Line.CreateBound(start, end);
            Wall wall = Wall.Create(_doc, curve, RevitCompat.ToId(request.TypeId), level.Id, request.Height, request.BaseOffset, false, request.Structural);
            if (request.TopLevelId.HasValue)
            {
                SetId(wall, BuiltInParameter.WALL_HEIGHT_TYPE, RevitCompat.ToId(request.TopLevelId.Value), "Top Constraint");
                SetDouble(wall, BuiltInParameter.WALL_TOP_OFFSET, request.TopOffset, "Top Offset");
            }

            if (request.LocationLine.HasValue)
            {
                // Giá trị số của Lv1L1LocationLine trùng WallLocationLine (WALL_KEY_REF_PARAM): 0 tim, 1 tim lõi, 2 / 3 mép hoàn thiện
                // ngoài / trong, 4 / 5 mép lõi ngoài / trong. Đổi tham số này giữ nguyên đường vẽ, dời thân tường sang một bên.
                Parameter? keyRef = Writable(wall, BuiltInParameter.WALL_KEY_REF_PARAM);
                if (keyRef == null || !keyRef.Set((int)request.LocationLine.Value))
                {
                    throw new ToolException("Revit did not accept the wall's location line. The whole command was rolled back; nothing was changed.");
                }
            }

            _doc.Regenerate();
            double length = (wall.Location as LocationCurve)?.Curve?.Length ?? curve.Length;
            return new CreatedWall
            {
                Id = RevitCompat.IdValue(wall.Id),
                Length = length,
                Height = HeightOf(wall) ?? request.Height,
                Thickness = wall.Width,
            };
        }

        public CreatedFloor CreateFloor(FloorRequest request)
        {
            Level level = GetLevel(request.LevelId);
            double z = BaseZ(level);
            var loops = new List<CurveLoop> { LoopOf(request.Boundary, z) };
            foreach (IReadOnlyList<XY> hole in request.Holes)
            {
                loops.Add(LoopOf(hole, z));
            }

            ElementId typeId = RevitCompat.ToId(request.TypeId);
            Floor floor;
            if (request.SlopeStart.HasValue && request.SlopeEnd.HasValue)
            {
                var arrow = Line.CreateBound(new XYZ(request.SlopeStart.Value.X, request.SlopeStart.Value.Y, z), new XYZ(request.SlopeEnd.Value.X, request.SlopeEnd.Value.Y, z));
                floor = Floor.Create(_doc, loops, typeId, level.Id, false, arrow, request.SlopeTan);
            }
            else
            {
                floor = Floor.Create(_doc, loops, typeId, level.Id);
            }

            if (request.Offset != 0)
            {
                SetDouble(floor, BuiltInParameter.FLOOR_HEIGHTABOVELEVEL_PARAM, request.Offset, "Height Offset From Level");
            }

            _doc.Regenerate();
            Parameter? area = floor.get_Parameter(BuiltInParameter.HOST_AREA_COMPUTED);
            return new CreatedFloor
            {
                Id = RevitCompat.IdValue(floor.Id),
                Area = area != null && area.HasValue ? area.AsDouble() : (double?)null,
                Thickness = (_doc.GetElement(floor.GetTypeId()) as FloorType)?.GetCompoundStructure()?.GetWidth(),
                Slope = request.SlopeStart.HasValue ? request.SlopeTan : (double?)null,
            };
        }

        private static CurveLoop LoopOf(IReadOnlyList<XY> points, double z)
        {
            var loop = new CurveLoop();
            for (int i = 0; i < points.Count; i++)
            {
                XY a = points[i];
                XY b = points[(i + 1) % points.Count];
                loop.Append(Line.CreateBound(new XYZ(a.X, a.Y, z), new XYZ(b.X, b.Y, z)));
            }

            return loop;
        }

        public CreatedInstance PlaceColumn(ColumnRequest request)
        {
            FamilySymbol symbol = GetSymbol(request.TypeId);
            Level baseLevel = GetLevel(request.BaseLevelId);
            Level topLevel = GetLevel(request.TopLevelId);
            StructuralType structural = RevitCompat.IsCategory(symbol.Category, BuiltInCategory.OST_StructuralColumns) ? StructuralType.Column : StructuralType.NonStructural;
            var point = new XYZ(request.Point.X, request.Point.Y, BaseZ(baseLevel));
            FamilyInstance column = _doc.Create.NewFamilyInstance(point, symbol, baseLevel, structural);

            // Thứ tự đặt tham số để chiều cao không lúc nào âm / bằng 0 giữa chừng (Revit báo lỗi).
            if (request.TopLevelId == request.BaseLevelId)
            {
                SetDouble(column, BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM, request.TopOffset, "Top Offset");
                SetId(column, BuiltInParameter.FAMILY_TOP_LEVEL_PARAM, topLevel.Id, "Top Level");
            }
            else
            {
                SetId(column, BuiltInParameter.FAMILY_TOP_LEVEL_PARAM, topLevel.Id, "Top Level");
                SetDouble(column, BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM, request.TopOffset, "Top Offset");
            }

            SetDouble(column, BuiltInParameter.FAMILY_BASE_LEVEL_OFFSET_PARAM, request.BaseOffset, "Base Offset");
            Rotate(column, point, request.Rotation);
            _doc.Regenerate();

            double? height = null;
            Parameter? top = column.get_Parameter(BuiltInParameter.FAMILY_TOP_LEVEL_PARAM);
            Parameter? topOffset = column.get_Parameter(BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM);
            Parameter? baseOffset = column.get_Parameter(BuiltInParameter.FAMILY_BASE_LEVEL_OFFSET_PARAM);
            if (top != null && topOffset != null && baseOffset != null && _doc.GetElement(top.AsElementId()) is Level actualTop)
            {
                height = BaseZ(actualTop) + topOffset.AsDouble() - (BaseZ(baseLevel) + baseOffset.AsDouble());
            }

            return new CreatedInstance { Id = RevitCompat.IdValue(column.Id), Location = LocationOf(column, request.Point), Height = height };
        }

        public CreatedInstance PlaceOpening(OpeningRequest request)
        {
            Element element = RevitBackend.FindElement(_doc, request.WallId);
            if (!(element is Wall wall))
            {
                throw new ToolException("Element " + RevitBackend.Id(request.WallId) + " is a " + (element.Category?.Name ?? "element")
                    + ", not a wall. Doors and windows need a host wall id. Nothing was changed.");
            }

            Curve? curve = (wall.Location as LocationCurve)?.Curve;
            if (curve == null)
            {
                throw new ToolException("Wall " + RevitBackend.Id(request.WallId) + " has no location line (for example a wall made from a face). Nothing was changed.");
            }

            double length = curve.Length;
            if (request.OffsetAlongWall > length)
            {
                throw new ToolException("offset_mm " + Mm(request.OffsetAlongWall) + " is beyond the end of wall " + RevitBackend.Id(request.WallId)
                    + ", which is " + Mm(length) + " mm long. Nothing was changed.");
            }

            FamilySymbol symbol = GetSymbol(request.TypeId);
            Level level = GetLevel(RevitCompat.IdValue(wall.LevelId));
            XYZ point = curve.Evaluate(request.OffsetAlongWall / length, true);
            FamilyInstance opening = _doc.Create.NewFamilyInstance(point, symbol, wall, level, StructuralType.NonStructural);
            if (request.SillHeight.HasValue)
            {
                SetDouble(opening, BuiltInParameter.INSTANCE_SILL_HEIGHT_PARAM, request.SillHeight.Value, "Sill Height");
            }

            _doc.Regenerate();
            Lv1L2OrientOpening(opening, request, out XY? facing, out XY? hand);
            Parameter? sill = opening.get_Parameter(BuiltInParameter.INSTANCE_SILL_HEIGHT_PARAM);
            return new CreatedInstance
            {
                Id = RevitCompat.IdValue(opening.Id),
                Location = LocationOf(opening, new XY(point.X, point.Y)),
                SillHeight = sill != null && sill.HasValue ? sill.AsDouble() : (double?)null,
                HostName = "wall " + RevitBackend.Id(request.WallId),
                Facing = facing,
                Hand = hand,
            };
        }

        public CreatedInstance PlaceInstance(InstanceRequest request)
        {
            FamilySymbol symbol = GetSymbol(request.TypeId);
            Level level = GetLevel(request.LevelId);
            var point = new XYZ(request.Point.X, request.Point.Y, BaseZ(level));
            FamilyInstance instance = _doc.Create.NewFamilyInstance(point, symbol, level, StructuralType.NonStructural);
            if (request.Offset != 0)
            {
                Parameter? offset = Writable(instance, BuiltInParameter.INSTANCE_FREE_HOST_OFFSET_PARAM) ?? Writable(instance, BuiltInParameter.INSTANCE_ELEVATION_PARAM);
                if (offset == null || !offset.Set(request.Offset))
                {
                    throw new ToolException("Family type \"" + symbol.FamilyName + ": " + symbol.Name + "\" has no editable offset from its level. "
                        + "Place it without offset_mm. Nothing was changed.");
                }
            }

            Rotate(instance, point, request.Rotation);
            _doc.Regenerate();
            return new CreatedInstance { Id = RevitCompat.IdValue(instance.Id), Location = LocationOf(instance, request.Point) };
        }

        public string SetParameter(long elementId, string parameterName, ParameterSetting value)
        {
            Element element = RevitBackend.FindElement(_doc, elementId);
            if (element is ElementType)
            {
                throw new ToolException("Element " + RevitBackend.Id(elementId) + " is a type; set_parameter only changes instance parameters. Nothing was changed.");
            }

            Parameter? parameter = RevitBackend.ParameterNamed(element, parameterName);
            if (parameter == null || parameter.IsReadOnly)
            {
                throw new ToolException("Parameter \"" + parameterName + "\" of element " + RevitBackend.Id(elementId) + " cannot be changed. Nothing was changed.");
            }

            bool ok;
            switch (value.Kind)
            {
                case ParameterKind.Length:
                case ParameterKind.Angle:
                case ParameterKind.Area:
                case ParameterKind.Volume:
                case ParameterKind.Number:
                    ok = parameter.Set(value.Number ?? 0);
                    break;
                case ParameterKind.OtherDouble:
                    ok = parameter.SetValueString(value.Text ?? string.Empty);
                    break;
                case ParameterKind.YesNo:
                case ParameterKind.Integer:
                    long number = value.Integer ?? 0;
                    if (number < int.MinValue || number > int.MaxValue)
                    {
                        throw new ToolException("The value for \"" + parameterName + "\" is out of range. Nothing was changed.");
                    }

                    ok = parameter.Set((int)number);
                    break;
                case ParameterKind.ElementId:
                    ok = parameter.Set(RevitCompat.ToId(value.Integer ?? 0));
                    break;
                case ParameterKind.Text:
                    ok = parameter.Set(value.Text ?? string.Empty);
                    break;
                default:
                    ok = false;
                    break;
            }

            if (!ok)
            {
                throw new ToolException("Revit refused the new value for \"" + parameterName + "\" of element " + RevitBackend.Id(elementId)
                    + " (it may be outside the allowed range). The whole command was rolled back; nothing was changed.");
            }

            return RevitBackend.DisplayValue(parameter) ?? string.Empty;
        }

        public int Delete(IReadOnlyList<long> ids)
        {
            ICollection<ElementId> deleted = _doc.Delete(ids.Select(RevitCompat.ToId).ToList());
            return deleted?.Count ?? 0;
        }

        public void Move(IReadOnlyList<long> ids, Vector3 offset)
        {
            foreach (long id in ids)
            {
                Element element = RevitBackend.FindElement(_doc, id);
                if (element.Pinned)
                {
                    throw new ToolException("Element " + RevitBackend.Id(id) + " is pinned in Revit and cannot be moved. Nothing was changed.");
                }
            }

            RevitCompat.Move(_doc, ids, new XYZ(offset.X, offset.Y, offset.Z));
            _doc.Regenerate();
        }

        public IReadOnlyList<IReadOnlyList<long>> Copy(IReadOnlyList<long> ids, Vector3 step, int copies, long? targetLevelId)
        {
            foreach (long id in ids)
            {
                RevitBackend.FindElement(_doc, id);
            }

            var result = new List<IReadOnlyList<long>>();
            if (!targetLevelId.HasValue)
            {
                for (int k = 1; k <= copies; k++)
                {
                    result.Add(RevitCompat.Copy(_doc, ids, new XYZ(step.X * k, step.Y * k, step.Z * k)));
                }

                _doc.Regenerate();
                return result;
            }

            // Lên tầng khác: chép ngang (bản sao vẫn ở tầng cũ), rồi đổi tầng chân của từng bản sao sang tầng đích, giữ độ lệch so
            // với tầng. Revit tự nâng phần tử theo tầng mới. Phần tử gắn trên phần tử khác cũng được chép (cửa trên tường) thì đi
            // theo phần tử chủ, không đổi riêng.
            Level target = GetLevel(targetLevelId.Value);
            IReadOnlyList<long> created = RevitCompat.Copy(_doc, ids, new XYZ(step.X, step.Y, 0));
            var createdSet = new HashSet<long>(created);
            foreach (long id in created)
            {
                Element copy = _doc.GetElement(RevitCompat.ToId(id));
                if (copy == null || (copy is FamilyInstance hosted && hosted.Host != null && createdSet.Contains(RevitCompat.IdValue(hosted.Host.Id))))
                {
                    continue;
                }

                PutOnLevel(copy, target);
            }

            _doc.Regenerate();
            result.Add(created);
            return result;
        }

        /// <summary>Đổi tầng chân của phần tử (bản sao) sang <paramref name="target"/>, giữ độ lệch và chiều cao.</summary>
        private void PutOnLevel(Element element, Level target)
        {
            if (!(_doc.GetElement(element.LevelId) is Level baseLevel))
            {
                throw new ToolException(What(element) + " has no base level and cannot be copied to another level; copy it with dz_mm instead. Nothing was changed.");
            }

            if (baseLevel.Id == target.Id)
            {
                return;
            }

            double rise = BaseZ(target) - BaseZ(baseLevel);
            if (element is Wall wall)
            {
                PutWallOnLevel(wall, baseLevel, target, rise);
            }
            else if (Writable(element, BuiltInParameter.FAMILY_BASE_LEVEL_PARAM) != null && Writable(element, BuiltInParameter.FAMILY_TOP_LEVEL_PARAM) != null)
            {
                PutColumnOnLevel(element, target, rise);
            }
            else if (Writable(element, BuiltInParameter.FAMILY_LEVEL_PARAM) != null)
            {
                SetId(element, BuiltInParameter.FAMILY_LEVEL_PARAM, target.Id, "Level");
            }
            else if (Writable(element, BuiltInParameter.LEVEL_PARAM) != null)
            {
                SetId(element, BuiltInParameter.LEVEL_PARAM, target.Id, "Level");
            }
            else
            {
                throw new ToolException(What(element) + " cannot be put on another level by AIchatREVIT; copy it with dz_mm instead. "
                    + "The whole command was rolled back; nothing was changed.");
            }
        }

        private void PutWallOnLevel(Wall wall, Level baseLevel, Level target, double rise)
        {
            Level? newTop = null;
            double topOffset = wall.get_Parameter(BuiltInParameter.WALL_TOP_OFFSET)?.AsDouble() ?? 0;
            if (RevitCompat.TopLevelId(wall) is ElementId topId && _doc.GetElement(topId) is Level top)
            {
                // Tạm bỏ tầng đỉnh (chiều cao cố định) để lúc đổi tầng chân chiều cao không âm / bằng 0 giữa chừng.
                double baseOffset = wall.get_Parameter(BuiltInParameter.WALL_BASE_OFFSET)?.AsDouble() ?? 0;
                double height = BaseZ(top) + topOffset - (BaseZ(baseLevel) + baseOffset);
                newTop = LevelAt(BaseZ(top) + rise);
                SetId(wall, BuiltInParameter.WALL_HEIGHT_TYPE, ElementId.InvalidElementId, "Top Constraint");
                SetDouble(wall, BuiltInParameter.WALL_USER_HEIGHT_PARAM, height, "Unconnected Height");
            }

            SetId(wall, BuiltInParameter.WALL_BASE_CONSTRAINT, target.Id, "Base Constraint");
            if (newTop != null)
            {
                SetId(wall, BuiltInParameter.WALL_HEIGHT_TYPE, newTop.Id, "Top Constraint");
                SetDouble(wall, BuiltInParameter.WALL_TOP_OFFSET, topOffset, "Top Offset");
            }
        }

        private void PutColumnOnLevel(Element column, Level target, double rise)
        {
            Level? top = _doc.GetElement(column.get_Parameter(BuiltInParameter.FAMILY_TOP_LEVEL_PARAM).AsElementId()) as Level;
            Level? baseLevel = _doc.GetElement(column.get_Parameter(BuiltInParameter.FAMILY_BASE_LEVEL_PARAM).AsElementId()) as Level;
            if (top == null || baseLevel == null)
            {
                throw new ToolException(What(column) + " has no base or top level and cannot be copied to another level; copy it with dz_mm instead. Nothing was changed.");
            }

            double topOffset = column.get_Parameter(BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM)?.AsDouble() ?? 0;
            Level? newTop = LevelAt(BaseZ(top) + rise);
            double newTopOffset = topOffset;
            if (newTop == null)
            {
                // Không có tầng tương ứng phía trên: đỉnh gắn tầng đích, độ lệch giữ đúng cao độ đỉnh tương đối.
                newTop = target;
                newTopOffset = BaseZ(top) + topOffset - BaseZ(baseLevel);
            }

            // Thứ tự để chiều cao không lúc nào âm giữa chừng: đi lên thì nâng đỉnh trước, đi xuống thì hạ chân trước.
            if (rise > 0)
            {
                SetId(column, BuiltInParameter.FAMILY_TOP_LEVEL_PARAM, newTop.Id, "Top Level");
                SetDouble(column, BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM, newTopOffset, "Top Offset");
                SetId(column, BuiltInParameter.FAMILY_BASE_LEVEL_PARAM, target.Id, "Base Level");
            }
            else
            {
                SetId(column, BuiltInParameter.FAMILY_BASE_LEVEL_PARAM, target.Id, "Base Level");
                SetId(column, BuiltInParameter.FAMILY_TOP_LEVEL_PARAM, newTop.Id, "Top Level");
                SetDouble(column, BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM, newTopOffset, "Top Offset");
            }
        }

        /// <summary>Tầng có cao độ hình học đúng bằng <paramref name="z"/> (sai số <see cref="ToolLimits.PointToleranceMm"/>), hoặc null.</summary>
        private Level? LevelAt(double z)
        {
            double tolerance = Units.Mm(ToolLimits.PointToleranceMm);
            return new FilteredElementCollector(_doc).OfClass(typeof(Level)).Cast<Level>().FirstOrDefault(l => System.Math.Abs(BaseZ(l) - z) < tolerance);
        }

        private static string What(Element element) =>
            (element.Category?.Name ?? "Element") + " " + RevitBackend.Id(RevitCompat.IdValue(element.Id));

        /// <summary>
        /// Cao độ của tầng trong hệ toạ độ hình học của Revit (gốc nội bộ). <c>Level.Elevation</c> đo theo "Elevation Base" của
        /// loại tầng (có thể là Survey Point), nên không dùng làm toạ độ Z của đường tường, biên sàn hay điểm đặt family.
        /// </summary>
        private static double BaseZ(Level level) => level.ProjectElevation;

        private Level GetLevel(long id) => _doc.GetElement(RevitCompat.ToId(id)) as Level
            ?? throw new ToolException("Level " + RevitBackend.Id(id) + " no longer exists. Call list_levels. Nothing was changed.");

        private FamilySymbol GetSymbol(long id)
        {
            FamilySymbol symbol = _doc.GetElement(RevitCompat.ToId(id)) as FamilySymbol
                ?? throw new ToolException("Family type " + RevitBackend.Id(id) + " no longer exists. Call list_types. Nothing was changed.");
            if (!symbol.IsActive)
            {
                symbol.Activate();
                _doc.Regenerate();
            }

            return symbol;
        }

        private static Parameter? Writable(Element element, BuiltInParameter id)
        {
            Parameter? parameter = element.get_Parameter(id);
            return parameter != null && !parameter.IsReadOnly ? parameter : null;
        }

        private static void SetDouble(Element element, BuiltInParameter id, double value, string label)
        {
            Parameter? parameter = Writable(element, id);
            if (parameter == null || !parameter.Set(value))
            {
                throw new ToolException("Revit did not accept \"" + label + "\" for the new " + (element.Category?.Name ?? "element")
                    + ". The whole command was rolled back; nothing was changed.");
            }
        }

        private static void SetId(Element element, BuiltInParameter id, ElementId value, string label)
        {
            Parameter? parameter = Writable(element, id);
            if (parameter == null || !parameter.Set(value))
            {
                throw new ToolException("Revit did not accept \"" + label + "\" for the new " + (element.Category?.Name ?? "element")
                    + ". The whole command was rolled back; nothing was changed.");
            }
        }

        private void Rotate(Element element, XYZ point, double angle)
        {
            if (angle != 0)
            {
                ElementTransformUtils.RotateElement(_doc, element.Id, Line.CreateBound(point, point + XYZ.BasisZ), angle);
            }
        }

        private static double? HeightOf(Element element)
        {
            BoundingBoxXYZ? box = element.get_BoundingBox(null);
            return box == null ? (double?)null : box.Max.Z - box.Min.Z;
        }

        private static XY LocationOf(Element element, XY fallback) =>
            element.Location is LocationPoint location ? new XY(location.Point.X, location.Point.Y) : fallback;

        private static string Mm(double internalValue) => ToolContext.Text(Units.ToMm(internalValue));
    }
}
